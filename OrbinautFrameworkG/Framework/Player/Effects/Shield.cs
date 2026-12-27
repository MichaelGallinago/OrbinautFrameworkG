using Framework.Animations;
using Framework.GameObjects;
using Framework.Player.Debug;
using Framework.Player.Enums;
using Godot;

namespace Framework.Player.Effects;

[GameObject]
public sealed partial class Shield : AnimatedSprite2D, IDebugFramesProvider
{
    private const int NormalZIndex = -10;
    private const int FireBackZIndex = -30;
    private const int FrameDuration = 2;
    private const int BubbleDropLoopback = 3;
    private const int BubbleDropDuration = 6;
    private const int BubbleBounceLoopback = 2;
    private const int BubbleBounceDuration = 6;
    private const int FireDashStartLoopback = 11;
    private const int FireDashDuration = 2;
    private const int LightningBurstFrame = 21;
    private const int LightningTailFrame = 39;

    private PlayerNode? _player;
    private bool _started;

    [Export] private SpriteFrames _alphaFrames = null!;
    [Export] private SpriteFrames _bubbleFrames = null!;
    [Export] private SpriteFrames _bubbleDropFrames = null!;
    [Export] private SpriteFrames _bubbleBounceFrames = null!;
    [Export] private SpriteFrames _fireFrames = null!;
    [Export] private SpriteFrames _fireDashFrames = null!;
    [Export] private SpriteFrames _lightningFrames = null!;

    public PlayerNode? Player
    {
        get => _player;
        set
        {
            if (ReferenceEquals(_player, value)) return;

            if (_player is not null && ReferenceEquals(_player.Shield, this))
                _player.Shield = null;

            _player = value;
            value?.Shield = this;
        }
    }

    public SpriteFrames DebugFrames => _alphaFrames;

    public void EarlyUpdatePre()
    {
        PlayerNode? player = Player;
        Game game = Game.Current;
        if (player is null || !player.IsAlive)
        {
            Destroy();
            return;
        }

        ShieldType shield = game.Session.GetPlayerShield(player.PlayerIndex);
        if (shield == ShieldType.None)
        {
            Destroy();
            return;
        }

        if (!_started)
            InitializeVisual(shield);

        UpdateShieldVisual(Animator, shield);
    }

    public void LateUpdatePre()
    {
        PlayerNode? player = Player;
        if (player is null || !player.IsAlive) return;

        Position = player.Position;
        Scale = new Vector2(player.Facing, player.Scale.Y);
    }

    public void LateUpdatePost()
    {
        PlayerNode? player = Player;
        Visible = player is { IsAlive: true, SuperTimer: <= 0, ItemInvincibilityTimer: <= 0 } &&
                  player.State != PlayerState.Death;
    }

    public override void _ExitTree()
    {
        if (_player is not null && ReferenceEquals(_player.Shield, this))
            _player.Shield = null;

        ExitTreeCore();
    }

    public void Attach(PlayerNode player)
    {
        Player = player;
        if (!IsInsideTree() || !Game.HasCurrent) return;

        ShieldType shield = Game.Current.Session.GetPlayerShield(player.PlayerIndex);
        if (shield == ShieldType.None) return;

        InitializeVisual(shield);
    }

    public void BubbleShieldDropAnimation() =>
        Animator.Start(_bubbleDropFrames, 0, BubbleDropLoopback, BubbleDropDuration);

    public void BubbleShieldBounceAnimation() =>
        Animator.Start(_bubbleBounceFrames, 0, BubbleBounceLoopback, BubbleBounceDuration);

    public void FireShieldDashAnimation()
    {
        if (Animator.Frames != _fireDashFrames)
            Animator.Start(_fireDashFrames, 0, FireDashStartLoopback, FireDashDuration);
        else
            Animator.Restart();

        ZIndex = NormalZIndex;
    }

    private void UpdateShieldVisual(Animator animator, ShieldType shield)
    {
        switch (shield)
        {
            case ShieldType.Normal: ZIndex = NormalZIndex; break;

            case ShieldType.Bubble:
                if (animator.Frames != _bubbleFrames && animator.Timer < 0)
                    BubbleShieldAnimation();

                ZIndex = NormalZIndex;
                break;

            case ShieldType.Fire:
                if (animator.Frames != _fireDashFrames)
                {
                    if (animator.Timer == animator.Duration)
                        ZIndex = animator.Frame % 2 == 0 ? FireBackZIndex : NormalZIndex;
                }
                else if (animator.Timer < 0)
                {
                    ResetFireShieldDash();
                }

                break;

            case ShieldType.Lightning:
                if (animator.Timer == animator.Duration)
                {
                    if (animator.Frame == LightningBurstFrame)
                        ZIndex = FireBackZIndex;
                    else if (animator.Frame is 0 or LightningTailFrame)
                        ZIndex = NormalZIndex;
                }

                break;
        }
    }

    private void InitializeVisual(ShieldType shield)
    {
        _started = true;
        StartShieldAnimation(Animator, shield);
        ZIndex = shield == ShieldType.Fire ? FireBackZIndex : NormalZIndex;
    }

    private void StartShieldAnimation(Animator animator, ShieldType shield)
    {
        switch (shield)
        {
            case ShieldType.Normal:
                animator.Start(_alphaFrames, 0, 0, FrameDuration);
                break;

            case ShieldType.Bubble:
                StartBubbleShieldAnimation(animator);
                break;

            case ShieldType.Fire:
                StartFireShieldAnimation(animator);
                break;

            case ShieldType.Lightning:
                animator.Start(_lightningFrames, 0, 0, FrameDuration);
                break;
        }
    }

    private void BubbleShieldAnimation() => StartBubbleShieldAnimation(Animator);

    private void StartBubbleShieldAnimation(Animator animator) =>
        animator.Start(_bubbleFrames, 0, 0, FrameDuration);

    private void FireShieldAnimation() => StartFireShieldAnimation(Animator);

    private void StartFireShieldAnimation(Animator animator) =>
        animator.Start(_fireFrames, 0, 0, FrameDuration);

    private void ResetFireShieldDash()
    {
        FireShieldAnimation();

        PlayerNode? player = Player;
        if (player is null) return;

        if (player.ShieldState == ShieldState.Active)
            player.ShieldState = ShieldState.Disabled;

        player.AirLockFlag = false;
    }
}
