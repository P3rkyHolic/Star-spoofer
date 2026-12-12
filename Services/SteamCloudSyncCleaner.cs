using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class SteamCloudSyncCleaner
    {
        private readonly Logger _logger;

        public SteamCloudSyncCleaner(Logger logger)
        {
            _logger = logger;
        }

        public async Task<CloudSyncResult> AnalyzeAsync(CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var result = new CloudSyncResult();
                string steamPath = GetSteamPath();

                if (string.IsNullOrEmpty(steamPath))
                {
                    _logger.LogError("Steam installation not found");
                    return result;
                }

                string userdataPath = Path.Combine(steamPath, "userdata");
                if (Directory.Exists(userdataPath))
                {
                    foreach (var accountDir in Directory.GetDirectories(userdataPath))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        AnalyzeAccountCloudData(accountDir, result);
                    }
                }

                string cloudTempPath = Path.Combine(steamPath, "cloud_temp");
                if (Directory.Exists(cloudTempPath))
                {
                    result.TempFiles.AddRange(Directory.GetFiles(cloudTempPath, "*", SearchOption.AllDirectories));
                }

                string syncConflictPath = Path.Combine(steamPath, "sync_conflict");
                if (Directory.Exists(syncConflictPath))
                {
                    result.ConflictFiles.AddRange(Directory.GetFiles(syncConflictPath, "*", SearchOption.AllDirectories));
                }

                return result;
            }, cancellationToken);
        }

        public async Task<CloudCleanResult> CleanAsync(CloudSyncResult analysis, bool dryRun = false, CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var result = new CloudCleanResult();
                string steamPath = GetSteamPath();

                if (string.IsNullOrEmpty(steamPath))
                {
                    _logger.LogError("Steam installation not found");
                    return result;
                }

                if (!dryRun)
                {
                    ForceCloudResync(steamPath);
                }

                foreach (var tempFile in analysis.TempFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!dryRun)
                        {
                            File.Delete(tempFile);
                        }
                        result.TempFilesDeleted++;
                        _logger.LogInfo($"{(dryRun ? "[DRY RUN] " : "")}Deleted temp file: {tempFile}");
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add($"Failed to delete {tempFile}: {ex.Message}");
                    }
                }

                foreach (var conflictFile in analysis.ConflictFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!dryRun)
                        {
                            File.Delete(conflictFile);
                        }
                        result.ConflictFilesDeleted++;
                        _logger.LogInfo($"{(dryRun ? "[DRY RUN] " : "")}Deleted conflict file: {conflictFile}");
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add($"Failed to delete {conflictFile}: {ex.Message}");
                    }
                }

                string cloudTempDir = Path.Combine(steamPath, "cloud_temp");
                string syncConflictDir = Path.Combine(steamPath, "sync_conflict");

                if (!dryRun)
                {
                    ClearCloudCache(cloudTempDir, result);
                    ClearCloudCache(syncConflictDir, result);
                }

                return result;
            }, cancellationToken);
        }

        private void AnalyzeAccountCloudData(string accountPath, CloudSyncResult result)
        {
            try
            {
                string remotecachePath = Path.Combine(accountPath, "remotecache.vdf");
                if (File.Exists(remotecachePath))
                {
                    var info = new FileInfo(remotecachePath);
                    result.RemoteCacheFiles.Add(new RemoteCacheInfo
                    {
                        Path = remotecachePath,
                        Size = info.Length,
                        LastModified = info.LastWriteTime
                    });
                }

                foreach (var appDir in Directory.GetDirectories(accountPath))
                {
                    string localPath = Path.Combine(appDir, "local");
                    if (Directory.Exists(localPath))
                    {
                        var files = Directory.GetFiles(localPath, "*", SearchOption.AllDirectories);
                        result.LocalCloudFiles.AddRange(files);
                    }
                }
            }
            catch { }
        }

        private void ForceCloudResync(string steamPath)
        {
            try
            {
                _logger.LogInfo("Forcing Steam cloud resync...");

                string configPath = Path.Combine(steamPath, "config", "config.vdf");
                if (File.Exists(configPath))
                {
                    string backupPath = configPath + ".backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    File.Copy(configPath, backupPath);
                }

                string registryKey = @"SOFTWARE\Valve\Steam";
                using var key = Registry.CurrentUser.OpenSubKey(registryKey, true);
                if (key != null)
                {
                    key.SetValue("AutoCloudEnabled", 0, RegistryValueKind.DWord);
                    key.SetValue("AutoCloudEnabled", 1, RegistryValueKind.DWord);
                }

                _logger.LogInfo("SUCCESS: Cloud resync triggered. Restart Steam for full effect.");
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Failed to force cloud resync");
            }
        }

        private void ClearCloudCache(string cloudDir, CloudCleanResult result)
        {
            try
            {
                if (!Directory.Exists(cloudDir))
                    return;

                foreach (var dir in Directory.GetDirectories(cloudDir))
                {
                    try
                    {
                        Directory.Delete(dir, true);
                        result.CacheFoldersDeleted++;
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Failed to clear cloud cache");
            }
        }

        private string GetSteamPath()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Valve\Steam");
                if (key != null)
                {
                    var path = key.GetValue("SteamPath") as string;
                    if (!string.IsNullOrEmpty(path))
                        return path.Replace("/", "\\");
                }

                string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                string defaultPath = Path.Combine(programFilesX86, "Steam");
                if (Directory.Exists(defaultPath))
                    return defaultPath;
            }
            catch { }

            return null;
        }
    }

    public class CloudSyncResult
    {
        public List<RemoteCacheInfo> RemoteCacheFiles { get; set; } = new();
        public List<string> LocalCloudFiles { get; set; } = new();
        public List<string> TempFiles { get; set; } = new();
        public List<string> ConflictFiles { get; set; } = new();
    }

    public class RemoteCacheInfo
    {
        public string Path { get; set; }
        public long Size { get; set; }
        public DateTime LastModified { get; set; }
    }

    public class CloudCleanResult
    {
        public int TempFilesDeleted { get; set; }
        public int ConflictFilesDeleted { get; set; }
        public int CacheFoldersDeleted { get; set; }
        public List<string> Errors { get; set; } = new();
    }
}
