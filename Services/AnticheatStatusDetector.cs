using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class AnticheatStatusDetector
    {
        private readonly Logger _logger;

        public AnticheatStatusDetector(Logger logger)
        {
            _logger = logger;
        }

        public async Task<AnticheatStatusResult> DetectAllAsync(CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var result = new AnticheatStatusResult();

                result.VanguardStatus = DetectVanguard();
                result.EACStatus = DetectEAC();
                result.BattlEyeStatus = DetectBattlEye();
                result.FaceitStatus = DetectFaceit();
                result.SteamStatus = DetectSteam();

                return result;
            }, cancellationToken);
        }

        private AnticheatInfo DetectVanguard()
        {
            var info = new AnticheatInfo { Name = "Riot Vanguard" };

            var vgcService = ServiceController.GetServices().FirstOrDefault(s => s.ServiceName == "vgc");
            info.ServiceRunning = vgcService?.Status == ServiceControllerStatus.Running;

            info.DriverLoaded = IsDriverLoaded("vgk.sys");
            info.ProcessesRunning = GetRunningProcesses("vgc", "vgtray");

            string vanguardPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Riot Vanguard");
            info.IsInstalled = Directory.Exists(vanguardPath);

            info.Status = info.ServiceRunning || info.DriverLoaded ? AnticheatState.Active : AnticheatState.Inactive;

            return info;
        }

        private AnticheatInfo DetectEAC()
        {
            var info = new AnticheatInfo { Name = "Easy Anti-Cheat" };

            info.ProcessesRunning = GetRunningProcesses("EasyAntiCheat");

            string eacPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "EasyAntiCheat");
            info.IsInstalled = Directory.Exists(eacPath);

            var eacService = ServiceController.GetServices().FirstOrDefault(s => s.ServiceName.Contains("EasyAntiCheat"));
            info.ServiceRunning = eacService?.Status == ServiceControllerStatus.Running;

            info.Status = info.ServiceRunning || info.ProcessesRunning.Any() ? AnticheatState.Active : AnticheatState.Inactive;

            return info;
        }

        private AnticheatInfo DetectBattlEye()
        {
            var info = new AnticheatInfo { Name = "BattlEye" };

            var beService = ServiceController.GetServices().FirstOrDefault(s => s.ServiceName == "BEService");
            info.ServiceRunning = beService?.Status == ServiceControllerStatus.Running;

            info.DriverLoaded = IsDriverLoaded("BEDaisy.sys");
            info.ProcessesRunning = GetRunningProcesses("BEService");

            string bePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "BattlEye");
            info.IsInstalled = Directory.Exists(bePath);

            info.Status = info.ServiceRunning || info.DriverLoaded ? AnticheatState.Active : AnticheatState.Inactive;

            return info;
        }

        private AnticheatInfo DetectFaceit()
        {
            var info = new AnticheatInfo { Name = "FACEIT Anti-Cheat" };

            info.ProcessesRunning = GetRunningProcesses("FACEIT", "FACEITClient", "FACEITService");

            string faceitPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FACEIT AC");
            info.IsInstalled = Directory.Exists(faceitPath);

            var faceitService = ServiceController.GetServices().FirstOrDefault(s => s.ServiceName.Contains("FACEIT"));
            info.ServiceRunning = faceitService?.Status == ServiceControllerStatus.Running;

            info.Status = info.ServiceRunning || info.ProcessesRunning.Any() ? AnticheatState.Active : AnticheatState.Inactive;

            return info;
        }

        private AnticheatInfo DetectSteam()
        {
            var info = new AnticheatInfo { Name = "Steam" };

            info.ProcessesRunning = GetRunningProcesses("Steam", "steamwebhelper", "GameOverlayUI");
            info.IsInstalled = !string.IsNullOrEmpty(GetSteamPath());
            info.Status = info.ProcessesRunning.Any() ? AnticheatState.Active : AnticheatState.Inactive;

            return info;
        }

        private List<string> GetRunningProcesses(params string[] processNames)
        {
            var running = new List<string>();

            foreach (var name in processNames)
            {
                try
                {
                    var processes = Process.GetProcessesByName(name);
                    running.AddRange(processes.Select(p => $"{p.ProcessName} (PID: {p.Id})"));
                }
                catch { }
            }

            return running;
        }

        private bool IsDriverLoaded(string driverName)
        {
            try
            {
                string driversPath = Path.Combine(Environment.SystemDirectory, "drivers", driverName);
                return File.Exists(driversPath);
            }
            catch
            {
                return false;
            }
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

        public void LogStatus(AnticheatStatusResult status)
        {
            _logger.LogInfo("=== Anticheat Status ===");

            LogAnticheat(status.VanguardStatus);
            LogAnticheat(status.EACStatus);
            LogAnticheat(status.BattlEyeStatus);
            LogAnticheat(status.FaceitStatus);
            LogAnticheat(status.SteamStatus);
        }

        private void LogAnticheat(AnticheatInfo info)
        {
            string state = info.Status == AnticheatState.Active ? "ACTIVE" : "INACTIVE";
            string details = "";

            if (info.Status == AnticheatState.Active)
            {
                var parts = new List<string>();
                if (info.ServiceRunning) parts.Add("Service");
                if (info.DriverLoaded) parts.Add("Driver");
                if (info.ProcessesRunning.Any()) parts.Add($"{info.ProcessesRunning.Count} Processes");
                details = " [" + string.Join(", ", parts) + "]";
            }

            _logger.LogInfo($"{info.Name}: {state}{details}");

            foreach (var proc in info.ProcessesRunning)
            {
                _logger.LogInfo($"  - {proc}");
            }
        }
    }

    public class AnticheatStatusResult
    {
        public AnticheatInfo VanguardStatus { get; set; }
        public AnticheatInfo EACStatus { get; set; }
        public AnticheatInfo BattlEyeStatus { get; set; }
        public AnticheatInfo FaceitStatus { get; set; }
        public AnticheatInfo SteamStatus { get; set; }

        public bool AnyActive =>
            VanguardStatus?.Status == AnticheatState.Active ||
            EACStatus?.Status == AnticheatState.Active ||
            BattlEyeStatus?.Status == AnticheatState.Active ||
            FaceitStatus?.Status == AnticheatState.Active;
    }

    public class AnticheatInfo
    {
        public string Name { get; set; }
        public AnticheatState Status { get; set; }
        public bool IsInstalled { get; set; }
        public bool ServiceRunning { get; set; }
        public bool DriverLoaded { get; set; }
        public List<string> ProcessesRunning { get; set; } = new();
    }

    public enum AnticheatState
    {
        Inactive,
        Active
    }
}
