using Framework.Animations;
using Framework.Camera;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Rooms;
using Framework.Utilities;
using Godot;
using StageDirector = Framework.Rooms.StageDirectors.StageDirector;

namespace Framework.Objects.Giganorbi;

[GameObject]
[Culler(CullAction.None)]
[AutoAnimate(6)]
public sealed partial class GiganorbiDefeated : AnimatedSprite2D
{
    private const float DefeatGravity = 0.21875f;
    private const float LaunchVelocityY = -3f;
    private const float ExplosionSpread = 63f;
    private const float ExplosionHalfSpread = 32f;
    private const int ExplosionInterval = 6;
    private const int DefeatDuration = 120;

    [Export] private AudioStream _explosionSound = null!;
    [Export] private PackedScene _explosionPrefab = null!;

    public int Timer { get; set; }
    public float VelocityY { get; private set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        float stepScale = game.StepScale;

        if (game.AdvanceBaseStep && game.FrameCounter % ExplosionInterval == 0)
        {
            float offsetX = GameRandom.NextSingle() * ExplosionSpread - ExplosionHalfSpread;
            float offsetY = GameRandom.NextSingle() * ExplosionSpread - ExplosionHalfSpread;
            Room.Current.SpawnObject<Explosion>(_explosionPrefab, Position.X + offsetX, Position.Y + offsetY);
            game.Audio?.PlaySfx(_explosionSound);
        }

        if (Timer < DefeatDuration)
        {
            if (!game.AdvanceBaseStep) return;

            Timer++;
            if (Timer != DefeatDuration) return;

            StartFlyAway(game);
        }

        float nextVelocityY = VelocityY + DefeatGravity * stepScale;
        Position = new Vector2(Position.X,
            Position.Y + MathG.StepDeltaLagging(VelocityY, nextVelocityY, stepScale));
        VelocityY = nextVelocityY;
    }

    public override void _Ready()
    {
        Timer = 0;
        VelocityY = 0f;
    }

    private void StartFlyAway(Game game)
    {
        StageDirector? stage = StageDirector.Current;
        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            stage?.RightBound[i] = Room.Current.RoomWidth;

            View? view = Room.Current.GetView(i);
            if (view is null || !view.Visible) continue;
            view.Data.RightBound = Room.Current.RoomWidth;
        }

        VelocityY = LaunchVelocityY;
        Culler?.Action = CullAction.Destroy;

        PlayerNode? mainPlayer = Room.Current.GetPlayer(0);
        if (mainPlayer is not null)
            mainPlayer.RestartBgm(game.Stage.BgmTrack);
    }
}
