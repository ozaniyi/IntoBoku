using System;
using System.Collections.Generic;
using Game.Recognition;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Target anchor point on the combat HUD/arena where a spell's pixel art VFX plays.
    /// </summary>
    public enum SpellVfxAnchor
    {
        Enemy,
        PlayerShield,
        PlayerHp
    }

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
    /// Serializable alternate gesture template variation (e.g. wide/narrow/slanted drawings of the same spell).
    /// </summary>
    [Serializable]
    public class TemplateVariant
    {
        public string variantName;
        public List<StrokeData> strokes = new List<StrokeData>();

        public TemplateVariant()
        {
        }

        public TemplateVariant(string name, List<StrokeData> variantStrokes)
        {
            variantName = name;
            strokes = variantStrokes ?? new List<StrokeData>();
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
        public string kanjiSymbol;
        public Sprite kanjiIcon;
        public SpellType spellType;
        public bool isStarterSpell = true;

        [Header("Combat Parameters")]
        [Min(0)]
        public int damage;

        [Min(0)]
        public int shieldAmount;

        [Min(0)]
        public int healAmount;

        [Range(0f, 1f)]
        public float stunPushbackPercent;

        [Header("Poison (DoT)")]
        [Min(0)]
        public int dotDamagePerTick;

        [Min(0f)]
        public float dotDurationSeconds;

        [Header("Execute")]
        [Range(0f, 1f)]
        public float executeHpThreshold = 0.4f;

        [Min(0)]
        public int executeBonusDamage;

        [Header("Cooldown")]
        [Min(0f)]
        public float cooldownSeconds;

        [Header("Pixel Art VFX (4-Frame Sequence)")]
        public Sprite[] vfxFrames;
        public SpellVfxAnchor vfxAnchor = SpellVfxAnchor.Enemy;

        [Header("Gesture Template")]
        public List<StrokeData> templateStrokes = new List<StrokeData>();
        public List<TemplateVariant> additionalVariants = new List<TemplateVariant>();

        /// <summary>
        /// Converts the primary templateStrokes into a single normalized $P GestureTemplate.
        /// </summary>
        public GestureTemplate ToGestureTemplate(int numPoints = PointCloudRecognizer.DefaultNumPoints)
        {
            string templateName = !string.IsNullOrEmpty(spellId) ? spellId : name;
            return BuildTemplateFromStrokes(templateName, templateStrokes, numPoints);
        }

        /// <summary>
        /// Converts the primary templateStrokes and all valid additionalVariants into normalized $P GestureTemplates.
        /// </summary>
        public List<GestureTemplate> ToGestureTemplates(int numPoints = PointCloudRecognizer.DefaultNumPoints)
        {
            List<GestureTemplate> templates = new List<GestureTemplate>();
            string templateName = !string.IsNullOrEmpty(spellId) ? spellId : name;

            GestureTemplate primary = BuildTemplateFromStrokes(templateName, templateStrokes, numPoints);
            if (primary.IsValid)
            {
                templates.Add(primary);
            }

            if (additionalVariants != null)
            {
                for (int i = 0; i < additionalVariants.Count; i++)
                {
                    TemplateVariant variant = additionalVariants[i];
                    if (variant == null || variant.strokes == null || variant.strokes.Count == 0)
                    {
                        continue;
                    }

                    GestureTemplate compiled = BuildTemplateFromStrokes(templateName, variant.strokes, numPoints);
                    if (compiled.IsValid)
                    {
                        templates.Add(compiled);
                    }
                }
            }

            return templates;
        }

        private static GestureTemplate BuildTemplateFromStrokes(
            string templateName,
            List<StrokeData> strokes,
            int numPoints)
        {
            List<Point2D> rawPoints = new List<Point2D>();

            if (strokes != null)
            {
                for (int strokeIndex = 0; strokeIndex < strokes.Count; strokeIndex++)
                {
                    StrokeData stroke = strokes[strokeIndex];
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

            return new GestureTemplate(templateName, rawPoints, numPoints);
        }
    }
}
