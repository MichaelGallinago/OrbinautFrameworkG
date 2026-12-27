using System.Runtime.CompilerServices;

namespace Framework.Collision;

/// <summary>
///     A single cached tile cell of a <see cref="TileLayerGrid" /> packed into 4 bytes.
/// </summary>
public readonly struct TileInfo
{
    private const uint IndexMask = 0x001F_FFFFu;
    private const uint FlipBit = 1u << 21;
    private const uint MirrorBit = 1u << 22;
    private const uint HasCollisionBit = 1u << 23;
    private const int SolidityShift = 24;

    private readonly uint _packed;

    /// <summary>
    ///     Initialises a packed <see cref="TileInfo" /> value.
    /// </summary>
    /// <param name="index">Atlas index (<c>column + row * columns</c>); 0 or fewer means "no tile".</param>
    /// <param name="flip">Vertical flip.</param>
    /// <param name="mirror">Horizontal flip.</param>
    /// <param name="hasCollision">Whether this tile has collision geometry.</param>
    /// <param name="solidity">
    ///     The solidity type of the tile (0 = all-solid, 1 = top-solid, 2 = left-bottom-right solid).
    /// </param>
    public TileInfo(int index, bool flip, bool mirror, bool hasCollision, byte solidity = 0)
    {
        uint packedIndex = index > 0 ? (uint)index & IndexMask : 0u;
        _packed = packedIndex
                  | (flip ? FlipBit : 0u)
                  | (mirror ? MirrorBit : 0u)
                  | (hasCollision ? HasCollisionBit : 0u)
                  | ((uint)solidity << SolidityShift);
    }

    public int Index
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (int)(_packed & IndexMask);
    }

    /// <summary>
    ///     The cell is flipped vertically (Godot's flipped-V flag).
    /// </summary>
    public bool Flip
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_packed & FlipBit) != 0u;
    }

    /// <summary>
    ///     The cell is flipped horizontally (Godot's flipped-H flag).
    /// </summary>
    public bool Mirror
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_packed & MirrorBit) != 0u;
    }

    /// <summary>
    ///     Whether this tile has collision geometry.
    /// </summary>
    public bool HasCollision
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_packed & HasCollisionBit) != 0u;
    }

    /// <summary>
    ///     The solidity type of the tile (0 = all-solid, 1 = top-solid, 2 = left-bottom-right solid).
    /// </summary>
    public byte Solidity
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (byte)(_packed >> SolidityShift);
    }

    public bool IsNone
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_packed & IndexMask) == 0u;
    }

    /// <summary>
    ///     Whether this tile has no collision geometry.
    /// </summary>
    public bool IsEmpty
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_packed & HasCollisionBit) == 0u;
    }
}
