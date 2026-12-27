using Framework.Animations;
using Framework.Collision;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Input;
using Framework.Objects.ExplosionDust;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Player.Collision;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.ItemBox;

[Tool]
[GameObject]
[Solid]
[Culler(CullAction.Reset)]
public sealed partial class ItemBoxNode : AnimatedSprite2D
{
    private const int OneUpBaseType = 9;
    private const int IdleFrameDuration = 2;
    private const int DestroyedLoopbackFrame = 2;
    private const int DestroyedFrameDuration = 3;
    private const int BounceMinDepth = 16;
    private const int CardVisibleCycle = 3;
    private const float BounceVelocityY = -1.5f;
    private const float CardOffsetY = 3f;
    private const float RumbleTime = 0.05f;

    private int _lastCardTextureType = -1;
    private float _velocityY;

    [Export] private SpriteFrames _destroyedFrames = null!;
    [Export] private AudioStream _destroySound = null!;
    [Export] private PackedScene _cardPrefab = null!;
    [Export] private ItemCard? _embeddedCard;

    public ItemBoxState State { get; private set; }

    public int Type => (int)ItemBoxType;

    /// <summary>
    ///     Item box frame set. Serialised via Godot; see Wiki/5.-Godot-Serialisation.md.
    /// </summary>
    [Export]
    public SpriteFrames BoxFrames { get; set; } = null!;

    [Export]
    public ItemBoxType ItemBoxType
    {
        get;
        set
        {
            if (field == value) return;
            field = value;

            if (!IsNodeReady()) return;
#if TOOLS
            if (Engine.IsEditorHint())
            {
                CallDeferred(MethodName.UpdateEditorPreview);
                return;
            }
#endif
            UpdateCard();
        }
    }

    [Export] private SpriteFrames CardFrames { get; set; } = null!;
    [Export] private Sprite2D CardSprite { get; set; } = null!;

    public void ReCreate()
    {
        ReCreateCore();
        State = ItemBoxState.Idle;
        _velocityY = 0f;
        _lastCardTextureType = -1;
        Animator.Start(BoxFrames, Math.Clamp(Type, 0, 1), 0, IdleFrameDuration);
        UpdateCard();
    }

    public void EarlyUpdatePost()
    {
        if (State == ItemBoxState.Destroyed) return;

        Game game = Game.Current;

        if (Type >= OneUpBaseType)
            ItemBoxType = (ItemBoxType)(OneUpBaseType + (int)game.Session.PlayerMain);

        Rect2 bounds = GetBoundingBox();
        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        for (var i = 0; i < players.Length; i++)
            if (TryInteractPlayer(game, players[i], i, bounds))
                break;

        if (State == ItemBoxState.Falling)
            UpdateFalling();

        UpdateCard();
    }

    public override void _Ready()
    {
#if TOOLS
        if (Engine.IsEditorHint())
        {
            UpdateEditorPreview();
            return;
        }
#endif
        if (_embeddedCard is not null && IsInstanceValid(_embeddedCard))
            _embeddedCard.DeactivateSelf();


        State = ItemBoxState.Idle;
        _velocityY = 0f;
        _lastCardTextureType = -1;

        Animator.Start(BoxFrames, Math.Clamp(Type, 0, 1), 0, IdleFrameDuration);

        CardSprite.UseParentMaterial = true;
        if (CardFrames is OriginSpriteFrames originCardFrames)
            CardSprite.Offset = originCardFrames.CenterOffset;

        UpdateCard();
    }

    private bool TryInteractPlayer(Game game, PlayerNode player, int playerIndex, Rect2 bounds)
    {
        var canDestroy = false;
        bool extraHitbox = player.IsExtraHitboxActive();

        if (player.OnObject != this &&
            playerIndex == 0 &&
            (player.IsTrueGlide() || player.Animation == PlayerAnimation.Spin || extraHitbox))
            canDestroy = true;

        if (PlayerCollision.CollisionPlayer(player, true,
                bounds.Position.X - 1f, bounds.Position.Y - 1f,
                bounds.End.X + 1f, bounds.End.Y + 1f))
        {
            if (player.VelocityY < 0f && !extraHitbox &&
                MathF.Floor(player.Position.Y) >= MathF.Floor(Position.Y) + BounceMinDepth)
            {
                player.VelocityY *= -1f;
                _velocityY = BounceVelocityY;
                State = ItemBoxState.Falling;
            }
            else if (canDestroy)
            {
                DestroyBox(game, player, playerIndex);
                return true;
            }
        }

        if (State < ItemBoxState.Falling && !canDestroy)
            Solid.Resolve(player, SolidType.ItemBox);

        return false;
    }

    private void DestroyBox(Game game, PlayerNode player, int playerIndex)
    {
        State = ItemBoxState.Destroyed;
        CardSprite.Visible = false;

        if (!player.IsGrounded)
            player.VelocityY *= -1f;

        ReleaseAllPlayers();

        Culler? culler = Culler;
        if (culler is not null && culler.Action != CullAction.Destroy)
            culler.Action = CullAction.Pause;

        Animator.Start(_destroyedFrames, 0, DestroyedLoopbackFrame, DestroyedFrameDuration);

        SpawnItemCard();

        Room.Current.SpawnObject<ExplosionDustNode>(Position.X, Position.Y);

        game.Audio?.PlaySfx(_destroySound);
        game.Input.SetRumble(playerIndex, RumbleTime, InputSystem.RumbleMedium);
    }

    private void ReleaseAllPlayers()
    {
        foreach (PlayerNode other in Room.Current.Players)
            other.ReleaseFromSolid(this);
    }

    private void SpawnItemCard()
    {
        Node? parent = GetParent();
        if (parent is not null && _embeddedCard is not null && IsInstanceValid(_embeddedCard))
        {
            ItemCard card = _embeddedCard;
            _embeddedCard = null;
            card.Reparent(parent);
            card.Position = new Vector2(Position.X, Position.Y - CardOffsetY);
            card.ZIndex = ZIndex + 1;
            card.Type = Type;
            card.ActivateSelf();
            return;
        }

        _embeddedCard = null;
        ItemCard spawned = Room.Current.SpawnObject<ItemCard>(
            _cardPrefab, Position.X, Position.Y - CardOffsetY, ZIndex + 1);
        spawned.Type = Type;
    }

    private void UpdateFalling()
    {
        float stepScale = Game.Current.StepScale;
        float nextVelocityY = _velocityY + Game.GlobalGravity * stepScale;

        float positionY = Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale);
        Position = new Vector2(Position.X, positionY);
        _velocityY = nextVelocityY;

        TileQuery? tileQuery = Room.Current.TileQuery;
        if (tileQuery is null) return;

        Rect2 bounds = GetBoundingBox();
        float floorDistance = tileQuery.CheckVertical(Position.X, bounds.End.Y - 1f, 1);

        if (floorDistance >= 0f) return;
        Position = new Vector2(Position.X, Position.Y + floorDistance);
        State = ItemBoxState.IdleLanded;
    }

    private void UpdateCard()
    {
        int frame = Animator.Frame;
        bool shouldBeVisible = State != ItemBoxState.Destroyed &&
                               Type > 0 &&
                               (frame + 1) % CardVisibleCycle != 0;

        if (CardSprite.Visible != shouldBeVisible)
            CardSprite.Visible = shouldBeVisible;

        if (!shouldBeVisible) return;

        ShaderMaterial? cardMaterial = Type >= OneUpBaseType ? StageDirector.PlayerPaletteMaterial : null;
        if (!ReferenceEquals(CardSprite.Material, cardMaterial))
            CardSprite.Material = cardMaterial;

        bool useParentMaterial = cardMaterial is null;
        if (CardSprite.UseParentMaterial != useParentMaterial)
            CardSprite.UseParentMaterial = useParentMaterial;

        if (_lastCardTextureType != Type &&
            CardFrames.HasAnimation(Animator.DefaultAnimationName) &&
            Type < CardFrames.GetFrameCount(Animator.DefaultAnimationName))
        {
            CardSprite.Texture = CardFrames.GetFrameTexture(Animator.DefaultAnimationName, Type);
            _lastCardTextureType = Type;
        }

        float x = Position.X;
        float y = Position.Y;
        CardSprite.Position = new Vector2(
            MathF.Floor(x) - x,
            MathF.Floor(y) - y - CardOffsetY * MathF.Sign(Scale.Y));
    }

#if TOOLS
    private void UpdateEditorPreview()
    {
        if (!Engine.IsEditorHint()) return;

        SpriteFrames = BoxFrames;
        Frame = ItemBoxType == ItemBoxType.Empty ? 0 : 1;

        if (CardFrames is OriginSpriteFrames originCard)
            CardSprite.Offset = originCard.CenterOffset;

        var typeInt = (int)ItemBoxType;
        if (typeInt > 0 &&
            CardFrames.HasAnimation(Animator.DefaultAnimationName) &&
            typeInt < CardFrames.GetFrameCount(Animator.DefaultAnimationName))
        {
            CardSprite.Texture = CardFrames.GetFrameTexture(Animator.DefaultAnimationName, typeInt);
            CardSprite.Position = new Vector2(0f, -CardOffsetY);
            CardSprite.Visible = true;
        }
        else
        {
            CardSprite.Visible = false;
        }
    }
#endif
}
