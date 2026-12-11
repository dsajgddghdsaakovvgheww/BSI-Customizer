using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json;

namespace ForgeX.Boot;

public sealed class BootJob
{
    public string Op { get; set; } = "patch";
    public string Exe { get; set; } = "";
    public string? Image { get; set; }
    public string? Video { get; set; }
    public string? Cache { get; set; }
    public bool Ads { get; set; }
}

public sealed class BootLogDto
{
    public string Text { get; set; } = "";
    public string Level { get; set; } = "info";
}

public sealed class BootResult
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public List<BootLogDto> Logs { get; set; } = new();
}

public static class BootElevation
{
    public static bool IsAdmin
    {
        get
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>Run the patch/restore work in this same exe with a UAC prompt.</summary>
    public static async Task<BootResult> RunElevatedAsync(BootJob job)
    {
        var dir = Path.Combine(Path.GetTempPath(), "forgex-boot");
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
                Arguments = $"--boot-patch \"{jobPath}\" --boot-result \"{resultPath}\"",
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
                return Fail("Administrator approval was cancelled — the patch was not applied.");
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
                await process.WaitForExitAsync();
                exitCode = process.ExitCode;
            }

            if (File.Exists(resultPath))
            {
                try
                {
                    if (JsonSerializer.Deserialize<BootResult>(File.ReadAllText(resultPath)) is { } result)
                        return result;
                }
                catch (Exception ex) when (ex is IOException or JsonException)
                {
                    return Fail("The elevated helper result could not be read: " + ex.Message);
                }
            }
            return Fail($"The elevated helper finished without a result (exit code {exitCode}).");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail("Could not prepare the elevated job: " + ex.Message);
        }
        finally
        {
            try { File.Delete(jobPath); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            try { File.Delete(resultPath); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static BootResult Fail(string message) => new()
    {
        Ok = false,
        Error = message,
        Logs = new List<BootLogDto> { new() { Text = message, Level = "err" } }
    };
}

/// <summary>Entry point of the elevated helper: ForgeX.exe --boot-patch job.json --boot-result result.json</summary>
public static class BootCli
{
    public static int Run(string jobPath, string resultPath)
    {
        var logs = new List<BootLogDto>();
        bool ok = false;
        string? error = null;

        void Log(string text, string level = "info")
        {
            foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
                logs.Add(new BootLogDto { Text = line, Level = level });
        }

        try
        {
            if (!File.Exists(jobPath))
                throw new PatchException("The boot patch job file could not be found.");
            var job = JsonSerializer.Deserialize<BootJob>(File.ReadAllText(jobPath))
                      ?? throw new PatchException("The boot patch job could not be read.");
            if (string.IsNullOrEmpty(job.Exe))
                throw new PatchException("The boot patch job has no HD-Player.exe path.");
            if (!BootElevation.IsAdmin)
                Log("The elevated helper is not running as administrator; writes may fail.", "warn");

            switch (job.Op)
            {
                case "restore":
                    BootPatcher.RestoreOriginal(job.Exe, Log);
                    break;
                case "patch":
                    BootPatcher.ApplyPatch(job.Exe, job.Image, job.Video, Log, job.Cache, job.Ads);
                    break;
                default:
                    throw new PatchException("Unknown boot patch operation: " + job.Op);
            }
            ok = true;
        }
        catch (PatchException ex)
        {
            error = ex.Message;
            Log(ex.Message, "err");
        }
        catch (UnauthorizedAccessException)
        {
            error = "Permission denied. Close BlueStacks and run the tool as administrator.";
            Log(error, "err");
        }
        catch (Exception ex)
        {
            error = $"Unexpected error: {ex.GetType().Name}: {ex.Message}";
            Log(error, "err");
        }

        try
        {
            File.WriteAllText(resultPath, JsonSerializer.Serialize(new BootResult
            {
                Ok = ok,
                Error = error,
                Logs = logs
            }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

        return ok ? 0 : 1;
    }
}
