using SteamCleaner.Models;
using SteamCleaner.Services;
using SteamCleaner.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace SteamCleaner
{
    public partial class MainWindow : Window
    {
        private Logger _logger;
        private RegistryBackup _registryBackup;
        private AnticheatCleaner _cleaner;
        private CancellationTokenSource _cancellationTokenSource;
        private ProcessManager _processManager;
        private SystemRestoreManager _systemRestore;
        private StatisticsTracker _statisticsTracker;
        private ExclusionManager _exclusionManager;
        private EventLogCleaner _eventLogCleaner;
        private NetworkTraceCleaner _networkCleaner;
        private RecentFilesCleaner _recentFilesCleaner;
        private PrefetchAnalyzer _prefetchAnalyzer;
        private FileShredder _fileShredder;

        private readonly Dictionary<CleanerType, CheckBox> _categoryCheckBoxes;

        public MainWindow()
        {
            InitializeComponent();

            _categoryCheckBoxes = new Dictionary<CleanerType, CheckBox>
            {
                { CleanerType.Steam, SteamCheckBox },
                { CleanerType.Faceit, FaceitCheckBox },
                { CleanerType.Vanguard, VanguardCheckBox },
                { CleanerType.EAC, EACCheckBox },
                { CleanerType.BattlEye, BattlEyeCheckBox },
                { CleanerType.GenericWindows, GenericCheckBox }
            };

            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            CheckAdminPrivileges();
            InitializeServices();
            SetupLogHandler();
            LogStartupInfo();
        }

        private void CheckAdminPrivileges()
        {
            bool isAdmin = AdminHelper.IsRunningAsAdministrator();

            if (isAdmin)
            {
                AdminStatusText.Text = "ADMIN";
                AdminStatusText.Foreground = Brushes.White;
            }
            else
            {
                AdminStatusText.Text = "NO ADMIN";
                AdminStatusText.Foreground = Brushes.White;

                MessageBox.Show(
                    "This application requires Administrator privileges to clean registry keys and system folders.\n\n" +
                    "Please restart the application as Administrator.",
                    "Administrator Required",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                ScanButton.IsEnabled = false;
                CleanButton.IsEnabled = false;
                FullCleanButton.IsEnabled = false;
            }
        }

        private void InitializeServices()
        {
            _logger = new Logger();
            _registryBackup = new RegistryBackup(_logger);
            _cleaner = new AnticheatCleaner(_logger, _registryBackup, DryRunCheckBox.IsChecked == true);
            _processManager = new ProcessManager(_logger);
            _systemRestore = new SystemRestoreManager(_logger);
            _statisticsTracker = new StatisticsTracker(_logger);
            _exclusionManager = new ExclusionManager(_logger);
            _eventLogCleaner = new EventLogCleaner(_logger);
            _networkCleaner = new NetworkTraceCleaner(_logger);
            _recentFilesCleaner = new RecentFilesCleaner(_logger);
            _prefetchAnalyzer = new PrefetchAnalyzer(_logger);
            _fileShredder = new FileShredder(_logger, 3);
        }

        private void SetupLogHandler()
        {
            _logger.OnLogMessage += (message, level) =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    AppendLogMessage(message, level);
                });
            };
        }

        private void AppendLogMessage(string message, LogLevel level)
        {
            var brush = Logger.GetLogColor(level);
            var paragraph = new Paragraph(new Run(message) { Foreground = brush })
            {
                Margin = new Thickness(0, 2, 0, 2)
            };

            LogRichTextBox.Document.Blocks.Add(paragraph);
            LogRichTextBox.ScrollToEnd();
        }

        private void LogStartupInfo()
        {
            _logger.LogInfo("==============================================");
            _logger.LogInfo("Stars Spoofer Started");
            _logger.LogInfo($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _logger.LogInfo($"Admin: {AdminHelper.IsRunningAsAdministrator()}");
            _logger.LogInfo("==============================================");
        }

        private void SelectAllCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            SetAllCategories(true);
        }

        private void SelectAllCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            SetAllCategories(false);
        }

        private void SetAllCategories(bool selected)
        {
            foreach (var checkBox in _categoryCheckBoxes.Values)
            {
                checkBox.IsChecked = selected;
            }
        }

        private List<CleanerType> GetSelectedCategories()
        {
            return _categoryCheckBoxes
                .Where(kvp => kvp.Value.IsChecked == true)
                .Select(kvp => kvp.Key)
                .ToList();
        }

        private async void ScanButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = GetSelectedCategories();
            if (selected.Count == 0)
            {
                MessageBox.Show("Please select at least one category to scan.", "No Selection",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            await RunOperationAsync(selected, OperationType.Scan);
        }

        private async void CleanButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = GetSelectedCategories();
            if (selected.Count == 0)
            {
                MessageBox.Show("Please select at least one category to clean.", "No Selection",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"Are you sure you want to clean {selected.Count} selected categories?\n\n" +
                "This will delete files, registry keys, and other traces. A backup will be created for registry items.",
                "Confirm Clean",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                await RunOperationAsync(selected, OperationType.Clean);
            }
        }

        private async void FullCleanButton_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Are you sure you want to run a FULL CLEAN?\n\n" +
                "This will:\n" +
                "- Clean ALL categories (Steam, Faceit, Vanguard, EAC, BattlEye, Windows)\n" +
                "- Delete all trace files and registry keys\n" +
                "- Create backups of registry items\n\n" +
                "This action cannot be undone!",
                "Confirm Full Clean",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                SetAllCategories(true);
                await RunOperationAsync(_categoryCheckBoxes.Keys.ToList(), OperationType.Clean);
            }
        }

        private async Task RunOperationAsync(List<CleanerType> categories, OperationType operation)
        {
            SetUIEnabled(false);
            _cancellationTokenSource = new CancellationTokenSource();

            try
            {
                MainProgressBar.Maximum = categories.Count;
                MainProgressBar.Value = 0;

                var allResults = new List<CleanResult>();
                int current = 0;

                if (operation == OperationType.Clean && KillProcessesCheckBox.IsChecked == true)
                {
                    _logger.LogInfo("Checking for conflicting processes...");
                    await _processManager.KillAllConflictingProcessesAsync(true);
                }

                if (operation == OperationType.Clean && CreateRestorePointCheckBox.IsChecked == true)
                {
                    _logger.LogInfo("Creating system restore point...");
                    await _systemRestore.CreateRestorePointAsync("SteamCleaner Operation");
                }

                foreach (var category in categories)
                {
                    if (_cancellationTokenSource.Token.IsCancellationRequested)
                        break;

                    current++;
                    MainProgressBar.Value = current;
                    StatusText.Text = $"{operation}ing {category}... ({current}/{categories.Count})";
                    _logger.LogInfo($"Starting {operation.ToString().ToLower()} for {category}...");

                    if (operation == OperationType.Scan)
                    {
                        var scanResult = await _cleaner.ScanAsync(category, _cancellationTokenSource.Token);
                        LogScanResult(category, scanResult);
                    }
                    else
                    {
                        _cleaner = new AnticheatCleaner(_logger, _registryBackup, DryRunCheckBox.IsChecked == true);
                        var cleanResult = await _cleaner.CleanAsync(category, _cancellationTokenSource.Token);
                        allResults.Add(cleanResult);
                        LogCleanResult(category, cleanResult);
                    }
                }

                if (operation == OperationType.Clean && EventLogsCheckBox.IsChecked == true)
                {
                    _logger.LogInfo("Cleaning event logs...");
                    await _eventLogCleaner.ClearAnticheatEventsAsync();
                }

                if (operation == OperationType.Clean && NetworkTracesCheckBox.IsChecked == true)
                {
                    _logger.LogInfo("Cleaning network traces...");
                    await _networkCleaner.CleanAllAsync();
                }

                if (operation == OperationType.Clean && RecentFilesCheckBox.IsChecked == true)
                {
                    _logger.LogInfo("Cleaning recent files...");
                    await _recentFilesCleaner.CleanAllAsync();
                }

                if (operation == OperationType.Clean && PrefetchCheckBox.IsChecked == true)
                {
                    _logger.LogInfo("Analyzing prefetch...");
                    var prefetchResult = await _prefetchAnalyzer.AnalyzeAsync();
                    await _prefetchAnalyzer.DeleteGamingPrefetchAsync(prefetchResult);
                }

                if (operation == OperationType.Clean && ChangeMachineGuidCheckBox.IsChecked == true)
                {
                    _logger.LogWarning("Changing MachineGuid...");
                    var dummyResult = new CleanResult();
                    await _cleaner.ChangeMachineGuid(dummyResult, _cancellationTokenSource.Token);
                }

                StatusText.Text = $"{operation} complete. Processed {categories.Count} categories.";

                if (DryRunCheckBox.IsChecked == true)
                {
                    _logger.LogWarning("DRY RUN completed. No actual changes were made.");
                }
                else if (operation == OperationType.Clean)
                {
                    int totalDeleted = allResults.Sum(r => r.FilesDeleted + r.FoldersDeleted + r.FoldersCleaned);
                    int registryDeleted = allResults.Sum(r => r.RegistryKeysDeleted + r.RegistryValuesDeleted);
                    _logger.LogInfo($"Operation complete. Items deleted: {totalDeleted}, Registry items: {registryDeleted}");
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("Operation was cancelled.");
                StatusText.Text = "Cancelled.";
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Operation failed");
                StatusText.Text = "Error occurred.";
            }
            finally
            {
                SetUIEnabled(true);
                MainProgressBar.Value = 0;
            }
        }

        private void LogScanResult(CleanerType category, ScanResult result)
        {
            _logger.LogInfo($"[{category}] Scan complete:");
            _logger.LogInfo($"  Files found: {result.Files.Count}");
            _logger.LogInfo($"  Folders found: {result.Folders.Count}");
            _logger.LogInfo($"  Registry keys found: {result.RegistryKeys.Count}");

            foreach (var file in result.Files.Take(10))
            {
                _logger.LogInfo($"  - {file.Path}");
            }
            if (result.Files.Count > 10)
            {
                _logger.LogInfo($"  ... and {result.Files.Count - 10} more files");
            }
        }

        private void LogCleanResult(CleanerType category, CleanResult result)
        {
            _logger.LogInfo($"[{category}] Clean complete:");
            _logger.LogInfo($"  Files deleted: {result.FilesDeleted}");
            _logger.LogInfo($"  Folders deleted: {result.FoldersDeleted}");
            _logger.LogInfo($"  Registry keys deleted: {result.RegistryKeysDeleted}");
            _logger.LogInfo($"  Registry values deleted: {result.RegistryValuesDeleted}");

            if (result.Errors.Any())
            {
                _logger.LogWarning($"  Errors: {result.Errors.Count}");
                foreach (var error in result.Errors.Take(3))
                {
                    _logger.LogError($"  - {error}");
                }
            }
        }

        private void SetUIEnabled(bool enabled)
        {
            ScanButton.IsEnabled = enabled;
            CleanButton.IsEnabled = enabled;
            FullCleanButton.IsEnabled = enabled;
            BackupManagerButton.IsEnabled = enabled;
            ProcessManagerButton.IsEnabled = enabled;
            ExclusionsButton.IsEnabled = enabled;
            StatisticsButton.IsEnabled = enabled;
            SelectAllCheckBox.IsEnabled = enabled;

            foreach (var checkBox in _categoryCheckBoxes.Values)
            {
                checkBox.IsEnabled = enabled;
            }
        }

        private void BackupManagerButton_Click(object sender, RoutedEventArgs e)
        {
            var backupWindow = new BackupManagerWindow(_registryBackup, _logger);
            backupWindow.ShowDialog();
        }

        private void CopyMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (LogRichTextBox.Selection.IsEmpty)
            {
                var textRange = new TextRange(LogRichTextBox.Document.ContentStart, LogRichTextBox.Document.ContentEnd);
                Clipboard.SetText(textRange.Text);
            }
            else
            {
                var textRange = new TextRange(LogRichTextBox.Selection.Start, LogRichTextBox.Selection.End);
                Clipboard.SetText(textRange.Text);
            }
        }

        private void ClearLogMenuItem_Click(object sender, RoutedEventArgs e)
        {
            LogRichTextBox.Document.Blocks.Clear();
        }

        private void SaveLogMenuItem_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var logPath = _logger.GetLogFilePath();
                if (File.Exists(logPath))
                {
                    System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{logPath}\"");
                }
                else
                {
                    _logger.LogError("Log file not found.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Failed to open log file location");
            }
        }

        private void ProcessManagerButton_Click(object sender, RoutedEventArgs e)
        {
            var processWindow = new ProcessManagerWindow(_processManager, _logger);
            processWindow.ShowDialog();
        }

        private void ExclusionsButton_Click(object sender, RoutedEventArgs e)
        {
            var exclusionsWindow = new ExclusionManagerWindow(_exclusionManager, _logger);
            exclusionsWindow.ShowDialog();
        }

        private void StatisticsButton_Click(object sender, RoutedEventArgs e)
        {
            var statsWindow = new StatisticsWindow(_statisticsTracker, _logger);
            statsWindow.ShowDialog();
        }

        private void CreditsButton_Click(object sender, RoutedEventArgs e)
        {
            var creditsWindow = new CreditsWindow();
            creditsWindow.ShowDialog();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            _cancellationTokenSource?.Cancel();
            base.OnClosing(e);
        }
    }

    public enum OperationType
    {
        Scan,
        Clean
    }
}