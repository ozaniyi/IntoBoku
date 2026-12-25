using Game.Recognition;
using Game.UI;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Runs a lightweight 2-step interactive tutorial on the player's very first combat in MainGame.unity
    /// (Attack with 一, Defend with 土 at ~78% enemy charge) without touching Time.timeScale,
    /// and displays a brief non-intrusive hint after 2 consecutive failed draws during normal combat.
    /// </summary>
    public class CombatTutorialController : MonoBehaviour
    {
        public const string TutorialDonePrefsKey = "IntoBoku_TutorialDone";

        private enum TutorialStep
        {
            Inactive,
            WaitForAttack,
            WaitForEnemyCharge,
            WaitForDefend
        }

        [Header("Scene References")]
        [SerializeField] private CombatController combatController;
        [SerializeField] private EnemyCombatUnit enemy;
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private KanjiGhostGuide kanjiGhostGuide;

        [Header("Tutorial Spells (auto-resolved if null)")]
        [SerializeField] private SpellData kesikSpell;
        [SerializeField] private SpellData toprakSpell;

        [Header("First-Combat Tutorial")]
        [SerializeField] private bool enableFirstCombatTutorial = true;
        [SerializeField] private bool forceReplayInEditor = false;
        [SerializeField, Range(0.50f, 0.95f)] private float defendPauseProgress = 0.78f;

        [Header("Consecutive Fail Hint (Normal Combat)")]
        [SerializeField, Min(1)] private int consecutiveFailsForHint = 2;
        [SerializeField, Min(0.5f)] private float failHintDuration = 2.5f;
        [SerializeField] private string failHintMessage = "İpucu: Şekli görmek için alttaki mühre dokun";

        public bool IsTutorialActive => _step != TutorialStep.Inactive;

        private TutorialStep _step = TutorialStep.Inactive;
        private bool _pendingShowAttackGuide;
        private bool _hasTriggeredThisSession;
        private int _consecutiveFailCount;

        private void Awake()
        {
            if (combatController == null)
            {
                combatController = FindFirstObjectByType<CombatController>(FindObjectsInactive.Include);
            }

            if (enemy == null)
            {
                enemy = FindFirstObjectByType<EnemyCombatUnit>(FindObjectsInactive.Include);
            }

            if (drawingPad == null)
            {
                drawingPad = FindFirstObjectByType<DrawingPad>(FindObjectsInactive.Include);
            }

            if (kanjiGhostGuide == null)
            {
                kanjiGhostGuide = FindFirstObjectByType<KanjiGhostGuide>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            if (combatController != null)
            {
                combatController.OnEncounterStarted += HandleEncounterStarted;
                combatController.OnSpellCast += HandleSpellCast;
                combatController.OnCombatEnded += HandleCombatEnded;
            }

            if (drawingPad != null)
            {
                drawingPad.OnSpellFailed += HandleSpellFailed;
            }
        }

        private void OnDisable()
        {
            if (combatController != null)
            {
                combatController.OnEncounterStarted -= HandleEncounterStarted;
                combatController.OnSpellCast -= HandleSpellCast;
                combatController.OnCombatEnded -= HandleCombatEnded;
            }

            if (drawingPad != null)
            {
                drawingPad.OnSpellFailed -= HandleSpellFailed;
            }

            // Safely release enemy timer pause if combat screen closes (e.g., returning to Main Menu).
            ResetRuntimeState();
        }

        private void Update()
        {
            if (_step != TutorialStep.WaitForEnemyCharge)
            {
                return;
            }

            if (enemy == null || enemy.IsDead || (combatController != null && combatController.State != CombatState.Active))
            {
                ResetRuntimeState();
                return;
            }

            if (enemy.AttackProgress >= defendPauseProgress)
            {
                _step = TutorialStep.WaitForDefend;
                enemy.IsAttackTimerPaused = true;
                kanjiGhostGuide?.ShowGuide(toprakSpell, "Korunmak için çiz", lockUntilCleared: true);
            }
        }

        private void LateUpdate()
        {
            if (!_pendingShowAttackGuide)
            {
                return;
            }

            _pendingShowAttackGuide = false;

            if (_step == TutorialStep.WaitForAttack && kesikSpell != null && kanjiGhostGuide != null)
            {
                kanjiGhostGuide.ShowGuide(kesikSpell, "Saldırmak için çiz", lockUntilCleared: true);
            }
        }

        private void HandleEncounterStarted(EnemyData enemyData)
        {
            ResetRuntimeState();

            if (!ShouldRunFirstCombatTutorial())
            {
                return;
            }

            ResolveTutorialSpells();
            if (kesikSpell == null || toprakSpell == null || enemy == null || kanjiGhostGuide == null)
            {
                return;
            }

            _hasTriggeredThisSession = true;
            _step = TutorialStep.WaitForAttack;
            enemy.IsAttackTimerPaused = true;
            // Defer ShowGuide to LateUpdate of the same frame so it always runs after KanjiGhostGuide's OnEncounterStarted HideGuide().
            _pendingShowAttackGuide = true;
        }

        private void HandleSpellCast(SpellData castSpell)
        {
            _consecutiveFailCount = 0;

            if (_step == TutorialStep.WaitForAttack && IsMatchingSpell(castSpell, kesikSpell, "kesik"))
            {
                _pendingShowAttackGuide = false;
                kanjiGhostGuide?.HideGuide();
                _step = TutorialStep.WaitForEnemyCharge;
                if (enemy != null)
                {
                    enemy.IsAttackTimerPaused = false;
                }

                return;
            }

            if (_step == TutorialStep.WaitForDefend && IsMatchingSpell(castSpell, toprakSpell, "toprak"))
            {
                _step = TutorialStep.Inactive;
                kanjiGhostGuide?.HideGuide();
                if (enemy != null)
                {
                    enemy.IsAttackTimerPaused = false;
                }

                PlayerPrefs.SetInt(TutorialDonePrefsKey, 1);
                PlayerPrefs.Save();
            }
        }

        private void HandleSpellFailed(RecognitionResult result)
        {
            if (IsTutorialActive)
            {
                return;
            }

            if (combatController != null && combatController.State != CombatState.Active)
            {
                return;
            }

            if (kanjiGhostGuide != null && kanjiGhostGuide.IsVisible)
            {
                return;
            }

            _consecutiveFailCount++;
            if (_consecutiveFailCount >= consecutiveFailsForHint)
            {
                _consecutiveFailCount = 0;
                kanjiGhostGuide?.ShowTemporaryHint(failHintMessage, failHintDuration);
            }
        }

        private void HandleCombatEnded(CombatState finalState)
        {
            ResetRuntimeState();
        }

        private void ResetRuntimeState()
        {
            _step = TutorialStep.Inactive;
            _pendingShowAttackGuide = false;
            _consecutiveFailCount = 0;

            if (enemy != null)
            {
                enemy.IsAttackTimerPaused = false;
            }
        }

        private bool ShouldRunFirstCombatTutorial()
        {
            if (!enableFirstCombatTutorial || TutorialController.IsAnyTutorialActive || TutorialController.IsTutorialCompleted)
            {
                return false;
            }

#if UNITY_EDITOR
            if (forceReplayInEditor && !_hasTriggeredThisSession)
            {
                return true;
            }
#endif

            return PlayerPrefs.GetInt(TutorialDonePrefsKey, 0) == 0;
        }

        private void ResolveTutorialSpells()
        {
            if (drawingPad == null || drawingPad.activeSpells == null)
            {
                return;
            }

            for (int i = 0; i < drawingPad.activeSpells.Count; i++)
            {
                SpellData spell = drawingPad.activeSpells[i];
                if (spell == null)
                {
                    continue;
                }

                if (kesikSpell == null && spell.spellId == "kesik")
                {
                    kesikSpell = spell;
                }
                else if (toprakSpell == null && spell.spellId == "toprak")
                {
                    toprakSpell = spell;
                }
            }
        }

        private static bool IsMatchingSpell(SpellData castSpell, SpellData expectedSpell, string fallbackId)
        {
            if (castSpell == null)
            {
                return false;
            }

            if (expectedSpell != null && castSpell == expectedSpell)
            {
                return true;
            }

            return !string.IsNullOrEmpty(fallbackId) && castSpell.spellId == fallbackId;
        }
    }
}
