using Microsoft.Win32;
using SteamCleaner.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SteamCleaner.Services
{
    public class RegistryBackup
    {
        private readonly string _backupDirectory;
        private readonly Logger _logger;
        private readonly List<BackupEntry> _backups;

        public RegistryBackup(Logger logger)
        {
            _logger = logger;
            _backupDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups");
            Directory.CreateDirectory(_backupDirectory);
            _backups = LoadExistingBackups();
        }

        public string BackupRegistryKey(string keyPath, RegistryHive hive)
        {
            try
            {
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string backupFileName = $"Backup_{hive}_{keyPath.Replace("\\", "_")}_{timestamp}.reg";
                string backupPath = Path.Combine(_backupDirectory, backupFileName);

                var process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "reg.exe",
                        Arguments = $"export \"{keyPath}\" \"{backupPath}\" /y",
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
                    var entry = new BackupEntry
                    {
                        Name = keyPath,
                        RegistryPath = keyPath,
                        BackupFilePath = backupPath,
                        CreatedAt = DateTime.Now,
                        Type = BackupType.RegistryKey
                    };

                    _backups.Add(entry);
                    SaveBackupIndex();

                    _logger.LogInfo($"Registry key backed up: {keyPath} -> {backupPath}");
                    return backupPath;
                }
                else
                {
                    _logger.LogError($"Failed to backup registry key: {keyPath}");
                    return null;
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Registry backup failed");
                return null;
            }
        }

        public string BackupRegistryValue(string keyPath, string valueName, object value, RegistryValueKind kind)
        {
            try
            {
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string backupFileName = $"Backup_Value_{keyPath.Replace("\\", "_")}_{valueName}_{timestamp}.reg";
                string backupPath = Path.Combine(_backupDirectory, backupFileName);

                var sb = new StringBuilder();
                sb.AppendLine("Windows Registry Editor Version 5.00");
                sb.AppendLine();
                sb.AppendLine($"[{keyPath}]");

                string valueData = FormatRegistryValue(value, kind);
                sb.AppendLine($"\"{valueName}\"={valueData}");

                File.WriteAllText(backupPath, sb.ToString());

                var entry = new BackupEntry
                {
                    Name = $"{keyPath}\\{valueName}",
                    RegistryPath = keyPath,
                    BackupFilePath = backupPath,
                    CreatedAt = DateTime.Now,
                    OriginalValue = value?.ToString(),
                    Type = BackupType.RegistryValue
                };

                _backups.Add(entry);
                SaveBackupIndex();

                _logger.LogInfo($"Registry value backed up: {keyPath}\\{valueName}");
                return backupPath;
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Registry value backup failed");
                return null;
            }
        }

        public bool RestoreBackup(BackupEntry entry)
        {
            try
            {
                if (!File.Exists(entry.BackupFilePath))
                {
                    _logger.LogError($"Backup file not found: {entry.BackupFilePath}");
                    return false;
                }

                var process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "reg.exe",
                        Arguments = $"import \"{entry.BackupFilePath}\"",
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
                    _logger.LogInfo($"Registry restored from backup: {entry.Name}");
                    return true;
                }
                else
                {
                    _logger.LogError($"Failed to restore registry backup: {entry.Name}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Registry restore failed");
                return false;
            }
        }

        public List<BackupEntry> GetAllBackups()
        {
            return _backups.OrderByDescending(b => b.CreatedAt).ToList();
        }

        public bool DeleteBackup(BackupEntry entry)
        {
            try
            {
                if (File.Exists(entry.BackupFilePath))
                {
                    File.Delete(entry.BackupFilePath);
                }

                _backups.Remove(entry);
                SaveBackupIndex();

                _logger.LogInfo($"Backup deleted: {entry.Name}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Delete backup failed");
                return false;
            }
        }

        private List<BackupEntry> LoadExistingBackups()
        {
            var backups = new List<BackupEntry>();
            string indexPath = Path.Combine(_backupDirectory, "backup_index.json");

            if (File.Exists(indexPath))
            {
                try
                {
                    string json = File.ReadAllText(indexPath);
                    backups = System.Text.Json.JsonSerializer.Deserialize<List<BackupEntry>>(json);
                }
                catch { }
            }

            return backups ?? new List<BackupEntry>();
        }

        private void SaveBackupIndex()
        {
            try
            {
                string indexPath = Path.Combine(_backupDirectory, "backup_index.json");
                string json = System.Text.Json.JsonSerializer.Serialize(_backups, new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true
                });
                File.WriteAllText(indexPath, json);
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Save backup index failed");
            }
        }

        private string FormatRegistryValue(object value, RegistryValueKind kind)
        {
            return kind switch
            {
                RegistryValueKind.String => $"\"{value}\"",
                RegistryValueKind.DWord => $"dword:{Convert.ToInt32(value):x8}",
                RegistryValueKind.QWord => $"qword:{Convert.ToInt64(value):x16}",
                RegistryValueKind.Binary => $"hex:{BitConverter.ToString((byte[])value).Replace("-", ",")}",
                RegistryValueKind.MultiString => $"hex(7):{string.Join(",", ((string[])value).SelectMany(s => Encoding.Unicode.GetBytes(s + "\0")).Select(b => b.ToString("x2")))}",
                _ => $"\"{value}\""
            };
        }
    }
}
