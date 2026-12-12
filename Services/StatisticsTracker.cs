using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class StatisticsTracker
    {
        private readonly Logger _logger;
        private readonly string _statsFile;
        private CleaningStatistics _statistics;

        public StatisticsTracker(Logger logger)
        {
            _logger = logger;
            _statsFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "statistics.json");
            LoadStatistics();
        }

        private void LoadStatistics()
        {
            try
            {
                if (File.Exists(_statsFile))
                {
                    string json = File.ReadAllText(_statsFile);
                    _statistics = JsonSerializer.Deserialize<CleaningStatistics>(json);
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Load statistics failed");
            }

            _statistics ??= new CleaningStatistics();
        }

        public void SaveStatistics()
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(_statistics, options);
                File.WriteAllText(_statsFile, json);
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Save statistics failed");
            }
        }

        public void RecordCleaning(CleaningSession session)
        {
            session.Id = Guid.NewGuid().ToString();
            session.Timestamp = DateTime.Now;

            _statistics.Sessions.Add(session);
            _statistics.TotalSessions++;
            _statistics.TotalFilesDeleted += session.FilesDeleted;
            _statistics.TotalRegistryKeysDeleted += session.RegistryKeysDeleted;
            _statistics.TotalSpaceFreed += session.SpaceFreedBytes;

            if (session.WasFullClean)
                _statistics.FullCleanCount++;

            foreach (var category in session.CategoriesCleaned)
            {
                if (!_statistics.CategoryCounts.ContainsKey(category))
                    _statistics.CategoryCounts[category] = 0;
                _statistics.CategoryCounts[category]++;
            }

            if (_statistics.Sessions.Count > 100)
            {
                _statistics.Sessions = _statistics.Sessions
                    .OrderByDescending(s => s.Timestamp)
                    .Take(100)
                    .ToList();
            }

            SaveStatistics();
            _logger.LogInfo("Statistics updated");
        }

        public CleaningStatistics GetStatistics()
        {
            return _statistics;
        }

        public CleaningSummary GetSummary()
        {
            var last30Days = _statistics.Sessions
                .Where(s => s.Timestamp > DateTime.Now.AddDays(-30))
                .ToList();

            return new CleaningSummary
            {
                TotalSessions = _statistics.TotalSessions,
                TotalFilesDeleted = _statistics.TotalFilesDeleted,
                TotalRegistryKeysDeleted = _statistics.TotalRegistryKeysDeleted,
                TotalSpaceFreedBytes = _statistics.TotalSpaceFreed,
                TotalSpaceFreedFormatted = FormatBytes(_statistics.TotalSpaceFreed),
                SessionsLast30Days = last30Days.Count,
                FilesDeletedLast30Days = last30Days.Sum(s => s.FilesDeleted),
                SpaceFreedLast30Days = last30Days.Sum(s => s.SpaceFreedBytes),
                FullCleanCount = _statistics.FullCleanCount,
                MostCleanedCategories = _statistics.CategoryCounts
                    .OrderByDescending(kvp => kvp.Value)
                    .Take(5)
                    .ToList(),
                AverageSessionDuration = _statistics.Sessions.Any()
                    ? TimeSpan.FromTicks((long)_statistics.Sessions.Average(s => s.Duration.Ticks))
                    : TimeSpan.Zero,
                LastCleaningDate = _statistics.Sessions.Any()
                    ? _statistics.Sessions.Max(s => s.Timestamp)
                    : (DateTime?)null,
                FirstCleaningDate = _statistics.Sessions.Any()
                    ? _statistics.Sessions.Min(s => s.Timestamp)
                    : (DateTime?)null
            };
        }

        public List<CleaningSession> GetRecentSessions(int count = 10)
        {
            return _statistics.Sessions
                .OrderByDescending(s => s.Timestamp)
                .Take(count)
                .ToList();
        }

        public async Task<bool> ExportReportAsync(string filePath)
        {
            return await Task.Run(() =>
            {
                try
                {
                    var summary = GetSummary();
                    var report = GenerateReportText(summary);
                    File.WriteAllText(filePath, report);
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Export statistics report failed");
                    return false;
                }
            });
        }

        private string GenerateReportText(CleaningSummary summary)
        {
            var sb = new System.Text.StringBuilder();

            sb.AppendLine("STEAM & ANTICHEAT CLEANER - STATISTICS REPORT");
            sb.AppendLine("============================================");
            sb.AppendLine();
            sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();

            sb.AppendLine("OVERALL STATISTICS:");
            sb.AppendLine($"  Total Cleaning Sessions: {summary.TotalSessions}");
            sb.AppendLine($"  Full Clean Operations: {summary.FullCleanCount}");
            sb.AppendLine($"  Total Files Deleted: {summary.TotalFilesDeleted:N0}");
            sb.AppendLine($"  Total Registry Keys Deleted: {summary.TotalRegistryKeysDeleted:N0}");
            sb.AppendLine($"  Total Space Freed: {summary.TotalSpaceFreedFormatted}");
            sb.AppendLine();

            sb.AppendLine("LAST 30 DAYS:");
            sb.AppendLine($"  Sessions: {summary.SessionsLast30Days}");
            sb.AppendLine($"  Files Deleted: {summary.FilesDeletedLast30Days:N0}");
            sb.AppendLine($"  Space Freed: {FormatBytes(summary.SpaceFreedLast30Days)}");
            sb.AppendLine();

            sb.AppendLine("TOP CLEANED CATEGORIES:");
            foreach (var category in summary.MostCleanedCategories)
            {
                sb.AppendLine($"  {category.Key}: {category.Value} times");
            }
            sb.AppendLine();

            if (summary.LastCleaningDate.HasValue)
            {
                sb.AppendLine($"Last Cleaning: {summary.LastCleaningDate.Value:yyyy-MM-dd HH:mm}");
            }

            if (summary.FirstCleaningDate.HasValue)
            {
                sb.AppendLine($"First Cleaning: {summary.FirstCleaningDate.Value:yyyy-MM-dd HH:mm}");
            }

            sb.AppendLine();
            sb.AppendLine("RECENT SESSIONS:");
            foreach (var session in GetRecentSessions(5))
            {
                sb.AppendLine($"  {session.Timestamp:yyyy-MM-dd HH:mm} - {session.CategoriesCleaned.Count} categories, " +
                    $"{session.FilesDeleted} files, {FormatBytes(session.SpaceFreedBytes)}");
            }

            return sb.ToString();
        }

        private string FormatBytes(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = bytes;
            int order = 0;

            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len /= 1024;
            }

            return $"{len:0.##} {sizes[order]}";
        }

        public void ResetStatistics()
        {
            _statistics = new CleaningStatistics();
            SaveStatistics();
            _logger.LogInfo("Statistics reset");
        }
    }

    public class CleaningStatistics
    {
        public int TotalSessions { get; set; }
        public int TotalFilesDeleted { get; set; }
        public int TotalRegistryKeysDeleted { get; set; }
        public long TotalSpaceFreed { get; set; }
        public int FullCleanCount { get; set; }
        public Dictionary<string, int> CategoryCounts { get; set; } = new();
        public List<CleaningSession> Sessions { get; set; } = new();
    }

    public class CleaningSession
    {
        public string Id { get; set; }
        public DateTime Timestamp { get; set; }
        public TimeSpan Duration { get; set; }
        public List<string> CategoriesCleaned { get; set; } = new();
        public int FilesDeleted { get; set; }
        public int RegistryKeysDeleted { get; set; }
        public long SpaceFreedBytes { get; set; }
        public bool WasFullClean { get; set; }
        public bool WasDryRun { get; set; }
        public int Errors { get; set; }
    }

    public class CleaningSummary
    {
        public int TotalSessions { get; set; }
        public int TotalFilesDeleted { get; set; }
        public int TotalRegistryKeysDeleted { get; set; }
        public long TotalSpaceFreedBytes { get; set; }
        public string TotalSpaceFreedFormatted { get; set; }
        public int SessionsLast30Days { get; set; }
        public int FilesDeletedLast30Days { get; set; }
        public long SpaceFreedLast30Days { get; set; }
        public int FullCleanCount { get; set; }
        public List<KeyValuePair<string, int>> MostCleanedCategories { get; set; }
        public TimeSpan AverageSessionDuration { get; set; }
        public DateTime? LastCleaningDate { get; set; }
        public DateTime? FirstCleaningDate { get; set; }
    }
}
