using Framework.Shaders;
using Framework.Utilities;
using Godot;

namespace Framework.Fade;

public sealed partial class FadeLayer : CanvasLayer
{
    public const int OverlayLayer = 100;

    private static readonly Vector2 ScreenOverlaySize = new(4096, 4096);
    private bool _lastOverlaysVisible;

    private float _lastProgress = float.MinValue;
    private int _lastType = int.MinValue;
    private bool _lastViewportRendering;

    [Export] private SubViewport _viewport = null!;
    [Export] private Sprite2D _overlay = null!;
    [Export] private ColorRect _screenOverlay = null!;
    [Export] private Shader _shader = null!;

    public static FadeLayer? Current { get; private set; }

    public override void _EnterTree() => Current = this;

    public override void _ExitTree()
    {
        if (Current == this)
            Current = null;
    }

    public override void _Ready()
    {
        SetProcess(false);
        Layer = OverlayLayer;

        _viewport.TransparentBg = true;
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _lastViewportRendering = false;

        _screenOverlay.MouseFilter = Control.MouseFilterEnum.Ignore;
        _screenOverlay.CustomMinimumSize = ScreenOverlaySize;
        _screenOverlay.Size = ScreenOverlaySize;
        _screenOverlay.Visible = false;

        _overlay.Centered = false;
        _overlay.Texture = _viewport.GetTexture();
        _overlay.Visible = false;
        _lastOverlaysVisible = false;

        _overlay.Material ??= new ShaderMaterial { Shader = _shader };
        _screenOverlay.Material ??= _overlay.Material;

        ApplyState();
    }

    public void ApplyState()
    {
        if (!Game.HasCurrent)
        {
            SetOverlaysVisible(false);
            SetViewportRendering(false);
            return;
        }

        FadeMachine fade = Game.Current.Fade;

        float timer = fade.Timer;
        bool isActive = fade.State != FadeState.None || timer < 1f;

        SetOverlaysVisible(isActive);
        SetViewportRendering(isActive && _viewport.GetChildCount() > 0);

        int type = isActive ? (int)fade.Type : (int)FadeType.None;
        float progress = isActive ? timer : 1f;

        if (type == _lastType && progress.IsExactlyEqual(_lastProgress)) return;

        _lastType = type;
        _lastProgress = progress;
        SetShaderParameters(type, progress);
    }

    private void SetOverlaysVisible(bool visible)
    {
        if (_lastOverlaysVisible == visible) return;
        _lastOverlaysVisible = visible;
        SetVisible(_overlay, visible);
        SetVisible(_screenOverlay, visible);
    }

    private static void SetVisible(CanvasItem? item, bool visible)
    {
        if (item is not null && item.Visible != visible)
            item.Visible = visible;
    }

    private void SetViewportRendering(bool render)
    {
        if (_lastViewportRendering == render) return;
        _lastViewportRendering = render;
        SubViewport.UpdateMode mode = render ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (_viewport.RenderTargetUpdateMode != mode)
            _viewport.RenderTargetUpdateMode = mode;
    }

    private void SetShaderParameters(int type, float progress)
    {
        var overlayMaterial = _overlay.Material as ShaderMaterial;
        SetFadeParameters(overlayMaterial, type, progress);

        Material material = _screenOverlay.Material;
        if (material != overlayMaterial && material is ShaderMaterial screenMaterial)
            SetFadeParameters(screenMaterial, type, progress);
    }

    private static void SetFadeParameters(ShaderMaterial? material, int type, float progress)
    {
        if (material is null) return;

        material.SetShaderParameter(RgbFadeShaderParams.Type, type);
        material.SetShaderParameter(RgbFadeShaderParams.Progress, progress);
    }
}
