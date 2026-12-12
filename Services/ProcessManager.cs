using SteamCleaner.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class ProcessManager
    {
        private readonly Logger _logger;

        private static readonly List<string> KnownProcesses = new()
        {
            "steam", "steamservice", "steamwebhelper",
            "faceit", "faceitclient", "faceitac",
            "vgc", "vgtray",
            "easyanticheat",
            "beservice", "bedaisy",
            "cs2", "csgo", "valorant", "fortnite", "pubg",
            "apex_legends", "rainbowsix", "r6extraction"
        };

        public ProcessManager(Logger logger)
        {
            _logger = logger;
        }

        public List<RunningProcessInfo> GetConflictingProcesses()
        {
            var running = new List<RunningProcessInfo>();
            var allProcesses = Process.GetProcesses();

            foreach (var proc in allProcesses)
            {
                try
                {
                    string procName = proc.ProcessName.ToLowerInvariant();

                    if (KnownProcesses.Any(known => procName.Contains(known) || known.Contains(procName)))
                    {
                        running.Add(new RunningProcessInfo
                        {
                            Name = proc.ProcessName,
                            Id = proc.Id,
                            MainWindowTitle = proc.MainWindowTitle,
                            Path = proc.MainModule?.FileName ?? "Unknown"
                        });
                    }
                }
                catch (Exception)
                {
                }
            }

            return running.DistinctBy(p => p.Id).ToList();
        }

        public bool KillProcess(int processId, string reason = "")
        {
            try
            {
                var process = Process.GetProcessById(processId);
                string name = process.ProcessName;

                process.Kill();
                process.WaitForExit(5000);

                _logger.LogDeleted($"Terminated process: {name} (PID: {processId}){(!string.IsNullOrEmpty(reason) ? $" - {reason}" : "")}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Failed to kill process {processId}: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> KillProcessAsync(int processId, string reason = "")
        {
            return await Task.Run(() => KillProcess(processId, reason));
        }

        public async Task<KillResult> KillAllConflictingProcessesAsync(bool autoKill = false)
        {
            var result = new KillResult();
            var processes = GetConflictingProcesses();

            if (!processes.Any())
            {
                _logger.LogInfo("No conflicting processes found.");
                return result;
            }

            _logger.LogWarning($"Found {processes.Count} conflicting process(es):");
            foreach (var proc in processes)
            {
                _logger.LogInfo($"  - {proc.Name} (PID: {proc.Id}){(!string.IsNullOrEmpty(proc.MainWindowTitle) ? $" - {proc.MainWindowTitle}" : "")}");
            }

            if (autoKill)
            {
                foreach (var proc in processes)
                {
                    if (await KillProcessAsync(proc.Id, "auto-kill for cleaning"))
                    {
                        result.Killed.Add(proc);
                    }
                    else
                    {
                        result.Failed.Add(proc);
                    }
                }
            }

            result.Found = processes;
            return result;
        }

        public List<ProcessLockInfo> GetProcessesLockingFile(string filePath)
        {
            var lockingProcesses = new List<ProcessLockInfo>();

            try
            {
                if (IsFileLocked(filePath))
                {
                    var allProcesses = Process.GetProcesses();
                    foreach (var proc in allProcesses)
                    {
                        try
                        {
                            if (KnownProcesses.Any(k => proc.ProcessName.ToLower().Contains(k)))
                            {
                                lockingProcesses.Add(new ProcessLockInfo
                                {
                                    ProcessId = proc.Id,
                                    ProcessName = proc.ProcessName,
                                    LockedPath = filePath
                                });
                            }
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error checking file locks for {filePath}: {ex.Message}");
            }

            return lockingProcesses;
        }

        private bool IsFileLocked(string filePath)
        {
            try
            {
                if (!System.IO.File.Exists(filePath))
                    return false;

                using var stream = System.IO.File.Open(filePath, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None);
                return false;
            }
            catch (System.IO.IOException)
            {
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public class RunningProcessInfo
    {
        public string Name { get; set; }
        public int Id { get; set; }
        public string MainWindowTitle { get; set; }
        public string Path { get; set; }
    }

    public class ProcessLockInfo
    {
        public int ProcessId { get; set; }
        public string ProcessName { get; set; }
        public string LockedPath { get; set; }
    }

    public class KillResult
    {
        public List<RunningProcessInfo> Found { get; set; } = new();
        public List<RunningProcessInfo> Killed { get; set; } = new();
        public List<RunningProcessInfo> Failed { get; set; } = new();
    }
}
