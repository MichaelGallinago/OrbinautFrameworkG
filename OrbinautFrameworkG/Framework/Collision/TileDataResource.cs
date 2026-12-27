using System.Runtime.CompilerServices;
using Godot;

namespace Framework.Collision;

/// <summary>
///     Collision geometry resource containing heights, widths, angles, and solidity flags for tiles in a tile set.
/// </summary>
[GlobalClass]
public sealed partial class TileDataResource : Resource
{
    public const int TileShift = 4;
    public const int TileSize = 16;

    /// <summary>
    ///     Total number of tiles represented in this resource.
    /// </summary>
    [Export]
    public int TileCount { get; set; }

    /// <summary>
    ///     Per-column height values for all tiles.
    /// </summary>
    [Export]
    public byte[] Heights { get; set; } = [];

    /// <summary>
    ///     Per-row width values for all tiles.
    /// </summary>
    [Export]
    public byte[] Widths { get; set; } = [];

    /// <summary>
    ///     Flags indicating whether each tile defines a valid collision angle.
    /// </summary>
    [Export]
    public byte[] AngleFlags { get; set; } = [];

    /// <summary>
    ///     Collision angles for each tile in radians.
    /// </summary>
    [Export]
    public float[] Angles { get; set; } = [];

    /// <summary>
    ///     Flags indicating whether each tile is empty.
    /// </summary>
    [Export]
    public byte[] EmptyFlags { get; set; } = [];

    /// <summary>
    ///     Attempts to retrieve the collision height for a column within the specified tile.
    /// </summary>
    /// <param name="index">The 1-based tile index.</param>
    /// <param name="position">The column offset within the tile (0 to 15).</param>
    /// <param name="height">
    ///     When this method returns, contains the column height in pixels if found; otherwise, 0.
    /// </param>
    /// <returns>
    ///     <see langword="true" /> if the tile and column position are valid and not empty; otherwise,
    ///     <see langword="false" />.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetHeight(int index, int position, out int height) =>
        TryGetTable(Heights, index, position, out height);

    /// <summary>
    ///     Attempts to retrieve the collision width for a row within the specified tile.
    /// </summary>
    /// <param name="index">The 1-based tile index.</param>
    /// <param name="position">The row offset within the tile (0 to 15).</param>
    /// <param name="width">When this method returns, contains the row width in pixels if found; otherwise, 0.</param>
    /// <returns>
    ///     <see langword="true" /> if the tile and row position are valid and not empty; otherwise,
    ///     <see langword="false" />.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetWidth(int index, int position, out int width) =>
        TryGetTable(Widths, index, position, out width);

    /// <summary>
    ///     Attempts to retrieve the collision angle for the specified tile.
    /// </summary>
    /// <param name="index">The 1-based tile index.</param>
    /// <param name="angle">
    ///     When this method returns, contains the tile angle in radians if defined; otherwise, 0.
    /// </param>
    /// <returns><see langword="true" /> if the tile has a defined angle; otherwise, <see langword="false" />.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetAngle(int index, out float angle)
    {
        angle = 0f;
        if (index < 1 || index >= TileCount) return false;
        if (index >= AngleFlags.Length || AngleFlags[index] == 0) return false;
        if (index >= Angles.Length) return false;

        angle = Angles[index];
        return true;
    }

    /// <summary>
    ///     Determines whether the specified tile index represents an empty (non-solid) tile.
    /// </summary>
    /// <param name="index">The tile index to check.</param>
    /// <returns><see langword="true" /> if the tile is empty; otherwise, <see langword="false" />.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsEmpty(int index)
    {
        if (index < 1) return true;
        if (index >= TileCount || index >= EmptyFlags.Length) return false;

        return EmptyFlags[index] != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryGetTable(byte[] table, int index, int position, out int value)
    {
        value = 0;
        if (index < 1 || (uint)index >= (uint)TileCount) return false;
        if ((uint)position >= TileSize) return false;
        if (IsEmpty(index)) return false;

        int offset = (index << TileShift) + position;
        if ((uint)offset >= (uint)table.Length) return false;

        value = table[offset];
        return true;
    }
}
