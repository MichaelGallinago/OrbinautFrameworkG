using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Player.Debug;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Bridge;

[Tool]
[GameObject]
[Solid(false)]
[Culler(CullAction.Pause)]
[EditorRedraw]
public sealed partial class BridgeNode : Node2D, IDebugFramesProvider
{
    private const float LerpValue = 0.25f;
    private const float SagAngleIncrement = 4f * MathG.AngleIncrement;
    private const float MaxPlankSagStep = 2f;
    private const float BoundsHalfHeight = 8f;
    private const float BoundsHeight = 16f;
    private readonly List<float> _plankMaxSag = [];
    private readonly List<float> _plankSagOffset = [];
    private readonly List<Sprite2D> _plankSprites = [];
    private readonly List<float> _plankX = [];
    private readonly int[] _playerPlankIndex = [1, 1, 1, 1, 1, 1, 1, 1];
    private readonly List<PlayerNode> _playersOnBridge = [];

    private int _peakSagPlankIndex;
    private float _peakSagValue;
    private int _plankCount;
    private float _plankWidth;
    private float _plankWidthHalf;
    private float _sagAngle;
    private bool _wasAtRest = true;


    [Export]
    public SpriteFrames Frames
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    } = null!;

    public SpriteFrames DebugFrames => Frames;

    public Rect2 GetBoundingBox()
    {
        if (_plankWidth <= 0f)
        {
            Texture2D? texture = Frames.GetFrameTexture(Animator.DefaultAnimationName, 0);
            if (texture is not null)
            {
                _plankWidth = texture.GetSize().X;
                _plankCount = Math.Max(1, (int)MathF.Round(Scale.X));
            }
        }

        float totalWidth = _plankCount * _plankWidth;
        return new Rect2(Position.X - totalWidth * 0.5f, Position.Y - BoundsHalfHeight, totalWidth, BoundsHeight);
    }

    public void ReCreate()
    {
        ReCreateCore();
        _sagAngle = 0f;
        _wasAtRest = true;
        _playersOnBridge.Clear();
        float x = Position.X;
        for (var i = 0; i < _plankSprites.Count; i++)
        {
            _plankSagOffset[i] = 0f;
            _plankSprites[i].Position = new Vector2(_plankX[i] - x, 0f);
        }
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        bool smoothSag = game.Rules.RotationMode == RotationMode.Mania;

        UpdatePlayersOnBridge(out bool someoneOnBridge);

        float sagIncrement = SagAngleIncrement * game.StepScale;
        if (!UpdateSagAngle(someoneOnBridge, sagIncrement)) return;

        float sagSine = MathG.Sin(_sagAngle);
        float stepScale = game.StepScale;
        float lerp = stepScale.IsExactlyEqual(1f) ? LerpValue : 1f - MathG.Pow(1f - LerpValue, stepScale);

        for (var i = 0; i < _plankCount; i++)
            RecalculatePlankSag(i, smoothSag, lerp, sagSine);

        for (int i = _playersOnBridge.Count - 1; i >= 0; i--)
            MovePlayerOnPlank(i, sagSine);
    }

    public override void _Draw()
    {
#if TOOLS
        if (!Engine.IsEditorHint()) return;

        Texture2D? texture = Frames.GetFrameTexture(Animator.DefaultAnimationName, 0);
        if (texture is null) return;

        int plankCount = Math.Max(1, (int)MathF.Round(MathF.Abs(Scale.X)));
        float plankWidth = texture.GetSize().X;
        float plankWidthHalf = MathF.Floor(plankWidth * 0.5f);

        Vector2 offset = OriginSpriteFrames.GetCenterOffset(Frames);
        Vector2 textureSize = texture.GetSize();

        float inverseScaleX = Scale.X != 0f ? 1f / Scale.X : 1f;
        float inverseScaleY = Scale.Y != 0f ? 1f / Scale.Y : 1f;

        DrawSetTransform(Vector2.Zero, 0f, new Vector2(inverseScaleX, inverseScaleY));

        for (var i = 0; i < plankCount; i++)
        {
            float localX = -plankCount * plankWidthHalf + plankWidth * i + plankWidthHalf;
            DrawTexture(texture, new Vector2(
                localX - textureSize.X * 0.5f + offset.X,
                -textureSize.Y * 0.5f + offset.Y));
        }
#endif
    }

    public override void _Ready()
    {
#if TOOLS
        if (Engine.IsEditorHint()) return;
#endif


        Texture2D? texture = Frames.GetFrameTexture(Animator.DefaultAnimationName, 0);
        if (texture is null) return;

        Vector2 plankOffset = OriginSpriteFrames.GetCenterOffset(Frames);

        _plankWidth = texture.GetSize().X;
        _plankWidthHalf = MathF.Floor(_plankWidth * 0.5f);
        _plankCount = Math.Max(1, (int)MathF.Round(Scale.X));
        Scale = Vector2.One;

        float x = Position.X;

        for (var i = 0; i < _plankCount; i++)
        {
            float plankX = x - _plankCount * _plankWidthHalf + _plankWidth * i + _plankWidthHalf;
            _plankX.Add(plankX);
            _plankSagOffset.Add(0f);
            _plankMaxSag.Add(
                i < MathF.Floor(_plankCount * 0.5f) ? (i + 1) * MaxPlankSagStep : (_plankCount - i) * MaxPlankSagStep);

            Sprite2D plank = new()
            {
                Name = "Plank" + i,
                Texture = texture,
                Centered = true,
                UseParentMaterial = true,
                Offset = plankOffset,
                Position = new Vector2(plankX - x, 0f)
            };
            AddChild(plank);
            _plankSprites.Add(plank);
        }
    }

    private void UpdatePlayersOnBridge(out bool someoneOnBridge)
    {
        var currentMaxSag = 0f;
        someoneOnBridge = false;

        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        for (var i = 0; i < players.Length; i++)
            UpdatePlayerOnBridge(players[i], i, ref currentMaxSag, ref someoneOnBridge);
    }

    private void UpdatePlayerOnBridge(
        PlayerNode player,
        int playerIndex,
        ref float currentMaxSag,
        ref bool someoneOnBridge)
    {
        Solid.Resolve(player, SolidType.Top);

        if (player.OnObject != this)
        {
            _playersOnBridge.Remove(player);
            return;
        }

        if (!_playersOnBridge.Contains(player))
            _playersOnBridge.Add(player);

        someoneOnBridge = true;

        int plankIndex = (int)Math.Clamp(
            MathF.Floor(MathF.Floor(player.Position.X - Position.X + _plankCount * _plankWidthHalf) / _plankWidth) +
            1f,
            1f, _plankCount) - 1;

        float plankSag = _plankMaxSag[plankIndex];

        if (plankSag > currentMaxSag)
        {
            _peakSagPlankIndex = plankIndex + 1;
            _peakSagValue = plankSag;
            currentMaxSag = plankSag;
        }

        _playerPlankIndex[playerIndex] = plankIndex;
    }

    private bool UpdateSagAngle(bool someoneOnBridge, float sagIncrement)
    {
        if (someoneOnBridge)
        {
            _wasAtRest = false;
            if (_sagAngle < MathG.QuarterCircle)
                _sagAngle += sagIncrement;
            return true;
        }

        if (_sagAngle > 0f)
        {
            _sagAngle -= sagIncrement;
            if (_sagAngle <= 0f)
                _sagAngle = 0f;
            return true;
        }

        if (_wasAtRest) return false;

        _sagAngle = 0f;
        _wasAtRest = true;
        return true;
    }

    private void MovePlayerOnPlank(int index, float sagSine)
    {
        PlayerNode player = _playersOnBridge[index];
        if (!player.IsAlive)
        {
            _playersOnBridge.RemoveAt(index);
            return;
        }

        float sagOffset = MathF.Round(_plankSagOffset[_playerPlankIndex[player.PlayerIndex]] * sagSine);
        Vector2 position = player.Position;
        position.Y += sagOffset;
        player.Position = position;
    }

    private void RecalculatePlankSag(int index, bool smoothSag, float lerp, float sagSine)
    {
        float distanceFromPeak = MathF.Abs(index + 1 - _peakSagPlankIndex);
        var sagStrength = 1f;

        int sagIndex = index < _peakSagPlankIndex ? _peakSagPlankIndex : _plankCount - _peakSagPlankIndex + 1;
        sagStrength -= distanceFromPeak / sagIndex;

        float targetSagOffset = _peakSagValue * MathG.Sin(MathG.QuarterCircle * sagStrength);

        float previousOffset = _plankSagOffset[index];
        float offset = smoothSag ? previousOffset + (targetSagOffset - previousOffset) * lerp : targetSagOffset;
        Vector2 position = Position;

        _plankSagOffset[index] = offset;
        float plankY = position.Y + offset * sagSine;

        Sprite2D plank = _plankSprites[index];
        plank.Position = new Vector2(_plankX[index], plankY) - position;
    }
}
