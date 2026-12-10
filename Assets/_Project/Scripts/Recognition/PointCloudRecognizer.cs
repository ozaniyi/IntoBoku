using System;
using System.Collections.Generic;

namespace Game.Recognition
{
    /// <summary>
    /// Pure C# implementation of the $P Point-Cloud Recognizer (Vatavu, Anthony, Wobbrock).
    /// Matches single- and multi-stroke gestures independently of stroke order and direction.
    /// </summary>
    public sealed class PointCloudRecognizer
    {
        public const int DefaultNumPoints = 32;
        public const float DefaultMatchThreshold = 0.62f;
        public const float DefaultStrokeMismatchPenalty = 0.15f;

        private const float Epsilon = 1e-6f;
        private const float GreedyExponent = 0.50f;
        private const float MaxAverageCloudDistance = 0.35f;

        public int NumPoints { get; }
        public float MatchThreshold { get; }
        public float StrokeMismatchPenalty { get; }

        public PointCloudRecognizer(
            float matchThreshold = DefaultMatchThreshold,
            int numPoints = DefaultNumPoints,
            float strokeMismatchPenalty = DefaultStrokeMismatchPenalty)
        {
            if (numPoints < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(numPoints), "Point count must be at least 2.");
            }

            MatchThreshold = Clamp01(matchThreshold);
            NumPoints = numPoints;
            StrokeMismatchPenalty = Clamp01(strokeMismatchPenalty);
        }

        /// <summary>
        /// Classifies raw candidate stroke points against a set of normalized gesture templates.
        /// </summary>
        public RecognitionResult Recognize(
            IReadOnlyList<Point2D> candidatePoints,
            IReadOnlyList<GestureTemplate> templates)
        {
            return Classify(candidatePoints, templates, MatchThreshold, NumPoints, StrokeMismatchPenalty);
        }

        /// <summary>
        /// Evaluates raw candidate points against every template and returns individual scores in template order.
        /// </summary>
        public RecognitionResult[] ScoreAll(
            IReadOnlyList<Point2D> candidatePoints,
            IReadOnlyList<GestureTemplate> templates)
        {
            return ScoreAll(candidatePoints, templates, MatchThreshold, NumPoints, StrokeMismatchPenalty);
        }

        /// <summary>
        /// Static entry point returning individual scores for every template in order.
        /// </summary>
        public static RecognitionResult[] ScoreAll(
            IReadOnlyList<Point2D> candidatePoints,
            IReadOnlyList<GestureTemplate> templates,
            float matchThreshold = DefaultMatchThreshold,
            int numPoints = DefaultNumPoints,
            float strokeMismatchPenalty = DefaultStrokeMismatchPenalty)
        {
            if (templates == null || templates.Count == 0)
            {
                return Array.Empty<RecognitionResult>();
            }

            RecognitionResult[] results = new RecognitionResult[templates.Count];
            if (candidatePoints == null || candidatePoints.Count == 0)
            {
                for (int i = 0; i < templates.Count; i++)
                {
                    string name = templates[i] != null ? templates[i].Name : string.Empty;
                    results[i] = new RecognitionResult(name, 0f, false);
                }

                return results;
            }

            Point2D[] normalizedCandidate = Normalize(candidatePoints, numPoints);
            int candidateStrokeCount = CountStrokes(candidatePoints);
            float threshold = Clamp01(matchThreshold);
            float penalty = Clamp01(strokeMismatchPenalty);

            for (int i = 0; i < templates.Count; i++)
            {
                GestureTemplate template = templates[i];
                if (template == null || !template.IsValid || normalizedCandidate.Length == 0)
                {
                    string name = template != null ? template.Name : string.Empty;
                    results[i] = new RecognitionResult(name, 0f, false);
                    continue;
                }

                Point2D[] templatePoints = template.Points.Length == numPoints
                    ? template.Points
                    : Normalize(template.Points, numPoints);

                float distance = GreedyCloudMatch(normalizedCandidate, templatePoints);
                float score = float.IsInfinity(distance) ? 0f : DistanceToScore(distance, numPoints);

                int templateStrokeCount = template.StrokeCount > 0
                    ? template.StrokeCount
                    : CountStrokes(template.Points);
                if (candidateStrokeCount != templateStrokeCount)
                {
                    score = Clamp01(score - penalty);
                }

                results[i] = new RecognitionResult(template.Name, score, score >= threshold);
            }

            return results;
        }

        /// <summary>
        /// Static entry point for $P point-cloud gesture classification.
        /// </summary>
        public static RecognitionResult Classify(
            IReadOnlyList<Point2D> candidatePoints,
            IReadOnlyList<GestureTemplate> templates,
            float matchThreshold = DefaultMatchThreshold,
            int numPoints = DefaultNumPoints,
            float strokeMismatchPenalty = DefaultStrokeMismatchPenalty)
        {
            RecognitionResult[] scores = ScoreAll(
                candidatePoints,
                templates,
                matchThreshold,
                numPoints,
                strokeMismatchPenalty);

            if (scores.Length == 0)
            {
                return RecognitionResult.None;
            }

            RecognitionResult best = scores[0];
            for (int i = 1; i < scores.Length; i++)
            {
                if (scores[i].Score > best.Score)
                {
                    best = scores[i];
                }
            }

            return best;
        }

        /// <summary>
        /// Counts the number of distinct StrokeIds present in a point sequence.
        /// </summary>
        public static int CountStrokes(IReadOnlyList<Point2D> points)
        {
            if (points == null || points.Count == 0)
            {
                return 0;
            }

            HashSet<int> strokeIds = new HashSet<int>();
            for (int i = 0; i < points.Count; i++)
            {
                strokeIds.Add(points[i].StrokeId);
            }

            return strokeIds.Count;
        }

        /// <summary>
        /// Runs the full $P normalization pipeline: Resample -> Scale -> Translate to Origin.
        /// </summary>
        public static Point2D[] Normalize(
            IReadOnlyList<Point2D> rawPoints,
            int numPoints = DefaultNumPoints)
        {
            if (rawPoints == null || rawPoints.Count == 0)
            {
                return Array.Empty<Point2D>();
            }

            if (numPoints < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(numPoints), "Point count must be at least 2.");
            }

            Point2D[] resampled = Resample(rawPoints, numPoints);
            Point2D[] scaled = Scale(resampled);
            return TranslateToOrigin(scaled);
        }

        public static Point2D[] Resample(IReadOnlyList<Point2D> points, int numPoints)
        {
            if (points == null || points.Count == 0)
            {
                return Array.Empty<Point2D>();
            }

            List<Point2D> src = new List<Point2D>(points.Count + numPoints);
            for (int i = 0; i < points.Count; i++)
            {
                src.Add(points[i]);
            }

            float totalLength = PathLength(src);
            if (totalLength <= Epsilon)
            {
                Point2D[] collapsed = new Point2D[numPoints];
                Point2D anchor = src[0];
                for (int i = 0; i < numPoints; i++)
                {
                    collapsed[i] = anchor;
                }

                return collapsed;
            }

            float interval = totalLength / (numPoints - 1);
            float accumulated = 0f;

            List<Point2D> resampled = new List<Point2D>(numPoints) { src[0] };

            for (int i = 1; i < src.Count && resampled.Count < numPoints; i++)
            {
                if (src[i].StrokeId == src[i - 1].StrokeId)
                {
                    float segmentLength = Distance(src[i - 1], src[i]);
                    if (segmentLength > Epsilon && accumulated + segmentLength >= interval)
                    {
                        float t = (interval - accumulated) / segmentLength;
                        float qx = src[i - 1].X + t * (src[i].X - src[i - 1].X);
                        float qy = src[i - 1].Y + t * (src[i].Y - src[i - 1].Y);
                        Point2D interpolated = new Point2D(qx, qy, src[i].StrokeId);

                        resampled.Add(interpolated);
                        src.Insert(i, interpolated);
                        accumulated = 0f;
                    }
                    else
                    {
                        accumulated += segmentLength;
                    }
                }
            }

            Point2D lastPoint = src[src.Count - 1];
            while (resampled.Count < numPoints)
            {
                resampled.Add(lastPoint);
            }

            return resampled.ToArray();
        }

        public static Point2D[] Scale(Point2D[] points)
        {
            if (points == null || points.Length == 0)
            {
                return Array.Empty<Point2D>();
            }

            float minX = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < points.Length; i++)
            {
                Point2D p = points[i];
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
            }

            float scale = Math.Max(maxX - minX, maxY - minY);
            Point2D[] scaled = new Point2D[points.Length];

            if (scale <= Epsilon)
            {
                for (int i = 0; i < points.Length; i++)
                {
                    scaled[i] = new Point2D(0f, 0f, points[i].StrokeId);
                }

                return scaled;
            }

            float invScale = 1f / scale;
            for (int i = 0; i < points.Length; i++)
            {
                Point2D p = points[i];
                scaled[i] = new Point2D(
                    (p.X - minX) * invScale,
                    (p.Y - minY) * invScale,
                    p.StrokeId);
            }

            return scaled;
        }

        public static Point2D[] TranslateToOrigin(Point2D[] points)
        {
            if (points == null || points.Length == 0)
            {
                return Array.Empty<Point2D>();
            }

            float cx = 0f;
            float cy = 0f;

            for (int i = 0; i < points.Length; i++)
            {
                cx += points[i].X;
                cy += points[i].Y;
            }

            cx /= points.Length;
            cy /= points.Length;

            Point2D[] translated = new Point2D[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                Point2D p = points[i];
                translated[i] = new Point2D(p.X - cx, p.Y - cy, p.StrokeId);
            }

            return translated;
        }

        private static float GreedyCloudMatch(Point2D[] points, Point2D[] template)
        {
            int n = points.Length;
            int step = Math.Max(1, (int)Math.Floor(Math.Pow(n, 1.0 - GreedyExponent)));
            float minDistance = float.PositiveInfinity;

            for (int i = 0; i < n; i += step)
            {
                float d1 = CloudDistance(points, template, i);
                float d2 = CloudDistance(template, points, i);

                if (d1 < minDistance) minDistance = d1;
                if (d2 < minDistance) minDistance = d2;
            }

            return minDistance;
        }

        private static float CloudDistance(Point2D[] pts1, Point2D[] pts2, int startIndex)
        {
            int n = pts1.Length;
            bool[] matched = new bool[n];
            float sum = 0f;
            int i = startIndex;

            do
            {
                int bestIndex = -1;
                float minDistSq = float.PositiveInfinity;

                for (int j = 0; j < n; j++)
                {
                    if (matched[j])
                    {
                        continue;
                    }

                    float dx = pts1[i].X - pts2[j].X;
                    float dy = pts1[i].Y - pts2[j].Y;
                    float distSq = dx * dx + dy * dy;

                    if (distSq < minDistSq)
                    {
                        minDistSq = distSq;
                        bestIndex = j;
                    }
                }

                matched[bestIndex] = true;
                float weight = 1f - ((i - startIndex + n) % n) / (float)n;
                sum += weight * (float)Math.Sqrt(minDistSq);
                i = (i + 1) % n;
            }
            while (i != startIndex);

            return sum;
        }

        private static float DistanceToScore(float cloudDistance, int numPoints)
        {
            float totalWeight = (numPoints + 1) * 0.5f;
            float averageDistance = cloudDistance / totalWeight;
            return Clamp01(1f - (averageDistance / MaxAverageCloudDistance));
        }

        private static float PathLength(IReadOnlyList<Point2D> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                if (points[i].StrokeId == points[i - 1].StrokeId)
                {
                    length += Distance(points[i - 1], points[i]);
                }
            }

            return length;
        }

        private static float Distance(Point2D a, Point2D b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
