using Godot;

namespace Framework.Player.Debug;

/// <summary>
///     Provides preview sprite frames for objects spawned in player debug mode.
/// </summary>
public interface IDebugFramesProvider
{
    /// <summary>
    ///     Sprite frames used to preview this object in debug placement mode.
    /// </summary>
    SpriteFrames? DebugFrames { get; }
}
