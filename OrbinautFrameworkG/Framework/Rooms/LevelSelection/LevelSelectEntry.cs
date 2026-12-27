using Godot;

namespace Framework.Rooms.LevelSelection;

[GlobalClass]
public sealed partial class LevelSelectEntry : Resource
{
    [Export] public int EntryIndex { get; set; }
    [Export(PropertyHint.File, "*.tscn")] public string ScenePath { get; set; } = string.Empty;
    [Export] public int IconFrame { get; set; }
}
