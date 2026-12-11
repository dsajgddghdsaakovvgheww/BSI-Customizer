using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ForgeX.Core.Patchers;

public sealed class DllInspect
{
    public bool Ok { get; set; }
    public string Msg { get; set; } = "";
    public string Warning { get; set; } = DllStartupPatcher.Warning;
    public string DllName { get; set; } = "";
    public string RequiredExport { get; set; } = "";
    public bool HasJournal { get; set; }
    public bool CanApply { get; set; }
    public bool CanRestore { get; set; }
    public bool AlreadyApplied { get; set; }
    public string? Backup { get; set; }
    public string? RecordState { get; set; }
    public string? ExeSha256 { get; set; }
    public string? DllSha256 { get; set; }
    public string? OutputSha256 { get; set; }
    public int ImportsBefore { get; set; }
    public int ImportsAfter { get; set; }
    public List<string> DllDirectImports { get; set; } = new();
}

public sealed class DllResult
{
    public bool Ok { get; set; }
    public string Msg { get; set; } = "";
    public bool Changed { get; set; }
    public bool AlreadyApplied { get; set; }
    public bool RecoveryRequired { get; set; }
    public bool RolledBack { get; set; }
    public bool JournalArchived { get; set; }
    public string? Backup { get; set; }
}

/// <summary>
/// Native PE startup dependency (only the EXE changes). A unique NewOnly backup
/// plus a hash-bound journal guard every commit; the commit is an atomic
/// same-directory replacement with full read-back, and a verified automatic
/// rollback runs if validation fails after the swap.
/// </summary>
public static class DllStartupPatcher
{
    public const string Warning =
        "Only patch software you are authorized to modify. Close every player instance first. " +
        "Changing the EXE invalidates its Authenticode signature. The named DLL and its compatible " +
        "dependencies must remain available or Windows can refuse startup. This loads the DLL and runs " +
        "its normal DLL initialization; it does NOT call zlag_init or any other exported function. " +
        "Only use a trusted DLL designed for startup loading.";

    private const long FileLimit = 128L * 1024 * 1024;
    private const string JournalSuffix = ".bsi-startup-dll.json";
    private const string Schema = "bsi.dll-startup.v2";

    private static readonly JsonSerializerOptions s_json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private sealed class Record
    {
        public string Backup = "", OriginalSha = "", PatchedSha = "", DllSha = "", DllName = "", ExportName = "";
        public byte[] Original = Array.Empty<byte>();
    }

    private sealed class JournalDto
    {
        [JsonPropertyName("schema")] public string Schema { get; set; } = "";
        [JsonPropertyName("exeFile")] public string ExeFile { get; set; } = "";
        [JsonPropertyName("backupFile")] public string BackupFile { get; set; } = "";
        [JsonPropertyName("dllName")] public string DllName { get; set; } = "";
        [JsonPropertyName("requiredExport")] public string RequiredExport { get; set; } = "";
        [JsonPropertyName("originalSha256")] public string OriginalSha256 { get; set; } = "";
        [JsonPropertyName("patchedSha256")] public string PatchedSha256 { get; set; } = "";
        [JsonPropertyName("dllSha256")] public string DllSha256 { get; set; } = "";
        [JsonPropertyName("createdUtc")] public string CreatedUtc { get; set; } = "";
    }

    private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

    private static bool HashValid(string s) =>
        s.Length == 64 && s.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static string Absolute(string p) => Path.GetFullPath(p);

    private static bool SamePath(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static bool ReadFile(string path, out byte[] data, out string error, long max = FileLimit)
    {
        data = Array.Empty<byte>();
        error = "";
        var info = new FileInfo(path);
        if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) != 0 ||
            info.Length <= 0 || info.Length > max || !SamePath(Absolute(path), info.FullName))
        {
            error = $"Not a regular, non-symlink file within the size limit: {path}";
            return false;
        }
        try
        {
            data = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"Cannot read {path}: {ex.Message}";
            return false;
        }
        if (data.LongLength != info.Length || data.LongLength > max)
        {
            error = $"File changed or could not be completely read: {path}";
            return false;
        }
        return true;
    }

    private static DllResult Fail(string s) => new() { Ok = false, Msg = s, Changed = false };

    private static bool Inputs(string exe, string name, out byte[] target, out byte[] dll, out string error)
    {
        target = Array.Empty<byte>();
        dll = Array.Empty<byte>();
        error = "";
        if (!DllStartupImport.ValidName(name))
        {
            error = "Enter only an ASCII DLL filename, such as zlag.dll; no paths, spaces or reserved device names.";
            return false;
        }
        var dir = Path.GetDirectoryName(exe) ?? ".";
        return ReadFile(exe, out target, out error) &&
               ReadFile(Path.Combine(dir, name), out dll, out error);
    }

    private static bool ExclusiveFile(string path, byte[] data, out string error)
    {
        error = "";
        try
        {
            using (var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                fs.Write(data);
                fs.Flush(flushToDisk: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"Will not replace an existing backup/journal, or cannot create {path}: {ex.Message}";
            return false;
        }
        if (!ReadFile(path, out var check, out var readError, Math.Max(data.LongLength, 16384)) ||
            !check.AsSpan().SequenceEqual(data))
        {
            error = $"Recovery file verification failed: {path}. The EXE was not changed.";
            if (readError.Length > 0) error += " " + readError;
            return false;
        }
        return true;
    }

    private static bool LoadRecord(string exe, out Record record, out string error)
    {
        record = new Record();
        if (!ReadFile(exe + JournalSuffix, out var data, out error, 16384)) return false;
        JournalDto? j;
        try
        {
            j = JsonSerializer.Deserialize<JournalDto>(Encoding.UTF8.GetString(data));
        }
        catch (JsonException)
        {
            j = null;
        }
        var backup = j?.BackupFile ?? "";
        var prefix = Path.GetFileName(exe) + ".bsi-startup-dll-";
        var id = backup.Length > prefix.Length ? backup.Substring(prefix.Length) : "";
        if (id.EndsWith(".backup", StringComparison.Ordinal))
            id = id[..^".backup".Length];
        var validId = Guid.TryParseExact(id, "D", out var uuid) && uuid.ToString("D") == id;
        if (j == null || j.Schema != Schema || j.ExeFile != Path.GetFileName(exe) || !validId ||
            backup != prefix + id + ".backup" ||
            !HashValid(j.OriginalSha256) || !HashValid(j.PatchedSha256) ||
            j.OriginalSha256 == j.PatchedSha256 || !HashValid(j.DllSha256) ||
            !DllStartupImport.ValidName(j.DllName) || !DllStartupImport.ValidExportName(j.RequiredExport))
        {
            error = "Invalid startup-DLL recovery journal. No file was changed; preserve it and " +
                    "the original backup for manual recovery.";
            return false;
        }
        record.OriginalSha = j.OriginalSha256;
        record.PatchedSha = j.PatchedSha256;
        record.DllSha = j.DllSha256;
        record.DllName = j.DllName;
        record.ExportName = j.RequiredExport;
        record.Backup = Path.Combine(Path.GetDirectoryName(exe) ?? ".", backup);
        if (!ReadFile(record.Backup, out record.Original, out error) || Sha(record.Original) != record.OriginalSha)
        {
            error = $"Startup-DLL backup is missing, changed or unreadable: {record.Backup}. Nothing was overwritten.";
            return false;
        }
        return true;
    }

    // Atomic staging only; a direct-write fallback is deliberately forbidden.
    private static bool Replace(string path, byte[] expected, byte[] replacement, out bool committed,
        out string error)
    {
        committed = false;
        error = "";
        if (!ReadFile(path, out var current, out error) || !current.AsSpan().SequenceEqual(expected))
        {
            error = "Target changed or became unreadable before commit; refusing to overwrite it.";
            return false;
        }
        var temp = path + ".bsi-tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                fs.Write(replacement);
                fs.Flush(flushToDisk: true);
            }
            if (!ReadFile(temp, out var staged, out error, replacement.LongLength) ||
                !staged.AsSpan().SequenceEqual(replacement))
            {
                error = "Could not stage a complete atomic replacement: " + error;
                return false;
            }
            if (!ReadFile(path, out current, out error) || !current.AsSpan().SequenceEqual(expected))
            {
                error = "Target changed before commit: " + error;
                return false;
            }
            try
            {
                File.Replace(temp, path, null, ignoreMetadataErrors: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
            {
                error = "Atomic commit failed (close the emulator and check permissions): " + ex.Message;
                return false;
            }
            committed = true;
            if (!ReadFile(path, out current, out error) || !current.AsSpan().SequenceEqual(replacement))
            {
                error = "Full EXE read-back verification failed.";
                return false;
            }
            return true;
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    private static DllResult Transact(string exe, byte[] before, byte[] after, string backup)
    {
        if (Replace(exe, before, after, out var committed, out var error))
            return new DllResult { Ok = true, Changed = true };

        if (!committed)
            return Fail(error + " The EXE was not committed; recovery material was retained.");

        var recovered = Replace(exe, after, before, out _, out var rollbackError);
        var result = Fail(recovered
            ? error + " The previous EXE was restored and verified automatically."
            : error + $" Automatic rollback could not be verified. Do not launch the player. " +
              $"Recover from {backup}. {rollbackError}");
        result.Changed = !recovered;
        result.RecoveryRequired = !recovered;
        result.RolledBack = recovered;
        result.Backup = backup;
        return result;
    }

    public static DllInspect Inspect(string exePath, string dllName, string requiredExport = "zlag_init")
    {
        var exe = Absolute(exePath);
        var result = new DllInspect
        {
            Ok = false,
            Msg = "",
            DllName = dllName,
            RequiredExport = requiredExport,
            CanApply = false,
            CanRestore = false,
            HasJournal = File.Exists(exe + JournalSuffix),
        };
        if (result.HasJournal)
        {
            if (!LoadRecord(exe, out var record, out var recordError))
            {
                result.Msg = recordError;
                return result;
            }
            result.Backup = record.Backup;
            if (ReadFile(exe, out var current, out _))
            {
                var sha = Sha(current);
                result.CanRestore = sha == record.OriginalSha || sha == record.PatchedSha;
                result.RecordState = sha == record.PatchedSha ? "applied"
                    : sha == record.OriginalSha ? "prepared-or-restored" : "conflict";
            }
        }
        if (!Inputs(exe, dllName, out var target, out var dll, out var error))
        {
            result.Msg = error;
            return result;
        }
        var plan = DllStartupImport.Prepare(target, dll, dllName, requiredExport);
        if (!plan.Ok || plan.Output == null)
        {
            result.Msg = plan.Error;
            return result;
        }
        result.Ok = true;
        result.AlreadyApplied = plan.AlreadyApplied;
        result.CanApply = !plan.AlreadyApplied && !result.HasJournal;
        result.ExeSha256 = Sha(target);
        result.DllSha256 = Sha(dll);
        result.OutputSha256 = Sha(plan.Output);
        result.ImportsBefore = plan.ImportsBefore;
        result.ImportsAfter = plan.ImportsAfter;
        result.DllDirectImports = plan.Dependencies;
        result.Msg = plan.AlreadyApplied
            ? $"This EXE already has the startup dependency. No export is called. Keep {dllName} beside it."
            : result.HasJournal
                ? "Recovery material already exists. Restore/reconcile it before applying; nothing will be overwritten."
                : $"Ready to add {dllName} as a normal startup dependency. Review the warnings before applying.";
        return result;
    }

    public static DllResult Apply(string exePath, string dllName, string expectedExeSha256,
        string expectedDllSha256, bool riskAcknowledged, string requiredExport = "zlag_init")
    {
        if (!riskAcknowledged)
            return Fail("Review and acknowledge the startup-DLL/signature warnings first.");
        if (!HashValid(expectedExeSha256) || !HashValid(expectedDllSha256))
            return Fail("Inspect the selected EXE and DLL first; a fresh hash-bound review is required.");

        var exe = Absolute(exePath);
        FileStream? lockStream = null;
        try
        {
            lockStream = new FileStream(exe + ".bsi-startup-dll.lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail("Another startup-DLL operation holds the lock. No files were changed.");
        }
        try
        {
            if (!Inputs(exe, dllName, out var target, out var dll, out var error))
                return Fail(error);
            var targetSha = Sha(target);
            var dllSha = Sha(dll);
            if (targetSha != expectedExeSha256 || dllSha != expectedDllSha256)
                return Fail("The EXE or DLL changed since inspection. Inspect again; nothing was written.");
            var plan = DllStartupImport.Prepare(target, dll, dllName, requiredExport);
            if (!plan.Ok || plan.Output == null)
                return Fail(plan.Error);
            if (plan.AlreadyApplied)
            {
                if (File.Exists(exe + JournalSuffix))
                {
                    if (!LoadRecord(exe, out var record, out var recordError))
                        return Fail(recordError);
                    if (record.PatchedSha != targetSha || record.DllSha != dllSha ||
                        record.DllName != dllName || record.ExportName != requiredExport)
                        return Fail("The recorded EXE/DLL no longer matches. Nothing was changed; " +
                                    "review recovery before continuing.");
                }
                return new DllResult
                {
                    Ok = true,
                    Changed = false,
                    AlreadyApplied = true,
                    Msg = "The identical startup dependency is already installed; the EXE and backups were not changed.",
                };
            }
            if (File.Exists(exe + JournalSuffix))
                return Fail("A startup-DLL recovery journal already exists. Restore/reconcile it " +
                            "first; backups are never overwritten.");
            var backup = exe + ".bsi-startup-dll-" + Guid.NewGuid().ToString("D") + ".backup";
            if (!ExclusiveFile(backup, target, out error))
                return Fail(error);
            var journal = new JournalDto
            {
                Schema = Schema,
                ExeFile = Path.GetFileName(exe),
                BackupFile = Path.GetFileName(backup),
                DllName = dllName,
                RequiredExport = requiredExport,
                OriginalSha256 = targetSha,
                PatchedSha256 = Sha(plan.Output),
                DllSha256 = dllSha,
                CreatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            };
            if (!ExclusiveFile(exe + JournalSuffix, JsonSerializer.SerializeToUtf8Bytes(journal, s_json), out error))
            {
                var failed = Fail(error + $" Original backup retained at {backup}.");
                failed.Backup = backup;
                return failed;
            }
            // Recheck the DLL too: never commit a plan for different dependency bytes.
            if (!ReadFile(Path.Combine(Path.GetDirectoryName(exe) ?? ".", dllName), out var checkedDll, out error) ||
                !checkedDll.AsSpan().SequenceEqual(dll))
                return Fail("DLL changed before commit. The EXE was not changed; recovery material was retained.");
            var result = Transact(exe, target, plan.Output, backup);
            result.Backup = backup;
            if (result.Ok)
                result.Msg = $"Startup import installed and the complete EXE verified. Normal launches now " +
                             $"require {dllName}; distribute the EXE WITH that DLL and its dependencies. No " +
                             "Python, Node, script, recurring launcher or proxy is used. This does not prove " +
                             "your DLL's functionality or call an exported initializer.";
            return result;
        }
        finally
        {
            try { lockStream?.Dispose(); } catch { }
            try { File.Delete(exe + ".bsi-startup-dll.lock"); } catch { }
        }
    }

    public static DllResult Restore(string exePath)
    {
        var exe = Absolute(exePath);
        FileStream? lockStream = null;
        try
        {
            lockStream = new FileStream(exe + ".bsi-startup-dll.lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail("Another startup-DLL operation holds the lock. No files were changed.");
        }
        try
        {
            if (!LoadRecord(exe, out var record, out var error))
                return Fail(error);
            if (!ReadFile(exe, out var target, out error))
                return Fail(error);
            var current = Sha(target);
            if (current != record.PatchedSha && current != record.OriginalSha)
                return Fail("EXE changed after the startup-DLL transaction (for example an update or other " +
                            $"edit). Automatic restore would discard those changes, so it was refused. " +
                            $"Original backup: {record.Backup}");
            var result = current == record.OriginalSha
                ? new DllResult { Ok = true, Changed = false }
                : Transact(exe, target, record.Original, record.Backup);
            if (!result.Ok) return result;
            // Retain both the original and its journal permanently, under a unique
            // snapshot name. A later apply creates a new snapshot, never reuses it.
            var archived = false;
            try
            {
                File.Move(exe + JournalSuffix, record.Backup + ".json");
                archived = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            result.Backup = record.Backup;
            result.JournalArchived = archived;
            result.Msg = archived
                ? "Original EXE restored and verified byte-for-byte. The DLL was not modified/deleted, " +
                  "and the unique backup was retained."
                : "Original EXE is verified restored, but the recovery journal could not be archived. " +
                  "It and the backup were retained; resolve the journal before applying again.";
            return result;
        }
        finally
        {
            try { lockStream?.Dispose(); } catch { }
            try { File.Delete(exe + ".bsi-startup-dll.lock"); } catch { }
        }
    }
}
