using Framework.Camera;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects;

[GameObject]
[Culler(CullAction.Pause)]
public partial class PaletteToggle : Sprite2D
{
    [Export] public int Index { get; private set; }


    public virtual void OnRoomStart()
    {
        LateUpdatePost();
    }

    public virtual void ActivateSelf()
    {
        ActivateSelfCore();
        Visible = Room.HasCurrent && Room.Current.GetPlayer(0) is { State: PlayerState.DebugMode };
    }

    public virtual void LateUpdatePost()
    {
        Room room = Room.Current;
        Visible = room.GetPlayer(0) is { State: PlayerState.DebugMode };
        if (Texture is null) return;

        Rect2 bounds = GetBoundingBox();
        float left = MathF.Floor(bounds.Position.X);
        float top = MathF.Floor(bounds.Position.Y);
        float right = MathF.Floor(bounds.End.X) - 1f;
        float bottom = MathF.Floor(bounds.End.Y) - 1f;

        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            View? view = room.GetView(i);
            if (view is null || !view.Visible) continue;

            float x = view.Data.RawX + view.Width * 0.5f;
            float y = view.Data.RawY + view.Height * 0.5f;

            if (x < left || x > right || y < top || y > bottom) continue;

            TogglePalette();
        }
    }

    /// <summary>
    ///     Toggles or updates the active palette when the viewport camera enters this trigger area.
    ///     An extension point for stage-specific palette transition logic.
    /// </summary>
    protected virtual void TogglePalette()
    {
    }
}
