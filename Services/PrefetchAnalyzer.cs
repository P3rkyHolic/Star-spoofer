using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class PrefetchAnalyzer
    {
        private readonly Logger _logger;

        private static readonly List<string> GamingKeywords = new()
        {
            "steam", "cs2", "csgo", "dota2", "tf2", "garrysmod", "pubg",
            "apex_legends", "rocketleague", "deadbydaylight", "rust", "ark",
            "gtav", "gta5", "witcher3", "cyberpunk2077", "valorant", "lol",
            "league of legends", "fortnite", "overwatch", "warzone", "cod",
            "rainbow six", "r6", "siege", "minecraft", "roblox",
            "easyanticheat", "battleye", "faceit", "vanguard", "vgc",
            "epicgameslauncher", "origin", "eaapp", "ubisoft", "uplay",
            "battlenet", "galaxyclient", "gog"
        };

        public PrefetchAnalyzer(Logger logger)
        {
            _logger = logger;
        }

        public async Task<PrefetchAnalysisResult> AnalyzeAsync()
        {
            return await Task.Run(() =>
            {
                var result = new PrefetchAnalysisResult();

                try
                {
                    string prefetchPath = @"C:\Windows\Prefetch";

                    if (!Directory.Exists(prefetchPath))
                    {
                        _logger.LogError("Prefetch folder not found");
                        return result;
                    }

                    var prefetchFiles = Directory.EnumerateFiles(prefetchPath, "*.pf");

                    foreach (var file in prefetchFiles)
                    {
                        try
                        {
                            var info = AnalyzePrefetchFile(file);

                            if (info != null)
                            {
                                result.AllFiles.Add(info);

                                if (info.IsGamingRelated)
                                {
                                    result.GamingRelated.Add(info);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning($"Could not analyze {file}: {ex.Message}");
                        }
                    }

                    _logger.LogInfo($"Analyzed {result.AllFiles.Count} prefetch files, found {result.GamingRelated.Count} gaming-related");
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Prefetch analysis failed");
                }

                return result;
            });
        }

        public async Task<bool> DeleteGamingPrefetchAsync(PrefetchAnalysisResult analysis)
        {
            return await Task.Run(() =>
            {
                try
                {
                    int deleted = 0;
                    int failed = 0;

                    foreach (var file in analysis.GamingRelated)
                    {
                        try
                        {
                            File.SetAttributes(file.FilePath, FileAttributes.Normal);
                            File.Delete(file.FilePath);
                            deleted++;
                            _logger.LogDeleted($"Deleted gaming prefetch: {file.ApplicationName}");
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            _logger.LogError($"Failed to delete {file.FilePath}: {ex.Message}");
                        }
                    }

                    _logger.LogInfo($"Prefetch deletion complete: {deleted} deleted, {failed} failed");
                    return deleted > 0;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Delete gaming prefetch failed");
                    return false;
                }
            });
        }

        public async Task<bool> DeleteAllPrefetchAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    string prefetchPath = @"C:\Windows\Prefetch";

                    if (!Directory.Exists(prefetchPath))
                        return false;

                    var files = Directory.EnumerateFiles(prefetchPath, "*.pf");
                    int deleted = 0;

                    foreach (var file in files)
                    {
                        try
                        {
                            File.SetAttributes(file, FileAttributes.Normal);
                            File.Delete(file);
                            deleted++;
                        }
                        catch { }
                    }

                    _logger.LogDeleted($"Deleted all {deleted} prefetch files");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Delete all prefetch failed");
                    return false;
                }
            });
        }

        private PrefetchFileInfo AnalyzePrefetchFile(string filePath)
        {
            var fileName = Path.GetFileNameWithoutExtension(filePath);
            var fileInfo = new FileInfo(filePath);

            var parts = fileName.Split('-');
            string appName = parts.Length > 0 ? parts[0] : fileName;

            bool isGaming = GamingKeywords.Any(keyword =>
                appName.ToLower().Contains(keyword) ||
                keyword.Contains(appName.ToLower()));

            var extraInfo = ReadPrefetchHeader(filePath);

            return new PrefetchFileInfo
            {
                FilePath = filePath,
                FileName = Path.GetFileName(filePath),
                ApplicationName = appName,
                Hash = parts.Length > 1 ? parts[1] : "",
                LastAccessTime = fileInfo.LastAccessTime,
                CreationTime = fileInfo.CreationTime,
                FileSize = fileInfo.Length,
                IsGamingRelated = isGaming,
                RunCount = extraInfo.RunCount,
                LastRunTime = extraInfo.LastRunTime
            };
        }

        private (int RunCount, DateTime? LastRunTime) ReadPrefetchHeader(string filePath)
        {
            try
            {
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var reader = new BinaryReader(stream);

                var signature = reader.ReadBytes(4);
                int version = reader.ReadInt32();

                int runCount = 0;
                DateTime? lastRun = null;

                if (version >= 17)
                {
                    try
                    {
                        stream.Seek(0x90, SeekOrigin.Begin);
                        runCount = reader.ReadInt32();

                        stream.Seek(0x80, SeekOrigin.Begin);
                        long fileTime = reader.ReadInt64();

                        if (fileTime > 0)
                        {
                            lastRun = DateTime.FromFileTime(fileTime);
                        }
                    }
                    catch { }
                }

                return (runCount, lastRun);
            }
            catch
            {
                return (0, null);
            }
        }

        public string GenerateReport(PrefetchAnalysisResult analysis)
        {
            var sb = new StringBuilder();

            sb.AppendLine("PREFETCH ANALYSIS REPORT");
            sb.AppendLine("========================");
            sb.AppendLine();
            sb.AppendLine($"Total Prefetch Files: {analysis.AllFiles.Count}");
            sb.AppendLine($"Gaming-Related Files: {analysis.GamingRelated.Count}");
            sb.AppendLine();

            if (analysis.GamingRelated.Any())
            {
                sb.AppendLine("GAMING-RELATED PREFETCH FILES:");
                sb.AppendLine();

                foreach (var file in analysis.GamingRelated.OrderByDescending(f => f.LastAccessTime))
                {
                    sb.AppendLine($"  Application: {file.ApplicationName}");
                    sb.AppendLine($"  File: {file.FileName}");
                    sb.AppendLine($"  Last Access: {file.LastAccessTime:yyyy-MM-dd HH:mm:ss}");
                    sb.AppendLine($"  Size: {FormatBytes(file.FileSize)}");
                    if (file.RunCount > 0)
                        sb.AppendLine($"  Run Count: {file.RunCount}");
                    sb.AppendLine();
                }
            }

            return sb.ToString();
        }

        private string FormatBytes(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            double len = bytes;
            int order = 0;

            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len /= 1024;
            }

            return $"{len:0.##} {sizes[order]}";
        }
    }

    public class PrefetchAnalysisResult
    {
        public List<PrefetchFileInfo> AllFiles { get; set; } = new();
        public List<PrefetchFileInfo> GamingRelated { get; set; } = new();
    }

    public class PrefetchFileInfo
    {
        public string FilePath { get; set; }
        public string FileName { get; set; }
        public string ApplicationName { get; set; }
        public string Hash { get; set; }
        public DateTime LastAccessTime { get; set; }
        public DateTime CreationTime { get; set; }
        public long FileSize { get; set; }
        public bool IsGamingRelated { get; set; }
        public int RunCount { get; set; }
        public DateTime? LastRunTime { get; set; }
    }
}
