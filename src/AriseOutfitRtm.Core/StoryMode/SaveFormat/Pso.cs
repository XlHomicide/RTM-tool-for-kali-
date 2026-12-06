using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>Field types of Rockstar's PSO format, numbered as they appear in the PSCH schema.</summary>
    public enum PsoType : byte
    {
        Bool = 0x00, SByte = 0x01, UByte = 0x02, SShort = 0x03, UShort = 0x04, SInt = 0x05, UInt = 0x06, Float = 0x07,
        Float2 = 0x08, String = 0x09, Float3 = 0x0A, Float4 = 0x0B, Structure = 0x0C, Array = 0x0D, Enum = 0x0E,
        Flags = 0x0F, Map = 0x10,
    }

    /// <summary>
    /// One schema field: 12 bytes in PSCH = name hash, type, subtype, offset (16 bits), reference.
    /// Adapted from nikankad/GtaVEditor's Format/Pso.cs (Apache-2.0) - see
    /// THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt.
    /// </summary>
    public sealed record PsoField(uint NameHash, PsoType Type, byte Subtype, int Offset, uint Reference)
    {
        /// <summary>Hash 0x100 marks an array element descriptor, not a real field.</summary>
        public bool IsElementDescriptor => NameHash == 0x100;
    }

    public sealed record PsoStruct(uint NameHash, int Length, IReadOnlyList<PsoField> Fields);

    /// <summary>A PMAP entry: a typed region of the PSIN data block.</summary>
    public sealed record PsoBlock(uint TypeHash, int Offset, int Length);

    /// <summary>
    /// The decrypted save body is a PSO document (same format as .ymt files): PSIN holds the data,
    /// PMAP maps typed regions of it, PSCH describes every struct (field name hashes, types, offsets).
    /// Fields are located by the JOAAT hash (exact case) of the game's script save variable names.
    /// </summary>
    public sealed class PsoDocument
    {
        private PsoDocument(byte[] data, Dictionary<uint, PsoStruct> structs, Dictionary<uint, Dictionary<int, uint>> enums,
            List<PsoBlock> blocks, int rootBlock)
        {
            Data = data;
            Structs = structs;
            Enums = enums;
            Blocks = blocks;
            RootBlock = rootBlock;
        }

        /// <summary>The PSIN block's data; edits write straight into the save and are checksummed on save.</summary>
        public byte[] Data { get; }
        public IReadOnlyDictionary<uint, PsoStruct> Structs { get; }
        public IReadOnlyDictionary<uint, Dictionary<int, uint>> Enums { get; }
        public IReadOnlyList<PsoBlock> Blocks { get; }
        public int RootBlock { get; }

        private PsoNode? root;

        private const int MaxNodes = 100_000;
        private int nodeCount;

        internal void CountNode()
        {
            if (++nodeCount > MaxNodes)
                throw new SaveFormatException("This save's PSO tree is too complex to edit safely.");
        }

        public PsoNode Root => root ??= PsoNode.ForStruct(this, null, PsoNames.Root, Blocks[RootBlock - 1].TypeHash,
            Blocks[RootBlock - 1].Offset, "");

        // Section offsets in PMAP and PSCH count from the start of the section, including its 8-byte header.
        private const int SectionHeader = SaveBlock.HeaderSize;

        public static PsoDocument Load(BlockContainer body)
        {
            byte[] Block(string id) => (body.Blocks.FirstOrDefault(b => b.Id == id)
                ?? throw new SaveFormatException($"Save has no {id} block.")).Data;
            byte[] psin = Block("PSIN");
            byte[] pmap = Block("PMAP");
            byte[] psch = Block("PSCH");
            try
            {
                // PMAP: int32 root block id, uint16 count, uint16 0x7070, then 16-byte entries (type hash, offset, 0, length).
                int root = BinaryPrimitives.ReadInt32BigEndian(pmap);
                int count = BinaryPrimitives.ReadUInt16BigEndian(pmap.AsSpan(4));
                if (pmap.Length < 8 || count > (pmap.Length - 8) / 16)
                    throw new SaveFormatException("The save's PMAP table is truncated.");
                List<PsoBlock> blocks = new(count);
                for (int i = 0; i < count; i++)
                {
                    ReadOnlySpan<byte> e = pmap.AsSpan(8 + i * 16);
                    long offset = (long)BinaryPrimitives.ReadInt32BigEndian(e[4..]) - SectionHeader;
                    int length = BinaryPrimitives.ReadInt32BigEndian(e[12..]);
                    if (offset < 0 || length < 0 || offset + length > psin.Length)
                        throw new SaveFormatException($"PMAP entry {i + 1} points outside PSIN.");
                    blocks.Add(new PsoBlock(BinaryPrimitives.ReadUInt32BigEndian(e), (int)offset, length));
                }
                if (root < 1 || root > blocks.Count)
                    throw new SaveFormatException("PMAP root block id is out of range.");

                // PSCH: int32 count, (name hash, offset) index, then each struct or enum description.
                int schemaCount = BinaryPrimitives.ReadInt32BigEndian(psch);
                if (schemaCount < 0 || schemaCount > (psch.Length - 4) / 8)
                    throw new SaveFormatException("The save's PSCH index is invalid.");
                int schemaBudget = 100_000;
                Dictionary<uint, PsoStruct> structs = new();
                Dictionary<uint, Dictionary<int, uint>> enums = new();
                for (int i = 0; i < schemaCount; i++)
                {
                    uint hash = BinaryPrimitives.ReadUInt32BigEndian(psch.AsSpan(4 + i * 8));
                    int at = BinaryPrimitives.ReadInt32BigEndian(psch.AsSpan(8 + i * 8)) - SectionHeader;
                    if (at < 4 + schemaCount * 8 || at > psch.Length - 4)
                        throw new SaveFormatException("The save's PSCH entry is outside its schema data.");
                    uint head = BinaryPrimitives.ReadUInt32BigEndian(psch.AsSpan(at));
                    if (head >> 24 == 0)
                    {
                        // Struct: [kind 0][unused][field count:16], length, unused, then 12-byte fields.
                        int fieldCount = (int)(head & 0xFFFF), length = BinaryPrimitives.ReadInt32BigEndian(psch.AsSpan(at + 4));
                        if (length < 0 || at + 12L + fieldCount * 12L > psch.Length)
                            throw new SaveFormatException("The save's PSO schema has a struct that runs past the end of PSCH.");
                        if ((schemaBudget -= fieldCount) < 0)
                            throw new SaveFormatException("The save's PSO schema has too many fields.");
                        List<PsoField> fields = new(fieldCount);
                        HashSet<uint> names = new();
                        for (int f = 0; f < fieldCount; f++)
                        {
                            ReadOnlySpan<byte> e = psch.AsSpan(at + 12 + f * 12);
                            uint name = BinaryPrimitives.ReadUInt32BigEndian(e);
                            if (name != 0x100 && !names.Add(name))
                                throw new SaveFormatException("The save's PSO schema has duplicate field names.");
                            byte sub = e[5];
                            fields.Add(new PsoField(name, (PsoType)e[4], (byte)(sub & 0x3F),
                                BinaryPrimitives.ReadUInt16BigEndian(e[6..]) | (sub >> 6) << 16, BinaryPrimitives.ReadUInt32BigEndian(e[8..])));
                        }
                        structs[hash] = new PsoStruct(hash, length, fields);
                    }
                    else
                    {
                        if (head >> 24 != 1)
                            throw new SaveFormatException("The save's PSO schema type is not supported.");
                        // Enum: [kind 1][value count:24], then (name hash, value) pairs.
                        int valueCount = (int)(head & 0xFFFFFF);
                        if (at + 4L + valueCount * 8L > psch.Length)
                            throw new SaveFormatException("The save's PSO schema has an enum that runs past the end of PSCH.");
                        if ((schemaBudget -= valueCount) < 0)
                            throw new SaveFormatException("The save's PSO schema has too many enum values.");
                        Dictionary<int, uint> values = new(valueCount);
                        for (int v = 0; v < valueCount; v++)
                            values[BinaryPrimitives.ReadInt32BigEndian(psch.AsSpan(at + 8 + v * 8))] =
                                BinaryPrimitives.ReadUInt32BigEndian(psch.AsSpan(at + 4 + v * 8));
                        enums[hash] = values;
                    }
                }
                return new PsoDocument(psin, structs, enums, blocks, root);
            }
            catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException)
            {
                throw new SaveFormatException("The save's PSO schema could not be read: " + ex.Message);
            }
        }

        /// <summary>
        /// Resolves an 8-byte PSO pointer: block id (1-based) in the low 12 bits, offset within the block in the next 20.
        /// Returns the absolute PSIN offset, or null for a null/invalid pointer.
        /// </summary>
        public int? ResolvePointer(int at)
        {
            if (at < 0 || at > Data.Length - 4)
                return null;
            uint p = BinaryPrimitives.ReadUInt32BigEndian(Data.AsSpan(at));
            int block = (int)(p & 0xFFF), offset = (int)(p >> 12);
            if (block < 1 || block > Blocks.Count)
                return null;
            PsoBlock b = Blocks[block - 1];
            return offset <= b.Length ? b.Offset + offset : null;
        }

        /// <summary>Depth-first walk of every node (structs, arrays and values).</summary>
        public IEnumerable<PsoNode> Walk()
        {
            Stack<PsoNode> stack = new();
            stack.Push(Root);
            while (stack.Count > 0)
            {
                PsoNode node = stack.Pop();
                yield return node;
                IReadOnlyList<PsoNode> children = node.Children;
                for (int i = children.Count - 1; i >= 0; i--)
                    stack.Push(children[i]);
            }
        }

        /// <summary>First struct node whose field name is <paramref name="name"/> (exact case), or null.</summary>
        public PsoNode? FindStruct(string name)
        {
            uint hash = PsoNames.Hash(name);
            return Walk().FirstOrDefault(n => n.NameHash == hash && n.Field?.Type == PsoType.Structure);
        }
    }

    /// <summary>A struct, array or value inside the PSO tree, with the absolute PSIN offset of its data.</summary>
    public sealed class PsoNode
    {
        private const int MaxDepth = 64;

        private readonly PsoDocument doc;
        private readonly PsoField? element; // array element descriptor, for array nodes
        private IReadOnlyList<PsoNode>? children;

        private PsoNode(PsoDocument doc, PsoField? field, uint nameHash, string name, int offset, string path, int depth,
            uint structHash = 0, PsoField? element = null, int count = 0, int start = 0)
        {
            this.doc = doc;
            Field = field;
            NameHash = nameHash;
            Name = name;
            Offset = offset;
            Path = path;
            Depth = depth;
            StructHash = structHash;
            this.element = element;
            Count = count;
            Start = start;
        }

        /// <summary>The schema field this node comes from; null for the root.</summary>
        public PsoField? Field { get; }
        public uint NameHash { get; }

        /// <summary>The variable name if known, otherwise the hash ("0x1234ABCD"); "[i]" for array elements.</summary>
        public string Name { get; }

        /// <summary>True when the name (or for array elements, the array's name) is known.</summary>
        public bool IsNamed => PsoNames.IsKnown(NameHash) || (Name.StartsWith('[') && Parent?.IsNamed == true);

        public int Offset { get; }

        /// <summary>The document this node reads from, for features that edit bytes the tree doesn't expand (maps, packed arrays).</summary>
        internal PsoDocument Document => doc;

        public string Path { get; }
        public int Depth { get; }
        public PsoNode? Parent { get; private init; }

        /// <summary>Struct type hash for struct nodes (inline or pointed-to).</summary>
        public uint StructHash { get; }

        /// <summary>Element count for array nodes.</summary>
        public int Count { get; }

        private int Start { get; } // absolute offset of the first array element

        public PsoType? Type => Field?.Type;
        public bool IsStruct => Field == null || Field.Type == PsoType.Structure;
        public bool IsArray => Field?.Type == PsoType.Array;

        public bool IsValue => Field?.Type is PsoType.Bool or PsoType.SByte or PsoType.UByte or PsoType.SShort or PsoType.UShort
            or PsoType.SInt or PsoType.UInt or PsoType.Float or PsoType.Flags || IsPlainEnum;

        private bool IsPlainEnum => Field is { Type: PsoType.Enum, Subtype: 0 };

        public string TypeName => Field?.Type switch
        {
            null => "struct",
            PsoType.Bool => "bool",
            PsoType.SByte => "int8",
            PsoType.UByte => "uint8",
            PsoType.SShort => "int16",
            PsoType.UShort => "uint16",
            PsoType.SInt => "int32",
            PsoType.UInt => "uint32",
            PsoType.Float => "float",
            PsoType.Flags => "flags",
            PsoType.Enum => "enum",
            PsoType.Structure => "struct",
            PsoType.Array => $"array[{Count}]",
            { } t => t.ToString().ToLowerInvariant(),
        };

        internal static PsoNode ForStruct(PsoDocument doc, PsoField? field, string name, uint structHash, int offset, string path) =>
            new(doc, field, field?.NameHash ?? 0, name, offset, path, 0, structHash);

        public IReadOnlyList<PsoNode> Children => children ??= BuildChildren();

        private IReadOnlyList<PsoNode> BuildChildren()
        {
            if (Depth >= MaxDepth)
                return Array.Empty<PsoNode>();
            if (IsStruct)
            {
                // Shared objects may be visited through separate branches; a pointer back to an ancestor is a cycle.
                for (PsoNode? ancestor = Parent; ancestor != null; ancestor = ancestor.Parent)
                    if (ancestor.IsStruct && ancestor.StructHash == StructHash && ancestor.Offset == Offset)
                        return Array.Empty<PsoNode>();
                if (!doc.Structs.TryGetValue(StructHash, out PsoStruct? s))
                    return Array.Empty<PsoNode>();
                List<PsoNode> list = new();
                foreach (PsoField f in s.Fields.Where(f => !f.IsElementDescriptor).OrderBy(f => f.Offset))
                    if (Make(f, s.Fields, Offset + f.Offset, PsoNames.NameOf(f.NameHash), f.NameHash) is { } n)
                        list.Add(n);
                return list;
            }
            if (IsArray && element != null)
            {
                int size = ElementSize(element);
                if (size <= 0 || Start < 0 || Start > doc.Data.Length)
                    return Array.Empty<PsoNode>();
                int count = Math.Min(Count, (doc.Data.Length - Start) / size);
                IReadOnlyList<PsoField> siblings = doc.Structs.TryGetValue(Parent?.StructHash ?? 0, out PsoStruct? ps)
                    ? ps.Fields
                    : Array.Empty<PsoField>();
                List<PsoNode> list = new(count);
                for (int i = 0; i < count; i++)
                    if (Make(element, siblings, Start + i * size, $"[{i}]", NameHash) is { } n)
                        list.Add(n);
                return list;
            }
            return Array.Empty<PsoNode>();
        }

        /// <summary>Bytes of PSIN that reading this field touches; a field that would run off the end is skipped.</summary>
        private static int ReadSize(PsoField f) => f.Type switch
        {
            PsoType.Bool or PsoType.SByte or PsoType.UByte => 1,
            PsoType.SShort or PsoType.UShort => 2,
            PsoType.SInt or PsoType.UInt or PsoType.Float or PsoType.Flags => 4,
            PsoType.Enum => 4,
            PsoType.Float2 => 8,
            PsoType.Float3 => 12,
            PsoType.Float4 => 16,
            PsoType.Structure => f.Subtype == 0 ? 1 : 4,
            PsoType.Array => f.Subtype == 0 ? 10 : 1,
            _ => 1,
        };

        private PsoNode? Make(PsoField f, IReadOnlyList<PsoField> siblings, int at, string name, uint nameHash)
        {
            if (at < 0 || (long)at + ReadSize(f) > doc.Data.Length)
                return null;
            doc.CountNode();
            string path = Path.Length == 0 ? name : name.StartsWith('[') ? Path + name : Path + "/" + name;
            switch (f.Type)
            {
                case PsoType.Structure when f.Subtype == 0:
                    return new PsoNode(doc, f, nameHash, name, at, path, Depth + 1, f.Reference) { Parent = this };
                case PsoType.Structure:
                {
                    // Pointer to a struct in another PMAP block; the block's type says which struct.
                    int? target = doc.ResolvePointer(at);
                    uint type = 0;
                    if (target != null)
                    {
                        uint p = BinaryPrimitives.ReadUInt32BigEndian(doc.Data.AsSpan(at));
                        type = doc.Blocks[(int)(p & 0xFFF) - 1].TypeHash;
                    }
                    return new PsoNode(doc, f, nameHash, name, target ?? at, path, Depth + 1, target == null ? 0 : type) { Parent = this };
                }
                case PsoType.Array:
                {
                    int index = (int)(f.Reference & 0xFFFF);
                    if (index >= siblings.Count)
                        return null;
                    PsoField elementField = siblings[index];
                    int count, start;
                    if (f.Subtype == 0)
                    {
                        // atArray: 8-byte pointer, uint16 count, uint16 capacity.
                        count = BinaryPrimitives.ReadUInt16BigEndian(doc.Data.AsSpan(at + 8));
                        start = doc.ResolvePointer(at) ?? -1;
                        if (start < 0)
                            count = 0;
                    }
                    else if (f.Subtype == 1)
                    {
                        // Fixed-size array stored inline; the count is in the high 16 bits of the reference.
                        count = (int)(f.Reference >> 16);
                        start = at;
                    }
                    else
                    {
                        count = 0;
                        start = at; // other array kinds (bitsets) are shown but not expanded
                    }
                    return new PsoNode(doc, f, nameHash, name, at, path, Depth + 1, 0, elementField, count, start) { Parent = this };
                }
                default:
                    return new PsoNode(doc, f, nameHash, name, at, path, Depth + 1) { Parent = this };
            }
        }

        private int ElementSize(PsoField e) => e.Type switch
        {
            PsoType.Bool or PsoType.SByte or PsoType.UByte => 1,
            PsoType.SShort or PsoType.UShort => 2,
            PsoType.SInt or PsoType.UInt or PsoType.Float or PsoType.Flags => 4,
            PsoType.Enum when e.Subtype == 0 => 4,
            PsoType.Float2 => 8,
            PsoType.Float3 or PsoType.Float4 => 16,
            PsoType.Structure when e.Subtype == 0 => doc.Structs.TryGetValue(e.Reference, out PsoStruct? s) ? s.Length : 0,
            PsoType.Structure => 8,
            PsoType.Array when e.Subtype == 0 => 16,
            _ => 0,
        };

        private Span<byte> Bytes(int n) => doc.Data.AsSpan(Offset, n);

        /// <summary>The value as text (invariant culture), or null for structs/arrays/unsupported types.</summary>
        public string? ValueText => Field?.Type switch
        {
            PsoType.Bool => (Bytes(1)[0] != 0).ToString(),
            PsoType.SByte => ((sbyte)Bytes(1)[0]).ToString(CultureInfo.InvariantCulture),
            PsoType.UByte => Bytes(1)[0].ToString(CultureInfo.InvariantCulture),
            PsoType.SShort => BinaryPrimitives.ReadInt16BigEndian(Bytes(2)).ToString(CultureInfo.InvariantCulture),
            PsoType.UShort => BinaryPrimitives.ReadUInt16BigEndian(Bytes(2)).ToString(CultureInfo.InvariantCulture),
            PsoType.SInt => BinaryPrimitives.ReadInt32BigEndian(Bytes(4)).ToString(CultureInfo.InvariantCulture),
            PsoType.UInt => BinaryPrimitives.ReadUInt32BigEndian(Bytes(4)).ToString(CultureInfo.InvariantCulture),
            PsoType.Float => BinaryPrimitives.ReadSingleBigEndian(Bytes(4)).ToString("R", CultureInfo.InvariantCulture),
            PsoType.Flags => "0x" + BinaryPrimitives.ReadUInt32BigEndian(Bytes(4)).ToString("X8"),
            PsoType.Enum when IsPlainEnum => BinaryPrimitives.ReadInt32BigEndian(Bytes(4)).ToString(CultureInfo.InvariantCulture),
            PsoType.Float2 or PsoType.Float3 or PsoType.Float4 => "(" + string.Join(", ",
                Enumerable.Range(0, Field!.Type == PsoType.Float2 ? 2 : Field.Type == PsoType.Float3 ? 3 : 4)
                    .Select(i => BinaryPrimitives.ReadSingleBigEndian(doc.Data.AsSpan(Offset + 4 * i)).ToString("G6", CultureInfo.InvariantCulture))) + ")",
            _ => null,
        };

        public int GetInt32() => Field?.Type is PsoType.SInt or PsoType.UInt or PsoType.Enum
            ? BinaryPrimitives.ReadInt32BigEndian(Bytes(4))
            : throw new InvalidOperationException($"{Path} is not a 32-bit integer.");

        public void SetInt32(int value)
        {
            if (Field?.Type is not (PsoType.SInt or PsoType.UInt) && !IsPlainEnum)
                throw new InvalidOperationException($"{Path} is not a 32-bit integer.");
            BinaryPrimitives.WriteInt32BigEndian(Bytes(4), value);
        }

        /// <summary>Parses and writes a value of this node's type. Throws FormatException/OverflowException on bad input.</summary>
        public void SetValue(string text)
        {
            if (!IsValue)
                throw new InvalidOperationException($"{Path} is not an editable value.");
            text = text.Trim();
            CultureInfo inv = CultureInfo.InvariantCulture;
            switch (Field!.Type)
            {
                case PsoType.Bool:
                    Bytes(1)[0] = text.ToLowerInvariant() switch
                    {
                        "true" or "1" or "yes" => (byte)1,
                        "false" or "0" or "no" => (byte)0,
                        _ => throw new FormatException("Enter true or false."),
                    };
                    break;
                case PsoType.SByte: Bytes(1)[0] = (byte)sbyte.Parse(text, inv); break;
                case PsoType.UByte: Bytes(1)[0] = byte.Parse(text, inv); break;
                case PsoType.SShort: BinaryPrimitives.WriteInt16BigEndian(Bytes(2), short.Parse(text, inv)); break;
                case PsoType.UShort: BinaryPrimitives.WriteUInt16BigEndian(Bytes(2), ushort.Parse(text, inv)); break;
                case PsoType.SInt or PsoType.Enum: BinaryPrimitives.WriteInt32BigEndian(Bytes(4), int.Parse(text, inv)); break;
                case PsoType.UInt: BinaryPrimitives.WriteUInt32BigEndian(Bytes(4), uint.Parse(text, inv)); break;
                case PsoType.Flags:
                    BinaryPrimitives.WriteUInt32BigEndian(Bytes(4), text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                        ? uint.Parse(text[2..], NumberStyles.HexNumber, inv) : uint.Parse(text, inv));
                    break;
                case PsoType.Float:
                    float f = float.Parse(text, NumberStyles.Float, inv);
                    if (!float.IsFinite(f))
                        throw new FormatException("Enter a finite number.");
                    BinaryPrimitives.WriteSingleBigEndian(Bytes(4), f);
                    break;
            }
        }

        public override string ToString() => Path;
    }

    /// <summary>Known script save variable names, matched to the hashes stored in the save (JOAAT of the exact-case name).
    /// Unlike the source project, this does not ship an embedded name-list resource: fields this project looks up
    /// explicitly (health, armor, mission records, checklist, ...) work via their hash regardless; this class only
    /// affects how an otherwise-unidentified field is displayed (as its hash) in a generic tree browser, which this
    /// project does not yet have.</summary>
    public static class PsoNames
    {
        public const string Root = "(save)";

        private static readonly Dictionary<uint, string> Names = new();

        public static uint Hash(string name) => GtaHash.JoaatExactCase(name);

        public static bool IsKnown(uint hash) => Names.ContainsKey(hash);

        public static string NameOf(uint hash) => Names.TryGetValue(hash, out string? n) ? n : $"0x{hash:X8}";
    }
}
