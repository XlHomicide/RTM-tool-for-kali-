using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class BlockContainerTests
    {
        [Fact]
        public void BuildDecryptedBody_ProducesAValidChecksum()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            byte[] body = SyntheticSave.BuildDecryptedBody(psin);

            BlockContainer container = BlockContainer.Parse(body);

            Assert.True(container.Verify().IsValid);
        }

        [Fact]
        public void Verify_FailsWhenBlockDataIsTamperedWithoutRebuilding()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            byte[] body = SyntheticSave.BuildDecryptedBody(psin);
            BlockContainer container = BlockContainer.Parse(body);

            SaveBlock psinBlock = container.Blocks.First(b => b.Id == "PSIN");
            psinBlock.Data[0] ^= 0xFF;

            Assert.False(container.Verify().IsValid);
        }

        [Fact]
        public void Build_RecomputesChecksumAfterEditing()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            byte[] body = SyntheticSave.BuildDecryptedBody(psin);
            BlockContainer container = BlockContainer.Parse(body);

            SaveBlock psinBlock = container.Blocks.First(b => b.Id == "PSIN");
            psinBlock.Data[0] ^= 0xFF;

            byte[] rebuilt = container.Build();
            BlockContainer reparsed = BlockContainer.Parse(rebuilt);

            Assert.True(reparsed.Verify().IsValid);
        }

        [Fact]
        public void Parse_ThrowsWhenThereIsNoChksBlock()
        {
            byte[] junk = new byte[32];
            Assert.Throws<SaveFormatException>(() => BlockContainer.Parse(junk));
        }

        [Fact]
        public void Serialize_RoundTripsBlockBytesExactly()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            byte[] body = SyntheticSave.BuildDecryptedBody(psin);
            BlockContainer container = BlockContainer.Parse(body);

            byte[] reserialized = container.Serialize();

            Assert.Equal(body.Length, reserialized.Length);
            Assert.Equal(body, reserialized);
        }
    }
}
