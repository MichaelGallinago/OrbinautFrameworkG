using System.Runtime.CompilerServices;
using Framework.Animations;
using Framework.Core;
using Framework.GameObjects;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Background;

/// <summary>
///     A single parallax background layer. State, configuration and per-frame updates live here;
///     drawing is in <c>ParallaxDrawing.cs</c>, camera data is provided by <see cref="ParallaxCameraCache" />,
///     and editor preview is in <c>ParallaxTool.cs</c>.
/// </summary>
[GameObject(GameState.StopAll)]
public sealed partial class Parallax : Node2D
{
    private const float ScaledDisabled = -1f;
    private const float ScaleTargetTolerance = 0.001f;

    private static readonly StringName FramesAnimationStringName = Animator.DefaultAnimationName;
    private static readonly List<Parallax> ActiveRuntimeLayers = [];

    private Rid _canvasItemRid;
    private int[]? _deformationDataA;
    private int[]? _deformationDataB;
    private int _deformationOffset;
    private float _drawOffsetX;
    private float _drawOffsetY;
    private Vector2 _drawPosition;
    private ParallaxCameraPose _drawnCameraPose;
    private bool _forceRedraw = true;
    private int _frameCount;
    private ParallaxFrameRenderData[]? _frameRenderData;
    private Texture2D? _frameTexture;
    private Texture2D[]? _frameTextures;
    private SpriteFrames? _frames;
    private bool _isRegisteredRuntime;
    private bool _isVisibilityCached;
    private bool _isVisible = true;
    private ParallaxLineScrollRenderer _lineScroll;
    private Vector2 _origin;
    private float _scaleTargetY = ScaledDisabled;
    private ParallaxFrameRenderData _singleFrameRenderData;

    [Export] private float _factorX;
    [Export] private float _factorY;
    [Export] private float _scrollMultiplierX;
    [Export] private float _scrollMultiplierY;
    [Export] private float _lineFactorX;
    [Export] private float _lineHeight = ScaledDisabled;
    [Export] private float _frameDuration;

    public int Width { get; private set; }
    public int Height { get; private set; }

    public int FrameIndex { get; private set; }
    public int[]? DeformationData => _deformationDataB ?? _deformationDataA;
    public float DeformationFactor { get; private set; }
    public float DeformationSpeed { get; private set; }
    public Vector2 LastDrawPosition { get; private set; }
    public float LineHeight => _lineHeight;
    public float FactorX => _factorX;
    public float FactorY => _factorY;

    public bool UsesLineScrollShader =>
        !EngineState.IsEditor && HorizontalTiled && !VerticalTiled && _lineHeight > 0f && DeformationData is null;

    [Export]
    private SpriteFrames? Frames
    {
        get => _frames;
        set
        {
            _frames = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    private bool HorizontalTiled
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    private bool VerticalTiled
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    private float ScaleTargetY
    {
        get => _scaleTargetY;
        set
        {
            if (MathG.IsEqualApprox(_scaleTargetY, value, ScaleTargetTolerance)) return;
            _scaleTargetY = value;
            MarkRuntimeDirty();
        }
    }

    /// <summary>
    ///     Cached runtime visibility that avoids redundant native <see cref="CanvasItem.Visible" /> updates.
    /// </summary>
    public new bool Visible
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => !EngineState.IsEditor && _isVisibilityCached ? _isVisible : base.Visible;
        set
        {
            if (!EngineState.IsEditor && _isVisibilityCached && _isVisible == value) return;
            base.Visible = value;
            _isVisible = value;
            _isVisibilityCached = !EngineState.IsEditor;
        }
    }

    public override void _EnterTree()
    {
        bool configuredUseParent = UseParentMaterial;
        EnterTreeCore();
        UseParentMaterial = configuredUseParent;
        _canvasItemRid = GetCanvasItem();
        _forceRedraw = true;
        bool isEditor = EngineState.IsEditor;
        _isVisible = base.Visible;
        _isVisibilityCached = !isEditor;
        SetProcess(isEditor);
        if (!isEditor) RegisterRuntime();
        this.QueueRedrawInEditor();
    }

    public override void _Ready()
    {
#if TOOLS
        if (EngineState.IsEditor) return;
#endif
        SetProcess(false);
        RegisterRuntime();
        InitializeRuntime();
    }

    public override void _ExitTree()
    {
        _lineScroll.ClearOnExit(this);
        UnregisterRuntime();
        ExitTreeCore();
    }

    public override void _Process(double delta)
    {
#if TOOLS
        if (EngineState.IsEditor) return;
#endif
        if (!Game.HasCurrent) return;
        UpdateRuntime(Game.Current);
    }

    /// <summary>
    ///     Initialises origin and textures for runtime display.
    /// </summary>
    public void InitializeRuntime()
    {
        _origin = Position;
        if (Frames is not null)
        {
            _frameCount = Frames.GetFrameCount(FramesAnimationStringName);
            switch (_frameCount)
            {
                case 0:
#if TOOLS
                    GD.PushError($"Parallax '{Name}': frames '{Frames.ResourcePath}' have no frames.");
#endif
                    return;
                case > 0:
                {
                    _frameTextures = new Texture2D[_frameCount];
                    _frameRenderData = new ParallaxFrameRenderData[_frameCount];
                    for (var i = 0; i < _frameCount; i++)
                    {
                        Texture2D frameTexture = Frames.GetFrameTexture(FramesAnimationStringName, i);
                        _frameTextures[i] = frameTexture;
                        _frameRenderData[i] = ParallaxFrameRenderData.Create(frameTexture);
                    }

                    _frameTexture = _frameTextures[0];
                    _singleFrameRenderData = _frameRenderData[0];
                    break;
                }
                default:
                    _frameTextures = null;
                    _frameRenderData = null;
                    _frameTexture = null;
                    _singleFrameRenderData = default;
                    break;
            }
        }
        else
        {
            _frameCount = 0;
            _frameTextures = null;
            _frameRenderData = null;
            _frameTexture = null;
            _singleFrameRenderData = default;
        }

        if (_frameTexture is not null)
        {
            Vector2 size = _frameTexture.GetSize();
            Width = (int)size.X;
            Height = (int)size.Y;
        }
        else
        {
            Width = 0;
            Height = 0;
        }

        _forceRedraw = true;
    }

    /// <summary>
    ///     Invalidates the cached camera and view metrics, forcing the next parallax query to recompute.
    /// </summary>
    public static void InvalidateCameraMetricsCache() => ParallaxCameraCache.Invalidate();

    public void SetFrames(SpriteFrames? frames)
    {
        Frames = frames;
        InitializeRuntime();
    }

    public void ConfigureScaled(float lineFactorX, float lineHeight, float scaleTargetY)
    {
        _lineFactorX = lineFactorX;
        _lineHeight = lineHeight;
        ScaleTargetY = scaleTargetY;
        _forceRedraw = true;
        SyncLineScrollMaterial();

        if (scaleTargetY < 0f || _factorY != 0f || !Game.HasCurrent || !Game.Current.DevMode) return;

        float cameraHeight = Room.GetCurrentLocalView()?.Height ?? AspectRatio.ReferenceResolution.Y;
        float halfHeight = cameraHeight * 0.5f;
        float denominator = scaleTargetY - halfHeight;
        if (denominator == 0f) return;

        float recommended = (_origin.Y - halfHeight) / denominator;
        GD.Print($"[INFO] Recommended factorY for {Name}: {recommended:F9}");
    }

    public void SetScaleTargetY(float scaleTargetY) => ScaleTargetY = scaleTargetY;

    public void SetFactors(float factorX, float factorY)
    {
        _factorX = factorX;
        _factorY = factorY;
        _forceRedraw = true;
    }

    public void EnableScroll(float scrollMultiplierX, float scrollMultiplierY)
    {
        _scrollMultiplierX = scrollMultiplierX;
        _scrollMultiplierY = scrollMultiplierY;
    }

    public void EnableAnimation(float frameDuration) => _frameDuration = frameDuration;

    public void SetDrawEnabled(bool enabled)
    {
        Visible = enabled;
        if (enabled) _forceRedraw = true;
    }

    public void ConfigureDeformation(int[]? deformationDataA, int[]? deformationDataB, float factor, float speed)
    {
        _deformationDataA = deformationDataA;
        _deformationDataB = deformationDataB;
        DeformationFactor = factor;
        DeformationSpeed = speed;
        _forceRedraw = true;
        SyncLineScrollMaterial();
    }

    public void ConfigureDeformation(int[] deformationData, float factor, float speed) =>
        ConfigureDeformation(null, deformationData, factor, speed);

    public void SetFrameIndex(int frame)
    {
        if (UpdateFrameIndex(frame)) MarkRuntimeDirty();
    }

    public static void UpdateAllRuntime(Game game)
    {
        if (ActiveRuntimeLayers.Count == 0 || game.State == GameState.StopAll) return;

        var hasMetrics = false;
        ParallaxCameraMetrics metrics = default;

        for (int i = ActiveRuntimeLayers.Count - 1; i >= 0; i--)
        {
            Parallax layer = ActiveRuntimeLayers[i];
            if (!IsInstanceValid(layer))
            {
                ActiveRuntimeLayers.RemoveAt(i);
                continue;
            }

            if (layer._frameCount == 0 || !layer.Visible) continue;

            if (!hasMetrics)
            {
                metrics = ParallaxCameraCache.Get(layer);
                hasMetrics = true;
            }

            layer.UpdateRuntime(game, in metrics);
        }
    }

    private void SyncLineScrollMaterial() => _lineScroll.SyncMaterial(this);

    private void UpdateRuntime(Game game)
    {
        if (_frameCount == 0 || game.State == GameState.StopAll || !Visible) return;

        ParallaxCameraMetrics metrics = ParallaxCameraCache.Get(this);
        UpdateRuntime(game, in metrics);
    }

    private void UpdateRuntime(Game game, in ParallaxCameraMetrics metrics)
    {
        bool needsRedraw = _forceRedraw;
        if (DeformationData is not null)
        {
            var deformationOffset = (int)MathF.Floor(game.Deformation.Timer * -DeformationSpeed);
            if (deformationOffset != _deformationOffset)
            {
                _deformationOffset = deformationOffset;
                needsRedraw = true;
            }
        }

        if (_frameDuration > 0f &&
            UpdateFrameIndex((int)MathF.Floor(game.FrameCounter / _frameDuration) % _frameCount))
            needsRedraw = true;

        _drawOffsetX = MathF.Floor(game.Stage.BackgroundScrollX * _scrollMultiplierX);
        _drawOffsetY = MathF.Floor(game.Stage.BackgroundScrollY * _scrollMultiplierY);

        if (metrics.HasCamera)
        {
            Vector2 position = GetDrawPosition(game, metrics.Center);
            bool moved = position != _drawPosition;
            if (moved) _drawPosition = position;
            if (moved || metrics.Pose != _drawnCameraPose) needsRedraw = true;

            if (!needsRedraw) return;

            _forceRedraw = false;
            if (!EngineState.IsEditor &&
                _canvasItemRid.IsValid &&
                TryGetCurrentFrameRenderData(out ParallaxFrameRenderData renderData) &&
                renderData.CanDrawDirect)
                DrawRuntimeParallaxDirect(game, in metrics, in renderData, position, true);
            else
                QueueRedraw();
            return;
        }

        if (!needsRedraw) return;

        _forceRedraw = false;
        QueueRedraw();
    }

    private void MarkRuntimeDirty()
    {
        if (EngineState.IsEditor)
            QueueRedraw();
        else
            _forceRedraw = true;
    }

    private void RegisterRuntime()
    {
        if (_isRegisteredRuntime) return;
        _isRegisteredRuntime = true;
        ActiveRuntimeLayers.Add(this);
    }

    private void UnregisterRuntime()
    {
        if (!_isRegisteredRuntime) return;
        _isRegisteredRuntime = false;
        int index = ActiveRuntimeLayers.IndexOf(this);
        if (index < 0) return;

        int lastIndex = ActiveRuntimeLayers.Count - 1;
        ActiveRuntimeLayers[index] = ActiveRuntimeLayers[lastIndex];
        ActiveRuntimeLayers.RemoveAt(lastIndex);
    }

    private bool UpdateFrameIndex(int frame)
    {
        if (_frameCount == 0) return false;

        int clamped = Math.Clamp(frame, 0, _frameCount - 1);
        if (clamped == FrameIndex) return false;

        FrameIndex = clamped;
        return true;
    }
}
