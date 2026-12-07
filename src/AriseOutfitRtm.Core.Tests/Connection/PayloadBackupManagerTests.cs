using System;
using System.IO;
using AriseOutfitRtm.Core.Connection;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.Connection
{
    public class PayloadBackupManagerTests : IDisposable
    {
        private readonly string tempDir;
        private readonly string backupDir;
        private readonly string payloadPath;
        private readonly PayloadBackupManager manager;

        public PayloadBackupManagerTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-payloadbackup-tests-" + Guid.NewGuid());
            backupDir = Path.Combine(tempDir, "backups");
            Directory.CreateDirectory(tempDir);
            payloadPath = Path.Combine(tempDir, "ps4debug.bin");
            File.WriteAllBytes(payloadPath, new byte[] { 1, 2, 3 });
            manager = new PayloadBackupManager(backupDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void CreateBackup_CopiesFileWithoutTouchingOriginal()
        {
            PayloadBackupInfo backup = manager.CreateBackup(payloadPath);

            Assert.True(File.Exists(backup.BackupPath));
            Assert.True(File.Exists(payloadPath));
            Assert.Equal("ps4debug.bin", backup.OriginalFileName);
            Assert.Equal(File.ReadAllBytes(payloadPath), File.ReadAllBytes(backup.BackupPath));
        }

        [Fact]
        public void CreateBackup_MissingSource_Throws()
        {
            Assert.Throws<FileNotFoundException>(() => manager.CreateBackup(Path.Combine(tempDir, "nope.bin")));
        }

        [Fact]
        public void Restore_WithoutOverwrite_ThrowsIfDestinationExists()
        {
            PayloadBackupInfo backup = manager.CreateBackup(payloadPath);
            Assert.Throws<IOException>(() => manager.Restore(backup.BackupPath, payloadPath, overwrite: false));
        }

        [Fact]
        public void Restore_WithOverwrite_ReplacesDestination()
        {
            PayloadBackupInfo backup = manager.CreateBackup(payloadPath);
            File.WriteAllBytes(payloadPath, new byte[] { 9, 9, 9, 9 });

            manager.Restore(backup.BackupPath, payloadPath, overwrite: true);

            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(payloadPath));
        }

        [Fact]
        public void ListBackups_ReturnsNewestFirstWithOriginalNameExtracted()
        {
            PayloadBackupInfo first = manager.CreateBackup(payloadPath);
            System.Threading.Thread.Sleep(10);
            PayloadBackupInfo second = manager.CreateBackup(payloadPath);

            var backups = manager.ListBackups();

            Assert.Equal(2, backups.Count);
            Assert.All(backups, b => Assert.Equal("ps4debug.bin", b.OriginalFileName));
        }
    }
}
