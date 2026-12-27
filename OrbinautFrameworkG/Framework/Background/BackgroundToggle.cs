using Framework.Culling;
using Framework.GameObjects;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Background;

[GameObject]
[Culler(CullAction.Pause)]
public partial class BackgroundToggle : Sprite2D
{
    [Export] public int Index { get; private set; }


    public virtual void LateUpdatePost()
    {
        if (Texture is null) return;

        Visible = Room.Current.GetPlayer(0) is { State: PlayerState.DebugMode };

        Viewport viewport = GetViewport();
        Camera2D? camera = viewport.GetCamera2D();
        if (camera is null) return;

        Vector2 cameraPosition = camera.GetScreenCenterPosition();
        if (GetBoundingBox().HasPoint(cameraPosition))
            ToggleBackground(0);
    }

    /// <summary>
    ///     Toggles or updates the background configuration when the viewport camera enters this trigger area.
    ///     An extension point for stage-specific background transition logic.
    /// </summary>
    /// <param name="viewIndex">The index of the viewport or camera view triggering the transition.</param>
    protected virtual void ToggleBackground(int viewIndex)
    {
    }
}
