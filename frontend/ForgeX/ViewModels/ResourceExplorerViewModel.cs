using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;
using ForgeX.Models;
using Microsoft.Win32;

namespace ForgeX.ViewModels;

public sealed partial class ResourceExplorerViewModel : PageViewModel
{
    private ScanResult? _scan;
    private string _lastLoadedPath = "";

    public ObservableCollection<ResourceEntry> Entries { get; } = new();
    public ICollectionView Filtered { get; }
    public ObservableCollection<string> PoolFilters { get; } = new() { "All pools" };
    public ObservableCollection<string> KindFilters { get; } = new() { "All kinds" };

    [ObservableProperty] private ResourceEntry? _selected;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string _activePool = "All pools";
    [ObservableProperty] private string _activeKind = "All kinds";
    [ObservableProperty] private string _editorText = "";
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private bool _isBinary;
    [ObservableProperty] private bool _editorEnabled;
    [ObservableProperty] private string _statusLine = "Scan the player to list its embedded resources.";
    [ObservableProperty] private string _resourcePath = "No resource selected";
    [ObservableProperty] private string _resourceKind = "—";
    [ObservableProperty] private string _resourceSize = "—";
    [ObservableProperty] private string _resourcePool = "—";
    [ObservableProperty] private string _resourceSlot = "—";
    [ObservableProperty] private string _resourceBudget = "—";
    [ObservableProperty] private string _countLabel = "No scan yet";
    [ObservableProperty] private string _searchInSource = "";
    [ObservableProperty] private string _verificationNote = "";

    public ResourceExplorerViewModel(AppState state) : base(state)
    {
        Filtered = CollectionViewSource.GetDefaultView(Entries);
        Filtered.Filter = FilterEntry;
    }

    private bool FilterEntry(object obj)
    {
        if (obj is not ResourceEntry e) return false;
        if (ActivePool != "All pools" && e.PoolLabel != ActivePool) return false;
        if (ActiveKind != "All kinds" && e.Kind != ActiveKind) return false;
        if (string.IsNullOrWhiteSpace(Search)) return true;
        return e.Path.Contains(Search, StringComparison.OrdinalIgnoreCase) ||
               e.Name.Contains(Search, StringComparison.OrdinalIgnoreCase) ||
               e.Kind.Contains(Search, StringComparison.OrdinalIgnoreCase);
    }

    partial void OnSearchChanged(string value) => Filtered.Refresh();
    partial void OnActivePoolChanged(string value) => Filtered.Refresh();
    partial void OnActiveKindChanged(string value) => Filtered.Refresh();

    protected override async Task LoadAsync()
    {
        if (State.Install == null) await State.RefreshInstallsAsync();
        if (Entries.Count == 0 && State.Install != null) await ScanAsync();
    }

    [RelayCommand]
    public async Task ScanAsync()
    {
        IsLoading = true;
        StatusLine = "Scanning RCC pools…";
        try
        {
            var scan = await State.ScanResourcesAsync();
            if (scan == null)
            {
                StatusLine = "Scan failed — see Logs for details.";
                return;
            }
            _scan = scan;
            Entries.Clear();
            foreach (var f in scan.Files) Entries.Add(f);

            PoolFilters.Clear();
            PoolFilters.Add("All pools");
            foreach (var p in scan.Pools.OrderBy(p => p.Index))
                PoolFilters.Add($"Pool {p.Index + 1}");

            KindFilters.Clear();
            KindFilters.Add("All kinds");
            foreach (var k in Entries.Select(e => e.Kind).Distinct().OrderBy(k => k))
                KindFilters.Add(k);

            CountLabel = $"{scan.Total} resources · {scan.Pools.Count} pools";
            StatusLine = $"Scanned {scan.Total} resources — select one to read it.";
            ActivePool = "All pools";
            ActiveKind = "All kinds";
            Selected = Entries.FirstOrDefault();
        }
        finally
        {
            IsLoading = false;
        }
    }

    partial void OnSelectedChanged(ResourceEntry? value)
    {
        if (value == null) return;
        ResourcePath = ":/" + value.LocationLabel;
        ResourceKind = value.Kind;
        ResourceSize = $"{value.Size} ({value.Bytes:N0} bytes)";
        ResourcePool = value.PoolLabel;
        ResourceSlot = value.SlotLabel;
        ResourceBudget = value.Budget > 0 ? value.Budget + "% of slot" : "—";
        VerificationNote = "";
        _ = LoadResourceAsync(value);
    }

    private async Task LoadResourceAsync(ResourceEntry entry)
    {
        if (IsDirty && _lastLoadedPath.Length > 0)
        {
            var keep = System.Windows.MessageBox.Show(
                "Discard unsaved changes in the editor?", "Unsaved changes",
                System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
            if (keep != System.Windows.MessageBoxResult.Yes)
            {
                Selected = Entries.FirstOrDefault(e => e.Path == _lastLoadedPath) ?? entry;
                return;
            }
        }
        if (State.Install == null) return;
        IsLoading = true;
        StatusLine = $"Reading {entry.Path}…";
        try
        {
            var r = await State.Engine.RunAsync("engine.resources",
                new { op = "read", exe = State.Install.Exe, arg = entry.Path }, TimeSpan.FromSeconds(180));
            if (!r.Ok)
            {
                IsBinary = true;
                EditorEnabled = false;
                EditorText = "";
                StatusLine = r.Err;
                State.Warn("Resources", r.Err);
                return;
            }
            var res = NativeEngine.Parse<ResourceReadResult>(r.Out);
            if (res == null)
            {
                StatusLine = "The resource result could not be parsed.";
                return;
            }
            if (res.Text != null)
            {
                EditorText = res.Text;
                IsBinary = false;
                EditorEnabled = entry.Editable;
            }
            else
            {
                EditorText = "";
                IsBinary = true;
                EditorEnabled = false;
            }
            _lastLoadedPath = entry.Path;
            IsDirty = false;
            StatusLine = res.Text != null
                ? $"{entry.Path} — {entry.Kind} · {(entry.Editable ? "editable text" : "read-only text")}"
                : $"{entry.Path} — binary resource, no inline editor.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    partial void OnEditorTextChanged(string value)
    {
        if (_lastLoadedPath.Length > 0 && EditorEnabled) IsDirty = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        if (Selected == null || !EditorEnabled) return;
        if (State.Install == null) return;
        if (State.PlayerRunning)
        {
            StatusLine = "Close the player (HD-Player.exe) before saving — the engine will refuse otherwise.";
            State.Warn("Resources", "Close the player before saving.");
            return;
        }
        var confirm = System.Windows.MessageBox.Show(
            $"Write {Selected.Path} back into HD-Player.exe?\n\nThe engine creates a backup and verifies the write.",
            "Save resource", System.Windows.MessageBoxButton.OKCancel, System.Windows.MessageBoxImage.Question);
        if (confirm != System.Windows.MessageBoxResult.OK) return;

        IsLoading = true;
        StatusLine = "Writing resource… approve the Windows prompt if it appears.";
        try
        {
            var r = await State.Engine.RunAsync("engine.resources",
                new { op = "write", exe = State.Install.Exe, arg = Selected.Path, text = EditorText },
                TimeSpan.FromSeconds(300));
            if (!r.Ok)
            {
                StatusLine = r.Err;
                State.Error("Resources", r.Err);
                return;
            }
            var w = NativeEngine.Parse<ResourceWriteResult>(r.Out);
            IsDirty = false;
            StatusLine = w?.Msg ?? "Resource saved and verified.";
            VerificationNote = w != null
                ? $"Verified · {w.Size:N0} bytes · backup: {w.Backup}"
                : "Saved and verified.";
            State.Ok("Resources", StatusLine);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void Revert()
    {
        if (Selected == null) return;
        IsDirty = false;
        _ = LoadResourceAsync(Selected);
    }

    [RelayCommand]
    private async Task Extract()
    {
        if (Selected == null || State.Install == null) return;
        var dlg = new SaveFileDialog
        {
            FileName = Selected.Name,
            Filter = "All files|*.*",
            Title = "Extract resource",
        };
        if (dlg.ShowDialog() != true) return;
        IsLoading = true;
        try
        {
            if (EditorEnabled && EditorText.Length > 0 && !IsBinary)
            {
                await File.WriteAllTextAsync(dlg.FileName, EditorText, new UTF8Encoding(false));
            }
            else
            {
                var r = await State.Engine.RunAsync("engine.resources",
                    new { op = "read", exe = State.Install.Exe, arg = Selected.Path });
                if (!r.Ok) { State.Error("Resources", r.Err); return; }
                var res = NativeEngine.Parse<ResourceReadResult>(r.Out);
                if (res?.B64 != null)
                    await File.WriteAllBytesAsync(dlg.FileName, Convert.FromBase64String(res.B64));
                else if (res?.Text != null)
                    await File.WriteAllTextAsync(dlg.FileName, res.Text, new UTF8Encoding(false));
                else { State.Warn("Resources", "Nothing to extract."); return; }
            }
            State.Ok("Resources", $"Extracted {Selected.Name} → {dlg.FileName}");
            StatusLine = "Extracted to " + dlg.FileName;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void CopyPath()
    {
        if (Selected == null) return;
        try { System.Windows.Clipboard.SetText(":/" + Selected.Path); }
        catch { }
        StatusLine = "Resource path copied.";
    }

    [RelayCommand]
    private void FindInSource()
    {
        StatusLine = string.IsNullOrWhiteSpace(SearchInSource)
            ? "Type a search term first."
            : "Use Ctrl+F inside the editor for in-source search.";
    }
}
