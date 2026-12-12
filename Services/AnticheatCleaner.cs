using Microsoft.Win32;
using SteamCleaner.Models;
using SteamCleaner.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class AnticheatCleaner
    {
        private readonly Logger _logger;
        private readonly RegistryBackup _registryBackup;
        private readonly bool _dryRun;

        public AnticheatCleaner(Logger logger, RegistryBackup registryBackup, bool dryRun = false)
        {
            _logger = logger;
            _registryBackup = registryBackup;
            _dryRun = dryRun;
        }

        public async Task<ScanResult> ScanAsync(CleanerType type, CancellationToken cancellationToken = default)
        {
            var result = new ScanResult { Type = type };

            try
            {
                switch (type)
                {
                    case CleanerType.Steam:
                        await ScanSteamAsync(result, cancellationToken);
                        break;
                    case CleanerType.Faceit:
                        await ScanFaceitAsync(result, cancellationToken);
                        break;
                    case CleanerType.Vanguard:
                        await ScanVanguardAsync(result, cancellationToken);
                        break;
                    case CleanerType.EAC:
                        await ScanEACAsync(result, cancellationToken);
                        break;
                    case CleanerType.BattlEye:
                        await ScanBattlEyeAsync(result, cancellationToken);
                        break;
                    case CleanerType.GenericWindows:
                        await ScanGenericAsync(result, cancellationToken);
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, $"Scan failed for {type}");
            }

            return result;
        }

        public async Task<CleanResult> CleanAsync(CleanerType type, CancellationToken cancellationToken = default)
        {
            var result = new CleanResult { Type = type };

            if (_dryRun)
            {
                _logger.LogWarning($"DRY RUN: Simulating cleaning for {type}");
            }

            try
            {
                switch (type)
                {
                    case CleanerType.Steam:
                        await CleanSteamAsync(result, cancellationToken);
                        break;
                    case CleanerType.Faceit:
                        await CleanFaceitAsync(result, cancellationToken);
                        break;
                    case CleanerType.Vanguard:
                        await CleanVanguardAsync(result, cancellationToken);
                        break;
                    case CleanerType.EAC:
                        await CleanEACAsync(result, cancellationToken);
                        break;
                    case CleanerType.BattlEye:
                        await CleanBattlEyeAsync(result, cancellationToken);
                        break;
                    case CleanerType.GenericWindows:
                        await CleanGenericAsync(result, cancellationToken);
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, $"Clean failed for {type}");
                result.Errors.Add(ex.Message);
            }

            return result;
        }

        #region Steam Cleaning

        private async Task ScanSteamAsync(ScanResult result, CancellationToken cancellationToken)
        {
            var folders = new List<(string Path, string Description)>
            {
                (@"%ProgramFiles(x86)%\Steam\appcache", "Steam App Cache"),
                (@"%ProgramFiles(x86)%\Steam\config", "Steam Config"),
                (@"%ProgramFiles(x86)%\Steam\logs", "Steam Logs"),
                (@"%ProgramFiles(x86)%\Steam\dumps", "Steam Crash Dumps"),
                (@"%LocalAppData%\Steam\htmlcache", "Steam HTML Cache"),
                (@"%AppData%\Steam", "Steam AppData"),
            };

            foreach (var (path, desc) in folders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(path);
                if (Directory.Exists(expanded))
                {
                    var files = FileSystemHelper.EnumerateFilesSafe(expanded);
                    result.Files.AddRange(files.Select(f => new FileEntry { Path = f, Description = desc }));
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var regKeys = new List<(string Path, RegistryHive Hive)>
            {
                (@"Software\Valve\Steam", RegistryHive.CurrentUser),
            };

            foreach (var (path, hive) in regKeys)
            {
                try
                {
                    using var key = hive == RegistryHive.CurrentUser
                        ? Registry.CurrentUser.OpenSubKey(path)
                        : Registry.LocalMachine.OpenSubKey(path);

                    if (key != null)
                    {
                        result.RegistryKeys.Add(new RegistryEntry { Path = $"{hive}\\{path}", Hive = hive });
                    }
                }
                catch { }
            }

            await Task.CompletedTask;
        }

        private async Task CleanSteamAsync(CleanResult result, CancellationToken cancellationToken)
        {
            var folders = new Dictionary<string, string>
            {
                [@"%ProgramFiles(x86)%\Steam\appcache"] = "Steam App Cache",
                [@"%ProgramFiles(x86)%\Steam\logs"] = "Steam Logs",
                [@"%ProgramFiles(x86)%\Steam\dumps"] = "Steam Crash Dumps",
                [@"%LocalAppData%\Steam\htmlcache"] = "Steam HTML Cache",
            };

            foreach (var (path, desc) in folders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(path);
                if (Directory.Exists(expanded))
                {
                    if (!_dryRun)
                    {
                        if (FileSystemHelper.DeleteDirectoryContentsSafe(expanded))
                        {
                            _logger.LogDeleted($"Cleaned {desc}: {expanded}");
                            result.FilesDeleted++;
                        }
                    }
                    else
                    {
                        _logger.LogInfo($"[DRY RUN] Would clean {desc}: {expanded}");
                    }
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var configPath = FileSystemHelper.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Steam\config");
            if (Directory.Exists(configPath) && !_dryRun)
            {
                foreach (var file in Directory.EnumerateFiles(configPath, "*.vdf"))
                {
                    try
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                        File.Delete(file);
                        _logger.LogDeleted($"Deleted config file: {file}");
                        result.FilesDeleted++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError($"Failed to delete {file}: {ex.Message}");
                        result.Errors.Add(ex.Message);
                    }
                }
            }

            await CleanRegistryKey(@"Software\Valve\Steam", RegistryHive.CurrentUser, result, cancellationToken);
            await CleanRegistryValue(@"Software\Valve\Steam", "LastGamePlayed", RegistryHive.CurrentUser, result, cancellationToken);
            await CleanRegistryValue(@"Software\Valve\Steam", "LastLoginTime", RegistryHive.CurrentUser, result, cancellationToken);
            await CleanRegistryValue(@"Software\Valve\Steam", "RememberPassword", RegistryHive.CurrentUser, result, cancellationToken);

            await Task.CompletedTask;
        }

        #endregion

        #region Faceit Cleaning

        private async Task ScanFaceitAsync(ScanResult result, CancellationToken cancellationToken)
        {
            var folders = new List<string>
            {
                @"%ProgramData%\FACEIT",
                @"%LocalAppData%\FACEIT",
                @"%AppData%\FACEIT",
                @"%ProgramFiles(x86)%\FACEIT",
                @"%Temp%\FACEIT*",
            };

            foreach (var folder in folders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(folder);
                if (expanded.Contains("*"))
                {
                    var parent = Path.GetDirectoryName(expanded.Replace("*", ""));
                    var pattern = Path.GetFileName(expanded);
                    if (Directory.Exists(parent))
                    {
                        var matching = Directory.EnumerateDirectories(parent, pattern);
                        result.Folders.AddRange(matching);
                    }
                }
                else if (Directory.Exists(expanded))
                {
                    var files = FileSystemHelper.EnumerateFilesSafe(expanded);
                    result.Files.AddRange(files.Select(f => new FileEntry { Path = f, Description = "Faceit" }));
                    result.Folders.Add(expanded);
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            await Task.CompletedTask;
        }

        private async Task CleanFaceitAsync(CleanResult result, CancellationToken cancellationToken)
        {
            var folders = new List<string>
            {
                @"%ProgramData%\FACEIT",
                @"%LocalAppData%\FACEIT",
                @"%AppData%\FACEIT",
            };

            foreach (var folder in folders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(folder);
                if (Directory.Exists(expanded))
                {
                    if (!_dryRun)
                    {
                        if (FileSystemHelper.DeleteDirectorySafe(expanded, true))
                        {
                            _logger.LogDeleted($"Deleted Faceit folder: {expanded}");
                            result.FoldersDeleted++;
                        }
                    }
                    else
                    {
                        _logger.LogInfo($"[DRY RUN] Would delete Faceit folder: {expanded}");
                    }
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var tempFiles = FileSystemHelper.EnumerateFilesSafe(Path.GetTempPath(), "FACEIT*");
            foreach (var file in tempFiles)
            {
                if (!_dryRun)
                {
                    if (FileSystemHelper.DeleteFileSafe(file))
                    {
                        _logger.LogDeleted($"Deleted Faceit temp file: {file}");
                        result.FilesDeleted++;
                    }
                }
                else
                {
                    _logger.LogInfo($"[DRY RUN] Would delete Faceit temp file: {file}");
                }
            }

            var pfFolder = FileSystemHelper.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\FACEIT");
            if (Directory.Exists(pfFolder) && !_dryRun)
            {
                var logFiles = FileSystemHelper.EnumerateFilesSafe(pfFolder, "*.log");
                foreach (var log in logFiles)
                {
                    if (FileSystemHelper.DeleteFileSafe(log))
                    {
                        _logger.LogDeleted($"Deleted Faceit log: {log}");
                        result.FilesDeleted++;
                    }
                }
            }

            var regKeys = new List<(string Path, RegistryHive Hive)>
            {
                (@"SOFTWARE\FACEIT", RegistryHive.LocalMachine),
                (@"SOFTWARE\FACEIT", RegistryHive.CurrentUser),
                (@"SOFTWARE\WOW6432Node\FACEIT", RegistryHive.LocalMachine),
            };

            foreach (var (path, hive) in regKeys)
            {
                await CleanRegistryKey(path, hive, result, cancellationToken);
            }

            await Task.CompletedTask;
        }

        #endregion

        #region Vanguard Cleaning

        private async Task ScanVanguardAsync(ScanResult result, CancellationToken cancellationToken)
        {
            var folders = new List<string>
            {
                @"%ProgramData%\Riot Games",
                @"%LocalAppData%\Riot Games",
                @"%AppData%\Riot Games",
                @"%ProgramFiles%\Riot Vanguard\Logs",
            };

            foreach (var folder in folders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(folder);
                if (Directory.Exists(expanded))
                {
                    var files = FileSystemHelper.EnumerateFilesSafe(expanded, "*.log");
                    result.Files.AddRange(files.Select(f => new FileEntry { Path = f, Description = "Vanguard" }));
                    result.Folders.Add(expanded);
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            await Task.CompletedTask;
        }

        private async Task CleanVanguardAsync(CleanResult result, CancellationToken cancellationToken)
        {
            var logFolders = new List<string>
            {
                @"%ProgramFiles%\Riot Vanguard\Logs",
                @"%LocalAppData%\Riot Games\Logs",
                @"%ProgramData%\Riot Games\Logs",
            };

            foreach (var folder in logFolders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(folder);
                if (Directory.Exists(expanded))
                {
                    if (!_dryRun)
                    {
                        if (FileSystemHelper.DeleteDirectoryContentsSafe(expanded))
                        {
                            _logger.LogDeleted($"Cleaned Vanguard logs: {expanded}");
                            result.FoldersCleaned++;
                        }
                    }
                    else
                    {
                        _logger.LogInfo($"[DRY RUN] Would clean Vanguard logs: {expanded}");
                    }
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var crashPath = @"C:\Windows\LiveKernelReports\Vanguard";
            if (Directory.Exists(crashPath))
            {
                var dumps = FileSystemHelper.EnumerateFilesSafe(crashPath, "*.dmp");
                foreach (var dump in dumps)
                {
                    if (!_dryRun)
                    {
                        if (FileSystemHelper.DeleteFileSafe(dump))
                        {
                            _logger.LogDeleted($"Deleted Vanguard crash dump: {dump}");
                            result.FilesDeleted++;
                        }
                    }
                    else
                    {
                        _logger.LogInfo($"[DRY RUN] Would delete Vanguard crash dump: {dump}");
                    }
                }
            }

            var appDataPaths = new List<string>
            {
                @"%LocalAppData%\Riot Games",
                @"%AppData%\Riot Games",
            };

            foreach (var path in appDataPaths)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(path);
                if (Directory.Exists(expanded) && !_dryRun)
                {
                    var files = FileSystemHelper.EnumerateFilesSafe(expanded, "*.log")
                        .Concat(FileSystemHelper.EnumerateFilesSafe(expanded, "*cache*"));
                    foreach (var file in files)
                    {
                        if (FileSystemHelper.DeleteFileSafe(file))
                        {
                            _logger.LogDeleted($"Deleted: {file}");
                            result.FilesDeleted++;
                        }
                    }
                }
            }

            await CleanRegistryKey(@"SOFTWARE\Riot Games\Vanguard", RegistryHive.LocalMachine, result, cancellationToken);
            await CleanRegistryKey(@"SOFTWARE\Riot Games", RegistryHive.CurrentUser, result, cancellationToken);

            await Task.CompletedTask;
        }

        #endregion

        #region EAC Cleaning

        private async Task ScanEACAsync(ScanResult result, CancellationToken cancellationToken)
        {
            var folders = new List<string>
            {
                @"%ProgramFiles(x86)%\EasyAntiCheat",
                @"%ProgramData%\EasyAntiCheat",
                @"%LocalAppData%\EasyAntiCheat",
            };

            foreach (var folder in folders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(folder);
                if (Directory.Exists(expanded))
                {
                    var files = FileSystemHelper.EnumerateFilesSafe(expanded);
                    result.Files.AddRange(files.Select(f => new FileEntry { Path = f, Description = "EAC" }));
                    result.Folders.Add(expanded);
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var crashDumps = FileSystemHelper.EnumerateFilesSafe(
                FileSystemHelper.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\CrashDumps"), "*EAC*");
            result.Files.AddRange(crashDumps.Select(f => new FileEntry { Path = f, Description = "EAC Crash Dump" }));

            await Task.CompletedTask;
        }

        private async Task CleanEACAsync(CleanResult result, CancellationToken cancellationToken)
        {
            var folders = new List<string>
            {
                @"%ProgramFiles(x86)%\EasyAntiCheat",
                @"%ProgramData%\EasyAntiCheat",
                @"%LocalAppData%\EasyAntiCheat",
            };

            foreach (var folder in folders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(folder);
                if (Directory.Exists(expanded))
                {
                    if (!_dryRun)
                    {
                        var filesToDelete = FileSystemHelper.EnumerateFilesSafe(expanded, "*.log")
                            .Concat(FileSystemHelper.EnumerateFilesSafe(expanded, "*.cert"))
                            .Concat(FileSystemHelper.EnumerateFilesSafe(expanded, "*.dat"))
                            .Concat(FileSystemHelper.EnumerateFilesSafe(expanded, "*.old"));

                        foreach (var file in filesToDelete)
                        {
                            if (FileSystemHelper.DeleteFileSafe(file))
                            {
                                _logger.LogDeleted($"Deleted EAC file: {file}");
                                result.FilesDeleted++;
                            }
                        }
                    }
                    else
                    {
                        _logger.LogInfo($"[DRY RUN] Would clean EAC folder: {expanded}");
                    }
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var crashDumps = FileSystemHelper.EnumerateFilesSafe(
                FileSystemHelper.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\CrashDumps"), "*EAC*");
            foreach (var dump in crashDumps)
            {
                if (!_dryRun)
                {
                    if (FileSystemHelper.DeleteFileSafe(dump))
                    {
                        _logger.LogDeleted($"Deleted EAC crash dump: {dump}");
                        result.FilesDeleted++;
                    }
                }
                else
                {
                    _logger.LogInfo($"[DRY RUN] Would delete EAC crash dump: {dump}");
                }
            }

            await CleanRegistryKey(@"SOFTWARE\EasyAntiCheat", RegistryHive.LocalMachine, result, cancellationToken);
            await CleanRegistryKey(@"SYSTEM\CurrentControlSet\Services\EasyAntiCheat", RegistryHive.LocalMachine, result, cancellationToken);
            await CleanRegistryKey(@"SYSTEM\CurrentControlSet\Services\EasyAntiCheat_EOS", RegistryHive.LocalMachine, result, cancellationToken);

            await Task.CompletedTask;
        }

        #endregion

        #region BattlEye Cleaning

        private async Task ScanBattlEyeAsync(ScanResult result, CancellationToken cancellationToken)
        {
            var folders = new List<string>
            {
                @"%ProgramData%\BattlEye",
                @"%LocalAppData%\BattlEye",
            };

            foreach (var folder in folders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(folder);
                if (Directory.Exists(expanded))
                {
                    var files = FileSystemHelper.EnumerateFilesSafe(expanded);
                    result.Files.AddRange(files.Select(f => new FileEntry { Path = f, Description = "BattlEye" }));
                    result.Folders.Add(expanded);
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var gamePaths = new List<string>
            {
                @"%ProgramFiles(x86)%\Steam\steamapps\common\PUBG\BattlEye\Logs",
                @"%ProgramFiles(x86)%\Steam\steamapps\common\Arma 3\BattlEye",
                @"%ProgramFiles(x86)%\Steam\steamapps\common\Rainbow Six Siege\BattlEye",
            };

            foreach (var path in gamePaths)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(path);
                if (Directory.Exists(expanded))
                {
                    var files = FileSystemHelper.EnumerateFilesSafe(expanded, "*.log");
                    result.Files.AddRange(files.Select(f => new FileEntry { Path = f, Description = "BattlEye Game Logs" }));
                }
            }

            await Task.CompletedTask;
        }

        private async Task CleanBattlEyeAsync(CleanResult result, CancellationToken cancellationToken)
        {
            var folders = new List<string>
            {
                @"%ProgramData%\BattlEye",
                @"%LocalAppData%\BattlEye",
            };

            foreach (var folder in folders)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(folder);
                if (Directory.Exists(expanded))
                {
                    if (!_dryRun)
                    {
                        if (FileSystemHelper.DeleteDirectorySafe(expanded, true))
                        {
                            _logger.LogDeleted($"Deleted BattlEye folder: {expanded}");
                            result.FoldersDeleted++;
                        }
                    }
                    else
                    {
                        _logger.LogInfo($"[DRY RUN] Would delete BattlEye folder: {expanded}");
                    }
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var gamePaths = new List<string>
            {
                @"%ProgramFiles(x86)%\Steam\steamapps\common\PUBG\BattlEye\Logs",
                @"%ProgramFiles(x86)%\Steam\steamapps\common\Arma 3\BattlEye",
                @"%ProgramFiles(x86)%\Steam\steamapps\common\Rainbow Six Siege\BattlEye",
            };

            foreach (var path in gamePaths)
            {
                var expanded = FileSystemHelper.ExpandEnvironmentVariables(path);
                if (Directory.Exists(expanded))
                {
                    if (!_dryRun)
                    {
                        var logs = FileSystemHelper.EnumerateFilesSafe(expanded, "*.log");
                        foreach (var log in logs)
                        {
                            if (FileSystemHelper.DeleteFileSafe(log))
                            {
                                _logger.LogDeleted($"Deleted BattlEye log: {log}");
                                result.FilesDeleted++;
                            }
                        }
                    }
                    else
                    {
                        _logger.LogInfo($"[DRY RUN] Would clean BattlEye logs in: {expanded}");
                    }
                }
            }

            await CleanRegistryKey(@"SYSTEM\CurrentControlSet\Services\BEService", RegistryHive.LocalMachine, result, cancellationToken);
            await CleanRegistryKey(@"SOFTWARE\BattlEye", RegistryHive.LocalMachine, result, cancellationToken);

            await Task.CompletedTask;
        }

        #endregion

        #region Generic Windows Cleaning

        private async Task ScanGenericAsync(ScanResult result, CancellationToken cancellationToken)
        {
            var prefetchPath = @"C:\Windows\Prefetch";
            if (Directory.Exists(prefetchPath))
            {
                var files = FileSystemHelper.EnumerateFilesSafe(prefetchPath, "*.pf");
                result.Files.AddRange(files.Select(f => new FileEntry { Path = f, Description = "Prefetch" }));
            }

            var tempPaths = new List<string>
            {
                Path.GetTempPath(),
                @"C:\Windows\Temp",
            };

            foreach (var temp in tempPaths)
            {
                if (Directory.Exists(temp))
                {
                    var files = FileSystemHelper.EnumerateFilesSafe(temp);
                    result.Files.AddRange(files.Where(f => File.GetLastWriteTime(f) < DateTime.Now.AddDays(-1))
                        .Select(f => new FileEntry { Path = f, Description = "Temp File" }));
                }
            }

            var thumbCache = FileSystemHelper.ExpandEnvironmentVariables(@"%LocalAppData%\Microsoft\Windows\Explorer");
            if (Directory.Exists(thumbCache))
            {
                var files = FileSystemHelper.EnumerateFilesSafe(thumbCache, "thumbcache_*.db");
                result.Files.AddRange(files.Select(f => new FileEntry { Path = f, Description = "Thumbnail Cache" }));
            }

            var regKeys = new List<string>
            {
                @"SOFTWARE\Microsoft\Cryptography\MachineGuid",
                @"SYSTEM\CurrentControlSet\Control\IDConfigDB\Hardware Profiles\0001\HwProfileGuid",
            };

            foreach (var key in regKeys)
            {
                try
                {
                    using var regKey = Registry.LocalMachine.OpenSubKey(Path.GetDirectoryName(key));
                    if (regKey?.GetValue(Path.GetFileName(key)) != null)
                    {
                        result.RegistryKeys.Add(new RegistryEntry
                        {
                            Path = $"HKLM\\{key}",
                            Hive = RegistryHive.LocalMachine
                        });
                    }
                }
                catch { }
            }

            await Task.CompletedTask;
        }

        private async Task CleanGenericAsync(CleanResult result, CancellationToken cancellationToken)
        {
            var prefetchPath = @"C:\Windows\Prefetch";
            if (Directory.Exists(prefetchPath))
            {
                if (!_dryRun)
                {
                    var files = FileSystemHelper.EnumerateFilesSafe(prefetchPath, "*.pf");
                    foreach (var file in files)
                    {
                        if (FileSystemHelper.DeleteFileSafe(file))
                        {
                            _logger.LogDeleted($"Deleted prefetch: {Path.GetFileName(file)}");
                            result.FilesDeleted++;
                        }
                    }
                }
                else
                {
                    _logger.LogInfo($"[DRY RUN] Would clean prefetch folder");
                }
            }
            cancellationToken.ThrowIfCancellationRequested();

            var tempPaths = new List<string>
            {
                Path.GetTempPath(),
                @"C:\Windows\Temp",
            };

            foreach (var temp in tempPaths)
            {
                if (Directory.Exists(temp))
                {
                    if (!_dryRun)
                    {
                        var files = FileSystemHelper.EnumerateFilesSafe(temp)
                            .Where(f => File.GetLastWriteTime(f) < DateTime.Now.AddDays(-1));
                        foreach (var file in files)
                        {
                            try
                            {
                                File.SetAttributes(file, FileAttributes.Normal);
                                File.Delete(file);
                                _logger.LogDeleted($"Deleted temp: {Path.GetFileName(file)}");
                                result.FilesDeleted++;
                            }
                            catch { }
                        }
                    }
                    else
                    {
                        _logger.LogInfo($"[DRY RUN] Would clean temp files in: {temp}");
                    }
                }
            }

            var thumbCache = FileSystemHelper.ExpandEnvironmentVariables(@"%LocalAppData%\Microsoft\Windows\Explorer");
            if (Directory.Exists(thumbCache) && !_dryRun)
            {
                var files = FileSystemHelper.EnumerateFilesSafe(thumbCache, "thumbcache_*.db");
                foreach (var file in files)
                {
                    if (FileSystemHelper.DeleteFileSafe(file))
                    {
                        _logger.LogDeleted($"Deleted thumbnail cache: {Path.GetFileName(file)}");
                        result.FilesDeleted++;
                    }
                }
            }

            await Task.CompletedTask;
        }

        public async Task<bool> ChangeMachineGuid(CleanResult result, CancellationToken cancellationToken)
        {
            try
            {
                var machineGuidPath = @"SOFTWARE\Microsoft\Cryptography";
                var valueName = "MachineGuid";

                using var key = Registry.LocalMachine.OpenSubKey(machineGuidPath);
                var currentValue = key?.GetValue(valueName)?.ToString();

                if (currentValue != null && !_dryRun)
                {
                    _registryBackup.BackupRegistryValue($"HKLM\\{machineGuidPath}", valueName, currentValue, RegistryValueKind.String);

                    var newGuid = Guid.NewGuid().ToString("B");
                    using var writeKey = Registry.LocalMachine.OpenSubKey(machineGuidPath, true);
                    writeKey?.SetValue(valueName, newGuid);

                    _logger.LogDeleted($"Changed MachineGuid: {currentValue} -> {newGuid}");
                    result.RegistryKeysModified++;
                    return true;
                }
                else if (_dryRun)
                {
                    _logger.LogInfo($"[DRY RUN] Would change MachineGuid to new random GUID");
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Failed to change MachineGuid");
                result.Errors.Add(ex.Message);
            }

            return false;
        }

        #endregion

        #region Helpers

        private async Task CleanRegistryKey(string path, RegistryHive hive, CleanResult result, CancellationToken cancellationToken)
        {
            try
            {
                RegistryKey baseKey = hive switch
                {
                    RegistryHive.CurrentUser => Registry.CurrentUser,
                    RegistryHive.LocalMachine => Registry.LocalMachine,
                    _ => null
                };

                if (baseKey == null) return;

                using var checkKey = baseKey.OpenSubKey(path);
                if (checkKey == null) return;

                if (!_dryRun)
                {
                    _registryBackup.BackupRegistryKey($"{hive}\\{path}", hive);

                    baseKey.DeleteSubKeyTree(path, false);
                    _logger.LogDeleted($"Deleted registry key: {hive}\\{path}");
                    result.RegistryKeysDeleted++;
                }
                else
                {
                    _logger.LogInfo($"[DRY RUN] Would delete registry key: {hive}\\{path}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, $"Failed to delete registry key: {hive}\\{path}");
                result.Errors.Add(ex.Message);
            }

            await Task.CompletedTask;
        }

        private async Task CleanRegistryValue(string keyPath, string valueName, RegistryHive hive, CleanResult result, CancellationToken cancellationToken)
        {
            try
            {
                RegistryKey baseKey = hive switch
                {
                    RegistryHive.CurrentUser => Registry.CurrentUser,
                    RegistryHive.LocalMachine => Registry.LocalMachine,
                    _ => null
                };

                if (baseKey == null) return;

                using var key = baseKey.OpenSubKey(keyPath, true);
                if (key?.GetValue(valueName) == null) return;

                if (!_dryRun)
                {
                    var value = key.GetValue(valueName);
                    var kind = key.GetValueKind(valueName);
                    _registryBackup.BackupRegistryValue($"{hive}\\{keyPath}", valueName, value, kind);

                    key.DeleteValue(valueName, false);
                    _logger.LogDeleted($"Deleted registry value: {hive}\\{keyPath}\\{valueName}");
                    result.RegistryValuesDeleted++;
                }
                else
                {
                    _logger.LogInfo($"[DRY RUN] Would delete registry value: {hive}\\{keyPath}\\{valueName}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, $"Failed to delete registry value: {hive}\\{keyPath}\\{valueName}");
                result.Errors.Add(ex.Message);
            }

            await Task.CompletedTask;
        }

        #endregion
    }

    public class ScanResult
    {
        public CleanerType Type { get; set; }
        public List<FileEntry> Files { get; set; } = new();
        public List<string> Folders { get; set; } = new();
        public List<RegistryEntry> RegistryKeys { get; set; } = new();
        public int TotalItems => Files.Count + Folders.Count + RegistryKeys.Count;
    }

    public class CleanResult
    {
        public CleanerType Type { get; set; }
        public int FilesDeleted { get; set; }
        public int FoldersDeleted { get; set; }
        public int FoldersCleaned { get; set; }
        public int RegistryKeysDeleted { get; set; }
        public int RegistryValuesDeleted { get; set; }
        public int RegistryKeysModified { get; set; }
        public List<string> Errors { get; set; } = new();
        public bool Success => Errors.Count == 0;
    }

    public class FileEntry
    {
        public string Path { get; set; }
        public string Description { get; set; }
    }

    public class RegistryEntry
    {
        public string Path { get; set; }
        public RegistryHive Hive { get; set; }
    }
}
