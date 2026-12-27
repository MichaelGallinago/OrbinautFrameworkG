using System.Runtime.CompilerServices;
using Godot;

namespace Framework.Utilities;

public enum Quadrant : byte
{
    Down,
    Right,
    Up,
    Left
}

public static class QuadrantExtensions
{
    private const float RightQuadrantStartDegrees = 45f;
    private const float UpQuadrantStartDegrees = 135f;
    private const float LeftQuadrantStartDegrees = 225f;
    private const float DownQuadrantStartDegrees = 315f;

    extension(Quadrant)
    {
        public static int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => 4;
        }

        /// <summary>
        ///     Converts an angle in radians to its corresponding quadrant.
        /// </summary>
        /// <param name="angle">The angle in radians.</param>
        /// <returns>The Quadrant enum value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Quadrant FromAngle(float angle) => angle switch
        {
            > RightQuadrantStartDegrees * MathG.DegreesToRadians
                and < UpQuadrantStartDegrees * MathG.DegreesToRadians => Quadrant.Right,
            >= UpQuadrantStartDegrees * MathG.DegreesToRadians
                and <= LeftQuadrantStartDegrees * MathG.DegreesToRadians => Quadrant.Up,
            > LeftQuadrantStartDegrees * MathG.DegreesToRadians
                and < DownQuadrantStartDegrees * MathG.DegreesToRadians => Quadrant.Left,
            _ => Quadrant.Down
        };
    }

    extension(Quadrant quadrant)
    {
        public bool IsVertical
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => quadrant is Quadrant.Down or Quadrant.Up;
        }

        public bool IsHorizontal
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => quadrant is Quadrant.Left or Quadrant.Right;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2 ApplyOffset(Vector2 position, float distance)
        {
            switch (quadrant)
            {
                case Quadrant.Down: position.Y += distance; break;
                case Quadrant.Right: position.X += distance; break;
                case Quadrant.Up: position.Y -= distance; break;
                case Quadrant.Left:
                default: position.X -= distance; break;
            }

            return position;
        }
    }
}
