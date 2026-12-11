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
    public static bool IsAdmin => BootElevation.IsAdmin;

    /// <summary>True when the operation writes outside the user's profile.</summary>
    public static bool IsPrivileged(string op) =>
        op is "integrity.patch" or "integrity.restore" or "debloat.apply" or "debloat.restore";

    public static async Task<NativeResult> RunAsync(NativeJob job)
    {
        if (!IsPrivileged(job.Op) || IsAdmin)
            return Execute(job);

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
                    using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                    try
                    {
                        await process.WaitForExitAsync(cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        return Fail("The elevated helper did not finish within five minutes.");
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
    public static int Run(string jobPath, string resultPath)
    {
        NativeResult result;
        try
        {
            if (!File.Exists(jobPath))
                result = new NativeResult { Ok = false, Msg = "The native operation job file could not be found." };
            else if (JsonSerializer.Deserialize<NativeJob>(File.ReadAllText(jobPath)) is not { } job)
                result = new NativeResult { Ok = false, Msg = "The native operation job could not be read." };
            else
                result = NativeOps.Execute(job);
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
