using System.Buffers.Binary;

namespace ForgeX.Core.Patchers;

/// <summary>Minimal read-only PE32+ layout reader for the native patchers.</summary>
public sealed class PeImage
{
    public readonly record struct Section(string Name, uint VirtualSize, uint Va, uint RawSize, uint RawPtr, uint Chars)
    {
        public bool IsExecutable => (Chars & 0x20000000) != 0;
    }

    public byte[] Bytes { get; }
    public bool IsPe32Plus { get; }
    public ushort Machine { get; }
    public IReadOnlyList<Section> Sections { get; } = Array.Empty<Section>();

    public PeImage(byte[] bytes)
    {
        Bytes = bytes;
        if (bytes.Length < 0x40 || bytes[0] != (byte)'M' || bytes[1] != (byte)'Z')
            return;
        int pe = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x3C));
        if (pe < 0 || pe + 24 > bytes.Length || bytes[pe] != (byte)'P' || bytes[pe + 1] != (byte)'E')
            return;
        Machine = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(pe + 4));
        int sectionCount = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(pe + 6));
        int optionalSize = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(pe + 20));
        if (pe + 24 + optionalSize > bytes.Length) return;
        ushort magic = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(pe + 24));
        IsPe32Plus = magic == 0x20B;

        var list = new List<Section>(sectionCount);
        int at = pe + 24 + optionalSize;
        for (int i = 0; i < sectionCount && at + 40 <= bytes.Length; i++, at += 40)
        {
            var name = System.Text.Encoding.ASCII.GetString(bytes, at, 8).TrimEnd('\0');
            list.Add(new Section(
                name,
                BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 8)),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 12)),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 16)),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 20)),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 36))));
        }
        Sections = list;
    }

    public Section? ExecutableSection() =>
        Sections.FirstOrDefault(s => s.Name == ".text" && s.IsExecutable);

    public Section? SectionOfRaw(long rawOffset) =>
        Sections.FirstOrDefault(s => rawOffset >= s.RawPtr && rawOffset < (long)s.RawPtr + s.RawSize);

    public long RawToRva(long rawOffset)
    {
        var section = SectionOfRaw(rawOffset);
        if (section == null) return -1;
        return section.Value.Va + (rawOffset - section.Value.RawPtr);
    }

    public long RvaToRaw(long rva)
    {
        foreach (var section in Sections)
            if (rva >= section.Va && rva < (long)section.Va + Math.Max(section.VirtualSize, section.RawSize))
                return section.RawPtr + (rva - section.Va);
        return -1;
    }
}
