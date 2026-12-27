using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.SpiralPath;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class SpiralPathNode : Node2D
{
    public const int TotalWidth = 416;
    private const int MinSpeed = 6;
    private const int VerticalBound = 48;
    private const int OuterBoundPlain = 208;
    private const int InnerBoundPlain = 192;
    private const int OuterBoundSpiral = 192;
    private const int InnerBoundSpiral = 176;
    private const int CenterOffsetY = 16;
    private const int FlipStepWidth = 32;

    public static readonly int[] OffsetTable =
    [
        32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32,
        32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 31, 31,
        31, 31, 31, 31, 31, 31, 31, 31, 31, 31, 31, 31, 31, 30, 30, 30,
        30, 30, 30, 30, 30, 30, 29, 29, 29, 29, 29, 28, 28, 28, 28, 27,
        27, 27, 27, 26, 26, 26, 25, 25, 25, 24, 24, 24, 23, 23, 22, 22,
        21, 21, 20, 20, 19, 18, 18, 17, 16, 16, 15, 14, 14, 13, 12, 12,
        11, 10, 10, 9, 8, 8, 7, 6, 6, 5, 4, 4, 3, 2, 2, 1,
        0, -1, -2, -2, -3, -4, -4, -5, -6, -7, -7, -8, -9, -9, -10, -10,
        -11, -11, -12, -12, -13, -14, -14, -15, -15, -16, -16, -17, -17, -18, -18, -19,
        -19, -19, -20, -21, -21, -22, -22, -23, -23, -24, -24, -25, -25, -26, -26, -27,
        -27, -28, -28, -28, -29, -29, -30, -30, -30, -31, -31, -31, -32, -32, -32, -33,
        -33, -33, -33, -34, -34, -34, -35, -35, -35, -35, -35, -35, -35, -35, -36, -36,
        -36, -36, -36, -36, -36, -36, -36, -37, -37, -37, -37, -37, -37, -37, -37, -37,
        -37, -37, -37, -37, -37, -37, -37, -37, -37, -37, -37, -37, -37, -37, -37, -37,
        -37, -37, -37, -37, -36, -36, -36, -36, -36, -36, -36, -35, -35, -35, -35, -35,
        -35, -35, -35, -34, -34, -34, -33, -33, -33, -33, -32, -32, -32, -31, -31, -31,
        -30, -30, -30, -29, -29, -28, -28, -28, -27, -27, -26, -26, -25, -25, -24, -24,
        -23, -23, -22, -22, -21, -21, -20, -19, -19, -18, -18, -17, -16, -16, -15, -14,
        -14, -13, -12, -11, -11, -10, -9, -8, -7, -7, -6, -5, -4, -3, -2, -1,
        0, 1, 2, 3, 4, 5, 6, 7, 8, 8, 9, 10, 10, 11, 12, 13,
        13, 14, 14, 15, 15, 16, 16, 17, 17, 18, 18, 19, 19, 20, 20, 21,
        21, 22, 22, 23, 23, 24, 24, 24, 25, 25, 25, 25, 26, 26, 26, 26,
        27, 27, 27, 27, 28, 28, 28, 28, 28, 28, 29, 29, 29, 29, 29, 29,
        29, 30, 30, 30, 30, 30, 30, 30, 31, 31, 31, 31, 31, 31, 31, 31,
        31, 31, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32,
        32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32
    ];

    private static readonly int[] FlipFrameTable =
    [
        0, 2, 7, 13, 18, 24, 29, 35, 40, 46, 51, 57, 60
    ];

    public void ActivateSelf()
    {
        ActivateSelfCore();
        Visible = false;
    }

    public void EarlyUpdatePost()
    {
        foreach (PlayerNode player in Room.Current.Players)
            UpdatePlayer(player);
    }

    public override void _Ready()
    {
#if TOOLS
        if (Engine.IsEditorHint())
        {
            QueueRedraw();
            return;
        }
#endif

        Visible = false;
    }

    private void UpdatePlayer(PlayerNode player)
    {
        float speed = MathF.Abs(player.Speed);
        IGameObject? onObject = player.OnObject;

        if (onObject != this)
        {
            TryAttachPlayer(player, speed, onObject);
            return;
        }

        UpdateAttachedPlayer(player, speed);
    }

    private void TryAttachPlayer(PlayerNode player, float speed, IGameObject? onObject)
    {
        if (!player.IsGrounded || player.Action == PlayerAction.Dash || speed < MinSpeed) return;
        if (!player.IsInteractable) return;

        int boundOuter;
        int boundInner;

        if (onObject is SpiralPathNode)
        {
            boundOuter = OuterBoundSpiral;
            boundInner = InnerBoundSpiral;
        }
        else
        {
            boundOuter = OuterBoundPlain;
            boundInner = InnerBoundPlain;
        }

        int enterDistanceX = (int)MathF.Floor(player.Position.X) - (int)MathF.Floor(Position.X);
        int enterDistanceY = (int)MathF.Floor(player.Position.Y) - (int)MathF.Floor(Position.Y) - CenterOffsetY;

        if (MathF.Abs(enterDistanceY) >= VerticalBound) return;

        if (player.VelocityX < 0f)
        {
            if (enterDistanceX < boundInner || enterDistanceX > boundOuter) return;
        }
        else if (enterDistanceX < -boundOuter || enterDistanceX > -boundInner)
        {
            return;
        }

        AttachPlayerToPath(player);
    }

    private void UpdateAttachedPlayer(PlayerNode player, float speed)
    {
        int distanceX = (int)MathF.Floor(player.Position.X) - (int)MathF.Floor(Position.X) + TotalWidth / 2;

        if (distanceX < 0 || distanceX >= TotalWidth || !player.IsGrounded || speed < MinSpeed)
        {
            if (speed >= MinSpeed && player.Animation == PlayerAnimation.Flip)
                player.Animation = PlayerAnimation.Move;

            player.OnObject = null;
            return;
        }

        if (player.Animation == PlayerAnimation.Flip)
            UpdateFlipAnimationFrame(player, distanceX);

        float offsetY = OffsetTable[Math.Clamp(distanceX, 0, TotalWidth - 1)];
        float positionY = Position.Y + offsetY + player.RadiusYNormal - player.RadiusY;
        player.Position = new Vector2(player.Position.X, positionY);
    }

    private void AttachPlayerToPath(PlayerNode player)
    {
        player.Facing = MathF.Sign(player.VelocityX);
        player.Speed = player.VelocityX;
        player.VelocityY = 0f;
        player.Angle = 0f;
        player.OnObject = this;
        player.Action = PlayerAction.None;

        if (player.Animation != PlayerAnimation.Spin)
            player.Animation = PlayerAnimation.Flip;
    }

    private static void UpdateFlipAnimationFrame(PlayerNode player, int distanceX)
    {
        int frameIndex = distanceX / FlipStepWidth;

        if (player.Facing == -1)
            frameIndex = FlipFrameTable.Length - 1 - frameIndex;

        frameIndex = Math.Clamp(frameIndex, 0, FlipFrameTable.Length - 1);

        Animator? animator = player.Animator;
        if (animator is null || animator.Duration <= 0) return;

        animator.RestoreFrame(FlipFrameTable[frameIndex]);
        animator.Timer = animator.Duration;
    }
}
