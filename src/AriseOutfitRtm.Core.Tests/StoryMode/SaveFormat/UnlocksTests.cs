using System.Linq;
using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class UnlocksTests
    {
        private static GtaVPs4SaveDocument LoadSynthetic()
        {
            byte[] bytes = SyntheticSave.BuildPs4SaveFileWithMissions();
            string path = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllBytes(path, bytes);
            return GtaVPs4SaveDocument.Load(path);
        }

        [Fact]
        public void WeaponUnlocks_MichaelsPistolIsUnlockedForSale()
        {
            var doc = LoadSynthetic();
            WeaponUnlock pistol = doc.WeaponUnlocks.First(u => u.Character == "Michael" && u.Weapon.Id == "WEAPON_PISTOL");

            Assert.True(pistol.Unlocked);
        }

        [Fact]
        public void WeaponUnlocks_FranklinsPistolIsNotUnlocked()
        {
            var doc = LoadSynthetic();
            WeaponUnlock pistol = doc.WeaponUnlocks.First(u => u.Character == "Franklin" && u.Weapon.Id == "WEAPON_PISTOL");

            Assert.False(pistol.Unlocked);
        }

        [Fact]
        public void WeaponUnlocks_SetUnlocked_RoundTripsThroughTheStatBit()
        {
            var doc = LoadSynthetic();
            WeaponUnlock combatPistol = doc.WeaponUnlocks.First(u => u.Character == "Michael" && u.Weapon.Id == "WEAPON_COMBATPISTOL");
            Assert.False(combatPistol.Unlocked);

            combatPistol.Unlocked = true;
            Assert.True(combatPistol.Unlocked);

            // The pistol unlocked by the synthetic fixture is untouched by setting a different weapon's bit.
            WeaponUnlock pistol = doc.WeaponUnlocks.First(u => u.Character == "Michael" && u.Weapon.Id == "WEAPON_PISTOL");
            Assert.True(pistol.Unlocked);

            combatPistol.Unlocked = false;
            Assert.False(combatPistol.Unlocked);
        }

        [Fact]
        public void Wardrobe_LoadsAllThreeCharactersWithTheirOwnedCounts()
        {
            var doc = LoadSynthetic();
            Assert.Equal(3, doc.Wardrobes.Count);

            Wardrobe michael = doc.Wardrobes.First(w => w.Character == "Michael");
            Assert.Equal(1, michael.Owned);
            Assert.Equal(2, michael.Total);

            Wardrobe franklin = doc.Wardrobes.First(w => w.Character == "Franklin");
            Assert.Equal(2, franklin.Owned);
            Assert.Equal(2, franklin.Total);

            Wardrobe trevor = doc.Wardrobes.First(w => w.Character == "Trevor");
            Assert.Equal(0, trevor.Owned);
        }

        [Fact]
        public void Wardrobe_OwnAll_GivesMichaelEveryOfferedItem()
        {
            var doc = LoadSynthetic();
            Wardrobe michael = doc.Wardrobes.First(w => w.Character == "Michael");
            Assert.Equal(1, michael.Owned);

            michael.OwnAll();

            Assert.Equal(2, michael.Owned);
            Assert.Equal(2, michael.Total);
        }

        [Fact]
        public void DirectorModeUnlocks_StartsWithNothingUnlocked()
        {
            var doc = LoadSynthetic();
            DirectorModeUnlocks director = doc.DirectorModeUnlocks;

            Assert.False(director.AllUnlocked);
            Assert.All(director.Progress, p => Assert.Equal(0, p.Unlocked));
        }

        [Fact]
        public void DirectorModeUnlocks_UnlockAll_SetsEveryGroupToFull()
        {
            var doc = LoadSynthetic();
            DirectorModeUnlocks director = doc.DirectorModeUnlocks;

            director.UnlockAll();

            Assert.True(director.AllUnlocked);
            Assert.All(director.Progress, p => Assert.Equal(p.Total, p.Unlocked));
        }

        [Fact]
        public void FlightSchool_TakeoffAlreadyHasASilverMedal()
        {
            var doc = LoadSynthetic();
            FlightLesson takeoff = doc.FlightLessons.First(l => l.ChecklistLabel == "SC_MGPS1");

            Assert.Equal(2, takeoff.Medal);
            Assert.Equal("Takeoff", takeoff.Name);
        }

        [Fact]
        public void FlightSchool_OtherLessonsHaveNoMedalYet()
        {
            var doc = LoadSynthetic();
            FlightLesson landing = doc.FlightLessons.First(l => l.ChecklistLabel == "SC_MGPS2");

            Assert.Equal(0, landing.Medal);
        }

        [Fact]
        public void FlightSchool_Medal_CanBeSet()
        {
            var doc = LoadSynthetic();
            FlightLesson landing = doc.FlightLessons.First(l => l.ChecklistLabel == "SC_MGPS2");

            landing.Medal = 3;

            Assert.Equal(3, landing.Medal);
        }

        [Fact]
        public void FlightSchool_SetMedal_RejectsOutOfRange()
        {
            var doc = LoadSynthetic();
            FlightLesson takeoff = doc.FlightLessons.First(l => l.ChecklistLabel == "SC_MGPS1");

            Assert.Throws<System.ArgumentOutOfRangeException>(() => takeoff.Medal = 4);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => takeoff.Medal = -1);
        }

        [Fact]
        public void FlightSchool_HumanizedNames_MatchEveryLesson()
        {
            var doc = LoadSynthetic();
            string[] names = doc.FlightLessons.Select(l => l.Name).ToArray();

            Assert.Equal(new[]
            {
                "Takeoff", "Landing", "Inverted", "Knifing", "Loop The Loop", "Fly Low", "Daring Landing",
                "Plane Course", "Heli Course", "Heli Speed Run", "Parachute Onto Target", "Chute Onto Moving Targ",
            }, names);
        }

        [Fact]
        public void EndToEnd_UnlockEditsSurviveRebuildAndReload()
        {
            var doc = LoadSynthetic();
            WeaponUnlock combatPistol = doc.WeaponUnlocks.First(u => u.Character == "Trevor" && u.Weapon.Id == "WEAPON_RPG");
            combatPistol.Unlocked = true;
            doc.Wardrobes.First(w => w.Character == "Trevor").OwnAll();
            doc.DirectorModeUnlocks.UnlockAll();
            doc.FlightLessons.First(l => l.ChecklistLabel == "SC_MGPS12").Medal = 1;

            string outPath = System.IO.Path.GetTempFileName();
            doc.Save(outPath);

            var reloaded = GtaVPs4SaveDocument.Load(outPath);
            Assert.True(reloaded.Integrity.IsValid);
            Assert.True(reloaded.WeaponUnlocks.First(u => u.Character == "Trevor" && u.Weapon.Id == "WEAPON_RPG").Unlocked);
            Assert.Equal(2, reloaded.Wardrobes.First(w => w.Character == "Trevor").Owned);
            Assert.True(reloaded.DirectorModeUnlocks.AllUnlocked);
            Assert.Equal(1, reloaded.FlightLessons.First(l => l.ChecklistLabel == "SC_MGPS12").Medal);

            // Untouched data from earlier in this round is unaffected.
            Assert.True(reloaded.WeaponUnlocks.First(u => u.Character == "Michael" && u.Weapon.Id == "WEAPON_PISTOL").Unlocked);
            Assert.Equal(2, reloaded.FlightLessons.First(l => l.ChecklistLabel == "SC_MGPS1").Medal);
        }
    }
}
