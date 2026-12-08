using System;

namespace Game.Recognition
{
    /// <summary>
    /// Immutable 2D sample point belonging to a specific stroke.
    /// </summary>
    public readonly struct Point2D : IEquatable<Point2D>
    {
        public float X { get; }
        public float Y { get; }
        public int StrokeId { get; }

        public Point2D(float x, float y, int strokeId)
        {
            X = x;
            Y = y;
            StrokeId = strokeId;
        }

        public bool Equals(Point2D other)
        {
            return X.Equals(other.X)
                && Y.Equals(other.Y)
                && StrokeId == other.StrokeId;
        }

        public override bool Equals(object obj)
        {
            return obj is Point2D other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ StrokeId;
                return hash;
            }
        }

        public static bool operator ==(Point2D left, Point2D right) => left.Equals(right);
        public static bool operator !=(Point2D left, Point2D right) => !left.Equals(right);

        public override string ToString() => $"({X:F3}, {Y:F3}) [Stroke {StrokeId}]";
    }
}
