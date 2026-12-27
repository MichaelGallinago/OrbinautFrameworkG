using Framework.Collision;
using Framework.GameObjects;
using Framework.Input;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Movement;

public static class PlayerBalance
{
    private const float EdgeFloorMinDistance = 12f;
    private const float CheckOffsetLeft = 5f;
    private const float CheckOffsetRight = 6f;
    private const float SolidEdgeInset = 2f;
    private const float SolidPanicInsetLeft = 4f;
    private const float SolidPanicInsetRight = 3f;
    private const float SlopeMinDifference = MathG.EighthCircle;
    private const float SlopeMaxDifference = MathG.ThreeEighthCircle;

    public static void Update(PlayerNode player)
    {
        if (player.Action is PlayerAction.SpinDash or PlayerAction.Dash || player.Speed != 0f) return;

        Game game = Game.Current;

        if (game.Rules.PlayerPhysics == PhysicsSet.SK)
            if (player.InputDown.IsDown(InputAction.Down) ||
                (player.InputDown.IsDown(InputAction.Up) && game.Rules.Dash))
                return;

        switch (player.OnObject)
        {
            case null: UpdateTerrainBalance(player); break;
            case { IsAlive: true, Solid.Balance: true } onSolid: UpdateSolidBalance(player, onSolid); break;
        }
    }

    private static void UpdateTerrainBalance(PlayerNode player)
    {
        if (Quadrant.FromAngle(player.Angle) != Quadrant.Down) return;

        TileQuery? tileQuery = player.TileQuery;
        if (tileQuery is null) return;

        TileCheckResult floorData = tileQuery.CheckVerticalExtended(
            player.Position.X, player.Position.Y + player.RadiusY - 1f, 1, player.SecondaryLayer);

        if (floorData.Distance < EdgeFloorMinDistance) return;

        float floorAngle = floorData.Angle;
        float slopeDifference = MathF.Abs(player.Angle % MathF.PI - floorAngle % MathF.PI);

        if (!floorAngle.IsExactlyEqual(TileQuery.EmptyAngle) &&
            slopeDifference is >= SlopeMinDifference and <= SlopeMaxDifference) return;

        if (player.FloorAngleSide == 1)
        {
            bool isPanic = tileQuery.CheckVertical(
                player.Position.X + CheckOffsetLeft, player.Position.Y + player.RadiusY - 1f, 1,
                player.SecondaryLayer) >= EdgeFloorMinDistance;
            Balance(player, -1, isPanic);
        }
        else if (player.FloorAngleSide == -1)
        {
            bool isPanic = tileQuery.CheckVertical(
                player.Position.X - CheckOffsetRight, player.Position.Y + player.RadiusY - 1f, 1,
                player.SecondaryLayer) >= EdgeFloorMinDistance;
            Balance(player, 1, isPanic);
        }
    }

    private static void UpdateSolidBalance(PlayerNode player, IGameObject onSolid)
    {
        float positionX = MathF.Floor(player.Position.X);
        Rect2 boundingBox = onSolid.GetBoundingBox();
        float leftEdge = MathF.Floor(boundingBox.Position.X) + SolidEdgeInset;
        float rightEdge = MathF.Floor(boundingBox.End.X - 1f) - SolidEdgeInset;

        if (positionX < leftEdge)
            Balance(player, -1, positionX < leftEdge - SolidPanicInsetLeft);
        else if (positionX > rightEdge)
            Balance(player, 1, positionX > rightEdge + SolidPanicInsetRight);
    }

    private static void Balance(PlayerNode player, int direction, bool isPanic)
    {
        switch (player.PlayerType)
        {
            case PlayerCharacter.Sonic:
                if (player.SuperTimer > 0)
                {
                    player.Animation = PlayerAnimation.Balance;
                    player.Facing = direction;
                }
                else if (!isPanic)
                {
                    player.Animation = player.Facing == direction
                        ? PlayerAnimation.Balance
                        : PlayerAnimation.BalanceFlip;
                }
                else if (player.Facing == -direction)
                {
                    player.Animation = PlayerAnimation.BalanceTurn;
                    player.Facing = direction;
                }
                else if (player.Animation != PlayerAnimation.BalanceTurn)
                {
                    player.Animation = PlayerAnimation.BalancePanic;
                }

                break;

            case PlayerCharacter.Tails:
            case PlayerCharacter.Amy:
                player.Animation = PlayerAnimation.Balance;
                player.Facing = direction;
                break;

            case PlayerCharacter.Knuckles:
                if (player.Facing == direction)
                {
                    player.Animation = PlayerAnimation.Balance;
                }
                else if (player.Animation != PlayerAnimation.BalanceFlip)
                {
                    player.Animation = PlayerAnimation.BalanceFlip;
                    player.Facing = direction;
                }

                break;
        }
    }
}
