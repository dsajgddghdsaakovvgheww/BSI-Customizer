namespace ForgeX.ViewModels;

public sealed class PlaceholderViewModel
{
    public string Title { get; }
    public string Description { get; }
    public string Reason { get; }
    public IReadOnlyList<string> Working { get; }
    public IReadOnlyList<string> Planned { get; }
    public string Status { get; } = "BACKEND UNAVAILABLE";

    public PlaceholderViewModel(string title, string description, string reason,
        IReadOnlyList<string> working, IReadOnlyList<string> planned)
    {
        Title = title;
        Description = description;
        Reason = reason;
        Working = working;
        Planned = planned;
    }
}
