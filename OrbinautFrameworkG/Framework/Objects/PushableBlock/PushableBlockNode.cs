using Framework.Audio;
using Framework.Collision;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Input;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.PushableBlock;

[GameObject]
[Solid]
[Culler(CullAction.Reset)]
public sealed partial class PushableBlockNode : Sprite2D
{
    private const float PushPlayerSpeed = 0.25f;
    private const float LedgeVelocityX = 4f;
    private const float FloorSnapMaxDistance = 4f;
    private const float FallGravity = 0.09375f;
    private const float RumbleTime = 0.3f;
    private const int GridSize = 16;

    private TileQuery? _tileQuery;
    private float _velocityX;
    private float _velocityY;

    [Export] private AudioStream _pushSound = null!;


    public PushableBlockState State { get; private set; }

    [Export] public bool NoGravity { get; set; }

    public void ReCreate()
    {
        State = PushableBlockState.Grounded;
        _velocityX = 0f;
        _velocityY = 0f;
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        switch (State)
        {
            case PushableBlockState.Grounded: UpdateGrounded(game); break;
            case PushableBlockState.OnLedge: UpdateOnLedge(game); break;
            case PushableBlockState.Falling: UpdateFalling(); break;
        }
    }

    public override void _Ready()
    {
        State = PushableBlockState.Grounded;
        _velocityX = 0f;
        _velocityY = 0f;

        _tileQuery = Room.HasCurrent ? Room.Current.TileQuery : null;
    }

    private void UpdateGrounded(Game game)
    {
        if (!Room.HasCurrent) return;
        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        for (var i = 0; i < players.Length; i++)
            if (TryPushByPlayer(game, players[i], i))
                return;
    }

    private bool TryPushByPlayer(Game game, PlayerNode player, int playerIndex)
    {
        int direction = MathF.Sign(Position.X - player.Position.X);

        Solid.Resolve(player, SolidType.Full);

        if (!Solid.Push[player.PlayerIndex] || player.Facing != direction) return false;

        TileQuery? tileQuery = Room.Current.TileQuery ?? _tileQuery;
        if (tileQuery is null) return false;

        Rect2 bounds = GetBoundingBox();
        float wallX = direction == 1 ? bounds.End.X - 1f : bounds.Position.X;
        float wallDistance = tileQuery.CheckHorizontal(wallX, Position.Y, direction);

        if (wallDistance <= 0f) return false;

        player.Speed = PushPlayerSpeed * direction;
        player.VelocityX = 0f;

        if (!game.AdvanceBaseStep) return true;

        ApplyPushStep(game, player, playerIndex, direction, tileQuery, bounds);
        return true;
    }

    private void ApplyPushStep(
        Game game,
        PlayerNode player,
        int playerIndex,
        int direction,
        TileQuery tileQuery,
        Rect2 bounds)
    {
        player.Position = new Vector2(player.Position.X + direction, player.Position.Y);
        Position = new Vector2(Position.X + direction, Position.Y);

        AudioSystem? audio = game.Audio;
        if (audio is not null && !audio.IsSfxPlaying(_pushSound))
        {
            audio.PlaySfx(_pushSound);
            game.Input.SetRumble(playerIndex, RumbleTime, InputSystem.RumbleLight);
        }

        if (NoGravity) return;

        float floorDistance = tileQuery.CheckVertical(Position.X, bounds.End.Y - 1f, 1);
        if (floorDistance <= FloorSnapMaxDistance)
        {
            Position = new Vector2(Position.X, Position.Y + floorDistance);
        }
        else
        {
            player.ClearSolidPushBy(this);
            _velocityX = LedgeVelocityX * direction;
            State = PushableBlockState.OnLedge;
        }
    }

    private void UpdateOnLedge(Game game)
    {
        if (!game.AdvanceBaseStep) return;

        Position = new Vector2(Position.X + _velocityX, Position.Y);

        if ((int)MathF.Floor(Position.X / _velocityX) % (int)_velocityX != 0) return;
        Position = new Vector2(MathF.Round(Position.X / GridSize) * GridSize, Position.Y);
        State = PushableBlockState.Falling;
    }

    private void UpdateFalling()
    {
        Game game = Game.Current;

        TileQuery? tileQuery = Room.Current.TileQuery ?? _tileQuery;
        if (tileQuery is null) return;

        float stepScale = game.StepScale;
        float nextVelocityY = _velocityY + FallGravity * stepScale;

        float positionY = Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale);
        Position = new Vector2(Position.X, positionY);
        _velocityY = nextVelocityY;

        Rect2 bounds = GetBoundingBox();
        float floorDistance = tileQuery.CheckVertical(Position.X, bounds.End.Y - 1f, 1);

        if (floorDistance >= 0f) return;
        Position = new Vector2(Position.X, MathF.Round(Position.Y + floorDistance));
        _velocityY = 0f;
        State = PushableBlockState.Grounded;
    }
}
