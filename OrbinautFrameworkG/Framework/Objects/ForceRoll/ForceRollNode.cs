using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Debug;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.ForceRoll;

[Tool]
[GameObject]
[EditorRedraw]
public sealed partial class ForceRollNode : Node2D, IDebugFramesProvider
{
    private ForceRollAxis _axis = ForceRollAxis.Horizontal;
    private SpriteFrames? _frames;

    [Export]
    public ForceRollAxis Axis
    {
        get => _axis;
        private set
        {
            _axis = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    private SpriteFrames? Frames
    {
        get => _frames;
        set
        {
            _frames = value;
            this.QueueRedrawInEditor();
        }
    }

    public SpriteFrames? DebugFrames => Frames;

    public Rect2 GetBoundingBox()
    {
        SpriteFrames? frames = Frames;
        Texture2D? texture = frames?.GetFrameTexture(Animator.DefaultAnimationName, 0);
        if (texture is null) return SpriteBounds.Empty(Position);

        float width = texture.GetWidth() * MathF.Abs(Scale.X);
        float height = texture.GetHeight() * MathF.Abs(Scale.Y);
        return new Rect2(Position.X - width * 0.5f, Position.Y - height * 0.5f, width, height);
    }

    public void ActivateSelf()
    {
        ActivateSelfCore();
        bool shouldBeVisible = Room.Current.GetPlayer(0) is { State: PlayerState.DebugMode };
        if (Visible == shouldBeVisible) return;

        Visible = shouldBeVisible;
        if (shouldBeVisible)
            QueueRedraw();
    }

    public void EarlyUpdatePost()
    {
        Room room = Room.Current;
        bool shouldBeVisible = room.GetPlayer(0) is { State: PlayerState.DebugMode };
        if (Visible != shouldBeVisible)
        {
            Visible = shouldBeVisible;
            if (shouldBeVisible)
                QueueRedraw();
        }

        ReadOnlySpan<PlayerNode> players = room.Players;
        if (players.IsEmpty) return;

        Rect2 bounds = GetBoundingBox();
        foreach (PlayerNode player in players)
            CheckPlayerCrossing(player, bounds);
    }

    public override void _Draw() => TiledSpriteDrawer.DrawTiled(this, Frames, 0, Scale);

    public override void _Ready()
    {
#if TOOLS
        if (Engine.IsEditorHint()) return;
#endif

        CullAction action = Room.Current.PlayerCount < 2 ? CullAction.Pause : CullAction.None;
        CreateCuller(action);
        Visible = false;
    }

    private void CheckPlayerCrossing(PlayerNode player, Rect2 bounds)
    {
        if (!player.IsInteractable || !HasPlayerCrossed(player, bounds)) return;

        ToggleForcedRoll(player);
    }

    private bool HasPlayerCrossed(PlayerNode player, Rect2 bounds)
    {
        if (Axis == ForceRollAxis.Horizontal)
        {
            float previousY = player.PreviousY;
            float y = player.Position.Y;
            float x = player.Position.X;

            if (x < MathF.Floor(bounds.Position.X) || x >= MathF.Floor(bounds.End.X)) return false;

            return (previousY < Position.Y && y >= Position.Y) || (previousY >= Position.Y && y < Position.Y);
        }

        float previousX = player.PreviousX;
        float positionX = player.Position.X;
        float positionY = player.Position.Y;

        if (positionY < MathF.Floor(bounds.Position.Y) || positionY >= MathF.Floor(bounds.End.Y)) return false;

        return (previousX < Position.X && positionX >= Position.X) ||
               (previousX >= Position.X && positionX < Position.X);
    }

    private static void ToggleForcedRoll(PlayerNode player)
    {
        if (!player.IsForcedRoll)
        {
            player.IsForcedRoll = true;
            player.Roll();
        }
        else
        {
            player.IsForcedRoll = false;
        }

        player.Action = PlayerAction.None;
        player.ResetGravity();
    }
}
