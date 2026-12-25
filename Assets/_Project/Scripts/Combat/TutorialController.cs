using System;
using System.Collections;
using System.Collections.Generic;
using Game.Audio;
using Game.Core;
using Game.Feedback;
using Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Combat
{
    /// <summary>
    /// Full first-launch interactive Tutorial Battle against Mürekkep Gölgesi (60 HP):
    /// Step 1: Attack with Kesik (一) + finger guide
    /// Step 2: Enemy charges to ~85% and freezes -> Defend with Toprak (土) + 3-stroke finger guide -> block hit
    /// Step 3: Free finish with low-HP safety net -> Celebration card -> Main Menu.
    /// Zero side effects when IsTutorialActive == false (Normal Run / Dojo untouched).
    /// </summary>
    public class TutorialController : MonoBehaviour
    {
        public const string TutorialCompletedKey = "IntoBoku_TutorialCompleted";

        private enum Step
        {
            Inactive,
            Step1_AttackKesik,
            Step2_WaitEnemyCharge,
            Step2_DefendToprak,
            Step2_WaitBlockImpact,
            Step3_FreeFinish,
            Completed
        }

        [Header("Core References")]
        [SerializeField] private CombatController combatController;
        [SerializeField] private EnemyCombatUnit enemy;
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private SpellDockUI spellDockUI;
        [SerializeField] private KanjiGhostGuide kanjiGhostGuide;
        [SerializeField] private TutorialFingerGuide fingerGuide;
        [SerializeField] private Image enemyAttackBarFill;

        [Header("Tutorial UI Overlay")]
        [SerializeField] private GameObject tutorialHudRoot;
        [SerializeField] private Text bannerText;
        [SerializeField] private Button skipButton;
        [SerializeField] private GameObject completionCardRoot;
        [SerializeField] private Button continueToMenuButton;

        [Header("Tutorial Balance")]
        [SerializeField] private int tutorialEnemyHp = 60;
        [SerializeField, Range(0.65f, 0.95f)] private float defendFreezeProgress = 0.85f;
        [SerializeField] private int safetyMinPlayerHp = 15;

        public static bool IsTutorialCompleted => PlayerPrefs.GetInt(TutorialCompletedKey, 0) == 1;
        public static bool IsAnyTutorialActive { get; private set; }
        public bool IsTutorialActive => _step != Step.Inactive;

        private Step _step = Step.Inactive;
        private Action _onTutorialFinished;
        private SpellData _kesikSpell;
        private SpellData _toprakSpell;
        private Color _origAttackFillColor = Color.white;
        private bool _origAttackColorCaptured;
        private Coroutine _stepDelayRoutine;

        private void Awake()
        {
            if (combatController == null) combatController = FindFirstObjectByType<CombatController>(FindObjectsInactive.Include);
            if (enemy == null) enemy = FindFirstObjectByType<EnemyCombatUnit>(FindObjectsInactive.Include);
            if (drawingPad == null) drawingPad = FindFirstObjectByType<DrawingPad>(FindObjectsInactive.Include);
            if (spellDockUI == null) spellDockUI = FindFirstObjectByType<SpellDockUI>(FindObjectsInactive.Include);
            if (kanjiGhostGuide == null) kanjiGhostGuide = FindFirstObjectByType<KanjiGhostGuide>(FindObjectsInactive.Include);
            if (fingerGuide == null) fingerGuide = FindFirstObjectByType<TutorialFingerGuide>(FindObjectsInactive.Include);

            if (tutorialHudRoot != null) tutorialHudRoot.SetActive(false);
            if (completionCardRoot != null) completionCardRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (skipButton != null) skipButton.onClick.AddListener(HandleSkipClicked);
            if (continueToMenuButton != null) continueToMenuButton.onClick.AddListener(HandleContinueToMenuClicked);
        }

        private void OnDisable()
        {
            if (skipButton != null) skipButton.onClick.RemoveListener(HandleSkipClicked);
            if (continueToMenuButton != null) continueToMenuButton.onClick.RemoveListener(HandleContinueToMenuClicked);
            CleanupSilent();
        }

        private void OnDestroy()
        {
            CleanupSilent();
        }

        public void StartTutorial(EnemyData tutorialEnemyData, List<SpellData> starterSpells, Action onFinished)
        {
            CleanupSilent();

            _onTutorialFinished = onFinished;
            _step = Step.Step1_AttackKesik;
            IsAnyTutorialActive = true;

            ResolveTutorialSpells(starterSpells);

            if (enemyAttackBarFill != null && !_origAttackColorCaptured)
            {
                _origAttackFillColor = enemyAttackBarFill.color;
                _origAttackColorCaptured = true;
            }

            // Prepare combat controller in isolated practice-safe mode so RunStats/Relics/Koban are untouched
            if (combatController != null)
            {
                combatController.SetPracticeMode(true);
                combatController.SetActiveAscensionLevel(0);
                combatController.SetRunAttackDamageBonus(0);
                combatController.SetMaxPlayerHp(100);
                combatController.StartEncounter(tutorialEnemyData, 100, isElite: false);
            }

            // Override Mürekkep Gölgesi HP cleanly to 60 without mutating EnemyData asset
            if (enemy != null && tutorialEnemyData != null)
            {
                float hpScale = tutorialEnemyData.maxHp > 0 ? (float)tutorialEnemyHp / tutorialEnemyData.maxHp : 1f;
                enemy.Initialize(tutorialEnemyData, isElite: false, hpMultiplier: hpScale, damageMultiplier: 0.70f);
                enemy.SetCombatActive(true);
                enemy.IsAttackTimerPaused = true;
            }

            if (drawingPad != null)
            {
                drawingPad.SetActiveSpells(starterSpells);
                drawingPad.enabled = true;
            }

            if (spellDockUI != null)
            {
                spellDockUI.BindSpells();
                spellDockUI.RefreshAllSlots();
            }

            SubscribeCombatEvents();

            if (tutorialHudRoot != null)
            {
                tutorialHudRoot.SetActive(true);
                tutorialHudRoot.transform.SetAsLastSibling();
            }
            if (completionCardRoot != null) completionCardRoot.SetActive(false);

            RefreshStaticTutorialLabels();
            EnterStep1Attack();
        }

        private void RefreshStaticTutorialLabels()
        {
            if (skipButton != null)
            {
                Text lbl = skipButton.GetComponentInChildren<Text>(true);
                if (lbl != null) lbl.text = LocalizationManager.Get("tut_skip");
            }
            if (completionCardRoot != null)
            {
                Transform tTr = completionCardRoot.transform.Find("CompleteCard/TitleText");
                if (tTr != null) { Text t = tTr.GetComponent<Text>(); if (t != null) t.text = LocalizationManager.Get("tut_complete_title"); }
                Transform sTr = completionCardRoot.transform.Find("CompleteCard/SubtitleText");
                if (sTr != null) { Text s = sTr.GetComponent<Text>(); if (s != null) s.text = LocalizationManager.Get("tut_complete_sub"); }
            }
            if (continueToMenuButton != null)
            {
                Text lbl = continueToMenuButton.GetComponentInChildren<Text>(true);
                if (lbl != null) lbl.text = LocalizationManager.Get("tut_continue");
            }
        }

        public void ForceCancelSilent()
        {
            _onTutorialFinished = null;
            CleanupSilent();
        }

        private void Update()
        {
            if (_step == Step.Step2_WaitEnemyCharge)
            {
                if (enemy == null || enemy.IsDead)
                {
                    EnterStep3FreeFinish();
                    return;
                }

                if (enemy.AttackProgress >= defendFreezeProgress)
                {
                    EnterStep2Defend();
                }
            }
            else if (_step == Step.Step2_DefendToprak && enemyAttackBarFill != null)
            {
                // Pulse attack bar crimson/gold while frozen at 85% to draw attention
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
                enemyAttackBarFill.color = Color.Lerp(
                    new Color(0.702f, 0.149f, 0.118f, 1f),
                    new Color(0.831f, 0.639f, 0.349f, 1f),
                    wave);
            }
        }

        private void EnterStep1Attack()
        {
            _step = Step.Step1_AttackKesik;
            if (enemy != null) enemy.IsAttackTimerPaused = true;
            SetBanner(LocalizationManager.Get("tut_step1"));
            if (fingerGuide != null) fingerGuide.PlayKesik();
            if (kanjiGhostGuide != null) kanjiGhostGuide.ShowGuide(_kesikSpell, string.Empty, lockUntilCleared: true);
        }

        private void EnterStep2Charge()
        {
            _step = Step.Step2_WaitEnemyCharge;
            if (fingerGuide != null) fingerGuide.Hide();
            if (kanjiGhostGuide != null) kanjiGhostGuide.HideGuide();
            if (enemy != null) enemy.IsAttackTimerPaused = false;
        }

        private void EnterStep2Defend()
        {
            _step = Step.Step2_DefendToprak;
            if (enemy != null) enemy.IsAttackTimerPaused = true;
            SetBanner(LocalizationManager.Get("tut_step2"));
            if (fingerGuide != null) fingerGuide.PlayToprak();
            if (kanjiGhostGuide != null) kanjiGhostGuide.ShowGuide(_toprakSpell, string.Empty, lockUntilCleared: true);
        }

        private void EnterStep3FreeFinish()
        {
            _step = Step.Step3_FreeFinish;
            RestoreAttackBarColor();
            if (fingerGuide != null) fingerGuide.Hide();
            if (kanjiGhostGuide != null) kanjiGhostGuide.HideGuide();
            if (enemy != null) enemy.IsAttackTimerPaused = false;
            SetBanner(LocalizationManager.Get("tut_step3"));
        }

        private void HandleSpellCast(SpellData spell)
        {
            if (spell == null) return;

            if (_step == Step.Step1_AttackKesik && IsSpell(spell, _kesikSpell, "kesik"))
            {
                SetBanner(LocalizationManager.Get("tut_great"));
                if (fingerGuide != null) fingerGuide.Hide();
                if (kanjiGhostGuide != null) kanjiGhostGuide.HideGuide();
                if (_stepDelayRoutine != null) StopCoroutine(_stepDelayRoutine);
                _stepDelayRoutine = StartCoroutine(DelayedTransition(0.65f, EnterStep2Charge));
                return;
            }

            if (_step == Step.Step2_DefendToprak && IsSpell(spell, _toprakSpell, "toprak"))
            {
                _step = Step.Step2_WaitBlockImpact;
                RestoreAttackBarColor();
                SetBanner(LocalizationManager.Get("tut_shield_ready"));
                if (fingerGuide != null) fingerGuide.Hide();
                if (kanjiGhostGuide != null) kanjiGhostGuide.HideGuide();
                if (enemy != null) enemy.IsAttackTimerPaused = false;
            }
        }

        private void HandlePlayerBlockedAttack()
        {
            if (_step == Step.Step2_WaitBlockImpact)
            {
                if (_stepDelayRoutine != null) StopCoroutine(_stepDelayRoutine);
                _stepDelayRoutine = StartCoroutine(DelayedTransition(0.55f, EnterStep3FreeFinish));
            }
        }

        private void HandlePlayerDamaged(int amount)
        {
            if (_step == Step.Step2_WaitBlockImpact)
            {
                EnterStep3FreeFinish();
                return;
            }

            // Safety net in Step 3 so player can never die during the tutorial
            if (_step == Step.Step3_FreeFinish && combatController != null && combatController.CurrentPlayerHp <= safetyMinPlayerHp)
            {
                combatController.RestorePlayerFullInPractice();
            }
        }

        private void HandlePracticeEnemyDefeated()
        {
            if (!IsTutorialActive || _step == Step.Completed) return;

            _step = Step.Completed;
            MarkCompleted();
            RestoreAttackBarColor();
            if (fingerGuide != null) fingerGuide.Hide();
            if (kanjiGhostGuide != null) kanjiGhostGuide.HideGuide();
            if (drawingPad != null)
            {
                drawingPad.CancelCurrentGesture();
                drawingPad.enabled = false;
            }

            AudioManager.Instance?.PlayVictory();
            HapticManager.Instance?.Medium();

            if (completionCardRoot != null)
            {
                completionCardRoot.SetActive(true);
                completionCardRoot.transform.SetAsLastSibling();
            }
            else
            {
                FinishAndReturnToMenu();
            }
        }

        private void HandleSkipClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            HapticManager.Instance?.Light();
            MarkCompleted();
            FinishAndReturnToMenu();
        }

        private void HandleContinueToMenuClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            HapticManager.Instance?.Light();
            MarkCompleted();
            FinishAndReturnToMenu();
        }

        private void FinishAndReturnToMenu()
        {
            Action cb = _onTutorialFinished;
            _onTutorialFinished = null;
            CleanupSilent();
            cb?.Invoke();
        }

        private void CleanupSilent()
        {
            if (_stepDelayRoutine != null)
            {
                StopCoroutine(_stepDelayRoutine);
                _stepDelayRoutine = null;
            }

            UnsubscribeCombatEvents();
            RestoreAttackBarColor();

            _step = Step.Inactive;
            IsAnyTutorialActive = false;

            if (enemy != null) enemy.IsAttackTimerPaused = false;
            if (fingerGuide != null) fingerGuide.Hide();
            if (kanjiGhostGuide != null) kanjiGhostGuide.HideGuide();

            if (tutorialHudRoot != null) tutorialHudRoot.SetActive(false);
            if (completionCardRoot != null) completionCardRoot.SetActive(false);

            if (combatController != null)
            {
                combatController.SetPracticeMode(false);
            }
        }

        private void SubscribeCombatEvents()
        {
            if (combatController == null) return;
            combatController.OnSpellCast += HandleSpellCast;
            combatController.OnPlayerBlockedAttack += HandlePlayerBlockedAttack;
            combatController.OnPlayerDamaged += HandlePlayerDamaged;
            combatController.OnPracticeEnemyDefeated += HandlePracticeEnemyDefeated;
        }

        private void UnsubscribeCombatEvents()
        {
            if (combatController == null) return;
            combatController.OnSpellCast -= HandleSpellCast;
            combatController.OnPlayerBlockedAttack -= HandlePlayerBlockedAttack;
            combatController.OnPlayerDamaged -= HandlePlayerDamaged;
            combatController.OnPracticeEnemyDefeated -= HandlePracticeEnemyDefeated;
        }

        private void ResolveTutorialSpells(List<SpellData> spells)
        {
            _kesikSpell = null;
            _toprakSpell = null;
            if (spells == null) return;

            for (int i = 0; i < spells.Count; i++)
            {
                SpellData sp = spells[i];
                if (sp == null) continue;
                if (sp.spellId == "kesik" || sp.spellType == SpellType.Attack)
                {
                    if (_kesikSpell == null || sp.spellId == "kesik") _kesikSpell = sp;
                }
                if (sp.spellId == "toprak" || sp.spellType == SpellType.Shield)
                {
                    if (_toprakSpell == null || sp.spellId == "toprak") _toprakSpell = sp;
                }
            }
        }

        private void SetBanner(string message)
        {
            if (bannerText != null) bannerText.text = message;
        }

        private void RestoreAttackBarColor()
        {
            if (enemyAttackBarFill != null && _origAttackColorCaptured)
            {
                enemyAttackBarFill.color = _origAttackFillColor;
            }
        }

        private IEnumerator DelayedTransition(float seconds, Action next)
        {
            yield return new WaitForSecondsRealtime(seconds);
            _stepDelayRoutine = null;
            if (IsTutorialActive)
            {
                next?.Invoke();
            }
        }

        private static bool IsSpell(SpellData cast, SpellData expected, string fallbackId)
        {
            if (cast == null) return false;
            if (expected != null && cast == expected) return true;
            return string.Equals(cast.spellId, fallbackId, StringComparison.OrdinalIgnoreCase);
        }

        private static void MarkCompleted()
        {
            PlayerPrefs.SetInt(TutorialCompletedKey, 1);
            PlayerPrefs.SetInt(CombatTutorialController.TutorialDonePrefsKey, 1);
            PlayerPrefs.Save();
        }
    }
}
