using System;
using System.Collections.Generic;

namespace Game.Recognition
{
    /// <summary>
    /// Represents a named gesture template stored as normalized $P point-cloud points.
    /// </summary>
    public sealed class GestureTemplate
    {
        public string Name { get; }
        public Point2D[] Points { get; }
        public int StrokeCount { get; }

        public bool IsValid => Points != null && Points.Length > 0;

        public GestureTemplate(
            string name,
            IReadOnlyList<Point2D> rawPoints,
            int numPoints = PointCloudRecognizer.DefaultNumPoints)
        {
            Name = name ?? string.Empty;
            StrokeCount = PointCloudRecognizer.CountStrokes(rawPoints);
            Points = rawPoints != null && rawPoints.Count > 0
                ? PointCloudRecognizer.Normalize(rawPoints, numPoints)
                : Array.Empty<Point2D>();
        }
    }
}
