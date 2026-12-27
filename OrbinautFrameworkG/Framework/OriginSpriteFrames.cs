using Godot;

namespace Framework;

[Tool]
[GlobalClass]
public partial class OriginSpriteFrames : SpriteFrames
{
    [Export] public Vector2 CenterOffset { get; set; }

    public static Vector2 GetCenterOffset(SpriteFrames? frames) =>
        frames is OriginSpriteFrames origin ? origin.CenterOffset : Vector2.Zero;
}
