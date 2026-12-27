using Framework.Input;
using Framework.Network;
using Framework.Player.Enums;
using Framework.Save;
using Framework.Utilities;
using Framework.Window;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Manages user interaction and transitions for the DevMenu network lobby.
/// </summary>
public static class DevMenuLan
{
    private const int ModeOptionIndex = 0;
    private const int RoleOptionIndex = 1;
    private const int CharacterOptionIndex = 2;
    private const int StageOptionIndex = 3;
    private const int EndpointOptionIndex = 4;
    private const int SelectableCharacterCount = 4;

    private static readonly (string Name, int RoomIndex)[] Stages =
    [
        ("RM_STAGE_GHZ_1", 2), ("RM_STAGE_EHZ_1", 3), ("RM_STAGE_TSZ", 4),
        ("RM_STAGE_TEMPLATE", 1), ("RM_BONUS", 5), ("RM_SPECIAL", 6)
    ];

    private static int _stageIndex;
    private static DevMenuLanEndpoint _endpoint = DevMenuLanEndpoint.DefaultLoopback;
    private static DevMenu? _activeMenu;
    private static bool _lastHadLobby;

    public static bool IsEditingAddress => DevMenuLanAddressEditor.IsEditing && LanSession.Mode == NetworkMode.Lan;

    public static void Initialize(IList<string> entries)
    {
        ResetLobbySession();
        LoadSavedEndpoint();

        DevMenuLanAddressEditor.StopEditing();
        DevMenuLanAddressEditor.SetDigitsFromAddress(_endpoint.Ip, _endpoint.Port);
        if (PlatformInfo.SupportsSteamCoOp)
        {
            SteamTransport.CancelPendingInviteOverlay();

            SteamTransport.OnLobbyInviteAccepted -= OnSteamInviteAccepted;
            SteamTransport.OnLobbyInviteAccepted += OnSteamInviteAccepted;

            _lastHadLobby = SteamTransport.HasActiveLobby;
        }
        else
        {
            _lastHadLobby = false;
        }

        RefreshEntries(entries);
    }

    public static void Stop()
    {
        SteamTransport.OnLobbyInviteAccepted -= OnSteamInviteAccepted;
        SteamTransport.CancelPendingInviteOverlay();
        _activeMenu = null;
        DevMenuLanAddressEditor.StopEditing();
        DevMenuLanProtocol.Reset();
        LanTransport.Close();
        LanSession.Reset();
        LanLockstep.Reset();
        if (Game.HasCurrent)
        {
            Game.Current.Input.LockstepActive = false;
            Game.Current.ClearLevelDataAll();
        }
    }

    public static void RefreshEntries(IList<string> entries) =>
        DevMenuLanFormatter.RefreshEntries(entries, Stages[_stageIndex].Name, _endpoint);

    public static void Update(DevMenu menu, Game game, InputFrame input)
    {
        _activeMenu = menu;

        if (DevMenuLanAddressEditor.IsEditing && LanSession.Mode == NetworkMode.Lan)
        {
            DevMenuLanAddressEditor.UpdateInput(
                menu,
                game,
                input,
                (ip, port) =>
                    OnEndpointConfigured(menu, new DevMenuLanEndpoint(ip, port, false)),
                endpoint => OnEndpointConfigured(menu, endpoint));
            return;
        }

        DevMenuLanProtocol.PollNetwork(menu, game, _endpoint, () => RefreshAndRedraw(menu));

        if (PlatformInfo.SupportsSteamCoOp &&
            LanSession.Mode == NetworkMode.Steam &&
            LanSession.Role == LanRole.Host &&
            _lastHadLobby != SteamTransport.HasActiveLobby)
        {
            _lastHadLobby = SteamTransport.HasActiveLobby;
            RefreshAndRedraw(menu);
        }

        if (LanSession.State == LanState.InGame) return;

        if (LanSession.Mode == NetworkMode.Lan && LanSession.Role == LanRole.Client &&
            LanSession.State == LanState.Idle && input.IsPressed(InputAction.Action3))
        {
            DevMenuLanAddressEditor.PasteFromClipboard(
                menu,
                game,
                endpoint => OnEndpointConfigured(menu, endpoint));
            return;
        }

        if (TryHandleNavigation(menu, input)) return;

        TryHandleConfirmOrStart(menu, game, input);
    }

    public static void DrawAddressEditor(DevMenu menu, float viewWidth, float viewHeight) =>
        DevMenuLanAddressEditor.DrawAddressEditor(menu, viewWidth, viewHeight);

    public static bool TryParseEndpoint(string? text, out string ipText, out int port)
    {
        if (DevMenuLanEndpoint.TryParse(text, out DevMenuLanEndpoint endpoint))
        {
            ipText = endpoint.IsAutoLan ? DevMenuLanEndpoint.AutoLanText : endpoint.Ip;
            port = endpoint.Port;
            return true;
        }

        ipText = string.Empty;
        port = LanSession.DefaultPort;
        return false;
    }

    private static int GetEffectiveOptionId(int optionId) =>
        PlatformInfo.SupportsSteamCoOp ? optionId : optionId + 1;

    private static void ResetLobbySession()
    {
        if (Game.HasCurrent)
            Game.Current.Input.LockstepActive = false;

        bool isJoiningSteamInvite = PlatformInfo.SupportsSteamCoOp &&
                                    LanSession.Mode == NetworkMode.Steam &&
                                    LanSession.Role == LanRole.Client &&
                                    LanSession.State != LanState.Idle;
        if (isJoiningSteamInvite)
        {
            DevMenuLanProtocol.Reset();
            return;
        }

        LanTransport.Close();
        LanLockstep.Reset();
        LanSession.Reset();
        LanSession.Mode = PlatformInfo.SupportsSteamCoOp
            ? (NetworkMode)Math.Clamp(Settings.NetworkMode, 0, 1)
            : NetworkMode.Lan;
        ConfigureRoleSession(GetConfiguredSteamRole());
        LanSession.StageIndex = Stages[0].RoomIndex;
        _stageIndex = 0;
        if (Game.HasCurrent)
            Game.Current.ClearLevelDataAll();
    }

    private static void LoadSavedEndpoint() =>
        _endpoint = DevMenuLanEndpoint.TryParse(Settings.LanTargetAddress, out DevMenuLanEndpoint saved)
            ? saved
            : DevMenuLanEndpoint.DefaultLoopback;

    private static void StartEditingAddress()
    {
        _endpoint = _endpoint with { IsAutoLan = false };
        DevMenuLanAddressEditor.StartEditing(_endpoint.Ip, _endpoint.Port);
    }

    private static bool TryHandleNavigation(DevMenu menu, InputFrame input)
    {
        bool pressLeft = input.IsPressed(InputAction.Left);
        bool pressRight = input.IsPressed(InputAction.Right);
        if (!pressLeft && !pressRight) return false;

        IList<string> entries = menu.GetCategoryMutableEntries(menu.CategoryId);
        int direction = pressRight ? 1 : -1;
        int effectiveOptionId = GetEffectiveOptionId(menu.OptionId);
        if (!TryCycleOption(effectiveOptionId, entries, direction) &&
            effectiveOptionId == EndpointOptionIndex && LanSession.Mode == NetworkMode.Lan)
            ToggleAutoLan(entries);

        menu.QueueRedraw();
        return true;
    }

    private static void TryHandleConfirmOrStart(DevMenu menu, Game game, InputFrame input)
    {
        bool pressAction1 = input.IsPressed(InputAction.Action1);
        bool pressStart = input.IsPressed(InputAction.Start);
        if (!pressAction1 && !pressStart) return;

        HandleConfirmOrStartAction(menu, game, pressStart);
        menu.QueueRedraw();
    }

    private static void HandleConfirmOrStartAction(DevMenu menu, Game game, bool pressStart)
    {
        if (pressStart && LanSession.Role == LanRole.Host && LanSession.State == LanState.Connected)
        {
            StartHostMatch(menu, game);
            return;
        }

        IList<string> entries = menu.GetCategoryMutableEntries(menu.CategoryId);
        int effectiveOptionId = GetEffectiveOptionId(menu.OptionId);
        if (TryCycleOption(effectiveOptionId, entries, 1))
            return;

        if (effectiveOptionId == EndpointOptionIndex && LanSession.Mode == NetworkMode.Lan)
        {
            if (LanSession.Role == LanRole.Client && LanSession.State == LanState.Idle)
                StartEditingAddress();
            return;
        }

        int actionIndex = entries.Count - 1;
        if (menu.OptionId != actionIndex) return;

        game.Input.ResetAll();
        HandleAction(menu, game);
    }

    private static bool TryCycleOption(int optionId, IList<string> entries, int direction)
    {
        switch (optionId)
        {
            case ModeOptionIndex: CycleMode(entries); break;
            case RoleOptionIndex: CycleRole(entries); break;
            case CharacterOptionIndex: CycleCharacter(entries, direction); break;
            case StageOptionIndex: CycleStage(entries, direction); break;
            default: return false;
        }

        return true;
    }

    private static void CycleMode(IList<string> entries)
    {
        if (!PlatformInfo.SupportsSteamCoOp) return;

        ResetTransportForModeOrRoleSwitch();
        LanSession.Mode = LanSession.Mode == NetworkMode.Lan ? NetworkMode.Steam : NetworkMode.Lan;
        Settings.NetworkMode = (int)LanSession.Mode;
        SaveSystem.SaveSettings();
        LanSession.Reset();
        ApplyRoleAndRefresh(entries, GetConfiguredSteamRole());
    }

    private static void CycleRole(IList<string> entries)
    {
        ResetTransportForModeOrRoleSwitch();
        LanRole nextRole = LanSession.Role == LanRole.Host ? LanRole.Client : LanRole.Host;
        LanSession.Reset();
        if (LanSession.Mode == NetworkMode.Steam)
        {
            Settings.NetworkRole = (int)nextRole;
            SaveSystem.SaveSettings();
        }

        ApplyRoleAndRefresh(entries, nextRole);
    }

    private static LanRole GetConfiguredSteamRole() => LanSession.Mode == NetworkMode.Steam
        ? (LanRole)Math.Clamp(Settings.NetworkRole, (int)LanRole.Host, (int)LanRole.Client)
        : LanRole.Host;

    private static void ApplyRoleAndRefresh(IList<string> entries, LanRole role)
    {
        ConfigureRoleSession(role);
        _lastHadLobby = SteamTransport.HasActiveLobby;
        RefreshEntriesAndClampOption(entries);
    }

    private static void ResetTransportForModeOrRoleSwitch()
    {
        SteamTransport.CancelPendingInviteOverlay();
        if (LanSession.State != LanState.Idle)
            LanTransport.Close();
    }

    private static void ConfigureRoleSession(LanRole role)
    {
        LanSession.Role = role;
        LanSession.LocalPlayerIndex = role == LanRole.Host ? 0 : 1;
        LanSession.SetSlotConnected(LanSession.LocalPlayerIndex, true);
        LanSession.SetSlotViewSize(LanSession.LocalPlayerIndex, WindowManager.Resolution);
        DevMenuLanProtocol.Reset();

        if (PlatformInfo.SupportsSteamCoOp && LanSession.Mode == NetworkMode.Steam)
        {
            SteamTransport.EnsureInitialized(true);
            if (SteamTransport.IsAvailable && role == LanRole.Host)
            {
                LanSession.State = LanState.Hosting;
                LanTransport.InitializeHost();
                return;
            }
        }

        LanSession.State = LanState.Idle;
    }

    private static void RefreshEntriesAndClampOption(IList<string> entries, DevMenu? menu = null)
    {
        RefreshEntries(entries);
        DevMenu? target = menu ?? _activeMenu;
        if (target is not null && target.OptionId >= entries.Count)
            target.OptionId = Math.Max(0, entries.Count - 1);
    }

    private static void CycleCharacter(IList<string> entries, int direction)
    {
        int localIndex = LanSession.LocalPlayerIndex;
        PlayerCharacter currentCharacter = LanSession.GetSlotCharacter(localIndex);
        int nextCharacter = ((int)currentCharacter + direction + SelectableCharacterCount) % SelectableCharacterCount;
        LanSession.SetSlotCharacter(localIndex, (PlayerCharacter)nextCharacter);

        if (LanSession.State == LanState.Connected)
            switch (LanSession.Role)
            {
                case LanRole.Host: DevMenuLanProtocol.BroadcastLobbyState(); break;
                case LanRole.Client:
                    DevMenuLanProtocol.SendClientCharacterSelect((byte)localIndex, (byte)nextCharacter);
                    break;
            }

        RefreshEntries(entries);
    }

    private static void CycleStage(IList<string> entries, int direction)
    {
        if (LanSession.Role != LanRole.Host || LanSession.State == LanState.InGame) return;

        _stageIndex = (_stageIndex + direction + Stages.Length) % Stages.Length;
        LanSession.StageIndex = Stages[_stageIndex].RoomIndex;
        if (LanSession.State == LanState.Connected)
            DevMenuLanProtocol.BroadcastLobbyState();

        RefreshEntries(entries);
    }

    private static void ToggleAutoLan(IList<string> entries)
    {
        if (LanSession.Role != LanRole.Client || LanSession.State != LanState.Idle) return;

        SaveEndpointAndRefresh(_endpoint with { IsAutoLan = !_endpoint.IsAutoLan }, entries);
    }

    private static void HandleAction(DevMenu menu, Game game)
    {
        IList<string> entries = menu.GetCategoryMutableEntries(menu.CategoryId);
        if (LanSession.Mode == NetworkMode.Steam && !SteamTransport.EnsureInitialized(true))
        {
            game.Audio?.PlaySfx(menu.FailSound);
            return;
        }

        if (LanSession.Role == LanRole.Host)
            HandleHostAction(menu, game, entries);
        else
            HandleClientAction(menu, game, entries);
    }

    private static void HandleHostAction(DevMenu menu, Game game, IList<string> entries)
    {
        if (LanSession.State == LanState.Connected)
        {
            StartHostMatch(menu, game);
            return;
        }

        if (LanSession.Mode == NetworkMode.Steam)
        {
            if (LanSession.State != LanState.Hosting || !SteamTransport.IsOpen)
                BeginHosting();

            SteamTransport.OpenInviteOverlay();
            game.Audio?.PlaySfx(menu.RingRightSound);
        }
        else if (LanSession.State == LanState.Hosting)
        {
            StopSessionTransport();
        }
        else
        {
            BeginHosting();
        }

        RefreshEntries(entries);
    }

    private static void BeginHosting()
    {
        LanTransport.InitializeHost();
        LanSession.State = LanState.Hosting;
        DevMenuLanProtocol.Reset();
    }

    private static void StopSessionTransport()
    {
        LanTransport.Close();
        DevMenuLanProtocol.Reset();
        if (LanSession.Role == LanRole.Client)
            LanSession.ResetClientToIdle();
        else
            LanSession.State = LanState.Idle;
    }

    private static void HandleClientAction(DevMenu menu, Game game, IList<string> entries)
    {
        if (LanSession.Mode == NetworkMode.Steam && LanSession.State == LanState.Hosting)
            StopSessionTransport();

        switch (LanSession.State)
        {
            case LanState.Connected or LanState.Searching: StopSessionTransport(); break;
            case LanState.Idle when LanSession.Mode == NetworkMode.Steam:
                SteamTransport.OpenFriendsOverlay();
                game.Audio?.PlaySfx(menu.RingRightSound);
                break;
            case LanState.Idle:
                LanTransport.InitializeClient();
                LanSession.State = LanState.Searching;
                DevMenuLanProtocol.Reset();
                DevMenuLanProtocol.SendClientSearch(_endpoint);
                break;
        }

        RefreshEntries(entries);
    }

    private static void StartHostMatch(DevMenu menu, Game game)
    {
        game.ClearLevelDataAll();
        LanSession.SetSlotViewSize(0, WindowManager.Resolution);
        DevMenuLanProtocol.BroadcastGameStart();
        LanSession.State = LanState.InGame;
        LanSession.LocalPlayerIndex = 0;
        game.Session.PlayerMain = LanSession.GetSlotCharacter(0);
        game.Session.PlayerCpu = LanSession.GetSlotCharacter(1);
        Room.Current.LocalPlayerIndex = 0;
        game.SetPhysicsTickRate(LanSession.HostTickRate);
        game.ChangeScene(menu.GetRoomScenePath(LanSession.StageIndex));
    }

    private static void OnEndpointConfigured(DevMenu menu, DevMenuLanEndpoint endpoint) =>
        SaveEndpointAndRefresh(endpoint, menu.GetCategoryMutableEntries(menu.CategoryId));

    private static void SaveEndpointAndRefresh(DevMenuLanEndpoint endpoint, IList<string> entries)
    {
        _endpoint = endpoint;
        Settings.LanTargetAddress = _endpoint.FormatForStorage();
        SaveSystem.SaveSettings();
        RefreshEntries(entries);
    }

    private static void OnSteamInviteAccepted()
    {
        if (_activeMenu is not null)
            RefreshAndRedraw(_activeMenu);
    }

    private static void RefreshAndRedraw(DevMenu menu)
    {
        RefreshEntriesAndClampOption(menu.GetCategoryMutableEntries(menu.CategoryId), menu);
        menu.QueueRedraw();
    }
}
