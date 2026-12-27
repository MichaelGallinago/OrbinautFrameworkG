using System.Globalization;
using Framework.Localization;
using Framework.Network;
using Framework.Player.Enums;
using Framework.Utilities;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Formats menu entries and connection status strings for the network lobby.
/// </summary>
public static class DevMenuLanFormatter
{
    private const int SteamEntryCount = 6;
    private const int LanEntryCount = 7;
    private const int MobileLanEntryCount = 6;
    private const int ModeOptionIndex = 0;
    private const int RoleOffset = 0;
    private const int CharacterOffset = 1;
    private const int StageOffset = 2;
    private const int EndpointOffset = 3;
    private const int LanStatusOffset = 4;
    private const int LanActionOffset = 5;
    private const int SteamStatusOptionIndex = 4;
    private const int SteamActionOptionIndex = 5;

    public static void RefreshEntries(IList<string> entries, string stageName, DevMenuLanEndpoint endpoint)
    {
        bool showMode = PlatformInfo.SupportsSteamCoOp;
        bool isSteamMode = showMode && LanSession.Mode == NetworkMode.Steam;
        int requiredCount = isSteamMode ? SteamEntryCount : showMode ? LanEntryCount : MobileLanEntryCount;
        if (entries is List<string> list)
        {
            while (list.Count < requiredCount)
                list.Add(string.Empty);
            if (list.Count > requiredCount)
                list.RemoveRange(requiredCount, list.Count - requiredCount);
        }

        if (entries.Count < requiredCount) return;

        int offset = showMode ? 1 : 0;
        if (showMode)
            entries[ModeOptionIndex] = isSteamMode
                ? SteamTransport.IsAvailable ? Loc.DevMenuLan.ModeSteamSdr : Loc.DevMenuLan.ModeSteamNotRunning
                : Loc.DevMenuLan.ModeLan;

        entries[offset + RoleOffset] =
            LanSession.Role == LanRole.Host ? Loc.DevMenuLan.RoleHost : Loc.DevMenuLan.RoleClient;

        PlayerCharacter character = LanSession.GetSlotCharacter(LanSession.LocalPlayerIndex);
        entries[offset + CharacterOffset] = string.Format(
            CultureInfo.InvariantCulture, Loc.DevMenuLan.CharacterFormat, FormatCharacterName(character));
        entries[offset + StageOffset] = LanSession.Role == LanRole.Host
            ? string.Format(CultureInfo.InvariantCulture, Loc.DevMenuLan.StageFormat, stageName)
            : Loc.DevMenuLan.StageFromHost;

        if (isSteamMode)
            RefreshSteamEntries(entries);
        else
            RefreshLanEntries(entries, endpoint, offset);
    }

    private static string FormatCharacterName(PlayerCharacter character) => character switch
    {
        PlayerCharacter.Sonic => Loc.Character.Sonic,
        PlayerCharacter.Tails => Loc.Character.Tails,
        PlayerCharacter.Knuckles => Loc.Character.Knuckles,
        PlayerCharacter.Amy => Loc.Character.Amy,
        _ => character.ToString().ToUpperInvariant()
    };

    private static void RefreshSteamEntries(IList<string> entries)
    {
        if (!SteamTransport.IsAvailable)
        {
            entries[SteamStatusOptionIndex] = Loc.DevMenuLan.StatusSteamOffline;
            entries[SteamActionOptionIndex] = Loc.DevMenuLan.SteamOffline;
            return;
        }

        entries[SteamStatusOptionIndex] = LanSession.Role == LanRole.Host && LanSession.State == LanState.Hosting &&
                                          !SteamTransport.HasActiveLobby
            ? Loc.DevMenuLan.StatusCreatingLobby
            : FormatStatus();

        entries[SteamActionOptionIndex] = LanSession.Role switch
        {
            LanRole.Host when LanSession.State == LanState.Connected => Loc.DevMenuLan.StartGame,
            LanRole.Host => Loc.DevMenuLan.InviteFriends,
            LanRole.Client when LanSession.State == LanState.Connected => Loc.DevMenuLan.WaitingForHost,
            LanRole.Client when LanSession.State == LanState.Searching => Loc.DevMenuLan.Cancel,
            _ => Loc.DevMenuLan.JoinViaSteam
        };
    }

    private static void RefreshLanEntries(IList<string> entries, DevMenuLanEndpoint endpoint, int offset)
    {
        entries[offset + EndpointOffset] = LanSession.Role == LanRole.Host
            ? string.Format(CultureInfo.InvariantCulture, Loc.DevMenuLan.PortFormat, LanSession.DefaultPort)
            : endpoint.IsAutoLan
                ? Loc.DevMenuLan.TargetAutoLan
                : string.Format(CultureInfo.InvariantCulture, Loc.DevMenuLan.TargetFormat, endpoint.Ip, endpoint.Port);

        entries[offset + LanStatusOffset] = FormatStatus();

        entries[offset + LanActionOffset] = LanSession.Role switch
        {
            LanRole.Host when LanSession.State == LanState.Connected => Loc.DevMenuLan.StartGame,
            LanRole.Host when LanSession.State == LanState.Hosting => Loc.DevMenuLan.CancelHost,
            LanRole.Host => Loc.DevMenuLan.StartHost,
            LanRole.Client when LanSession.State == LanState.Connected => Loc.DevMenuLan.WaitingForHost,
            LanRole.Client when LanSession.State == LanState.Searching => Loc.DevMenuLan.CancelSearch,
            _ => Loc.DevMenuLan.Connect
        };
    }

    private static string FormatStatus() => LanSession.State switch
    {
        LanState.Hosting => string.Format(
            CultureInfo.InvariantCulture, Loc.DevMenuLan.StatusWaitingFormat, LanSession.CountConnectedPlayers()),
        LanState.Searching => Loc.DevMenuLan.StatusSearching,
        LanState.Connected => LanSession.Role == LanRole.Host
            ? string.Format(
                CultureInfo.InvariantCulture,
                Loc.DevMenuLan.StatusConnectedHostFormat,
                LanSession.CountConnectedPlayers())
            : string.Format(
                CultureInfo.InvariantCulture,
                Loc.DevMenuLan.StatusConnectedClientFormat,
                LanSession.LocalPlayerIndex + 1),
        _ => Loc.DevMenuLan.StatusIdle
    };
}
