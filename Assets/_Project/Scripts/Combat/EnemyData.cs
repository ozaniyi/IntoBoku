using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Data-driven enemy definition for encounters, armor, enrage behavior, and greybox visuals.
    /// </summary>
    [CreateAssetMenu(fileName = "NewEnemy", menuName = "Game/Enemy Data")]
    public class EnemyData : ScriptableObject
    {
        [Header("Identity")]
        public string enemyName = "Düşman";
        public EnemyArchetype archetype = EnemyArchetype.Fast;

        [Header("Combat Stats")]
        [Min(1)]
        public int maxHp = 100;

        [Min(0.1f)]
        public float attackInterval = 4.0f;

        [Min(1)]
        public int attackDamage = 15;

        [Min(0)]
        public int flatArmor = 0;

        [Header("Enrage (Boss)")]
        public bool hasEnrage = false;

        [Range(0f, 1f)]
        public float enrageHpThreshold = 0.5f;

        [Min(1f)]
        public float enrageSpeedMultiplier = 1.3f;

        [Header("Greybox Placeholder Visuals")]
        public Color placeholderColor = new Color(0.42f, 0.11f, 0.11f, 1f);
        public Vector2 placeholderScale = new Vector2(42f, 42f);
    }
}
