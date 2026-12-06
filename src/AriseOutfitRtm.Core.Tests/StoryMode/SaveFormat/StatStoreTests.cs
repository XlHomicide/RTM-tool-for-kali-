using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class StatStoreTests
    {
        [Fact]
        public void Load_LocatesAllThreeTables()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            byte[] body = SyntheticSave.BuildDecryptedBody(psin);
            BlockContainer container = BlockContainer.Parse(body);

            StatStore stats = StatStore.Load(container);

            Assert.Equal(3, stats.Tables.Count);
        }

        [Fact]
        public void GetInt_ReadsEachCharactersCash()
        {
            Dictionary<string, int> cash = new()
            {
                ["SP0_TOTAL_CASH"] = 100_000,
                ["SP1_TOTAL_CASH"] = 250_000,
                ["SP2_TOTAL_CASH"] = 5_000,
            };
            byte[] psin = SyntheticSave.BuildPsinBlock(cash);
            BlockContainer container = BlockContainer.Parse(SyntheticSave.BuildDecryptedBody(psin));
            StatStore stats = StatStore.Load(container);

            Assert.Equal(100_000, stats.GetInt("SP0_TOTAL_CASH"));
            Assert.Equal(250_000, stats.GetInt("SP1_TOTAL_CASH"));
            Assert.Equal(5_000, stats.GetInt("SP2_TOTAL_CASH"));
        }

        [Fact]
        public void SetInt_WritesInPlaceAndGetIntReflectsIt()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            BlockContainer container = BlockContainer.Parse(SyntheticSave.BuildDecryptedBody(psin));
            StatStore stats = StatStore.Load(container);

            stats.SetInt("SP0_TOTAL_CASH", 999_999);

            Assert.Equal(999_999, stats.GetInt("SP0_TOTAL_CASH"));
        }

        [Fact]
        public void SetInt_DoesNotAffectOtherCharactersCash()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            BlockContainer container = BlockContainer.Parse(SyntheticSave.BuildDecryptedBody(psin));
            StatStore stats = StatStore.Load(container);
            int franklinBefore = stats.GetInt("SP1_TOTAL_CASH");
            int trevorBefore = stats.GetInt("SP2_TOTAL_CASH");

            stats.SetInt("SP0_TOTAL_CASH", 777);

            Assert.Equal(franklinBefore, stats.GetInt("SP1_TOTAL_CASH"));
            Assert.Equal(trevorBefore, stats.GetInt("SP2_TOTAL_CASH"));
        }

        [Fact]
        public void GetInt_ThrowsForAnUnknownStatName()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            BlockContainer container = BlockContainer.Parse(SyntheticSave.BuildDecryptedBody(psin));
            StatStore stats = StatStore.Load(container);

            Assert.Throws<KeyNotFoundException>(() => stats.GetInt("NOT_A_REAL_STAT"));
        }

        [Fact]
        public void GetFloat_ReadsStoryCompletion()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            BlockContainer container = BlockContainer.Parse(SyntheticSave.BuildDecryptedBody(psin));
            StatStore stats = StatStore.Load(container);

            Assert.Equal(42.5f, stats.GetFloat("TOTAL_PROGRESS_MADE"));
        }

        [Fact]
        public void GetUInt64_ReadsPlayingTime()
        {
            byte[] psin = SyntheticSave.BuildPsinBlock();
            BlockContainer container = BlockContainer.Parse(SyntheticSave.BuildDecryptedBody(psin));
            StatStore stats = StatStore.Load(container);

            Assert.True(stats.Has(StatKind.UInt64, "SP0_TOTAL_PLAYING_TIME"));
            Assert.True(stats.GetUInt64("SP0_TOTAL_PLAYING_TIME") > 0);
        }
    }
}
