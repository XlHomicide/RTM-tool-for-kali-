using System;
using System.IO;
using System.Linq;
using AriseOutfitRtm.Core.StoryMode;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode
{
    public class SaveFileScannerTests : IDisposable
    {
        private readonly string tempDir;

        public SaveFileScannerTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-storymode-scan-" + Guid.NewGuid());
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Scan_ThrowsForMissingDirectory()
        {
            Assert.Throws<DirectoryNotFoundException>(() => SaveFileScanner.Scan(Path.Combine(tempDir, "nope")));
        }

        [Fact]
        public void Scan_RecognizesPcProfileSaveNaming()
        {
            File.WriteAllBytes(Path.Combine(tempDir, "SGTA50000"), new byte[] { 1, 2, 3 });

            var results = SaveFileScanner.Scan(tempDir);

            SaveFileInfo found = Assert.Single(results);
            Assert.Equal(SaveKind.PcProfileSave, found.Kind);
            Assert.Equal(3, found.SizeBytes);
            Assert.False(found.IsDirectory);
        }

        [Fact]
        public void Scan_RecognizesPs4ContainerByScSysFolder()
        {
            string container = Path.Combine(tempDir, "CUSA00419-0050440102DB4A8D85");
            Directory.CreateDirectory(Path.Combine(container, "sce_sys"));
            File.WriteAllBytes(Path.Combine(container, "sce_sys", "param.sfo"), new byte[16]);
            File.WriteAllBytes(Path.Combine(container, "savedata"), new byte[100]);

            var results = SaveFileScanner.Scan(tempDir);

            SaveFileInfo found = Assert.Single(results);
            Assert.Equal(SaveKind.Ps4ContainerExport, found.Kind);
            Assert.True(found.IsDirectory);
            Assert.Equal(116, found.SizeBytes);
        }

        [Fact]
        public void Scan_StillListsUnrecognizedFiles()
        {
            File.WriteAllBytes(Path.Combine(tempDir, "notes.txt"), new byte[] { 9 });

            var results = SaveFileScanner.Scan(tempDir);

            SaveFileInfo found = Assert.Single(results);
            Assert.Equal(SaveKind.Unknown, found.Kind);
        }

        [Fact]
        public void Scan_DoesNotRecurseIntoAPs4ContainerItAlreadyDescribed()
        {
            string container = Path.Combine(tempDir, "save1");
            Directory.CreateDirectory(Path.Combine(container, "sce_sys"));
            File.WriteAllBytes(Path.Combine(container, "sce_sys", "keystone"), new byte[96]);

            var results = SaveFileScanner.Scan(tempDir);

            Assert.Single(results);
            Assert.DoesNotContain(results, r => r.Name == "sce_sys");
        }

        [Fact]
        public void Scan_OrdersNewestFirst()
        {
            string older = Path.Combine(tempDir, "SGTA50000");
            string newer = Path.Combine(tempDir, "SGTA50001");
            File.WriteAllBytes(older, new byte[1]);
            File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddDays(-1));
            File.WriteAllBytes(newer, new byte[1]);
            File.SetLastWriteTimeUtc(newer, DateTime.UtcNow);

            var results = SaveFileScanner.Scan(tempDir);

            Assert.Equal("SGTA50001", results[0].Name);
            Assert.Equal("SGTA50000", results[1].Name);
        }
    }
}
