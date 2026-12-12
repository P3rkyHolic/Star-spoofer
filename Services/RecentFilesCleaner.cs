using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class RecentFilesCleaner
    {
        private readonly Logger _logger;

        public RecentFilesCleaner(Logger logger)
        {
            _logger = logger;
        }

        public async Task<RecentFilesResult> CleanAllAsync()
        {
            var result = new RecentFilesResult();

            result.RecentItemsCleared = await ClearRecentItemsAsync();
            result.JumpListsCleared = await ClearJumpListsAsync();
            result.ExplorerHistoryCleared = await ClearExplorerHistoryAsync();
            result.RunHistoryCleared = await ClearRunHistoryAsync();
            result.TaskbarJumpListsCleared = await ClearTaskbarJumpListsAsync();
            result.LastVisitedPidlCleared = await ClearLastVisitedPidlAsync();
            result.TemporaryInternetFilesCleared = await ClearTemporaryInternetFilesAsync();

            return result;
        }

        public async Task<bool> ClearRecentItemsAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing Recent Items...");

                    string recentPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Recent));

                    if (Directory.Exists(recentPath))
                    {
                        var files = Directory.EnumerateFiles(recentPath);
                        int count = 0;

                        foreach (var file in files)
                        {
                            try
                            {
                                File.SetAttributes(file, FileAttributes.Normal);
                                File.Delete(file);
                                count++;
                            }
                            catch { }
                        }

                        _logger.LogDeleted($"Cleared {count} recent items");
                        return true;
                    }

                    return false;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear recent items failed");
                    return false;
                }
            });
        }

        public async Task<bool> ClearJumpListsAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing Jump Lists...");

                    string jumpListPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Microsoft", "Windows", "Recent", "AutomaticDestinations");

                    string customJumpListPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Microsoft", "Windows", "Recent", "CustomDestinations");

                    int count = 0;

                    if (Directory.Exists(jumpListPath))
                    {
                        foreach (var file in Directory.EnumerateFiles(jumpListPath, "*.automaticDestinations-ms"))
                        {
                            try
                            {
                                File.Delete(file);
                                count++;
                            }
                            catch { }
                        }
                    }

                    if (Directory.Exists(customJumpListPath))
                    {
                        foreach (var file in Directory.EnumerateFiles(customJumpListPath, "*.customDestinations-ms"))
                        {
                            try
                            {
                                File.Delete(file);
                                count++;
                            }
                            catch { }
                        }
                    }

                    _logger.LogDeleted($"Cleared {count} jump list files");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear jump lists failed");
                    return false;
                }
            });
        }

        public async Task<bool> ClearExplorerHistoryAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing Explorer typed paths and history...");

                    try
                    {
                        using var key = Registry.CurrentUser.OpenSubKey(
                            @"Software\Microsoft\Windows\CurrentVersion\Explorer\TypedPaths", true);

                        if (key != null)
                        {
                            var valueNames = key.GetValueNames();
                            foreach (var name in valueNames)
                            {
                                key.DeleteValue(name, false);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Could not clear typed paths: {ex.Message}");
                    }

                    try
                    {
                        using var bagsKey = Registry.CurrentUser.OpenSubKey(
                            @"Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders", true);

                        if (bagsKey != null)
                        {
                            var valueNames = bagsKey.GetValueNames();
                            foreach (var name in valueNames)
                            {
                                bagsKey.DeleteValue(name, false);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Could not clear shell folders: {ex.Message}");
                    }

                    try
                    {
                        using var streamsKey = Registry.CurrentUser.OpenSubKey(
                            @"Software\Microsoft\Windows\CurrentVersion\Explorer\Streams", true);

                        if (streamsKey != null)
                        {
                            var valueNames = streamsKey.GetValueNames();
                            foreach (var name in valueNames.Where(n => n != "Settings"))
                            {
                                streamsKey.DeleteValue(name, false);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Could not clear streams: {ex.Message}");
                    }

                    _logger.LogDeleted("Cleared Explorer typed paths and history");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear Explorer history failed");
                    return false;
                }
            });
        }

        public async Task<bool> ClearRunHistoryAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing Run dialog history...");

                    try
                    {
                        using var key = Registry.CurrentUser.OpenSubKey(
                            @"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU", true);

                        if (key != null)
                        {
                            var valueNames = key.GetValueNames();
                            foreach (var name in valueNames.Where(n => n != "MRUList"))
                            {
                                key.DeleteValue(name, false);
                            }

                            key.SetValue("MRUList", "");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Could not clear Run MRU: {ex.Message}");
                    }

                    try
                    {
                        var startPath = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "Microsoft", "Windows", "Explorer", "UserAssist");

                        if (Directory.Exists(startPath))
                        {
                            foreach (var file in Directory.EnumerateFiles(startPath, "*.db"))
                            {
                                try
                                {
                                    File.Delete(file);
                                }
                                catch { }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Could not clear UserAssist: {ex.Message}");
                    }

                    _logger.LogDeleted("Cleared Run dialog history");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear Run history failed");
                    return false;
                }
            });
        }

        public async Task<bool> ClearTaskbarJumpListsAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing Taskbar pinned and frequent lists...");

                    string frequentPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "Microsoft", "Windows", "Recent", "AutomaticDestinations");

                    if (Directory.Exists(frequentPath))
                    {
                        var files = Directory.EnumerateFiles(frequentPath, "*.automaticDestinations-ms");
                        foreach (var file in files)
                        {
                            try
                            {
                                File.Delete(file);
                            }
                            catch { }
                        }
                    }

                    _logger.LogDeleted("Cleared Taskbar jump lists and frequent places");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear taskbar jump lists failed");
                    return false;
                }
            });
        }

        public async Task<bool> ClearLastVisitedPidlAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing last visited PIDL...");

                    string pidlPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Recent),
                        "RecentItems");

                    if (Directory.Exists(pidlPath))
                    {
                        Directory.Delete(pidlPath, true);
                    }

                    _logger.LogDeleted("Cleared last visited PIDL");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear last visited PIDL failed");
                    return false;
                }
            });
        }

        public async Task<bool> ClearTemporaryInternetFilesAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing Temporary Internet Files...");

                    string tempInternetPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Microsoft", "Windows", "INetCache");

                    if (Directory.Exists(tempInternetPath))
                    {
                        foreach (var dir in Directory.EnumerateDirectories(tempInternetPath))
                        {
                            try
                            {
                                Directory.Delete(dir, true);
                            }
                            catch { }
                        }

                        foreach (var file in Directory.EnumerateFiles(tempInternetPath))
                        {
                            try
                            {
                                File.Delete(file);
                            }
                            catch { }
                        }
                    }

                    string cookiesPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Microsoft", "Windows", "INetCookies");

                    if (Directory.Exists(cookiesPath))
                    {
                        foreach (var file in Directory.EnumerateFiles(cookiesPath))
                        {
                            try
                            {
                                File.Delete(file);
                            }
                            catch { }
                        }
                    }

                    _logger.LogDeleted("Cleared Temporary Internet Files and Cookies");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear temporary internet files failed");
                    return false;
                }
            });
        }
    }

    public class RecentFilesResult
    {
        public bool RecentItemsCleared { get; set; }
        public bool JumpListsCleared { get; set; }
        public bool ExplorerHistoryCleared { get; set; }
        public bool RunHistoryCleared { get; set; }
        public bool TaskbarJumpListsCleared { get; set; }
        public bool LastVisitedPidlCleared { get; set; }
        public bool TemporaryInternetFilesCleared { get; set; }

        public int TotalOperations => 7;
        public int SuccessfulOperations => new[] { RecentItemsCleared, JumpListsCleared, ExplorerHistoryCleared,
            RunHistoryCleared, TaskbarJumpListsCleared, LastVisitedPidlCleared, TemporaryInternetFilesCleared }.Count(b => b);
    }
}
