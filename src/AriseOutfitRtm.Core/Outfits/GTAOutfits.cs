using System;
using System.Collections.Generic;
using System.Text;
using AriseOutfitRtm.Core.Connection;

namespace AriseOutfitRtm.Core.Outfits
{
    /// <summary>
    /// Reads and writes the outfit slots (names and components) directly in the
    /// game's memory. Ported field-for-field from Arise RTM's Apparel/GTAOutfits.cs -
    /// the field offsets and slot layout are not invented, they come from the
    /// original tool's reverse-engineered addresses for GTA V 1.57.
    /// </summary>
    public sealed class GTAOutfits
    {
        private readonly PS4Connection connection;
        private readonly OutfitOffsets offsets;
        private int currentPid = -1;

        // Clothes field offsets (same layout for the Draw and Tex arrays)
        private const ulong FieldMask = 0x00;
        private const ulong FieldHair = 0x08;
        private const ulong FieldGloves = 0x10;
        private const ulong FieldLegs = 0x18;
        private const ulong FieldBag = 0x20;
        private const ulong FieldShoes = 0x28;
        private const ulong FieldMisc = 0x30;
        private const ulong FieldUndershirt = 0x38;
        private const ulong FieldArmor = 0x40;
        private const ulong FieldDecals = 0x48;
        private const ulong FieldTop = 0x50;

        // Props field offsets (same two-array structure)
        private const ulong PropHat = 0x00;
        private const ulong PropGlasses = 0x08;
        private const ulong PropEarring = 0x10;
        private const ulong PropWatches = 0x30;
        private const ulong PropBracelets = 0x38;

        public struct OutfitComponents
        {
            public int Mask; public int MaskTex;
            public int Hair; public int HairTex;
            public int Gloves; public int GlovesTex;
            public int Legs; public int LegsTex;
            public int Bag; public int BagTex;
            public int Shoes; public int ShoesTex;
            public int Misc; public int MiscTex;
            public int Undershirt; public int UndershirtTex;
            public int Armor; public int ArmorTex;
            public int Decals; public int DecalsTex;
            public int Top; public int TopTex;
            public int Hat; public int HatTex;
            public int Glasses; public int GlassesTex;
            public int Earring; public int EarringTex;
            public int Watches; public int WatchesTex;
            public int Bracelets; public int BraceletsTex;
        }

        public GTAOutfits(PS4Connection connection, OutfitOffsets offsets)
        {
            this.connection = connection;
            this.offsets = offsets;
        }

        public int SlotCount => offsets.SlotCount;

        public void SetProcess(int pid) => currentPid = pid;

        private ulong Base => offsets.NamesBase;

        private void WriteInt32(ulong address, int value)
        {
            connection.WriteMemory(currentPid, address, BitConverter.GetBytes(value));
        }

        public List<string> ReadNames()
        {
            List<string> names = new List<string>();
            if (currentPid == -1)
                return names;

            int slotSize = offsets.SlotSize;
            byte[]? data = connection.ReadMemory(currentPid, Base, offsets.SlotCount * slotSize);
            if (data == null)
                return names;

            for (int i = 0; i < offsets.SlotCount; i++)
            {
                string name = Encoding.UTF8.GetString(data, i * slotSize, slotSize);
                int terminator = name.IndexOf('\0');
                names.Add(terminator >= 0 ? name.Substring(0, terminator) : name);
            }

            return names;
        }

        public void WriteName(int slotIndex, string newName)
        {
            if (currentPid == -1)
                return;

            int slotSize = offsets.SlotSize;
            byte[] nameBytes = Encoding.UTF8.GetBytes(newName);
            byte[] payload = new byte[slotSize];
            Array.Copy(nameBytes, payload, Math.Min(nameBytes.Length, slotSize - 1));
            connection.WriteMemory(currentPid, Base + (ulong)(slotIndex * slotSize), payload);
        }

        // How many bytes of each per-slot array actually hold fields we read, from
        // offset 0 up to the last field used + 4 bytes. Both stay comfortably
        // inside their respective slot strides (0x68 / 0x50), so a single read
        // never crosses into the next slot.
        private const int ClothesFieldSpan = 0x58; // covers FieldMask(0x00)..FieldTop(0x50)
        private const int PropsFieldSpan = 0x40;   // covers PropHat(0x00)..PropBracelets(0x38)

        /// <summary>
        /// Reads all 16 components in 4 network round trips (one per draw/tex array)
        /// instead of 32 (one per field) - the exact same bytes at the exact same
        /// addresses, just fetched together. Read-only, so there is no risk of
        /// touching bytes this tool doesn't understand (unlike a batched write -
        /// see WriteComponents).
        /// </summary>
        public OutfitComponents ReadComponents(int slotIndex)
        {
            OutfitComponents c = new OutfitComponents();
            if (currentPid == -1)
                return c;

            GetBases(slotIndex, out ulong drawBase, out ulong texBase, out ulong propsDrawBase, out ulong propsTexBase);

            byte[] clothesDraw = connection.ReadMemory(currentPid, drawBase, ClothesFieldSpan) ?? new byte[ClothesFieldSpan];
            byte[] clothesTex = connection.ReadMemory(currentPid, texBase, ClothesFieldSpan) ?? new byte[ClothesFieldSpan];
            byte[] propsDraw = connection.ReadMemory(currentPid, propsDrawBase, PropsFieldSpan) ?? new byte[PropsFieldSpan];
            byte[] propsTex = connection.ReadMemory(currentPid, propsTexBase, PropsFieldSpan) ?? new byte[PropsFieldSpan];

            c.Mask = ReadField(clothesDraw, FieldMask); c.MaskTex = ReadField(clothesTex, FieldMask);
            c.Hair = ReadField(clothesDraw, FieldHair); c.HairTex = ReadField(clothesTex, FieldHair);
            c.Gloves = ReadField(clothesDraw, FieldGloves); c.GlovesTex = ReadField(clothesTex, FieldGloves);
            c.Legs = ReadField(clothesDraw, FieldLegs); c.LegsTex = ReadField(clothesTex, FieldLegs);
            c.Bag = ReadField(clothesDraw, FieldBag); c.BagTex = ReadField(clothesTex, FieldBag);
            c.Shoes = ReadField(clothesDraw, FieldShoes); c.ShoesTex = ReadField(clothesTex, FieldShoes);
            c.Misc = ReadField(clothesDraw, FieldMisc); c.MiscTex = ReadField(clothesTex, FieldMisc);
            c.Undershirt = ReadField(clothesDraw, FieldUndershirt); c.UndershirtTex = ReadField(clothesTex, FieldUndershirt);
            c.Armor = ReadField(clothesDraw, FieldArmor); c.ArmorTex = ReadField(clothesTex, FieldArmor);
            c.Decals = ReadField(clothesDraw, FieldDecals); c.DecalsTex = ReadField(clothesTex, FieldDecals);
            c.Top = ReadField(clothesDraw, FieldTop); c.TopTex = ReadField(clothesTex, FieldTop);

            c.Hat = ReadField(propsDraw, PropHat); c.HatTex = ReadField(propsTex, PropHat);
            c.Glasses = ReadField(propsDraw, PropGlasses); c.GlassesTex = ReadField(propsTex, PropGlasses);
            c.Earring = ReadField(propsDraw, PropEarring); c.EarringTex = ReadField(propsTex, PropEarring);
            c.Watches = ReadField(propsDraw, PropWatches); c.WatchesTex = ReadField(propsTex, PropWatches);
            c.Bracelets = ReadField(propsDraw, PropBracelets); c.BraceletsTex = ReadField(propsTex, PropBracelets);

            return c;
        }

        private static int ReadField(byte[] buffer, ulong fieldOffset)
        {
            int offset = (int)fieldOffset;
            return offset + 4 <= buffer.Length ? BitConverter.ToInt32(buffer, offset) : 0;
        }

        public void WriteComponents(int slotIndex, OutfitComponents c)
        {
            if (currentPid == -1)
                return;

            GetBases(slotIndex, out ulong drawBase, out ulong texBase, out ulong propsDrawBase, out ulong propsTexBase);

            WriteInt32(drawBase + FieldMask, c.Mask); WriteInt32(texBase + FieldMask, c.MaskTex);
            WriteInt32(drawBase + FieldHair, c.Hair); WriteInt32(texBase + FieldHair, c.HairTex);
            WriteInt32(drawBase + FieldGloves, c.Gloves); WriteInt32(texBase + FieldGloves, c.GlovesTex);
            WriteInt32(drawBase + FieldLegs, c.Legs); WriteInt32(texBase + FieldLegs, c.LegsTex);
            WriteInt32(drawBase + FieldBag, c.Bag); WriteInt32(texBase + FieldBag, c.BagTex);
            WriteInt32(drawBase + FieldShoes, c.Shoes); WriteInt32(texBase + FieldShoes, c.ShoesTex);
            WriteInt32(drawBase + FieldMisc, c.Misc); WriteInt32(texBase + FieldMisc, c.MiscTex);
            WriteInt32(drawBase + FieldUndershirt, c.Undershirt); WriteInt32(texBase + FieldUndershirt, c.UndershirtTex);
            WriteInt32(drawBase + FieldArmor, c.Armor); WriteInt32(texBase + FieldArmor, c.ArmorTex);
            WriteInt32(drawBase + FieldDecals, c.Decals); WriteInt32(texBase + FieldDecals, c.DecalsTex);
            WriteInt32(drawBase + FieldTop, c.Top); WriteInt32(texBase + FieldTop, c.TopTex);

            WriteInt32(propsDrawBase + PropHat, c.Hat); WriteInt32(propsTexBase + PropHat, c.HatTex);
            WriteInt32(propsDrawBase + PropGlasses, c.Glasses); WriteInt32(propsTexBase + PropGlasses, c.GlassesTex);
            WriteInt32(propsDrawBase + PropEarring, c.Earring); WriteInt32(propsTexBase + PropEarring, c.EarringTex);
            WriteInt32(propsDrawBase + PropWatches, c.Watches); WriteInt32(propsTexBase + PropWatches, c.WatchesTex);
            WriteInt32(propsDrawBase + PropBracelets, c.Bracelets); WriteInt32(propsTexBase + PropBracelets, c.BraceletsTex);
        }

        private void GetBases(int slotIndex, out ulong drawBase, out ulong texBase, out ulong propsDrawBase, out ulong propsTexBase)
        {
            drawBase = (Base - offsets.ClothesDrawDelta) + (ulong)(slotIndex * offsets.ClothesSlotStride);
            texBase = (Base - offsets.ClothesTexDelta) + (ulong)(slotIndex * offsets.ClothesSlotStride);
            propsDrawBase = (Base - offsets.PropsDrawDelta) + (ulong)(slotIndex * offsets.PropsSlotStride);
            propsTexBase = (Base - offsets.PropsTexDelta) + (ulong)(slotIndex * offsets.PropsSlotStride);
        }
    }
}
