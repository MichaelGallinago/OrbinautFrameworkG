using Framework.Camera;
using Framework.Core;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Water;

[GameObject]
public sealed partial class WaterFlash : Node2D
{
    private const int DisplayTimerInitial = 3;
    private const int FlashZIndex = -15;

    private int _displayTimer = DisplayTimerInitial;

    public void EarlyUpdatePost()
    {
        switch (Game.Current.AdvanceBaseStep)
        {
            case true when _displayTimer == 0:
                Destroy();
                return;
            case true: _displayTimer--; break;
        }

        QueueRedraw();
    }

    public override void _Ready()
    {
        MaxAllowedGameState = GameState.StopObjects;
        ZAsRelative = false;
        ZIndex = FlashZIndex;

        QueueRedraw();
    }

    public override void _Draw()
    {
        float paletteBound = Game.Current.Palette.PaletteBound;

        for (var viewIndex = 0; viewIndex < CullingConstants.ViewCount; viewIndex++)
            DrawOnView(viewIndex, paletteBound);
    }

    private void DrawOnView(int viewIndex, float paletteBound)
    {
        View? view = Room.Current.GetView(viewIndex);
        if (view is null || !view.Visible) return;

        float viewX = view.FinalX;
        float viewY = view.FinalY;
        float viewWidth = view.Width;
        float viewHeight = view.Height;

        if (Position.X < viewX || Position.X >= viewX + viewWidth ||
            Position.Y < viewY || Position.Y >= viewY + viewHeight) return;

        float topY = MathF.Floor(paletteBound);
        float bottomY = MathF.Floor(viewY + viewHeight);
        if (topY >= bottomY) return;

        float height = bottomY - topY;
        var rectangle = new Rect2(MathF.Floor(viewX) - Position.X, topY - Position.Y, viewWidth, height);
        DrawRect(rectangle, Colors.White);
    }
}
