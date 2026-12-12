using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SteamCleaner.Utils
{
    public static class FileSystemHelper
    {
        public static List<string> EnumerateFilesSafe(string path, string searchPattern = "*", SearchOption option = SearchOption.AllDirectories)
        {
            var files = new List<string>();

            if (!Directory.Exists(path))
                return files;

            try
            {
                if (option == SearchOption.TopDirectoryOnly)
                {
                    files.AddRange(Directory.EnumerateFiles(path, searchPattern));
                }
                else
                {
                    var queue = new Queue<string>();
                    queue.Enqueue(path);

                    while (queue.Count > 0)
                    {
                        string currentPath = queue.Dequeue();

                        try
                        {
                            files.AddRange(Directory.EnumerateFiles(currentPath, searchPattern));

                            foreach (string subDir in Directory.EnumerateDirectories(currentPath))
                            {
                                queue.Enqueue(subDir);
                            }
                        }
                        catch (UnauthorizedAccessException) { }
                        catch (PathTooLongException) { }
                    }
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (DirectoryNotFoundException) { }

            return files;
        }

        public static bool DeleteFileSafe(string filePath, bool sendToRecycleBin = false)
        {
            try
            {
                if (!File.Exists(filePath))
                    return false;

                File.SetAttributes(filePath, FileAttributes.Normal);

                if (sendToRecycleBin)
                {
                    File.Delete(filePath);
                }
                else
                {
                    File.Delete(filePath);
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool DeleteDirectorySafe(string dirPath, bool recursive = true)
        {
            try
            {
                if (!Directory.Exists(dirPath))
                    return false;

                Directory.Delete(dirPath, recursive);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool DeleteDirectoryContentsSafe(string dirPath, string searchPattern = "*")
        {
            try
            {
                if (!Directory.Exists(dirPath))
                    return false;

                foreach (var file in Directory.EnumerateFiles(dirPath, searchPattern))
                {
                    DeleteFileSafe(file);
                }

                foreach (var subDir in Directory.EnumerateDirectories(dirPath))
                {
                    DeleteDirectorySafe(subDir, true);
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static async Task<List<string>> EnumerateFilesAsync(string path, string searchPattern = "*", CancellationToken cancellationToken = default)
        {
            return await Task.Run(() => EnumerateFilesSafe(path, searchPattern), cancellationToken);
        }

        public static string ExpandEnvironmentVariables(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            return Environment.ExpandEnvironmentVariables(path);
        }

        public static List<string> GetRunningProcesses(params string[] processNames)
        {
            var running = new List<string>();
            var allProcesses = System.Diagnostics.Process.GetProcesses();

            foreach (var name in processNames)
            {
                if (allProcesses.Any(p => p.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase)))
                {
                    running.Add(name);
                }
            }

            return running;
        }
    }
}
