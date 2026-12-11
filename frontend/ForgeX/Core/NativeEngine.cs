using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ForgeX.Core;

public sealed record EngineResult(bool Ok, string Out, string Err);

/// <summary>
/// Drives forge-shell.exe through its headless protocol:
///   forge-shell.exe --engine-file request.json --out response.json
/// where request.json is {command, payload} and response.json is {ok, out, err}.
/// This is the same seam the previous frontend used, so all engine behavior,
/// UAC self-elevation, backups and write verification are preserved verbatim.
/// </summary>
public sealed class NativeEngine
{
    private static readonly JsonSerializerOptions s_json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string? ExePath { get; }

    public bool Available => ExePath != null;
    public string Location => ExePath ?? "not found";

    public NativeEngine()
    {
        ExePath = EngineLocator.Find();
    }

    private sealed class Envelope
    {
        [JsonPropertyName("ok")] public bool Ok { get; set; }
        [JsonPropertyName("out")] public string Out { get; set; } = "";
        [JsonPropertyName("err")] public string Err { get; set; } = "";
    }

    public async Task<EngineResult> RunAsync(string command, object? payload = null,
        TimeSpan? timeout = null, CancellationToken ct = default)
    {
        if (ExePath == null)
            return new EngineResult(false, "",
                "forge-shell.exe was not found. Build it (forge-shell\\build.bat) or set FORGEX_ENGINE.");

        var dir = Path.Combine(Path.GetTempPath(), "forgex-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var req = Path.Combine(dir, "req.json");
        var res = Path.Combine(dir, "res.json");
        try
        {
            await File.WriteAllTextAsync(req,
                JsonSerializer.Serialize(new { command, payload = payload ?? new { } }, s_json), ct);

            var psi = new ProcessStartInfo(ExePath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(ExePath)!,
            };
            psi.ArgumentList.Add("--engine-file");
            psi.ArgumentList.Add(req);
            psi.ArgumentList.Add("--out");
            psi.ArgumentList.Add(res);

            using var proc = Process.Start(psi);
            if (proc == null) return new EngineResult(false, "", "Could not start forge-shell.exe.");

            var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
            var stderrTask = proc.StandardError.ReadToEndAsync(ct);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout ?? TimeSpan.FromSeconds(180));
            try
            {
                await proc.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                return new EngineResult(false, "",
                    command is "engine.theme" or "engine.resources"
                        ? "Timed out waiting for the engine (administrator prompt pending?)."
                        : "The engine timed out.");
            }

            var stdout = await stdoutTask;
            var stderr = await stderrTask;
            if (!File.Exists(res))
            {
                var msg = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
                return new EngineResult(false, "", string.IsNullOrWhiteSpace(msg)
                    ? "The engine returned no result."
                    : msg.Trim());
            }
            var text = await File.ReadAllTextAsync(res, ct);
            var env = JsonSerializer.Deserialize<Envelope>(text, s_json);
            if (env == null) return new EngineResult(false, "", "The engine result could not be parsed.");
            return new EngineResult(env.Ok, env.Out, env.Err);
        }
        catch (Exception ex)
        {
            return new EngineResult(false, "", ex.Message);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    public static T? Parse<T>(string json) where T : class
    {
        try { return JsonSerializer.Deserialize<T>(json, s_json); }
        catch { return null; }
    }
}
