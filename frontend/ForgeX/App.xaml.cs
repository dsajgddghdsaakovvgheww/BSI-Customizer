using System.Windows;
using ForgeX.Core;
using ForgeX.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ForgeX;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Elevated helper: ForgeX.exe --boot-patch <job.json> --boot-result <result.json>
        if (Array.IndexOf(e.Args, "--boot-patch") >= 0)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var job = ArgAfter(e.Args, "--boot-patch") ?? "";
            var result = ArgAfter(e.Args, "--boot-result")
                         ?? Path.Combine(Path.GetTempPath(), "forgex-boot-result.json");
            var code = Boot.BootCli.Run(job, result);
            Shutdown(code);
            return;
        }

        // Elevated helper: ForgeX.exe --native-op <job.json> --native-result <result.json>
        if (Array.IndexOf(e.Args, "--native-op") >= 0)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var job = ArgAfter(e.Args, "--native-op") ?? "";
            var result = ArgAfter(e.Args, "--native-result")
                         ?? Path.Combine(Path.GetTempPath(), "forgex-native-result.json");
            var code = await Core.Patchers.NativeCli.RunAsync(job, result);
            Shutdown(code);
            return;
        }

        var options = CommandLineOptions.Parse(e.Args);

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton<NativeEngine>();
        builder.Services.AddSingleton<Core.SettingsStore>();
        builder.Services.AddSingleton<Auth.DiscordAuthService>();
        builder.Services.AddSingleton<AppState>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();
        _host = builder.Build();
        await _host.StartAsync();

        var settings = _host.Services.GetRequiredService<SettingsStore>();
        Motion.Attach(settings);
        ThemeService.Apply(settings.Current.Theme, animate: false);

        var main = _host.Services.GetRequiredService<MainViewModel>();
        main.PreviewAllowed = options.Preview;
        var window = _host.Services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();

        if (options.Preview)
            main.Auth.EnterPreview();

        if (options.CaptureDir != null)
            await window.RunCaptureAsync(options.CaptureDir);
    }

    private static string? ArgAfter(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host != null)
        {
            await _host.StopAsync(TimeSpan.FromSeconds(2));
            _host.Dispose();
        }
        base.OnExit(e);
    }
}
