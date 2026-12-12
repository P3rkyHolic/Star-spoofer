using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class DownloadCacheManager
    {
        private readonly Logger _logger;

        public DownloadCacheManager(Logger logger)
        {
            _logger = logger;
        }

        public async Task<DownloadCacheResult> AnalyzeAsync(CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var result = new DownloadCacheResult();
                string steamPath = GetSteamPath();

                if (string.IsNullOrEmpty(steamPath))
                {
                    _logger.LogError("Steam installation not found");
                    return result;
                }

                string downloadingPath = Path.Combine(steamPath, "downloading");
                if (Directory.Exists(downloadingPath))
                {
                    result.PausedDownloads.AddRange(Directory.GetDirectories(downloadingPath));
                }

                string depotcachePath = Path.Combine(steamPath, "depotcache");
                if (Directory.Exists(depotcachePath))
                {
                    var depotFiles = Directory.GetFiles(depotcachePath, "*.patch");
                    depotFiles = depotFiles.Concat(Directory.GetFiles(depotcachePath, "*.manifest")).ToArray();
                    result.DepotCacheFiles.AddRange(depotFiles);
                }

                string appcachePath = Path.Combine(steamPath, "appcache");
                if (Directory.Exists(appcachePath))
                {
                    var downloadFiles = Directory.GetFiles(appcachePath, "*.download");
                    result.DownloadTempFiles.AddRange(downloadFiles);

                    string httpCache = Path.Combine(appcachePath, "httpcache");
                    if (Directory.Exists(httpCache))
                    {
                        result.HttpCacheFiles.AddRange(Directory.GetFiles(httpCache, "*", SearchOption.AllDirectories));
                    }
                }

                string steamAppsDownloading = Path.Combine(steamPath, "steamapps", "downloading");
                if (Directory.Exists(steamAppsDownloading))
                {
                    result.ActiveDownloads.AddRange(Directory.GetDirectories(steamAppsDownloading));
                }

                string tempDownloadPath = Path.Combine(steamPath, "steamapps", "temp");
                if (Directory.Exists(tempDownloadPath))
                {
                    result.TempDownloadFolders.AddRange(Directory.GetDirectories(tempDownloadPath));
                }

                string workshopDownloads = Path.Combine(steamPath, "steamapps", "workshop", "downloads");
                if (Directory.Exists(workshopDownloads))
                {
                    result.WorkshopDownloads.AddRange(Directory.GetDirectories(workshopDownloads));
                }

                return result;
            }, cancellationToken);
        }

        public async Task<DownloadCleanResult> CleanAsync(DownloadCacheResult analysis, bool dryRun = false, bool preserveActiveDownloads = true, CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var result = new DownloadCleanResult();

                foreach (var depotFile in analysis.DepotCacheFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!dryRun)
                        {
                            File.Delete(depotFile);
                        }
                        result.FilesDeleted++;
                        result.SpaceFreed += new FileInfo(depotFile).Length;
                        _logger.LogInfo($"{(dryRun ? "[DRY RUN] " : "")}Deleted depot file: {Path.GetFileName(depotFile)}");
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add($"Failed to delete {depotFile}: {ex.Message}");
                    }
                }

                foreach (var tempFile in analysis.DownloadTempFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!dryRun)
                        {
                            File.Delete(tempFile);
                        }
                        result.FilesDeleted++;
                        result.SpaceFreed += new FileInfo(tempFile).Length;
                        _logger.LogInfo($"{(dryRun ? "[DRY RUN] " : "")}Deleted temp download: {Path.GetFileName(tempFile)}");
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add($"Failed to delete {tempFile}: {ex.Message}");
                    }
                }

                foreach (var httpFile in analysis.HttpCacheFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!dryRun)
                        {
                            File.Delete(httpFile);
                        }
                        result.FilesDeleted++;
                        result.SpaceFreed += new FileInfo(httpFile).Length;
                    }
                    catch { }
                }

                if (!preserveActiveDownloads)
                {
                    foreach (var pausedDownload in analysis.PausedDownloads)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            if (!dryRun)
                            {
                                Directory.Delete(pausedDownload, true);
                            }
                            result.FoldersDeleted++;
                            _logger.LogWarning($"{(dryRun ? "[DRY RUN] " : "")}Deleted paused download: {Path.GetFileName(pausedDownload)}");
                        }
                        catch (Exception ex)
                        {
                            result.Errors.Add($"Failed to delete {pausedDownload}: {ex.Message}");
                        }
                    }
                }

                foreach (var tempFolder in analysis.TempDownloadFolders)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!dryRun)
                        {
                            Directory.Delete(tempFolder, true);
                        }
                        result.FoldersDeleted++;
                        _logger.LogInfo($"{(dryRun ? "[DRY RUN] " : "")}Deleted temp folder: {Path.GetFileName(tempFolder)}");
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add($"Failed to delete {tempFolder}: {ex.Message}");
                    }
                }

                foreach (var workshopDl in analysis.WorkshopDownloads)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!dryRun)
                        {
                            Directory.Delete(workshopDl, true);
                        }
                        result.FoldersDeleted++;
                        _logger.LogInfo($"{(dryRun ? "[DRY RUN] " : "")}Deleted workshop download: {Path.GetFileName(workshopDl)}");
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add($"Failed to delete {workshopDl}: {ex.Message}");
                    }
                }

                _logger.LogInfo($"Download cache clean complete. Files: {result.FilesDeleted}, Folders: {result.FoldersDeleted}, Space freed: {result.SpaceFreed / 1024 / 1024} MB");

                return result;
            }, cancellationToken);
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

    public class DownloadCacheResult
    {
        public List<string> DepotCacheFiles { get; set; } = new();
        public List<string> PausedDownloads { get; set; } = new();
        public List<string> DownloadTempFiles { get; set; } = new();
        public List<string> HttpCacheFiles { get; set; } = new();
        public List<string> ActiveDownloads { get; set; } = new();
        public List<string> TempDownloadFolders { get; set; } = new();
        public List<string> WorkshopDownloads { get; set; } = new();
    }

    public class DownloadCleanResult
    {
        public int FilesDeleted { get; set; }
        public int FoldersDeleted { get; set; }
        public long SpaceFreed { get; set; }
        public List<string> Errors { get; set; } = new();
    }
}
