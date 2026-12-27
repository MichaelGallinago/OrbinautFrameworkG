namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Represents a category in the developer navigation menu.
/// </summary>
public sealed class MenuCategory(string title, params ReadOnlySpan<string> entries)
{
    public string Title { get; } = title;
    public int ParentId { get; set; }
    public int SavedOptionId { get; set; }
    public List<string> Entries { get; } = [.. entries];
}
