using Framework.Animations;
using Framework.GameObjects;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.StarPost;

[GameObject]
[AutoAnimate(0)]
public sealed partial class StarPostLamp : AnimatedSprite2D
{
    private const float AngleStep = 16f * MathG.AngleIncrement;
    private const float AngleMax = 2f * MathF.Tau;
    private const float RadiusPadding = 3f;
    private const int ActiveFrameDuration = 4;

    private float _angle;
    private float _radius;

    public StarPostLampState State { get; private set; }

    public void ActivateSelf()
    {
        ActivateSelfCore();
        SpawnPosition = Position;
    }

    public void EarlyUpdatePost()
    {
        if (State != StarPostLampState.Rotate) return;
        if (Game.Current is { AdvanceBaseStep: false }) return;

        if (_angle < AngleMax)
        {
            _angle = MathF.Min(_angle + AngleStep, AngleMax);
        }
        else
        {
            Activate();
            return;
        }

        Position = new Vector2(
            MathG.OscillateX(SpawnPosition.X, _angle + MathF.PI, _radius),
            MathG.OscillateY(SpawnPosition.Y + _radius, _angle + MathF.PI, _radius));
    }

    public override void _Ready()
    {
        ZAsRelative = true;
        ZIndex = 1;

        State = StarPostLampState.Idle;
        _angle = 0f;
        SpawnPosition = Position;

        Texture2D texture = SpriteFrames.GetFrameTexture(Animator.DefaultAnimationName, 0);
        _radius = texture.GetSize().Y * 0.5f + RadiusPadding;
    }

    /// <summary>
    ///     Resets the lamp to its idle state and spawn position.
    /// </summary>
    public void Reset()
    {
        State = StarPostLampState.Idle;
        _angle = 0f;
        Position = SpawnPosition;

        if (SpriteFrames is not null)
            Animator.Start(SpriteFrames, 0, 0, 0);
    }

    /// <summary>
    ///     Activates the lamp at its spawn position.
    /// </summary>
    public void Activate()
    {
        State = StarPostLampState.Active;
        Position = SpawnPosition;

        if (SpriteFrames is not null)
            Animator.Start(SpriteFrames, 0, 0, ActiveFrameDuration);
    }

    /// <summary>
    ///     Starts rotating the lamp around its pivot point.
    /// </summary>
    public void StartRotation()
    {
        State = StarPostLampState.Rotate;
        _angle = 0f;
    }
}
