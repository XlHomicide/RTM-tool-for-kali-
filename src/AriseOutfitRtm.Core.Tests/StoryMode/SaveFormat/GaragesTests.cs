using System.Linq;
using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class GaragesTests
    {
        [Fact]
        public void VehicleColour_FullListHasEveryPaintTheGameHas()
        {
            Assert.Equal(161, VehicleColour.Full.Count);
            Assert.Equal("Black (Metallic)", VehicleColour.Full[0].Name);
            Assert.Equal("080808", VehicleColour.Full[0].Hex);
            Assert.Equal("Alloy", VehicleColour.Full[156].Name);
        }

        private static GtaVPs4SaveDocument LoadSynthetic()
        {
            byte[] bytes = SyntheticSave.BuildPs4SaveFileWithMissions();
            string path = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllBytes(path, bytes);
            return GtaVPs4SaveDocument.Load(path);
        }

        [Fact]
        public void Load_ReturnsAllTwelveParkingSpaces()
        {
            var doc = LoadSynthetic();
            Assert.Equal(12, doc.GarageSlots.Count);
            Assert.Equal(6, doc.GarageSlots.Select(s => s.Garage).Distinct().Count());
        }

        [Fact]
        public void Load_FindsThePreParkedAdder()
        {
            var doc = LoadSynthetic();
            GarageSlot slot = doc.GarageSlots.First(s => s.Garage == "Michael's house, Rockford Hills" && s.Number == 1);
            Assert.False(slot.IsEmpty);
            Assert.Equal("Adder", VehicleCatalog.NameOf(slot.ModelHash).Split(' ').Last());
            Assert.Equal("12ABC345", slot.PlateText);
        }

        [Fact]
        public void Load_EverythingElseIsEmpty()
        {
            var doc = LoadSynthetic();
            GarageSlot slot = doc.GarageSlots.First(s => s.Garage == "Trevor's trailer, Sandy Shores" && s.Number == 1);
            Assert.True(slot.IsEmpty);
            Assert.Equal("Empty", slot.VehicleName);
        }

        [Fact]
        public void Place_ParksANewVehicleInAnEmptySpace()
        {
            var doc = LoadSynthetic();
            GarageSlot slot = doc.GarageSlots.First(s => s.Garage == "Franklin's house, Vinewood Hills" && s.Number == 1);
            Assert.True(slot.IsEmpty);
            Assert.True(slot.CanPlace);

            VehicleModel sultan = VehicleCatalog.All.First(v => v.Model == "sultan");
            VehicleColour red = VehicleColour.Full.First(c => c.Name.Contains("Red"));
            slot.Place(sultan, red);

            Assert.False(slot.IsEmpty);
            Assert.Equal(sultan.Hash, slot.ModelHash);
            Assert.Equal(red.Index, slot.CarLook.PrimaryColour);
            Assert.Equal(8, slot.PlateText.Length);
        }

        [Fact]
        public void Clear_EmptiesAnOccupiedSpace()
        {
            var doc = LoadSynthetic();
            GarageSlot slot = doc.GarageSlots.First(s => s.Garage == "Michael's house, Rockford Hills" && s.Number == 1);
            Assert.False(slot.IsEmpty);

            slot.Clear();

            Assert.True(slot.IsEmpty);
            Assert.Equal("", slot.PlateText);
        }

        [Fact]
        public void CarLook_PaintAndWheelType_RoundTrip()
        {
            var doc = LoadSynthetic();
            GarageSlot slot = doc.GarageSlots.First(s => s.Garage == "Michael's house, Rockford Hills" && s.Number == 1);
            VehicleLook look = slot.CarLook;

            Assert.Equal(4, look.PrimaryColour);
            Assert.Equal(7, look.WheelType);

            look.PrimaryColour = 64;
            look.WindowTint = 2;
            look.NeonLeft = true;

            Assert.Equal(64, look.PrimaryColour);
            Assert.Equal(2, look.WindowTint);
            Assert.True(look.NeonLeft);
            Assert.False(look.NeonRight);
        }

        [Fact]
        public void EndToEnd_PlacedVehicleSurvivesRebuildAndReload()
        {
            var doc = LoadSynthetic();
            GarageSlot slot = doc.GarageSlots.First(s => s.Garage == "Trevor's trailer, Sandy Shores" && s.Number == 1);
            VehicleModel zentorno = VehicleCatalog.All.First(v => v.Model == "zentorno");
            VehicleColour gold = VehicleColour.Full.First(c => c.Name.Contains("Gold") && !c.Name.Contains("Pure"));
            slot.Place(zentorno, gold);
            slot.PlateText = "ARISERTM";
            slot.CarLook.WindowTint = 1;

            string outPath = System.IO.Path.GetTempFileName();
            doc.Save(outPath);

            var reloaded = GtaVPs4SaveDocument.Load(outPath);
            Assert.True(reloaded.Integrity.IsValid);
            GarageSlot reloadedSlot = reloaded.GarageSlots.First(s => s.Garage == "Trevor's trailer, Sandy Shores" && s.Number == 1);
            Assert.Equal(zentorno.Hash, reloadedSlot.ModelHash);
            Assert.Equal("ARISERTM", reloadedSlot.PlateText);
            Assert.Equal(1, reloadedSlot.CarLook.WindowTint);

            // The untouched slot elsewhere in the save is unaffected.
            GarageSlot untouched = reloaded.GarageSlots.First(s => s.Garage == "Michael's house, Rockford Hills" && s.Number == 1);
            Assert.False(untouched.IsEmpty);
        }
    }
}
