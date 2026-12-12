using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class ShaderCacheCleaner
    {
        private readonly Logger _logger;

        public ShaderCacheCleaner(Logger logger)
        {
            _logger = logger;
        }

        public async Task<ShaderCacheResult> AnalyzeAsync(CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var result = new ShaderCacheResult();

                AnalyzeSteamShaderCache(result, cancellationToken);
                AnalyzeDirectXShaderCache(result, cancellationToken);
                AnalyzeNvidiaShaderCache(result, cancellationToken);
                AnalyzeAMDShaderCache(result, cancellationToken);
                AnalyzeIntelShaderCache(result, cancellationToken);

                return result;
            }, cancellationToken);
        }

        public async Task<ShaderCleanResult> CleanAsync(ShaderCacheResult analysis, bool dryRun = false, CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var result = new ShaderCleanResult();

                foreach (var cacheFile in analysis.SteamShaderFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    DeleteShaderFile(cacheFile, "Steam", result, dryRun);
                }

                foreach (var cacheFile in analysis.DirectXShaderFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    DeleteShaderFile(cacheFile, "DirectX", result, dryRun);
                }

                foreach (var cacheFile in analysis.NvidiaCacheFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    DeleteShaderFile(cacheFile, "NVIDIA", result, dryRun);
                }

                foreach (var cacheFile in analysis.AMDCacheFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    DeleteShaderFile(cacheFile, "AMD", result, dryRun);
                }

                foreach (var cacheFile in analysis.IntelCacheFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    DeleteShaderFile(cacheFile, "Intel", result, dryRun);
                }

                foreach (var folder in analysis.EmptyCacheFolders.Where(Directory.Exists))
                {
                    try
                    {
                        if (!dryRun)
                        {
                            if (IsDirectoryEmpty(folder))
                            {
                                Directory.Delete(folder);
                            }
                        }
                        result.EmptyFoldersRemoved++;
                    }
                    catch { }
                }

                _logger.LogInfo($"Shader cache clean complete. Files: {result.FilesDeleted}, Space freed: {result.SpaceFreed / 1024 / 1024} MB");

                return result;
            }, cancellationToken);
        }

        private void AnalyzeSteamShaderCache(ShaderCacheResult result, CancellationToken cancellationToken)
        {
            try
            {
                string steamPath = GetSteamPath();
                if (string.IsNullOrEmpty(steamPath))
                    return;

                string shaderCachePath = Path.Combine(steamPath, "appcache", "shadercache");
                if (Directory.Exists(shaderCachePath))
                {
                    foreach (var file in Directory.GetFiles(shaderCachePath, "*.vkcache", SearchOption.AllDirectories))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.SteamShaderFiles.Add(file);
                    }
                    foreach (var file in Directory.GetFiles(shaderCachePath, "*.precache", SearchOption.AllDirectories))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.SteamShaderFiles.Add(file);
                    }
                }

                string userdataPath = Path.Combine(steamPath, "userdata");
                if (Directory.Exists(userdataPath))
                {
                    foreach (var accountDir in Directory.GetDirectories(userdataPath))
                    {
                        string configPath = Path.Combine(accountDir, "config");
                        if (Directory.Exists(configPath))
                        {
                            foreach (var file in Directory.GetFiles(configPath, "*.vkcache", SearchOption.AllDirectories))
                            {
                                cancellationToken.ThrowIfCancellationRequested();
                                result.SteamShaderFiles.Add(file);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private void AnalyzeDirectXShaderCache(ShaderCacheResult result, CancellationToken cancellationToken)
        {
            try
            {
                string localLow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).Replace("Local", "LocalLow"));
                string dxCachePath = Path.Combine(localLow, "Microsoft");

                if (Directory.Exists(dxCachePath))
                {
                    foreach (var file in Directory.GetFiles(dxCachePath, "D3DSCache.bin", SearchOption.AllDirectories))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.DirectXShaderFiles.Add(file);
                    }
                }

                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string dxShaderCache = Path.Combine(localAppData, "Microsoft", "DirectX Shader Cache");
                if (Directory.Exists(dxShaderCache))
                {
                    result.DirectXShaderFiles.AddRange(Directory.GetFiles(dxShaderCache, "*", SearchOption.AllDirectories));
                }

                string windowsTemp = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "Temp");
                if (Directory.Exists(windowsTemp))
                {
                    foreach (var file in Directory.GetFiles(windowsTemp, "D3D*.cache", SearchOption.TopDirectoryOnly))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.DirectXShaderFiles.Add(file);
                    }
                }
            }
            catch { }
        }

        private void AnalyzeNvidiaShaderCache(ShaderCacheResult result, CancellationToken cancellationToken)
        {
            try
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string nvCachePath = Path.Combine(localAppData, "NVIDIA", "DXCache");

                if (Directory.Exists(nvCachePath))
                {
                    foreach (var file in Directory.GetFiles(nvCachePath, "*.bin"))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.NvidiaCacheFiles.Add(file);
                    }
                    foreach (var file in Directory.GetFiles(nvCachePath, "*.toc"))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.NvidiaCacheFiles.Add(file);
                    }
                }

                string nvGlCache = Path.Combine(localAppData, "NVIDIA", "GLCache");
                if (Directory.Exists(nvGlCache))
                {
                    result.NvidiaCacheFiles.AddRange(Directory.GetFiles(nvGlCache, "*", SearchOption.AllDirectories));
                }
            }
            catch { }
        }

        private void AnalyzeAMDShaderCache(ShaderCacheResult result, CancellationToken cancellationToken)
        {
            try
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string amdCachePath = Path.Combine(localAppData, "AMD", "DxCache");

                if (Directory.Exists(amdCachePath))
                {
                    result.AMDCacheFiles.AddRange(Directory.GetFiles(amdCachePath, "*", SearchOption.AllDirectories));
                }

                string amdGlCache = Path.Combine(localAppData, "AMD", "GLCache");
                if (Directory.Exists(amdGlCache))
                {
                    result.AMDCacheFiles.AddRange(Directory.GetFiles(amdGlCache, "*", SearchOption.AllDirectories));
                }
            }
            catch { }
        }

        private void AnalyzeIntelShaderCache(ShaderCacheResult result, CancellationToken cancellationToken)
        {
            try
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string intelCachePath = Path.Combine(localAppData, "Intel");

                if (Directory.Exists(intelCachePath))
                {
                    foreach (var file in Directory.GetFiles(intelCachePath, "*.cache", SearchOption.AllDirectories))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.IntelCacheFiles.Add(file);
                    }
                    foreach (var file in Directory.GetFiles(intelCachePath, "*.shader", SearchOption.AllDirectories))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.IntelCacheFiles.Add(file);
                    }
                }
            }
            catch { }
        }

        private void DeleteShaderFile(string filePath, string type, ShaderCleanResult result, bool dryRun)
        {
            try
            {
                var info = new FileInfo(filePath);
                long size = info.Length;

                if (!dryRun)
                {
                    File.Delete(filePath);
                }

                result.FilesDeleted++;
                result.SpaceFreed += size;

                if (result.FilesDeleted <= 10 || result.FilesDeleted % 100 == 0)
                {
                    _logger.LogInfo($"{(dryRun ? "[DRY RUN] " : "")}Deleted {type} shader: {Path.GetFileName(filePath)}");
                }
            }
            catch (Exception ex)
            {
                result.Errors.Add($"Failed to delete {filePath}: {ex.Message}");
            }
        }

        private bool IsDirectoryEmpty(string path)
        {
            return !Directory.EnumerateFileSystemEntries(path).Any();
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

    public class ShaderCacheResult
    {
        public List<string> SteamShaderFiles { get; set; } = new();
        public List<string> DirectXShaderFiles { get; set; } = new();
        public List<string> NvidiaCacheFiles { get; set; } = new();
        public List<string> AMDCacheFiles { get; set; } = new();
        public List<string> IntelCacheFiles { get; set; } = new();
        public List<string> EmptyCacheFolders { get; set; } = new();

        public int TotalFiles => SteamShaderFiles.Count + DirectXShaderFiles.Count + NvidiaCacheFiles.Count + AMDCacheFiles.Count + IntelCacheFiles.Count;
    }

    public class ShaderCleanResult
    {
        public int FilesDeleted { get; set; }
        public int EmptyFoldersRemoved { get; set; }
        public long SpaceFreed { get; set; }
        public List<string> Errors { get; set; } = new();
    }
}
