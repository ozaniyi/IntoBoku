using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Data-driven enemy definition for encounters, armor, enrage behavior,
    /// optional pixel art sprite animations (Idle/Attack/Hurt), and greybox fallback visuals.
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

        [Header("Ritual Cycle (e.g., Gölge Rahip)")]
        public bool hasRitualCycle = false;

        [Min(2)]
        public int ritualEveryNActions = 2;

        [Min(0)]
        public int ritualShieldAmount = 14;

        [Min(0)]
        public int ritualHealAmount = 10;

        [Header("Multi-Hit Cycle (e.g., Gölge Shinobi)")]
        public bool hasMultiHitCycle = false;

        [Min(2)]
        public int multiHitEveryNActions = 2;

        [Min(2)]
        public int multiHitCount = 2;

        [Min(1)]
        public int multiHitDamagePerHit = 7;

        [Min(0.05f)]
        public float multiHitInterval = 0.22f;

        [Header("Iron Shield Cycle (e.g., Demir Keşiş)")]
        public bool hasIronShieldCycle = false;

        [Min(2)]
        public int ironShieldEveryNActions = 2;

        [Min(1)]
        public int ironShieldAmount = 16;

        [Min(1)]
        public int ironShieldFollowupHeavyDamage = 17;

        [Header("Second Phase (Boss)")]
        public bool hasSecondPhase = false;

        [Range(0f, 1f)]
        public float secondPhaseHpThreshold = 0.5f;

        [Min(0)]
        public int secondPhaseShieldBonus = 20;

        [Min(1f)]
        public float secondPhaseSpeedMultiplier = 1.2f;

        [Min(1f)]
        public float secondPhaseDamageMultiplier = 1.2f;

        public string secondPhaseAnnouncement = "FAZ II: KIZIL ÖFKE";

        [Header("Pixel Art Visuals (Optional — overrides placeholder when idleFrames is set)")]
        public Sprite[] idleFrames;

        [Min(0.1f)]
        public float idleFrameRate = 4f;

        public Sprite[] attackFrames;

        [Min(0.02f)]
        public float attackFrameDuration = 0.13f;

        public Sprite[] shieldFrames;

        [Min(0.02f)]
        public float shieldFrameDuration = 0.19f;

        public Sprite attackSprite;
        public Sprite hurtSprite;
        public Vector2 spriteOffset = Vector2.zero;

        [Min(1f)]
        public float spriteScale = 2f;

        [Header("Audio (Optional)")]
        public AudioClip customAttackSfx;

        [Header("Greybox Placeholder Visuals (Fallback)")]
        public Color placeholderColor = new Color(0.42f, 0.11f, 0.11f, 1f);
        public Vector2 placeholderScale = new Vector2(42f, 42f);

        public bool HasCustomSprites
        {
            get
            {
                if (idleFrames == null || idleFrames.Length == 0)
                {
                    return false;
                }

                for (int i = 0; i < idleFrames.Length; i++)
                {
                    if (idleFrames[i] != null)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool HasAttackFrames
        {
            get
            {
                if (attackFrames == null || attackFrames.Length == 0)
                {
                    return false;
                }

                for (int i = 0; i < attackFrames.Length; i++)
                {
                    if (attackFrames[i] != null)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool HasShieldFrames
        {
            get
            {
                if (shieldFrames == null || shieldFrames.Length == 0)
                {
                    return false;
                }

                for (int i = 0; i < shieldFrames.Length; i++)
                {
                    if (shieldFrames[i] != null)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }
}
