using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class StoryMissionsTests
    {
        private static GtaVPs4SaveDocument LoadSynthetic()
        {
            byte[] bytes = SyntheticSave.BuildPs4SaveFileWithMissions();
            string path = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllBytes(path, bytes);
            return GtaVPs4SaveDocument.Load(path);
        }

        [Fact]
        public void Load_ParsesAllRecordsUnplayed()
        {
            var doc = LoadSynthetic();
            // StoryMissions.Count is the number of defined missions (MissionInfo.All), not the save's
            // 100-slot record array - most of those slots are reserved/unused by this project's data.
            Assert.True(doc.Missions.Count > 0);
            Assert.Contains(doc.Missions, m => m.Code == "ARM1");
            Assert.All(doc.Missions, m => Assert.False(m.Completed));
            Assert.All(doc.Missions, m => Assert.Equal(-1, m.Order));
        }

        [Fact]
        public void SetCompleted_WritesRecordStatCounterAndChecklist()
        {
            var doc = LoadSynthetic();
            var arm1 = Assert.Single(doc.Missions, m => m.Code == "ARM1");

            doc.Missions.SetCompleted(arm1, true);

            Assert.True(arm1.Completed);
            Assert.Equal(0, arm1.Order);
            Assert.Equal(1, doc.Stats.GetInt("FL_CO_ARM1"));

            var checklistItem = Assert.Single(doc.Checklist, i => i.Label == "M_ARM1");
            Assert.True(checklistItem.Completed);
            Assert.True(doc.Checklist.Percentage > 0);
        }

        [Fact]
        public void SetCompleted_SecondMissionGetsNextOrderAndCounterIncrements()
        {
            var doc = LoadSynthetic();
            var arm1 = Assert.Single(doc.Missions, m => m.Code == "ARM1");
            var arm2 = Assert.Single(doc.Missions, m => m.Code == "ARM2");

            doc.Missions.SetCompleted(arm1, true);
            doc.Missions.SetCompleted(arm2, true);

            Assert.Equal(0, arm1.Order);
            Assert.Equal(1, arm2.Order);
            Assert.Equal(2, doc.Stats.GetInt("FL_CO_ARM2"));
        }

        [Fact]
        public void SetCompleted_False_RevertsRecordStatAndChecklist()
        {
            var doc = LoadSynthetic();
            var arm1 = Assert.Single(doc.Missions, m => m.Code == "ARM1");
            doc.Missions.SetCompleted(arm1, true);

            doc.Missions.SetCompleted(arm1, false);

            Assert.False(arm1.Completed);
            Assert.Equal(-1, arm1.Order);
            Assert.Equal(0, doc.Stats.GetInt("FL_CO_ARM1"));
            var checklistItem = Assert.Single(doc.Checklist, i => i.Label == "M_ARM1");
            Assert.False(checklistItem.Completed);
        }

        [Fact]
        public void CompleteUpTo_MarksEveryMissionOnPathUpToAndIncludingTarget()
        {
            var doc = LoadSynthetic();
            var arm3 = Assert.Single(doc.Missions, m => m.Code == "ARM3");

            doc.Missions.CompleteUpTo(arm3);

            // Story order per MissionInfo.All: PRO1, ARM1, ARM2, FRA0, ARM3, ...
            foreach (string code in new[] { "PRO1", "ARM1", "ARM2", "FRA0", "ARM3" })
                Assert.True(Assert.Single(doc.Missions, m => m.Code == code).Completed, code);
            Assert.False(Assert.Single(doc.Missions, m => m.Code == "FAM1").Completed);
        }

        [Fact]
        public void EndToEnd_CompletedMissionSurvivesRebuildAndReload()
        {
            var doc = LoadSynthetic();
            int originalCash = doc.Stats.GetInt("SP0_TOTAL_CASH");
            var arm1 = Assert.Single(doc.Missions, m => m.Code == "ARM1");
            doc.Missions.SetCompleted(arm1, true);

            string outPath = System.IO.Path.GetTempFileName();
            doc.Save(outPath);
            Assert.True(doc.Integrity.IsValid);

            var reloaded = GtaVPs4SaveDocument.Load(outPath);
            Assert.True(reloaded.Integrity.IsValid);
            var reloadedArm1 = Assert.Single(reloaded.Missions, m => m.Code == "ARM1");
            Assert.True(reloadedArm1.Completed);
            Assert.Equal(0, reloadedArm1.Order);
            Assert.Equal(1, reloaded.Stats.GetInt("FL_CO_ARM1"));
            Assert.True(Assert.Single(reloaded.Checklist, i => i.Label == "M_ARM1").Completed);

            // Everything else on the save is untouched.
            Assert.False(Assert.Single(reloaded.Missions, m => m.Code == "ARM2").Completed);
            Assert.Equal(originalCash, reloaded.Stats.GetInt("SP0_TOTAL_CASH"));
        }

        [Fact]
        public void Select_ChoosesJewelStoreApproachForStatSuffix()
        {
            var doc = LoadSynthetic();
            Assert.Equal('A', doc.Missions.Selected(StoryChoice.JewelStore));

            doc.Missions.Select(StoryChoice.JewelStore, 'B');
            Assert.Equal('B', doc.Missions.Selected(StoryChoice.JewelStore));
        }
    }
}
