using Framework.Animations;
using Framework.Camera;
using Framework.Core;
using Framework.GameObjects;
using Godot;

namespace Framework.Rooms.LevelSelection;

[GameObject]
public sealed partial class LevelSelectIcon : Node2D
{
    private const float OffsetX = 72f;
    private const float OffsetY = 77f;
    private const float IconDrawOffsetX = -16f;
    private const float IconDrawOffsetY = -13f;
    private const float BorderDrawOffsetX = -40f;
    private const float BorderDrawOffsetY = -25f;
    private const int SoundTestIconFrame = 1;

    private int _iconFrame;

    [Export] private LevelSelect? _levelSelect;
    [Export] private SpriteFrames _iconFrames = null!;
    [Export] private Texture2D _borderTexture = null!;

    public void LateUpdatePost() => UpdateIcon();

    public override void _Ready() => UpdateIcon();

    public override void _Draw()
    {
        Texture2D? iconTexture = _iconFrames.GetFrameTexture(Animator.DefaultAnimationName, _iconFrame);
        if (iconTexture is not null)
            DrawTexture(iconTexture, new Vector2(IconDrawOffsetX, IconDrawOffsetY));

        DrawTexture(_borderTexture, new Vector2(BorderDrawOffsetX, BorderDrawOffsetY));
    }

    private void UpdateIcon()
    {
        View? view = Room.GetCurrentLocalView();
        float viewWidth = view?.Width ?? AspectRatio.ReferenceResolution.X;
        float viewHeight = view?.Height ?? AspectRatio.ReferenceResolution.Y;
        Position = new Vector2(viewWidth * 0.5f + OffsetX, viewHeight * 0.5f + OffsetY);

        if (_levelSelect is null) return;

        int oldFrame = _iconFrame;
        _iconFrame = LevelSelect.LevelEntries[_levelSelect.SelectedEntry] != LevelSelectCatalog.SoundTestEntry
            ? _levelSelect.SelectedIconFrame
            : SoundTestIconFrame;

        if (_iconFrame != oldFrame) QueueRedraw();
    }
}
