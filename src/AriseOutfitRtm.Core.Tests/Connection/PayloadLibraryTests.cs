using System;
using System.IO;
using System.Security.Cryptography;
using AriseOutfitRtm.Core.Connection;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.Connection
{
    public class PayloadLibraryTests : IDisposable
    {
        private readonly string tempDir;

        public PayloadLibraryTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-payloadlib-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Scan_MissingDirectory_ReturnsEmptyList()
        {
            Assert.Empty(PayloadLibrary.Scan(Path.Combine(tempDir, "does-not-exist")));
        }

        [Fact]
        public void Scan_EmptyDirectory_ReturnsEmptyList()
        {
            Assert.Empty(PayloadLibrary.Scan(tempDir));
        }

        [Fact]
        public void Scan_KnownFileName_GetsRealHashAndKnownDescription()
        {
            byte[] bytes = { 1, 2, 3, 4, 5 };
            string path = Path.Combine(tempDir, "ps4debug.bin");
            File.WriteAllBytes(path, bytes);

            var results = PayloadLibrary.Scan(tempDir);

            Assert.Single(results);
            PayloadInfo info = results[0];
            Assert.Equal("ps4debug.bin", info.FileName);
            Assert.Equal(bytes.Length, info.SizeBytes);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), info.Sha256);
            Assert.Contains("ps4debug-NG", info.Description);
        }

        [Fact]
        public void Scan_UnknownFileName_GetsNoKnownDescriptionButRealFacts()
        {
            string path = Path.Combine(tempDir, "mystery.bin");
            File.WriteAllBytes(path, new byte[] { 9, 9 });

            var results = PayloadLibrary.Scan(tempDir);

            Assert.Single(results);
            Assert.Equal("No known description for this file.", results[0].Description);
        }

        [Fact]
        public void Scan_IgnoresNonBinFiles()
        {
            File.WriteAllText(Path.Combine(tempDir, "readme.txt"), "hello");
            Assert.Empty(PayloadLibrary.Scan(tempDir));
        }
    }
}
