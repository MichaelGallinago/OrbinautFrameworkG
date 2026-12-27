using Framework.GameObjects;
using Framework.Utilities;
using Godot;

namespace Framework.Background;

/// <summary>
///     Collects child <see cref="Parallax" /> nodes and provides lookup by name.
/// </summary>
[Tool]
public partial class BackgroundRoot : Node2D
{
    private readonly Dictionary<string, Parallax> _parallaxLayers = new();
    private bool _isBuilt;

    public override void _Ready()
    {
#if TOOLS
        if (EngineState.IsEditor) return;
#endif
        Build();
    }

    /// <summary>
    ///     Finds a built parallax layer by name.
    /// </summary>
    /// <param name="name">The name of the layer.</param>
    /// <returns>The matching parallax object, or null.</returns>
    public Parallax? GetParallax(string name)
    {
        Build();
        return _parallaxLayers.GetValueOrDefault(name);
    }

    /// <summary>
    ///     Searches a node tree for the first <see cref="BackgroundRoot" /> instance.
    /// </summary>
    /// <param name="root">The search root node.</param>
    /// <returns>The found BackgroundRoot, or null.</returns>
    public static BackgroundRoot? Find(Node root)
    {
        if (root is BackgroundRoot self) return self;

        int childCount = root.GetChildCount();
        for (var i = 0; i < childCount; i++)
            if (root.GetChild(i) is BackgroundRoot direct)
                return direct;

        for (var i = 0; i < childCount; i++)
        {
            Node child = root.GetChild(i);
            if (child is IGameObject) continue;
            int grandChildCount = child.GetChildCount();
            for (var j = 0; j < grandChildCount; j++)
                if (child.GetChild(j) is BackgroundRoot nested)
                    return nested;
        }

        return null;
    }

    /// <summary>
    ///     Ensures all <see cref="BackgroundRoot" /> instances under the given root have built their layers.
    /// </summary>
    /// <param name="root">The root node to search.</param>
    public static void EnsureBuilt(Node root) => Find(root)?.Build();

    /// <summary>
    ///     Indexes all child <see cref="Parallax" /> nodes by name.
    /// </summary>
    public void Build()
    {
        if (_isBuilt) return;
        _isBuilt = true;

        int childCount = GetChildCount();
        for (var i = 0; i < childCount; i++)
        {
            if (GetChild(i) is not Parallax layer) continue;
            layer.InitializeRuntime();
            _parallaxLayers[layer.Name] = layer;
        }
    }
}
