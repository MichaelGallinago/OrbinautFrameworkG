using Framework.Objects.Animals;
using Framework.Objects.Gui;
using Godot;

namespace Framework.Rooms;

/// <summary>
///     Stores per-room stage metadata, HUD references, and background scroll offsets.
/// </summary>
public sealed class StageMetadata
{
    public AudioStream? BgmTrack { get; set; }
    public string ZoneName { get; set; } = string.Empty;
    public int ActIndex { get; set; }
    public int ProgressFlag { get; set; }
    public string? NextStageScene { get; set; }
    public AnimalKind[] AnimalSet { get; set; } = [];
    public GuiHud? GuiHud { get; set; }
    public float BackgroundDistanceX { get; set; }
    public float BackgroundDistanceY { get; set; }
    public int BackgroundScrollX { get; set; }
    public int BackgroundScrollY { get; set; }

    /// <summary>
    ///     Resets all stage metadata and background scroll state for a newly loaded room.
    /// </summary>
    public void Reset()
    {
        BgmTrack = null;
        ZoneName = string.Empty;
        ActIndex = 0;
        ProgressFlag = 0;
        NextStageScene = null;
        AnimalSet = [];
        GuiHud = null;
        ResetBackgroundScroll();
    }

    /// <summary>
    ///     Zeros all parallax scroll distances and scroll counters.
    /// </summary>
    public void ResetBackgroundScroll()
    {
        BackgroundDistanceX = 0f;
        BackgroundDistanceY = 0f;
        BackgroundScrollX = 0;
        BackgroundScrollY = 0;
    }

    /// <summary>
    ///     Advances per-step background scroll counters by one base step.
    /// </summary>
    public void AdvanceBackgroundScroll()
    {
        BackgroundScrollX++;
        BackgroundScrollY++;
    }
}
