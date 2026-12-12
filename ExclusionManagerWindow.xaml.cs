using Microsoft.Win32;
using SteamCleaner.Services;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SteamCleaner
{
    public partial class ExclusionManagerWindow : Window
    {
        private readonly ExclusionManager _exclusionManager;
        private readonly Logger _logger;

        public ExclusionManagerWindow(ExclusionManager exclusionManager, Logger logger)
        {
            InitializeComponent();
            _exclusionManager = exclusionManager;
            _logger = logger;
            LoadExclusions();
        }

        private void LoadExclusions()
        {
            var exclusions = _exclusionManager.GetAllExclusions();
            ExclusionsDataGrid.ItemsSource = exclusions;
        }

        private void ExclusionsDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            bool hasSelection = ExclusionsDataGrid.SelectedItem != null;
            ToggleButton.IsEnabled = hasSelection;
            RemoveButton.IsEnabled = hasSelection;
        }

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            string path = PathTextBox.Text.Trim();
            if (string.IsNullOrEmpty(path))
            {
                MessageBox.Show("Please enter a path or pattern.", "Invalid Input",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var type = (ExclusionType)TypeComboBox.SelectedIndex;
            string reason = ReasonTextBox.Text.Trim();

            _exclusionManager.AddExclusion(path, type, reason);
            LoadExclusions();

            // Clear inputs
            PathTextBox.Clear();
            ReasonTextBox.Clear();
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select File or Folder to Exclude",
                CheckFileExists = false,
                FileName = "Select Folder"
            };

            if (dialog.ShowDialog() == true)
            {
                string path = Path.GetDirectoryName(dialog.FileName);
                if (!string.IsNullOrEmpty(path))
                {
                    PathTextBox.Text = path;
                }
            }
        }

        private void ToggleButton_Click(object sender, RoutedEventArgs e)
        {
            if (ExclusionsDataGrid.SelectedItem is not ExclusionEntry selected)
                return;

            _exclusionManager.ToggleExclusion(selected.Id, !selected.IsActive);
            LoadExclusions();
        }

        private void RemoveButton_Click(object sender, RoutedEventArgs e)
        {
            if (ExclusionsDataGrid.SelectedItem is not ExclusionEntry selected)
                return;

            var result = MessageBox.Show(
                $"Are you sure you want to remove this exclusion?\n\n{selected.Path}",
                "Confirm Removal",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _exclusionManager.RemoveExclusion(selected.Id);
                LoadExclusions();
            }
        }

        private void LoadDefaultsButton_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "This will add default exclusions for game saves and important data.\n" +
                "Existing exclusions will be preserved.",
                "Load Default Exclusions",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                var defaults = ExclusionManager.GetDefaultGameSaveExclusions();
                foreach (var entry in defaults)
                {
                    _exclusionManager.AddExclusion(entry.Path, entry.Type, entry.Reason);
                }
                LoadExclusions();
            }
        }

        private async void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Export Exclusions",
                Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
                FileName = "exclusions_export.json"
            };

            if (dialog.ShowDialog() == true)
            {
                bool success = await _exclusionManager.ExportToFileAsync(dialog.FileName);

                if (success)
                {
                    MessageBox.Show("Exclusions exported successfully.", "Success",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Failed to export exclusions.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Import Exclusions",
                Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                bool success = await _exclusionManager.LoadFromFileAsync(dialog.FileName);

                if (success)
                {
                    LoadExclusions();
                    MessageBox.Show("Exclusions imported successfully.", "Success",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Failed to import exclusions.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
