using Framework.Animations;
using Framework.Camera;
using Framework.Core;
using Framework.GameObjects;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Framework.Window;
using Godot;

namespace Framework.Objects.Gui;

[GameObject(GameState.StopAll)]
public sealed partial class GuiSave : Node2D
{
    public const int TotalLifetimeTicks = 60;
    private const int FrameStep = 3;
    private const int OffsetX = -20;
    private const int OffsetY = -16;

    private SpriteFrames? _frames;
    private Vector2 _lastIconPosition = new(float.NaN, float.NaN);

    [Export] private Sprite2D _icon = null!;
    [Export] private SpriteFrames _sonicFrames = null!;
    [Export] private SpriteFrames _tailsFrames = null!;
    [Export] private SpriteFrames _knucklesFrames = null!;
    [Export] private SpriteFrames _amyFrames = null!;

    /// <summary>
    ///     Current lifetime timer tick for the save indicator.
    /// </summary>
    public int Timer { get; set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        if (!game.AdvanceBaseStep) return;

        if (Timer >= TotalLifetimeTicks)
        {
            Game.PendingGuiSaveRemainingTicks = 0;
            Destroy();
            return;
        }

        if (Timer % FrameStep == 0)
            AdvanceFrame();

        Timer++;
    }

    public override void _Ready()
    {
        Game game = Game.Current;
        if (Room.HasCurrent)
        {
            List<IGameObject> objects = Room.Current.GetObjects();
            int count = objects.Count;
            for (var i = 0; i < count; i++)
                if (objects[i] is GuiSave { } other && !ReferenceEquals(other, this))
                    other.Destroy();
        }

        PlayerCharacter main = game.Session.PlayerMain;
        _frames = main switch
        {
            PlayerCharacter.Tails => _tailsFrames,
            PlayerCharacter.Knuckles => _knucklesFrames,
            PlayerCharacter.Amy => _amyFrames,
            _ => _sonicFrames
        };

        _icon.Texture = _frames?.GetFrameTexture(Animator.DefaultAnimationName, 0);
        UpdateIconPosition();
    }

    public override void _Process(double delta) => UpdateIconPosition();

    public override void _ExitTree()
    {
        if (Timer < TotalLifetimeTicks)
            Game.PendingGuiSaveRemainingTicks = TotalLifetimeTicks - Timer;
        else
            Game.PendingGuiSaveRemainingTicks = 0;

        ExitTreeCore();
    }

    private void UpdateIconPosition()
    {
        SafeAreaInsets safe = WindowManager.SafeAreaInsets;
        View? view = Room.GetCurrentLocalView();
        float x, y;
        if (view is { Visible: true })
        {
            x = view.FinalX + view.Width - safe.Right + OffsetX;
            y = view.FinalY + view.Height - safe.Bottom + OffsetY;
        }
        else
        {
            Vector2I resolution = WindowManager.Resolution;
            x = resolution.X - safe.Right + OffsetX;
            y = resolution.Y - safe.Bottom + OffsetY;
        }

        if (x.IsExactlyEqual(_lastIconPosition.X) && y.IsExactlyEqual(_lastIconPosition.Y)) return;

        _lastIconPosition = new Vector2(x, y);
        _icon.Position = _lastIconPosition;
    }

    private void AdvanceFrame()
    {
        if (_frames is null) return;

        int count = _frames.GetFrameCount(Animator.DefaultAnimationName);
        if (count <= 1) return;

        int frame = Timer / FrameStep % count;
        Texture2D? texture = _frames.GetFrameTexture(Animator.DefaultAnimationName, frame);
        if (texture is not null)
            _icon.Texture = texture;
    }
}
