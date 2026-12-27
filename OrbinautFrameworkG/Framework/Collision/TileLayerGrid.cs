using System.Runtime.CompilerServices;
using Framework.Core;
using Godot;
using Godot.Collections;

namespace Framework.Collision;

/// <summary>
///     Pre-cached flat tile grid for a collision or type layer, avoiding Godot P/Invoke overhead during gameplay.
/// </summary>
public sealed class TileLayerGrid
{
    public static readonly TileLayerGrid Empty = new(null, 0, 0, null, 0);

    private readonly int _height;
    private readonly int _minTileX;
    private readonly int _minTileY;

    private readonly TileInfo[] _tiles;
    private readonly int _width;

    public TileLayerGrid(TileMapLayer? map, int roomWidth, int roomHeight, TileDataResource? data, int columns)
    {
        _ = roomWidth;
        _ = roomHeight;
        Data = data;
        _tiles = [];
        if (map is null || columns <= 0) return;

        Rect2I bounds = GetBounds(map);
        _minTileX = bounds.Position.X;
        _minTileY = bounds.Position.Y;
        _width = Math.Max(0, bounds.Size.X);
        _height = Math.Max(0, bounds.Size.Y);
        if (_width == 0 || _height == 0) return;

        _tiles = new TileInfo[_width * _height];
        FillCells(map, columns);
    }

    public TileDataResource? Data { get; }

    /// <summary>
    ///     Creates a tile layer grid or returns <see cref="Empty" /> if the map is null or has no columns.
    /// </summary>
    public static TileLayerGrid Create(
        TileMapLayer? map, int roomWidth, int roomHeight, TileDataResource? data, int columns)
    {
        if (map is null || columns <= 0) return Empty;
        return new TileLayerGrid(map, roomWidth, roomHeight, data, columns);
    }

    /// <summary>
    ///     Creates a grid from a tile map layer, reading the atlas column count from its tile set.
    /// </summary>
    /// <param name="layer">The layer to cache, or null.</param>
    /// <param name="roomWidth">The room width in pixels.</param>
    /// <param name="roomHeight">The room height in pixels.</param>
    /// <param name="loadCollisionData">
    ///     Whether to attach the <see cref="TileDataResource" />
    ///     registered for the layer's tile set.
    /// </param>
    /// <param name="database">
    ///     The collision database to query, or null to fall back to <see cref="GameCatalog.CollisionDatabase" />.
    /// </param>
    public static TileLayerGrid FromLayer(
        TileMapLayer? layer,
        int roomWidth,
        int roomHeight,
        bool loadCollisionData,
        CollisionDatabase? database = null)
    {
        int columns = GetAtlasColumns(layer);
        if (layer is null || columns <= 0) return Empty;

        database = ResolveDatabase(database);
        TileSet? tileSet = loadCollisionData ? layer.TileSet : null;
        TileDataResource? data = tileSet is not null
            ? database?.Get(tileSet)
            : null;
        return new TileLayerGrid(layer, roomWidth, roomHeight, data, columns);
    }

    public static CollisionDatabase? ResolveDatabase(CollisionDatabase? database) =>
        database ?? (Game.HasCurrent ? Game.Current.Catalog.CollisionDatabase : null);

    /// <summary>
    ///     Returns tile information at the specified grid cell coordinate.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TileInfo GetTileByCell(int cellX, int cellY)
    {
        var gridX = (uint)(cellX - _minTileX);
        var gridY = (uint)(cellY - _minTileY);
        if (gridX >= (uint)_width || gridY >= (uint)_height) return default;

        return _tiles[gridY * _width + gridX];
    }

    /// <summary>
    ///     Returns tile information at the specified world pixel coordinate.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TileInfo GetTile(int pixelX, int pixelY) =>
        GetTileByCell(pixelX >> TileDataResource.TileShift, pixelY >> TileDataResource.TileShift);

    /// <summary>
    ///     Checks whether the specified tile is considered empty within this layer.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsEmpty(TileInfo tile) => !tile.HasCollision;

    private static Rect2I GetBounds(TileMapLayer map)
    {
        Rect2I used = map.GetUsedRect();
        return used.Size is { X: > 0, Y: > 0 } ? used : default;
    }

    private void FillCells(TileMapLayer map, int columns)
    {
        Array<Vector2I> usedCells = map.GetUsedCells();
        int count = usedCells.Count;
        for (var i = 0; i < count; i++)
            FillCell(map, columns, usedCells, i);
    }

    private void FillCell(TileMapLayer map, int columns, Array<Vector2I> usedCells, int index)
    {
        Vector2I cell = usedCells[index];
        int sourceId = map.GetCellSourceId(cell);
        if (sourceId < 0) return;

        int gridX = cell.X - _minTileX;
        int gridY = cell.Y - _minTileY;
        if ((uint)gridX >= (uint)_width || (uint)gridY >= (uint)_height) return;

        Vector2I atlas = map.GetCellAtlasCoords(cell);
        int tileIndex = atlas.X + atlas.Y * columns;
        bool flip = map.IsCellFlippedV(cell);
        bool mirror = map.IsCellFlippedH(cell);
        bool hasCollision = tileIndex > 0 && (Data is null || !Data.IsEmpty(tileIndex));
        var solidity = (byte)Math.Clamp(sourceId, 0, byte.MaxValue);
        _tiles[gridY * _width + gridX] = new TileInfo(tileIndex, flip, mirror, hasCollision, solidity);
    }

    private static int GetAtlasColumns(TileMapLayer? layer)
    {
        TileSet? tileSet = layer?.TileSet;
        if (tileSet is null) return 0;

        int sourceId = tileSet.GetSourceId(0);
        if (sourceId < 0) return 0;

        return tileSet.GetSource(sourceId) is TileSetAtlasSource atlas ? atlas.GetAtlasGridSize().X : 0;
    }
}
