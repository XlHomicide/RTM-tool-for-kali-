using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AriseOutfitRtm.Core.Connection
{
    public sealed class PayloadBackupInfo
    {
        public string BackupPath { get; init; } = string.Empty;
        public string OriginalFileName { get; init; } = string.Empty;
        public DateTime CreatedUtc { get; init; }
    }

    /// <summary>
    /// Plain file backup/restore for one payload file (e.g. payload/ps4debug.bin),
    /// in case it's ever swapped for a different build. Pure file copy - never
    /// reads or alters the payload's bytes.
    /// </summary>
    public sealed class PayloadBackupManager
    {
        private readonly string backupRootDirectory;

        public PayloadBackupManager(string backupRootDirectory)
        {
            this.backupRootDirectory = backupRootDirectory;
            Directory.CreateDirectory(backupRootDirectory);
        }

        public PayloadBackupInfo CreateBackup(string payloadPath)
        {
            if (!File.Exists(payloadPath))
                throw new FileNotFoundException("Payload file not found.", payloadPath);

            DateTime now = DateTime.UtcNow;
            string originalName = Path.GetFileName(payloadPath);
            string destinationName = $"{originalName}__{now:yyyyMMdd-HHmmss}";
            string destinationPath = Path.Combine(backupRootDirectory, destinationName);

            int suffix = 2;
            while (File.Exists(destinationPath))
                destinationPath = Path.Combine(backupRootDirectory, $"{destinationName}_{suffix++}");

            File.Copy(payloadPath, destinationPath, overwrite: false);

            return new PayloadBackupInfo
            {
                BackupPath = destinationPath,
                OriginalFileName = originalName,
                CreatedUtc = now,
            };
        }

        public void Restore(string backupPath, string destinationPath, bool overwrite)
        {
            if (File.Exists(destinationPath) && !overwrite)
                throw new IOException($"'{destinationPath}' already exists. Restore was not confirmed to overwrite it.");

            File.Copy(backupPath, destinationPath, overwrite: true);
        }

        public List<PayloadBackupInfo> ListBackups()
        {
            if (!Directory.Exists(backupRootDirectory))
                return new List<PayloadBackupInfo>();

            return Directory.GetFiles(backupRootDirectory)
                .Select(path => new PayloadBackupInfo
                {
                    BackupPath = path,
                    OriginalFileName = ExtractOriginalName(Path.GetFileName(path)),
                    CreatedUtc = File.GetLastWriteTimeUtc(path),
                })
                .OrderByDescending(b => b.CreatedUtc)
                .ToList();
        }

        private static string ExtractOriginalName(string backupFileName)
        {
            int index = backupFileName.LastIndexOf("__", StringComparison.Ordinal);
            return index > 0 ? backupFileName[..index] : backupFileName;
        }
    }
}
