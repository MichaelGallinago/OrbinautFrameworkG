using Framework.Animations;
using Framework.Core;
using Framework.GameObjects;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;
using StageDirector = Framework.Rooms.StageDirectors.StageDirector;

namespace Framework.Player.Effects;

[GameObject(GameState.StopObjects)]
public sealed partial class Tails : Node2D
{
    private const int IdleDuration = 8;
    private const int FlyDurationFast = 1;
    private const int FlyDurationSlow = 2;
    private const int BodyDuration = 4;
    private const int OffsetSpinDashX = 5;
    private const int OffsetBodyX = 7;
    private const int OffsetBodyY = 5;

    private int _tailOffsetX;
    private int _tailOffsetY;

    [Export] private SpriteFrames _idleFrames = null!;
    [Export] private SpriteFrames _flyFrames = null!;
    [Export] private SpriteFrames _bodyFrames = null!;

    public PlayerNode? Player { get; set; }

    [Export] public AnimatedSprite2D? Sprite { get; set; }

    public Animator CreateAnimator()
    {
        if (Animator is not null) return Animator;
        if (Sprite is null)
            throw new InvalidOperationException("Tails requires an exported Sprite node.");

        return Animator = new Animator(Sprite);
    }

    public void EarlyUpdatePost()
    {
        PlayerNode? player = Player;
        if (player is null || !player.IsAlive || player.PlayerType != PlayerCharacter.Tails)
        {
            Destroy();
            return;
        }

        if (player.State == PlayerState.DebugMode)
        {
            Visible = false;
            return;
        }

        _tailOffsetX = 0;
        _tailOffsetY = 0;

        Animator? animator = Animator;
        if (animator is null) return;

        UpdateAnimation(player, animator);
        UpdateRotationAndScale(player);
    }

    public void LateUpdatePre()
    {
        PlayerNode? player = Player;
        if (player is null || !player.IsAlive) return;

        if (ZAsRelative != player.ZAsRelative)
            ZAsRelative = player.ZAsRelative;

        int targetZIndex = player.ZIndex - 1;
        if (ZIndex != targetZIndex)
            ZIndex = targetZIndex;

        Position = new Vector2(
            player.Position.X + _tailOffsetX * Scale.X,
            player.Position.Y + _tailOffsetY);
    }

    public override void _EnterTree()
    {
        EnterTreeCore();
        if (StageDirector.PlayerPaletteMaterial is not null)
        {
            Material = StageDirector.PlayerPaletteMaterial;
            UseParentMaterial = false;
        }

        CreateAnimator().Start(_idleFrames, 0, 0, IdleDuration);
    }

    private void UpdateAnimation(PlayerNode player, Animator animator)
    {
        switch (player.Animation)
        {
            case PlayerAnimation.Idle:
            case PlayerAnimation.Wait:
            case PlayerAnimation.Duck:
            case PlayerAnimation.LookUp:
                Visible = true;

                if (animator.Frames != _idleFrames || animator.Duration == 0)
                    animator.Start(_idleFrames, 0, 0, IdleDuration);

                break;

            case PlayerAnimation.Fly:
            case PlayerAnimation.FlyTired:
                UpdateFlyAnimation(player, animator);
                break;

            case PlayerAnimation.Push:
            case PlayerAnimation.Skid:
            case PlayerAnimation.Spin:
            case PlayerAnimation.Grab:
            case PlayerAnimation.Balance:
            case PlayerAnimation.SpinDash:
                UpdateBodyAnimation(player, animator);
                break;

            default:
                Visible = false;
                break;
        }
    }

    private void UpdateFlyAnimation(PlayerNode player, Animator animator)
    {
        Visible = true;

        int duration = player.VelocityY < 0f && player.Animation != PlayerAnimation.FlyTired
            ? FlyDurationFast
            : FlyDurationSlow;

        if (animator.Frames != _flyFrames)
            animator.Start(_flyFrames, 0, 0, duration);
        else
            animator.Duration = duration;
    }

    private void UpdateBodyAnimation(PlayerNode player, Animator animator)
    {
        Visible = true;

        if (animator.Frames != _bodyFrames)
            animator.Start(_bodyFrames, 0, 0, BodyDuration);

        if (player.Animation is PlayerAnimation.SpinDash or PlayerAnimation.Grab)
        {
            _tailOffsetX = OffsetSpinDashX;
        }
        else if (player.Animation != PlayerAnimation.Spin)
        {
            _tailOffsetX = OffsetBodyX;
            _tailOffsetY = OffsetBodyY;
        }
    }

    private void UpdateRotationAndScale(PlayerNode player)
    {
        float angle;
        if (player.Animation != PlayerAnimation.Spin)
        {
            angle = 0f;
        }
        else if (player.IsGrounded)
        {
            angle = player.VisualAngle;
        }
        else
        {
            float x = player.Position.X;
            float y = player.Position.Y;
            angle = MathG.PointDirection(x, y, x + player.VelocityX, y + player.VelocityY);

            if (player.Scale.X < 0f)
                angle += MathF.PI;

            Game game = Game.Current;
            if (game.Rules.RotationMode == RotationMode.Classic)
                angle = MathF.Ceiling((angle - MathG.SixteenthCircle) / MathG.EighthCircle) * MathG.EighthCircle;
        }

        Rotation = -angle;

        Scale = player is { Animation: PlayerAnimation.Spin, IsGrounded: true }
            ? new Vector2(MathF.Sign(player.Speed), 1f)
            : new Vector2(player.Scale.X, 1f);
    }
}
