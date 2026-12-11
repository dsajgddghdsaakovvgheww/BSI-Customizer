using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Auth;
using ForgeX.Core;

namespace ForgeX.ViewModels;

public sealed record ContractRow(string Command, string Purpose);

public sealed partial class AboutViewModel : PageViewModel
{
    private readonly DiscordAuthService _auth;

    public AboutViewModel(AppState state, DiscordAuthService auth) : base(state)
    {
        _auth = auth;
    }

    public string Version =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "4.1.0";
    public string EngineLine => State.Engine.Available
        ? "forge-shell.exe — connected"
        : "forge-shell.exe — not found";
    public string EnginePath => State.Engine.Location;
    public string PolicyLine => _auth.Config.Configured
        ? $"Discord PKCE · {(_auth.Config.RoleGate ? "server role gate" : "allowlist/open")} · {_auth.Config.SourceFile}"
        : "Discord sign-in not configured";

    public IReadOnlyList<ContractRow> Contract { get; } = new[]
    {
        new ContractRow("engine.installs", "Detect BlueStacks 5 / MSI App Player installations"),
        new ContractRow("engine.resources", "Scan, read, write and verify RCC resources"),
        new ContractRow("engine.theme", "Read and apply UiThemeObject.qml colors with verification"),
        new ContractRow("engine.backup / backupRestore", "Backup and restore player files"),
        new ContractRow("engine.rpcid", "Find, replace and restore the Discord app ID"),
    };

    [RelayCommand]
    private void OpenInvite()
    {
        if (_auth.Config.Invite.Length > 0) NativeMethods.OpenUrl(_auth.Config.Invite);
    }
}
