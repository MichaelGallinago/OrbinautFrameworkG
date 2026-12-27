using System.Globalization;
using Framework.Localization;
using Framework.Utilities;
using Godot;

namespace Framework.Social;

public static class DiscordRpcSystem
{
    private const int MaxPartySize = 4;
    private const string DefaultApplicationId = "1286956015241265174";
    private const string MenuImageKey = "room_menu";
    private const string LevelSelectImageKey = "room_levels";
    private const string BonusStageImageKey = "room_bonus";
    private const string SpecialStageImageKey = "room_special";

    private static DiscordIpcClient? _client;
    private static long _startTimestamp;

    public static bool Enabled { get; set; } = true;

    public static string CurrentDetails { get; private set; } = string.Empty;
    public static string CurrentState { get; private set; } = string.Empty;
    public static string CurrentLargeKey { get; private set; } = string.Empty;
    public static string CurrentSmallKey { get; private set; } = string.Empty;
    public static int CurrentPlayerCount { get; private set; } = 1;

    public static void Initialize(string applicationId = DefaultApplicationId)
    {
        if (_client is not null || !Enabled) return;

        if (DisplayServerUtils.IsHeadless) return;

        try
        {
            _startTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _client = new DiscordIpcClient(applicationId);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[DiscordRpcSystem] Failed to initialise Discord RPC: {exception}");
            _client = null;
        }
    }

    /// <summary>
    ///     Updates Discord Rich Presence. Pass null to leave a field unchanged.
    /// </summary>
    public static void SetData(
        string? upperText = null,
        string? lowerText = null,
        string? largeImageKey = null,
        string? smallImageKey = null,
        int playerCount = 1)
    {
        if (upperText is not null)
            CurrentDetails = upperText;
        if (lowerText is not null)
            CurrentState = lowerText;
        if (largeImageKey is not null)
            CurrentLargeKey = largeImageKey;
        if (smallImageKey is not null)
            CurrentSmallKey = smallImageKey;

        CurrentPlayerCount = playerCount;

        if (_client is null) return;

        try
        {
            var presence = new DiscordPresence(
                CurrentDetails,
                CurrentState,
                CurrentLargeKey,
                CurrentDetails,
                CurrentSmallKey,
                CurrentState,
                _startTimestamp,
                CurrentPlayerCount,
                CurrentPlayerCount > 1 ? MaxPartySize : 0);

            _client.SetPresence(in presence);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[DiscordRpcSystem] Failed to set presence: {exception}");
        }
    }

    public static void SetStage(
        string zoneName, int actIndex, string roomIcon, string characterIcon, int playerCount = 1)
    {
        string state = actIndex == Game.ActSingle
            ? Loc.Discord.SingleAct
            : string.Format(CultureInfo.InvariantCulture, Loc.Discord.Act, actIndex + 1);

        SetData(zoneName, state, roomIcon, characterIcon, playerCount);
    }

    public static void SetMenu() => SetData(
        Loc.Discord.InMenus, string.Empty, MenuImageKey, string.Empty);

    public static void SetLevelSelect() => SetData(
        Loc.Discord.LevelSelect, string.Empty, LevelSelectImageKey, string.Empty);

    public static void SetBonusStage(int playerCount = 1) => SetData(
        Loc.Discord.BonusStage, string.Empty, BonusStageImageKey, null, playerCount);

    public static void SetSpecialStage(int playerCount = 1) => SetData(
        Loc.Discord.SpecialStage, string.Empty, SpecialStageImageKey, null, playerCount);

    public static void ClearPresence()
    {
        CurrentDetails = string.Empty;
        CurrentState = string.Empty;
        CurrentLargeKey = string.Empty;
        CurrentSmallKey = string.Empty;
        CurrentPlayerCount = 1;

        if (_client is null) return;

        try
        {
            _client.ClearPresence();
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[DiscordRpcSystem] Failed to clear presence: {exception}");
        }
    }

    public static void Shutdown()
    {
        if (_client is null) return;

        try
        {
            _client.Dispose();
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[DiscordRpcSystem] Error disposing Discord RPC client: {exception}");
        }
        finally
        {
            _client = null;
        }
    }
}
