#if ENABLE_STEAMWORKS
using System.Diagnostics;
using Framework.Utilities;
using Godot;
using Steamworks;
using Steamworks.Data;

namespace Framework.Network;

/// <summary>
///     Manages Steam matchmaking lobbies, invite/friends overlays, rich presence, and Steamworks callbacks.
/// </summary>
public static class SteamLobbyManager
{
    private const string FriendsOverlay = "friends";
    private const string HostSteamIdKey = "HostSteamId";
    private const string ConnectKey = "connect";
    private const string StatusKey = "status";
    private const string HostingStatusText = "Hosting Orbinaut";
    private const double LobbyWaitTimeoutMilliseconds = 500;
    private const int LobbyWaitSleepMilliseconds = 10;

    private static Lobby? _currentLobby;
    private static Lobby? _pendingEnterLobby;
    private static Task<Lobby?>? _lobbyCreationTask;
    private static Task<Lobby?>? _lobbyJoinTask;
    private static Task<RoomEnter>? _lobbyEnterTask;
    private static ulong _targetSteamId;
    private static bool _pendingInviteOverlay;
    private static bool _eventsHooked;

    public static bool HasActiveLobby => _currentLobby.HasValue;
    public static bool IsOverlayActive { get; private set; }

    public static void HookEvents()
    {
        if (_eventsHooked) return;
        _eventsHooked = true;

        SteamFriends.OnGameLobbyJoinRequested += OnGameLobbyJoinRequested;
        SteamFriends.OnGameRichPresenceJoinRequested += OnGameRichPresenceJoinRequested;
        SteamFriends.OnGameOverlayActivated += OnGameOverlayActivated;
        Dispatch.OnException += OnSteamDispatchException;
    }

    public static void UnhookEvents()
    {
        if (!_eventsHooked) return;
        _eventsHooked = false;

        SteamFriends.OnGameLobbyJoinRequested -= OnGameLobbyJoinRequested;
        SteamFriends.OnGameRichPresenceJoinRequested -= OnGameRichPresenceJoinRequested;
        SteamFriends.OnGameOverlayActivated -= OnGameOverlayActivated;
        Dispatch.OnException -= OnSteamDispatchException;
    }

    public static void JoinLobby(ulong lobbyId)
    {
        if (!SteamTransport.EnsureInitialized() || lobbyId == 0) return;

        LanSession.Mode = NetworkMode.Steam;
        LanSession.Role = LanRole.Client;
        LanSession.State = LanState.Searching;
        LanSession.LocalPlayerIndex = 1;

        try
        {
            _lobbyJoinTask = SteamMatchmaking.JoinLobbyAsync(lobbyId);
        }
        catch (Exception exception)
        {
            _ = exception;
            _lobbyJoinTask = null;
        }
    }

    public static void CreateLobby()
    {
        if (!SteamClient.IsValid) return;
        if (_lobbyCreationTask is { IsCompleted: false }) return;

        try
        {
            _lobbyCreationTask = SteamMatchmaking.CreateLobbyAsync(LanSession.MaxPlayers);
        }
        catch (Exception exception)
        {
            _ = exception;
            _lobbyCreationTask = null;
        }
    }

    public static void OpenInviteOverlay()
    {
        if (!SteamTransport.EnsureInitialized() || LanSession.Role != LanRole.Host) return;

        SteamClient.RunCallbacks();

        if (!SteamTransport.HasHostSocket)
            SteamTransport.InitializeHost();

        if (!_currentLobby.HasValue && IsLobbyCreationUnavailable())
            CreateLobby();

        WaitForLobbyCreation();

        if (TryOpenGameInviteOverlay()) return;

        _pendingInviteOverlay = true;
        if (IsLobbyCreationUnavailable())
            CreateLobby();
        else
            SteamTransport.Poll();
    }

    public static void CancelPendingInviteOverlay() => _pendingInviteOverlay = false;

    public static void OpenFriendsOverlay()
    {
        if (!SteamTransport.EnsureInitialized()) return;
        _pendingInviteOverlay = false;
        SteamClient.RunCallbacks();

        try
        {
            SteamFriends.OpenOverlay(FriendsOverlay);
            SteamClient.RunCallbacks();
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }

    public static void PollCallbacks()
    {
        if (!SteamClient.IsValid) return;

        SteamClient.RunCallbacks();
        ProcessLobbyCreationTask();
        ProcessLobbyJoinTask();
        ProcessLobbyEnterTask();
        ProcessPendingInviteOverlay();
    }

    public static void ResetAndLeave()
    {
        _pendingInviteOverlay = false;
        IsOverlayActive = false;
        _targetSteamId = 0;
        _pendingEnterLobby = null;
        _lobbyCreationTask = null;
        _lobbyJoinTask = null;
        _lobbyEnterTask = null;

        ClearRichPresence();
        LeaveCurrentLobby();
    }

    private static ulong ResolveLobbyHostSteamId(Lobby lobby, ulong fallbackSteamId)
    {
        string? hostText = lobby.GetData(HostSteamIdKey);
        if (ulong.TryParse(hostText, out ulong hostId) && hostId != 0) return hostId;

        return lobby.Owner.Id.Value != 0 ? lobby.Owner.Id.Value : fallbackSteamId;
    }

    private static void BeginClientJoin(ulong target)
    {
        SteamTransport.Close();

        LanSession.Mode = NetworkMode.Steam;
        LanSession.Role = LanRole.Client;
        LanSession.State = LanState.Searching;
        LanSession.LocalPlayerIndex = 1;
        _targetSteamId = target;

        if (target != 0)
            SteamTransport.ConnectHost(target, true);
    }

    private static void OnGameLobbyJoinRequested(Lobby lobby, SteamId steamId)
    {
        ulong target = ResolveLobbyHostSteamId(lobby, steamId.Value);
        BeginClientJoin(target);

        try
        {
            _pendingEnterLobby = lobby;
            _lobbyEnterTask = lobby.Join();
        }
        catch (Exception exception)
        {
            _ = exception;
            _pendingEnterLobby = null;
            _lobbyEnterTask = null;
        }

        OnLobbyInviteAccepted?.Invoke();
    }

    private static void OnGameRichPresenceJoinRequested(Friend friend, string connectText)
    {
        if (ulong.TryParse(connectText, out ulong parsedLobbyId) && parsedLobbyId != 0)
        {
            JoinLobby(parsedLobbyId);
            return;
        }

        BeginClientJoin(friend.Id.Value);
        OnLobbyInviteAccepted?.Invoke();
    }

    private static void OnGameOverlayActivated(bool active)
    {
        IsOverlayActive = active;
        try
        {
            if (Game.HasCurrent)
                Game.Current.Input.ResetAll();
            if (!active && !DisplayServerUtils.IsHeadless)
                DisplayServer.WindowMoveToForeground();
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }

    private static void OnSteamDispatchException(Exception exception)
    {
        try
        {
            GD.PrintErr($"[Steam] Dispatch exception: {exception}");
        }
        catch (Exception printException)
        {
            _ = printException;
        }
    }

    private static void ConfigureCreatedLobby(Lobby lobby)
    {
        if (LanSession.Role != LanRole.Host || !SteamTransport.IsOpen)
        {
            try
            {
                lobby.Leave();
            }
            catch (Exception exception)
            {
                _ = exception;
            }

            return;
        }

        try
        {
            lobby.SetPublic();
            lobby.SetJoinable(true);
            lobby.SetData(HostSteamIdKey, SteamClient.SteamId.ToString());
            _currentLobby = lobby;

            SteamFriends.SetRichPresence(ConnectKey, lobby.Id.ToString());
            SteamFriends.SetRichPresence(StatusKey, HostingStatusText);
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }

    private static bool IsLobbyCreationUnavailable() =>
        _lobbyCreationTask is null || _lobbyCreationTask.IsFaulted || _lobbyCreationTask.IsCanceled;

    private static void WaitForLobbyCreation()
    {
        if (_currentLobby.HasValue || _lobbyCreationTask is null) return;

        if (!_lobbyCreationTask.IsCompleted)
        {
            long startTimestamp = Stopwatch.GetTimestamp();
            while (!_lobbyCreationTask.IsCompleted &&
                   Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds < LobbyWaitTimeoutMilliseconds)
            {
                SteamClient.RunCallbacks();
                Thread.Sleep(LobbyWaitSleepMilliseconds);
            }
        }

        ProcessLobbyCreationTask();
    }

    private static bool TryOpenGameInviteOverlay()
    {
        if (_currentLobby is not { Id.Value: not 0 } lobby) return false;

        _pendingInviteOverlay = false;
        try
        {
            SteamFriends.OpenGameInviteOverlay(lobby.Id);
            SteamClient.RunCallbacks();
        }
        catch (Exception exception)
        {
            _ = exception;
        }

        return true;
    }

    private static void ProcessLobbyCreationTask()
    {
        if (_lobbyCreationTask is not { IsCompleted: true }) return;

        if (_lobbyCreationTask is { IsCompletedSuccessfully: true, Result: not null })
        {
            ConfigureCreatedLobby(_lobbyCreationTask.Result.Value);
        }
        else
        {
            _currentLobby = null;
            _pendingInviteOverlay = false;
        }

        _lobbyCreationTask = null;
    }

    private static void ProcessLobbyJoinTask()
    {
        if (_lobbyJoinTask is not { IsCompleted: true }) return;

        if (_lobbyJoinTask is { IsCompletedSuccessfully: true, Result: not null })
        {
            Lobby lobby = _lobbyJoinTask.Result.Value;
            _currentLobby = lobby;
            ulong target = ResolveLobbyHostSteamId(lobby, 0);
            if (target != 0)
            {
                _targetSteamId = target;
                SteamTransport.ConnectHost(target, true);
                OnLobbyInviteAccepted?.Invoke();
            }
        }

        _lobbyJoinTask = null;
    }

    private static void ProcessLobbyEnterTask()
    {
        if (_lobbyEnterTask is not { IsCompleted: true }) return;

        Lobby? lobby = _pendingEnterLobby;
        if (lobby is not null && _lobbyEnterTask is { IsCompletedSuccessfully: true, Result: RoomEnter.Success })
        {
            _currentLobby = lobby;
            ulong hostId = ResolveLobbyHostSteamId(lobby.Value, 0);
            if (hostId != 0 && hostId != _targetSteamId)
            {
                _targetSteamId = hostId;
                SteamTransport.ConnectHost(hostId, true);
            }
        }

        _pendingEnterLobby = null;
        _lobbyEnterTask = null;
    }

    private static void ProcessPendingInviteOverlay()
    {
        if (_pendingInviteOverlay && LanSession.Role == LanRole.Host)
            _ = TryOpenGameInviteOverlay();
    }

    private static void ClearRichPresence()
    {
        if (!SteamClient.IsValid) return;

        try
        {
            SteamFriends.ClearRichPresence();
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }

    private static void LeaveCurrentLobby()
    {
        if (!_currentLobby.HasValue) return;

        try
        {
            _currentLobby.Value.Leave();
        }
        catch (Exception exception)
        {
            _ = exception;
        }

        _currentLobby = null;
    }

    public static event Action? OnLobbyInviteAccepted;
}
#endif
