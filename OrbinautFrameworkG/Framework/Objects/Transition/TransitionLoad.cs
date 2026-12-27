using Framework.Camera;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Effects;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Transition;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class TransitionLoad : AnimatedSprite2D
{
    public void OnRoomStart() => ApplyTransition();

    public override void _Ready()
    {
        Visible = false;
        if (!RoomSpawner.IsLoadingRoom)
            ApplyTransition();
    }

    private void ApplyTransition()
    {
        Game game = Game.Current;

        StageTransitionData? data = game.Session.StageTransitionData;
        if (data is null) return;

        Vector2 markerPosition = Position;
        DisableCameraUpdates();
        ApplyPlayerData(game, data, markerPosition);

        if (data.BackgroundTransition)
            ApplyBackgroundTransition(game, data, markerPosition);

        game.Deformation.Timer = data.DeformationTimer;

        Position = markerPosition + data.MarkerOffset;
        ZIndex = data.MarkerZIndex;

        if (data.MarkerSpriteFrames is not null)
        {
            Animator.SetFrames(data.MarkerSpriteFrames);
            Animator.Clear(0);
            Visible = true;
        }

        game.Session.StageTransitionData = null;
    }

    private static void DisableCameraUpdates()
    {
        for (var v = 0; v < CullingConstants.ViewCount; v++)
            Room.Current.GetView(v)?.Data.AllowUpdates = false;
    }

    private static void ApplyPlayerData(Game game, StageTransitionData data, Vector2 markerPosition)
    {
        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        for (var i = 0; i < players.Length; i++)
        {
            if (i >= data.PlayerData.Length) continue;

            StageTransitionData.PlayerTransitionData? playerDataEntry = data.PlayerData[i];
            if (!playerDataEntry.HasValue) continue;

            StageTransitionData.PlayerTransitionData playerData = playerDataEntry.Value;

            PlayerNode player = players[i];

            player.Position = markerPosition - playerData.Offset;
            player.Facing = playerData.Facing;

            game.Session.SetPlayerShield(i, playerData.Shield);

            if (playerData.Shield != ShieldType.None)
                RestorePlayerShield(player);

            player.Replay.FillRecords(player);

            ViewData? viewData = player.ViewDataReference;
            View? view = viewData is not null
                ? viewData.Index == player.PlayerIndex ? Room.Current.GetView(viewData.Index) : null
                : Room.Current.GetView(player.PlayerIndex);
            if (view is not null)
                AlignCameraToBounds(view, markerPosition, playerData);
        }
    }

    private static void RestorePlayerShield(PlayerNode player)
    {
        Shield shield = Room.Current.SpawnObject<Shield>(player.ShieldPrefab, player.Position.X, player.Position.Y);
        shield.Player = player;
    }

    private static void AlignCameraToBounds(
        View view, Vector2 markerPosition, StageTransitionData.PlayerTransitionData playerData)
    {
        view.Data.RawX = markerPosition.X - playerData.CameraOffset.X;
        view.Data.RawY = markerPosition.Y - playerData.CameraOffset.Y;

        view.Data.LeftBound = view.Data.RawX;
        view.Data.TopBound = view.Data.RawY;
        view.Data.RightBound = view.Data.LeftBound + view.Width;
        view.Data.BottomBound = view.Data.TopBound + view.Height;

        view.Data.MaxVelocityX = 0f;
    }

    private static void ApplyBackgroundTransition(Game game, StageTransitionData data, Vector2 markerPosition)
    {
        Vector2 distance = data.BackgroundDistance - markerPosition;
        game.Stage.BackgroundDistanceX = distance.X;
        game.Stage.BackgroundDistanceY = distance.Y;
        game.Stage.BackgroundScrollX = data.BackgroundScroll.X;
        game.Stage.BackgroundScrollY = data.BackgroundScroll.Y;
    }
}
