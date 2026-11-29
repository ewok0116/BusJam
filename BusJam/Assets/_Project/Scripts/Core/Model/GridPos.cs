using System;

namespace BusJam.Core.Model
{
    /// <summary>
    /// Integer grid coordinate. Y = 0 is the top row (the row next to the exit).
    /// Own struct instead of UnityEngine.Vector2Int keeps the core layer Unity-free.
    /// </summary>
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public readonly int X;
        public readonly int Y;

        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>4-neighbourhood (no diagonals), same as the original game.</summary>
        public static readonly GridPos[] Directions =
        {
            new GridPos(0, -1), // up (towards exit)
            new GridPos(1, 0),
            new GridPos(-1, 0),
            new GridPos(0, 1)
        };

        public static GridPos operator +(GridPos a, GridPos b) => new GridPos(a.X + b.X, a.Y + b.Y);
        public static bool operator ==(GridPos a, GridPos b) => a.Equals(b);
        public static bool operator !=(GridPos a, GridPos b) => !a.Equals(b);

        public bool Equals(GridPos other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridPos other && Equals(other);
        public override int GetHashCode() => (X * 397) ^ Y;
        public override string ToString() => $"({X},{Y})";
    }
}
