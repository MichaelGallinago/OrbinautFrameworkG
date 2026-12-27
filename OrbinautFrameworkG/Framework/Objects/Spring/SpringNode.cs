using Framework.Culling;
using Framework.GameObjects;
using Framework.Input;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Spring;

[GameObject]
[Solid]
[Culler(CullAction.Pause)]
public sealed partial class SpringNode : AnimatedSprite2D
{
    private const int LaunchStartFrame = 1;
    private const int LaunchLoopbackFrame = 9;
    private const int LaunchFrameDuration = 1;
    private const int GroundLockTimer = 16;
    private const int ExtendedFlipForceThreshold = 10;
    private const float PlayerPushOffset = 8f;
    private const float HorizontalReach = 40f;
    private const float VerticalReach = 24f;
    private const float RumbleTime = 0.20f;
    private const float DiagonalSineFactor = 0.70710678f;
    private const float DiagonalTriggerOffsetX = 4f;

    private static readonly float[] DiagonalSolidOffsets =
    [
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        2, 2,
        4, 4,
        6, 6,
        8, 8,
        10, 10,
        12, 12,
        14, 14,
        16, 16,
        18, 18, 20
    ];


    [Export] private SpriteFrames? _horizontalYellowFrames;
    [Export] private SpriteFrames? _horizontalRedFrames;
    [Export] private SpriteFrames? _verticalYellowFrames;
    [Export] private SpriteFrames? _verticalRedFrames;
    [Export] private SpriteFrames? _diagonalYellowFrames;
    [Export] private SpriteFrames? _diagonalRedFrames;


    [Export] public AudioStream Sound { get; private set; } = null!;
    [Export] public SpringKind Kind { get; set; } = SpringKind.Horizontal;
    [Export] public SpringColor Color { get; set; } = SpringColor.Yellow;
    [Export] public int LaunchForce { get; set; } = 10;
    [Export] public PlayerAnimation BounceAnimation { get; set; } = PlayerAnimation.Bounce;
    [Export] public bool UseSine { get; set; }

    public void ReCreate()
    {
        ReCreateCore();
        Solid.Offsets = Kind == SpringKind.Diagonal ? DiagonalSolidOffsets : [];
        if (SpriteFrames is not null)
            Animator.Start(SpriteFrames, 0, 0, 0);
        else
            Animator.Clear(0);
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (Animator.Timer < 0)
            Animator.Clear(0);

        foreach (PlayerNode player in Room.Current.Players)
            UpdatePlayer(game, player);
    }

    public override void _Ready()
    {
        SpriteFrames ??= GetDefaultFrames();
        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
        {
            if (frames is OriginSpriteFrames origin)
                Offset = origin.CenterOffset;
            Animator.Start(frames, 0, 0, 0);
        }

        if (Kind == SpringKind.Diagonal)
            Solid.Offsets = DiagonalSolidOffsets;
    }

    public void ApplyFrames()
    {
        SpriteFrames = GetDefaultFrames();
        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
        {
            if (frames is OriginSpriteFrames origin)
                Offset = origin.CenterOffset;
            Animator.Start(frames, 0, 0, 0);
        }

        Solid.Offsets = Kind == SpringKind.Diagonal ? DiagonalSolidOffsets : [];
    }

    private void UpdatePlayer(Game game, PlayerNode player)
    {
        switch (Kind)
        {
            case SpringKind.Horizontal: UpdateHorizontal(game, player); break;
            case SpringKind.Vertical: UpdateVertical(game, player); break;
            default: UpdateDiagonal(game, player); break;
        }
    }

    private SpriteFrames? GetDefaultFrames() => (Kind, Color) switch
    {
        (SpringKind.Horizontal, SpringColor.Yellow) => _horizontalYellowFrames ?? SpriteFrames,
        (SpringKind.Horizontal, SpringColor.Red) => _horizontalRedFrames ?? SpriteFrames,
        (SpringKind.Vertical, SpringColor.Yellow) => _verticalYellowFrames ?? SpriteFrames,
        (SpringKind.Vertical, SpringColor.Red) => _verticalRedFrames ?? SpriteFrames,
        (SpringKind.Diagonal, SpringColor.Yellow) => _diagonalYellowFrames ?? SpriteFrames,
        _ => _diagonalRedFrames ?? SpriteFrames
    };

    private void UpdateHorizontal(Game game, PlayerNode player)
    {
        SolidTouch touchSide = Scale.X >= 0f ? SolidTouch.Right : SolidTouch.Left;

        Solid.Resolve(player, SolidType.Full);

        if (Animator.Frame != 0 || !player.IsGrounded) return;

        if (Solid.Touch[player.PlayerIndex] != touchSide && !IsWithinHorizontalTriggerRange(player)) return;

        player.Position = new Vector2(player.Position.X - Scale.X * PlayerPushOffset, player.Position.Y);
        player.Facing = MathF.Sign(Scale.X);
        player.VelocityX = Scale.X * LaunchForce;
        player.Speed = player.VelocityX;
        player.GroundLockTimer = GroundLockTimer;
        player.Action = PlayerAction.None;

        Trigger(game, player.PlayerIndex);
    }

    private bool IsWithinHorizontalTriggerRange(PlayerNode player)
    {
        if (MathF.Sign(player.VelocityX) != MathF.Sign(Scale.X) && player.VelocityX != 0f) return false;

        var playerX = (int)MathF.Floor(player.Position.X);
        var playerY = (int)MathF.Floor(player.Position.Y);
        var thisY = (int)MathF.Floor(Position.Y);

        if (playerY < thisY - VerticalReach || playerY >= thisY + VerticalReach) return false;

        var leftBound = (int)MathF.Floor(Position.X);
        int rightBound = leftBound;

        if (Scale.X < 0f)
            leftBound -= (int)HorizontalReach;
        else
            rightBound += (int)HorizontalReach;

        return playerX >= leftBound && playerX < rightBound;
    }

    private void UpdateVertical(Game game, PlayerNode player)
    {
        SolidTouch touchSide = Scale.Y >= 0f ? SolidTouch.Top : SolidTouch.Bottom;
        PlayerAnimation previousAnimation = player.Animation;

        Solid.Resolve(player, SolidType.FullClearPlayer);

        if (Animator.Frame != 0 || Solid.Touch[player.PlayerIndex] != touchSide) return;

        if (Scale.Y >= 0f)
            ApplyBounceAnimation(player, previousAnimation);
        else
            player.VelocityX = 0f;

        player.Position = new Vector2(player.Position.X, player.Position.Y + Scale.Y * PlayerPushOffset);
        player.VelocityY = -Scale.Y * LaunchForce;
        player.ResetSubstate();

        Trigger(game, player.PlayerIndex);
    }

    private void UpdateDiagonal(Game game, PlayerNode player)
    {
        SolidTouch touchSide = Scale.Y >= 0f ? SolidTouch.Top : SolidTouch.Bottom;
        PlayerAnimation previousAnimation = player.Animation;

        Solid.Resolve(player, SolidType.FullClearPlayer);

        if (Animator.Frame != 0 || Solid.Touch[player.PlayerIndex] != touchSide) return;

        if (Scale.X * (MathF.Floor(player.Position.X) - MathF.Floor(Position.X) + DiagonalTriggerOffsetX * Scale.X) <
            0f)
            return;

        if (Scale.Y >= 0f)
            ApplyBounceAnimation(player, previousAnimation);

        float resultForce = UseSine ? LaunchForce * DiagonalSineFactor : LaunchForce;

        player.Position = new Vector2(player.Position.X, player.Position.Y + Scale.Y * PlayerPushOffset);
        player.Facing = MathF.Sign(Scale.X);
        player.VelocityX = resultForce * Scale.X;
        player.VelocityY = -resultForce * Scale.Y;
        player.ResetSubstate();

        Trigger(game, player.PlayerIndex);
    }

    private void ApplyBounceAnimation(PlayerNode player, PlayerAnimation previousAnimation)
    {
        if (previousAnimation == BounceAnimation || previousAnimation == PlayerAnimation.FlipExtended)
            player.Animator?.Restart();

        player.Animation = BounceAnimation == PlayerAnimation.Flip
            ? LaunchForce > ExtendedFlipForceThreshold ? PlayerAnimation.FlipExtended : PlayerAnimation.Flip
            : BounceAnimation;
    }

    private void Trigger(Game game, int playerIndex)
    {
        SpriteFrames? frames = SpriteFrames ?? GetDefaultFrames();
        if (frames is not null)
            Animator.Start(frames, LaunchStartFrame, LaunchLoopbackFrame, LaunchFrameDuration);

        game.Audio?.PlaySfx(Sound);

        game.Input.SetRumble(playerIndex, RumbleTime, InputSystem.RumbleLight);
    }
}
