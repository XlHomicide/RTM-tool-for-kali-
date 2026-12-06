using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AriseOutfitRtm.Core.StoryMode
{
    /// <summary>One backup copy of a save, made before this tool touched anything.</summary>
    public sealed class SaveBackupInfo
    {
        public string BackupPath { get; init; } = string.Empty;
        public string OriginalName { get; init; } = string.Empty;
        public DateTime CreatedUtc { get; init; }
    }

    /// <summary>
    /// Plain file-system backup/restore for a save file or PS4 save-container
    /// folder. This never reads or modifies save content - it only copies bytes,
    /// so it works correctly regardless of whether the save's internal format is
    /// understood or encrypted.
    /// </summary>
    public sealed class SaveBackupManager
    {
        private readonly string backupRootDirectory;

        public SaveBackupManager(string backupRootDirectory)
        {
            this.backupRootDirectory = backupRootDirectory;
            Directory.CreateDirectory(backupRootDirectory);
        }

        /// <summary>Copies the save (file or whole folder) into a new, timestamped backup. Never touches the original.</summary>
        public SaveBackupInfo CreateBackup(SaveFileInfo save)
        {
            DateTime now = DateTime.UtcNow;
            string stamp = now.ToString("yyyyMMdd-HHmmss");
            string destinationName = $"{save.Name}__{stamp}";
            string destinationPath = Path.Combine(backupRootDirectory, destinationName);

            int suffix = 2;
            while (Directory.Exists(destinationPath) || File.Exists(destinationPath))
            {
                destinationPath = Path.Combine(backupRootDirectory, $"{destinationName}_{suffix++}");
            }

            if (save.IsDirectory)
                CopyDirectoryRecursive(save.FullPath, destinationPath);
            else
                File.Copy(save.FullPath, destinationPath, overwrite: false);

            return new SaveBackupInfo
            {
                BackupPath = destinationPath,
                OriginalName = save.Name,
                CreatedUtc = now,
            };
        }

        /// <summary>Restores a backup to a destination path. Refuses to overwrite an existing path unless the caller explicitly asks for it (the GUI must confirm with the user first).</summary>
        public void Restore(string backupPath, string destinationPath, bool overwrite)
        {
            bool backupIsDirectory = Directory.Exists(backupPath);
            bool destinationExists = backupIsDirectory ? Directory.Exists(destinationPath) : File.Exists(destinationPath);

            if (destinationExists && !overwrite)
                throw new IOException($"'{destinationPath}' already exists. Restore was not confirmed to overwrite it.");

            if (backupIsDirectory)
            {
                if (destinationExists)
                    Directory.Delete(destinationPath, recursive: true);
                CopyDirectoryRecursive(backupPath, destinationPath);
            }
            else
            {
                File.Copy(backupPath, destinationPath, overwrite: true);
            }
        }

        public IReadOnlyList<SaveBackupInfo> ListBackups()
        {
            List<SaveBackupInfo> backups = new();

            foreach (string path in Directory.EnumerateFileSystemEntries(backupRootDirectory))
            {
                string name = Path.GetFileName(path);
                DateTime created = Directory.Exists(path)
                    ? Directory.GetLastWriteTimeUtc(path)
                    : File.GetLastWriteTimeUtc(path);

                int split = name.LastIndexOf("__", StringComparison.Ordinal);
                string originalName = split > 0 ? name[..split] : name;

                backups.Add(new SaveBackupInfo
                {
                    BackupPath = path,
                    OriginalName = originalName,
                    CreatedUtc = created,
                });
            }

            return backups.OrderByDescending(b => b.CreatedUtc).ToList();
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destinationDir)
        {
            Directory.CreateDirectory(destinationDir);
            foreach (string dir in Directory.GetDirectories(sourceDir, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(sourceDir, dir);
                Directory.CreateDirectory(Path.Combine(destinationDir, relative));
            }

            foreach (string file in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(sourceDir, file);
                string destFile = Path.Combine(destinationDir, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destFile)!);
                File.Copy(file, destFile, overwrite: false);
            }
        }
    }
}
