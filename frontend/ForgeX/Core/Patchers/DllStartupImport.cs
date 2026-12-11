using System.Text;

namespace ForgeX.Core.Patchers;

public sealed class DllPlan
{
    public bool Ok { get; set; }
    public bool AlreadyApplied { get; set; }
    public string Error { get; set; } = "";
    public byte[]? Output { get; set; }
    public List<string> Dependencies { get; set; } = new();
    public int ImportsBefore { get; set; }
    public int ImportsAfter { get; set; }
}

public sealed class DllRefusal : Exception
{
    public DllRefusal(string message) : base(message) { }
}

/// <summary>
/// PE data only. Never loads a DLL, executes target code or invokes a helper.
/// A normal import-by-name makes a validated AMD64 DLL a startup dependency;
/// Windows resolves the exact export but does not call it.
/// </summary>
public static class DllStartupImport
{
    private const ulong FileLimit = 128UL * 1024 * 1024;
    private const ulong StringBudget = 8UL * 1024 * 1024;
    private const ulong ThunkBudget = 131072;
    private static readonly byte[] s_marker = Encoding.ASCII.GetBytes("BSIDLLSTARTUPv2\0");
    private const ulong Prefix = 16;

    private static void Need(bool condition, string message)
    {
        if (!condition) throw new DllRefusal(message);
    }

    private static string Lower(string s) => s.ToLowerInvariant();

    private static bool Range(ulong offset, ulong length, ulong size) =>
        offset <= size && length <= size - offset;

    private static ulong Align(ulong value, ulong alignment)
    {
        Need(alignment != 0 && (alignment & (alignment - 1)) == 0, "Invalid PE alignment.");
        Need(value <= 0xffffffffUL - (alignment - 1), "PE alignment overflow.");
        return (value + alignment - 1) & ~(alignment - 1);
    }

    private static ulong Read(byte[] b, ulong offset, int length)
    {
        Need(Range(offset, (ulong)length, (ulong)b.LongLength), "Truncated PE field.");
        ulong value = 0;
        for (int i = 0; i < length; ++i)
            value |= (ulong)b[(int)(offset + (ulong)i)] << (8 * i);
        return value;
    }

    private static void Put(byte[] b, ulong offset, ulong value, int length = 4)
    {
        Need(Range(offset, (ulong)length, (ulong)b.LongLength) &&
             (length == 8 || value < (1UL << (8 * length))), "PE field overflow.");
        for (int i = 0; i < length; ++i)
            b[(int)(offset + (ulong)i)] = (byte)(value >> (8 * i));
    }

    private sealed class Section
    {
        public string Name = "";
        public ulong Va, Vs, Raw, Size, Flags;
    }

    private sealed class Image
    {
        public readonly byte[] B;
        public ulong Coff, Opt, Table, End, Count, Headers, ImageSize, Sa, Fa;
        public readonly List<Section> Sections = new();
        public readonly List<byte[]> Descriptors = new();
        public readonly List<string> Modules = new();
        public ulong ImportRva;
        public ulong StringBytes;

        public Image(byte[] bytes, bool dll)
        {
            B = bytes;
            Need(B.LongLength >= 0x100 && (ulong)B.LongLength <= FileLimit && B[0] == (byte)'M' && B[1] == (byte)'Z',
                "Invalid PE file or file larger than 128 MiB.");
            var pe = Read(B, 0x3c, 4);
            Need(pe >= 0x40 && Read(B, pe, 4) == 0x4550, "Missing PE signature.");
            Coff = pe + 4;
            Opt = Coff + 20;
            Count = Read(B, Coff + 2, 2);
            var os = Read(B, Coff + 16, 2);
            var flags = Read(B, Coff + 18, 2);
            Need(Read(B, Coff, 2) == 0x8664 && (flags & 2) != 0 && ((flags & 0x2000) != 0) == dll,
                "An AMD64 executable and an AMD64 DLL are required (not ARM64, PE32 or an EXE renamed to DLL).");
            Need(Count != 0 && Count < 96 && os >= 240 && Range(Opt, os, (ulong)B.LongLength) &&
                 Read(B, Opt, 2) == 0x20b,
                "Invalid PE32+ optional header or section count.");
            Need(Read(B, Opt + 108, 4) == 16, "Unsupported PE data-directory layout.");
            Table = Opt + os;
            End = Table + Count * 40;
            Headers = Read(B, Opt + 60, 4);
            ImageSize = Read(B, Opt + 56, 4);
            Sa = Read(B, Opt + 32, 4);
            Fa = Read(B, Opt + 36, 4);
            Need(Fa >= 512 && Fa <= 65536 && Sa >= 4096 && Sa >= Fa && Sa <= 0x1000000,
                "Unsupported PE alignment.");
            Need(Align(Fa, Fa) == Fa && Align(Sa, Sa) == Sa && Headers >= End &&
                 Headers <= (ulong)B.LongLength && Headers % Fa == 0 && ImageSize != 0 && ImageSize % Sa == 0,
                "Invalid PE header/image bounds.");
            for (ulong i = 0; i < Count; ++i)
            {
                var o = Table + i * 40;
                Need(Range(o, 40, (ulong)B.LongLength), "Truncated section table.");
                var nameBytes = new List<byte>();
                for (ulong j = 0; j < 8 && B[(int)(o + j)] != 0; ++j)
                    nameBytes.Add(B[(int)(o + j)]);
                var s = new Section
                {
                    Name = Encoding.Latin1.GetString(nameBytes.ToArray()),
                    Va = Read(B, o + 12, 4),
                    Vs = Read(B, o + 8, 4),
                    Raw = Read(B, o + 20, 4),
                    Size = Read(B, o + 16, 4),
                    Flags = Read(B, o + 36, 4)
                };
                Need(s.Va >= Align(Headers, Sa) && s.Va % Sa == 0 &&
                     s.Va + Math.Max(s.Vs, s.Size) <= ImageSize,
                    "Invalid section virtual bounds.");
                Need(s.Size == 0 || (s.Raw >= Headers && s.Raw % Fa == 0 && s.Size % Fa == 0 &&
                                     Range(s.Raw, s.Size, (ulong)B.LongLength)),
                    "Invalid section raw bounds.");
                foreach (var p in Sections)
                {
                    Need(s.Va >= p.Va + Math.Max(p.Vs, p.Size) || p.Va >= s.Va + Math.Max(s.Vs, s.Size),
                        "Overlapping PE virtual sections.");
                    Need(s.Size == 0 || p.Size == 0 || s.Raw >= p.Raw + p.Size || p.Raw >= s.Raw + s.Size,
                        "Overlapping PE file sections.");
                }
                Sections.Add(s);
            }
            var ep = Read(B, Opt + 16, 4);
            if (ep != 0 || !dll)
            {
                Raw(ep, 1);
                Need(Sections.Any(s => ep >= s.Va && ep - s.Va < Math.Max(s.Vs, s.Size) &&
                                       (s.Flags & 0x20000000) != 0),
                    "Invalid executable entry point.");
            }
            ImportRva = Read(B, Opt + 120, 4);
            var importSize = Read(B, Opt + 124, 4);
            if (ImportRva == 0 && importSize == 0) return;
            Need(ImportRva != 0 && importSize >= 20 && importSize <= 2048 * 20,
                "Invalid import directory bounds.");
            var terminated = false;
            ulong thunks = 0;
            for (ulong i = 0; i < importSize / 20; ++i)
            {
                var o = Raw(ImportRva + i * 20, 20);
                var allZero = true;
                for (int k = 0; k < 20; ++k)
                    if (B[(int)(o + (ulong)k)] != 0) { allZero = false; break; }
                if (allZero) { terminated = true; break; }
                var ilt = Read(B, o, 4);
                var iat = Read(B, o + 16, 4);
                Need(iat != 0 && Read(B, o + 12, 4) != 0, "Invalid import descriptor.");
                Modules.Add(ReadString(Read(B, o + 12, 4), 260));
                var source = ilt != 0 ? ilt : iat;
                var endThunk = false;
                for (ulong j = 0; j < 65536; ++j)
                {
                    Need(++thunks <= ThunkBudget, "PE import thunks exceed the parser work budget.");
                    var thunk = Read(B, Raw(source + j * 8, 8), 8);
                    Raw(iat + j * 8, 8);
                    if (thunk == 0) { endThunk = true; break; }
                    if ((thunk & (1UL << 63)) != 0)
                        Need((thunk & 0x7fffffffffff0000UL) == 0, "Invalid ordinal import.");
                    else
                    {
                        Raw(thunk, 2);
                        ReadString(thunk + 2, 4096);
                    }
                }
                Need(endThunk, "Unterminated import thunks.");
                var descriptor = new byte[20];
                Array.Copy(B, (long)o, descriptor, 0, 20);
                Descriptors.Add(descriptor);
            }
            Need(terminated, "Unterminated import directory.");
        }

        public (ulong Raw, ulong Length) Span(ulong rva)
        {
            Need(rva <= 0xffffffffUL, "RVA overflow.");
            if (rva < Headers) return (rva, Headers - rva);
            foreach (var s in Sections)
                if (rva >= s.Va && rva - s.Va < s.Size)
                    return (s.Raw + rva - s.Va, s.Size - (rva - s.Va));
            throw new DllRefusal("RVA outside file-backed data.");
        }

        public ulong Raw(ulong rva, ulong length)
        {
            var (raw, available) = Span(rva);
            Need(length <= available && Range(raw, length, (ulong)B.LongLength), "RVA outside file-backed data.");
            return raw;
        }

        public string ReadString(ulong rva, ulong max)
        {
            var (raw, available) = Span(rva);
            var n = Math.Min(max, available);
            var sb = new StringBuilder();
            for (ulong i = 0; i < n; ++i)
            {
                Need(++StringBytes <= StringBudget, "PE import strings exceed the parser work budget.");
                var c = B[(int)(raw + i)];
                if (c == 0)
                {
                    Need(sb.Length > 0, "Empty PE string.");
                    return sb.ToString();
                }
                Need(c >= 32 && c < 127, "Invalid PE ASCII string.");
                sb.Append((char)c);
            }
            throw new DllRefusal("Unterminated PE string.");
        }
    }

    // Validate exactly what Windows will resolve. No export is ever invoked.
    // Forwarders and data exports are rejected rather than guessed at.
    private static void RequireExport(Image dll, string requested)
    {
        var rva = Read(dll.B, dll.Opt + 112, 4);
        var size = Read(dll.B, dll.Opt + 116, 4);
        Need(rva != 0 && size >= 40 && size <= FileLimit,
            "The DLL needs the selected named function export; it has no valid export directory.");
        var dir = dll.Raw(rva, 40);
        dll.Raw(rva, size);
        var functions = Read(dll.B, dir + 20, 4);
        var names = Read(dll.B, dir + 24, 4);
        Need(functions != 0 && functions <= 1000000 && names != 0 && names <= 1000000,
            "Invalid or empty DLL export tables.");
        var ft = dll.Raw(Read(dll.B, dir + 28, 4), functions * 4);
        var nt = dll.Raw(Read(dll.B, dir + 32, 4), names * 4);
        var ot = dll.Raw(Read(dll.B, dir + 36, 4), names * 2);
        ulong address = 0;
        var found = false;
        string? previous = null;
        for (ulong i = 0; i < names; ++i)
        {
            var name = dll.ReadString(Read(dll.B, nt + i * 4, 4), 4096);
            Need(i == 0 || string.CompareOrdinal(previous, name) < 0,
                "Unsorted or duplicate DLL export names.");
            previous = name;
            var ordinal = Read(dll.B, ot + i * 2, 2);
            Need(ordinal < functions, "DLL export ordinal is outside the function table.");
            if (name == requested)
            {
                found = true;
                address = Read(dll.B, ft + ordinal * 4, 4);
            }
        }
        Need(found, "Selected export is absent from the DLL (names are case-sensitive).");
        Need(address != 0, "Selected DLL export has a null function address.");
        Need(address < rva || address >= rva + size,
            "Selected export is a forwarder; choose a real native function export.");
        dll.Raw(address, 1);
        Need(dll.Sections.Any(s => address >= s.Va && address - s.Va < Math.Max(s.Vs, s.Size) &&
                                   (s.Flags & 0x20000000) != 0),
            "Selected DLL export does not point to executable, file-backed native code.");
    }

    private static uint Checksum(byte[] b, ulong at)
    {
        ulong sum = 0;
        for (ulong i = 0; i < (ulong)b.LongLength; i += 2)
        {
            if (i == at || i == at + 2) continue;
            sum += b[(int)i] | (i + 1 < (ulong)b.LongLength ? (ulong)b[(int)(i + 1)] << 8 : 0);
            sum = (sum & 0xffff) + (sum >> 16);
        }
        return (uint)(sum + (ulong)b.LongLength);
    }

    private static byte[] Descriptor(ulong va, ulong ilt, ulong filename, ulong iat)
    {
        var d = new byte[20];
        Put(d, 0, va + ilt);
        Put(d, 12, va + filename);
        Put(d, 16, va + iat);
        return d;
    }

    public static bool ValidName(string s)
    {
        if (s.Length < 5 || s.Length > 120 || Lower(s[^4..]) != ".dll" || s[0] == '.') return false;
        foreach (var c in s)
            if (!(char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.')) return false;
        var stem = Lower(s[..s.IndexOf('.')]);
        if (stem is "con" or "prn" or "aux" or "nul") return false;
        if (stem.Length == 4 && (stem[..3] == "com" || stem[..3] == "lpt") && stem[3] is >= '1' and <= '9')
            return false;
        return true;
    }

    public static bool ValidExportName(string name) =>
        name.Length is > 0 and <= 255 && name.All(c => c >= 33 && c <= 126);

    public static DllPlan Prepare(byte[] exe, byte[] dll, string name, string exportName)
    {
        var p = new DllPlan();
        try
        {
            Need(ValidName(name),
                "Use an ASCII DLL filename (letters, digits, dot, dash or underscore; no paths, spaces or reserved device names).");
            Need(ValidExportName(exportName),
                "Enter an exact ASCII function export name (1-255 non-space characters).");
            var target = new Image(exe, false);
            var payload = new Image(dll, true);
            RequireExport(payload, exportName);
            p.Dependencies = payload.Modules.ToList();
            p.ImportsBefore = target.Modules.Count;
            var own = target.Sections.FirstOrDefault(s => s.Name == ".bsidll");
            if (own != null)
            {
                Need(target.Sections.Count(s => s.Name == ".bsidll") == 1 &&
                     ReferenceEquals(own, target.Sections[^1]) && own.Size >= Prefix &&
                     own.Raw + own.Size == (ulong)exe.LongLength &&
                     exe.AsSpan((int)own.Raw, s_marker.Length).SequenceEqual(s_marker) &&
                     target.ImportRva == own.Va + Prefix && target.Modules.Count != 0,
                    "Unrecognized .bsidll section; nothing was changed.");
                Need(Lower(target.Modules[^1]) == Lower(name),
                    "A different startup DLL is already installed. Restore it before choosing another.");
                var ds0 = (ulong)(target.Modules.Count + 1) * 20;
                var ilt0 = Align(Prefix + ds0, 8);
                var iat0 = ilt0 + 16;
                var filename0 = iat0 + 16;
                var hint0 = Align(filename0 + (ulong)target.Modules[^1].Length + 1, 2);
                var vs0 = hint0 + 2 + (ulong)exportName.Length + 1;
                Need(own.Vs == vs0 && own.Size == Align(vs0, target.Fa) && own.Flags == 0xc0000040 &&
                     Read(exe, target.Opt + 124, 4) == ds0 &&
                     target.Descriptors[^1].AsSpan().SequenceEqual(Descriptor(own.Va, ilt0, filename0, iat0)) &&
                     target.ReadString(own.Va + filename0, 121) == target.Modules[^1] &&
                     Read(exe, own.Raw + ilt0, 8) == own.Va + hint0 &&
                     Read(exe, own.Raw + iat0, 8) == own.Va + hint0 &&
                     Read(exe, own.Raw + ilt0 + 8, 8) == 0 && Read(exe, own.Raw + iat0 + 8, 8) == 0 &&
                     Read(exe, own.Raw + hint0, 2) == 0 &&
                     target.ReadString(own.Va + hint0 + 2, 256) == exportName,
                    "The startup import no longer matches this patcher's format; nothing was changed.");
                p.Ok = p.AlreadyApplied = true;
                p.Output = exe;
                p.ImportsAfter = p.ImportsBefore;
                return p;
            }
            foreach (var module in target.Modules)
                Need(Lower(module) != Lower(name),
                    "This DLL is already an original dependency; no duplicate import will be added.");
            // Bound import tables may cache old descriptor/timestamp relationships.
            Need(Read(exe, target.Opt + 200, 4) == 0 && Read(exe, target.Opt + 204, 4) == 0,
                "Bound import tables are not supported; nothing was changed.");
            Need(target.End + 40 <= target.Headers, "No room for a new PE section header.");
            for (var i = target.End; i < target.End + 40; ++i)
                Need(exe[(int)i] == 0, "The new section-header slot contains data; refusing to overwrite it.");
            var ds = (ulong)(target.Descriptors.Count + 2) * 20;
            Need(ds <= 2048 * 20, "No room within the import-descriptor safety limit.");
            var ilt = Align(Prefix + ds, 8);
            var iat = ilt + 16;
            var filename = iat + 16;
            var hint = Align(filename + (ulong)name.Length + 1, 2);
            var size = hint + 2 + (ulong)exportName.Length + 1;
            var rawSize = Align(size, target.Fa);
            var va = Align(target.ImageSize, target.Sa);
            var offset = Align((ulong)exe.LongLength, target.Fa);
            Need(offset + rawSize <= FileLimit, "Patched EXE would exceed 128 MiB.");
            var output = new byte[(int)(offset + rawSize)];
            Array.Copy(exe, output, exe.Length);
            Array.Copy(s_marker, 0, output, (int)offset, s_marker.Length);
            var cursor = offset + Prefix;
            foreach (var d in target.Descriptors)
            {
                Array.Copy(d, 0, output, (int)cursor, 20);
                cursor += 20;
            }
            var added = Descriptor(va, ilt, filename, iat);
            Array.Copy(added, 0, output, (int)cursor, 20);
            // A real symbol is essential: Windows skipped DLLs with empty thunk
            // lists in the actual startup test. Resolving this symbol never calls it.
            Put(output, offset + ilt, va + hint, 8);
            Put(output, offset + iat, va + hint, 8);
            var nameBytes = Encoding.ASCII.GetBytes(name);
            Array.Copy(nameBytes, 0, output, (int)(offset + filename), nameBytes.Length);
            var exportBytes = Encoding.ASCII.GetBytes(exportName);
            Array.Copy(exportBytes, 0, output, (int)(offset + hint + 2), exportBytes.Length);
            var section = Encoding.ASCII.GetBytes(".bsidll\0");
            Array.Copy(section, 0, output, (int)target.End, section.Length);
            Put(output, target.End + 8, size);
            Put(output, target.End + 12, va);
            Put(output, target.End + 16, rawSize);
            Put(output, target.End + 20, offset);
            Put(output, target.End + 36, 0xc0000040);
            Put(output, target.Coff + 2, target.Count + 1, 2);
            Put(output, target.Opt + 56, Align(va + size, target.Sa));
            Put(output, target.Opt + 8, Read(exe, target.Opt + 8, 4) + rawSize);
            Put(output, target.Opt + 120, va + Prefix);
            Put(output, target.Opt + 124, ds);
            Put(output, target.Opt + 64, 0);
            Put(output, target.Opt + 64, Checksum(output, target.Opt + 64));
            var verified = new Image(output, false);
            Need(verified.Modules.Count == target.Modules.Count + 1 && verified.Modules[^1] == name,
                "Prepared import failed verification.");
            for (var i = 0; i < target.Descriptors.Count; ++i)
                Need(verified.Descriptors[i].AsSpan().SequenceEqual(target.Descriptors[i]),
                    "Original import descriptor changed.");
            p.ImportsAfter = verified.Modules.Count;
            p.Output = output;
            p.Ok = true;
        }
        catch (Exception e) when (e is DllRefusal or ArgumentException or IndexOutOfRangeException)
        {
            p.Output = null;
            p.Error = e.Message;
        }
        return p;
    }
}
