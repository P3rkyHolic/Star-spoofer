using SteamCleaner.Services;
using System;
using System.IO;
using System.Windows;

namespace SteamCleaner
{
    public partial class StatisticsWindow : Window
    {
        private readonly StatisticsTracker _statisticsTracker;
        private readonly Logger _logger;

        public StatisticsWindow(StatisticsTracker statisticsTracker, Logger logger)
        {
            InitializeComponent();
            _statisticsTracker = statisticsTracker;
            _logger = logger;
            LoadStatistics();
        }

        private void LoadStatistics()
        {
            try
            {
                var summary = _statisticsTracker.GetSummary();

                TotalSessionsText.Text = summary.TotalSessions.ToString("N0");
                TotalFilesText.Text = summary.TotalFilesDeleted.ToString("N0");
                TotalSpaceText.Text = summary.TotalSpaceFreedFormatted;

                CategoriesListBox.ItemsSource = summary.MostCleanedCategories;
                SessionsListBox.ItemsSource = _statisticsTracker.GetRecentSessions(10);
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Load statistics failed");
            }
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            LoadStatistics();
        }

        private async void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Export Statistics Report",
                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
                FileName = $"Statistics_Report_{DateTime.Now:yyyyMMdd}.txt"
            };

            if (dialog.ShowDialog() == true)
            {
                bool success = await _statisticsTracker.ExportReportAsync(dialog.FileName);

                if (success)
                {
                    MessageBox.Show("Report exported successfully.", "Success",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Failed to export report.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Are you sure you want to reset all statistics?\n\nThis cannot be undone.",
                "Confirm Reset",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                _statisticsTracker.ResetStatistics();
                LoadStatistics();
                MessageBox.Show("Statistics have been reset.", "Reset Complete",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
