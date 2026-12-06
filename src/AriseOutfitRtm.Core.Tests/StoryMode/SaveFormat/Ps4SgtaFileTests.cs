using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class Ps4SgtaFileTests
    {
        [Fact]
        public void WriteThenRead_RoundTripsTitleAndBody()
        {
            Ps4SgtaFile file = new()
            {
                Version = 1,
                Title = "MyStorySave",
                Reserved = new byte[Ps4SgtaFile.ReservedBytes],
                EncryptedBody = new byte[32],
            };

            byte[] bytes = file.Write();
            Ps4SgtaFile reread = Ps4SgtaFile.Read(bytes);

            Assert.Equal("MyStorySave", reread.Title);
            Assert.Equal(1u, reread.Version);
            Assert.Equal(file.EncryptedBody, reread.EncryptedBody);
        }

        [Fact]
        public void LooksLikePs4_IsTrueForAWrittenFile()
        {
            Ps4SgtaFile file = new() { Reserved = new byte[Ps4SgtaFile.ReservedBytes], EncryptedBody = new byte[16] };
            byte[] bytes = file.Write();

            Assert.True(Ps4SgtaFile.LooksLikePs4(bytes));
        }

        [Fact]
        public void LooksLikePs4_IsFalseForUnrelatedBytes()
        {
            byte[] junk = new byte[512];
            new Random(1).NextBytes(junk);
            junk[0] = 0xFF; // make sure it fails the "00 00 00" prefix check

            Assert.False(Ps4SgtaFile.LooksLikePs4(junk));
        }

        [Fact]
        public void Write_RecomputesTitleChecksumConsistentlyForTheSameTitle()
        {
            Ps4SgtaFile a = new() { Reserved = new byte[Ps4SgtaFile.ReservedBytes], EncryptedBody = new byte[16], Title = "Same" };
            Ps4SgtaFile b = new() { Reserved = new byte[Ps4SgtaFile.ReservedBytes], EncryptedBody = new byte[16], Title = "Same" };

            byte[] bytesA = a.Write();
            byte[] bytesB = b.Write();

            Assert.Equal(
                bytesA.AsSpan(Ps4SgtaFile.TitleChecksumOffset, 4).ToArray(),
                bytesB.AsSpan(Ps4SgtaFile.TitleChecksumOffset, 4).ToArray());
        }

        [Fact]
        public void Write_TitleChecksumDiffersForDifferentTitles()
        {
            Ps4SgtaFile a = new() { Reserved = new byte[Ps4SgtaFile.ReservedBytes], EncryptedBody = new byte[16], Title = "Alice" };
            Ps4SgtaFile b = new() { Reserved = new byte[Ps4SgtaFile.ReservedBytes], EncryptedBody = new byte[16], Title = "Bob" };

            byte[] bytesA = a.Write();
            byte[] bytesB = b.Write();

            Assert.NotEqual(
                bytesA.AsSpan(Ps4SgtaFile.TitleChecksumOffset, 4).ToArray(),
                bytesB.AsSpan(Ps4SgtaFile.TitleChecksumOffset, 4).ToArray());
        }

        [Fact]
        public void Reserved_RoundTripsExactBytes()
        {
            byte[] reserved = new byte[Ps4SgtaFile.ReservedBytes];
            new Random(3).NextBytes(reserved);
            Ps4SgtaFile file = new() { Reserved = reserved, EncryptedBody = new byte[16] };

            byte[] bytes = file.Write();
            Ps4SgtaFile reread = Ps4SgtaFile.Read(bytes);

            Assert.Equal(reserved, reread.Reserved);
        }
    }
}
