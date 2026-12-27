using Framework.Animations;
using Framework.Core;
using Framework.GameObjects;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Effects;

[GameObject]
[AutoAnimate]
public sealed partial class InvincibilityStar : AnimatedSprite2D
{
    private const float AngleStep = 32f * MathG.AngleIncrement;
    private const float AngleOffsetStep = 8f * MathG.AngleIncrement;
    private const int OrbitDistance = 16;
    private const int PrimaryCycleLength = 12;
    private const int SecondaryCycleLength = 10;
    private const int PrimaryHalfOffset = 6;
    private const int SecondaryHalfOffset = 5;

    private static readonly byte[] FrameTable1 =
    [
        0, 0, 1, 2, 3, 4, 5, 4, 3, 2, 1, 0,
        0, 0, 1, 2, 3, 4, 5, 4, 3, 2, 1, 0
    ];

    private static readonly byte[] FrameTable2 =
    [
        0, 1, 2, 3, 4, 5, 6, 5, 4, 3, 2, 1,
        0, 1, 2, 3, 4, 5, 6, 5, 4, 3, 2, 1
    ];

    private static readonly byte[] FrameTable3 =
    [
        1, 2, 3, 4, 5, 6, 5, 4, 3, 2,
        1, 2, 3, 4, 5, 6, 5, 4, 3, 2
    ];

    private static readonly byte[] FrameTable4 = [6, 3, 5, 3, 3, 5, 3, 6, 3, 5, 5, 3];

    private static readonly byte[] StarDelays = [9, 6, 3, 0, 9, 6, 3, 0];

    private float _angle;
    private float _angleOffset;
    private int _primaryFrameIndex;
    private int _secondaryFrameIndex;

    public InvincibilityStar()
    {
        MaxAllowedGameState = GameState.Normal;
    }

    public PlayerNode? Player { get; set; }
    public int StarIndex { get; set; }

    public void LateUpdatePre()
    {
        PlayerNode? player = Player;
        if (player is null || !player.IsAlive || player.ItemInvincibilityTimer <= 0)
        {
            Destroy();
            return;
        }

        Game game = Game.Current;
        if (game.AdvanceBaseStep)
        {
            _primaryFrameIndex = (_primaryFrameIndex + 1) % PrimaryCycleLength;
            _secondaryFrameIndex = (_secondaryFrameIndex + 1) % SecondaryCycleLength;
        }

        int frame = StarIndex switch
        {
            0 => FrameTable1[_primaryFrameIndex],
            1 => FrameTable1[_primaryFrameIndex + PrimaryHalfOffset],
            2 => FrameTable2[_primaryFrameIndex],
            3 => FrameTable2[_primaryFrameIndex + PrimaryHalfOffset],
            4 => FrameTable3[_secondaryFrameIndex],
            5 => FrameTable3[_secondaryFrameIndex + SecondaryHalfOffset],
            _ => FrameTable4[_primaryFrameIndex]
        };

        Animator.RestoreFrame(frame);

        _angle = AngleStep * StarIndex - _angleOffset;
        _angleOffset = (_angleOffset + AngleOffsetStep * player.Facing * game.StepScale) % MathF.Tau;

        (float targetX, float targetY) = ResolveOrbitCenter(player, game);
        float starX = MathG.OscillateX(targetX, _angle, OrbitDistance);
        float starY = MathG.OscillateY(targetY, _angle, OrbitDistance);
        Position = new Vector2(starX, starY);
    }

    public void LateUpdatePost()
    {
        PlayerNode? player = Player;
        Visible = player is null || !player.IsAlive || player.State != PlayerState.Death;
    }

    private (float X, float Y) ResolveOrbitCenter(PlayerNode player, Game game)
    {
        int delay = StarDelays[StarIndex];
        PlayerReplay.RecordHistory recorded = player.RecordedData;

        if (game.StepScale.IsExactlyEqual(1f))
        {
            if (delay >= recorded.Count) return (MathF.Floor(player.Position.X), MathF.Floor(player.Position.Y));
            PlayerNode.PlayerRecord record = recorded[delay];
            return (record.X, record.Y);
        }

        if (delay == 0 || delay >= recorded.Count)
            return (MathF.Floor(player.Position.X), MathF.Floor(player.Position.Y));

        PlayerNode.PlayerRecord older = recorded[delay];
        PlayerNode.PlayerRecord newer = recorded[delay - 1];
        float fraction = game.BaseStepFraction;
        return (Mathf.Lerp(older.X, newer.X, fraction), Mathf.Lerp(older.Y, newer.Y, fraction));
    }
}
