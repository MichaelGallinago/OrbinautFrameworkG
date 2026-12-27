using Framework.Camera;
using Godot;

namespace Framework.Deformation;

public sealed class DeformationSystem
{
    public const float DefaultBound = float.MaxValue;

    private readonly List<ScreenDeformation> _passes = [];
    private readonly Dictionary<int[], ImageTexture> _textures = new(ReferenceEqualityComparer.Instance);
    private ImageTexture? _identityTexture;

    public float Timer { get; set; }
    public float Bound { get; set; } = DefaultBound;
    public int Count => _passes.Count;

    private ImageTexture IdentityTexture => GodotObject.IsInstanceValid(_identityTexture)
        ? _identityTexture
        : _identityTexture = CreateTexture([0]);

    /// <summary>
    ///     Registers a screen deformation pass with the system.
    /// </summary>
    public void Register(ScreenDeformation pass)
    {
        if (!_passes.Contains(pass))
            _passes.Add(pass);
    }

    /// <summary>
    ///     Unregisters a screen deformation pass from the system without freeing it.
    /// </summary>
    public void Unregister(ScreenDeformation pass) => _passes.Remove(pass);

    /// <summary>
    ///     Removes the deformation pass, restores its target layers, and queues it for deletion.
    /// </summary>
    public bool Clear(ScreenDeformation pass)
    {
        if (!_passes.Remove(pass)) return false;

        if (!GodotObject.IsInstanceValid(pass)) return true;
        pass.RestoreTargetLayers();
        pass.QueueFree();

        return true;
    }

    /// <summary>
    ///     Removes all deformation passes, restores their target layers, and queues them for deletion.
    /// </summary>
    public void ClearAll()
    {
        for (int i = _passes.Count - 1; i >= 0; i--)
        {
            ScreenDeformation pass = _passes[i];
            _passes.RemoveAt(i);
            if (!GodotObject.IsInstanceValid(pass)) continue;

            pass.RestoreTargetLayers();
            pass.QueueFree();
        }
    }

    /// <summary>
    ///     Advances the shared deformation timer by <paramref name="stepScale" />.
    /// </summary>
    public void Update(float stepScale = 1f) => Timer += stepScale;

    /// <summary>
    ///     Updates all registered passes for the given <paramref name="view" /> using <see cref="Bound" />.
    /// </summary>
    public void UpdatePasses(View? view)
    {
        float timer = Timer;
        for (int i = _passes.Count - 1; i >= 0; i--)
        {
            ScreenDeformation pass = _passes[i];
            if (!GodotObject.IsInstanceValid(pass) || pass.IsQueuedForDeletion())
            {
                _passes.RemoveAt(i);
                continue;
            }

            pass.UpdatePass(view, Bound, timer);
        }
    }

    /// <summary>
    ///     Returns a cached 1D lookup texture for <paramref name="data" />,
    ///     or <see cref="IdentityTexture" /> when empty.
    /// </summary>
    public ImageTexture GetTexture(int[]? data)
    {
        if (data is null || data.Length == 0) return IdentityTexture;
        if (_textures.TryGetValue(data, out ImageTexture? cached) && GodotObject.IsInstanceValid(cached)) return cached;

        ImageTexture texture = CreateTexture(data);
        _textures[data] = texture;
        return texture;
    }

    /// <summary>
    ///     Clears all cached deformation lookup textures.
    /// </summary>
    public void ClearTextures()
    {
        _textures.Clear();
        _identityTexture = null;
    }

    /// <summary>
    ///     Clears all passes and textures, and resets <see cref="Timer" /> and <see cref="Bound" /> to defaults.
    /// </summary>
    public void Reset()
    {
        ClearAll();
        ClearTextures();
        Timer = 0f;
        Bound = DefaultBound;
    }

    /// <summary>
    ///     Creates a 1D <see cref="Image.Format.Rf" /> lookup texture from integer horizontal offset values.
    /// </summary>
    public static ImageTexture CreateTexture(ReadOnlySpan<int> data)
    {
        if (data.IsEmpty)
            data = [0];

        var image = Image.CreateEmpty(data.Length, 1, false, Image.Format.Rf);
        for (var i = 0; i < data.Length; i++)
            image.SetPixel(i, 0, new Color(data[i], 0f, 0f));

        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>
    ///     Clears tracked passes and cached textures without mutating the scene tree during teardown.
    /// </summary>
    public void Shutdown()
    {
        _passes.Clear();
        ClearTextures();
    }
}
