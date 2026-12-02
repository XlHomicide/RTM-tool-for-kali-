using System;
using System.IO;
using AriseOutfitRtm.Core.Outfits;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    public class OutfitOffsetsTests : IDisposable
    {
        private readonly string tempFile;

        public OutfitOffsetsTests()
        {
            tempFile = Path.GetTempFileName();
            File.WriteAllText(tempFile,
                "[1.57]\n" +
                "vanilla_base         = 0x22971F338\n" +
                "clothes_draw_delta   = 0x2310\n" +
                "clothes_tex_delta    = 0x1A80\n" +
                "clothes_slot_stride  = 0x68\n" +
                "props_draw_delta     = 0x11F8\n" +
                "props_tex_delta      = 0xB60\n" +
                "props_slot_stride    = 0x50\n" +
                "slot_size            = 0x40\n" +
                "slot_count           = 20\n");
        }

        public void Dispose() => File.Delete(tempFile);

        [Fact]
        public void Load_ParsesRealOffsetsFile()
        {
            OutfitOffsets offsets = OutfitOffsets.Load(tempFile, "1.57");

            Assert.Equal(0x22971F338UL, offsets.NamesBase);
            Assert.Equal(0x2310UL, offsets.ClothesDrawDelta);
            Assert.Equal(0x1A80UL, offsets.ClothesTexDelta);
            Assert.Equal(0x68, offsets.ClothesSlotStride);
            Assert.Equal(0x11F8UL, offsets.PropsDrawDelta);
            Assert.Equal(0xB60UL, offsets.PropsTexDelta);
            Assert.Equal(0x50, offsets.PropsSlotStride);
            Assert.Equal(0x40, offsets.SlotSize);
            Assert.Equal(20, offsets.SlotCount);
        }

        [Fact]
        public void Load_ThrowsForMissingSection()
        {
            Assert.Throws<InvalidOperationException>(() => OutfitOffsets.Load(tempFile, "9.99"));
        }

        [Fact]
        public void Load_ThrowsForMissingFile()
        {
            Assert.Throws<FileNotFoundException>(() => OutfitOffsets.Load("/nonexistent/offsets.ini", "1.57"));
        }
    }
}
