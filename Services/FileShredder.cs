using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class FileShredder
    {
        private readonly Logger _logger;
        private readonly int _passes;

        public FileShredder(Logger logger, int passes = 3)
        {
            _logger = logger;
            _passes = passes;
        }

        public async Task<bool> ShredFileAsync(string filePath, CancellationToken cancellationToken = default)
        {
            return await Task.Run(() => ShredFile(filePath, cancellationToken), cancellationToken);
        }

        public bool ShredFile(string filePath, CancellationToken cancellationToken = default)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    _logger.LogError($"File not found for shredding: {filePath}");
                    return false;
                }

                var fileInfo = new FileInfo(filePath);
                long fileSize = fileInfo.Length;

                _logger.LogInfo($"Shredding file: {filePath} ({FormatBytes(fileSize)}) with {_passes} passes");

                File.SetAttributes(filePath, FileAttributes.Normal);

                for (int pass = 1; pass <= _passes; pass++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    byte[] pattern = GetPatternForPass(pass, fileSize);
                    OverwriteFile(filePath, pattern, fileSize);

                    _logger.LogInfo($"  Pass {pass}/{_passes} complete");
                }

                if (_passes >= 3)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    OverwriteWithRandom(filePath, fileSize, cancellationToken);
                    _logger.LogInfo($"  Random pass complete");
                }

                string finalPath = ObscureFileName(filePath);

                File.Delete(finalPath);

                _logger.LogDeleted($"File securely shredded: {filePath}");
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, $"Failed to shred file: {filePath}");
                return false;
            }
        }

        public async Task<bool> ShredDirectoryAsync(string dirPath, bool recursive = true, CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                try
                {
                    if (!Directory.Exists(dirPath))
                    {
                        _logger.LogError($"Directory not found for shredding: {dirPath}");
                        return false;
                    }

                    _logger.LogInfo($"Shredding directory: {dirPath}");

                    var files = Directory.EnumerateFiles(dirPath, "*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);

                    foreach (var file in files)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        ShredFile(file, cancellationToken);
                    }

                    if (recursive)
                    {
                        var subDirs = Directory.EnumerateDirectories(dirPath, "*", SearchOption.AllDirectories);
                        var sortedDirs = subDirs.OrderByDescending(d => d.Length);

                        foreach (var subDir in sortedDirs)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            Directory.Delete(subDir);
                        }
                    }

                    Directory.Delete(dirPath);

                    _logger.LogDeleted($"Directory securely shredded: {dirPath}");
                    return true;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, $"Failed to shred directory: {dirPath}");
                    return false;
                }
            }, cancellationToken);
        }

        private byte[] GetPatternForPass(int pass, long fileSize)
        {
            byte patternByte = pass switch
            {
                1 => 0x00,    
                2 => 0xFF,    
                _ => 0x55     
            };

            int bufferSize = (int)Math.Min(1024 * 1024, fileSize);
            byte[] buffer = new byte[bufferSize];

            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] = patternByte;
            }

            return buffer;
        }

        private void OverwriteFile(string filePath, byte[] pattern, long fileSize)
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.None);
            long bytesWritten = 0;

            while (bytesWritten < fileSize)
            {
                int bytesToWrite = (int)Math.Min(pattern.Length, fileSize - bytesWritten);
                stream.Write(pattern, 0, bytesToWrite);
                bytesWritten += bytesToWrite;
            }

            stream.Flush();
        }

        private void OverwriteWithRandom(string filePath, long fileSize, CancellationToken cancellationToken)
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.None);
            using var rng = RandomNumberGenerator.Create();

            byte[] buffer = new byte[1024 * 1024];   
            long bytesWritten = 0;

            while (bytesWritten < fileSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int bytesToWrite = (int)Math.Min(buffer.Length, fileSize - bytesWritten);
                rng.GetBytes(buffer, 0, bytesToWrite);
                stream.Write(buffer, 0, bytesToWrite);
                bytesWritten += bytesToWrite;
            }

            stream.Flush();
        }

        private string ObscureFileName(string originalPath)
        {
            string dir = Path.GetDirectoryName(originalPath);
            string ext = Path.GetExtension(originalPath);
            string newName;
            string newPath;

            for (int i = 0; i < 3; i++)
            {
                newName = Path.GetRandomFileName().Replace(".", "");
                newPath = Path.Combine(dir, newName + ext);

                try
                {
                    File.Move(originalPath, newPath);
                    originalPath = newPath;
                }
                catch
                {
                }
            }

            return originalPath;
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
}
