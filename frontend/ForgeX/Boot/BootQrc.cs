using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace ForgeX.Boot;

// Byte-exact port of the Boot Wallpaper Patcher qrc/QML logic (classic Qt 5.15 and 5.22+ Qt 6).
// Everything works on the exe bytes in memory; the caller decides where they are written.
public sealed class QrcStream
{
    public int Off { get; init; }
    public int Slot { get; init; }
    public int Ulen { get; init; }
    public byte[] Raw { get; init; } = Array.Empty<byte>();
}

public sealed record QrcVariant(byte[] Text, string? Note);

public static class BootQrc
{
    private static readonly byte[] Qv4Magic = Encoding.ASCII.GetBytes("qv4cdata");
    private const string OvlName = "overlayPrimary";
    private const string OvlNew = "transparent";
    private const string OvlAnchor = "iBootProgressRect";

    private static readonly Regex ReOvlColor = new(
        @"(color:\s*UiTheme\.colors\.)overlayPrimary(?![A-Za-z0-9_])", RegexOptions.Compiled);

    private static readonly Regex ReOvlGlow = new(
        "visible:\\s*uiBackend\\.oem\\s*===\\s*\"msi5\"\\s*\\?\\s*true\\s*:\\s*false" +
        "(?=[ \\t]*\\r?\\n\\s*anchors\\.fill:\\s*iBootProgressRect)", RegexOptions.Compiled);

    private static readonly Regex ReSolid = new(
        "(?<=\\n)([ \\t]*)color:\\s*uiBackend\\.oem\\s*===\\s*\"msi5\"\\s*\\?\\s*UiTheme\\.colors\\.primary80" +
        "\\s*:\\s*\"#000000\"", RegexOptions.Compiled);

    private static readonly Regex ReImgVisible = new(
        "visible:\\s*uiBackend\\.oem\\s*===\\s*\"msi5\"\\s*\\?\\s*false\\s*:\\s*true" +
        "(?=\\s*\\r?\\n\\s*onStatusChanged)", RegexOptions.Compiled);

    private static readonly Regex ReLoading = new(
        "(id:\\s*iBootLoadingText\\s*\\r?\\n\\s*)text:\\s*qsTranslate\\(\\s*\"QObject\"\\s*,\\s*\"Loading\\.\\.\\.\"\\s*\\)",
        RegexOptions.Compiled);

    private static readonly Regex ReBootImage = new(@"id:\s*iBootImage", RegexOptions.Compiled);
    private static readonly Regex RePromoControl = new(@"id:\s*iPromotionControl", RegexOptions.Compiled);
    private static readonly Regex ReLoadingId = new(@"id:\s*iBootLoadingText", RegexOptions.Compiled);
    private static readonly Regex ReImageObject = new(@"Image\s*\{\s*id:\s*iBootImage", RegexOptions.Compiled);
    private static readonly Regex ReFunc = new(@"(?m)^ {4}function\s+(\w+)\s*\(", RegexOptions.Compiled);
    private static readonly Regex ReProp = new(@"(?m)^ {4}(?:readonly\s+)?property\s+[\w.<>]+\s+(\w+)\s*:", RegexOptions.Compiled);

    private static readonly string[] BootAdFuncs =
    {
        "fShowPromotionGrid",
        "fSetBootPromotion",
        "fSetDefaultAppSpecificBootBanner"
    };

    // ------------------------------------------------------------------ streams

    public static List<QrcStream> FindStreams(byte[] data)
    {
        var outList = new List<QrcStream>();
        int n = data.Length;
        for (int i = 0; i + 1 < n; i++)
        {
            if (data[i] != 0x78) continue;
            if (data[i + 1] != 0x01 && data[i + 1] != 0x5e && data[i + 1] != 0x9c && data[i + 1] != 0xda) continue;
            if (i < 8) continue;
            uint tot = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(i - 8, 4));
            uint ulen = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(i - 4, 4));
            long slot = (long)tot - 4;
            if (slot < 8 || ulen < 16 || ulen > 128L * 1024 * 1024) continue;
            if (i + slot > n || slot > ulen + ulen / 4 + 128) continue;
            if (!TryDecompress(data, i, (int)slot, out var raw)) continue;
            if (raw.Length != ulen) continue;
            outList.Add(new QrcStream { Off = i, Slot = (int)slot, Ulen = (int)ulen, Raw = raw });
        }
        return outList;
    }

    private static bool TryDecompress(byte[] data, int offset, int length, out byte[] raw)
    {
        raw = Array.Empty<byte>();
        try
        {
            using var input = new MemoryStream(data, offset, length, writable: false);
            using var z = new ZLibStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            z.CopyTo(output);
            raw = output.ToArray();
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }

    public static byte[] CompressBest(byte[] b)
    {
        byte[]? best = null;
        foreach (var level in new[] { CompressionLevel.SmallestSize, CompressionLevel.Optimal })
        {
            using var ms = new MemoryStream();
            using (var z = new ZLibStream(ms, level, leaveOpen: true))
                z.Write(b, 0, b.Length);
            var z2 = ms.ToArray();
            if (best == null || z2.Length < best.Length) best = z2;
        }
        return best!;
    }

    // Same text first; if it does not fit its slot, remove the least invasive content.
    public static IEnumerable<QrcVariant> Variants(byte[] b)
    {
        yield return new QrcVariant(b, null);

        var t0 = Encoding.Latin1.GetString(b);
        var t2 = Regex.Replace(t0, "[ \\t]+(?=\\r?\\n)", "");
        t2 = Regex.Replace(t2, "(\\r?\\n){3,}", "\r\n\r\n");
        if (t2 != t0) yield return new QrcVariant(Encoding.Latin1.GetBytes(t2), "extra whitespace trimmed");

        var t3 = Regex.Replace(t2, "\\A\\s*/\\*.*?\\*/\\s*", "", RegexOptions.Singleline);
        if (t3 != t2) yield return new QrcVariant(Encoding.Latin1.GetBytes(t3), "license comment removed");

        var t4 = Regex.Replace(t3, "^[ \\t]*//[^\\r\\n]*\\r?\\n", "", RegexOptions.Multiline);
        if (t4 != t3) yield return new QrcVariant(Encoding.Latin1.GetBytes(t4), "// comment lines removed");

        var t5 = Regex.Replace(t4, "^[ \\t]+", "", RegexOptions.Multiline);
        t5 = Regex.Replace(t5, "(\\r?\\n){2,}", "\r\n");
        yield return new QrcVariant(Encoding.Latin1.GetBytes(t5), "indentation trimmed");
    }

    /// <summary>Re-compress text into the stream's original slot (zero padded) and fix its ulen word.</summary>
    public static string? WriteStream(byte[] output, QrcStream stream, byte[] text)
    {
        foreach (var variant in Variants(text))
        {
            var z = CompressBest(variant.Text);
            if (z.Length > stream.Slot) continue;
            if (!TryDecompress(z, 0, z.Length, out var check) || !check.AsSpan().SequenceEqual(variant.Text))
                throw new PatchException("Internal error: the compressed boot resource failed its round-trip check.");
            Array.Clear(output, stream.Off, stream.Slot);
            Buffer.BlockCopy(z, 0, output, stream.Off, z.Length);
            if (variant.Text.Length != stream.Ulen)
                BinaryPrimitives.WriteUInt32BigEndian(output.AsSpan(stream.Off - 4, 4), (uint)variant.Text.Length);
            return variant.Note;
        }
        throw new PatchException(
            $"The edited boot screen QML does not fit its resource slot ({stream.Slot} bytes).");
    }

    // ------------------------------------------------------- compiled Qt units

    private sealed class OvlUnit
    {
        public int Lo;
        public List<(int Off, int Size, string Text)> Strings = new();
        public List<uint> Looks = new();
    }

    private static List<int> MagicStarts(byte[] data)
    {
        var list = new List<int>();
        int from = 0;
        while (true)
        {
            int i = IndexOf(data, Qv4Magic, from);
            if (i < 0) break;
            list.Add(i);
            from = i + 1;
        }
        return list;
    }

    private static int IndexOf(byte[] haystack, byte[] needle, int from)
    {
        if (needle.Length == 0) return from <= haystack.Length ? from : -1;
        int end = haystack.Length - needle.Length;
        for (int i = Math.Max(0, from); i <= end; i++)
        {
            if (haystack[i] != needle[0]) continue;
            int k = 1;
            while (k < needle.Length && haystack[i + k] == needle[k]) k++;
            if (k == needle.Length) return i;
        }
        return -1;
    }

    private static bool Contains(byte[] data, byte[] needle, int start, int end)
    {
        if (needle.Length == 0) return true;
        int last = Math.Min(end, data.Length) - needle.Length;
        for (int i = Math.Max(0, start); i <= last; i++)
        {
            int k = 0;
            while (k < needle.Length && data[i + k] == needle[k]) k++;
            if (k == needle.Length) return true;
        }
        return false;
    }

    private static int UnitEnd(byte[] data, int start, int next)
    {
        if (start + 28 > data.Length) return next;
        uint len = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(start + 24, 4));
        long e = start + (long)len + 16;
        return (int)Math.Min(next, Math.Max(start, e));
    }

    private static uint U32(byte[] d, int off) =>
        BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(off, 4));

    private static int I32(byte[] d, int off) =>
        BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(off, 4));

    private static void WriteU32(byte[] d, int off, uint v) =>
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(off, 4), v);

    private static OvlUnit? ParseUnit(byte[] data, int start, int end)
    {
        try
        {
            int n = end - start;
            if (n < 256) return null;
            uint qt = U32(data, start + 12);
            if ((qt >> 16) != 5 || ((qt >> 8) & 0xFF) != 15) return null;
            uint ns = U32(data, start + 112);
            uint so = U32(data, start + 116);
            uint nl = U32(data, start + 152);
            uint lo = U32(data, start + 156);
            if (!(ns > 0 && ns < 20000 && nl > 0 && nl < 200000)) return null;
            if (so + 4L * ns > n || lo + 4L * nl > n) return null;

            var unit = new OvlUnit { Lo = (int)lo };
            for (int i = 0; i < ns; i++)
            {
                uint off = U32(data, start + (int)so + 4 * i);
                if (off + 24 > n) return null;
                int r = I32(data, start + (int)off);
                int size = I32(data, start + (int)off + 4);
                if (r != -1 || size < 0 || size > 4096 || off + 24 + 2L * size > n) return null;
                var txt = Encoding.Unicode.GetString(data, start + (int)off + 24, 2 * size);
                unit.Strings.Add(((int)off, size, txt));
            }
            for (int i = 0; i < nl; i++)
            {
                uint v = U32(data, start + (int)lo + 4 * i);
                if ((v >> 4) >= ns) return null;
                unit.Looks.Add(v);
            }
            return unit;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static int PatchOverlayCompiled(byte[] output, byte[] orig)
    {
        var starts = MagicStarts(orig);
        var anchor16 = Encoding.Unicode.GetBytes(OvlAnchor);
        int patched = 0;

        for (int k = 0; k < starts.Count; k++)
        {
            int st = starts[k];
            int nxt = k + 1 < starts.Count ? starts[k + 1] : orig.Length;
            int end = UnitEnd(orig, st, nxt);
            if (!Contains(orig, anchor16, st, end)) continue;
            var info = ParseUnit(orig, st, end);
            if (info == null) continue;

            var idx = new Dictionary<string, int>();
            for (int i = 0; i < info.Strings.Count; i++)
                idx.TryAdd(info.Strings[i].Text, i);

            string Name(int i) => info.Strings[(int)(info.Looks[i] >> 4)].Text;

            if (!idx.TryGetValue(OvlName, out int ov)) continue;
            var ovLk = new List<int>();
            for (int i = 0; i < info.Looks.Count; i++)
                if ((info.Looks[i] >> 4) == (uint)ov) ovLk.Add(i);

            var targets = ovLk.Where(i => i >= 2 && Name(i - 1) == "colors" && Name(i - 2) == "UiTheme").ToList();
            if (targets.Count == 0) continue;

            var shadow = new List<int>();
            foreach (var t in targets)
            {
                if (t >= 6 && Name(t - 6) == "UiTheme" && Name(t - 5) == "colors" &&
                    Name(t - 4) == "primary80" && Name(t - 3) == OvlAnchor &&
                    Name(t - 2) == "UiTheme" && Name(t - 1) == "colors")
                    shadow.Add(t - 4);
            }

            int newI;
            if (idx.TryGetValue(OvlNew, out int found)) newI = found;
            else
            {
                if (targets.Count != ovLk.Count) continue;
                var (off, size, _) = info.Strings[ov];
                if (size < OvlNew.Length) continue;
                int a = st + off;
                WriteU32(output, a + 4, (uint)OvlNew.Length);
                var rawNew = Encoding.Unicode.GetBytes(OvlNew);
                int zeroLen = Math.Min(2 * size + 2, output.Length - (a + 24));
                if (zeroLen < rawNew.Length) continue;
                Array.Clear(output, a + 24, zeroLen);
                Buffer.BlockCopy(rawNew, 0, output, a + 24, rawNew.Length);
                newI = ov;
            }

            foreach (int lk in targets.Concat(shadow))
            {
                int a = st + info.Lo + 4 * lk;
                if (a + 4 > orig.Length) continue;
                uint typ = U32(orig, a) & 0xF;
                WriteU32(output, a, ((uint)newI << 4) | typ);
            }
            patched++;
        }
        return patched;
    }

    private static int SetBootUnitValid(byte[] output, byte[] orig, bool valid)
    {
        var starts = MagicStarts(orig);
        if (starts.Count == 0) return 0;
        var versions = starts.Select(st => U32(orig, st + 8)).GroupBy(v => v)
            .OrderByDescending(g => g.Count()).First().Key;
        var anchor16 = Encoding.Unicode.GetBytes(OvlAnchor);
        int changed = 0;
        for (int k = 0; k < starts.Count; k++)
        {
            int st = starts[k];
            int nxt = k + 1 < starts.Count ? starts[k + 1] : orig.Length;
            if (!Contains(orig, anchor16, st, nxt)) continue;
            uint want = valid ? versions : versions ^ 0x80000000;
            if (U32(orig, st + 8) != want)
            {
                WriteU32(output, st + 8, want);
                changed++;
            }
        }
        return changed;
    }

    private static int InvalidateUnit(byte[] output, params string[] anchors)
    {
        var orig = (byte[])output.Clone();
        var starts = MagicStarts(orig);
        var ranges = new List<(int Start, int End)>();
        for (int k = 0; k < starts.Count; k++)
        {
            int nxt = k + 1 < starts.Count ? starts[k + 1] : orig.Length;
            ranges.Add((starts[k], UnitEnd(orig, starts[k], nxt)));
        }
        var a16 = anchors.Select(Encoding.Unicode.GetBytes).ToArray();
        var hits = ranges.Where(r => a16.All(a => Contains(orig, a, r.Start, r.End))).ToList();
        if (hits.Count != 1) return 0;
        uint v = U32(orig, hits[0].Start + 8);
        WriteU32(output, hits[0].Start + 8, v | 0x80000000);
        return 1;
    }

    private static readonly (string Label, string Marker, Regex Rx, Func<Match, string> Sub, string[] Anchors)[] InAppAds =
    {
        ("Side banner ads: removed",
            @"adsBackend\.pLeftAds",
            new Regex(@"(model:\s*)adsBackend\.pLeftAds", RegexOptions.Compiled),
            m => m.Groups[1].Value + "0",
            new[] { "pLeftAds" }),
        ("Exit promotions popup: removed",
            @"PlrExitPromotionsWindow\.qml",
            new Regex(@"if\s*\(\s*plrBackend\.pExitPromotionViewModel\.pReady\s*\)", RegexOptions.Compiled),
            _ => "if (false)",
            new[] { "PlrExitPromotionsWindow.qml", "fShowClosePlrMsg" })
    };

    public static int PatchInAppAds(byte[] output)
    {
        int total = 0;
        foreach (var spec in InAppAds)
        {
            foreach (var st in FindStreams(output))
            {
                var text = Encoding.Latin1.GetString(st.Raw);
                if (!Regex.IsMatch(text, spec.Marker)) continue;
                int n = spec.Rx.Matches(text).Count;
                if (n == 0) continue;
                var next = spec.Rx.Replace(text, m => spec.Sub(m));
                try
                {
                    WriteStream(output, st, Encoding.Latin1.GetBytes(next));
                }
                catch (PatchException)
                {
                    break;
                }
                if (InvalidateUnit(output, spec.Anchors) == 1) total += n;
                break;
            }
        }
        return total;
    }

    // --------------------------------------------------------- boot patches

    private static string StripBootAds(string text, out int count)
    {
        int total = 0;
        foreach (var name in BootAdFuncs)
        {
            var rx = new Regex("(function\\s+" + name + "\\s*\\([^)]*\\)\\s*\\{)");
            var next = rx.Replace(text, m => m.Groups[1].Value + " return; ", 1);
            if (next != text) total++;
            text = next;
        }
        count = total;
        return text;
    }

    private static string VideoHost(string videoRel)
    {
        const string template = """
    Item {
        id: iBootVideoHost
        anchors.fill: iBootImage
        Component.onCompleted: {
            try {
                var p = String(Qt.application.arguments[0]).replace(/\\/g, "/")
                var i = p.lastIndexOf("/")
                if (i < 0) return
                var u = encodeURI("file:///" + p.substring(0, i + 1) + "@@VIDEO@@")
                Qt.createQmlObject("import QtMultimedia 5.15\nVideo{anchors.fill:parent;source:\"" + u + "\";autoPlay:true;loops:MediaPlayer.Infinite;muted:true;fillMode:VideoOutput.PreserveAspectCrop;opacity:playbackState===MediaPlayer.PlayingState?1:0;onVisibleChanged:{if(!visible)stop()}}", iBootVideoHost, "bootvideo")
            } catch (e) {}
        }
    }

""";
        return template.Replace("@@VIDEO@@", videoRel);
    }

    private static int ObjectEnd(string text, int start)
    {
        int i = text.IndexOf('{', start);
        if (i < 0) throw new PatchException("Boot wallpaper element is not balanced in the QML.");
        int depth = 0;
        char q = '\0';
        while (i < text.Length)
        {
            char c = text[i];
            if (q != '\0')
            {
                if (c == '\\') { i += 2; continue; }
                if (c == q) q = '\0';
            }
            else if (c == '"' || c == '\'') q = c;
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                int nl = text.IndexOf('\n', i);
                if (nl < 0) break;
                i = nl;
                continue;
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                int e = text.IndexOf("*/", i, StringComparison.Ordinal);
                if (e < 0) break;
                i = e + 1;
            }
            else if (c == '{') depth++;
            else if (c == '}')
            {
                depth--;
                if (depth == 0) return i + 1;
            }
            i++;
        }
        throw new PatchException("Boot wallpaper element is not balanced in the QML.");
    }

    // Qt 5.15 boot screen: clean look + optional live wallpaper host.
    public static (byte[] Data, List<string> Notes, int Hits) PatchBootScreenLegacy(
        byte[] data, string? videoRel, bool ads)
    {
        var orig = (byte[])data.Clone();
        var output = (byte[])data.Clone();
        var notes = new List<string>();

        // 1) translucent bottom panel -> transparent (compiled unit + QML source)
        PatchOverlayCompiled(output, orig);
        QrcStream? target = null;
        foreach (var s in FindStreams(output))
        {
            var raw = Encoding.Latin1.GetString(s.Raw);
            if (ReBootImage.IsMatch(raw) && RePromoControl.IsMatch(raw))
            {
                target = s;
                break;
            }
        }
        if (target == null)
            throw new PatchException(
                "Boot screen QML (iBootImage) not found in this EXE.\nSelect a supported HD-Player.exe.");

        var text = Encoding.Latin1.GetString(target.Raw);
        var (nCol, text1) = CountReplace(text, ReOvlColor,
            m => m.Groups[1].Value + OvlNew + new string(' ', OvlName.Length - OvlNew.Length));
        var (nGlow, text2) = CountReplace(text1, ReOvlGlow,
            m => "visible: false" + new string(' ', m.Length - "visible: false".Length));
        text = text2;
        if (nCol > 0) notes.Add("Bottom panel: transparent");

        // 2) clean look: no solid colour, wallpaper visible, no "Loading..." text
        var (nSolid, s1) = CountReplace(text, ReSolid, m => m.Groups[1].Value + "color: \"transparent\"");
        var (nImg, s2) = CountReplace(s1, ReImgVisible, _ => "visible: true");
        var (nLoad, s3) = CountReplace(s2, ReLoading, m => m.Groups[1].Value + "text: \"\"");
        text = s3;

        int nAds = 0;
        if (ads)
        {
            text = StripBootAds(text, out nAds);
            if (nAds > 0) notes.Add("Boot ads: removed (promo banner + Click button, app banner)");
        }
        if (nSolid > 0) notes.Add("Solid colour fallback: removed");
        if (nImg > 0) notes.Add("Wallpaper image: enabled");
        if (nLoad > 0) notes.Add("Loading text: removed");
        if (nCol == 0 && nSolid == 0 && nImg == 0 && nLoad == 0 && nAds == 0 && videoRel == null)
            throw new PatchException("The boot screen QML has an unexpected layout (nothing to patch).");

        // 3) live wallpaper host, right after the wallpaper Image element
        if (videoRel != null)
        {
            var m = ReImageObject.Match(text);
            if (!m.Success) throw new PatchException("Could not locate the boot wallpaper Image element.");
            int end = ObjectEnd(text, m.Index);
            var tail = text[end..].TrimStart('\r', '\n');
            text = text[..end] + "\r\n" + VideoHost(videoRel) + tail;
            notes.Add("Live wallpaper: " + videoRel.Replace("/", "\\"));
        }

        WriteStream(output, target, Encoding.Latin1.GetBytes(text));

        // 4) Qt prefers the precompiled unit over the QML source -> disable the boot unit
        SetBootUnitValid(output, (byte[])output.Clone(), false);

        if (ads)
        {
            int nIn = PatchInAppAds(output);
            nAds += nIn;
            if (nIn > 0) notes.Add("Side banner ads / exit promotions: removed");
        }
        int hits = nCol + nGlow + nSolid + nImg + nLoad + nAds + (videoRel != null ? 1 : 0);
        return (output, notes, hits);
    }

    private static (int Count, string Text) CountReplace(string text, Regex rx, Func<Match, string> sub)
    {
        int n = rx.Matches(text).Count;
        return n == 0 ? (0, text) : (n, rx.Replace(text, m => sub(m)));
    }

    // 5.22+ (Qt 6) boot screen: rebuilt from a compact template; interface checked first.
    public static string ModernBootText(string videoRel) => ModernTemplate.Replace("@@VIDEO@@", videoRel);

    private static readonly string ModernTemplate = """
import QtQuick 2.15
import QtQuick.Controls 2.15
import QtQuick.Layouts 1.15
import QtQuick.Window 2.15
import QtMultimedia

Item {
    clip: true

    property bool pBootImageButtonVisible: false
    property bool pBootAppDataVisible: false
    property bool pBootAppInfoVisible: false
    property bool pBootRectVisible: false
    property bool pBootGridVisible: false
    property bool pGridActionQueued: false
    property string pBootVideo: {
        var p = String(Qt.application.arguments[0]).replace(/"/g, "").replace(/\\/g, "/")
        var i = p.lastIndexOf("/")
        return i < 0 ? "" : encodeURI("file:///" + p.substring(0, i + 1) + "@@VIDEO@@")
    }

    onVisibleChanged: visible ? iBootPlayer.play() : iBootPlayer.stop()

    Image {
        id: iBootImage
        source: "qrcAssets/bootBackgroundImage" + (plrBackend.getOrientation() === 0 ?  "" : "Potrait") + ".jpg"
        height: Math.min(parent.height, plrBackend.getOrientation() === 0 ? parent.width * (9/16) : parent.width * (16/9))
        width: Math.min(parent.width, plrBackend.getOrientation() === 0 ? parent.height * (16/9) : parent.height * (9/16))
        anchors.top: parent.top
        anchors.horizontalCenter: parent.horizontalCenter
        MouseArea {
            anchors.fill: parent
            enabled: pBootImageButtonVisible && !iBootImageBtn.visible
            onClicked: fPromotionClick()
        }
    }

    MediaPlayer {
        id: iBootPlayer
        source: pBootVideo
        videoOutput: iBootVideo
        loops: MediaPlayer.Infinite
        audioOutput: AudioOutput { muted: true }
        onErrorOccurred: iBootVideo.visible = false
        Component.onCompleted: if (pBootVideo !== "") play()
    }

    VideoOutput {
        id: iBootVideo
        anchors.fill: parent
        fillMode: VideoOutput.PreserveAspectCrop
    }

    Text {
        id: iBootLoadingText
        z: 1
        text: ""
        visible: uiBackend.confGetBool("bst.enable_boot_banner") || uiBackend.confGetBool("bst.feature.show_boot_banner_preference") === false
        font: UiTheme.fonts.bodyExtraLarge
        color: UiTheme.colors.primary20
        anchors.verticalCenterOffset: -50
        anchors.verticalCenter: parent.verticalCenter
        anchors.horizontalCenter: parent.horizontalCenter
    }

    Rectangle {
        id: iPromotionInfoRect
        anchors.bottom: iBootImage.bottom
        anchors.right: iBootImage.right
        anchors.bottomMargin: 52
        anchors.rightMargin: 12
        height: iPromotionInfoText.height
        color: UiTheme.colors.primary80
        width: iPromotionInfoText.width
        visible: pBootRectVisible && iAppwin.height > 225
        Text {
            id: iPromotionInfoText
            text: qsTranslate("QObject", "Action will resume after boot up")
            color: UiTheme.colors.primary10
            anchors.centerIn: parent
            font : UiTheme.fonts.buttonExtraLarge
            leftPadding: 20
            rightPadding: 20
            topPadding: 12
            bottomPadding: 12
        }
    }

    UiButton {
        id: iBootImageBtn
        anchors.bottom: parent.bottom
        anchors.right: iBootImage.right
        anchors.bottomMargin: 52
        anchors.rightMargin: 12
        pSize: UiTheme.buttons.sizes.extraLarge
        pColor: UiTheme.buttons.colors.accent
        text: qsTranslate("QObject", "Click")
        visible: pBootImageButtonVisible && iAppwin.height > 225
        onClicked: fPromotionClick()
    }

    function fPromotionClick() {
        if(iPromotionInfoText.text) {
            pBootRectVisible = true
            pBootImageButtonVisible = false
        }
        plrBackend.bootPromotionButtonClicked()
    }

    function fSetBootPromotion(imagePath, buttonText, buttonClickMessage) {
        pBootImageButtonVisible = false
        iPromotionInfoText.text = qsTranslate("QObject", buttonClickMessage)
    }

    function fSetDefaultAppSpecificBootBanner(fileName, title, appDetails) {
    }

    function fShowPromotionGrid(tilesJson) {
    }

    function fOnGridTileClicked(index) {
    }
}
""";

    public static QrcStream? FindModernBoot(byte[] data)
    {
        foreach (var s in FindStreams(data))
        {
            var raw = Encoding.Latin1.GetString(s.Raw);
            if (ReBootImage.IsMatch(raw) && ReLoadingId.IsMatch(raw) && raw.Contains("fSetBootPromotion"))
                return s;
        }
        return null;
    }

    private static void CheckInterface(string orig, string next)
    {
        var oldFns = ReFunc.Matches(orig).Select(m => m.Groups[1].Value).ToHashSet();
        var oldProps = ReProp.Matches(orig).Select(m => m.Groups[1].Value).ToHashSet();
        var newFns = ReFunc.Matches(next).Select(m => m.Groups[1].Value).ToHashSet();
        var newProps = ReProp.Matches(next).Select(m => m.Groups[1].Value).ToHashSet();
        var missing = oldFns.Except(newFns).Concat(oldProps.Except(newProps)).OrderBy(x => x).ToList();
        if (missing.Count > 0)
            throw new PatchException(
                "This 5.22+ build has a different boot screen (" + string.Join(", ", missing) + ").\n" +
                "Send this HD-Player.exe so the profile can be updated.");
    }

    public static (byte[] Data, List<string> Notes, int Hits) PatchBootScreenModern(
        byte[] data, string? videoRel, bool ads)
    {
        var output = (byte[])data.Clone();
        var target = FindModernBoot(data)
            ?? throw new PatchException(
                "Boot screen QML (iBootImage / iBootLoadingText) not found in this EXE.\n" +
                "Select a supported HD-Player.exe.");

        var text = Encoding.Latin1.GetString(target.Raw);
        var notes = new List<string>();
        byte[] next;
        int n;
        int nAds;

        if (videoRel != null)
        {
            var template = ModernBootText(videoRel);
            CheckInterface(text, template);
            notes.Add("Live wallpaper: " + videoRel.Replace("/", "\\"));
            nAds = ads ? BootAdFuncs.Length : 0;
            n = 1;
            next = Encoding.UTF8.GetBytes(template.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        }
        else
        {
            var work = text;
            nAds = 0;
            if (ads) work = StripBootAds(work, out nAds);
            var (nLoad, s1) = CountReplace(work, ReLoading, m => m.Groups[1].Value + "text: \"\"");
            n = nLoad;
            next = Encoding.Latin1.GetBytes(s1);
            if (n == 0 && nAds == 0)
                throw new PatchException("The boot screen QML has an unexpected layout (nothing to patch).");
        }

        if (nAds > 0)
            notes.Insert(0, "Boot ads: removed (promotion grid, promo banner + Click button, app banner)");
        if (n > 0) notes.Add("Loading text: removed");

        var trimmed = WriteStream(output, target, next);
        if (trimmed != null) notes.Add("Boot screen QML: " + trimmed);
        return (output, notes, n + nAds);
    }
}
