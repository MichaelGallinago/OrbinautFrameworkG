using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Bubble;

[GameObject]
[Culler(CullAction.Reset)]
[AutoAnimate(16)]
public sealed partial class AirBubbler : AnimatedSprite2D
{
    private const int DelayMin = 128;
    private const int DelayMax = 255;
    private const int ProduceBubblesMin = 1;
    private const int ProduceBubblesMax = 6;
    private const int BubbleGapMin = 0;
    private const int BubbleGapMax = 31;
    private const int BubbleXSpreadMin = -8;
    private const int BubbleXSpreadMax = 7;

    private static readonly byte[][] TypeArrays =
    [
        [0, 0, 0, 0, 1, 0],
        [0, 0, 0, 1, 0, 0],
        [1, 0, 1, 0, 0, 0],
        [0, 1, 0, 0, 1, 0]
    ];

    private int _bubbleIndex;
    private int _bubblesToSpawn;
    private int _largeBubbleIndex;
    private int _randomTime;
    private AirBubblerState _state = AirBubblerState.Idle;
    private int _typeArrayToUse;
    private int _waitCycle;
    private int _waitTime;

    [Export] private int _rate = 1;
    [Export] private PackedScene _bubblePrefab = null!;

    public void ReCreate()
    {
        _state = AirBubblerState.Idle;
        _waitTime = GetRandomDelay();
        _waitCycle = 0;
        _randomTime = 0;
        _bubblesToSpawn = 0;
        _bubbleIndex = 0;
        _largeBubbleIndex = 0;
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        float? waterLevel = Room.Current.WaterLevel;
        bool submerged = waterLevel is not null && Position.Y >= waterLevel.Value;

        Visible = submerged;

        if (!submerged || !IsDrawn() || !game.AdvanceBaseStep) return;

        if (_state == AirBubblerState.Idle && UpdateIdle())
            _state = AirBubblerState.Produce;

        if (_state == AirBubblerState.Produce)
            UpdateProduce();
    }

    public override void _Ready()
    {
        _waitTime = GetRandomDelay();
    }

    private bool UpdateIdle()
    {
        if (--_waitTime != 0) return false;

        _typeArrayToUse = GameRandom.Range(0, TypeArrays.Length - 1);
        _bubblesToSpawn = GameRandom.Range(ProduceBubblesMin, ProduceBubblesMax);
        _largeBubbleIndex = GameRandom.Range(0, _bubblesToSpawn - 1);
        _bubbleIndex = 0;
        return true;
    }

    private void UpdateProduce()
    {
        if (--_randomTime > 0) return;

        BubbleType bubbleType = _bubbleIndex == _largeBubbleIndex && _waitCycle % _rate == 0
            ? BubbleType.Large
            : (BubbleType)TypeArrays[_typeArrayToUse][_bubbleIndex];

        float spawnPositionX = Position.X + GameRandom.Range(BubbleXSpreadMin, BubbleXSpreadMax);
        BubbleNode bubble = Room.Current.SpawnObject<BubbleNode>(_bubblePrefab, spawnPositionX, Position.Y);

        bubble.Type = bubbleType;
        bubble.WobbleDirection = GameRandom.Sign();

        if (--_bubblesToSpawn > 0)
        {
            _bubbleIndex++;
            _randomTime = GameRandom.Range(BubbleGapMin, BubbleGapMax);
        }
        else
        {
            _waitTime = GetRandomDelay();
            _waitCycle++;
            _state = AirBubblerState.Idle;
        }
    }

    private static int GetRandomDelay() => GameRandom.Range(DelayMin, DelayMax);
}
