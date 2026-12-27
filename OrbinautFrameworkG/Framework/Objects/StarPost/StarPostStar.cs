using Framework.Fade;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Collision;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.StarPost;

[GameObject]
public sealed partial class StarPostStar : AnimatedSprite2D
{
    private const int TimerMax = 512;
    private const int RadiusGrowUntil = 128;
    private const int RadiusShrinkFrom = 384;
    private const int CollisionFrom = 128;
    private const int AnimationDuration = 2;
    private const float RadiusStep = 0.25f;
    private const float AngleSpeed = 9f * MathG.AngleIncrement;
    private const float WobbleSpeed = 2f * MathG.AngleIncrement;
    private const float OrbitRadiusScale = 1f;
    private const float OrbitWobbleScale = 0.375f;
    private const float OrbitVerticalScale = 0.25f;

    private float _radius;
    private int _timer;
    private bool _transitionFlag;

    public StarPostNode? OwnerPost { get; set; }
    public int StarIndex { get; set; }

    public void ActivateSelf()
    {
        ActivateSelfCore();
        SpawnPosition = Position;
        Visible = true;
        _timer = 0;
        _radius = 0f;
        _transitionFlag = false;
        if (SpriteFrames is not null)
            Animator.Start(SpriteFrames, 0, 0, AnimationDuration);
    }

    public void Destroy()
    {
        OwnerPost?.NotifyStarDestroyed(this);
        OwnerPost = null;
        DestroyCore();
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (_timer >= TimerMax)
        {
            Destroy();
            return;
        }

        if (game.AdvanceBaseStep)
            UpdateOrbitRadius();

        if (_timer >= CollisionFrom && !_transitionFlag)
            CheckBonusStageTrigger(game);

        if (!game.AdvanceBaseStep) return;

        UpdateOrbitPosition();
    }

    public override void _Ready()
    {
        ZAsRelative = true;

        _timer = 0;
        _radius = 0f;
        _transitionFlag = false;

        Animator.Start(SpriteFrames, 0, 0, AnimationDuration);
    }

    private void UpdateOrbitRadius()
    {
        switch (_timer)
        {
            case >= RadiusShrinkFrom: _radius -= RadiusStep; break;
            case < RadiusGrowUntil: _radius += RadiusStep; break;
        }
    }

    private void CheckBonusStageTrigger(Game game)
    {
        PlayerNode? player = Room.Current.GetPlayer(0);
        if (player is null) return;

        Rect2 boundingBox = GetBoundingBox();
        if (!PlayerCollision.CollisionPlayer(
                player, false,
                boundingBox.Position.X, boundingBox.Position.Y,
                boundingBox.End.X, boundingBox.End.Y)) return;

        _transitionFlag = true;
        game.Audio?.StopBgm(1f);
        game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeToBonusStage);
    }

    private void UpdateOrbitPosition()
    {
        _timer++;

        float floorRadius = MathF.Floor(_radius);
        float angle = MathG.QuarterCircle * StarIndex + _timer * AngleSpeed;
        (float sinAngle, float cosAngle) = MathG.SinCos(angle);

        float distanceX = sinAngle * OrbitRadiusScale * floorRadius;
        float distanceY = (cosAngle * OrbitRadiusScale * OrbitVerticalScale +
                           sinAngle * MathG.Sin(_timer * WobbleSpeed) * OrbitWobbleScale) * floorRadius;

        Position = new Vector2(
            MathF.Round(SpawnPosition.X + distanceX),
            MathF.Round(SpawnPosition.Y + distanceY));
    }

    private static bool OnFadeToBonusStage()
    {
        Game game = Game.Current;

        if (game.IsBgmPlaying()) return false;

        game.ChangeScene(game.Catalog.BonusStageScene);
        return true;
    }
}
