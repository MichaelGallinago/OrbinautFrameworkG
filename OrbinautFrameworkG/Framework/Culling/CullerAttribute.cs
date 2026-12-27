namespace Framework.Culling;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CullerAttribute(CullAction action) : Attribute
{
    public CullAction Action { get; } = action;
}
