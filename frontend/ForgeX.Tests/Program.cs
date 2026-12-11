using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ForgeX.Boot;
using ForgeX.Core;
using ForgeX.Core.Patchers;
using ForgeX.Models;
using ForgeX.ViewModels;

namespace ForgeX.Tests;

internal static class Program
{
    private static int s_failed;

    [STAThread]
    private static int Main()
    {
        InstallEnvelopeParsesNumericQtMajor();
        ThemeResultParsesTokens();
        ScanResultAndResourceLabels();
        RpcResultsParse();
        HexParsing();
        ColorNormalization();
        LogLabels();
        BootVersionsAndModes();
        QrcStreamRoundTrip();
        QrcModernBootPatch();
        QrcLegacyBootPatch();
        JpegSlots();
        BootApplyEndToEnd();
        BootCacheClearing();
        ConfFileParsesAndEdits();
        DebloatPlanFlips();
        HostsBlockEdits();
        IntegrityPatchEndToEnd();
        AppearanceCatalogRoundTrip();
        SkinEngineCompileAndValidate();
        DllStartupImportSynthetic();
        DllStartupTransaction();
        CollectionStoreRoundTrip();
        ThemeCatalogIncludesLight();

        Console.WriteLine(s_failed == 0 ? "ALL TESTS PASSED" : $"{s_failed} TEST(S) FAILED");
        return s_failed == 0 ? 0 : 1;
    }

    // Regression: engine emits "qt_major":6 as a JSON number; a string property
    // made STJ throw and detection silently came back empty.
    private static void InstallEnvelopeParsesNumericQtMajor()
    {
        const string json = """
        {"ok":true,"installs":[{"profile":"MSI5","root":"C:\\Program Files\\BlueStacks_msi5",
        "exe":"C:\\Program Files\\BlueStacks_msi5\\HD-Player.exe","conf":"C:\\ProgramData\\x.conf",
        "native_dll":"HD-Opengl-Native.dll","fps_dll":"Qt6QuickTemplates2.dll","qt_major":6,
        "fps_detection":"detected (name scan)"}]}
        """;
        var env = NativeEngine.Parse<InstallEnvelope>(json);
        Check("installs parsed", env != null && env.Installs.Count == 1);
        var i = env!.Installs[0];
        Check("install name", i.Name == "MSI App Player");
        Check("qt label", i.QtLabel == "Qt 6" && i.HasQt);
        Check("exe name", i.ExeName == "HD-Player.exe");
    }

    private static void ThemeResultParsesTokens()
    {
        const string json = """
        {"ok":true,"path":":/UiThemeObject.qml","compressed":true,
         "colors":[{"name":"primary80","value":"#21242C"},{"name":"accentNormal","value":"#EB2C43"}]}
        """;
        var t = NativeEngine.Parse<ThemeReadResult>(json);
        Check("theme parsed", t != null && t.Colors.Count == 2 && t.Compressed);
        Check("theme token", t!.Colors[0].Name == "primary80" && t.Colors[1].Value == "#EB2C43");
    }

    private static void ScanResultAndResourceLabels()
    {
        const string json = """
        {"ok":true,"total":736,"pools":[{"version":91,"files":149},{"version":91,"files":17},{"version":91,"files":570}],
         "files":[{"name":"KmmEditorDontForwardKeys.qml","path":"pool/KmmEditorDontForwardKeys.qml",
         "kind":"Text-code","folder":"pool","size":"6.6 KB","bytes":6736,"slot":1638,"stored":6736,
         "budget":99,"flags":0,"pool":0},
         {"name":"UiThemeObject.qml","path":"UiThemeObject.qml","kind":"Text-code","size":"9.0 KB","bytes":9216,"pool":-1}]}
        """;
        var s = NativeEngine.Parse<ScanResult>(json);
        Check("scan parsed", s != null && s.Total == 736 && s.Pools.Count == 3);
        var f = s!.Files[0];
        Check("location label", f.LocationLabel == "pool/KmmEditorDontForwardKeys.qml");
        Check("resource path", f.ResourcePath == ":/pool/KmmEditorDontForwardKeys.qml");
        Check("pool label", f.PoolLabel == "Pool 1");
        Check("slot label", f.SlotLabel == "1.6 KB");
        Check("editable qml", f.Editable);
        Check("no-folder location", s.Files[1].LocationLabel == "UiThemeObject.qml");
        Check("no pool marker", s.Files[1].PoolLabel == "—");
        Check("size format", ResourceEntry.Format(6736) == "6.6 KB" && ResourceEntry.Format(900) == "900 B");
    }

    private static void RpcResultsParse()
    {
        const string status = """
        {"ok":true,"patched":false,"hasBackup":false,"currentId":"821361671729709086",
         "originalId":"","known":"BlueStacks 5 / MSI App Player","leftovers":[]}
        """;
        var s = NativeEngine.Parse<RpcStatusResult>(status);
        Check("rpc status parsed", s != null && s.CurrentId == "821361671729709086" && !s.Patched);

        const string find = """
        {"ok":true,"current":"821361671729709086","msg":"1 candidate",
         "candidates":[{"id":"821361671729709086","known":"BlueStacks 5","date":"2021-05-01","score":92,"refs":7,"confident":true}]}
        """;
        var f = NativeEngine.Parse<RpcFindResult>(find);
        Check("rpc find parsed", f != null && f.Candidates.Count == 1 && f.Candidates[0].Score == 92);
    }

    private static void HexParsing()
    {
        Check("hex #RRGGBB", ColorStudioViewModel.TryParseHex("#EB2C43", out var c1, out var a1)
            && c1 == Color.FromRgb(0xEB, 0x2C, 0x43) && !a1);
        Check("hex #AARRGGBB", ColorStudioViewModel.TryParseHex("#80C0C0E0", out var c2, out var a2)
            && c2.A == 0x80 && a2);
        Check("hex #RGB", ColorStudioViewModel.TryParseHex("abc", out var c3, out _)
            && c3 == Color.FromRgb(0xAA, 0xBB, 0xCC));
        Check("hex invalid", !ColorStudioViewModel.TryParseHex("not-a-color", out _, out _));
        Check("hex empty", !ColorStudioViewModel.TryParseHex("", out _, out _));
    }

    private static void ColorNormalization()
    {
        Check("normalize lower", ColorStudioViewModel.Normalize8("#eb2c43") == "#FFEB2C43");
        Check("same color", ColorStudioViewModel.SameColor("#EB2C43", "#ffeb2c43"));
        Check("shade lighten", ColorStudioViewModel.Shade("#000000", 0.5) == "#808080");
        Check("shade darken", ColorStudioViewModel.Shade("#FFFFFF", -0.5) == "#808080");
    }

    private static void LogLabels()
    {
        Check("log ok", new LogEntry { Level = LogLevel.Ok }.LevelLabel == "OK");
        Check("log warn", new LogEntry { Level = LogLevel.Warn }.LevelLabel == "WARN");
        Check("log err", new LogEntry { Level = LogLevel.Error }.LevelLabel == "ERR");
        Check("log info", new LogEntry { Level = LogLevel.Info }.LevelLabel == "INFO");
    }

    // ------------------------------------------------------------ boot engine

    private static void BootVersionsAndModes()
    {
        var b521 = WithVersion(new byte[256], 5, 21, 0, 650);
        var b522 = WithVersion(new byte[256], 5, 22, 0, 600);
        var b600 = WithVersion(new byte[256], 6, 0, 0, 0);

        Check("version 5.21 parsed", BootPatcher.VersionFromBytes(b521) == (5, 21, 0, 650));
        Check("version 5.22 parsed", BootPatcher.VersionFromBytes(b522) == (5, 22, 0, 600));
        Check("5.21 legacy", BootPatcher.DetectMode(b521, BootPatcher.VersionFromBytes(b521)) == "legacy");
        Check("5.22 modern", BootPatcher.DetectMode(b522, BootPatcher.VersionFromBytes(b522)) == "modern");
        Check("6.0 modern", BootPatcher.DetectMode(b600, BootPatcher.VersionFromBytes(b600)) == "modern");
        Check("version label", BootPatcher.FormatVersion((5, 21, 0, 650)) == "5.21.0.650");

        var noVersion = Encoding.ASCII.GetBytes("....qv4cdata....");
        Check("qv4cdata fallback legacy", BootPatcher.DetectMode(noVersion, null) == "legacy");
        Check("no-version fallback modern", BootPatcher.DetectMode(new byte[64], null) == "modern");
    }

    private static void QrcStreamRoundTrip()
    {
        var text = Encoding.Latin1.GetBytes(string.Join("\n", Enumerable.Range(0, 40)
            .Select(i => $"    property int pad{i}: {i}")));
        var container = BuildQrcContainer(text, 256);
        var found = BootQrc.FindStreams(container);
        Check("qrc stream found", found.Count == 1 && found[0].Ulen == text.Length);
        Check("qrc raw matches", found.Count == 1 && found[0].Raw.AsSpan().SequenceEqual(text));

        var edited = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(text) + "\n    property bool patched: true");
        var output = (byte[])container.Clone();
        var note = BootQrc.WriteStream(output, found[0], edited);
        var again = BootQrc.FindStreams(output);
        Check("qrc write round-trip", again.Count == 1 && again[0].Raw.AsSpan().SequenceEqual(edited));
        Check("qrc write kept size", output.Length == container.Length);
        Check("qrc same-size write note", note == null || note.Length > 0);
    }

    private static void QrcModernBootPatch()
    {
        var template = Encoding.Latin1.GetBytes(BootQrc.ModernBootText(""));
        var exe = BuildModernExe(template, NoiseJpeg(640, 360));
        Check("modern boot stream found", BootQrc.FindModernBoot(exe) != null);

        var (output, notes, hits) = BootQrc.PatchBootScreenModern(exe, "assets/boot.mp4", ads: true);
        var patched = BootQrc.FindModernBoot(output);
        var qml = patched == null ? "" : Encoding.Latin1.GetString(patched.Raw);
        Check("modern patched size", output.Length == exe.Length);
        Check("modern video wired", qml.Contains("assets/boot.mp4"));
        Check("modern ads kept empty", qml.Contains("function fShowPromotionGrid(tilesJson) {") &&
            qml.Contains("function fSetDefaultAppSpecificBootBanner(fileName, title, appDetails) {"));
        Check("modern notes", notes.Any(n => n.StartsWith("Live wallpaper")) &&
            notes.Any(n => n.StartsWith("Boot ads: removed")) && hits > 0);
    }

    private static void QrcLegacyBootPatch()
    {
        const string qml = """
import QtQuick 2.15
Item {
    Image {
        id: iBootImage
        visible: uiBackend.oem === "msi5" ? false : true
        onStatusChanged: {}
    }
    Item {
        id: iPromotionControl
    }
    Rectangle {
        id: iBootGlow
        visible: uiBackend.oem === "msi5" ? true : false
        anchors.fill: iBootProgressRect
    }
    Rectangle {
        id: iBootSolid
        color: uiBackend.oem === "msi5" ? UiTheme.colors.primary80 : "#000000"
    }
    Rectangle {
        id: iBootOverlay
        color: UiTheme.colors.overlayPrimary
    }
    Text {
        id: iBootLoadingText
        text: qsTranslate( "QObject", "Loading..." )
    }
    function fShowPromotionGrid(tiles) {
    }
    function fSetBootPromotion(imagePath, buttonText, buttonClickMessage) {
    }
    function fSetDefaultAppSpecificBootBanner(fileName, title, appDetails) {
    }
}
""";
        var bytes = Encoding.Latin1.GetBytes("/* " + new string('x', 4000) + " */\n" + qml);
        var exe = BuildQrcContainer(bytes, 2000);

        var (output, notes, hits) = BootQrc.PatchBootScreenLegacy(exe, "assets/boot.mp4", ads: true);
        var found = BootQrc.FindStreams(output);
        var patched = found.Count == 1 ? Encoding.Latin1.GetString(found[0].Raw) : "";
        Check("legacy patched size", output.Length == exe.Length);
        Check("legacy overlay transparent",
            patched.Contains("color: UiTheme.colors.transparent") && !patched.Contains("overlayPrimary"));
        Check("legacy glow hidden", patched.Contains("visible: false"));
        Check("legacy solid removed", patched.Contains("color: \"transparent\""));
        Check("legacy image visible", patched.Contains("visible: true"));
        Check("legacy loading cleared", patched.Contains("text: \"\""));
        Check("legacy ads stripped", patched.Contains("fShowPromotionGrid(tiles) { return;"));
        Check("legacy video host", patched.Contains("iBootVideoHost") && patched.Contains("assets/boot.mp4"));
        Check("legacy notes", notes.Count >= 5 && hits >= 9);
    }

    private static void JpegSlots()
    {
        var jpg = NoiseJpeg(640, 360);
        Check("noise jpeg is large", jpg.Length > 15000);
        var data = new byte[100 + jpg.Length];
        Buffer.BlockCopy(jpg, 0, data, 100, jpg.Length);

        var slots = BootJpeg.FindBootJpegs(data);
        Check("jpeg slot found", slots.Count == 1 && slots[0].Width == 640 && slots[0].Height == 360);

        var user = GradientImage(800, 450);
        var refit = BootJpeg.MakeBootJpeg(user, 640, 360, slots[0].Size);
        Check("refit slot size", refit.Length == slots[0].Size);
        Check("refit is jpeg", refit[0] == 0xFF && refit[1] == 0xD8);
        var dims = BootJpeg.JpegDimensions(refit, 0, refit.Length);
        Check("refit dims", dims == (640, 360));

        var copy = (byte[])data.Clone();
        BootJpeg.ReplaceWallpaper(copy, user, slots);
        var pinned = BootJpeg.JpegDimensions(copy, slots[0].Start, slots[0].End);
        Check("replaced slot parses", pinned == (640, 360) && copy.Length == data.Length);
    }

    private static void BootApplyEndToEnd()
    {
        if (BootPatcher.IsPlayerRunning())
        {
            Console.WriteLine("SKIP  boot apply end-to-end (HD-Player.exe is running)");
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "forgex-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var original = BuildModernExe(Encoding.Latin1.GetBytes(BootQrc.ModernBootText("")), NoiseJpeg(640, 360));
            var exe = Path.Combine(dir, "HD-Player.exe");
            File.WriteAllBytes(exe, original);

            var image = Path.Combine(dir, "wall.png");
            using (var fs = File.Create(image))
            {
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(GradientImage(800, 450)));
                enc.Save(fs);
            }
            var video = Path.Combine(dir, "clip.mp4");
            File.WriteAllBytes(video, new byte[] { 0, 0, 0, 24, 0x66, 0x74, 0x79, 0x70 });

            var logs = new List<string>();
            void Log(string text, string level) => logs.Add(level + ": " + text);

            var outcome = BootPatcher.ApplyPatch(exe, image, video, Log, cache: null, ads: true);
            var patched = File.ReadAllBytes(exe);
            Check("apply modern", outcome.Mode == "modern" && outcome.Slots == 1);
            Check("apply same size", patched.Length == original.Length);
            Check("apply backup created", File.Exists(exe + ".bak") &&
                File.ReadAllBytes(exe + ".bak").AsSpan().SequenceEqual(original));
            Check("apply patchinfo", File.Exists(exe + ".patchinfo") &&
                File.ReadAllText(exe + ".patchinfo").Contains(Sha(patched)));
            Check("apply video asset", File.Exists(Path.Combine(dir, "assets", "boot.mp4")));
            Check("apply log", logs.Any(l => l.Contains("Patched occurrences")) && logs.Any(l => l.StartsWith("ok")));

            var second = BootPatcher.ApplyPatch(exe, image, null, Log, cache: null, ads: true);
            Check("apply from .bak again", second.Mode == "modern" &&
                File.ReadAllBytes(exe + ".bak").AsSpan().SequenceEqual(original) &&
                File.ReadAllBytes(exe).Length == original.Length);

            BootPatcher.RestoreOriginal(exe, Log);
            Check("restore original", File.ReadAllBytes(exe).AsSpan().SequenceEqual(original));
            Check("restore removes patchinfo", !File.Exists(exe + ".patchinfo"));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void BootCacheClearing()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "forgex-cache-" + Guid.NewGuid().ToString("N"));
        try
        {
            var folder = Path.Combine(baseDir, "HD-Player");
            Directory.CreateDirectory(Path.Combine(folder, "sub"));
            File.WriteAllText(Path.Combine(folder, "cache.bin"), "x");
            File.WriteAllText(Path.Combine(folder, "sub", "y.bin"), "y");

            var logs = new List<(string Text, string Level)>();
            BootPatcher.ClearCacheAt(baseDir, "HD-Player", (t, l) => logs.Add((t, l)));
            Check("cache removed", !Directory.Exists(folder));
            Check("cache log", logs.Any(l => l.Level == "ok" && l.Text.Contains("Deleted cache folder")));

            var missing = new List<(string Text, string Level)>();
            BootPatcher.ClearCacheAt(baseDir, "HD-Player", (t, l) => missing.Add((t, l)));
            Check("cache missing is dim", missing.Count == 1 && missing[0].Level == "dim");
        }
        finally
        {
            try { Directory.Delete(baseDir, recursive: true); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // ------------------------------------------------------------ debloat + integrity

    private static byte[] SampleConf()
    {
        const string text =
            "\uFEFF" +
            "bst.enable_programmatic_ads=1\r\n" +
            "bst.feature.usage_stats=\"true\"\r\n" +
            "# a comment stays\r\n" +
            "bst.instance.Pie64.enable_notifications=1\r\n" +
            "bst.instance.Pie64.max_fps=60\r\n" +
            "bst.instance.Pie64.enable_high_fps=0\r\n" +
            "bst.instance.Pie64.enable_vsync=1\r\n" +
            "bst.enable_adb_access=0\r\n" +
            "unrelated.key=keep-me \r\n";
        return Encoding.UTF8.GetBytes(text);
    }

    private static void ConfFileParsesAndEdits()
    {
        var bytes = SampleConf();
        var conf = ConfFile.Parse(bytes);
        Check("conf valid", conf.IsValid);
        Check("conf value", conf.Value("bst.enable_programmatic_ads") == "1");
        Check("conf quoted value", conf.Value("bst.feature.usage_stats") == "true" && conf.IsQuoted("bst.feature.usage_stats"));
        Check("conf comment skipped", !conf.Contains("# a comment stays"));
        Check("conf instances", conf.Instances().Count == 1 && conf.Instances()[0] == "Pie64");

        var ok = conf.ApplyEdits(new Dictionary<string, string>
        {
            ["bst.enable_programmatic_ads"] = "0",
            ["bst.feature.usage_stats"] = "false"
        }, out var after, out var error);
        Check("conf edit ok", ok && error.Length == 0);
        Check("conf edit size delta", after.Length == bytes.Length + 1);
        var text = Encoding.UTF8.GetString(after);
        Check("conf edit value", text.Contains("bst.enable_programmatic_ads=0\r\n"));
        Check("conf edit keeps quotes", text.Contains("bst.feature.usage_stats=\"false\"\r\n"));
        Check("conf edit keeps comment", text.Contains("# a comment stays\r\n"));
        Check("conf edit keeps unrelated", text.Contains("unrelated.key=keep-me \r\n"));

        Check("conf missing key refused",
            !conf.ApplyEdits(new Dictionary<string, string> { ["not.declared"] = "1" }, out _, out var miss) &&
            miss.Contains("not.declared"));

        var bad = ConfFile.Parse(Encoding.UTF8.GetBytes("a=1\na=2\n"));
        Check("conf duplicate refused", !bad.IsValid && bad.Error.Contains("Duplicate"));
        var unterminated = ConfFile.Parse(Encoding.UTF8.GetBytes("a=\"1\n"));
        Check("conf unterminated refused", !unterminated.IsValid);
    }

    private static void DebloatPlanFlips()
    {
        var conf = ConfFile.Parse(SampleConf());
        Check("plan instance declared", conf.Instances().Contains("Pie64"));

        var plan = global::ForgeX.Core.Patchers.Debloat.PlanFor(SampleConf(),
            new global::ForgeX.Core.Patchers.Debloat.Request(
                new List<string> { "ads", "telemetry", "quiet", "highfps", "adb" }, "Pie64"));
        Check("plan ok", plan.Ok);
        string? After(string key) => plan.Changes.FirstOrDefault(c => c.Key == key)?.After;
        Check("plan ads flag", After("bst.enable_programmatic_ads") == "0");
        Check("plan usage quoted flip", After("bst.feature.usage_stats") == "false");
        Check("plan quiet", After("bst.instance.Pie64.enable_notifications") == "0");
        Check("plan highfps enable", After("bst.instance.Pie64.enable_high_fps") == "1");
        Check("plan highfps ceiling", After("bst.instance.Pie64.max_fps") == "240");
        Check("plan vsync off", After("bst.instance.Pie64.enable_vsync") == "0");
        Check("plan adb on", After("bst.enable_adb_access") == "1");
        Check("plan adb remote off", After("bst.enable_adb_remote_access") == null ||
            After("bst.enable_adb_remote_access") == "0");
        Check("plan missing keys skipped", plan.Skipped.Any(s => s.Contains("not declared")));

        var none = global::ForgeX.Core.Patchers.Debloat.PlanFor(SampleConf(),
            new global::ForgeX.Core.Patchers.Debloat.Request(new List<string> { "cloud" }, ""));
        Check("plan cloud lands", none.Ok && none.Notes.Count > 0);
        Check("plan no changes for undeclared cloud", none.Changes.Count == 0);
    }

    private static void HostsBlockEdits()
    {
        var hosts = Encoding.ASCII.GetBytes("# stock hosts\r\n127.0.0.1 localhost\r\n");
        Check("hosts install", global::ForgeX.Core.Patchers.Debloat.HostsEdits(hosts, true, out var added, out var e1));
        var text = Encoding.ASCII.GetString(added);
        Check("hosts markers", text.Contains("# BEGIN BSI CUSTOMIZER DEBLOAT") &&
            text.Contains("# END BSI CUSTOMIZER DEBLOAT"));
        Check("hosts domains", text.Contains("0.0.0.0 ads.bluestacks.com") &&
            text.Contains("0.0.0.0 adsdk.bluestacks.com"));
        Check("hosts keeps stock", text.StartsWith("# stock hosts\r\n127.0.0.1 localhost\r\n"));

        Check("hosts reinstall", global::ForgeX.Core.Patchers.Debloat.HostsEdits(added, true, out var again, out _));
        Check("hosts install idempotent", again.AsSpan().SequenceEqual(added));

        Check("hosts remove", global::ForgeX.Core.Patchers.Debloat.HostsEdits(added, false, out var removed, out _));
        Check("hosts remove exact", removed.AsSpan().SequenceEqual(hosts));

        var broken = Encoding.ASCII.GetBytes("# BEGIN BSI CUSTOMIZER DEBLOAT\r\n");
        Check("hosts half block refused",
            !global::ForgeX.Core.Patchers.Debloat.HostsEdits(broken, true, out _, out var e2) && e2.Length > 0);
    }

    private static void IntegrityPatchEndToEnd()
    {
        if (BootPatcher.IsPlayerRunning())
        {
            Console.WriteLine("SKIP  integrity patch end-to-end (HD-Player.exe is running)");
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "forgex-integrity-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var exe = Path.Combine(dir, "HD-Player.exe");
            var original = BuildIntegrityExe();
            File.WriteAllBytes(exe, original);

            var analysis = global::ForgeX.Core.Patchers.IntegrityPatcher.Analyze(exe);
            Check("integrity clean", analysis.Ok && analysis.State == "clean");
            Check("integrity site", analysis.Site > 0);
            Check("integrity anchor method", analysis.How.Contains("string"));

            var dry = global::ForgeX.Core.Patchers.IntegrityPatcher.Patch(exe, dryRun: true);
            Check("integrity dry run", dry.Ok && File.ReadAllBytes(exe).AsSpan().SequenceEqual(original));

            var patched = global::ForgeX.Core.Patchers.IntegrityPatcher.Patch(exe, dryRun: false);
            var bytes = File.ReadAllBytes(exe);
            Check("integrity patched", patched.Ok);
            Check("integrity same size", bytes.Length == original.Length);
            Check("integrity two nops", bytes[analysis.Site + 2] == 0x90 && bytes[analysis.Site + 3] == 0x90);
            int diffs = 0;
            for (int i = 0; i < bytes.Length; i++)
                if (bytes[i] != original[i]) diffs++;
            Check("integrity only two bytes changed", diffs == 2);
            Check("integrity backup kept", File.Exists(exe + ".bak") &&
                File.ReadAllBytes(exe + ".bak").AsSpan().SequenceEqual(original));
            Check("integrity re-analyze patched",
                global::ForgeX.Core.Patchers.IntegrityPatcher.Analyze(exe).State == "patched");

            var restored = global::ForgeX.Core.Patchers.IntegrityPatcher.Restore(exe);
            Check("integrity restore", restored.Ok && File.ReadAllBytes(exe).AsSpan().SequenceEqual(original));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // ------------------------------------------------------- appearance catalog

    private static void AppearanceCatalogRoundTrip()
    {
        const string theme = """
        import QtQuick 2.15
        QtObject {
            id: root
            property QtObject fonts: QtObject {
                property font title: Qt.font({ "pixelSize": 18, "family": "Inter" })
            }
            property QtObject buttons: QtObject {
                property QtObject sizes: QtObject {
                    property QtObject primary: QtObject {
                        property int height: 32
                        property int radius: 8
                        property int horizontalPadding: 12
                    }
                }
            }
            property QtObject sliders: QtObject {
                property QtObject sizes: QtObject {
                    property QtObject standard: QtObject {
                        property int handleWidth: 16
                    }
                }
            }
        }
        """;
        var scan = AppearanceCatalog.Scan(theme, ":/UiThemeObject.qml");
        Check("appearance scan ok", scan.Ok && scan.Ambiguous.Count == 0);
        Check("appearance token count", scan.Tokens.Count == 5);
        Check("appearance font token",
            scan.Tokens.Any(t => t.Path == "root.fonts.title.pixelSize" && t.Value == 18));
        Check("appearance button radius rule", scan.Tokens.Any(t =>
            t.Path == "root.buttons.sizes.primary.radius" && t.Minimum == 0 && t.Maximum == 32));

        var rewritten = AppearanceCatalog.Apply(theme, ":/UiThemeObject.qml",
            new[] { ("root.buttons.sizes.primary.radius", 14), ("root.fonts.title.pixelSize", 20) }, out _);
        Check("appearance apply ok", rewritten != null);
        var after = rewritten == null ? null : AppearanceCatalog.Scan(rewritten, ":/UiThemeObject.qml");
        Check("appearance readback", after is { Ok: true } &&
            after.Tokens.Any(t => t.Path == "root.fonts.title.pixelSize" && t.Value == 20) &&
            after.Tokens.Any(t => t.Path == "root.buttons.sizes.primary.radius" && t.Value == 14));
        Check("appearance range refused", AppearanceCatalog.Apply(theme, "UiThemeObject.qml",
            new[] { ("root.buttons.sizes.primary.radius", 33) }, out _) == null);
        Check("appearance unknown refused", AppearanceCatalog.Apply(theme, "UiThemeObject.qml",
            new[] { ("root.nope", 1) }, out _) == null);

        const string plr = """
        import QtQuick 2.15
        ApplicationWindow {
            id: root
            property int pSidebarWidth: 298
            property int pBorderWidth: 2
            text: "pSidebarWidth: 9999"
        }
        """;
        var pscan = AppearanceCatalog.Scan(plr, ":/plr.qml");
        Check("appearance plr scan", pscan.Ok && pscan.Tokens.Count == 2 &&
            pscan.Tokens.Any(t => t.Path == "root.pSidebarWidth" && t.Value == 298));
        var plrText = AppearanceCatalog.Apply(plr, ":/plr.qml",
            new[] { ("root.pSidebarWidth", 320) }, out _);
        Check("appearance plr apply", plrText != null && plrText.Contains("pSidebarWidth: 320") &&
            plrText.Contains("pSidebarWidth: 9999"));
    }

    // ----------------------------------------------------------- skin compiler

    private static void SkinEngineCompileAndValidate()
    {
        var profile = new SkinProfile
        {
            Name = "Test pack", Base = "carbon", Accent = "#d8faec", Surface = "#101012",
            Radius = 10, Height = 36, Padding = 14, Motion = "fade", Duration = 240, IconStyle = "line",
        };
        Check("skin validate", SkinEngine.Validate(profile).Ok);
        var badRadius = profile.Clone();
        badRadius.Radius = 64;
        Check("skin bad radius refused", !SkinEngine.Validate(badRadius).Ok);
        var badColor = profile.Clone();
        badColor.Accent = "red";
        Check("skin bad color refused", !SkinEngine.Validate(badColor).Ok);

        const string uiButton = """
        import QtQuick 2.15
        Button {
            id: iControl
            property bool pSubText: false
            property bool pExtraWidthAvailable: false
            property Item gradientBorderComp: null
            background: Rectangle {
                radius: iControl.pSize.radius
                color: iControl.pColorState.background
            }
            contentItem: Item {
                Rectangle {
                    radius: iControl.pSize.radius
                    color: iControl.pColorState.background
                }
                Rectangle { radius: iControl.pSize.radius }
            }
        }
        """;
        var compiled = SkinEngine.Compile("UiButton.qml", uiButton, profile, out _);
        Check("skin compile", compiled != null);
        Check("skin compiled markers", compiled != null && compiled.Contains(SkinEngine.Begin) &&
            compiled.Contains("bsiSkinRadius: 10") && compiled.Contains("radius: bsiSkinRadius") &&
            compiled.Contains("Behavior on color"));
        var tampered = uiButton.Replace("radius: iControl.pSize.radius", "radius: 4");
        Check("skin shape mismatch refused", SkinEngine.Compile("UiButton.qml", tampered, profile, out _) == null);
        Check("skin icon svg", SkinEngine.Icon("home", "line", "#ffffff").StartsWith("<svg"));
        Check("skin icon unknown", SkinEngine.Icon("nope", "line", "#ffffff").Length == 0);
        Check("skin glyph map", SkinEngine.GlyphFor("SidebarHome_hover.svg") == "home");

        var goodSvg = Convert.ToBase64String(Encoding.UTF8.GetBytes("<svg><rect width='4' height='4'/></svg>"));
        var scriptSvg = Convert.ToBase64String(Encoding.UTF8.GetBytes("<svg><script>alert(1)</script></svg>"));
        var withSvg = profile.Clone();
        withSvg.Icons.Add(new SkinIcon { Path = ":/icons/a.svg", Svg = goodSvg });
        Check("skin stored svg valid", SkinEngine.Validate(withSvg).Ok);
        var withScript = profile.Clone();
        withScript.Icons.Add(new SkinIcon { Path = ":/icons/a.svg", Svg = scriptSvg });
        Check("skin script svg refused", !SkinEngine.Validate(withScript).Ok);
    }

    // -------------------------------------------------------------- DLL startup

    private static void DllStartupImportSynthetic()
    {
        var exe = SyntheticImage(dll: false);
        var dll = SyntheticImage(dll: true);
        var plan = DllStartupImport.Prepare(exe, dll, "zlag.dll", "zlag_init");
        Check("dll import plan ok", plan.Ok && !plan.AlreadyApplied && plan.Output != null);
        Check("dll import counts", plan.ImportsBefore == 0 && plan.ImportsAfter == 1);
        var again = DllStartupImport.Prepare(plan.Output!, dll, "zlag.dll", "zlag_init");
        Check("dll already applied", again.Ok && again.AlreadyApplied &&
            again.Output!.AsSpan().SequenceEqual(plan.Output!));
        Check("dll missing export refused",
            !DllStartupImport.Prepare(exe, dll, "zlag.dll", "other_init").Ok);
        Check("dll invalid name refused", !DllStartupImport.ValidName("../zlag.dll"));
        Check("dll valid name", DllStartupImport.ValidName("zlag.dll"));
    }

    private static void DllStartupTransaction()
    {
        var dir = Path.Combine(Path.GetTempPath(), "forgex-dll-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var exePath = Path.Combine(dir, "HD-Player.exe");
            var exe = SyntheticImage(dll: false);
            File.WriteAllBytes(exePath, exe);
            File.WriteAllBytes(Path.Combine(dir, "zlag.dll"), SyntheticImage(dll: true));

            var inspect = DllStartupPatcher.Inspect(exePath, "zlag.dll");
            Check("dll inspect ready", inspect.Ok && inspect.CanApply && !inspect.HasJournal &&
                inspect.ImportsBefore == 0 && inspect.ImportsAfter == 1);
            Check("dll apply needs ack", !DllStartupPatcher.Apply(exePath, "zlag.dll",
                inspect.ExeSha256!, inspect.DllSha256!, false).Ok);
            var applied = DllStartupPatcher.Apply(exePath, "zlag.dll",
                inspect.ExeSha256!, inspect.DllSha256!, true);
            Check("dll apply committed", applied.Ok && applied.Changed);
            Check("dll journal and backup", File.Exists(exePath + ".bsi-startup-dll.json") &&
                applied.Backup != null && File.Exists(applied.Backup));
            Check("dll patched output hash", Sha(File.ReadAllBytes(exePath)) == inspect.OutputSha256);

            var second = DllStartupPatcher.Inspect(exePath, "zlag.dll");
            Check("dll inspect applied", second.Ok && second.AlreadyApplied && second.CanRestore &&
                second.RecordState == "applied");

            var restored = DllStartupPatcher.Restore(exePath);
            Check("dll restore", restored.Ok && restored.Changed && restored.JournalArchived);
            Check("dll restore bytes", File.ReadAllBytes(exePath).AsSpan().SequenceEqual(exe));
            Check("dll journal archived", !File.Exists(exePath + ".bsi-startup-dll.json") &&
                restored.Backup != null && File.Exists(restored.Backup + ".json"));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static byte[] SyntheticImage(bool dll)
    {
        var data = new byte[dll ? 0x600 : 0x400];
        data[0] = (byte)'M';
        data[1] = (byte)'Z';
        Write32(data, 0x3C, 0x80);
        data[0x80] = (byte)'P';
        data[0x81] = (byte)'E';
        const int coff = 0x84, opt = 0x98;
        Write16(data, coff, 0x8664);
        Write16(data, coff + 2, dll ? 2 : 1);
        Write16(data, coff + 16, 0xF0);
        Write16(data, coff + 18, dll ? 0x2002 : 0x0002);
        Write16(data, opt, 0x20B);
        Write32(data, opt + 16, dll ? 0 : 0x1010);
        Write32(data, opt + 32, 0x1000);
        Write32(data, opt + 36, 0x200);
        Write32(data, opt + 56, dll ? 0x3000 : 0x2000);
        Write32(data, opt + 60, 0x200);
        Write32(data, opt + 108, 16);
        const int table = opt + 0xF0;
        WriteSection(data, table, ".text", 0x1000, 0x200, 0x200, 0x200, 0x60000020);
        if (dll)
        {
            WriteSection(data, table + 40, ".edata", 0x2000, 0x200, 0x400, 0x200, 0x40000040);
            Write32(data, opt + 112, 0x2000);
            Write32(data, opt + 116, 0x100);
            const int dir = 0x400;
            Write32(data, dir + 16, 1);
            Write32(data, dir + 20, 1);
            Write32(data, dir + 24, 1);
            Write32(data, dir + 28, 0x2040);
            Write32(data, dir + 32, 0x2044);
            Write32(data, dir + 36, 0x2048);
            Write32(data, 0x440, 0x1010);
            Write32(data, 0x444, 0x2050);
            Write16(data, 0x448, 0);
            Encoding.ASCII.GetBytes("zlag_init\0").CopyTo(data, 0x450);
        }
        return data;
    }

    private static void WriteSection(byte[] b, int at, string name, int va, int vs, int raw, int size,
        int chars)
    {
        Encoding.ASCII.GetBytes(name).CopyTo(b, at);
        Write32(b, at + 8, vs);
        Write32(b, at + 12, va);
        Write32(b, at + 16, size);
        Write32(b, at + 20, raw);
        Write32(b, at + 36, chars);
    }

    private static void Write16(byte[] b, int at, int value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(at), (ushort)value);

    private static void Write32(byte[] b, int at, int value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), (uint)value);

    // ------------------------------------------------------------ skin library

    private static void CollectionStoreRoundTrip()
    {
        var root = Path.Combine(Path.GetTempPath(), "forgex-skins-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new CollectionStore(root);
            var builtIns = store.List();
            Check("collection built-ins", builtIns.Count == 6 && builtIns.All(s => s.BuiltIn));

            var profile = new SkinProfile
            {
                Name = "Text Test Skin", Base = "nord", Accent = "#a9c3de", Surface = "#121820",
                Radius = 10, Height = 38, Padding = 20, Motion = "fade", Duration = 240, IconStyle = "line",
            };
            Check("collection save", store.Save(profile, out _));
            var listed = store.List();
            Check("collection saved listed", listed.Count == 7 &&
                listed.Any(s => !s.BuiltIn && s.Name == profile.Name));
            var skin = listed.First(s => !s.BuiltIn);
            var loaded = store.Load(skin, out _);
            Check("collection load", loaded != null && loaded.Name == profile.Name && loaded.Radius == 10);
            var exportPath = Path.Combine(root, "export.json");
            Check("collection export", store.Export(skin, exportPath, out _) == exportPath &&
                File.Exists(exportPath));
            Check("collection bad import", store.Import("{ not json", out _) == null);
            Check("collection delete", store.Delete(skin, out _) && !File.Exists(skin.Path));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void ThemeCatalogIncludesLight()
    {
        Check("theme count", ThemeService.Themes.Count == 7);
        Check("theme paper present", ThemeService.Themes.Any(t => t.Key == "paper" && t.Name == "Paper Light"));
        Check("theme paper name", ThemeService.NameOf("paper") == "Paper Light");
        Check("theme fallback name", ThemeService.NameOf("missing") == "Rose Noir");
    }

    private static byte[] BuildIntegrityExe()
    {
        var data = new byte[0x1000];
        data[0] = (byte)'M';
        data[1] = (byte)'Z';
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x3C), 0x40);
        data[0x40] = (byte)'P';
        data[0x41] = (byte)'E';
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x44), 0x8664);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x46), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x54), 0xF0);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x58), 0x20B);

        void Section(int header, string name, uint va, uint vsize, uint rawPtr, uint rawSize, uint chars)
        {
            Encoding.ASCII.GetBytes(name).CopyTo(data, header);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(header + 8), vsize);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(header + 12), va);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(header + 16), rawSize);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(header + 20), rawPtr);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(header + 36), chars);
        }

        const int textHeader = 0x58 + 0xF0;
        Section(textHeader, ".rdata", 0x1000, 0x100, 0x400, 0x200, 0x40000040);
        Section(textHeader + 40, ".text", 0x2000, 0x200, 0x600, 0x200, 0x60000020);

        Encoding.ASCII.GetBytes("Verified the disk integrity!\0").CopyTo(data, 0x400);

        data[0x600] = 0xE8;
        data[0x605] = 0x84;
        data[0x606] = 0xC0;
        data[0x607] = 0x74;
        data[0x608] = 0x10;

        // lea rax, [rip+anchor] at 0x610 targets .rdata RVA 0x1000.
        const int lea = 0x610;
        data[lea] = 0x48;
        data[lea + 1] = 0x8D;
        data[lea + 2] = 0x05;
        int target = 0x1000;
        int nextRipRva = 0x2000 + (lea + 7 - 0x600);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(lea + 3), target - nextRipRva);
        return data;
    }

    // ------------------------------------------------------------ boot helpers

    private static byte[] WithVersion(byte[] data, int major, int minor, int build, int rev)
    {
        byte[] sig = { 0xBD, 0x04, 0xEF, 0xFE, 0x00, 0x00, 0x01, 0x00 };
        Buffer.BlockCopy(sig, 0, data, 32, sig.Length);
        uint ms = (uint)((major << 16) | minor);
        uint ls = (uint)((build << 16) | rev);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(40, 4), ms);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(44, 4), ls);
        return data;
    }

    private static byte[] BuildQrcContainer(byte[] payload, int padding)
    {
        var z = BootQrc.CompressBest(payload);
        int slot = z.Length + padding;
        var data = new byte[8 + slot];
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(0, 4), (uint)(slot + 4));
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(4, 4), (uint)payload.Length);
        Buffer.BlockCopy(z, 0, data, 8, z.Length);
        return data;
    }

    private static byte[] BuildModernExe(byte[] bootQml, byte[] bootJpeg)
    {
        var qrc = BuildQrcContainer(bootQml, 1024);
        var data = new byte[512 + qrc.Length + bootJpeg.Length];
        Encoding.ASCII.GetBytes("MZ-forge-synthetic-exe").CopyTo(data, 0);
        WithVersion(data, 5, 22, 0, 600);
        Buffer.BlockCopy(qrc, 0, data, 512, qrc.Length);
        Buffer.BlockCopy(bootJpeg, 0, data, 512 + qrc.Length, bootJpeg.Length);
        return data;
    }

    private static byte[] NoiseJpeg(int w, int h)
    {
        var bmp = NoiseImage(w, h, seed: 7);
        return BootJpeg.EncodeJpeg(bmp, 92);
    }

    private static BitmapSource NoiseImage(int w, int h, int seed)
    {
        int stride = w * 4;
        var px = new byte[stride * h];
        var rnd = new Random(seed);
        rnd.NextBytes(px);
        for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
        bmp.Freeze();
        return bmp;
    }

    private static BitmapSource GradientImage(int w, int h)
    {
        int stride = w * 4;
        var px = new byte[stride * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * stride + x * 4;
            px[i] = (byte)(x * 255 / Math.Max(1, w - 1));
            px[i + 1] = (byte)(y * 255 / Math.Max(1, h - 1));
            px[i + 2] = 128;
            px[i + 3] = 255;
        }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
        bmp.Freeze();
        return bmp;
    }

    private static string Sha(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static void Check(string name, bool ok)
    {
        if (ok) { Console.WriteLine($"PASS  {name}"); return; }
        s_failed++;
        Console.WriteLine($"FAIL  {name}");
    }
}
