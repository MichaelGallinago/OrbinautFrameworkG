using Framework.Audio;
using Framework.Camera;
using Framework.Core;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Input;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Player.Debug;

/// <summary>
///     Handles player debug placement mode behaviour, input handling, and spawning.
/// </summary>
public static class PlayerDebugMode
{
    private const float SpeedStep = 0.046875f;
    private const float SpeedMax = 16f;

    /// <summary>
    ///     Resets player debug placement indices and preview sprite visibility.
    /// </summary>
    public static void Initialize(PlayerNode player)
    {
        player.DebugState.Reset();
        player.DebugSprite.Visible = false;
        player.DebugSprite.Texture = null;

        if (player.Sprite is not null)
            player.Sprite.Visible = true;
    }

    /// <summary>
    ///     Retrieves the spawnable prefabs for the current player or active room.
    /// </summary>
    public static ReadOnlySpan<PackedScene> GetPrefabs(PlayerNode player)
    {
        if (player.DebugState.Prefabs.Length > 0) return player.DebugState.Prefabs;

        return Room.HasCurrent && Room.Current.DebugSpawnObjects is { Objects.Length: > 0 } debugSpawn
            ? debugSpawn.Objects
            : PlayerDebugCatalog.DefaultPrefabs;
    }

    /// <summary>
    ///     Transitions player into debug placement mode if permitted.
    /// </summary>
    public static bool Enter(PlayerNode player)
    {
        Game game = Game.Current;

        if (player.IsCpu || game is { DevMode: false, EnableDebugMode: false }) return false;
        if (player.State == PlayerState.Death && player.DeathState != DeathState.Wait) return false;
        if (!player.InputPress.IsPressed(InputAction.Action2)) return false;

        PlayerDebugCatalog.WarmUp();
        player.ResetSubstate();
        player.State = PlayerState.DebugMode;
        player.DebugState.LastIndex = -1;
        player.Sprite?.Visible = false;
        player.DebugSprite.Visible = true;
        player.DebugSprite.Rotation = 0f;

        player.OnObject = null;
        player.Modulate = new Color(player.Modulate.R, player.Modulate.G, player.Modulate.B);
        player.Visible = true;
        player.ZAsRelative = true;
        player.ZIndex = player.BaseZIndex;

        ViewData? viewData = player.ViewDataReference;
        if (viewData is not null && viewData.Index == player.PlayerIndex)
            viewData.AllowUpdates = true;

        if (game.State == GameState.StopObjects)
        {
            game.SetState(GameState.Normal);
            game.AllowPause = true;
            if (Room.HasCurrent)
                Room.Current.RestoreStoppedObjects();
        }

        AudioSystem? audio = game.Audio;
        if (audio is null) return true;

        bool isDrowning = audio.GetBgmChannelStream(0) == player.Sounds.BgmDrowning;
        if (!audio.IsBgmPlaying() || isDrowning)
            player.RestartBgm(game.Stage.BgmTrack);

        return true;
    }

    /// <summary>
    ///     Transitions player out of debug placement mode back into normal gameplay.
    /// </summary>
    public static void Exit(PlayerNode player)
    {
        if (player.State != PlayerState.DebugMode) return;

        player.State = PlayerState.Default;
        player.Animation = PlayerAnimation.Move;
        player.IsUnderwater = false;
        player.DebugState.Speed = 0f;
        player.Speed = 0f;
        player.VelocityX = 0f;
        player.VelocityY = 0f;
        player.ResetGravity();
        player.DebugState.LastIndex = -1;
        player.DebugSprite.Visible = false;
        player.DebugSprite.Texture = null;
        player.Sprite?.Visible = true;

        Vector2 position = player.Position;
        position.X = MathF.Floor(position.X);
        position.Y = MathF.Floor(position.Y);
        player.Position = position;
        player.UpdateAnimation();
    }

    /// <summary>
    ///     Updates player debug movement and handles prefab selection and placement inputs.
    /// </summary>
    public static void Update(PlayerNode player)
    {
        UpdateMovement(player);
        UpdateActions(player);
    }

    /// <summary>
    ///     Updates player debug sprite to render the static preview texture of the selected debug object.
    /// </summary>
    public static void Draw(PlayerNode player)
    {
        ReadOnlySpan<PackedScene> prefabs = GetPrefabs(player);
        if (prefabs.Length == 0) return;

        if (player.DebugState.Index < 0 || player.DebugState.Index >= prefabs.Length)
            player.DebugState.Index = 0;

        Sprite2D debugSprite = player.DebugSprite;

        if (player.DebugState.Index != player.DebugState.LastIndex)
        {
            player.DebugState.LastIndex = player.DebugState.Index;
            PackedScene prefab = prefabs[player.DebugState.Index];
            DebugPreview? preview = PlayerDebugCatalog.GetDebugPreview(prefab);
            if (preview is not null)
            {
                debugSprite.Texture = preview.Value.Texture;
                debugSprite.Offset = preview.Value.Offset;
                debugSprite.Centered = preview.Value.Centered;
            }
            else
            {
                debugSprite.Texture = null;
            }
        }

        debugSprite.Visible = true;
        debugSprite.Rotation = 0f;
        player.Modulate = new Color(player.Modulate.R, player.Modulate.G, player.Modulate.B);
    }

    private static void UpdateMovement(PlayerNode player)
    {
        if (!player.InputDown.IsDown(InputAction.Up) && !player.InputDown.IsDown(InputAction.Down) &&
            !player.InputDown.IsDown(InputAction.Left) && !player.InputDown.IsDown(InputAction.Right))
        {
            player.DebugState.Speed = 0f;
            return;
        }

        player.DebugState.Speed = Math.Min(player.DebugState.Speed + SpeedStep * player.StepScale, SpeedMax);
        float stepDistance = player.DebugState.Speed * player.StepScale;
        Vector2 position = player.Position;

        if (player.InputDown.IsDown(InputAction.Up))
            position.Y -= stepDistance;

        if (player.InputDown.IsDown(InputAction.Down))
            position.Y += stepDistance;

        if (player.InputDown.IsDown(InputAction.Left))
            position.X -= stepDistance;

        if (player.InputDown.IsDown(InputAction.Right))
            position.X += stepDistance;

        player.Position = ClampToBounds(player, position);
    }

    private static Vector2 ClampToBounds(PlayerNode player, Vector2 position)
    {
        ViewData? viewData = player.ViewDataReference;
        if (viewData is null) return position;

        return new Vector2(
            Math.Clamp(position.X, viewData.LeftBound, viewData.RightBound - 1f),
            Math.Clamp(position.Y, viewData.TopBound, viewData.BottomBound - 1f));
    }

    private static void UpdateActions(PlayerNode player)
    {
        ReadOnlySpan<PackedScene> prefabs = GetPrefabs(player);
        int maxIndex = prefabs.Length - 1;

        if (player.InputPress.IsPressed(InputAction.Action1))
        {
            CycleNext(player, maxIndex);
        }
        else if (player.InputPress.IsPressed(InputAction.Action3))
        {
            if (player.InputDown.IsDown(InputAction.Action1))
                CyclePrevious(player, maxIndex);
            else if (maxIndex >= 0)
                SpawnObject(player, prefabs[player.DebugState.Index]);
        }
        else if (player.InputPress.IsPressed(InputAction.Action2))
        {
            Exit(player);
        }
    }

    private static void CycleNext(PlayerNode player, int maxIndex)
    {
        if (++player.DebugState.Index > maxIndex)
            player.DebugState.Index = 0;
    }

    private static void CyclePrevious(PlayerNode player, int maxIndex)
    {
        if (--player.DebugState.Index < 0)
            player.DebugState.Index = maxIndex;
    }

    private static void SpawnObject(PlayerNode player, PackedScene prefab)
    {
        if (prefab.Instantiate() is not Node2D instance) return;

        instance.Position = player.Position;
        instance.Scale = new Vector2(player.Facing, 1f);

        Node targetParent = Room.HasCurrent
            ? Room.Current.ResolveObjectsParent()
            : player.GetParent() ?? player;
        targetParent.AddChild(instance);

        if (instance is IGameObject { Culler: { } culler })
            culler.Action = CullAction.Destroy;
    }
}
