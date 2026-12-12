using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class WorkshopCleaner
    {
        private readonly Logger _logger;
        private readonly HashSet<long> _subscribedItems;

        public WorkshopCleaner(Logger logger)
        {
            _logger = logger;
            _subscribedItems = new HashSet<long>();
        }

        public async Task<WorkshopResult> AnalyzeAsync(CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var result = new WorkshopResult();
                string steamPath = GetSteamPath();

                if (string.IsNullOrEmpty(steamPath))
                {
                    _logger.LogError("Steam installation not found");
                    return result;
                }

                LoadSubscribedItems(steamPath);

                string workshopContentPath = Path.Combine(steamPath, "steamapps", "workshop", "content");
                if (Directory.Exists(workshopContentPath))
                {
                    foreach (var appDir in Directory.GetDirectories(workshopContentPath))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        string appId = Path.GetFileName(appDir);

                        foreach (var itemDir in Directory.GetDirectories(appDir))
                        {
                            string itemIdStr = Path.GetFileName(itemDir);
                            if (long.TryParse(itemIdStr, out long itemId))
                            {
                                if (!_subscribedItems.Contains(itemId))
                                {
                                    result.OrphanedItems.Add(new WorkshopItemInfo
                                    {
                                        AppId = appId,
                                        ItemId = itemIdStr,
                                        Path = itemDir,
                                        Size = CalculateFolderSize(itemDir),
                                        IsOrphaned = true
                                    });
                                }
                                else
                                {
                                    result.ValidItems.Add(new WorkshopItemInfo
                                    {
                                        AppId = appId,
                                        ItemId = itemIdStr,
                                        Path = itemDir,
                                        Size = CalculateFolderSize(itemDir),
                                        IsOrphaned = false
                                    });
                                }
                            }
                        }
                    }
                }

                string workshopDownloads = Path.Combine(steamPath, "steamapps", "workshop", "downloads");
                if (Directory.Exists(workshopDownloads))
                {
                    foreach (var tempDir in Directory.GetDirectories(workshopDownloads, "*", SearchOption.AllDirectories))
                    {
                        result.TempDownloadFolders.Add(tempDir);
                    }
                }

                result.TotalOrphanedSize = result.OrphanedItems.Sum(i => i.Size);

                return result;
            }, cancellationToken);
        }

        public async Task<WorkshopCleanResult> CleanAsync(WorkshopResult analysis, bool dryRun = false, CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var result = new WorkshopCleanResult();

                foreach (var orphaned in analysis.OrphanedItems)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!dryRun)
                        {
                            Directory.Delete(orphaned.Path, true);
                        }
                        result.ItemsDeleted++;
                        result.SpaceFreed += orphaned.Size;
                        _logger.LogInfo($"{(dryRun ? "[DRY RUN] " : "")}Deleted orphaned workshop item: {orphaned.AppId}/{orphaned.ItemId} ({orphaned.Size / 1024 / 1024} MB)");
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add($"Failed to delete {orphaned.Path}: {ex.Message}");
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
                        result.TempFoldersDeleted++;
                        _logger.LogInfo($"{(dryRun ? "[DRY RUN] " : "")}Deleted workshop temp: {Path.GetFileName(tempFolder)}");
                    }
                    catch { }
                }

                _logger.LogInfo($"Workshop clean complete. Items: {result.ItemsDeleted}, Space freed: {result.SpaceFreed / 1024 / 1024} MB");

                return result;
            }, cancellationToken);
        }

        private void LoadSubscribedItems(string steamPath)
        {
            try
            {
                string userdataPath = Path.Combine(steamPath, "userdata");
                if (!Directory.Exists(userdataPath))
                    return;

                foreach (var accountDir in Directory.GetDirectories(userdataPath))
                {
                    string configPath = Path.Combine(accountDir, "config", "localconfig.vdf");
                    if (File.Exists(configPath))
                    {
                        ParseSubscribedWorkshopItems(configPath);
                    }
                }

                string workshopConfig = Path.Combine(steamPath, "config", "workshopconfig.vdf");
                if (File.Exists(workshopConfig))
                {
                    ParseWorkshopConfig(workshopConfig);
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Failed to load subscribed workshop items");
            }
        }

        private void ParseSubscribedWorkshopItems(string vdfPath)
        {
            try
            {
                string content = File.ReadAllText(vdfPath);
                var matches = Regex.Matches(content, @"""workshops_([0-9]+)""");
                foreach (Match match in matches)
                {
                    if (match.Groups.Count > 1)
                    {
                        string itemId = match.Groups[1].Value;
                        if (long.TryParse(itemId, out long id))
                        {
                            _subscribedItems.Add(id);
                        }
                    }
                }

                var idMatches = Regex.Matches(content, @"""([0-9]{10,})""");
                foreach (Match match in idMatches)
                {
                    if (long.TryParse(match.Groups[1].Value, out long id))
                    {
                        _subscribedItems.Add(id);
                    }
                }
            }
            catch { }
        }

        private void ParseWorkshopConfig(string configPath)
        {
            try
            {
                string content = File.ReadAllText(configPath);
                var matches = Regex.Matches(content, "\"publishedfileid\"\\s+\"([0-9]+)\"");
                foreach (Match match in matches)
                {
                    if (match.Groups.Count > 1)
                    {
                        string itemId = match.Groups[1].Value;
                        if (long.TryParse(itemId, out long id))
                        {
                            _subscribedItems.Add(id);
                        }
                    }
                }
            }
            catch { }
        }

        private long CalculateFolderSize(string path)
        {
            try
            {
                long size = 0;
                foreach (var file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        size += new FileInfo(file).Length;
                    }
                    catch { }
                }
                return size;
            }
            catch
            {
                return 0;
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

    public class WorkshopResult
    {
        public List<WorkshopItemInfo> OrphanedItems { get; set; } = new();
        public List<WorkshopItemInfo> ValidItems { get; set; } = new();
        public List<string> TempDownloadFolders { get; set; } = new();
        public long TotalOrphanedSize { get; set; }
    }

    public class WorkshopItemInfo
    {
        public string AppId { get; set; }
        public string ItemId { get; set; }
        public string Path { get; set; }
        public long Size { get; set; }
        public bool IsOrphaned { get; set; }
    }

    public class WorkshopCleanResult
    {
        public int ItemsDeleted { get; set; }
        public int TempFoldersDeleted { get; set; }
        public long SpaceFreed { get; set; }
        public List<string> Errors { get; set; } = new();
    }
}
