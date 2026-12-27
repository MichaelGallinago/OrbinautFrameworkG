using Framework.Core;
using Framework.Player.Enums;
using Godot;

namespace Framework.Save;

/// <summary>
///     Encapsulates the persistent game state saved across scene transitions and restarts.
/// </summary>
public sealed class SessionSnapshot
{
    public PlayerCharacter PlayerMain { get; set; }
    public PlayerCharacter PlayerCpu { get; set; }
    public int LifeCount { get; set; }
    public int ScoreCount { get; set; }
    public int ContinueCount { get; set; }
    public int EmeraldCount { get; set; }
    public bool DevMode { get; set; }
    public bool EnableDebugMode { get; set; }
    public bool DebugCollision { get; set; }
    public int CurrentSaveSlot { get; set; }
    public int GameProgressFlag { get; set; }
    public StageTransitionData? StageTransitionData { get; set; }
    public string? PreviousRoomScene { get; set; }
    public Vector2? GiantRingEntryPosition { get; set; }
    public CheckpointData? Checkpoint { get; set; }
    public CheckpointData? GiantRingSavedState { get; set; }
    public int PlayerRings { get; set; }
    public int RingSpillCounter { get; set; }
    public int[] LifeRewards { get; set; } = [Game.RingsThreshold, Game.ScoreThreshold];
    public List<Vector2> GiantRingsCollected { get; set; } = [];
    public ShieldType[] PlayerShields { get; set; } = [];

    /// <summary>
    ///     Captures persistent session and giant-ring state from <paramref name="game" />.
    /// </summary>
    public static SessionSnapshot Capture(Game game, string scenePath = "")
    {
        GameSessionState session = game.Session;
        GiantRingSession giantRings = game.GiantRings;
        return new SessionSnapshot
        {
            PlayerMain = session.PlayerMain,
            PlayerCpu = session.PlayerCpu,
            LifeCount = session.LifeCount,
            ScoreCount = session.ScoreCount,
            ContinueCount = session.ContinueCount,
            EmeraldCount = session.EmeraldCount,
            DevMode = game.DevMode,
            EnableDebugMode = game.EnableDebugMode,
            DebugCollision = game.DebugCollision,
            CurrentSaveSlot = session.CurrentSaveSlot,
            GameProgressFlag = session.GameProgressFlag,
            StageTransitionData = session.StageTransitionData,
            PreviousRoomScene = scenePath.Length > 0 ? scenePath : session.PreviousRoomScene,
            GiantRingEntryPosition = giantRings.EntryPosition,
            Checkpoint = session.Checkpoint,
            GiantRingSavedState = giantRings.SavedState,
            PlayerRings = session.PlayerRings,
            RingSpillCounter = session.RingSpillCounter,
            LifeRewards = [.. session.LifeRewards],
            GiantRingsCollected = [.. giantRings.Collected],
            PlayerShields = [.. session.PlayerShields]
        };
    }

    /// <summary>
    ///     Restores this snapshot's persistent state into <paramref name="game" />.
    /// </summary>
    public void RestoreTo(Game game)
    {
        GameSessionState session = game.Session;
        session.PlayerMain = PlayerMain;
        session.PlayerCpu = PlayerCpu;
        session.LifeCount = LifeCount;
        session.ScoreCount = ScoreCount;
        session.ContinueCount = ContinueCount;
        session.EmeraldCount = EmeraldCount;
        session.CurrentSaveSlot = CurrentSaveSlot;
        session.GameProgressFlag = GameProgressFlag;
        session.StageTransitionData = StageTransitionData;
        session.PreviousRoomScene = PreviousRoomScene;
        session.Checkpoint = Checkpoint;
        session.PlayerRings = PlayerRings;
        session.RingSpillCounter = RingSpillCounter;

        for (var i = 0; i < session.LifeRewards.Length; i++)
            session.LifeRewards[i] = i < LifeRewards.Length
                ? LifeRewards[i]
                : i == 0
                    ? Game.RingsThreshold
                    : Game.ScoreThreshold;

        for (var i = 0; i < session.PlayerShields.Length; i++)
            session.PlayerShields[i] = i < PlayerShields.Length ? PlayerShields[i] : ShieldType.None;

        game.DevMode = DevMode;
        game.EnableDebugMode = EnableDebugMode;
        game.DebugCollision = DebugCollision;

        GiantRingSession giantRings = game.GiantRings;
        giantRings.EntryPosition = GiantRingEntryPosition;
        giantRings.SavedState = GiantRingSavedState;
        giantRings.Collected.Clear();
        foreach (Vector2 ring in GiantRingsCollected)
            giantRings.Collected.Add(ring);
    }
}
