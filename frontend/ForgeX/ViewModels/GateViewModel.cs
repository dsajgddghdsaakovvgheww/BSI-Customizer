using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Auth;
using ForgeX.Core;

namespace ForgeX.ViewModels;

public sealed partial class GateViewModel : ObservableObject
{
    public DiscordAuthService Auth { get; }
    public AppState State { get; }

    [ObservableProperty] private bool _showManual;
    [ObservableProperty] private string _manualInput = "";

    public string SetupHint => Auth.Config.SetupHint;
    public string RedirectUri => Auth.Config.RedirectUri;
    public bool Configured => Auth.Config.Configured;

    public GateViewModel(DiscordAuthService auth, AppState state)
    {
        Auth = auth;
        State = state;
        Auth.Note += (kind, msg) =>
        {
            switch (kind)
            {
                case "ok": State.Ok("Auth", msg); break;
                case "warn": State.Warn("Auth", msg); break;
                case "danger": State.Error("Auth", msg); break;
                default: State.Info("Auth", msg); break;
            }
        };
    }

    [RelayCommand]
    private Task SignIn() => Auth.StartAsync();

    [RelayCommand]
    private Task ContinueSaved() => Auth.ContinueSavedAsync();

    [RelayCommand]
    private void ToggleManual() => ShowManual = !ShowManual;

    [RelayCommand]
    private async Task SubmitManual()
    {
        await Auth.ManualAsync(ManualInput);
        ManualInput = "";
    }

    [RelayCommand]
    private void Forget() => Auth.Forget();

    [RelayCommand]
    private void OpenInvite()
    {
        if (Auth.Config.Invite.Length > 0) NativeMethods.OpenUrl(Auth.Config.Invite);
    }
}
