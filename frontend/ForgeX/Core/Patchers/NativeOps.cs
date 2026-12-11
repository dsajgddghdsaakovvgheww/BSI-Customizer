using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using ForgeX.Boot;

namespace ForgeX.Core.Patchers;

public sealed class NativeJob
{
    public string Op { get; set; } = "";
    public string Exe { get; set; } = "";
    public string Conf { get; set; } = "";
    public string Data { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public string Instance { get; set; } = "";
    public bool DryRun { get; set; }
}

public sealed class NativeResult
{
    public bool Ok { get; set; }
    public string Msg { get; set; } = "";
    public int Changes { get; set; }
}

/// <summary>
/// Runs Integrity/Debloat operations. Read-only work runs inline; writes run
/// inline when the app is already elevated, otherwise in this same exe via a
/// UAC prompt (`--native-op`), which reports the outcome through a result file.
/// </summary>
public static class NativeOps
{
    private static readonly JsonSerializerOptions s_jobJson = new() { PropertyNameCaseInsensitive = true };

    public static bool IsAdmin => BootElevation.IsAdmin;

    /// <summary>True when the operation writes outside the user's profile.</summary>
    public static bool IsPrivileged(string op) =>
        op is "integrity.patch" or "integrity.restore" or "debloat.apply" or "debloat.restore"
            or "skin.apply" or "appearance.apply" or "dll.apply" or "dll.restore";

    public static async Task<NativeResult> RunAsync(NativeJob job)
    {
        if (!IsPrivileged(job.Op) || IsAdmin)
            return await ExecuteAsync(job);

        return await RunElevatedAsync(job);
    }

    private static async Task<NativeResult> RunElevatedAsync(NativeJob job)
    {
        var dir = Path.Combine(Path.GetTempPath(), "forgex-native");
        try
        {
            Directory.CreateDirectory(dir);
            var id = Guid.NewGuid().ToString("N");
            var jobPath = Path.Combine(dir, id + ".job.json");
            var resultPath = Path.Combine(dir, id + ".result.json");
            try
            {
                File.WriteAllText(jobPath, JsonSerializer.Serialize(job));
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe))
                    return Fail("Cannot locate the ForgeX executable for the elevated helper.");

                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = $"--native-op \"{jobPath}\" --native-result \"{resultPath}\"",
                    UseShellExecute = true,
                    Verb = "runas",
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? dir
                };

                Process? process;
                try
                {
                    process = Process.Start(psi);
                }
                catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
                {
                    return Fail("Administrator approval was cancelled — nothing was changed.");
                }
                catch (Win32Exception ex)
                {
                    return Fail("Could not start the elevated helper: " + ex.Message);
                }
                if (process == null)
                    return Fail("Could not start the elevated helper.");

                int exitCode;
                using (process)
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(15));
                    try
                    {
                        await process.WaitForExitAsync(cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        return Fail("The elevated helper did not finish within fifteen minutes.");
                    }
                    exitCode = process.ExitCode;
                }

                if (File.Exists(resultPath))
                {
                    try
                    {
                        var result = JsonSerializer.Deserialize<NativeResult>(File.ReadAllText(resultPath));
                        if (result != null) return result;
                    }
                    catch (Exception ex) when (ex is IOException or JsonException)
                    {
                        return Fail("The elevated helper result could not be read: " + ex.Message);
                    }
                }
                return Fail($"The elevated helper finished without a result (exit code {exitCode}).");
            }
            finally
            {
                try { File.Delete(jobPath); } catch { }
                try { File.Delete(resultPath); } catch { }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail("Could not prepare the elevated job: " + ex.Message);
        }
    }

    private sealed class AppearanceRequest
    {
        public string Resource { get; set; } = "";
        public List<AppearanceEdit> Edits { get; set; } = new();
    }

    private sealed class AppearanceBatch
    {
        public List<AppearanceRequest> Items { get; set; } = new();
    }

    private sealed class AppearanceEdit
    {
        public string Path { get; set; } = "";
        public int Value { get; set; }
    }

    private sealed class DllApplyRequest
    {
        public string DllName { get; set; } = "";
        public string ExpectedExeSha256 { get; set; } = "";
        public string ExpectedDllSha256 { get; set; } = "";
        public string RequiredExport { get; set; } = "zlag_init";
        public bool RiskAcknowledged { get; set; }
    }

    public static async Task<NativeResult> ExecuteAsync(NativeJob job)
    {
        try
        {
            switch (job.Op)
            {
                case "skin.apply":
                {
                    var profile = JsonSerializer.Deserialize<SkinProfile>(job.Data, s_jobJson);
                    if (profile == null) return Fail("The skin profile could not be read.");
                    var engine = new NativeEngine();
                    if (!engine.Available)
                        return Fail("forge-shell.exe was not found for the elevated skin write.");
                    var (ok, msg, written, _) = await SkinEngine.ApplyAsync(engine, job.Exe, profile);
                    return new NativeResult { Ok = ok, Msg = msg, Changes = written };
                }
                case "appearance.apply":
                {
                    var batch = JsonSerializer.Deserialize<AppearanceBatch>(job.Data, s_jobJson);
                    if (batch == null || batch.Items.Count == 0 || batch.Items.Count > 8)
                        return Fail("The appearance request could not be read.");
                    var engine = new NativeEngine();
                    if (!engine.Available)
                        return Fail("forge-shell.exe was not found for the elevated appearance write.");
                    var edited = 0;
                    var done = new List<string>();
                    foreach (var request in batch.Items)
                    {
                        if (request.Resource.Length == 0 || request.Edits.Count == 0)
                            return Fail("An appearance resource entry is empty.");
                        var read = await engine.RunAsync("engine.resources",
                            new { op = "read", exe = job.Exe, arg = request.Resource }, TimeSpan.FromSeconds(180));
                        if (!read.Ok) return Fail($"Could not read {request.Resource}: {read.Err}");
                        var content = NativeEngine.Parse<Models.ResourceReadResult>(read.Out);
                        if (content?.Text == null)
                            return Fail("The engine did not expose QML source for " + request.Resource);
                        var text = AppearanceCatalog.Apply(content.Text, request.Resource,
                            request.Edits.Select(e => (e.Path, e.Value)).ToList(), out var error);
                        if (text == null)
                            return Fail($"Refused for {request.Resource}: {error}" +
                                        (done.Count > 0 ? $" Already written: {string.Join(", ", done)}." : ""));
                        var write = await engine.RunAsync("engine.resources",
                            new { op = "write", exe = job.Exe, arg = request.Resource, text },
                            TimeSpan.FromMinutes(5));
                        if (!write.Ok)
                            return Fail($"Appearance write failed for {request.Resource}: {write.Err}" +
                                        (done.Count > 0 ? $" Already written: {string.Join(", ", done)}." : ""));
                        var result = NativeEngine.Parse<Models.ResourceWriteResult>(write.Out);
                        if (result is { Ok: false })
                            return Fail($"Appearance write was refused for {request.Resource}: {result.Msg}");
                        edited += request.Edits.Count;
                        done.Add(request.Resource);
                    }
                    return new NativeResult
                    {
                        Ok = true, Changes = edited,
                        Msg = $"{edited} appearance token(s) written and verified by the engine across {done.Count} resource(s).",
                    };
                }
                case "dll.apply":
                {
                    var request = JsonSerializer.Deserialize<DllApplyRequest>(job.Data, s_jobJson);
                    if (request == null) return Fail("The DLL request could not be read.");
                    var result = DllStartupPatcher.Apply(job.Exe, request.DllName, request.ExpectedExeSha256,
                        request.ExpectedDllSha256, request.RiskAcknowledged, request.RequiredExport);
                    return new NativeResult { Ok = result.Ok, Msg = result.Msg, Changes = result.Changed ? 1 : 0 };
                }
                case "dll.restore":
                {
                    var result = DllStartupPatcher.Restore(job.Exe);
                    return new NativeResult { Ok = result.Ok, Msg = result.Msg, Changes = result.Changed ? 1 : 0 };
                }
                default:
                    return Execute(job);
            }
        }
        catch (JsonException)
        {
            return Fail("The operation data could not be parsed.");
        }
        catch (Exception ex)
        {
            return Fail($"Unexpected error: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public static NativeResult Execute(NativeJob job)
    {
        try
        {
            switch (job.Op)
            {
                case "integrity.patch":
                {
                    var r = IntegrityPatcher.Patch(job.Exe, job.DryRun);
                    return new NativeResult { Ok = r.Ok, Msg = r.Message };
                }
                case "integrity.restore":
                {
                    var r = IntegrityPatcher.Restore(job.Exe);
                    return new NativeResult { Ok = r.Ok, Msg = r.Message };
                }
                case "debloat.apply":
                {
                    var r = Debloat.Apply(job.Conf, job.Exe, new Debloat.Request(job.Options, job.Instance));
                    return new NativeResult { Ok = r.Ok, Msg = r.Message, Changes = r.Changes };
                }
                case "debloat.restore":
                {
                    var r = Debloat.Restore(job.Conf);
                    return new NativeResult { Ok = r.Ok, Msg = r.Message };
                }
                default:
                    return Fail("Unknown native operation: " + job.Op);
            }
        }
        catch (UnauthorizedAccessException)
        {
            return Fail("Permission denied. Close the player and run the operation with administrator approval.");
        }
        catch (Exception ex)
        {
            return Fail($"Unexpected error: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static NativeResult Fail(string message) => new() { Ok = false, Msg = message };
}

/// <summary>Entry point of the elevated helper: ForgeX.exe --native-op job.json --native-result result.json</summary>
public static class NativeCli
{
    public static async Task<int> RunAsync(string jobPath, string resultPath)
    {
        NativeResult result;
        try
        {
            if (!File.Exists(jobPath))
                result = new NativeResult { Ok = false, Msg = "The native operation job file could not be found." };
            else if (JsonSerializer.Deserialize<NativeJob>(File.ReadAllText(jobPath)) is not { } job)
                result = new NativeResult { Ok = false, Msg = "The native operation job could not be read." };
            else
                result = await NativeOps.ExecuteAsync(job);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            result = new NativeResult { Ok = false, Msg = "The native operation job could not be read: " + ex.Message };
        }

        try
        {
            File.WriteAllText(resultPath, JsonSerializer.Serialize(result));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The parent reports "finished without a result" if this fails.
        }

        return result.Ok ? 0 : 1;
    }
}
