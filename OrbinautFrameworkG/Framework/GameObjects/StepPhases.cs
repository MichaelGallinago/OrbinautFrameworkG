namespace Framework.GameObjects;

/// <summary>
///     Bitmask of lifecycle phases implemented by a game object type, used by room dispatch to skip no-op calls.
/// </summary>
[Flags]
public enum StepPhases : byte
{
    None = 0,
    EarlyUpdatePre = 1 << 0,
    EarlyUpdatePost = 1 << 1,
    LateUpdatePre = 1 << 2,
    LateUpdatePost = 1 << 3,
    OnRoomStart = 1 << 4,
    All = EarlyUpdatePre | EarlyUpdatePost | LateUpdatePre | LateUpdatePost | OnRoomStart
}
