using Game.UI;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Switches the battle arena background cleanly across 3 Sumi-e zones (180x160 PPU 16):
    /// Zone 1 (Kat 1-3 / Tutorial): BG_Zone1_Bambu
    /// Zone 2 (Kat 4-6): BG_Zone2_Tapinak
    /// Zone 3 (Kat 7-9 / Boss): BG_Zone3_SogunKalesi (enables light-parchment HUD text readability).
    /// Also maps each enemy thematically in Dojo mode.
    /// </summary>
    public class ArenaBackgroundController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private SpriteRenderer backgroundRenderer;
        [SerializeField] private CombatHudUI combatHudUI;

        [Header("3 Zone Sprites (180x160, PPU 16)")]
        [SerializeField] private Sprite zone1BambuSprite;
        [SerializeField] private Sprite zone2TapinakSprite;
        [SerializeField] private Sprite zone3SogunKalesiSprite;

        public int ActiveZoneIndex { get; private set; } = 1;

        private void Awake()
        {
            if (backgroundRenderer == null)
            {
                backgroundRenderer = GetComponentInChildren<SpriteRenderer>(true);
            }

            if (combatHudUI == null)
            {
                combatHudUI = FindFirstObjectByType<CombatHudUI>(FindObjectsInactive.Include);
            }
        }

        public void ApplyZoneForFloor(int floorNumber)
        {
            if (floorNumber >= 7) ApplyZone(3);
            else if (floorNumber >= 4) ApplyZone(2);
            else ApplyZone(1);
        }

        public void ApplyZoneForTutorial()
        {
            ApplyZone(1);
        }

        public void ApplyZoneForDojoEnemy(EnemyData enemyData)
        {
            if (enemyData == null)
            {
                ApplyZone(1);
                return;
            }

            string name = enemyData.enemyName ?? string.Empty;
            if (enemyData.archetype == EnemyArchetype.Boss ||
                enemyData.archetype == EnemyArchetype.Heavy ||
                name.IndexOf("Şogun", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Oni", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ApplyZone(3);
                return;
            }

            if (enemyData.archetype == EnemyArchetype.Armored ||
                enemyData.hasIronShieldCycle ||
                enemyData.hasRitualCycle ||
                name.IndexOf("Keşiş", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Samuray", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Rahip", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ApplyZone(2);
                return;
            }

            ApplyZone(1);
        }

        public void ApplyZone(int zoneIndex)
        {
            ActiveZoneIndex = Mathf.Clamp(zoneIndex, 1, 3);

            Sprite target = zone1BambuSprite;
            if (ActiveZoneIndex == 2 && zone2TapinakSprite != null) target = zone2TapinakSprite;
            else if (ActiveZoneIndex == 3 && zone3SogunKalesiSprite != null) target = zone3SogunKalesiSprite;

            if (backgroundRenderer != null && target != null)
            {
                backgroundRenderer.sprite = target;

                // Match exact 270x240px world footprint (16.875 x 15.0 units) for 180x160 PPU 16 sprites
                float spriteW = target.rect.width;
                if (spriteW > 1f)
                {
                    float scale = 270f / spriteW; // 180px -> 1.50f, 135px -> 2.00f
                    backgroundRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                }
            }

            combatHudUI?.SetDarkBackdropReadability(ActiveZoneIndex == 3);
        }
    }
}
