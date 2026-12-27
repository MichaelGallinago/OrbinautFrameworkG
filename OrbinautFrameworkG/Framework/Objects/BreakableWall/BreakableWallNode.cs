using Framework.Culling;
using Framework.GameObjects;
using Framework.Input;
using Framework.Objects.Piece;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.BreakableWall;

[GameObject]
[Solid]
[Culler(CullAction.Pause)]
public sealed partial class BreakableWallNode : AnimatedSprite2D
{
    private const float PushBackDistance = 4f;
    private const float SmashVelocityX = 6f;
    private const float SmashVelocityYBase = -6f;
    private const float SmashVelocityYStep = 4f;
    private const float MinBreakSpeed = 4f;
    private const float RumbleTime = 0.35f;
    private const int PieceColumns = 2;
    private const int PieceRows = 4;
    private const float PieceSlowdownOffsetX = 2f;
    private const float PieceOffsetX = 8f;
    private const float PieceOffsetY = 24f;
    private const int PieceSize = 16;


    [Export] private AudioStream _sound = null!;


    [Export] public bool KnucklesOnly { get; set; }
    [Export] public int ImageIndex { get; set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        int playerCount = Room.Current.PlayerCount;
        for (var i = 0; i < playerCount; i++)
            if (!TryHandlePlayer(i, game))
                return;
    }

    public override void _Ready()
    {
        if (SpriteFrames is not null)
            Animator.Start(SpriteFrames, ImageIndex, 0, 0);
    }

    private bool TryHandlePlayer(int playerIndex, Game game)
    {
        PlayerNode? player = Room.Current.GetPlayer(playerIndex);
        if (player is null) return true;

        float velocityX = player.VelocityX;
        Solid.Resolve(player, SolidType.Sides);

        if (KnucklesOnly && player.PlayerType != PlayerCharacter.Knuckles) return true;

        ShieldType shield = game.Session.GetPlayerShield(player.PlayerIndex);
        SolidTouch side = velocityX >= 0f ? SolidTouch.Left : SolidTouch.Right;

        if (Solid.Touch[player.PlayerIndex] != side) return true;
        if (!CanBreakWall(player, shield, velocityX)) return true;

        PreparePlayerBreak(player, velocityX);
        Break(game, player, playerIndex);
        return false;
    }

    private static bool CanBreakWall(PlayerNode player, ShieldType shield, float velocityX) =>
        (player is { Animation: PlayerAnimation.Spin, IsGrounded: true } && MathF.Abs(velocityX) >= MinBreakSpeed) ||
        player.PlayerType == PlayerCharacter.Knuckles ||
        player.Action == PlayerAction.HammerSpin ||
        player.Animation == PlayerAnimation.HammerDash ||
        player.SuperTimer > 0 ||
        (player.ShieldState == ShieldState.Active && shield == ShieldType.Fire);

    private static void PreparePlayerBreak(PlayerNode player, float velocityX)
    {
        if (player is { Action: PlayerAction.Glide, GlideState: GlideState.Air })
            player.ReleaseGlide(0);

        player.Position = new Vector2(player.Position.X - PushBackDistance * MathF.Sign(velocityX), player.Position.Y);
        player.VelocityX = velocityX;
        player.Speed = velocityX;
        player.SetPushAnimationBy = null;
    }

    private void Break(Game game, PlayerNode player, int playerIndex)
    {
        int smashDirection = MathF.Floor(player.Position.X) >= MathF.Floor(Position.X) ? 1 : -1;

        for (var i = 0; i < PieceColumns; i++)
        for (var j = 0; j < PieceRows; j++)
            SpawnPiece(smashDirection, j, i);

        game.Audio?.PlaySfx(_sound);
        game.Input.SetRumble(playerIndex, RumbleTime, InputSystem.RumbleStrong);

        Destroy();
    }

    private void SpawnPiece(int smashDirection, int j, int i)
    {
        float velocityX = SmashVelocityX * smashDirection;
        float velocityY = SmashVelocityYBase + SmashVelocityYStep * j;

        if ((smashDirection == -1 && i == 1) || (smashDirection == 1 && i == 0))
        {
            velocityX -= PieceSlowdownOffsetX * MathF.Sign(velocityX);
            velocityY -= MathF.Sign(velocityY);
        }

        PieceNode piece = Room.Current.SpawnObject<PieceNode>(
            Position.X - PieceOffsetX + PieceSize * i, Position.Y - PieceOffsetY + PieceSize * j, ZIndex);

        piece.SetPiece(
            SpriteFrames,
            ImageIndex,
            PieceSize * i,
            PieceSize * j,
            PieceSize,
            PieceSize,
            velocityX,
            velocityY,
            0,
            false,
            false,
            false);
    }
}
