using Framework.Core;

namespace Framework.GameObjects;

/// <summary>
///     Marks a <see cref="Godot.Node2D" /> partial class for <c>GameObjectGenerator</c> code generation
///     (<see cref="IGameObject" /> implementation and lifecycle wiring).
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GameObjectAttribute(GameState maxAllowedGameState = GameState.Normal) : Attribute
{
    public GameState MaxAllowedGameState { get; } = maxAllowedGameState;
}
