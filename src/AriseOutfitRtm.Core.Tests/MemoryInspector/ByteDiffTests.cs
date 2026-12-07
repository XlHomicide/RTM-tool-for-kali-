using AriseOutfitRtm.Core.MemoryInspector;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.MemoryInspector
{
    public class ByteDiffTests
    {
        [Fact]
        public void ChangedOffsets_FindsDifferingBytes()
        {
            byte[] before = { 1, 2, 3, 4 };
            byte[] after = { 1, 9, 3, 8 };

            var changed = ByteDiff.ChangedOffsets(before, after);

            Assert.Equal(new[] { 1, 3 }, changed);
        }

        [Fact]
        public void ChangedOffsets_IdenticalArrays_ReturnsEmpty()
        {
            byte[] data = { 1, 2, 3 };
            Assert.Empty(ByteDiff.ChangedOffsets(data, (byte[])data.Clone()));
        }

        [Fact]
        public void ChangedOffsets_DifferentLengths_StopsAtShorterLength()
        {
            byte[] before = { 1, 2, 3 };
            byte[] after = { 1, 9 };

            var changed = ByteDiff.ChangedOffsets(before, after);

            Assert.Equal(new[] { 1 }, changed);
        }
    }
}
