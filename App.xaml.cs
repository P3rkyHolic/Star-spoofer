using SteamCleaner.Services;
using SteamCleaner.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace SteamCleaner
{
    public partial class App : Application
    {
        private static Mutex _mutex;
        private CommandLineOptions _options;
        private Logger _logger;
        private StatisticsTracker _statistics;

        protected override void OnStartup(StartupEventArgs e)
        {
            const string mutexName = "StarsSpoofer_SingleInstance_Mutex";
            bool createdNew;

            _mutex = new Mutex(true, mutexName, out createdNew);

            if (!createdNew)
            {
                MessageBox.Show("Stars Spoofer is already running.", "Already Running",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }

            base.OnStartup(e);

            var parser = new CommandLineParser();
            _options = parser.Parse(e.Args);

            if (_options.ShowHelp)
            {
                ShowConsole();
                Console.WriteLine(parser.GetHelpText());
                Shutdown(0);
                return;
            }

            if (_options.Silent || _options.Clean || _options.ScanOnly || _options.FullClean)
            {
                // Command-line mode
                ShowConsole();
                RunCommandLineMode().Wait();
                Shutdown(0);
                return;
            }

            // GUI mode - show main window
            MainWindow = new MainWindow();
            MainWindow.Show();
        }

        private async Task RunCommandLineMode()
        {
            _logger = new Logger();
            _statistics = new StatisticsTracker(_logger);

            Console.WriteLine("Stars Spoofer - Command Line Mode");
            Console.WriteLine("==============================================");
            Console.WriteLine();

            // Check admin
            if (!AdminHelper.IsRunningAsAdministrator())
            {
                Console.WriteLine("ERROR: Administrator privileges required!");
                _logger.LogError("Command-line mode requires administrator privileges");
                return;
            }

            var registryBackup = new RegistryBackup(_logger);
            var exclusionManager = new ExclusionManager(_logger, _options.ExclusionFile);
            var cleaner = new AnticheatCleaner(_logger, registryBackup, _options.DryRun);
            var processManager = new ProcessManager(_logger);
            var systemRestore = new SystemRestoreManager(_logger);

            try
            {
                // Kill processes if requested
                if (_options.KillProcesses)
                {
                    Console.WriteLine("Checking for conflicting processes...");
                    var killResult = await processManager.KillAllConflictingProcessesAsync(true);
                    Console.WriteLine($"Terminated {killResult.Killed.Count} process(es)");
                }

                // Create restore point if requested
                if (_options.CreateRestorePoint)
                {
                    Console.WriteLine("Creating system restore point...");
                    bool restoreCreated = await systemRestore.CreateRestorePointAsync(
                        _options.FullClean ? "Full Clean" : "Clean Operation");
                    Console.WriteLine(restoreCreated ? "Restore point created" : "Failed to create restore point");
                }

                // Determine categories
                var categories = GetCategoriesFromOptions();
                if (!categories.Any())
                {
                    Console.WriteLine("ERROR: No cleaning categories specified. Use --help for usage.");
                    return;
                }

                // Run operation
                Console.WriteLine($"Starting {(_options.DryRun ? "DRY RUN" : "CLEANING")}...");
                Console.WriteLine($"Categories: {string.Join(", ", categories)}");
                Console.WriteLine();

                var session = new CleaningSession
                {
                    CategoriesCleaned = categories.Select(c => c.ToString()).ToList(),
                    WasDryRun = _options.DryRun,
                    WasFullClean = _options.FullClean
                };

                var stopwatch = Stopwatch.StartNew();

                foreach (var category in categories)
                {
                    Console.WriteLine($"Processing {category}...");

                    if (_options.ScanOnly)
                    {
                        var scanResult = await cleaner.ScanAsync(category);
                        Console.WriteLine($"  Found: {scanResult.Files.Count} files, {scanResult.RegistryKeys.Count} registry keys");
                    }
                    else
                    {
                        var cleanResult = await cleaner.CleanAsync(category);
                        Console.WriteLine($"  Deleted: {cleanResult.FilesDeleted} files, {cleanResult.RegistryKeysDeleted} registry keys");

                        session.FilesDeleted += cleanResult.FilesDeleted;
                        session.RegistryKeysDeleted += cleanResult.RegistryKeysDeleted;
                        session.Errors += cleanResult.Errors.Count;
                    }
                }

                // Advanced cleaning options
                if (!_options.ScanOnly)
                {
                    if (_options.CleanEventLogs)
                    {
                        Console.WriteLine("Cleaning event logs...");
                        var eventLogCleaner = new EventLogCleaner(_logger);
                        await eventLogCleaner.ClearAnticheatEventsAsync();
                    }

                    if (_options.CleanNetworkTraces)
                    {
                        Console.WriteLine("Cleaning network traces...");
                        var networkCleaner = new NetworkTraceCleaner(_logger);
                        await networkCleaner.CleanAllAsync();
                    }

                    if (_options.CleanRecentFiles)
                    {
                        Console.WriteLine("Cleaning recent files...");
                        var recentCleaner = new RecentFilesCleaner(_logger);
                        await recentCleaner.CleanAllAsync();
                    }

                    if (_options.ChangeMachineGuid)
                    {
                        Console.WriteLine("Changing MachineGuid...");
                        var dummyResult = new CleanResult();
                        await cleaner.ChangeMachineGuid(dummyResult, CancellationToken.None);
                    }

                    if (_options.AnalyzePrefetch)
                    {
                        Console.WriteLine("Analyzing prefetch...");
                        var prefetchAnalyzer = new PrefetchAnalyzer(_logger);
                        var prefetchResult = await prefetchAnalyzer.AnalyzeAsync();
                        Console.WriteLine($"  Found {prefetchResult.GamingRelated.Count} gaming-related prefetch files");
                        await prefetchAnalyzer.DeleteGamingPrefetchAsync(prefetchResult);
                    }
                }

                stopwatch.Stop();
                session.Duration = stopwatch.Elapsed;

                Console.WriteLine();
                Console.WriteLine("==============================================");
                Console.WriteLine($"Operation complete in {stopwatch.Elapsed.TotalSeconds:F1}s");

                if (!_options.DryRun && !_options.ScanOnly)
                {
                    _statistics.RecordCleaning(session);
                    Console.WriteLine($"Files deleted: {session.FilesDeleted:N0}");
                    Console.WriteLine($"Registry keys deleted: {session.RegistryKeysDeleted:N0}");
                }

                if (_options.DryRun)
                {
                    Console.WriteLine("[DRY RUN - No actual changes were made]");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ERROR: {ex.Message}");
                _logger.LogException(ex, "Command-line operation failed");
            }
        }

        private List<Models.CleanerType> GetCategoriesFromOptions()
        {
            var categories = new List<Models.CleanerType>();

            if (_options.FullClean || _options.CleanSteam) categories.Add(Models.CleanerType.Steam);
            if (_options.FullClean || _options.CleanFaceit) categories.Add(Models.CleanerType.Faceit);
            if (_options.FullClean || _options.CleanVanguard) categories.Add(Models.CleanerType.Vanguard);
            if (_options.FullClean || _options.CleanEAC) categories.Add(Models.CleanerType.EAC);
            if (_options.FullClean || _options.CleanBattlEye) categories.Add(Models.CleanerType.BattlEye);
            if (_options.FullClean || _options.CleanGenericWindows) categories.Add(Models.CleanerType.GenericWindows);

            return categories;
        }

        private void ShowConsole()
        {
            if (Environment.UserInteractive)
            {
                AllocConsole();
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool AllocConsole();
    }
}
