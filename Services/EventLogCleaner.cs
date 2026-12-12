using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class EventLogCleaner
    {
        private readonly Logger _logger;

        private static readonly List<string> AnticheatEventSources = new()
        {
            "Steam",
            "Steam Client",
            "SteamService",
            "FACEIT",
            "FACEIT AC",
            "FACEIT Anti-Cheat",
            "Vanguard",
            "Riot Vanguard",
            "vgc",
            "EasyAntiCheat",
            "EAC",
            "BattlEye",
            "BEService",
            "Microsoft-Windows-Security-Auditing",
            "Microsoft-Windows-CodeIntegrity",
            "EasyAntiCheat_SYS",
            "BattlEye Service"
        };

        private static readonly List<string> TargetEventLogs = new()
        {
            "Application",
            "System",
            "Security",
            "Setup",
            "Microsoft-Windows-CodeIntegrity/Operational",
            "Microsoft-Windows-Windows Defender/Operational",
            "Microsoft-Windows-Security-Mitigations/KernelMode",
            "Microsoft-Windows-Security-Mitigations/UserMode"
        };

        public EventLogCleaner(Logger logger)
        {
            _logger = logger;
        }

        public async Task<EventLogScanResult> ScanAnticheatEventsAsync()
        {
            return await Task.Run(() => ScanAnticheatEvents());
        }

        public EventLogScanResult ScanAnticheatEvents()
        {
            var result = new EventLogScanResult();

            try
            {
                foreach (var logName in TargetEventLogs)
                {
                    try
                    {
                        ScanEventLogForAnticheat(logName, result);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Could not scan log {logName}: {ex.Message}");
                    }
                }

                _logger.LogInfo($"Found {result.EventEntries.Count} anticheat-related event log entries.");
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Scan anticheat events failed");
            }

            return result;
        }

        private void ScanEventLogForAnticheat(string logName, EventLogScanResult result)
        {
            try
            {
                var query = new EventLogQuery(logName, PathType.LogName);
                using var reader = new EventLogReader(query);

                EventRecord entry;
                while ((entry = reader.ReadEvent()) != null)
                {
                    using (entry)
                    {
                        string providerName = entry.ProviderName?.ToLower() ?? "";
                        string message = entry.FormatDescription()?.ToLower() ?? "";

                        bool isAnticheatRelated = AnticheatEventSources.Any(source =>
                            providerName.Contains(source.ToLower()) ||
                            message.Contains(source.ToLower()) ||
                            message.Contains("steam") ||
                            message.Contains("faceit") ||
                            message.Contains("vanguard") ||
                            message.Contains("easyanticheat") ||
                            message.Contains("battleye"));

                        if (isAnticheatRelated)
                        {
                            result.EventEntries.Add(new EventLogEntryInfo
                            {
                                LogName = logName,
                                RecordId = entry.RecordId ?? 0,
                                ProviderName = entry.ProviderName,
                                TimeCreated = entry.TimeCreated,
                                Level = entry.Level ?? 0,
                                Message = entry.FormatDescription()?.Substring(0, Math.Min(200, entry.FormatDescription()?.Length ?? 0)) + "..."
                            });
                        }
                    }
                }
            }
            catch (EventLogNotFoundException)
            {
            }
        }

        public async Task<ClearResult> ClearAnticheatEventsAsync()
        {
            return await Task.Run(() => ClearAnticheatEvents());
        }

        public ClearResult ClearAnticheatEvents()
        {
            var result = new ClearResult();

            foreach (var logName in TargetEventLogs)
            {
                try
                {
                    if (ClearEventLog(logName))
                    {
                        result.ClearedLogs++;
                        _logger.LogDeleted($"Cleared event log: {logName}");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Failed to clear {logName}: {ex.Message}");
                    result.Errors.Add($"{logName}: {ex.Message}");
                }
            }

            try
            {
                ClearWithWevtUtil();
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"wevtutil clearing had issues: {ex.Message}");
            }

            return result;
        }

        private bool ClearEventLog(string logName)
        {
            try
            {
                if (!logName.Contains("/"))    
                {
                    try
                    {
                        using var eventLog = new EventLog(logName);
                        eventLog.Clear();
                        return true;
                    }
                    catch { }
                }

                try
                {
                    using var session = new EventLogSession();
                    session.ClearLog(logName);
                    return true;
                }
                catch { }

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError($"ClearEventLog error for {logName}: {ex.Message}");
                return false;
            }
        }

        private void ClearWithWevtUtil()
        {
            var anticheatChannels = new List<string>
            {
                "Application",
                "System"
            };

            foreach (var channel in anticheatChannels)
            {
                try
                {
                    var process = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = "wevtutil.exe",
                            Arguments = $"cl \"{channel}\"",
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        }
                    };

                    process.Start();
                    process.WaitForExit();

                    if (process.ExitCode == 0)
                    {
                        _logger.LogDeleted($"Cleared event log via wevtutil: {channel}");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"wevtutil clear failed for {channel}: {ex.Message}");
                }
            }
        }

        public async Task<ClearResult> ExportAndClearAnticheatEventsAsync(string exportPath)
        {
            await ExportAnticheatEventsAsync(exportPath);
            return await ClearAnticheatEventsAsync();
        }

        public async Task<bool> ExportAnticheatEventsAsync(string exportPath)
        {
            return await Task.Run(() =>
            {
                try
                {
                    var scanResult = ScanAnticheatEvents();

                    var lines = new List<string>
                    {
                        "LogName,RecordId,ProviderName,TimeCreated,Level,Message"
                    };

                    foreach (var entry in scanResult.EventEntries)
                    {
                        var message = entry.Message?.Replace("\"", "\"\"") ?? "";
                        lines.Add($"\"{entry.LogName}\",{entry.RecordId},\"{entry.ProviderName}\",{entry.TimeCreated},{entry.Level},\"{message}\"");
                    }

                    System.IO.File.WriteAllLines(exportPath, lines);
                    _logger.LogInfo($"Exported {scanResult.EventEntries.Count} event entries to {exportPath}");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Export anticheat events failed");
                    return false;
                }
            });
        }
    }

    public class EventLogScanResult
    {
        public List<EventLogEntryInfo> EventEntries { get; set; } = new();
        public int TotalCount => EventEntries.Count;
    }

    public class EventLogEntryInfo
    {
        public string LogName { get; set; }
        public long RecordId { get; set; }
        public string ProviderName { get; set; }
        public DateTime? TimeCreated { get; set; }
        public byte? Level { get; set; }
        public string Message { get; set; }
    }

    public class ClearResult
    {
        public int ClearedLogs { get; set; }
        public List<string> Errors { get; set; } = new();
    }
}
