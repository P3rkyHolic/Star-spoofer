using System;

namespace SteamCleaner.Models
{
    public class BackupEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; }
        public string RegistryPath { get; set; }
        public string BackupFilePath { get; set; }
        public DateTime CreatedAt { get; set; }
        public string OriginalValue { get; set; }
        public BackupType Type { get; set; }
    }

    public enum BackupType
    {
        RegistryKey,
        RegistryValue,
        File
    }
}
