using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Collision;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Sol;

[GameObject]
[Culler(CullAction.None)]
[AutoAnimate(1)]
public sealed partial class SolFireball : AnimatedSprite2D
{
    private const int DefaultZIndex = -40;
    private const int FlipInterval = 8;

    private int _flipTimer;

    public float VelocityX { get; set; }

    public void ActivateSelf()
    {
        SyncHierarchyLayering();
        ActivateSelfCore();
        Visible = true;
        VelocityX = 0f;
        _flipTimer = 0;
        Animator.Start(SpriteFrames, 0, 0, 1);
    }

    public void EarlyUpdatePost()
    {
        float stepScale = Game.Current.StepScale;

        if (VelocityX != 0f)
            HurtPlayers();

        if (Game.Current.AdvanceBaseStep && ++_flipTimer == FlipInterval)
        {
            _flipTimer = 0;
            Scale = new Vector2(-Scale.X, Scale.Y);
        }

        Position = new Vector2(Position.X + VelocityX * stepScale, Position.Y);
    }

    public override void _Ready()
    {
        SyncHierarchyLayering();
    }

    /// <summary>
    ///     Applies top-level effective Z-index while embedded in a parent game object,
    ///     or restores relative Z-index under a layer.
    /// </summary>
    public void SyncHierarchyLayering()
    {
        if (GetParent() is CanvasItem parent and IGameObject)
        {
            TopLevel = true;
            ZAsRelative = false;
            ZIndex = parent.GetEffectiveZIndex();
            return;
        }

        TopLevel = false;
        ZAsRelative = true;
        ZIndex = DefaultZIndex;
    }

    public void HurtPlayers()
    {
        Game game = Game.Current;
        Rect2 bounds = GetBoundingBox();

        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        for (var i = 0; i < players.Length; i++)
        {
            if (game.Session.GetPlayerShield(i) == ShieldType.Fire) continue;

            PlayerNode player = players[i];
            if (PlayerCollision.CollisionPlayer(
                    player, false,
                    bounds.Position.X, bounds.Position.Y,
                    bounds.End.X, bounds.End.Y))
                player.Hurt(this);
        }
    }
}
