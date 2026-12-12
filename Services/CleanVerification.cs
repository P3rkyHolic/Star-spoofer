using SteamCleaner.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class CleanVerification
    {
        private readonly Logger _logger;
        private readonly AnticheatCleaner _cleaner;

        public CleanVerification(Logger logger, AnticheatCleaner cleaner)
        {
            _logger = logger;
            _cleaner = cleaner;
        }

        public async Task<VerificationResult> VerifyCleanAsync(List<CleanerType> categories, CancellationToken cancellationToken = default)
        {
            _logger.LogInfo("=== Starting Clean Verification ===");

            var result = new VerificationResult();

            foreach (var category in categories)
            {
                cancellationToken.ThrowIfCancellationRequested();

                _logger.LogInfo($"Verifying {category}...");

                var scanResult = await _cleaner.ScanAsync(category, cancellationToken);

                int remainingFiles = scanResult.Files.Count;
                int remainingFolders = scanResult.Folders.Count;
                int remainingRegistry = scanResult.RegistryKeys.Count;

                var categoryResult = new CategoryVerificationResult
                {
                    Category = category,
                    RemainingFiles = remainingFiles,
                    RemainingFolders = remainingFolders,
                    RemainingRegistryKeys = scanResult.RegistryKeys.Count,
                    IsClean = remainingFiles == 0 && remainingFolders == 0 && remainingRegistry == 0
                };

                if (remainingFiles > 0)
                {
                    categoryResult.SampleFiles = scanResult.Files.Take(5).Select(f => f.Path).ToList();
                }

                if (remainingRegistry > 0)
                {
                    categoryResult.SampleRegistry = scanResult.RegistryKeys.Take(5).Select(r => r.Path).ToList();
                }

                result.CategoryResults.Add(categoryResult);

                if (categoryResult.IsClean)
                {
                    _logger.LogInfo($"  {category}: CLEAN");
                }
                else
                {
                    _logger.LogWarning($"  {category}: {remainingFiles} files, {remainingFolders} folders, {remainingRegistry} registry items remaining");

                    foreach (var sample in categoryResult.SampleFiles)
                    {
                        _logger.LogInfo($"    - {sample}");
                    }
                    foreach (var sample in categoryResult.SampleRegistry)
                    {
                        _logger.LogInfo($"    - {sample}");
                    }
                }
            }

            result.TotalRemainingFiles = result.CategoryResults.Sum(r => r.RemainingFiles);
            result.TotalRemainingFolders = result.CategoryResults.Sum(r => r.RemainingFolders);
            result.TotalRemainingRegistry = result.CategoryResults.Sum(r => r.RemainingRegistryKeys);
            result.IsFullyClean = result.CategoryResults.All(r => r.IsClean);

            _logger.LogInfo("=== Verification Complete ===");

            if (result.IsFullyClean)
            {
                _logger.LogInfo("SUCCESS: All categories verified clean!");
            }
            else
            {
                _logger.LogWarning($"Found {result.TotalRemainingFiles} files, {result.TotalRemainingFolders} folders, {result.TotalRemainingRegistry} registry items still present");
            }

            return result;
        }

        public async Task<VerificationResult> VerifyAndRetryAsync(List<CleanerType> categories, int maxRetries = 1, CancellationToken cancellationToken = default)
        {
            var result = await VerifyCleanAsync(categories, cancellationToken);

            int attempt = 0;
            while (!result.IsFullyClean && attempt < maxRetries)
            {
                attempt++;
                _logger.LogWarning($"Verification found remaining items. Retry attempt {attempt}/{maxRetries}...");

                foreach (var categoryResult in result.CategoryResults.Where(r => !r.IsClean))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    _logger.LogInfo($"Re-cleaning {categoryResult.Category}...");
                    await _cleaner.CleanAsync(categoryResult.Category, cancellationToken);
                }

                result = await VerifyCleanAsync(categories, cancellationToken);
            }

            return result;
        }

        public void GenerateVerificationReport(VerificationResult result, string outputPath)
        {
            try
            {
                var lines = new List<string>
                {
                    "SteamCleaner Verification Report",
                    $"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                    "",
                    $"Overall Status: {(result.IsFullyClean ? "CLEAN" : "ITEMS REMAINING")}",
                    $"Total Remaining Files: {result.TotalRemainingFiles}",
                    $"Total Remaining Folders: {result.TotalRemainingFolders}",
                    $"Total Remaining Registry Items: {result.TotalRemainingRegistry}",
                    "",
                    "=== Category Details ===",
                    ""
                };

                foreach (var category in result.CategoryResults)
                {
                    lines.Add($"[{category.Category}]");
                    lines.Add($"  Status: {(category.IsClean ? "CLEAN" : "REMAINING ITEMS")}");
                    lines.Add($"  Files: {category.RemainingFiles}");
                    lines.Add($"  Folders: {category.RemainingFolders}");
                    lines.Add($"  Registry Keys: {category.RemainingRegistryKeys}");
                    lines.Add("");
                }

                File.WriteAllLines(outputPath, lines);
                _logger.LogInfo($"Verification report saved to: {outputPath}");
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Failed to generate verification report");
            }
        }
    }

    public class VerificationResult
    {
        public List<CategoryVerificationResult> CategoryResults { get; set; } = new();
        public int TotalRemainingFiles { get; set; }
        public int TotalRemainingFolders { get; set; }
        public int TotalRemainingRegistry { get; set; }
        public bool IsFullyClean { get; set; }
    }

    public class CategoryVerificationResult
    {
        public CleanerType Category { get; set; }
        public int RemainingFiles { get; set; }
        public int RemainingFolders { get; set; }
        public int RemainingRegistryKeys { get; set; }
        public bool IsClean { get; set; }
        public List<string> SampleFiles { get; set; } = new();
        public List<string> SampleRegistry { get; set; } = new();
    }
}
