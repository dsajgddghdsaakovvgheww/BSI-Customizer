using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using ForgeX.Core;

namespace ForgeX.Boot;

public sealed class BootProfile
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string Short { get; init; }
    public required string[] Dirs { get; init; }
    public string? Cache { get; init; }
    public bool Ads { get; init; }
}

public sealed record BootPatchOutcome(string Mode, int Slots, List<string> Notes);

// The real boot-wallpaper backend: original source (.bak), same-size exe edit, atomic write,
// video copy, cache clearing. Port of the Python patcher's apply pipeline (no anti-tamper code).
public static class BootPatcher
{
    public static readonly BootProfile Msi = new()
    {
        Key = "msi",
        Name = "MSI App Player",
        Short = "MSI",
        Dirs = new[] { "BlueStacks_msi5" },
        Cache = "HD-Player_msi5",
        Ads = false
    };

    public static readonly BootProfile Nxt = new()
    {
        Key = "nxt",
        Name = "BlueStacks",
        Short = "BlueStacks",
        Dirs = new[] { "BlueStacks_nxt", "BlueStacks_nxt_cn" },
        Cache = "HD-Player",
        Ads = true
    };

    public static readonly IReadOnlyList<BootProfile> ProfileOrder = new[] { Msi, Nxt };

    public static BootProfile? Profile(string key) =>
        ProfileOrder.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));

    public static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".m4v", ".mov", ".mkv", ".avi", ".wmv", ".webm" };

    public static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".tif", ".tiff" };

    public static IEnumerable<string> ProgramFilesCandidates(BootProfile profile)
    {
        var roots = new List<string>();
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrEmpty(pf)) roots.Add(pf);
        if (!string.IsNullOrEmpty(pf86)) roots.Add(pf86);
        foreach (var dir in profile.Dirs)
            foreach (var root in roots)
                yield return Path.Combine(root, dir, "HD-Player.exe");
    }

    public static bool IsPlayerRunning() => NativeMethods.IsProcessRunning("HD-Player");

    // ------------------------------------------------------------- versions

    private static readonly byte[] VsFfi = { 0xBD, 0x04, 0xEF, 0xFE, 0x00, 0x00, 0x01, 0x00 };
    private const int ModernMajor = 5, ModernMinor = 22;

    public static (int Major, int Minor, int Build, int Rev)? VersionFromBytes(byte[] data)
    {
        int from = 0;
        while (true)
        {
            int m = IndexOf(data, VsFfi, from);
            if (m < 0) break;
            from = m + 1;
            if (m + 16 > data.Length) break;
            uint ms = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(m + 8, 4));
            uint ls = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(m + 12, 4));
            var v = ((int)(ms >> 16), (int)(ms & 0xFFFF), (int)(ls >> 16), (int)(ls & 0xFFFF));
            if (v.Item1 is >= 1 and <= 99) return v;
        }
        return null;
    }

    public static (int Major, int Minor, int Build, int Rev)? ReadExeVersion(string path)
    {
        try { return VersionFromBytes(File.ReadAllBytes(path)); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public static string DetectMode(byte[] data, (int Major, int Minor, int Build, int Rev)? version)
    {
        if (version is { } v)
            return v.Major > ModernMajor || (v.Major == ModernMajor && v.Minor >= ModernMinor)
                ? "modern" : "legacy";
        return IndexOf(data, "qv4cdata"u8.ToArray(), 0) >= 0 ? "legacy" : "modern";
    }

    public static string FormatVersion((int Major, int Minor, int Build, int Rev)? v) =>
        v is { } x ? $"{x.Major}.{x.Minor}.{x.Build}.{x.Rev}" : "unknown";

    private static int IndexOf(byte[] haystack, byte[] needle, int from)
    {
        int end = haystack.Length - needle.Length;
        for (int i = Math.Max(0, from); i <= end; i++)
        {
            int k = 0;
            while (k < needle.Length && haystack[i + k] == needle[k]) k++;
            if (k == needle.Length) return i;
        }
        return -1;
    }

    // --------------------------------------------------------------- backup

    public sealed class PatchInfo
    {
        [JsonPropertyName("patched_sha")] public string PatchedSha { get; set; } = "";
    }

    private static string InfoPath(string exe) => exe + ".patchinfo";

    private static PatchInfo? ReadInfo(string exe)
    {
        try { return JsonSerializer.Deserialize<PatchInfo>(File.ReadAllText(InfoPath(exe))); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static string Sha(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static (byte[] Source, string Backup) PrepareSource(string exe)
    {
        var backup = exe + ".bak";
        var current = File.ReadAllBytes(exe);
        if (File.Exists(backup))
        {
            var info = ReadInfo(exe);
            if (info != null && info.PatchedSha == Sha(current))
                return (File.ReadAllBytes(backup), backup);
            if (info == null && new FileInfo(backup).Length == current.LongLength)
                return (File.ReadAllBytes(backup), backup);
        }
        AtomicWrite(backup, current);
        return (current, backup);
    }

    public static void AtomicWrite(string path, byte[] data)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var tmp = Path.Combine(folder, ".bwp_" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16))
            {
                fs.Write(data, 0, data.Length);
                fs.Flush(true);
            }
            File.Move(tmp, path, overwrite: true);
            tmp = null;
        }
        catch (UnauthorizedAccessException)
        {
            throw new PatchException("Windows denied permission while writing.\n" +
                                     "Close BlueStacks / MSI App Player and run this tool as administrator.");
        }
        catch (IOException ex)
        {
            throw new PatchException("Windows denied permission while writing.\n" +
                                     "Close BlueStacks / MSI App Player and run this tool as administrator.\n" + ex.Message);
        }
        finally
        {
            if (tmp != null)
            {
                try { File.Delete(tmp); } catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    // -------------------------------------------------------------- apply

    public static BootPatchOutcome ApplyPatch(
        string exe, string? image, string? video, Action<string, string> log, string? cache, bool ads)
    {
        if (image == null && video == null)
            throw new PatchException("Tick at least one option.");
        if (image != null && !File.Exists(image))
            throw new PatchException("Wallpaper image not found:\n" + image);

        string? videoRel = null;
        if (video != null)
        {
            if (!File.Exists(video))
                throw new PatchException("Live wallpaper file not found:\n" + video);
            var ext = Path.GetExtension(video).ToLowerInvariant();
            if (!VideoExts.Contains(ext))
                throw new PatchException(
                    $"Unsupported video type '{ext}' (use mp4 / mkv / avi / wmv / webm / mov).");
            videoRel = "assets/boot" + ext;
        }

        if (IsPlayerRunning())
            throw new PatchException(
                "HD-Player.exe is running.\nClose BlueStacks / MSI App Player completely and try again.");

        var (src, _) = PrepareSource(exe);
        var ver = VersionFromBytes(src);
        var mode = DetectMode(src, ver);
        var data = (byte[])src.Clone();
        int total = 0;
        int slots = 0;

        if (image != null)
        {
            var found = BootJpeg.FindBootJpegs(data);
            if (found.Count == 0)
                throw new PatchException("The boot wallpaper was not found inside this EXE.");
            var bitmap = BootJpeg.LoadImage(image);
            slots = BootJpeg.ReplaceWallpaper(data, bitmap, found);
            total += slots;
        }

        byte[] output;
        List<string> notes;
        int hits;
        if (mode == "modern")
            (output, notes, hits) = BootQrc.PatchBootScreenModern(data, videoRel, ads);
        else
            (output, notes, hits) = BootQrc.PatchBootScreenLegacy(data, videoRel, ads);

        if (output.Length != src.Length)
            throw new PatchException("Internal error: file size changed.");

        if (video != null)
        {
            var folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(exe))!, "assets");
            Directory.CreateDirectory(folder);
            var ext = Path.GetExtension(video).ToLowerInvariant();
            var dest = Path.Combine(folder, "boot" + ext);
            if (!string.Equals(Path.GetFullPath(video), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
            {
                foreach (var old in Directory.GetFiles(folder, "boot.*"))
                {
                    if (VideoExts.Contains(Path.GetExtension(old)))
                    {
                        try { File.Delete(old); } catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                }
                File.Copy(video, dest, overwrite: true);
            }
            log("Live wallpaper file copied to " + dest, "dim");
        }

        AtomicWrite(exe, output);
        try
        {
            File.WriteAllText(InfoPath(exe), JsonSerializer.Serialize(new PatchInfo { PatchedSha = Sha(output) }));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        total += hits;
        foreach (var note in notes) log(note, "ok");
        if (cache != null) ClearCache(cache, log);
        log($"Patched occurrences: {total}", "ok");
        return new BootPatchOutcome(mode, slots, notes);
    }

    public static void RestoreOriginal(string exe, Action<string, string> log)
    {
        var backup = exe + ".bak";
        if (!File.Exists(backup))
            throw new PatchException(
                "No HD-Player.exe.bak backup exists for this EXE.\n" +
                "The original is saved automatically the first time a patch is applied.");
        if (IsPlayerRunning())
            throw new PatchException(
                "HD-Player.exe is running.\nClose BlueStacks / MSI App Player completely and try again.");
        AtomicWrite(exe, File.ReadAllBytes(backup));
        try { File.Delete(InfoPath(exe)); } catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        log("Original HD-Player.exe restored from HD-Player.exe.bak.", "ok");
    }

    // -------------------------------------------------------------- cache

    public static void ClearCache(string name, Action<string, string> log) =>
        ClearCacheAt(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name, log);

    public static void ClearCacheAt(string baseDir, string name, Action<string, string> log)
    {
        var folder = Path.Combine(baseDir, name);
        if (!Directory.Exists(folder))
        {
            log($"Cache folder {name} not found (nothing to delete).", "dim");
            return;
        }
        try { DeleteTree(folder); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log($"Cache cleanup failed: {ex.GetType().Name}: {ex.Message}", "err");
        }
        if (Directory.Exists(folder)) log("Could not fully delete: " + folder, "err");
        else log("Deleted cache folder: " + folder, "ok");
    }

    private static void DeleteTree(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        foreach (var dir in Directory.EnumerateDirectories(folder))
        {
            DeleteTree(dir);
            try
            {
                File.SetAttributes(dir, FileAttributes.Normal);
                Directory.Delete(dir, false);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        try
        {
            File.SetAttributes(folder, FileAttributes.Normal);
            Directory.Delete(folder, false);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
