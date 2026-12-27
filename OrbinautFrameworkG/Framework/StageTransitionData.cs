using Framework.Player.Enums;
using Godot;

namespace Framework;

public sealed class StageTransitionData
{
    public PlayerTransitionData?[] PlayerData { get; init; } = [];
    public Vector2 MarkerOffset { get; init; }
    public SpriteFrames? MarkerSpriteFrames { get; init; }
    public int MarkerZIndex { get; init; }
    public bool BackgroundTransition { get; init; }
    public Vector2 BackgroundDistance { get; init; }
    public Vector2I BackgroundScroll { get; init; }
    public float DeformationTimer { get; init; }

    public readonly struct PlayerTransitionData
    {
        public Vector2 Offset { get; init; }
        public Vector2 CameraOffset { get; init; }
        public int Facing { get; init; }
        public ShieldType Shield { get; init; }
    }
}
