using System.Linq;
using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class PropertiesTests
    {
        private static GtaVPs4SaveDocument LoadSynthetic()
        {
            byte[] bytes = SyntheticSave.BuildPs4SaveFileWithMissions();
            string path = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllBytes(path, bytes);
            return GtaVPs4SaveDocument.Load(path);
        }

        [Fact]
        public void Load_ReturnsAllFifteenBusinesses()
        {
            var doc = LoadSynthetic();
            Assert.Equal(15, doc.Properties.Count);
        }

        [Fact]
        public void Load_TowingImpoundIsAlreadyOwnedByFranklin()
        {
            var doc = LoadSynthetic();
            Property towing = doc.Properties.First(p => p.Name == "Towing Impound");
            Assert.Equal(1, towing.OwnerIndex);
        }

        [Fact]
        public void Load_EverythingElseIsUnowned()
        {
            var doc = LoadSynthetic();
            Property golf = doc.Properties.First(p => p.Name == "Los Santos Golf Club");
            Assert.Null(golf.OwnerIndex);
        }

        [Fact]
        public void OwnerIndex_Set_BuysAndSellsABusiness()
        {
            var doc = LoadSynthetic();
            Property cinema = doc.Properties.First(p => p.Name == "Cinema, Vinewood");
            Assert.Null(cinema.OwnerIndex);

            cinema.OwnerIndex = 0;
            Assert.Equal(0, cinema.OwnerIndex);

            cinema.OwnerIndex = null;
            Assert.Null(cinema.OwnerIndex);
        }

        [Fact]
        public void OwnerIndex_Set_RejectsOutOfRange()
        {
            var doc = LoadSynthetic();
            Property bar = doc.Properties.First(p => p.Name == "Pitchers");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bar.OwnerIndex = 3);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bar.OwnerIndex = -1);
        }

        [Fact]
        public void PropertyVehicles_LoadsTheNineHangarDockAndHelipadSlots()
        {
            var doc = LoadSynthetic();
            Assert.Equal(9, doc.PropertyVehicles.Count);
            PropertyVehicleSlot trevorHangar = doc.PropertyVehicles[2];
            Assert.Equal("Trevor", trevorHangar.Owner);
            Assert.False(trevorHangar.IsEmpty);
            Assert.Contains("Cuban", trevorHangar.VehicleName);

            PropertyVehicleSlot michaelHangar = doc.PropertyVehicles[0];
            Assert.True(michaelHangar.IsEmpty);
        }

        [Fact]
        public void PropertyVehicles_PlaceStoresANewVehicle()
        {
            var doc = LoadSynthetic();
            PropertyVehicleSlot slot = doc.PropertyVehicles[0];
            VehicleModel luxor = VehicleCatalog.All.First(v => v.Model == "luxor");
            VehicleColour white = VehicleColour.Full.First(c => c.Name.Contains("Ice White"));

            slot.Place(luxor, white);

            Assert.False(slot.IsEmpty);
            Assert.Equal(luxor.Hash, slot.ModelHash);
        }

        [Fact]
        public void EndToEnd_PropertyPurchaseAndVehicleSurviveRebuildAndReload()
        {
            var doc = LoadSynthetic();
            Property golf = doc.Properties.First(p => p.Name == "Los Santos Golf Club");
            golf.OwnerIndex = 1;
            PropertyVehicleSlot dock = doc.PropertyVehicles.First(s => s.Location.StartsWith("Boat dock") && s.Owner == "Michael");
            VehicleModel toro = VehicleCatalog.All.First(v => v.Model == "toro");
            dock.Place(toro, VehicleColour.Full[0]);

            string outPath = System.IO.Path.GetTempFileName();
            doc.Save(outPath);

            var reloaded = GtaVPs4SaveDocument.Load(outPath);
            Assert.True(reloaded.Integrity.IsValid);
            Assert.Equal(1, reloaded.Properties.First(p => p.Name == "Los Santos Golf Club").OwnerIndex);
            PropertyVehicleSlot reloadedDock = reloaded.PropertyVehicles.First(s => s.Location.StartsWith("Boat dock") && s.Owner == "Michael");
            Assert.Equal(toro.Hash, reloadedDock.ModelHash);

            // The property bought at the very start of this test is unaffected.
            Assert.Equal(1, reloaded.Properties.First(p => p.Name == "Towing Impound").OwnerIndex);
        }
    }
}
