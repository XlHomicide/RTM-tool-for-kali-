using System.Linq;
using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class StrangersAndFreaksTests
    {
        private static GtaVPs4SaveDocument LoadSynthetic()
        {
            byte[] bytes = SyntheticSave.BuildPs4SaveFileWithMissions();
            string path = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllBytes(path, bytes);
            return GtaVPs4SaveDocument.Load(path);
        }

        [Fact]
        public void Load_ReturnsAllSixtyThreeMissions()
        {
            var doc = LoadSynthetic();
            Assert.Equal(63, doc.StrangersAndFreaks.Count);
        }

        [Fact]
        public void Load_NoneAreCompletedYet()
        {
            var doc = LoadSynthetic();
            Assert.All(doc.StrangersAndFreaks, m => Assert.False(m.Completed));
        }

        [Fact]
        public void Load_NamesAndCharactersMatchTheGameTable()
        {
            var doc = LoadSynthetic();
            StrangerMission abigail1 = doc.StrangersAndFreaks.First(m => m.Script == "Abigail1");

            Assert.Equal("Death at Sea", abigail1.Name);
            Assert.Equal("Abigail", abigail1.Character);
        }

        [Fact]
        public void SetCompleted_MarksAMissionDoneAndAssignsOrderZero()
        {
            var doc = LoadSynthetic();
            StrangerMission barry1 = doc.StrangersAndFreaks.First(m => m.Script == "Barry1");

            doc.StrangersAndFreaks.SetCompleted(barry1, true);

            Assert.True(barry1.Completed);
            Assert.Equal(0, barry1.Order);
        }

        [Fact]
        public void SetCompleted_SecondMissionGetsTheNextOrder()
        {
            var doc = LoadSynthetic();
            StrangerMission barry1 = doc.StrangersAndFreaks.First(m => m.Script == "Barry1");
            doc.StrangersAndFreaks.SetCompleted(barry1, true);

            StrangerMission epsilon1 = doc.StrangersAndFreaks.First(m => m.Script == "Epsilon1");
            doc.StrangersAndFreaks.SetCompleted(epsilon1, true);

            Assert.Equal(1, epsilon1.Order);
        }

        [Fact]
        public void SetCompleted_UnmarkingAMission_ClearsItsOrder()
        {
            var doc = LoadSynthetic();
            StrangerMission barry1 = doc.StrangersAndFreaks.First(m => m.Script == "Barry1");
            doc.StrangersAndFreaks.SetCompleted(barry1, true);

            doc.StrangersAndFreaks.SetCompleted(barry1, false);

            Assert.False(barry1.Completed);
            Assert.Equal(-1, barry1.Order);
        }

        [Fact]
        public void SetCompleted_DamagedGoods_UsesTheFlaglessBitPattern()
        {
            var doc = LoadSynthetic();
            StrangerMission damagedGoods = doc.StrangersAndFreaks.First(m => m.Script == "MrsPhilips2");

            doc.StrangersAndFreaks.SetCompleted(damagedGoods, true);

            // Damaged Goods is marked completed via state bits alone (Completed reads true), not the "done" flag.
            Assert.True(damagedGoods.Completed);
        }

        [Fact]
        public void SetCompleted_DoesNotThrowWhenTheChecklistHasNoMatchingEntry()
        {
            var doc = LoadSynthetic();
            // The synthetic save's checklist only defines M_ARM1/2/3, so Barry1's "SC_RC_BA1" entry does not
            // exist in this fixture; SetCompleted must still succeed and simply leave the checklist alone.
            StrangerMission barry1 = doc.StrangersAndFreaks.First(m => m.Script == "Barry1");

            doc.StrangersAndFreaks.SetCompleted(barry1, true);

            Assert.True(barry1.Completed);
        }

        [Fact]
        public void SetCompleted_RejectsAMissionFromAnotherSave()
        {
            var docA = LoadSynthetic();
            var docB = LoadSynthetic();
            StrangerMission fromB = docB.StrangersAndFreaks.First(m => m.Script == "Barry1");

            Assert.Throws<System.ArgumentException>(() => docA.StrangersAndFreaks.SetCompleted(fromB, true));
        }

        [Fact]
        public void CompletionOrder_SpansStoryMissionsAndStrangersAndFreaksTogether()
        {
            var doc = LoadSynthetic();
            var arm1 = doc.Missions.First(m => m.Code == "ARM1");
            doc.Missions.SetCompleted(arm1, true);

            StrangerMission barry1 = doc.StrangersAndFreaks.First(m => m.Script == "Barry1");
            doc.StrangersAndFreaks.SetCompleted(barry1, true);

            // ARM1 takes order 0; Barry1 then takes the next number, 1, from the shared counter.
            Assert.Equal(0, arm1.Order);
            Assert.Equal(1, barry1.Order);
        }

        [Fact]
        public void EndToEnd_StrangersAndFreaksEditsSurviveRebuildAndReload()
        {
            var doc = LoadSynthetic();
            StrangerMission barry1 = doc.StrangersAndFreaks.First(m => m.Script == "Barry1");
            doc.StrangersAndFreaks.SetCompleted(barry1, true);
            StrangerMission epsilon1 = doc.StrangersAndFreaks.First(m => m.Script == "Epsilon1");
            doc.StrangersAndFreaks.SetCompleted(epsilon1, true);

            string outPath = System.IO.Path.GetTempFileName();
            doc.Save(outPath);

            var reloaded = GtaVPs4SaveDocument.Load(outPath);
            Assert.True(reloaded.Integrity.IsValid);
            StrangerMission reloadedBarry1 = reloaded.StrangersAndFreaks.First(m => m.Script == "Barry1");
            Assert.True(reloadedBarry1.Completed);
            Assert.Equal(0, reloadedBarry1.Order);
            StrangerMission reloadedEpsilon1 = reloaded.StrangersAndFreaks.First(m => m.Script == "Epsilon1");
            Assert.True(reloadedEpsilon1.Completed);
            Assert.Equal(1, reloadedEpsilon1.Order);

            // Untouched data from before this round is unaffected.
            StrangerMission abigail1 = reloaded.StrangersAndFreaks.First(m => m.Script == "Abigail1");
            Assert.False(abigail1.Completed);
        }
    }
}
