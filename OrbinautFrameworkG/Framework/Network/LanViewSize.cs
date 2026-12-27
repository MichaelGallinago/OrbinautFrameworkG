namespace Framework.Network;

/// <summary>
///     Represents a synchronised logical viewport resolution for a multiplayer slot.
/// </summary>
public readonly struct LanViewSize(ushort width, ushort height) : IEquatable<LanViewSize>
{
    public ushort Width { get; } = width;
    public ushort Height { get; } = height;

    public bool Equals(LanViewSize other) => Width == other.Width && Height == other.Height;
    public override bool Equals(object? obj) => obj is LanViewSize other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Width, Height);
    public static bool operator ==(LanViewSize left, LanViewSize right) => left.Equals(right);
    public static bool operator !=(LanViewSize left, LanViewSize right) => !left.Equals(right);
}
