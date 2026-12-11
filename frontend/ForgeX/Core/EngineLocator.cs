namespace ForgeX.Core;

/// <summary>
/// Finds forge-shell.exe, the native engine host. The WPF app never
/// re-implements patching — it drives the existing headless engine protocol.
/// </summary>
public static class EngineLocator
{
    public static string? Find()
    {
        var env = Environment.GetEnvironmentVariable("FORGEX_ENGINE");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return env;

        var baseDir = AppContext.BaseDirectory;
        var direct = Path.Combine(baseDir, "forge-shell.exe");
        if (File.Exists(direct)) return direct;

        // Development layout: frontend/ForgeX/bin/<cfg>/net10.0-windows/
        var dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "forge-shell", "forge-shell.exe");
            if (File.Exists(candidate)) return candidate;
        }

        var cwd = Path.Combine(Directory.GetCurrentDirectory(), "forge-shell.exe");
        if (File.Exists(cwd)) return cwd;
        return null;
    }
}
