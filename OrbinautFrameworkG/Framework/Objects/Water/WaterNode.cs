using Framework.Animations;
using Framework.Core;
using Framework.Deformation;
using Framework.GameObjects;
using Framework.Input;
using Framework.Palette;
using Framework.Player;
using Framework.Player.Debug;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Water;

[GameObject]
public sealed partial class WaterNode : Node2D, IDebugFramesProvider
{
    private const float OscillateRadius = 10f;
    private const float OscillateAngleOffset = MathG.QuarterCircle;
    private const float WaterRunSpeed = 7f;
    private const float WaterRunDeceleration = 0.046875f;
    private const float DefaultSegmentWidth = 64f;
    private const float SurfaceHalfHeight = 8f;
    private const float SurfaceHeight = 16f;
    private const int SurfaceAnimationDuration = 16;

    private int _lastFrame = -1;
    private SpriteFrames? _lastFrames;
    private bool _lastTiledVisible = true;
    private float _totalWidth;

    [Export] private Sprite2D _tiledSprite = null!;
    [Export] private PackedScene _waterTrailPrefab = null!;
    [Export] private bool _oscillate = true;
    [Export] private bool _alpha = true;
    [Export] private AnimatedSprite2D? _sprite;
    [Export] private SpriteFrames _alphaFrames = null!;
    [Export] private SpriteFrames _normalFrames = null!;
    public float CurrentLevel { get; set; }
    public float TargetLevel { get; set; }
    public float Velocity { get; set; }

    public SpriteFrames DebugFrames => _alphaFrames;

    public void ReCreate()
    {
        CurrentLevel = SpawnPosition.Y;
        TargetLevel = SpawnPosition.Y;
        Velocity = 0f;
    }

    public Rect2 GetSpriteRect() =>
        new(Position.X, Position.Y - SurfaceHalfHeight, _totalWidth, SurfaceHeight);

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        float levelStep = Velocity * game.StepScale;

        if (CurrentLevel < TargetLevel)
            CurrentLevel = MathF.Min(CurrentLevel + levelStep, TargetLevel);
        else if (CurrentLevel > TargetLevel)
            CurrentLevel = MathF.Max(CurrentLevel - levelStep, TargetLevel);

        float y = _oscillate
            ? MathG.OscillateY(CurrentLevel, game.OscillationAngle + OscillateAngleOffset, OscillateRadius)
            : CurrentLevel;

        Position = new Vector2(Position.X, y);

        Room.Current.WaterLevel = y;
        game.Deformation.Bound = y;
        game.Palette.PaletteBound = y;

        foreach (PlayerNode player in Room.Current.Players)
            UpdatePlayer(player, y, game);
    }

    public override void _Ready()
    {
        SetProcess(false);
        float scaleX = MathF.Abs(Scale.X);
        _totalWidth = scaleX > 1f ? scaleX * DefaultSegmentWidth : Room.Current.RoomWidth;
        Scale = Vector2.One;

        if (_sprite is not null)
            Animator = new Animator(_sprite);

        MaxAllowedGameState = GameState.StopObjects;

        CurrentLevel = SpawnPosition.Y;
        TargetLevel = SpawnPosition.Y;
        Velocity = 0f;

        SpriteFrames frames = _alpha ? _alphaFrames : _normalFrames;
        Animator?.Start(frames, 0, 0, SurfaceAnimationDuration);

        ConfigureTiledSprite();

        Game game = Game.Current;
        Room.Current.WaterLevel = SpawnPosition.Y;
        game.Deformation.Bound = SpawnPosition.Y;
        game.Palette.PaletteBound = SpawnPosition.Y;
        SyncRenderVisuals();
    }


    public override void _EnterTree()
    {
        EnterTreeCore();
        if (Room.HasCurrent)
            Room.Current.Water = this;
    }

    public override void _ExitTree()
    {
        if (Room.HasCurrent && Room.Current.Water == this)
        {
            Room.Current.Water = null;
            Room.Current.WaterLevel = null;
            if (Game.HasCurrent)
            {
                Game game = Game.Current;
                game.Deformation.Bound = DeformationSystem.DefaultBound;
                game.Palette.PaletteBound = PaletteSystem.DefaultBound;
            }
        }

        ExitTreeCore();
    }

    public void SyncRenderVisuals()
    {
        if (Animator is null) return;

        SpriteFrames? frames = Animator.Frames;
        int frame = Animator.Frame;
        if (frames is not null && (frames != _lastFrames || frame != _lastFrame))
        {
            _lastFrames = frames;
            _lastFrame = frame;
            _tiledSprite.Texture = frames.GetFrameTexture(Animator.DefaultAnimationName, frame);
        }

        bool visible = _alpha || !Game.HasCurrent || Game.Current.FrameCounter % 2 == 0;
        if (_lastTiledVisible == visible) return;

        _lastTiledVisible = visible;
        _tiledSprite.Visible = visible;
    }

    private void ConfigureTiledSprite()
    {
        _tiledSprite.Centered = false;
        _tiledSprite.Offset = new Vector2(0f, -SurfaceHalfHeight);
        _tiledSprite.Position = Vector2.Zero;
        _tiledSprite.TextureRepeat = TextureRepeatEnum.Enabled;
        _tiledSprite.RegionEnabled = true;
        _tiledSprite.RegionRect = new Rect2(0f, 0f, _totalWidth, SurfaceHeight);
        _tiledSprite.UseParentMaterial = true;
    }

    private void UpdatePlayer(PlayerNode player, float waterY, Game game)
    {
        float waterRunLevel = waterY - player.RadiusY;

        if (!player.RunOnWater)
        {
            if (player.VelocityY != 0f || !(MathF.Abs(player.VelocityX) >= WaterRunSpeed) ||
                !MathF.Floor(player.Position.Y).IsExactlyEqual(waterRunLevel)) return;

            player.RunOnWater = true;
            player.Facing = MathF.Sign(player.VelocityX);

            WaterTrail trail = Room.Current.SpawnObject<WaterTrail>(
                _waterTrailPrefab, player.Position.X, player.Position.Y + player.RadiusY);
            trail.Player = player;

            return;
        }

        if (player.InputPressActionAny())
        {
            PerformWaterSurfaceJump(player, game);
            return;
        }

        if (MathF.Floor(player.Position.Y) >= waterRunLevel && MathF.Abs(player.VelocityX) >= WaterRunSpeed)
        {
            MaintainWaterRun(player, waterRunLevel);
            return;
        }

        player.RunOnWater = false;
    }

    private static void PerformWaterSurfaceJump(PlayerNode player, Game game)
    {
        player.RunOnWater = false;

        if (player.IsJumping) return;

        player.RadiusX = player.RadiusXSpin;
        player.RadiusY = player.RadiusYSpin;
        player.IsJumping = true;
        player.IsGrounded = false;
        player.Animation = PlayerAnimation.Spin;
        player.VelocityY = player.JumpVelocity;

        game.Audio?.PlaySfx(player.Sounds.Jump);
    }

    private static void MaintainWaterRun(PlayerNode player, float waterRunLevel)
    {
        player.Position = new Vector2(player.Position.X, waterRunLevel);
        player.VelocityY = 0f;

        if (!player.IsGrounded && !player.InputPress.IsPressed(InputAction.Left) &&
            !player.InputPress.IsPressed(InputAction.Right))
            player.VelocityX -= WaterRunDeceleration * MathF.Sign(player.VelocityX) * player.StepScale;
    }
}
