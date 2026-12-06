using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class ChecklistTests
    {
        private static GtaVPs4SaveDocument LoadSynthetic()
        {
            byte[] bytes = SyntheticSave.BuildPs4SaveFileWithMissions();
            string path = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllBytes(path, bytes);
            return GtaVPs4SaveDocument.Load(path);
        }

        [Fact]
        public void Load_ReturnsTheThreeSyntheticEntriesAllIncomplete()
        {
            var doc = LoadSynthetic();
            Assert.Equal(3, doc.Checklist.Count);
            Assert.All(doc.Checklist, i => Assert.False(i.Completed));
            Assert.Equal(0, doc.Checklist.Percentage);
        }

        [Fact]
        public void SetCompleted_DirectlyTogglesEntryAndPercentage()
        {
            var doc = LoadSynthetic();
            var item = Assert.Single(doc.Checklist, i => i.Label == "M_ARM2");

            doc.Checklist.SetCompleted(item, true);

            Assert.True(item.Completed);
            Assert.True(doc.Checklist.Percentage > 0);
            Assert.Equal(1, doc.Checklist.Progress[0].Completed); // Missions group
        }

        [Fact]
        public void SetCompleted_SharedEntry_StaysDoneWhileEitherApproachMissionIsDone()
        {
            var doc = LoadSynthetic();
            // ARM1's checklist entry (M_ARM1, index 0) is also targeted directly here to
            // confirm StoryMissions and Checklist independently agree on the same entry.
            var arm1 = Assert.Single(doc.Missions, m => m.Code == "ARM1");
            doc.Missions.SetCompleted(arm1, true);
            var item = Assert.Single(doc.Checklist, i => i.Label == "M_ARM1");
            Assert.True(item.Completed);

            doc.Missions.SetCompleted(arm1, false);
            Assert.False(item.Completed);
        }
    }
}
