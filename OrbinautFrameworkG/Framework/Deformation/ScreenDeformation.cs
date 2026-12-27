using System.Diagnostics.CodeAnalysis;
using Framework.Camera;
using Framework.Shaders;
using Framework.Utilities;
using Godot;

namespace Framework.Deformation;

public sealed partial class ScreenDeformation : Node2D
{
    private const float CanvasGroupMargin = 16f;

    private static readonly StringName BackBufferCopyNodeName = "BackBufferCopy";
    private static readonly StringName RectNodeName = "DeformationRect";
    private static readonly StringName CanvasGroupNodeName = "DeformationGroup";

    private readonly CanvasItem[] _targetLayers = [];
    private CanvasGroup? _canvasGroup;
    private ColorRect? _colorRect;
    private DetachedLayer[] _detachedLayers = [];
    private Vector4 _lastContextRect = new(float.NaN, float.NaN, float.NaN, float.NaN);
    private Vector2 _lastGlobalPosition = new(float.NaN, float.NaN);
    private float _lastOffset = float.NaN;
    private Vector2 _lastRectPosition = new(float.NaN, float.NaN);
    private Vector2 _lastRectSize = new(float.NaN, float.NaN);
    private Vector2 _lastViewSize = new(float.NaN, float.NaN);
    private float _lastWidth = float.NaN;
    private bool _ownsCanvasGroup = true;

    public ScreenDeformation()
    {
    }

    public ScreenDeformation(
        Shader? shader,
        float factor,
        float speed,
        int[]? dataA,
        int[]? dataB,
        int zIndex,
        params CanvasItem[] targetLayers)
    {
        Shader = shader;
        Factor = factor;
        Speed = speed;
        DataA = dataA ?? [];
        DataB = dataB ?? [];
        ZIndex = zIndex;
        ZAsRelative = false;
        _targetLayers = targetLayers;
        TopLevel = _targetLayers.Length == 0;
    }

    public ScreenDeformation(
        Shader? shader,
        float factor,
        float speed,
        DeformationData? dataA,
        DeformationData? dataB,
        int zIndex,
        params CanvasItem[] targetLayers)
        : this(
            shader,
            factor,
            speed,
            dataA.HasValue ? DeformationDataTable.Get(dataA.Value) : null,
            dataB.HasValue ? DeformationDataTable.Get(dataB.Value) : null,
            zIndex,
            targetLayers)
    {
    }

    public float Factor { get; private set; }
    public float Speed { get; private set; }

    /// <summary>
    ///     Primary deformation table applied above the deformation bound. Read once in <see cref="_Ready" />.
    /// </summary>
    public int[] DataA { get; private set; } = [];

    /// <summary>
    ///     Secondary deformation table applied at or below the deformation bound. Read once in <see cref="_Ready" />.
    /// </summary>
    public int[] DataB { get; private set; } = [];

    /// <summary>
    ///     Target layers attached to this deformation pass, if any.
    /// </summary>
    public IReadOnlyList<CanvasItem> TargetLayers => _targetLayers;

    /// <summary>
    ///     Shader material used for the screen deformation pass.
    /// </summary>
    public ShaderMaterial? ShaderMaterial { get; private set; }

    [Export] public Shader? Shader { get; private set; }

    public override void _EnterTree()
    {
        if (Game.HasCurrent)
            Game.Current.Deformation.Register(this);
    }

    public override void _ExitTree()
    {
        if (Game.HasCurrent)
            Game.Current.Deformation.Unregister(this);
    }

    public override void _Ready()
    {
        ShaderMaterial = CreateMaterial();

        if (_targetLayers.Length > 0)
            CreateLayerNodes(ShaderMaterial);
        else
            CreateScreenNodes(ShaderMaterial);
    }

    /// <summary>
    ///     Updates shader parameters and screen-space bounds for the given <paramref name="view" />, vertical
    ///     <paramref name="bound" />, and deformation <paramref name="timer" />.
    /// </summary>
    public void UpdatePass(View? view, float bound, float timer = 0f)
    {
        if (view is null || (_colorRect is null && _canvasGroup is null) || ShaderMaterial is null)
        {
            SetPassVisible(false);
            return;
        }

        float viewY = view.FinalY;
        float viewWidth = view.Width;
        float viewHeight = view.Height;
        bool hasA = DataA.Length > 0;
        bool hasB = DataB.Length > 0;
        bool isPassActive = (hasA && bound > viewY) || (hasB && bound < viewY + viewHeight);

        if (!isPassActive)
        {
            DeactivatePass();
            return;
        }

        ActivatePass();

        float horizontalBuffer = view.ActiveHorizontalBuffer;
        float renderWorldWidth = viewWidth + horizontalBuffer * 2f;
        float renderPortWidth = (view.PortWidth > 0 ? view.PortWidth : viewWidth) + horizontalBuffer * 2f;
        float renderPortHeight = view.PortHeight > 0 ? view.PortHeight : viewHeight;
        float scaleY = viewHeight > 0f ? renderPortHeight / viewHeight : 1f;
        float worldBoundY = bound >= viewY + viewHeight
            ? viewHeight + 1f
            : MathF.Floor(MathF.Max(0f, bound - viewY));
        float screenBoundY = worldBoundY * scaleY;

        UpdateScreenRect(view.FinalX, viewY, viewHeight, horizontalBuffer, renderWorldWidth, worldBoundY, hasA, hasB);
        ApplyShaderParameters(ShaderMaterial, viewY, timer, renderWorldWidth, renderPortWidth, renderPortHeight,
            screenBoundY, scaleY);
    }

    /// <summary>
    ///     Restores reparented target layers back to their original parent nodes and z-order.
    /// </summary>
    public void RestoreTargetLayers()
    {
        if (_canvasGroup is null || !IsInstanceValid(_canvasGroup)) return;

        if (!_ownsCanvasGroup)
        {
            _canvasGroup.Material = null;
            return;
        }

        if (_detachedLayers.Length == 0) return;

        foreach (DetachedLayer entry in _detachedLayers)
        {
            if (!IsInstanceValid(entry.Layer)
                || !IsInstanceValid(entry.Parent)
                || !entry.Parent.IsInsideTree()
                || entry.Layer.GetParent() != _canvasGroup)
                continue;

            _canvasGroup.RemoveChild(entry.Layer);
            entry.Parent.AddChild(entry.Layer);
            entry.Layer.ZIndex = entry.ZIndex;
            entry.Layer.ZAsRelative = entry.ZAsRelative;
        }

        _detachedLayers = [];
    }

    private ShaderMaterial CreateMaterial()
    {
        var material = new ShaderMaterial { Shader = Shader };
        DeformationSystem? system = Game.HasCurrent ? Game.Current.Deformation : null;

        material.SetShaderParameter(ScreenDeformationShaderParams.DataA, ResolveTexture(system, DataA));
        material.SetShaderParameter(ScreenDeformationShaderParams.DataSizeA, (float)DataA.Length);
        material.SetShaderParameter(ScreenDeformationShaderParams.DataB, ResolveTexture(system, DataB));
        material.SetShaderParameter(ScreenDeformationShaderParams.DataSizeB, (float)DataB.Length);

        return material;
    }

    private static ImageTexture ResolveTexture(DeformationSystem? system, int[] data) =>
        system is not null ? system.GetTexture(data) : DeformationSystem.CreateTexture(data);

    private void CreateScreenNodes(ShaderMaterial material)
    {
        AddChild(new BackBufferCopy
        {
            Name = BackBufferCopyNodeName,
            CopyMode = BackBufferCopy.CopyModeEnum.Viewport
        });

        _colorRect = new ColorRect
        {
            Name = RectNodeName,
            Material = material,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        AddChild(_colorRect);
    }

    private void CreateLayerNodes(ShaderMaterial material)
    {
        if (TryFindSharedParentCanvasGroup(_targetLayers, out CanvasGroup? existingGroup))
        {
            _ownsCanvasGroup = false;
            _canvasGroup = existingGroup;
            existingGroup.ZIndex = ZIndex;
            existingGroup.ZAsRelative = false;
            existingGroup.Material = material;
            return;
        }

        _ownsCanvasGroup = true;
        _canvasGroup = new CanvasGroup
        {
            Name = CanvasGroupNodeName,
            FitMargin = CanvasGroupMargin,
            ClearMargin = CanvasGroupMargin,
            Material = material
        };
        AddChild(_canvasGroup);

        var detached = new DetachedLayer[_targetLayers.Length];
        var detachedCount = 0;

        foreach (CanvasItem layer in _targetLayers)
        {
            if (!IsInstanceValid(layer)) continue;

            Node? parent = layer.GetParent();
            if (parent is not null)
                detached[detachedCount++] = new DetachedLayer(layer, parent, layer.ZIndex, layer.ZAsRelative);

            parent?.RemoveChild(layer);

            _canvasGroup.AddChild(layer);
            layer.ZIndex = 0;
            layer.ZAsRelative = true;
        }

        _detachedLayers = detachedCount == 0
            ? []
            : detachedCount == detached.Length
                ? detached
                : detached[..detachedCount];
    }

    private static bool TryFindSharedParentCanvasGroup(
        CanvasItem[] targetLayers,
        [NotNullWhen(true)] out CanvasGroup? sharedGroup)
    {
        sharedGroup = null;
        foreach (CanvasItem layer in targetLayers)
        {
            if (!IsInstanceValid(layer)) continue;
            if (layer.GetParent() is not CanvasGroup parentGroup)
            {
                sharedGroup = null;
                return false;
            }

            if (sharedGroup is null)
            {
                sharedGroup = parentGroup;
            }
            else if (!ReferenceEquals(sharedGroup, parentGroup))
            {
                sharedGroup = null;
                return false;
            }
        }

        return sharedGroup is not null;
    }

    private void DeactivatePass()
    {
        if (_colorRect is not null)
            SetPassVisible(false);

        if (_canvasGroup is not null)
        {
            SetPassVisible(true);
            if (_canvasGroup.Material is not null)
                _canvasGroup.Material = null;
        }
    }

    private void ActivatePass()
    {
        SetPassVisible(true);
        if (_canvasGroup is not null && !ReferenceEquals(_canvasGroup.Material, ShaderMaterial))
            _canvasGroup.Material = ShaderMaterial;
    }

    private void SetPassVisible(bool visible)
    {
        if (Visible != visible)
            Visible = visible;
    }

    private void UpdateScreenRect(
        float viewX,
        float viewY,
        float viewHeight,
        float horizontalBuffer,
        float renderWorldWidth,
        float worldBoundY,
        bool hasA,
        bool hasB)
    {
        if (_colorRect is null) return;

        var targetGlobalPosition = new Vector2(viewX - horizontalBuffer, viewY);
        if (_lastGlobalPosition != targetGlobalPosition)
        {
            GlobalPosition = targetGlobalPosition;
            _lastGlobalPosition = targetGlobalPosition;
        }

        float rectTop = hasA ? 0f : worldBoundY;
        float rectBottom = hasB ? viewHeight : MathF.Min(viewHeight, worldBoundY);

        var targetRectPosition = new Vector2(0f, rectTop);
        if (_lastRectPosition != targetRectPosition)
        {
            _colorRect.Position = targetRectPosition;
            _lastRectPosition = targetRectPosition;
        }

        var targetRectSize = new Vector2(renderWorldWidth, rectBottom - rectTop);
        if (_lastRectSize != targetRectSize)
        {
            _colorRect.Size = targetRectSize;
            _lastRectSize = targetRectSize;
        }
    }

    private void ApplyShaderParameters(
        ShaderMaterial material,
        float viewY,
        float timer,
        float renderWorldWidth,
        float renderPortWidth,
        float renderPortHeight,
        float screenBoundY,
        float scaleY)
    {
        var contextRect = new Vector4(0f, screenBoundY, renderPortWidth, renderPortHeight);
        float offset = (MathF.Floor(viewY * Factor) + MathF.Floor(timer * -Speed)) * scaleY;

        if (contextRect != _lastContextRect)
            material.SetShaderParameter(ScreenDeformationShaderParams.ContextRect,
                _lastContextRect = contextRect);

        if (!offset.IsExactlyEqual(_lastOffset))
            material.SetShaderParameter(ScreenDeformationShaderParams.Offset,
                _lastOffset = offset);

        if (!renderWorldWidth.IsExactlyEqual(_lastWidth))
            material.SetShaderParameter(ScreenDeformationShaderParams.Width,
                _lastWidth = renderWorldWidth);

        var viewSize = new Vector2(renderPortWidth, renderPortHeight);
        if (viewSize != _lastViewSize)
            material.SetShaderParameter(ScreenDeformationShaderParams.ViewSize,
                _lastViewSize = viewSize);
    }

    private readonly record struct DetachedLayer(CanvasItem Layer, Node Parent, int ZIndex, bool ZAsRelative);
}
