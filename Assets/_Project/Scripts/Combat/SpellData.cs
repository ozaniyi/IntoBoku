using System;
using System.Collections.Generic;
using Game.Recognition;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Serializable single stroke composed of ordered 2D points for Inspector authoring.
    /// </summary>
    [Serializable]
    public class StrokeData
    {
        public List<Vector2> points = new List<Vector2>();

        public StrokeData()
        {
        }

        public StrokeData(IEnumerable<Vector2> initialPoints)
        {
            if (initialPoints != null)
            {
                points.AddRange(initialPoints);
            }
        }
    }

    /// <summary>
    /// Data-driven definition of a calligraphic spell and its gesture template strokes.
    /// </summary>
    [CreateAssetMenu(fileName = "NewSpell", menuName = "Game/Spell Data")]
    public class SpellData : ScriptableObject
    {
        [Header("Identity")]
        public string spellId;
        public string displayName;
        public SpellType spellType;

        [Header("Combat Parameters")]
        [Min(0)]
        public int damage;

        [Min(0)]
        public int shieldAmount;

        [Range(0f, 1f)]
        public float stunPushbackPercent;

        [Min(0f)]
        public float cooldownSeconds;

        [Header("Gesture Template")]
        public List<StrokeData> templateStrokes = new List<StrokeData>();

        /// <summary>
        /// Converts the authored template strokes into a normalized $P GestureTemplate.
        /// </summary>
        public GestureTemplate ToGestureTemplate(int numPoints = PointCloudRecognizer.DefaultNumPoints)
        {
            List<Point2D> rawPoints = new List<Point2D>();

            if (templateStrokes != null)
            {
                for (int strokeIndex = 0; strokeIndex < templateStrokes.Count; strokeIndex++)
                {
                    StrokeData stroke = templateStrokes[strokeIndex];
                    if (stroke == null || stroke.points == null || stroke.points.Count == 0)
                    {
                        continue;
                    }

                    for (int pointIndex = 0; pointIndex < stroke.points.Count; pointIndex++)
                    {
                        Vector2 p = stroke.points[pointIndex];
                        rawPoints.Add(new Point2D(p.x, p.y, strokeIndex));
                    }
                }
            }

            string templateName = !string.IsNullOrEmpty(spellId) ? spellId : name;
            return new GestureTemplate(templateName, rawPoints, numPoints);
        }
    }
}
