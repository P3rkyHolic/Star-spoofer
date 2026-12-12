using System;
using System.Diagnostics;
using System.Management;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class SystemRestoreManager
    {
        private readonly Logger _logger;

        public SystemRestoreManager(Logger logger)
        {
            _logger = logger;
        }

        public bool IsSystemRestoreAvailable()
        {
            try
            {
                var scope = new ManagementScope("\\\\.\\root\\default");
                var sysRestore = new ManagementClass(scope, new ManagementPath("SystemRestore"), null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> CreateRestorePointAsync(string description)
        {
            return await Task.Run(() => CreateRestorePoint(description));
        }

        public bool CreateRestorePoint(string description)
        {
            try
            {
                _logger.LogInfo("Creating system restore point...");

                try
                {
                    var scope = new ManagementScope("\\\\.\\root\\default");
                    var sysRestore = new ManagementClass(scope, new ManagementPath("SystemRestore"), null);
                    var parameters = sysRestore.GetMethodParameters("CreateRestorePoint");

                    parameters["Description"] = $"SteamCleaner - {description}";
                    parameters["RestorePointType"] = 12;  
                    parameters["EventType"] = 100;  

                    sysRestore.InvokeMethod("CreateRestorePoint", parameters, null);

                    _logger.LogInfo("System restore point created successfully via WMI.");
                    return true;
                }
                catch (Exception wmiEx)
                {
                    _logger.LogWarning($"WMI restore point creation failed: {wmiEx.Message}");
                }

                try
                {
                    var psCommand = $"Checkpoint-Computer -Description 'SteamCleaner - {description.Replace("'", "''")}' -RestorePointType 'MODIFY_SETTINGS'";
                    var result = RunPowerShellCommand(psCommand);

                    if (result)
                    {
                        _logger.LogInfo("System restore point created successfully via PowerShell.");
                        return true;
                    }
                }
                catch (Exception psEx)
                {
                    _logger.LogWarning($"PowerShell restore point creation failed: {psEx.Message}");
                }

                try
                {
                    var process = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = "wmic.exe",
                            Arguments = $"/Namespace:\\\\root\\default Path SystemRestore Call CreateRestorePoint \"SteamCleaner - {description}\", 100, 12",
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
                        _logger.LogInfo("System restore point created successfully via WMIC.");
                        return true;
                    }
                }
                catch (Exception wmicEx)
                {
                    _logger.LogWarning($"WMIC restore point creation failed: {wmicEx.Message}");
                }

                _logger.LogError("Failed to create system restore point using all available methods.");
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Create restore point failed");
                return false;
            }
        }

        public async Task<ListRestorePointsResult> ListRestorePointsAsync()
        {
            return await Task.Run(() => ListRestorePoints());
        }

        public ListRestorePointsResult ListRestorePoints()
        {
            var result = new ListRestorePointsResult();

            try
            {
                var scope = new ManagementScope("\\\\.\\root\\default");
                var query = new ObjectQuery("SELECT * FROM SystemRestore");
                using var searcher = new ManagementObjectSearcher(scope, query);
                using var results = searcher.Get();

                foreach (ManagementObject obj in results)
                {
                    try
                    {
                        var rp = new RestorePointInfo
                        {
                            SequenceNumber = Convert.ToInt32(obj["SequenceNumber"]),
                            Description = obj["Description"]?.ToString() ?? "Unknown",
                            CreationTime = ManagementDateTimeConverter.ToDateTime(obj["CreationTime"].ToString()),
                            RestorePointType = Convert.ToInt32(obj["RestorePointType"])
                        };

                        result.RestorePoints.Add(rp);
                    }
                    catch { }
                }

                result.RestorePoints.Sort((a, b) => b.CreationTime.CompareTo(a.CreationTime));
                _logger.LogInfo($"Found {result.RestorePoints.Count} restore points.");
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "List restore points failed");
                result.Error = ex.Message;
            }

            return result;
        }

        public async Task<bool> RestoreToPointAsync(int sequenceNumber)
        {
            return await Task.Run(() => RestoreToPoint(sequenceNumber));
        }

        public bool RestoreToPoint(int sequenceNumber)
        {
            try
            {
                _logger.LogWarning($"Starting system restore to point #{sequenceNumber}...");

                var scope = new ManagementScope("\\\\.\\root\\default");
                var sysRestore = new ManagementClass(scope, new ManagementPath("SystemRestore"), null);
                using var parameters = sysRestore.GetMethodParameters("Restore");

                parameters["SequenceNumber"] = sequenceNumber;
                sysRestore.InvokeMethod("Restore", parameters, null);

                _logger.LogInfo("System restore initiated. Computer will restart.");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "System restore failed");
                return false;
            }
        }

        private bool RunPowerShellCommand(string command)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = $"-ExecutionPolicy Bypass -Command \"{command}\"",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        Verb = "runas"
                    }
                };

                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode == 0)
                return true;

                if (!string.IsNullOrEmpty(error))
                {
                    _logger.LogError($"PowerShell error: {error}");
                }

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "PowerShell command failed");
                return false;
            }
        }
    }

    public class RestorePointInfo
    {
        public int SequenceNumber { get; set; }
        public string Description { get; set; }
        public DateTime CreationTime { get; set; }
        public int RestorePointType { get; set; }

        public string TypeName => RestorePointType switch
        {
            0 => "APPLICATION_INSTALL",
            1 => "APPLICATION_UNINSTALL",
            10 => "DEVICE_DRIVER_INSTALL",
            12 => "MODIFY_SETTINGS",
            13 => "CANCELLED_OPERATION",
            _ => "OTHER"
        };
    }

    public class ListRestorePointsResult
    {
        public List<RestorePointInfo> RestorePoints { get; set; } = new();
        public string Error { get; set; }
    }
}
