using Framework.Culling;
using Framework.GameObjects;
using Framework.Input;
using Framework.Objects.Piece;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.CollapsingFloor;

[GameObject]
[Solid]
[Culler(CullAction.Reset)]
public partial class CollapsingFloorNode : AnimatedSprite2D
{
    private const float RumbleTime = 0.65f;
    private const int FallWait = 8;
    private const int PieceSize = 16;
    private const int PieceCenterOffset = 8;
    private const int WaitRowStep = 2;
    private const int WaitColumnStep = 4;

    private bool _fallFlag;
    private int _waitTimer;

    [Export] private AudioStream _sound = null!;

    public CollapsingFloorState State { get; private set; }

    public virtual void ReCreate()
    {
        State = CollapsingFloorState.Idle;
        _fallFlag = false;
        _waitTimer = FallWait;
        Visible = true;

        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
            Animator.Start(frames, 0, 0, 1);
    }

    public virtual void EarlyUpdatePost()
    {
        Game game = Game.Current;

        switch (State)
        {
            case CollapsingFloorState.Idle: UpdateIdle(game); break;
            case CollapsingFloorState.Fall: UpdateFall(game); break;
        }
    }

    public override void _Ready()
    {
        ReCreate();
    }

    private void UpdateIdle(Game game)
    {
        foreach (PlayerNode player in Room.Current.Players)
        {
            Solid.Resolve(player, SolidType.Top);

            if (!_fallFlag)
                _fallFlag = player.OnObject == this;
        }

        if (!_fallFlag || !game.AdvanceBaseStep) return;

        if (_waitTimer > 0)
        {
            _waitTimer--;
            return;
        }

        Collapse(game);
    }

    private void Collapse(Game game)
    {
        bool isFlipped = Scale.X < 0f;
        int waitTimer = SpawnCollapsePieces(GetSpriteRect(), isFlipped);

        Visible = false;
        State = CollapsingFloorState.Fall;
        _waitTimer = waitTimer;

        int playerCount = Room.Current.PlayerCount;
        for (var i = 0; i < playerCount; i++)
            if (Solid.Touch[i] == SolidTouch.Top)
                game.Input.SetRumble(i, RumbleTime, InputSystem.RumbleStrong);

        game.Audio?.PlaySfx(_sound);
    }

    private int SpawnCollapsePieces(Rect2 bounds, bool isFlipped)
    {
        int columns = (int)bounds.Size.X / PieceSize;
        int rows = (int)bounds.Size.Y / PieceSize;
        if (columns <= 0 || rows <= 0) return 0;

        int maxWait = (rows - 1) * WaitRowStep + (columns - 1) * WaitColumnStep;
        SpriteFrames? frames = SpriteFrames;
        if (frames is null) return maxWait;

        float cornerX = MathF.Floor(bounds.Position.X);
        float cornerY = MathF.Floor(bounds.Position.Y);
        Room room = Room.Current;

        for (var column = 0; column < columns; column++)
        {
            int startX = column * PieceSize;
            int offsetX = isFlipped ? (columns - 1 - column) * PieceSize : startX;
            float spawnX = cornerX + offsetX + PieceCenterOffset;

            for (var row = 0; row < rows; row++)
            {
                int offsetY = (rows - 1 - row) * PieceSize;
                int waitTimer = row * WaitRowStep + column * WaitColumnStep;
                PieceNode piece = room.SpawnObject<PieceNode>(spawnX, cornerY + offsetY + PieceCenterOffset, ZIndex);
                piece.SetPiece(
                    frames, 0,
                    startX, offsetY,
                    PieceSize, PieceSize,
                    0f, 0f, waitTimer,
                    isFlipped, false, false);
            }
        }

        return maxWait;
    }

    private void UpdateFall(Game game)
    {
        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        foreach (PlayerNode player in players)
            Solid.Resolve(player, SolidType.TopNoLand);

        if (!game.AdvanceBaseStep) return;

        if (_waitTimer > 0)
        {
            _waitTimer--;
            return;
        }

        foreach (PlayerNode player in players)
            player.ReleaseFromSolid(this);

        State = CollapsingFloorState.Destroyed;
    }
}
