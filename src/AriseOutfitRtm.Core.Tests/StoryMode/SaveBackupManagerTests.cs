using System;
using System.IO;
using AriseOutfitRtm.Core.StoryMode;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode
{
    public class SaveBackupManagerTests : IDisposable
    {
        private readonly string tempDir;
        private readonly string backupDir;
        private readonly SaveBackupManager manager;

        public SaveBackupManagerTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-storymode-backup-" + Guid.NewGuid());
            Directory.CreateDirectory(tempDir);
            backupDir = Path.Combine(tempDir, "backups");
            manager = new SaveBackupManager(backupDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        private SaveFileInfo WriteFile(string name, byte[] content)
        {
            string path = Path.Combine(tempDir, name);
            File.WriteAllBytes(path, content);
            return new SaveFileInfo { FullPath = path, Name = name, IsDirectory = false, SizeBytes = content.Length };
        }

        [Fact]
        public void CreateBackup_CopiesFileContentExactly()
        {
            byte[] content = { 1, 2, 3, 4, 5 };
            SaveFileInfo save = WriteFile("SGTA5000", content);

            SaveBackupInfo backup = manager.CreateBackup(save);

            Assert.True(File.Exists(backup.BackupPath));
            Assert.Equal(content, File.ReadAllBytes(backup.BackupPath));
            Assert.Equal("SGTA5000", backup.OriginalName);
        }

        [Fact]
        public void CreateBackup_NeverOverwritesAnExistingBackup()
        {
            SaveFileInfo save = WriteFile("SGTA5000", new byte[] { 1 });

            SaveBackupInfo first = manager.CreateBackup(save);
            SaveBackupInfo second = manager.CreateBackup(save);

            Assert.NotEqual(first.BackupPath, second.BackupPath);
            Assert.True(File.Exists(first.BackupPath));
            Assert.True(File.Exists(second.BackupPath));
        }

        [Fact]
        public void CreateBackup_OriginalFileIsUntouched()
        {
            byte[] content = { 7, 7, 7 };
            SaveFileInfo save = WriteFile("SGTA5000", content);

            manager.CreateBackup(save);

            Assert.Equal(content, File.ReadAllBytes(save.FullPath));
        }

        [Fact]
        public void Restore_RefusesToOverwriteWithoutConfirmation()
        {
            SaveFileInfo save = WriteFile("SGTA5000", new byte[] { 1 });
            SaveBackupInfo backup = manager.CreateBackup(save);

            Assert.Throws<IOException>(() => manager.Restore(backup.BackupPath, save.FullPath, overwrite: false));
        }

        [Fact]
        public void Restore_WritesBackupContentWhenConfirmed()
        {
            SaveFileInfo save = WriteFile("SGTA5000", new byte[] { 1, 1, 1 });
            SaveBackupInfo backup = manager.CreateBackup(save);

            File.WriteAllBytes(save.FullPath, new byte[] { 9, 9, 9, 9 });
            manager.Restore(backup.BackupPath, save.FullPath, overwrite: true);

            Assert.Equal(new byte[] { 1, 1, 1 }, File.ReadAllBytes(save.FullPath));
        }

        [Fact]
        public void ListBackups_ReturnsNewestFirstWithOriginalName()
        {
            SaveFileInfo save = WriteFile("SGTA5000", new byte[] { 1 });
            manager.CreateBackup(save);

            var backups = manager.ListBackups();

            Assert.Single(backups);
            Assert.Equal("SGTA5000", backups[0].OriginalName);
        }

        [Fact]
        public void CreateBackup_CopiesWholeDirectoryForPs4Container()
        {
            string containerDir = Path.Combine(tempDir, "save1");
            Directory.CreateDirectory(Path.Combine(containerDir, "sce_sys"));
            File.WriteAllBytes(Path.Combine(containerDir, "sce_sys", "keystone"), new byte[] { 2, 2 });
            File.WriteAllBytes(Path.Combine(containerDir, "savedata"), new byte[] { 3, 3, 3 });

            SaveFileInfo save = new()
            {
                FullPath = containerDir,
                Name = "save1",
                IsDirectory = true,
                SizeBytes = 5,
            };

            SaveBackupInfo backup = manager.CreateBackup(save);

            Assert.True(Directory.Exists(backup.BackupPath));
            Assert.Equal(new byte[] { 2, 2 }, File.ReadAllBytes(Path.Combine(backup.BackupPath, "sce_sys", "keystone")));
            Assert.Equal(new byte[] { 3, 3, 3 }, File.ReadAllBytes(Path.Combine(backup.BackupPath, "savedata")));
        }
    }
}
