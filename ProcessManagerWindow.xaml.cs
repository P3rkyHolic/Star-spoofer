using SteamCleaner.Services;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SteamCleaner
{
    public partial class ProcessManagerWindow : Window
    {
        private readonly ProcessManager _processManager;
        private readonly Logger _logger;

        public ProcessManagerWindow(ProcessManager processManager, Logger logger)
        {
            InitializeComponent();
            _processManager = processManager;
            _logger = logger;
            LoadProcesses();
        }

        private void LoadProcesses()
        {
            var processes = _processManager.GetConflictingProcesses();
            ProcessesDataGrid.ItemsSource = processes;

            if (processes.Any())
            {
                StatusText.Text = $"Found {processes.Count} conflicting process(es)";
                StatusText.Foreground = System.Windows.Media.Brushes.Orange;
            }
            else
            {
                StatusText.Text = "No conflicting processes found";
                StatusText.Foreground = System.Windows.Media.Brushes.LightGreen;
            }
        }

        private void ProcessesDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            KillButton.IsEnabled = ProcessesDataGrid.SelectedItem != null;
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            LoadProcesses();
        }

        private async void KillButton_Click(object sender, RoutedEventArgs e)
        {
            if (ProcessesDataGrid.SelectedItem is not RunningProcessInfo selected)
                return;

            var result = MessageBox.Show(
                $"Are you sure you want to terminate {selected.Name} (PID: {selected.Id})?",
                "Confirm Kill",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                bool success = await _processManager.KillProcessAsync(selected.Id);

                if (success)
                {
                    LoadProcesses();
                }
                else
                {
                    MessageBox.Show("Failed to terminate process. It may require higher privileges.",
                        "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void KillAllButton_Click(object sender, RoutedEventArgs e)
        {
            var processes = _processManager.GetConflictingProcesses();

            if (!processes.Any())
            {
                MessageBox.Show("No conflicting processes to terminate.",
                    "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"Are you sure you want to terminate all {processes.Count} conflicting processes?\n\n" +
                "This includes Steam and anticheat processes.",
                "Confirm Kill All",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                var killResult = await _processManager.KillAllConflictingProcessesAsync(true);

                MessageBox.Show(
                    $"Terminated {killResult.Killed.Count} process(es).\n" +
                    $"Failed: {killResult.Failed.Count}",
                    "Kill Complete",
                    MessageBoxButton.OK,
                    killResult.Failed.Any() ? MessageBoxImage.Warning : MessageBoxImage.Information);

                LoadProcesses();
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
