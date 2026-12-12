using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class ExclusionManager
    {
        private readonly Logger _logger;
        private readonly string _exclusionFile;
        private List<ExclusionEntry> _exclusions;

        public ExclusionManager(Logger logger, string customPath = null)
        {
            _logger = logger;
            _exclusionFile = customPath ?? Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "exclusions.json");
            LoadExclusions();
        }

        private void LoadExclusions()
        {
            try
            {
                if (File.Exists(_exclusionFile))
                {
                    string json = File.ReadAllText(_exclusionFile);
                    _exclusions = JsonSerializer.Deserialize<List<ExclusionEntry>>(json);
                    _logger.LogInfo($"Loaded {_exclusions?.Count ?? 0} exclusion(s) from {_exclusionFile}");
                }
                else
                {
                    _exclusions = new List<ExclusionEntry>();
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Load exclusions failed");
                _exclusions = new List<ExclusionEntry>();
            }
        }

        public void SaveExclusions()
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(_exclusions, options);
                File.WriteAllText(_exclusionFile, json);
                _logger.LogInfo($"Saved {_exclusions.Count} exclusion(s)");
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Save exclusions failed");
            }
        }

        public void AddExclusion(string path, ExclusionType type, string reason = "")
        {
            var entry = new ExclusionEntry
            {
                Id = Guid.NewGuid().ToString(),
                Path = path,
                Type = type,
                Reason = reason,
                AddedAt = DateTime.Now,
                IsActive = true
            };

            if (!_exclusions.Any(e => e.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
            {
                _exclusions.Add(entry);
                SaveExclusions();
                _logger.LogInfo($"Added exclusion: {path} ({type})");
            }
        }

        public void RemoveExclusion(string id)
        {
            var entry = _exclusions.FirstOrDefault(e => e.Id == id);
            if (entry != null)
            {
                _exclusions.Remove(entry);
                SaveExclusions();
                _logger.LogInfo($"Removed exclusion: {entry.Path}");
            }
        }

        public void ToggleExclusion(string id, bool isActive)
        {
            var entry = _exclusions.FirstOrDefault(e => e.Id == id);
            if (entry != null)
            {
                entry.IsActive = isActive;
                SaveExclusions();
                _logger.LogInfo($"{(isActive ? "Enabled" : "Disabled")} exclusion: {entry.Path}");
            }
        }

        public bool IsExcluded(string path)
        {
            string normalizedPath = NormalizePath(path);

            foreach (var exclusion in _exclusions.Where(e => e.IsActive))
            {
                string excludedPath = NormalizePath(exclusion.Path);

                switch (exclusion.Type)
                {
                    case ExclusionType.Exact:
                        if (normalizedPath.Equals(excludedPath, StringComparison.OrdinalIgnoreCase))
                            return true;
                        break;

                    case ExclusionType.StartsWith:
                        if (normalizedPath.StartsWith(excludedPath, StringComparison.OrdinalIgnoreCase))
                            return true;
                        break;

                    case ExclusionType.Contains:
                        if (normalizedPath.Contains(excludedPath, StringComparison.OrdinalIgnoreCase))
                            return true;
                        break;

                    case ExclusionType.Pattern:
                        try
                        {
                            if (System.Text.RegularExpressions.Regex.IsMatch(normalizedPath, exclusion.Path,
                                System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                            return true;
                        }
                        catch { }
                        break;

                    case ExclusionType.FileName:
                        string fileName = Path.GetFileName(normalizedPath);
                        if (fileName.Equals(excludedPath, StringComparison.OrdinalIgnoreCase))
                            return true;
                        break;
                }
            }

            return false;
        }

        public bool IsRegistryKeyExcluded(string keyPath)
        {
            string normalized = keyPath.ToUpperInvariant();

            foreach (var exclusion in _exclusions.Where(e => e.IsActive && e.Type == ExclusionType.RegistryKey))
            {
                if (normalized.StartsWith(exclusion.Path.ToUpperInvariant()))
                    return true;
            }

            return false;
        }

        public List<ExclusionEntry> GetAllExclusions()
        {
            return _exclusions.OrderByDescending(e => e.AddedAt).ToList();
        }

        public async Task<bool> LoadFromFileAsync(string filePath)
        {
            return await Task.Run(() =>
            {
                try
                {
                    if (!File.Exists(filePath))
                    {
                        _logger.LogError($"Exclusion file not found: {filePath}");
                        return false;
                    }

                    string json = File.ReadAllText(filePath);
                    var loaded = JsonSerializer.Deserialize<List<ExclusionEntry>>(json);

                    if (loaded != null)
                    {
                        foreach (var entry in loaded)
                        {
                            if (!_exclusions.Any(e => e.Path.Equals(entry.Path, StringComparison.OrdinalIgnoreCase)))
                            {
                                entry.Id = Guid.NewGuid().ToString();
                                entry.AddedAt = DateTime.Now;
                                _exclusions.Add(entry);
                            }
                        }

                        SaveExclusions();
                        _logger.LogInfo($"Loaded {loaded.Count} exclusions from {filePath}");
                        return true;
                    }

                    return false;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Load exclusions from file failed");
                    return false;
                }
            });
        }

        public async Task<bool> ExportToFileAsync(string filePath)
        {
            return await Task.Run(() =>
            {
                try
                {
                    var options = new JsonSerializerOptions { WriteIndented = true };
                    string json = JsonSerializer.Serialize(_exclusions, options);
                    File.WriteAllText(filePath, json);
                    _logger.LogInfo($"Exported {_exclusions.Count} exclusions to {filePath}");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Export exclusions failed");
                    return false;
                }
            });
        }

        public static List<ExclusionEntry> GetDefaultGameSaveExclusions()
        {
            return new List<ExclusionEntry>
            {
                new ExclusionEntry { Path = @"%ProgramFiles(x86)%\Steam\userdata", Type = ExclusionType.StartsWith, Reason = "Steam game saves", IsActive = true },
                new ExclusionEntry { Path = @"%UserProfile%\Documents\My Games", Type = ExclusionType.StartsWith, Reason = "Game saves", IsActive = true },
                new ExclusionEntry { Path = @"%AppData%\Roaming", Type = ExclusionType.StartsWith, Reason = "Application data may include saves", IsActive = false },
                new ExclusionEntry { Path = @"%ProgramFiles(x86)%\Steam\userdata\*\760\remote", Type = ExclusionType.Pattern, Reason = "Steam screenshots", IsActive = true },
            };
        }

        private string NormalizePath(string path)
        {
            try
            {
                return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path)).TrimEnd('\\');
            }
            catch
            {
                return path;
            }
        }
    }

    public class ExclusionEntry
    {
        public string Id { get; set; }
        public string Path { get; set; }
        public ExclusionType Type { get; set; }
        public string Reason { get; set; }
        public DateTime AddedAt { get; set; }
        public bool IsActive { get; set; }
    }

    public enum ExclusionType
    {
        Exact,             
        StartsWith,         
        Contains,           
        Pattern,          
        FileName,          
        RegistryKey        
    }
}
