using System;
using System.Collections.Generic;
using System.Linq;

namespace SteamCleaner.Services
{
    public class CommandLineParser
    {
        public CommandLineOptions Parse(string[] args)
        {
            var options = new CommandLineOptions();

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();

                switch (arg)
                {
                    case "--help":
                    case "-h":
                    case "/?":
                        options.ShowHelp = true;
                        break;

                    case "--scan":
                    case "-s":
                        options.ScanOnly = true;
                        break;

                    case "--clean":
                    case "-c":
                        options.Clean = true;
                        break;

                    case "--full":
                    case "-f":
                        options.FullClean = true;
                        break;

                    case "--steam":
                        options.CleanSteam = true;
                        break;

                    case "--faceit":
                        options.CleanFaceit = true;
                        break;

                    case "--vanguard":
                        options.CleanVanguard = true;
                        break;

                    case "--eac":
                        options.CleanEAC = true;
                        break;

                    case "--battleye":
                        options.CleanBattlEye = true;
                        break;

                    case "--windows":
                    case "--generic":
                        options.CleanGenericWindows = true;
                        break;

                    case "--dry-run":
                    case "-d":
                        options.DryRun = true;
                        break;

                    case "--silent":
                        options.Silent = true;
                        break;

                    case "--kill-processes":
                    case "-k":
                        options.KillProcesses = true;
                        break;

                    case "--restore-point":
                    case "-r":
                        options.CreateRestorePoint = true;
                        break;

                    case "--machine-guid":
                    case "-m":
                        options.ChangeMachineGuid = true;
                        break;

                    case "--shred":
                        options.UseFileShredder = true;
                        break;

                    case "--exclusions":
                        if (i + 1 < args.Length)
                        {
                            options.ExclusionFile = args[++i];
                        }
                        break;

                    case "--log":
                        if (i + 1 < args.Length)
                        {
                            options.LogFile = args[++i];
                        }
                        break;

                    case "--prefetch":
                        options.AnalyzePrefetch = true;
                        break;

                    case "--network":
                        options.CleanNetworkTraces = true;
                        break;

                    case "--recent":
                        options.CleanRecentFiles = true;
                        break;

                    case "--event-logs":
                        options.CleanEventLogs = true;
                        break;

                    case "--verify":
                        options.VerifyAfterClean = true;
                        break;

                    case "--all":
                        options.CleanSteam = true;
                        options.CleanFaceit = true;
                        options.CleanVanguard = true;
                        options.CleanEAC = true;
                        options.CleanBattlEye = true;
                        options.CleanGenericWindows = true;
                        options.CleanNetworkTraces = true;
                        options.CleanRecentFiles = true;
                        options.CleanEventLogs = true;
                        break;
                }
            }

            return options;
        }

        public string GetHelpText()
        {
            return @"
Steam & Anticheat Cleaner - Command Line Usage
===============================================

USAGE: SteamCleaner.exe [options]

OPTIONS:
  --help, -h, /?           Show this help message

CLEANING OPTIONS:
  --scan, -s               Scan only (preview what would be deleted)
  --clean, -c              Clean selected categories
  --full, -f               Full clean (all categories)
  --all                    Clean everything including advanced options

CATEGORY SELECTION:
  --steam                  Clean Steam traces
  --faceit                 Clean Faceit AC traces
  --vanguard               Clean Riot Vanguard traces
  --eac                    Clean Easy Anti-Cheat traces
  --battleye               Clean BattlEye traces
  --windows, --generic     Clean generic Windows traces

ADVANCED OPTIONS:
  --network                Clean network traces (DNS, ARP, netsh)
  --recent                 Clean recent files, jumplists, Explorer history
  --event-logs             Clean Windows Event Logs
  --prefetch               Analyze and clean gaming prefetch files

SAFETY OPTIONS:
  --dry-run, -d            Preview mode (no actual deletions)
  --restore-point, -r      Create system restore point before cleaning
  --kill-processes, -k     Auto-kill conflicting processes
  --machine-guid, -m       Change MachineGuid (with backup)
  --shred                  Use secure file shredding (3-pass overwrite)
  --verify                 Verify files were deleted after cleaning

OTHER OPTIONS:
  --silent                 No GUI, output to console only
  --exclusions <file>      Load exclusion list from file
  --log <file>             Save detailed log to file

EXAMPLES:
  SteamCleaner.exe --scan --steam
  SteamCleaner.exe --full --dry-run
  SteamCleaner.exe --all --silent --log clean.log
  SteamCleaner.exe --steam --faceit --kill-processes --restore-point
  SteamCleaner.exe --clean --steam --eac --prefetch --network

NOTE: Administrator privileges are required for most operations.
";
        }
    }

    public class CommandLineOptions
    {
        public bool ShowHelp { get; set; }
        public bool ScanOnly { get; set; }
        public bool Clean { get; set; }
        public bool FullClean { get; set; }

        public bool CleanSteam { get; set; }
        public bool CleanFaceit { get; set; }
        public bool CleanVanguard { get; set; }
        public bool CleanEAC { get; set; }
        public bool CleanBattlEye { get; set; }
        public bool CleanGenericWindows { get; set; }

        public bool CleanNetworkTraces { get; set; }
        public bool CleanRecentFiles { get; set; }
        public bool CleanEventLogs { get; set; }
        public bool AnalyzePrefetch { get; set; }

        public bool DryRun { get; set; }
        public bool CreateRestorePoint { get; set; }
        public bool KillProcesses { get; set; }
        public bool ChangeMachineGuid { get; set; }
        public bool UseFileShredder { get; set; }
        public bool VerifyAfterClean { get; set; }

        public bool Silent { get; set; }
        public string ExclusionFile { get; set; }
        public string LogFile { get; set; }

        public bool HasCategorySelection => CleanSteam || CleanFaceit || CleanVanguard ||
                                           CleanEAC || CleanBattlEye || CleanGenericWindows;

        public bool RequiresAdvancedServices => CleanNetworkTraces || CleanRecentFiles ||
                                               CleanEventLogs || AnalyzePrefetch;
    }
}
