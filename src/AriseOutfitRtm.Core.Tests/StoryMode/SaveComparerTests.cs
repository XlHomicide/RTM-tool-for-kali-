using System;
using System.IO;
using AriseOutfitRtm.Core.StoryMode;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode
{
    public class SaveComparerTests : IDisposable
    {
        private readonly string tempDir;

        public SaveComparerTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-storymode-compare-" + Guid.NewGuid());
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        private string WriteFile(string name, byte[] content)
        {
            string path = Path.Combine(tempDir, name);
            File.WriteAllBytes(path, content);
            return path;
        }

        [Fact]
        public void Compare_ReportsIdenticalForSameBytes()
        {
            string a = WriteFile("a", new byte[] { 1, 2, 3 });
            string b = WriteFile("b", new byte[] { 1, 2, 3 });

            SaveComparisonResult result = SaveComparer.Compare(a, b);

            Assert.True(result.Identical);
            Assert.Null(result.FirstDifferingOffset);
        }

        [Fact]
        public void Compare_FindsFirstDifferingByteOffset()
        {
            string a = WriteFile("a", new byte[] { 1, 2, 3, 4, 5 });
            string b = WriteFile("b", new byte[] { 1, 2, 9, 4, 5 });

            SaveComparisonResult result = SaveComparer.Compare(a, b);

            Assert.False(result.Identical);
            Assert.Equal(2, result.FirstDifferingOffset);
        }

        [Fact]
        public void Compare_ReportsDifferentSizes()
        {
            string a = WriteFile("a", new byte[] { 1, 2, 3 });
            string b = WriteFile("b", new byte[] { 1, 2, 3, 4 });

            SaveComparisonResult result = SaveComparer.Compare(a, b);

            Assert.False(result.Identical);
            Assert.Equal(3, result.SizeA);
            Assert.Equal(4, result.SizeB);
            Assert.Equal(3, result.FirstDifferingOffset);
        }

        [Fact]
        public void Compare_EmptyFilesAreIdentical()
        {
            string a = WriteFile("a", Array.Empty<byte>());
            string b = WriteFile("b", Array.Empty<byte>());

            SaveComparisonResult result = SaveComparer.Compare(a, b);

            Assert.True(result.Identical);
        }
    }
}
