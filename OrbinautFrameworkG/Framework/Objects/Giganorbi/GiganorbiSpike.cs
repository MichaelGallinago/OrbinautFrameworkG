using Framework.Animations;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Collision;
using Framework.Rooms;
using Framework.Utilities;
using Godot;
using PieceNode = Framework.Objects.Piece.PieceNode;

namespace Framework.Objects.Giganorbi;

[GameObject]
[AutoAnimate(0)]
public sealed partial class GiganorbiSpike : AnimatedSprite2D
{
    private const int FrontZIndex = -30;
    private const int BackZIndex = -50;
    private const int HurtDisabledFrame = 2;
    private const int PieceMinDelay = 20;
    private const int PieceMaxDelay = 100;
    private const int PieceSize = 48;
    private const int FlyDestroyTimer = 120;
    private const float PieceVelocityXRange = 5f;
    private const float PieceVelocityXOffset = 2.5f;
    private const float PieceVelocityYBase = -2.75f;
    private const float PieceVelocityYJitter = 0.5f;

    private int _flyTimer;

    public GiganspikeState State { get; set; } = GiganspikeState.Rotate;
    public GiganorbiNode? ParentBoss { get; set; }
    public float VelocityX { get; set; }
    public float VelocityY { get; set; }

    public void EarlyUpdatePost()
    {
        switch (State)
        {
            case GiganspikeState.Rotate: UpdateRotate(); break;
            case GiganspikeState.Launched: UpdateLaunched(Game.Current.StepScale); break;
        }
    }

    public override void _Ready()
    {
        State = GiganspikeState.Rotate;
    }

    private void UpdateRotate()
    {
        if (ParentBoss is not null && ParentBoss.IsAlive)
        {
            if (ParentBoss.BossInvincibilityFrames != 0)
            {
                Visible = Game.Current.FrameCounter % 2 != 0;
            }
            else
            {
                Visible = true;
                HurtPlayers();
            }

            float deltaX = ParentBoss.Position.X - Position.X;
            float deltaY = ParentBoss.Position.Y - Position.Y;
            float angle = MathG.GetVectorRounded(deltaX, deltaY);
            int targetZIndex = BackZIndex;

            switch (angle)
            {
                case >= MathG.QuarterCircle and <= MathG.ThreeQuarterCircle:
                    Animator.Clear(0);
                    targetZIndex = FrontZIndex;
                    break;
                case >= MathG.EighthCircle and <= MathG.SevenEighthCircle:
                    Animator.Clear(1);
                    break;
                default:
                    Animator.Clear(HurtDisabledFrame);
                    break;
            }

            ZIndex = targetZIndex;
            return;
        }

        float velocityX = GameRandom.NextSingle() * PieceVelocityXRange - PieceVelocityXOffset;
        float velocityY = PieceVelocityYBase - GameRandom.NextSingle() * PieceVelocityYJitter;
        int delay = GameRandom.Range(PieceMinDelay, PieceMaxDelay);

        PieceNode piece = Room.Current.SpawnObject<PieceNode>(Position.X, Position.Y, ZIndex);
        piece.SetPiece(
            SpriteFrames, Animator.Frame,
            0, 0,
            PieceSize, PieceSize,
            velocityX, velocityY, delay,
            false, false, true);

        Destroy();
    }

    private void UpdateLaunched(float stepScale)
    {
        if (Game.Current.AdvanceBaseStep)
            _flyTimer++;
        if (_flyTimer > FlyDestroyTimer && !IsDrawn())
        {
            Destroy();
            return;
        }

        HurtPlayers();
        Position = new Vector2(
            Position.X + VelocityX * stepScale,
            Position.Y + VelocityY * stepScale);
    }

    private void HurtPlayers()
    {
        if (Animator.Frame == HurtDisabledFrame) return;

        Rect2 bounds = GetBoundingBox();
        foreach (PlayerNode player in Room.Current.Players)
        {
            if (player.IsInvincible()) continue;

            if (PlayerCollision.CollisionPlayer(player, false,
                    bounds.Position.X, bounds.Position.Y,
                    bounds.End.X, bounds.End.Y))
                player.Hurt(this);
        }
    }
}
