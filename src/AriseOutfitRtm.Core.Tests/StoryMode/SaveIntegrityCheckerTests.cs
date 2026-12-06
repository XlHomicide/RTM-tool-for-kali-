using System;
using System.IO;
using AriseOutfitRtm.Core.StoryMode;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode
{
    public class SaveIntegrityCheckerTests : IDisposable
    {
        private readonly string tempDir;

        public SaveIntegrityCheckerTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-storymode-hash-" + Guid.NewGuid());
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void ComputeSha256Hex_IsStableForSameContent()
        {
            string path = Path.Combine(tempDir, "a");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });

            string hash1 = SaveIntegrityChecker.ComputeSha256Hex(path);
            string hash2 = SaveIntegrityChecker.ComputeSha256Hex(path);

            Assert.Equal(hash1, hash2);
            Assert.Equal(64, hash1.Length);
        }

        [Fact]
        public void ComputeSha256Hex_DiffersForDifferentContent()
        {
            string a = Path.Combine(tempDir, "a");
            string b = Path.Combine(tempDir, "b");
            File.WriteAllBytes(a, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(b, new byte[] { 1, 2, 4 });

            Assert.NotEqual(SaveIntegrityChecker.ComputeSha256Hex(a), SaveIntegrityChecker.ComputeSha256Hex(b));
        }

        [Fact]
        public void Matches_IsCaseInsensitiveAndTrims()
        {
            string path = Path.Combine(tempDir, "a");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            string hash = SaveIntegrityChecker.ComputeSha256Hex(path);

            Assert.True(SaveIntegrityChecker.Matches(path, "  " + hash.ToUpperInvariant() + "  "));
        }

        [Fact]
        public void Matches_IsFalseForWrongHash()
        {
            string path = Path.Combine(tempDir, "a");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });

            Assert.False(SaveIntegrityChecker.Matches(path, new string('0', 64)));
        }

        [Fact]
        public void ComputeSha256Hex_ForDirectory_IsStableAndChangesWithContent()
        {
            string dir = Path.Combine(tempDir, "container");
            Directory.CreateDirectory(Path.Combine(dir, "sce_sys"));
            File.WriteAllBytes(Path.Combine(dir, "sce_sys", "param.sfo"), new byte[] { 1, 2 });
            File.WriteAllBytes(Path.Combine(dir, "savedata"), new byte[] { 3, 4, 5 });
            SaveFileInfo save = new() { FullPath = dir, Name = "container", IsDirectory = true };

            string hash1 = SaveIntegrityChecker.ComputeSha256Hex(save);
            string hash2 = SaveIntegrityChecker.ComputeSha256Hex(save);
            Assert.Equal(hash1, hash2);

            File.WriteAllBytes(Path.Combine(dir, "savedata"), new byte[] { 9, 9, 9 });
            string hash3 = SaveIntegrityChecker.ComputeSha256Hex(save);
            Assert.NotEqual(hash1, hash3);
        }
    }
}
