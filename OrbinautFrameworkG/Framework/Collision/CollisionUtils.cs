using Godot;
using ZLinq;

namespace Framework.Collision;

public static class CollisionUtils
{
    /// <summary>
    ///     Searches descendant nodes for a <see cref="TileMapLayer" /> with the specified name.
    /// </summary>
    /// <param name="root">The root node whose descendants will be searched.</param>
    /// <param name="name">The name of the collision layer to find.</param>
    /// <returns>The matching <see cref="TileMapLayer" />, or <see langword="null" /> if not found.</returns>
    public static TileMapLayer? FindCollisionLayer(Node root, StringName name)
    {
        foreach (TileMapLayer layer in root.Descendants().OfType<TileMapLayer>())
            if (layer.Name == name)
                return layer;

        return null;
    }
}
