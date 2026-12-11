using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ForgeX.ViewModels;

public sealed partial class NavItem : ObservableObject
{
    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Icon { get; init; } = "";
    public string? Badge { get; init; }
    public object Page { get; init; } = null!;

    [ObservableProperty] private bool _isSelected;
}

public sealed class NavSection
{
    public string Title { get; init; } = "";
    public ObservableCollection<NavItem> Items { get; } = new();
}
