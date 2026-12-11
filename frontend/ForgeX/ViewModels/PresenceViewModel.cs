using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;

namespace ForgeX.ViewModels;

public sealed record RpcCandidate(string Id, string Known, string Date, int Score, int Refs, bool Confident)
{
    public string Label => $"{Id}  ·  {Known}  ·  score {Score}";
}

public sealed partial class PresenceViewModel : PageViewModel
{
    [ObservableProperty] private string _currentId = "—";
    [ObservableProperty] private string _originalId = "—";
    [ObservableProperty] private bool _patched;
    [ObservableProperty] private string _newId = "";
    [ObservableProperty] private string _statusLine = "Run a find to inspect the player's Discord app ID.";
    [ObservableProperty] private bool _hasBackup;

    public ObservableCollection<RpcCandidate> Candidates { get; } = new();

    public PresenceViewModel(AppState state) : base(state)
    {
        State.PropertyChanged += async (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Install) && Loaded && State.Install != null)
                await StatusAsync();
        };
    }

    protected override Task LoadAsync() => StatusAsync();

    [RelayCommand]
    public async Task FindAsync()
    {
        if (State.Install == null)
        {
            StatusLine = "No player detected — run detection from Overview first.";
            return;
        }
        IsLoading = true;
        try
        {
            var r = await State.Engine.RunAsync("engine.rpcid",
                new { op = "find", exe = State.Install.Exe }, TimeSpan.FromSeconds(180));
            if (!r.Ok) { StatusLine = r.Err; State.Warn("Presence", r.Err); return; }
            var d = NativeEngine.Parse<RpcFindResult>(r.Out);
            if (d == null) { StatusLine = "Could not parse the scan result."; return; }
            CurrentId = string.IsNullOrEmpty(d.Current) ? "—" : d.Current;
            Candidates.Clear();
            foreach (var c in d.Candidates)
                Candidates.Add(new RpcCandidate(c.Id, c.Known, c.Date, c.Score, c.Refs, c.Confident));
            StatusLine = d.Msg;
            State.Info("Presence", d.Msg);
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    public async Task StatusAsync()
    {
        if (State.Install == null)
        {
            StatusLine = "No player detected — status unavailable.";
            return;
        }
        IsLoading = true;
        try
        {
            var r = await State.Engine.RunAsync("engine.rpcid",
                new { op = "status", exe = State.Install.Exe }, TimeSpan.FromSeconds(180));
            if (!r.Ok) { StatusLine = r.Err; return; }
            var d = NativeEngine.Parse<RpcStatusResult>(r.Out);
            if (d == null) return;
            CurrentId = string.IsNullOrEmpty(d.CurrentId) ? "—" : d.CurrentId;
            OriginalId = string.IsNullOrEmpty(d.OriginalId) ? "—" : d.OriginalId;
            Patched = d.Patched;
            HasBackup = d.HasBackup;
            StatusLine = d.Patched
                ? "The player currently carries a replaced app ID."
                : "App ID is at the shipped value.";
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task Replace()
    {
        if (State.Install == null) return;
        var id = NewId.Trim();
        if (id.Length < 5 || id.Any(c => !char.IsDigit(c)))
        {
            StatusLine = "Enter a numeric Discord application ID.";
            return;
        }
        if (State.PlayerRunning)
        {
            StatusLine = "Close the player before replacing the app ID.";
            return;
        }
        IsLoading = true;
        try
        {
            var r = await State.Engine.RunAsync("engine.rpcid",
                new { op = "replace", exe = State.Install.Exe, arg = id }, TimeSpan.FromSeconds(300));
            if (!r.Ok) { StatusLine = r.Err; State.Error("Presence", r.Err); return; }
            var d = NativeEngine.Parse<RpcReplaceResult>(r.Out);
            StatusLine = d?.Msg ?? "App ID replaced.";
            State.Ok("Presence", StatusLine);
            await StatusAsync();
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task Undo()
    {
        if (State.Install == null) return;
        IsLoading = true;
        try
        {
            var r = await State.Engine.RunAsync("engine.rpcid",
                new { op = "undo", exe = State.Install.Exe }, TimeSpan.FromSeconds(300));
            if (!r.Ok) { StatusLine = r.Err; State.Error("Presence", r.Err); return; }
            var d = NativeEngine.Parse<RpcReplaceResult>(r.Out);
            StatusLine = d?.Msg ?? "Restored the original app ID.";
            State.Ok("Presence", StatusLine);
            await StatusAsync();
        }
        finally { IsLoading = false; }
    }
}

public sealed class RpcFindResult
{
    [System.Text.Json.Serialization.JsonPropertyName("current")] public string Current { get; set; } = "";
    [System.Text.Json.Serialization.JsonPropertyName("msg")] public string Msg { get; set; } = "";
    [System.Text.Json.Serialization.JsonPropertyName("candidates")]
    public List<RpcCandidateDto> Candidates { get; set; } = new();
}

public sealed class RpcCandidateDto
{
    [System.Text.Json.Serialization.JsonPropertyName("id")] public string Id { get; set; } = "";
    [System.Text.Json.Serialization.JsonPropertyName("known")] public string Known { get; set; } = "";
    [System.Text.Json.Serialization.JsonPropertyName("date")] public string Date { get; set; } = "";
    [System.Text.Json.Serialization.JsonPropertyName("score")] public int Score { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("refs")] public int Refs { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("confident")] public bool Confident { get; set; }
}

public sealed class RpcStatusResult
{
    [System.Text.Json.Serialization.JsonPropertyName("patched")] public bool Patched { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("hasBackup")] public bool HasBackup { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("currentId")] public string CurrentId { get; set; } = "";
    [System.Text.Json.Serialization.JsonPropertyName("originalId")] public string OriginalId { get; set; } = "";
}

public sealed class RpcReplaceResult
{
    [System.Text.Json.Serialization.JsonPropertyName("current")] public string Current { get; set; } = "";
    [System.Text.Json.Serialization.JsonPropertyName("msg")] public string Msg { get; set; } = "";
}
