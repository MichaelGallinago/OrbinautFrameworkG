using System.Runtime.CompilerServices;
using Framework.Utilities;
using Godot;

namespace Framework.Collision;

/// <summary>
///     Tile collision queries against up to three collision layers (main, path A, path B) and a solidity-type layer.
/// </summary>
public sealed class TileQuery(
    TileMapLayer? main,
    TileMapLayer? pathA,
    TileMapLayer? pathB,
    TileMapLayer? type,
    int roomWidth,
    int roomHeight,
    CollisionDatabase? database = null)
{
    public const float EmptyAngle = -4f;
    public const int OutOfRangeDistance = TileDataResource.TileSize * 2;

    private const int TileSize = TileDataResource.TileSize;

    private const int TopSolidType = 1;
    private const int LeftBottomRightSolidType = 2;

    private const float ShallowAngleSteps = 20f;
    private const float ShallowMinScale = 0.5625f;
    private const float ThreePi = 3f * MathF.PI;

    private static readonly TileCheckResult OutOfRange = new(OutOfRangeDistance, EmptyAngle);

    private readonly TileDataResource? _data = SelectTileDataResource(main, pathA, pathB, database);

    private readonly TileLayerGrid _mainGrid =
        TileLayerGrid.FromLayer(main, roomWidth, roomHeight, true, database);

    private readonly TileLayerGrid _pathAGrid =
        TileLayerGrid.FromLayer(pathA, roomWidth, roomHeight, true, database);

    private readonly TileLayerGrid _pathBGrid =
        TileLayerGrid.FromLayer(pathB, roomWidth, roomHeight, true, database);

    private readonly int _roomHeight = roomHeight;
    private readonly int _roomWidth = roomWidth;

    private readonly TileLayerGrid _type =
        TileLayerGrid.FromLayer(type, roomWidth, roomHeight, false, database);

    /// <summary>
    ///     Checks for tile collision horizontally and returns the distance to the nearest surface.
    /// </summary>
    public float CheckHorizontal(
        float x, float y, int direction,
        CollisionLayer secondaryLayer = CollisionLayer.PathA,
        Quadrant quadrant = Quadrant.Down)
    {
        if (!TryGetPointHorizontal(x, y, out int floorX, out int floorY)) return OutOfRangeDistance;

        return CalculateDistanceHorizontal(floorX, floorY, new Probe(direction, secondaryLayer, quadrant));
    }

    /// <summary>
    ///     Checks for tile collision vertically and returns the distance to the nearest surface.
    /// </summary>
    public float CheckVertical(
        float x, float y, int direction,
        CollisionLayer secondaryLayer = CollisionLayer.PathA,
        Quadrant quadrant = Quadrant.Down)
    {
        if (!TryGetPointVertical(x, y, out int floorX, out int floorY)) return OutOfRangeDistance;

        return CalculateDistanceVertical(floorX, floorY, new Probe(direction, secondaryLayer, quadrant));
    }

    /// <summary>
    ///     Checks for tile collision horizontally between two positions and returns the distance
    ///     to the nearest surface.
    /// </summary>
    public float CheckTwoHorizontal(
        float x1, float y1, float x2, float y2, int direction,
        CollisionLayer secondaryLayer = CollisionLayer.PathA,
        Quadrant quadrant = Quadrant.Down) =>
        Math.Min(
            CheckHorizontal(x1, y1, direction, secondaryLayer, quadrant),
            CheckHorizontal(x2, y2, direction, secondaryLayer, quadrant));

    /// <summary>
    ///     Checks for tile collision vertically between two positions and returns the distance to the nearest surface.
    /// </summary>
    public float CheckTwoVertical(
        float x1, float y1, float x2, float y2, int direction,
        CollisionLayer secondaryLayer = CollisionLayer.PathA,
        Quadrant quadrant = Quadrant.Down) =>
        Math.Min(
            CheckVertical(x1, y1, direction, secondaryLayer, quadrant),
            CheckVertical(x2, y2, direction, secondaryLayer, quadrant));

    /// <summary>
    ///     Checks for tile collision horizontally and returns the distance to the nearest surface and its angle.
    /// </summary>
    public TileCheckResult CheckHorizontalExtended(
        float x, float y, int direction,
        CollisionLayer secondaryLayer = CollisionLayer.PathA,
        Quadrant quadrant = Quadrant.Down)
    {
        if (!TryGetPointHorizontal(x, y, out int floorX, out int floorY)) return OutOfRange;

        var probe = new Probe(direction, secondaryLayer, quadrant);
        float distance = CalculateDistanceHorizontal(floorX, floorY, probe);

        int surfaceX = floorX + direction * ((int)distance + 1);
        return new TileCheckResult(distance, ResolveSurfaceAngle(surfaceX, floorY, probe, Axis.Horizontal));
    }

    /// <summary>
    ///     Checks for tile collision vertically and returns the distance to the nearest surface and its angle.
    /// </summary>
    public TileCheckResult CheckVerticalExtended(
        float x, float y, int direction,
        CollisionLayer secondaryLayer = CollisionLayer.PathA,
        Quadrant quadrant = Quadrant.Down)
    {
        if (!TryGetPointVertical(x, y, out int floorX, out int floorY)) return OutOfRange;

        var probe = new Probe(direction, secondaryLayer, quadrant);
        float distance = CalculateDistanceVertical(floorX, floorY, probe);

        int surfaceY = floorY + direction * ((int)distance + 1);
        return new TileCheckResult(distance, ResolveSurfaceAngle(floorX, surfaceY, probe, Axis.Vertical));
    }

    /// <summary>
    ///     Checks for tile collision horizontally between two positions and returns the distance
    ///     to the nearest surface, its angle, and the index of the closest point.
    /// </summary>
    public TileCheckResult CheckTwoHorizontalExtended(
        float x1, float y1, float x2, float y2, int direction,
        CollisionLayer secondaryLayer = CollisionLayer.PathA,
        Quadrant quadrant = Quadrant.Down) =>
        Nearest(
            CheckHorizontalExtended(x1, y1, direction, secondaryLayer, quadrant),
            CheckHorizontalExtended(x2, y2, direction, secondaryLayer, quadrant));

    /// <summary>
    ///     Checks for tile collision vertically between two positions and returns the distance
    ///     to the nearest surface, its angle, and the index of the closest point.
    /// </summary>
    public TileCheckResult CheckTwoVerticalExtended(
        float x1, float y1, float x2, float y2, int direction,
        CollisionLayer secondaryLayer = CollisionLayer.PathA,
        Quadrant quadrant = Quadrant.Down) =>
        Nearest(
            CheckVerticalExtended(x1, y1, direction, secondaryLayer, quadrant),
            CheckVerticalExtended(x2, y2, direction, secondaryLayer, quadrant));

    private static TileCheckResult Nearest(in TileCheckResult first, in TileCheckResult second) =>
        first.Distance <= second.Distance
            ? new TileCheckResult(first.Distance, first.Angle, 1)
            : new TileCheckResult(second.Distance, second.Angle, 2);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryGetPointHorizontal(float x, float y, out int floorX, out int floorY)
    {
        floorX = FloorToInt(x);
        floorY = Math.Max(0, FloorToInt(y));
        return floorY < _roomHeight;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryGetPointVertical(float x, float y, out int floorX, out int floorY)
    {
        floorX = FloorToInt(x);
        floorY = FloorToInt(y);
        return floorX >= 0 && floorX < _roomWidth;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FloorToInt(float value) => (int)MathF.Floor(value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int AlignToTile(int value) => value & ~(TileDataResource.TileSize - 1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float CalculateDistanceHorizontal(int x, int y, in Probe probe) =>
        CalculateDistance(x, y, probe, Axis.Horizontal);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float CalculateDistanceVertical(int x, int y, in Probe probe) =>
        CalculateDistance(y, x, probe, Axis.Vertical);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float CalculateDistance(int along, int across, in Probe probe, Axis axis)
    {
        int direction = probe.Direction;
        int tile = AlignToTile(along);
        int extent = ReadExtent(tile, across, probe, axis);

        extent = LookAtNeighbourExtent(across, probe, axis, extent, direction, ref tile);

        return direction > 0
            ? tile + TileSize - extent - along - 1
            : along - tile - extent;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int LookAtNeighbourExtent(int across, in Probe probe, Axis axis, int extent, int direction, ref int tile)
    {
        if (extent is not (0 or TileSize)) return extent;

        int previousTile = tile;
        int step = direction * TileSize;
        tile += extent == 0 ? step : -step;

        int neighbourExtent = ReadExtent(tile, across, probe, axis);
        if (tile == previousTile - step && neighbourExtent == 0)
            tile = previousTile;
        else
            extent = neighbourExtent;

        return extent;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int ReadExtent(int along, int across, in Probe probe, Axis axis) =>
        axis == Axis.Horizontal
            ? ReadWidth(along, across, probe)
            : ReadHeight(across, along, probe);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int ReadWidth(int x, int y, in Probe probe)
    {
        if (_data is null) return 0;
        int cellX = x >> TileDataResource.TileShift;
        int cellY = y >> TileDataResource.TileShift;
        TileInfo tile = ResolveTile(cellX, cellY, probe.Layer);
        if (tile.IsNone || !tile.HasCollision) return 0;
        if (!IsTypeSolid(tile, cellX, cellY, probe, Axis.Horizontal)) return 0;

        int index = y & (TileSize - 1);
        if (tile.Flip)
            index = TileSize - 1 - index;

        return _data.TryGetWidth(tile.Index, index, out int width) ? width : 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int ReadHeight(int x, int y, in Probe probe)
    {
        if (_data is null) return 0;
        int cellX = x >> TileDataResource.TileShift;
        int cellY = y >> TileDataResource.TileShift;
        TileInfo tile = ResolveTile(cellX, cellY, probe.Layer);
        if (tile.IsNone || !tile.HasCollision) return 0;

        int index = x & (TileSize - 1);
        if (tile.Mirror)
            index = TileSize - 1 - index;

        if (!_data.TryGetHeight(tile.Index, index, out int height)) return 0;
        if (!IsTypeSolid(tile, cellX, cellY, probe, Axis.Vertical)) return 0;

        if (height == 0 || !_data.TryGetAngle(tile.Index, out float angle) || angle != 0f) return height;

        bool fromBack = (probe.Direction > 0 && tile.Flip) || (probe.Direction < 0 && !tile.Flip);
        return fromBack ? TileSize : height;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private TileInfo ResolveTile(int cellX, int cellY, CollisionLayer layer)
    {
        if (layer == CollisionLayer.Main) return _mainGrid.GetTileByCell(cellX, cellY);

        TileLayerGrid grid = layer == CollisionLayer.PathA ? _pathAGrid : _pathBGrid;
        TileInfo tile = grid.GetTileByCell(cellX, cellY);
        return tile.HasCollision ? tile : _mainGrid.GetTileByCell(cellX, cellY);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetSolidityType(TileInfo tile, int cellX, int cellY)
    {
        if (tile.Solidity != 0) return tile.Solidity;

        TileInfo typeTile = _type.GetTileByCell(cellX, cellY);
        return typeTile.IsNone ? 0 : typeTile.Index;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsTypeSolid(TileInfo tile, int cellX, int cellY, in Probe probe, Axis axis)
    {
        bool positive = probe.Direction == 1;
        bool forward;
        bool backward;
        if (axis == Axis.Horizontal)
        {
            forward = probe.Quadrant == Quadrant.Right;
            backward = probe.Quadrant == Quadrant.Left;
        }
        else
        {
            forward = probe.Quadrant == Quadrant.Down;
            backward = probe.Quadrant == Quadrant.Up;
        }

        return GetSolidityType(tile, cellX, cellY) switch
        {
            TopSolidType => (forward && positive) || (backward && !positive),
            LeftBottomRightSolidType => (forward && !positive) || (backward && positive) || (!forward && !backward),
            _ => true
        };
    }

    private float ResolveSurfaceAngle(int x, int y, in Probe probe, Axis axis)
    {
        int cellX = x >> TileDataResource.TileShift;
        int cellY = y >> TileDataResource.TileShift;
        TileInfo tile = ResolveTile(cellX, cellY, probe.Layer);
        if (tile.IsEmpty) return EmptyAngle;

        if (_data is not null && _data.TryGetAngle(tile.Index, out float authoredAngle))
            return ApplyTileOrientation(authoredAngle, tile, probe.Direction, axis);

        return axis == Axis.Horizontal
            ? MeasureAngleHorizontal(x, y, probe)
            : MeasureAngleVertical(x, y, probe);
    }

    private static float ApplyTileOrientation(float angle, TileInfo tile, int direction, Axis axis)
    {
        if (angle == 0f)
        {
            if (axis == Axis.Horizontal) return direction == 1 ? MathG.QuarterCircle : MathG.ThreeQuarterCircle;

            return direction == 1 ? 0f : MathF.PI;
        }

        if (tile.Flip)
            angle = (ThreePi - angle) % MathF.Tau;

        if (tile.Mirror)
            angle = MathF.Tau - angle;

        return angle;
    }

    private float MeasureAngleHorizontal(int x, int y, in Probe probe)
    {
        int direction = probe.Direction;
        int top = AlignToTile(y);
        int bottom = top + TileSize - 1;
        int xTop = x + direction * (int)CalculateDistanceHorizontal(x, top, probe);
        int xBottom = x + direction * (int)CalculateDistanceHorizontal(x, bottom, probe);

        return direction > 0
            ? CorrectAngle(MathG.PointDirection(xBottom, bottom, xTop, top))
            : CorrectAngle(MathG.PointDirection(xTop, top, xBottom, bottom));
    }

    private float MeasureAngleVertical(int x, int y, in Probe probe)
    {
        int direction = probe.Direction;
        int left = AlignToTile(x);
        int right = left + TileSize - 1;
        int yLeft = y + direction * (int)CalculateDistanceVertical(left, y, probe);
        int yRight = y + direction * (int)CalculateDistanceVertical(right, y, probe);

        return direction > 0
            ? CorrectAngle(MathG.PointDirection(left, yLeft, right, yRight))
            : CorrectAngle(MathG.PointDirection(right, yRight, left, yLeft));
    }

    private static float CorrectAngle(float angle)
    {
        const float increment = MathG.AngleIncrement;
        const float range = ShallowAngleSteps * increment;

        return angle switch
        {
            <= 0f => 0f,
            <= range => SnapShallow(angle, range, increment),
            >= MathF.Tau - range => MathF.Tau - SnapShallow(MathF.Tau - angle, range, increment),
            _ => Snap(angle, increment)
        };
    }

    private static float SnapShallow(float angle, float range, float increment)
    {
        float t = angle / range;
        float scale = ShallowMinScale + (1f - ShallowMinScale) * t * t;
        return Snap(angle * scale, increment);
    }

    private static float Snap(float angle, float increment) =>
        MathF.Round(angle / increment, MidpointRounding.AwayFromZero) * increment;

    private static TileDataResource? SelectTileDataResource(
        TileMapLayer? main,
        TileMapLayer? pathA,
        TileMapLayer? pathB,
        CollisionDatabase? database)
    {
        TileSet? tileSet = main?.TileSet ?? pathA?.TileSet ?? pathB?.TileSet;
        return tileSet is null ? null : TileLayerGrid.ResolveDatabase(database)?.Get(tileSet);
    }

    private enum Axis : byte
    {
        Horizontal,
        Vertical
    }

    private readonly struct Probe(int direction, CollisionLayer layer, Quadrant quadrant)
    {
        public readonly int Direction = direction;
        public readonly CollisionLayer Layer = layer;
        public readonly Quadrant Quadrant = quadrant;
    }
}
