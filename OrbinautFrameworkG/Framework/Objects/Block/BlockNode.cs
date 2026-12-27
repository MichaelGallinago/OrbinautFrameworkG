using System.Runtime.CompilerServices;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Input;
using Framework.Objects.Piece;
using Framework.Objects.Score;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Block;

[GameObject]
[Solid]
[Culler(CullAction.Pause)]
public sealed partial class BlockNode : Sprite2D
{
    private const float BreakVelocityY = -3f;
    private const float RumbleTime = 0.35f;
    private const int PieceGridSize = 2;
    private const float PieceVelocityX = -2f;
    private const float PieceVelocityY = -2f;
    private const float PieceOffset = 8f;
    private const int PieceSpacing = 16;

    [Export] private AudioStream _sound = null!;

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        foreach (PlayerNode player in Room.Current.Players)
            if (TryBreakForPlayer(game, player))
                return;
    }

    private bool TryBreakForPlayer(Game game, PlayerNode player)
    {
        bool isSpinning = player.Animation == PlayerAnimation.Spin;
        Solid.Resolve(player, isSpinning ? SolidType.FullNoLand : SolidType.Full);

        if (!isSpinning || Solid.Touch[player.PlayerIndex] != SolidTouch.Top) return false;

        Break(game, player);
        return true;
    }

    private void Break(Game game, PlayerNode player)
    {
        player.IsGrounded = false;
        player.VelocityY = BreakVelocityY;
        player.ScoreCombo++;
        player.AddScore(player.ScoreCombo);

        ScoreNode score = Room.Current.SpawnObject<ScoreNode>(Position.X, Position.Y);
        score.Combo = player.ScoreCombo;

        Texture2D? texture = Texture;
        SpawnPieces(texture);

        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        for (var i = 0; i < players.Length; i++)
            if (players[i].ReleaseFromSolid(this))
                game.Input.SetRumble(i, RumbleTime, InputSystem.RumbleStrong);

        game.Audio?.PlaySfx(_sound);
        game.Input.SetRumble(player.PlayerIndex, RumbleTime, InputSystem.RumbleStrong);

        Destroy();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SpawnPieces(Texture2D? texture)
    {
        if (texture is null) return;

        for (var x = 0; x < PieceGridSize; x++)
        for (var y = 0; y < PieceGridSize; y++)
            SpawnPiece(x, y, texture);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SpawnPiece(int xIndex, int yIndex, Texture2D texture)
    {
        float velocityX = PieceVelocityX;
        float velocityY = PieceVelocityY;

        if (xIndex > 0)
            velocityX *= -1f;

        if (yIndex > 0)
        {
            velocityY *= 0.5f;
            velocityX *= 0.5f;
        }

        float spawnX = Position.X - PieceOffset + PieceSpacing * xIndex;
        float spawnY = Position.Y - PieceOffset + PieceSpacing * yIndex;
        int startX = PieceSpacing * xIndex;
        int startY = PieceSpacing * yIndex;
        PieceNode piece = Room.Current.SpawnObject<PieceNode>(spawnX, spawnY, ZIndex);
        piece.SetPiece(
            texture,
            startX,
            startY,
            PieceSpacing,
            PieceSpacing,
            velocityX,
            velocityY,
            0,
            false,
            false,
            false);
    }
}
