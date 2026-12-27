namespace Framework.Objects.Solid;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SolidAttribute(bool balance = true, float[]? offsets = null) : Attribute
{
    public bool Balance { get; } = balance;
    public float[]? Offsets { get; } = offsets;
}
