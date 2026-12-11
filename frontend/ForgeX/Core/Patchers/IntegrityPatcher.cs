using System.Buffers.Binary;
using System.Text;

namespace ForgeX.Core.Patchers;

/// <summary>
/// Port of the legacy C++ IntegrityPatcher: finds the CALL; TEST AL,AL; JZ
/// integrity check that references the "disk integrity" messages and NOPs only
/// the two JZ bytes, with a preserved .bak for restore.
/// </summary>
public static class IntegrityPatcher
{
    public sealed class Analysis
    {
        public bool Ok { get; init; }
        public string State { get; init; } = "";
        public string Message { get; init; } = "";
        public long Site { get; init; } = -1;
        public string How { get; init; } = "";
        public int Candidates { get; init; }
        internal byte[]? Bytes { get; init; }
    }

    public sealed record Result(bool Ok, string Message);

    private static readonly string[] Anchors =
    {
        "Verified the disk integrity!",
        "Failed to verify the disk integrity!"
    };

    public static Analysis Analyze(string exePath)
    {
        if (!File.Exists(exePath))
            return new Analysis { State = "nofile", Message = "HD-Player.exe not found." };

        byte[] bytes;
        try { bytes = File.ReadAllBytes(exePath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Analysis { State = "bad", Message = "Cannot read HD-Player.exe: " + ex.Message };
        }

        var pe = new PeImage(bytes);
        if (!pe.IsPe32Plus || pe.Machine != 0x8664)
            return new Analysis { State = "bad", Message = "A readable Windows x64 PE32+ HD-Player.exe is required." };

        var text = pe.ExecutableSection();
        if (text == null || (long)text.Value.RawPtr + text.Value.RawSize > bytes.Length)
            return new Analysis { State = "bad", Message = "Missing or truncated executable .text section." };
        var section = text.Value;

        var anchors = StringRvas(pe);
        var clean = new List<long>();
        var nopped = new List<long>();
        var validated = new List<long>();

        long end = (long)section.RawPtr + section.RawSize;
        for (long t = section.RawPtr + 5; t + 4 <= end; t++)
        {
            if (bytes[t - 5] != 0xE8 || bytes[t] != 0x84 || bytes[t + 1] != 0xC0) continue;
            if (bytes[t + 2] == 0x74) clean.Add(t);
            else if (bytes[t + 2] == 0x90 && bytes[t + 3] == 0x90) nopped.Add(t);
            else continue;
            if (NearAnchor(bytes, section, t, anchors)) validated.Add(t);
        }

        long site = -1;
        string how;
        if (validated.Count == 1)
        {
            site = validated[0];
            how = "verify/fail string reference";
        }
        else if (validated.Count > 1)
        {
            return new Analysis
            {
                State = "ambig",
                Message = $"{validated.Count} integrity candidates reference the verify/fail messages. " +
                          "No bytes changed; refusing to choose an arbitrary site.",
                Candidates = clean.Count
            };
        }
        else
        {
            var proven = new List<long>();
            if (File.Exists(exePath + ".bak"))
            {
                byte[]? backup = null;
                try { backup = File.ReadAllBytes(exePath + ".bak"); } catch { }
                if (backup != null)
                    foreach (var t in nopped)
                        if (BackupProvesPatch(bytes, backup, section, t)) proven.Add(t);
            }
            if (proven.Count == 1)
            {
                site = proven[0];
                how = "original backup and unchanged .text";
            }
            else if (clean.Count == 1)
            {
                site = clean[0];
                how = "unique CALL; TEST AL,AL; JZ match";
            }
            else
            {
                return new Analysis
                {
                    State = clean.Count > 1 ? "ambig" : "notfound",
                    Message = $"Found {clean.Count} clean integrity candidate(s), but no unique verified site. " +
                              "No bytes changed. This does not prove protection is absent.",
                    Candidates = clean.Count
                };
            }
        }

        bool patched = bytes[site + 2] == 0x90 && bytes[site + 3] == 0x90;
        return new Analysis
        {
            Ok = true,
            State = patched ? "patched" : "clean",
            Site = site,
            How = how,
            Candidates = clean.Count,
            Bytes = bytes,
            Message = $"{(patched ? "Integrity bypass already applied" : "Integrity patch site ready")} " +
                      $"at file 0x{(site + 2):X} ({how})."
        };
    }

    public static Result Patch(string exePath, bool dryRun)
    {
        var analysis = Analyze(exePath);
        if (!analysis.Ok) return new Result(false, analysis.Message);
        if (analysis.State == "patched") return new Result(true, analysis.Message + " Nothing changed.");
        if (dryRun)
            return new Result(true,
                $"Dry run: replace only the two JZ bytes at 0x{(analysis.Site + 2):X} with 90 90. No backup or file was written.");

        if (NativeMethods.IsProcessRunning("HD-Player"))
            return new Result(false, "Close all BlueStacks instances before patching integrity. Running processes were not forcibly terminated.");

        var bytes = analysis.Bytes!;
        var modified = (byte[])bytes.Clone();
        modified[analysis.Site + 2] = 0x90;
        modified[analysis.Site + 3] = 0x90;

        if (!PreserveBackup(exePath))
            return new Result(false, "Could not preserve the original .bak; no EXE was written.");

        if (!WriteVerified(exePath, bytes, modified, out var error))
            return new Result(false, error);

        return new Result(true,
            $"Integrity bypass written and verified at 0x{(analysis.Site + 2):X}. Only the two JZ bytes were changed.");
    }

    public static Result Restore(string exePath)
    {
        if (NativeMethods.IsProcessRunning("HD-Player"))
            return new Result(false, "Close all BlueStacks instances before restoring the EXE.");

        var bakPath = exePath + ".bak";
        if (!File.Exists(bakPath))
            return new Result(false, "No .bak backup exists next to HD-Player.exe; nothing was restored.");

        byte[] backup;
        try { backup = File.ReadAllBytes(bakPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result(false, "Cannot read the .bak: " + ex.Message);
        }

        var pe = new PeImage(backup);
        if (!pe.IsPe32Plus || pe.Machine != 0x8664)
            return new Result(false, "A readable original Windows x64 .bak is required.");

        byte[] current;
        try { current = File.ReadAllBytes(exePath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result(false, "Cannot read the current EXE: " + ex.Message);
        }

        if (!WriteVerified(exePath, current, backup, out var error))
            return new Result(false, error);

        return new Result(true, "Original EXE restored and verified. Changes made after that backup are also reverted.");
    }

    private static bool PreserveBackup(string exePath)
    {
        var bak = exePath + ".bak";
        try
        {
            if (!File.Exists(bak))
                File.Copy(exePath, bak, overwrite: false);
            return File.Exists(bak);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Same-size write, then a full re-read comparison. Rolls back on mismatch.</summary>
    private static bool WriteVerified(string path, byte[] before, byte[] after, out string error)
    {
        error = "";
        if (before.Length != after.Length)
        {
            error = "Refusing a size-changing EXE write.";
            return false;
        }
        try
        {
            File.WriteAllBytes(path, after);
            var read = File.ReadAllBytes(path);
            if (read.AsSpan().SequenceEqual(after)) return true;
            File.WriteAllBytes(path, before);
            error = "The written EXE did not read back identical; the original bytes were restored.";
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.WriteAllBytes(path, before); } catch { }
            error = "Write failed: " + ex.Message;
            return false;
        }
    }

    private static HashSet<long> StringRvas(PeImage pe)
    {
        var result = new HashSet<long>();
        var bytes = pe.Bytes;
        foreach (var text in Anchors)
        {
            var ascii = Encoding.ASCII.GetBytes(text + "\0");
            var wide = new byte[(text.Length + 1) * 2];
            for (int i = 0; i < text.Length; i++)
            {
                wide[i * 2] = (byte)text[i];
                wide[i * 2 + 1] = 0;
            }
            foreach (var needle in new[] { ascii, wide })
            {
                for (int at = IndexOf(bytes, needle); at >= 0; at = IndexOf(bytes, needle, at + 1))
                {
                    var rva = pe.RawToRva(at);
                    if (rva >= 0) result.Add(rva);
                }
            }
        }
        return result;
    }

    private static bool NearAnchor(byte[] bytes, PeImage.Section text, long site, HashSet<long> anchors)
    {
        long start = Math.Max(text.RawPtr, site - 0xC8);
        long end = Math.Min(bytes.Length, Math.Min((long)text.RawPtr + text.RawSize, site + 0xC8));
        for (long p = start; p + 7 <= end; p++)
        {
            byte rex = bytes[p];
            if (rex != 0x48 && rex != 0x49 && rex != 0x4C && rex != 0x4D) continue;
            if (bytes[p + 1] != 0x8D || (bytes[p + 2] & 0xC7) != 0x05) continue;
            long target = (long)text.Va + (p + 7 - text.RawPtr) +
                          BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan((int)p + 3));
            if (target >= 0 && anchors.Contains(target)) return true;
        }
        return false;
    }

    private static bool BackupProvesPatch(byte[] bytes, byte[] backup, PeImage.Section text, long site)
    {
        if (site < text.RawPtr || site + 4 > bytes.Length) return false;
        if (site - 5 < 0 || site + 4 > backup.Length) return false;
        var bakPe = new PeImage(backup);
        if (!bakPe.IsPe32Plus || bakPe.Machine != 0x8664) return false;
        var sameSection = bakPe.Sections.FirstOrDefault(s =>
            s.Name == text.Name && s.Va == text.Va && s.RawPtr == text.RawPtr && s.RawSize == text.RawSize);
        if (sameSection.Name == null) return false;

        for (long i = site - 5; i < site + 2; i++)
            if (bytes[i] != backup[i]) return false;
        if (backup[site + 2] != 0x74) return false;

        // With the JZ restored from the backup, the .text images must match.
        var normalized = new byte[text.RawSize];
        Array.Copy(bytes, text.RawPtr, normalized, 0, text.RawSize);
        normalized[site + 2 - text.RawPtr] = backup[site + 2];
        normalized[site + 3 - text.RawPtr] = backup[site + 3];
        for (long i = 0; i < text.RawSize; i++)
            if (normalized[i] != backup[text.RawPtr + i]) return false;
        return true;
    }

    private static int IndexOf(byte[] haystack, byte[] needle, int start = 0) =>
        haystack.AsSpan(start).IndexOf(needle);
}
