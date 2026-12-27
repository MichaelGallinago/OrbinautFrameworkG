using Framework.Camera;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.SignPost;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Transition;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class TransitionSave : Node2D
{
    [Export] private SpriteFrames? _markerSpriteFrames;
    [Export] private bool _visibleBackground = true;

    public override void _Ready()
    {
        Room.Current.TransitionSave = this;
    }

    public override void _ExitTree()
    {
        if (Room.HasCurrent && Room.Current.TransitionSave == this)
            Room.Current.TransitionSave = null;
        ExitTreeCore();
    }

    public void SaveData()
    {
        Game game = Game.Current;

        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        var playerData = new StageTransitionData.PlayerTransitionData?[players.Length];
        for (var i = 0; i < players.Length; i++)
        {
            PlayerNode player = players[i];

            View? view = Room.Current.GetView(player.PlayerIndex);
            Vector2 viewPosition = view is not null ? new Vector2(view.FinalX, view.FinalY) : Vector2.Zero;
            playerData[i] = new StageTransitionData.PlayerTransitionData
            {
                Offset = Position - player.Position.Floor(),
                CameraOffset = Position - viewPosition,
                Facing = player.Facing,
                Shield = game.Session.GetPlayerShield(i)
            };
        }

        Vector2 markerOffset = Vector2.Zero;
        SpriteFrames? markerSpriteFrames = _markerSpriteFrames;
        int markerZIndex = ZIndex;

        SignPostNode? signPost = Room.Current.SignPost;
        if (signPost is not null)
        {
            markerSpriteFrames = signPost.SpriteFrames;
            markerZIndex = signPost.ZIndex;
            markerOffset = signPost.Position - Position;
        }

        game.Session.StageTransitionData = new StageTransitionData
        {
            PlayerData = playerData,
            MarkerOffset = markerOffset,
            MarkerSpriteFrames = markerSpriteFrames,
            MarkerZIndex = markerZIndex,
            BackgroundTransition = _visibleBackground,
            BackgroundDistance = Position,
            BackgroundScroll = new Vector2I(game.Stage.BackgroundScrollX, game.Stage.BackgroundScrollY),
            DeformationTimer = game.Deformation.Timer
        };
    }
}
