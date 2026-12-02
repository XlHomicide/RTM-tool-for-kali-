using System;
using System.IO;
using AriseOutfitRtm.Core.GameCompat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    public class GameCompatibilityTests : IDisposable
    {
        private readonly string tempFile;

        public GameCompatibilityTests()
        {
            tempFile = Path.GetTempFileName();
            File.WriteAllText(tempFile, "[1.57]\nallowed_title_ids = CUSA00411, CUSA00419\n");
        }

        public void Dispose() => File.Delete(tempFile);

        [Fact]
        public void IsTitleIdSupported_IsCaseInsensitive()
        {
            GameCompatibility compat = GameCompatibility.Load(tempFile, "1.57");
            Assert.True(compat.IsTitleIdSupported("cusa00411"));
        }

        [Fact]
        public void IsPatchSupported_RejectsDifferentVersion()
        {
            GameCompatibility compat = GameCompatibility.Load(tempFile, "1.57");
            Assert.False(compat.IsPatchSupported("1.58"));
        }

        [Fact]
        public void Load_ThrowsWhenAllowedTitleIdsMissing()
        {
            string badFile = Path.GetTempFileName();
            try
            {
                File.WriteAllText(badFile, "[1.57]\nsomething_else = 1\n");
                Assert.Throws<InvalidOperationException>(() => GameCompatibility.Load(badFile, "1.57"));
            }
            finally
            {
                File.Delete(badFile);
            }
        }
    }
}
