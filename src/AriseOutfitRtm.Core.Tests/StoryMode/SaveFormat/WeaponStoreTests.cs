using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class WeaponStoreTests
    {
        private static GtaVPs4SaveDocument LoadSynthetic()
        {
            byte[] bytes = SyntheticSave.BuildPs4SaveFileWithMissions();
            string path = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllBytes(path, bytes);
            return GtaVPs4SaveDocument.Load(path);
        }

        [Fact]
        public void Load_ReportsCompleteStandardLayout()
        {
            var doc = LoadSynthetic();
            Assert.True(doc.Weapons.Complete);
            Assert.Equal(WeaponCatalog.All.Count * 3, doc.Weapons.Count);
        }

        [Fact]
        public void Load_FindsThePreOwnedTestWeapons()
        {
            var doc = LoadSynthetic();
            var michaelPistol = Assert.Single(doc.Weapons, w => w.Character == "Michael" && w.Weapon.Id == "WEAPON_PISTOL");
            Assert.True(michaelPistol.Owned);
            Assert.Equal(250, michaelPistol.Ammo);

            var franklinSns = Assert.Single(doc.Weapons, w => w.Character == "Franklin" && w.Weapon.Id == "WEAPON_SNSPISTOL");
            Assert.True(franklinSns.Owned);
            Assert.Equal(12, franklinSns.Ammo);
        }

        [Fact]
        public void Load_EverythingElseIsNotOwned()
        {
            var doc = LoadSynthetic();
            var trevorPistol = Assert.Single(doc.Weapons, w => w.Character == "Trevor" && w.Weapon.Id == "WEAPON_PISTOL");
            Assert.False(trevorPistol.Owned);
            Assert.Equal(0, trevorPistol.Ammo);
        }

        [Fact]
        public void Give_SetsWeaponAndFullAmmo()
        {
            var doc = LoadSynthetic();
            var trevorAssault = Assert.Single(doc.Weapons, w => w.Character == "Trevor" && w.Weapon.Id == "WEAPON_ASSAULTRIFLE");
            Assert.False(trevorAssault.Owned);

            trevorAssault.Give();

            Assert.True(trevorAssault.Owned);
            Assert.Equal(trevorAssault.Weapon.MaxAmmo, trevorAssault.Ammo);
        }

        [Fact]
        public void Remove_ClearsOwnership()
        {
            var doc = LoadSynthetic();
            var michaelPistol = Assert.Single(doc.Weapons, w => w.Character == "Michael" && w.Weapon.Id == "WEAPON_PISTOL");
            Assert.True(michaelPistol.Owned);

            michaelPistol.Remove();

            Assert.False(michaelPistol.Owned);
            Assert.Equal(0, michaelPistol.Ammo);
        }

        [Fact]
        public void Ammo_Set_RejectsOutOfRange()
        {
            var doc = LoadSynthetic();
            var michaelPistol = Assert.Single(doc.Weapons, w => w.Character == "Michael" && w.Weapon.Id == "WEAPON_PISTOL");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => michaelPistol.Ammo = michaelPistol.Weapon.MaxAmmo + 1);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => michaelPistol.Ammo = -1);
        }

        [Fact]
        public void Attachments_FitAndRemove()
        {
            var doc = LoadSynthetic();
            var michaelPistol = Assert.Single(doc.Weapons, w => w.Character == "Michael" && w.Weapon.Id == "WEAPON_PISTOL");
            var extendedClip = Assert.Single(michaelPistol.Attachments, a => a.Name == "Extended clip");

            michaelPistol.SetAttachment(extendedClip, true);
            Assert.True(michaelPistol.HasAttachment(extendedClip));

            michaelPistol.SetAttachment(extendedClip, false);
            Assert.False(michaelPistol.HasAttachment(extendedClip));
        }

        [Fact]
        public void Tint_RoundTrips()
        {
            var doc = LoadSynthetic();
            var michaelPistol = Assert.Single(doc.Weapons, w => w.Character == "Michael" && w.Weapon.Id == "WEAPON_PISTOL");
            Assert.True(michaelPistol.CanTint);

            michaelPistol.Tint = 3;

            Assert.Equal(3, michaelPistol.Tint);
        }

        [Fact]
        public void EndToEnd_GivenWeaponSurvivesRebuildAndReload()
        {
            var doc = LoadSynthetic();
            var trevorRpg = Assert.Single(doc.Weapons, w => w.Character == "Trevor" && w.Weapon.Id == "WEAPON_RPG");
            trevorRpg.Give();
            trevorRpg.Ammo = 15;

            string outPath = System.IO.Path.GetTempFileName();
            doc.Save(outPath);

            var reloaded = GtaVPs4SaveDocument.Load(outPath);
            Assert.True(reloaded.Integrity.IsValid);
            var reloadedRpg = Assert.Single(reloaded.Weapons, w => w.Character == "Trevor" && w.Weapon.Id == "WEAPON_RPG");
            Assert.True(reloadedRpg.Owned);
            Assert.Equal(15, reloadedRpg.Ammo);

            // Untouched weapons and the pre-existing test weapons are unaffected.
            Assert.True(Assert.Single(reloaded.Weapons, w => w.Character == "Michael" && w.Weapon.Id == "WEAPON_PISTOL").Owned);
            Assert.False(Assert.Single(reloaded.Weapons, w => w.Character == "Trevor" && w.Weapon.Id == "WEAPON_PISTOL").Owned);
        }
    }
}
