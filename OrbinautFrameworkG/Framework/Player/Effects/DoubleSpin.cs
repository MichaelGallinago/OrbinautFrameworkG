using Framework.Animations;
using Framework.Core;
using Framework.GameObjects;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Player.Effects;

[GameObject]
[AutoAnimate(1, 5)]
public sealed partial class DoubleSpin : AnimatedSprite2D
{
    private const int AttackTimer = 14;
    private const int LoopbackFrame = 5;
    private const int FrameDuration = 1;

    private int _attackTimer;

    public DoubleSpin()
    {
        MaxAllowedGameState = GameState.StopObjects;
    }

    public PlayerNode? Player { get; set; }

    public void EarlyUpdatePre()
    {
        PlayerNode? player = Player;
        if (player is null || !player.IsAlive)
        {
            if (player is not null && player.DoubleSpin == this)
                player.DoubleSpin = null;

            Destroy();
            return;
        }

        if (Game.Current.AdvanceBaseStep && --_attackTimer <= 0)
        {
            if (player.ShieldState == ShieldState.DoubleSpin)
                player.ShieldState = player.IsGrounded ? ShieldState.None : ShieldState.Disabled;

            if (player.DoubleSpin == this)
                player.DoubleSpin = null;

            Destroy();
            return;
        }

        if (Animator.Timer < 0)
            Visible = false;
    }

    public void LateUpdatePre()
    {
        PlayerNode? player = Player;
        if (player is null || !player.IsAlive) return;

        Position = new Vector2(player.Position.X, player.Position.Y);
        Scale = new Vector2(player.Facing, player.Scale.Y);
    }

    public override void _EnterTree()
    {
        EnterTreeCore();

        _attackTimer = AttackTimer;
    }

    public override void _ExitTree()
    {
        ExitTreeCore();
        if (Player is not null && Player.DoubleSpin == this)
            Player.DoubleSpin = null;
    }

    public void ResetState(float x, float y)
    {
        Position = new Vector2(x, y);
        ZAsRelative = true;
        ZIndex = 0;
        _attackTimer = AttackTimer;
        IsAlive = true;
        Visible = true;
        ActivateSelf();
        Room.Current.RegisterObject(this);

        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
            Animator.Start(frames, 0, LoopbackFrame, FrameDuration);
    }
}
