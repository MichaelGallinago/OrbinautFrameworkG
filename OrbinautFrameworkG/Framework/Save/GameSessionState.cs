using Framework.Core;
using Framework.Player.Enums;
using Framework.Rooms;

namespace Framework.Save;

/// <summary>
///     Holds persistent player, progression, and level-session state across rooms.
/// </summary>
public sealed class GameSessionState
{
    private const int DefaultLifeCount = 3;
    private const int NoSaveSlot = -1;
    private const int MaxRingRewardThreshold = 200;

    public PlayerCharacter PlayerMain { get; set; } = PlayerCharacter.Sonic;
    public PlayerCharacter PlayerCpu { get; set; } = PlayerCharacter.None;
    public int ScoreCount { get; set; }
    public int LifeCount { get; set; } = DefaultLifeCount;
    public int ContinueCount { get; set; }
    public int EmeraldCount { get; set; }
    public int PlayerRings { get; set; }
    public int RingSpillCounter { get; set; }
    public int[] LifeRewards { get; } = [Game.RingsThreshold, Game.ScoreThreshold];
    public ShieldType[] PlayerShields { get; } = new ShieldType[Room.PlayerMaxCount];
    public int CurrentSaveSlot { get; set; } = NoSaveSlot;
    public string? PreviousRoomScene { get; set; }
    public int GameProgressFlag { get; set; }
    public CheckpointData? Checkpoint { get; set; }
    public StageTransitionData? StageTransitionData { get; set; }

    /// <summary>
    ///     Gets the active shield for the player at <paramref name="index" />.
    /// </summary>
    public ShieldType GetPlayerShield(int index) =>
        (uint)index < (uint)PlayerShields.Length ? PlayerShields[index] : ShieldType.None;

    /// <summary>
    ///     Sets the active shield for the player at <paramref name="index" />.
    /// </summary>
    public void SetPlayerShield(int index, ShieldType shield)
    {
        if ((uint)index >= (uint)PlayerShields.Length) return;
        PlayerShields[index] = shield;
    }

    /// <summary>
    ///     Clears restart-sensitive level state such as rings, shields, and life reward thresholds.
    /// </summary>
    public void ClearLevelData()
    {
        Array.Clear(PlayerShields);
        PlayerRings = 0;
        LifeRewards[0] = Game.RingsThreshold;
        LifeRewards[1] = ScoreCount / Game.ScoreThreshold * Game.ScoreThreshold + Game.ScoreThreshold;
    }

    /// <summary>
    ///     Clears all level state including checkpoints and optional stage transitions.
    /// </summary>
    public void ClearLevelDataAll(bool clearTransitionData = true)
    {
        Checkpoint = null;
        if (clearTransitionData)
            StageTransitionData = null;
        ClearLevelData();
    }

    /// <summary>
    ///     Advances ring-spill cooldowns and evaluates ring and score extra-life thresholds.
    /// </summary>
    /// <returns>
    ///     <see langword="true" /> if at least one extra life was awarded; otherwise, <see langword="false" />.
    /// </returns>
    public bool UpdateRewards(bool advanceBaseStep)
    {
        if (advanceBaseStep && RingSpillCounter > 0)
            RingSpillCounter--;

        int previousLifeCount = LifeCount;
        if (PlayerRings >= LifeRewards[0] && LifeRewards[0] <= MaxRingRewardThreshold)
        {
            LifeRewards[0] += Game.RingsThreshold;
            LifeCount++;
        }

        if (ScoreCount < LifeRewards[1]) return previousLifeCount != LifeCount;

        LifeRewards[1] += Game.ScoreThreshold;
        LifeCount++;

        return previousLifeCount != LifeCount;
    }
}
