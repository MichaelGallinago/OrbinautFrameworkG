using Godot;

namespace Framework.Animations;

/// <summary>
///     Remembers the size of the last texture queried, avoiding an Interop call per query.
/// </summary>
public struct TextureSizeCache
{
    private Texture2D? _texture;
    private Vector2 _size;

    /// <summary>
    ///     Gets the size of the specified texture, returning the cached size if the texture matches the previous query.
    /// </summary>
    /// <param name="texture">The texture whose size to query.</param>
    /// <returns>The size of the texture.</returns>
    public Vector2 Get(Texture2D texture)
    {
        if (texture == _texture) return _size;

        _texture = texture;
        return _size = texture.GetSize();
    }
}
