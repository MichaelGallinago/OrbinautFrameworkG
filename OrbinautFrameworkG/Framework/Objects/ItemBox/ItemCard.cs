using Framework.Animations;
using Framework.Audio;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Effects;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.ItemBox;

[Tool]
[GameObject]
public sealed partial class ItemCard : AnimatedSprite2D
{
    private const float StartVelocityY = -3f;
    private const float Gravity = 0.09375f;
    private const int IdleWait = 29;
    private const int ItemDuration = 1200;
    private const int SuperRingAmount = 10;
    private const int MaxRings = 999;
    private const int StarCount = 8;
    private const int OneUpBaseType = 9;
    private const int BgmChannel = 0;

    private int _type;
    private float _velocityY;
    private int _waitTimer;

    [Export] private AudioStream _ringRightSound = null!;
    [Export] private AudioStream _ringLeftSound = null!;
    [Export] private AudioStream _shieldSound = null!;
    [Export] private AudioStream _shieldBubbleSound = null!;
    [Export] private AudioStream _shieldFireSound = null!;
    [Export] private AudioStream _shieldLightningSound = null!;
    [Export] private AudioStream _extraLifeBgm = null!;
    [Export] private PackedScene _invincibilityStarPrefab = null!;
    [Export] private PackedScene _shieldPrefab = null!;

    public int Type
    {
        get => _type;
        set
        {
            _type = value;
            UpdateFrame();
        }
    }

    public ItemCardState State { get; private set; }

    public void ActivateSelf()
    {
        ActivateSelfCore();
        Visible = true;
        ResetCardState();
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        switch (State)
        {
            case ItemCardState.Move:
                if (_velocityY >= 0f)
                {
                    State = ItemCardState.Idle;
                    _waitTimer = IdleWait;
                    ApplyItem(game);
                }
                else
                {
                    float stepScale = game.StepScale;
                    float nextVelocityY = _velocityY + Gravity * stepScale;
                    Position = new Vector2(
                        Position.X,
                        Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale));
                    _velocityY = nextVelocityY;
                }

                break;

            case ItemCardState.Idle:
                if (game.AdvanceBaseStep && --_waitTimer == 0)
                    Destroy();
                break;
        }
    }

    public override void _EnterTree()
    {
        EnterTreeCore();
#if TOOLS
        if (Engine.IsEditorHint()) return;
#endif

        ResetCardState();
    }

    private void ResetCardState()
    {
        State = ItemCardState.Move;
        _waitTimer = 0;
        _velocityY = StartVelocityY;

        Animator.SetFrames(SpriteFrames);
        UpdateFrame();
    }

    private void UpdateFrame()
    {
        if (SpriteFrames is null) return;

        int count = SpriteFrames.GetFrameCount(Animator.DefaultAnimationName);
        if (count <= 0) return;

        int frame = Math.Clamp(_type, 0, count - 1);
        Animator.RestoreFrame(frame);

#if TOOLS
        if (Engine.IsEditorHint()) return;
#endif

        ShaderMaterial? cardMaterial = _type >= OneUpBaseType ? StageDirector.PlayerPaletteMaterial : null;
        if (!ReferenceEquals(Material, cardMaterial))
            Material = cardMaterial;

        bool useParentMaterial = cardMaterial is null;
        if (UseParentMaterial != useParentMaterial)
            UseParentMaterial = useParentMaterial;
    }

    private void ApplyItem(Game game)
    {
        PlayerNode? player = Room.Current.GetPlayer(0);
        if (player is null) return;

        ShieldType previousShield = game.Session.GetPlayerShield(0);

        switch ((ItemBoxType)Type)
        {
            case ItemBoxType.Empty: break;
            case ItemBoxType.Eggman: player.Hurt(this); break;
            case ItemBoxType.Shield: ApplyShield(game, ShieldType.Normal, _shieldSound); break;
            case ItemBoxType.FireShield: ApplyShield(game, ShieldType.Fire, _shieldFireSound); break;
            case ItemBoxType.LightningShield: ApplyShield(game, ShieldType.Lightning, _shieldLightningSound); break;
            case ItemBoxType.Invincibility: ApplyInvincibility(game, player); break;

            case ItemBoxType.SuperRing:
                game.Session.PlayerRings = Math.Min(game.Session.PlayerRings + SuperRingAmount, MaxRings);
                game.Audio?.PlayRing(_ringRightSound, _ringLeftSound);
                break;

            case ItemBoxType.SpeedShoes: ApplySpeedShoes(game, player); break;
            case ItemBoxType.BubbleShield: ApplyBubbleShield(game, player); break;

            default:
                if (Type >= OneUpBaseType)
                {
                    game.Session.LifeCount++;
                    game.Audio?.PlayJingle(_extraLifeBgm);
                }

                break;
        }

        ShieldType currentShield = game.Session.GetPlayerShield(0);
        if (currentShield == previousShield || currentShield == ShieldType.None) return;
        ReplaceShieldVisual(player);
    }

    private static void ApplyShield(Game game, ShieldType shieldType, AudioStream sound)
    {
        game.Session.SetPlayerShield(0, shieldType);
        game.Audio?.PlaySfx(sound);
    }

    private static void ApplySpeedShoes(Game game, PlayerNode player)
    {
        if (player.SuperTimer <= 0)
            game.Audio?.PlayBgm(player.Sounds.BgmHighSpeed);

        player.ItemSpeedTimer = ItemDuration;
    }

    private void ApplyBubbleShield(Game game, PlayerNode player)
    {
        AudioSystem? bubbleAudio = game.Audio;
        if (bubbleAudio is not null &&
            ReferenceEquals(bubbleAudio.GetBgmChannelStream(BgmChannel), player.Sounds.BgmDrowning))
            player.RestartBgm(game.Stage.BgmTrack);

        ApplyShield(game, ShieldType.Bubble, _shieldBubbleSound);
    }

    private void ApplyInvincibility(Game game, PlayerNode player)
    {
        if (player.SuperTimer > 0) return;

        if (player.ItemInvincibilityTimer == 0)
        {
            for (var i = 0; i < StarCount; i++)
            {
                InvincibilityStar star = Room.Current.SpawnObject<InvincibilityStar>(
                    _invincibilityStarPrefab,
                    Position.X, Position.Y);

                star.Player = player;
                star.StarIndex = i;
            }

            game.Audio?.PlayBgm(player.Sounds.BgmInvincibility);
        }

        player.ItemInvincibilityTimer = ItemDuration;
    }

    private void ReplaceShieldVisual(PlayerNode player)
    {
        if (player.Shield is { IsAlive: true } current)
            current.Destroy();

        Shield shield = Room.Current.SpawnObject<Shield>(_shieldPrefab, player.Position.X, player.Position.Y);
        shield.Attach(player);
    }
}
