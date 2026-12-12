using SteamCleaner.Models;
using SteamCleaner.Services;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SteamCleaner
{
    public partial class BackupManagerWindow : Window
    {
        private readonly RegistryBackup _registryBackup;
        private readonly Logger _logger;

        public BackupManagerWindow(RegistryBackup registryBackup, Logger logger)
        {
            InitializeComponent();
            _registryBackup = registryBackup;
            _logger = logger;
            LoadBackups();
        }

        private void LoadBackups()
        {
            var backups = _registryBackup.GetAllBackups();
            BackupsDataGrid.ItemsSource = backups;

            StatusText.Text = backups.Any()
                ? $"{backups.Count} backup(s) available"
                : "No backups found";
        }

        private void BackupsDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            bool hasSelection = BackupsDataGrid.SelectedItem != null;
            RestoreButton.IsEnabled = hasSelection;
            DeleteButton.IsEnabled = hasSelection;
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            LoadBackups();
        }

        private void RestoreButton_Click(object sender, RoutedEventArgs e)
        {
            if (BackupsDataGrid.SelectedItem is not BackupEntry selected)
                return;

            var result = MessageBox.Show(
                $"Are you sure you want to restore this backup?\n\n" +
                $"Name: {selected.Name}\n" +
                $"Path: {selected.RegistryPath}\n" +
                $"Created: {selected.CreatedAt:yyyy-MM-dd HH:mm}",
                "Confirm Restore",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                bool success = _registryBackup.RestoreBackup(selected);

                if (success)
                {
                    MessageBox.Show("Backup restored successfully.", "Success",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    _logger.LogInfo($"Restored backup: {selected.Name}");
                }
                else
                {
                    MessageBox.Show("Failed to restore backup.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (BackupsDataGrid.SelectedItem is not BackupEntry selected)
                return;

            var result = MessageBox.Show(
                "Are you sure you want to delete this backup?\n\n" +
                "This will permanently remove the backup file.",
                "Confirm Delete",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                bool success = _registryBackup.DeleteBackup(selected);

                if (success)
                {
                    LoadBackups();
                    _logger.LogInfo($"Deleted backup: {selected.Name}");
                }
                else
                {
                    MessageBox.Show("Failed to delete backup.", "Error",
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
