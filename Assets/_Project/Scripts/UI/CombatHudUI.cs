using System;
using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using Game.Core;
using Game.Relics;
using Game.Run;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Displays player HP/shield, enemy identity/armor/enrage/HP/attack progress,
    /// quick test enemy switching, and the Victory/Defeat result panel.
    /// </summary>
    public class CombatHudUI : MonoBehaviour
    {
        [Header("Combat References")]
        [SerializeField] private CombatController combatController;
        [SerializeField] private EnemyCombatUnit enemy;

        [Header("Player HUD")]
        [SerializeField] private Image playerHpFill;
        [SerializeField] private Text playerHpText;
        [SerializeField] private Image shieldBadgeBackground;
        [SerializeField] private Image shieldInnerFill;
        [SerializeField] private Text shieldCountText;
        [SerializeField] private Color shieldInactiveColor = new Color(0.173f, 0.145f, 0.133f, 1f); // #2C2522
        [SerializeField] private Color shieldActiveColor = new Color(0.227f, 0.431f, 0.596f, 1f);   // #3A6E98
        [SerializeField] private Color shieldTextInactiveColor = new Color(0.722f, 0.682f, 0.604f, 1f); // #B8AE9A
        [SerializeField] private Color shieldTextActiveColor = new Color(0.957f, 0.925f, 0.847f, 1f);   // #F4ECD8

        [Header("Enemy HUD")]
        [SerializeField] private Text enemyInfoText;
        [SerializeField] private Color enemyInfoNormalColor = new Color(0.16f, 0.13f, 0.10f, 1f);
        [SerializeField] private Color enemyInfoEnragedColor = new Color(0.68f, 0.08f, 0.12f, 1f);
        [SerializeField] private Image enemyHpFill;
        [SerializeField] private Text enemyHpText;
        [SerializeField] private Image enemyAttackFill;
        [SerializeField] private Text enemyIntentText;

        [Header("Flow Combo Badge")]
        [SerializeField] private GameObject flowComboBadgeRoot;
        [SerializeField] private Image flowComboBadgeImage;
        [SerializeField] private Text flowComboBadgeText;
        [SerializeField] private Sprite comboDarkFrameSprite;    // UIFrame_2
        [SerializeField] private Sprite comboCrimsonFrameSprite; // UIFrame_5

        [Header("Test Controls")]
        [SerializeField] private Button nextEnemyButton;

        [Header("Result Panel")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private RectTransform resultCardRect;
        [SerializeField] private Text resultTitleText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Text restartButtonLabel;
        [SerializeField] private Button mainMenuReturnButton;
        [SerializeField] private GameObject runStatsBox;
        [SerializeField] private Text runStatsText;
        [SerializeField] private Transform runStatsRelicsRow;
        [SerializeField] private Color victoryTextColor = new Color(0.15f, 0.48f, 0.19f, 1f);
        [SerializeField] private Color defeatTextColor = new Color(0.68f, 0.14f, 0.14f, 1f);

        private Action _customResultAction;
        private Action _customMainMenuAction;
        private float _comboPunchTimer;
        private const float ComboPunchDuration = 0.22f;
        private GameObject _phaseTwoThresholdNotch;
        private bool _isDarkBackdrop;

        private void Awake()
        {
            if (combatController == null)
            {
                combatController = FindFirstObjectByType<CombatController>();
            }

            if (enemy == null && combatController != null)
            {
                enemy = combatController.Enemy;
            }

            if (enemy == null)
            {
                enemy = FindFirstObjectByType<EnemyCombatUnit>();
            }

            if (restartButtonLabel == null && restartButton != null)
            {
                restartButtonLabel = restartButton.GetComponentInChildren<Text>(true);
            }

            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }

            if (flowComboBadgeRoot != null)
            {
                flowComboBadgeRoot.SetActive(false);
            }

            RefreshTestControlsVisibility();
        }

        private void Update()
        {
            if (_comboPunchTimer > 0f && flowComboBadgeRoot != null)
            {
                _comboPunchTimer -= Time.unscaledDeltaTime;
                RectTransform rt = flowComboBadgeRoot.transform as RectTransform;
                if (rt != null)
                {
                    if (_comboPunchTimer <= 0f)
                    {
                        _comboPunchTimer = 0f;
                        rt.localScale = Vector3.one;
                    }
                    else
                    {
                        float p = 1f - Mathf.Clamp01(_comboPunchTimer / ComboPunchDuration);
                        float scale = 1f + 0.24f * Mathf.Sin(p * Mathf.PI);
                        rt.localScale = new Vector3(scale, scale, 1f);
                    }
                }
            }
        }

        private void OnEnable()
        {
            if (combatController != null)
            {
                combatController.OnPlayerHealthChanged += HandlePlayerHealthChanged;
                combatController.OnShieldChanged += HandleShieldChanged;
                combatController.OnShieldDetailedChanged += HandleShieldDetailedChanged;
                combatController.OnComboChanged += HandleComboChanged;
                combatController.OnCombatEnded += HandleCombatEnded;
                combatController.OnCombatRestarted += HandleCombatRestarted;
            }

            if (enemy != null)
            {
                enemy.OnEnemyInitialized += HandleEnemyInitialized;
                enemy.OnHealthChanged += HandleEnemyHealthChanged;
                enemy.OnShieldChanged += HandleEnemyShieldChanged;
                enemy.OnAttackProgressChanged += HandleEnemyAttackProgressChanged;
                enemy.OnEnrageStateChanged += HandleEnemyEnrageChanged;
                enemy.OnSecondPhaseEntered += HandleEnemySecondPhaseEntered;
                enemy.OnIntentChanged += RefreshEnemyIntentLabel;
            }

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(HandleRestartClicked);
            }

            if (mainMenuReturnButton != null)
            {
                mainMenuReturnButton.onClick.AddListener(HandleMainMenuReturnClicked);
            }

            if (nextEnemyButton != null)
            {
                nextEnemyButton.onClick.AddListener(HandleNextEnemyClicked);
            }
        }

        private void OnDisable()
        {
            if (combatController != null)
            {
                combatController.OnPlayerHealthChanged -= HandlePlayerHealthChanged;
                combatController.OnShieldChanged -= HandleShieldChanged;
                combatController.OnShieldDetailedChanged -= HandleShieldDetailedChanged;
                combatController.OnComboChanged -= HandleComboChanged;
                combatController.OnCombatEnded -= HandleCombatEnded;
                combatController.OnCombatRestarted -= HandleCombatRestarted;
            }

            if (enemy != null)
            {
                enemy.OnEnemyInitialized -= HandleEnemyInitialized;
                enemy.OnHealthChanged -= HandleEnemyHealthChanged;
                enemy.OnShieldChanged -= HandleEnemyShieldChanged;
                enemy.OnAttackProgressChanged -= HandleEnemyAttackProgressChanged;
                enemy.OnEnrageStateChanged -= HandleEnemyEnrageChanged;
                enemy.OnSecondPhaseEntered -= HandleEnemySecondPhaseEntered;
                enemy.OnIntentChanged -= RefreshEnemyIntentLabel;
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(HandleRestartClicked);
            }

            if (mainMenuReturnButton != null)
            {
                mainMenuReturnButton.onClick.RemoveListener(HandleMainMenuReturnClicked);
            }

            if (nextEnemyButton != null)
            {
                nextEnemyButton.onClick.RemoveListener(HandleNextEnemyClicked);
            }
        }

        private void Start()
        {
            RefreshTestControlsVisibility();

            if (combatController != null)
            {
                HandlePlayerHealthChanged(combatController.CurrentPlayerHp, combatController.MaxPlayerHp);
                HandleShieldDetailedChanged(combatController.ShieldCharges, combatController.BonusShieldPoints);
                HandleComboChanged(combatController.CurrentCombo, CombatController.GetComboBonusMultiplier(combatController.CurrentCombo));
            }

            if (enemy != null)
            {
                RefreshEnemyInfoLabel();
                HandleEnemyHealthChanged(enemy.CurrentHp, enemy.MaxHp);
                HandleEnemyAttackProgressChanged(enemy.AttackProgress);
                RefreshEnemyIntentLabel();
            }
        }

        /// <summary>
        /// Hides standalone test controls (Next Enemy button) when running inside RunManager.
        /// </summary>
        public void RefreshTestControlsVisibility()
        {
            if (nextEnemyButton != null && combatController != null)
            {
                nextEnemyButton.gameObject.SetActive(!combatController.IsManagedByRun);
            }
        }

        /// <summary>
        /// Displays a custom result overlay (used by RunManager for Map Return / Run Victory / Run Defeat).
        /// </summary>
        public void ShowCustomResultOverlay(string title, bool isPositive, string buttonText, Action onAction)
        {
            _customResultAction = onAction;
            _customMainMenuAction = null;

            ApplyResultCardMode(showRunSummary: false);

            if (resultPanel != null)
            {
                resultPanel.SetActive(true);
            }

            if (resultTitleText != null)
            {
                resultTitleText.text = title;
                resultTitleText.color = isPositive ? victoryTextColor : defeatTextColor;
            }

            if (restartButtonLabel != null && !string.IsNullOrEmpty(buttonText))
            {
                restartButtonLabel.text = buttonText;
            }
        }

        /// <summary>
        /// Displays the full Run End Victory / Defeat overlay with the Sumi-e Run Summary scorecard,
        /// collected Relic 36x36 icons, Replay button, and Main Menu button.
        /// </summary>
        public void ShowRunEndSummaryOverlay(
            string title,
            bool isVictory,
            RunSummaryData summary,
            IReadOnlyList<RelicData> ownedRelics,
            string replayButtonText,
            Action onReplay,
            Action onMainMenu)
        {
            _customResultAction = onReplay;
            _customMainMenuAction = onMainMenu;

            ApplyResultCardMode(showRunSummary: true);

            if (resultPanel != null)
            {
                resultPanel.SetActive(true);
            }

            if (resultTitleText != null)
            {
                resultTitleText.text = title;
                resultTitleText.color = isVictory ? victoryTextColor : defeatTextColor;
            }

            if (restartButtonLabel != null && !string.IsNullOrEmpty(replayButtonText))
            {
                restartButtonLabel.text = replayButtonText;
            }

            if (runStatsText != null)
            {
                string durationStr = RunStatsTracker.FormatDuration(summary.DurationSeconds);
                string newComboTag = summary.IsNewBestCombo ? LocalizationManager.Get("stats_new_record") : string.Empty;
                string newFloorTag = summary.IsNewBestFloor ? LocalizationManager.Get("stats_new_tag") : string.Empty;
                string difficultyLine = summary.AscensionLevel > 0
                    ? LocalizationManager.Format("stats_difficulty", RunStatsTracker.GetAscensionName(summary.AscensionLevel))
                    : string.Empty;
                string bonusLine = summary.AttackDamageBonus > 0
                    ? LocalizationManager.Format("stats_sharpen", summary.AttackDamageBonus)
                    : string.Empty;
                string unlockLine = summary.NewlyUnlockedAscension > 0
                    ? LocalizationManager.Format("stats_new_curse", RunStatsTracker.GetAscensionRoman(summary.NewlyUnlockedAscension))
                    : string.Empty;

                runStatsText.supportRichText = true;
                runStatsText.text =
                    difficultyLine +
                    LocalizationManager.Format("stats_time", durationStr) + "\n" +
                    LocalizationManager.Format("stats_casts", summary.TotalSpellsCast, summary.PerfectDrawCount) + "\n" +
                    LocalizationManager.Format("stats_accuracy", summary.AverageAccuracyPercent) + "\n" +
                    LocalizationManager.Format("stats_max_flow", summary.MaxFlowCombo, newComboTag) + "\n" +
                    LocalizationManager.Format("stats_progress", summary.EnemiesDefeated, summary.ReachedFloor, newFloorTag) +
                    bonusLine +
                    unlockLine;
            }

            PopulateSummaryRelicIcons(ownedRelics);
        }

        public void HideResultOverlay()
        {
            _customResultAction = null;
            _customMainMenuAction = null;
            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }
        }

        private void ApplyResultCardMode(bool showRunSummary)
        {
            if (runStatsBox != null) runStatsBox.SetActive(showRunSummary);
            if (mainMenuReturnButton != null) mainMenuReturnButton.gameObject.SetActive(showRunSummary);

            if (resultCardRect != null)
            {
                if (showRunSummary)
                {
                    resultCardRect.anchorMin = new Vector2(0.06f, 0.14f);
                    resultCardRect.anchorMax = new Vector2(0.94f, 0.86f);
                }
                else
                {
                    resultCardRect.anchorMin = new Vector2(0.14f, 0.38f);
                    resultCardRect.anchorMax = new Vector2(0.86f, 0.62f);
                }
                resultCardRect.offsetMin = Vector2.zero;
                resultCardRect.offsetMax = Vector2.zero;
            }

            if (resultTitleText != null)
            {
                RectTransform tRt = resultTitleText.rectTransform;
                if (showRunSummary)
                {
                    tRt.anchorMin = new Vector2(0.08f, 0.855f);
                    tRt.anchorMax = new Vector2(0.92f, 0.945f);
                }
                else
                {
                    tRt.anchorMin = new Vector2(0.08f, 0.480f);
                    tRt.anchorMax = new Vector2(0.92f, 0.880f);
                }
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
            }

            if (restartButton != null)
            {
                RectTransform rRt = restartButton.GetComponent<RectTransform>();
                if (showRunSummary)
                {
                    rRt.anchorMin = new Vector2(0.52f, 0.06f);
                    rRt.anchorMax = new Vector2(0.93f, 0.175f);
                }
                else
                {
                    rRt.anchorMin = new Vector2(0.18f, 0.14f);
                    rRt.anchorMax = new Vector2(0.82f, 0.42f);
                }
                rRt.offsetMin = Vector2.zero;
                rRt.offsetMax = Vector2.zero;
            }
        }

        private void PopulateSummaryRelicIcons(IReadOnlyList<RelicData> ownedRelics)
        {
            if (runStatsRelicsRow == null)
            {
                return;
            }

            for (int i = runStatsRelicsRow.childCount - 1; i >= 0; i--)
            {
                Destroy(runStatsRelicsRow.GetChild(i).gameObject);
            }

            bool hasRelics = ownedRelics != null && ownedRelics.Count > 0;
            runStatsRelicsRow.gameObject.SetActive(hasRelics);
            if (!hasRelics)
            {
                return;
            }

            for (int i = 0; i < ownedRelics.Count; i++)
            {
                RelicData relic = ownedRelics[i];
                if (relic == null || relic.icon == null)
                {
                    continue;
                }

                GameObject iconGo = new GameObject($"SummaryRelic_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
                iconGo.transform.SetParent(runStatsRelicsRow, false);

                LayoutElement le = iconGo.GetComponent<LayoutElement>();
                le.minWidth = 36f;
                le.minHeight = 36f;
                le.preferredWidth = 36f;
                le.preferredHeight = 36f;

                RectTransform rt = iconGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(36f, 36f);

                Image img = iconGo.GetComponent<Image>();
                img.sprite = relic.icon;
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = Color.white;
            }
        }

        private void HandleEnemyInitialized(EnemyData data)
        {
            RefreshEnemyInfoLabel();
            RefreshEnemyIntentLabel();
            RefreshBossPhaseThresholdNotch(data, isPhaseTwoActive: false);
        }

        private void HandleEnemyEnrageChanged(bool enraged)
        {
            RefreshEnemyInfoLabel();
        }

        private void HandleEnemySecondPhaseEntered(string announcement)
        {
            RefreshEnemyInfoLabel();
            RefreshEnemyIntentLabel();
            RefreshBossPhaseThresholdNotch(enemy != null ? enemy.CurrentData : null, isPhaseTwoActive: true);
        }

        private void RefreshBossPhaseThresholdNotch(EnemyData data, bool isPhaseTwoActive)
        {
            bool showNotch = data != null && data.hasSecondPhase && enemyHpFill != null && enemyHpFill.transform.parent != null;
            if (!showNotch)
            {
                if (_phaseTwoThresholdNotch != null) _phaseTwoThresholdNotch.SetActive(false);
                return;
            }

            if (_phaseTwoThresholdNotch == null)
            {
                _phaseTwoThresholdNotch = new GameObject("BossPhaseTwoNotch", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _phaseTwoThresholdNotch.transform.SetParent(enemyHpFill.transform.parent, false);
                RectTransform rt = _phaseTwoThresholdNotch.GetComponent<RectTransform>();
                float threshold = Mathf.Clamp(data.secondPhaseHpThreshold, 0.1f, 0.9f);
                rt.anchorMin = new Vector2(threshold, 0.14f);
                rt.anchorMax = new Vector2(threshold, 0.86f);
                rt.sizeDelta = new Vector2(5f, 0f);
                rt.anchoredPosition = Vector2.zero;
                Image img = _phaseTwoThresholdNotch.GetComponent<Image>();
                img.raycastTarget = false;
            }

            _phaseTwoThresholdNotch.SetActive(true);
            Image notchImg = _phaseTwoThresholdNotch.GetComponent<Image>();
            if (notchImg != null)
            {
                notchImg.color = isPhaseTwoActive
                    ? new Color(0.831f, 0.639f, 0.349f, 0.45f) // subdued gold once crossed
                    : new Color(0.937f, 0.902f, 0.835f, 0.92f); // crisp parchment tick before 50%
            }

            // Place above HP Fill but behind HP text
            if (enemyHpText != null && enemyHpText.transform.parent == enemyHpFill.transform.parent)
            {
                _phaseTwoThresholdNotch.transform.SetSiblingIndex(Mathf.Max(0, enemyHpText.transform.GetSiblingIndex()));
            }
        }

        private void HandleEnemyShieldChanged(int shieldAmount)
        {
            if (enemy != null)
            {
                HandleEnemyHealthChanged(enemy.CurrentHp, enemy.MaxHp);
            }
        }

        private void RefreshEnemyIntentLabel()
        {
            if (enemyIntentText == null)
            {
                if (enemyAttackFill != null && enemyAttackFill.transform.parent != null)
                {
                    Transform valTr = enemyAttackFill.transform.parent.Find("ValueText");
                    if (valTr != null) enemyIntentText = valTr.GetComponent<Text>();
                }
            }

            if (enemyIntentText == null || enemy == null)
            {
                return;
            }

            if (enemy.IsNextActionRitual)
            {
                enemyIntentText.text = LocalizationManager.Get("hud_intent_ritual");
            }
            else if (enemy.IsNextActionIronShield)
            {
                enemyIntentText.text = LocalizationManager.Format("hud_intent_iron_shield", enemy.CurrentEffectiveIronShieldAmount);
            }
            else if (enemy.IsNextActionHeavyStrike)
            {
                enemyIntentText.text = LocalizationManager.Format("hud_intent_heavy_strike", enemy.CurrentEffectiveAttackDamage);
            }
            else if (enemy.IsNextActionMultiHit)
            {
                enemyIntentText.text = LocalizationManager.Format("hud_intent_twin", enemy.CurrentMultiHitCount, enemy.CurrentEffectiveMultiHitDamage);
            }
            else if (enemy.IsPhaseTwoActive)
            {
                enemyIntentText.text = LocalizationManager.Format("hud_intent_emperor", enemy.CurrentEffectiveAttackDamage);
            }
            else
            {
                enemyIntentText.text = LocalizationManager.Format("hud_intent_attack", enemy.CurrentEffectiveAttackDamage);
            }
        }

        public void SetDarkBackdropReadability(bool isDarkBackdrop)
        {
            _isDarkBackdrop = isDarkBackdrop;
            RefreshEnemyInfoLabel();
        }

        private void RefreshEnemyInfoLabel()
        {
            if (enemyInfoText == null || enemy == null)
            {
                return;
            }

            enemyInfoText.supportRichText = true;
            string eliteColor = _isDarkBackdrop ? "#F2A65A" : "#B3261E";
            string prefix = enemy.IsElite ? $"<color={eliteColor}>{LocalizationManager.Get("hud_elite")}</color> " : string.Empty;
            string label = prefix + LocalizationManager.GetEnemyName(enemy.CurrentData);
            if (enemy.FlatArmor > 0)
            {
                label += " " + LocalizationManager.Format("hud_armor", enemy.FlatArmor);
            }

            if (enemy.IsPhaseTwoActive)
            {
                label += " " + LocalizationManager.Get("hud_phase2");
            }
            else if (enemy.IsEnraged)
            {
                label += " " + LocalizationManager.Get("hud_enraged");
            }

            if (combatController != null && !combatController.IsPracticeMode && combatController.ActiveAscensionLevel > 0)
            {
                label += $" <color={eliteColor}>[{RunStatsTracker.GetAscensionShortTag(combatController.ActiveAscensionLevel)}]</color>";
            }

            enemyInfoText.text = label;
            if (_isDarkBackdrop)
            {
                enemyInfoText.color = (enemy.IsEnraged || enemy.IsPhaseTwoActive)
                    ? new Color(0.96f, 0.72f, 0.42f, 1f) // bright gold-crimson on dark castle sky
                    : new Color(0.937f, 0.902f, 0.835f, 1f); // #EFE6D5 parchment light
            }
            else
            {
                enemyInfoText.color = (enemy.IsEnraged || enemy.IsPhaseTwoActive) ? enemyInfoEnragedColor : enemyInfoNormalColor;
            }

            Outline infoOutline = enemyInfoText.GetComponent<Outline>();
            if (_isDarkBackdrop)
            {
                if (infoOutline == null) infoOutline = enemyInfoText.gameObject.AddComponent<Outline>();
                infoOutline.effectColor = new Color(0.094f, 0.078f, 0.110f, 0.95f); // #18141C deep ink contour
                infoOutline.effectDistance = new Vector2(2.2f, -2.2f);
                infoOutline.enabled = true;
            }
            else if (infoOutline != null)
            {
                infoOutline.enabled = false;
            }
        }

        private void HandlePlayerHealthChanged(int current, int max)
        {
            if (playerHpFill != null)
            {
                playerHpFill.fillAmount = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            }

            if (playerHpText != null)
            {
                playerHpText.text = $"HP {current}/{max}";
            }
        }

        private void HandleShieldChanged(int shieldCharges)
        {
            int bonus = combatController != null ? combatController.BonusShieldPoints : 0;
            HandleShieldDetailedChanged(shieldCharges, bonus);
        }

        private void HandleShieldDetailedChanged(int shieldCharges, int bonusShieldPoints)
        {
            bool active = shieldCharges > 0 || bonusShieldPoints > 0;

            if (shieldCountText != null)
            {
                if (shieldCharges > 0 && bonusShieldPoints > 0)
                {
                    shieldCountText.text = LocalizationManager.Format("hud_shield_both", shieldCharges, bonusShieldPoints);
                }
                else if (bonusShieldPoints > 0)
                {
                    shieldCountText.text = LocalizationManager.Format("hud_shield_plus", bonusShieldPoints);
                }
                else
                {
                    shieldCountText.text = LocalizationManager.Format("hud_shield", shieldCharges);
                }

                shieldCountText.color = active ? shieldTextActiveColor : shieldTextInactiveColor;
            }

            if (shieldInnerFill != null)
            {
                shieldInnerFill.color = active ? shieldActiveColor : shieldInactiveColor;
            }
            else if (shieldBadgeBackground != null)
            {
                shieldBadgeBackground.color = active ? shieldActiveColor : Color.white;
            }
        }

        private void HandleComboChanged(int combo, float bonusMultiplier)
        {
            if (flowComboBadgeRoot == null)
            {
                return;
            }

            int focusTier = combatController != null ? combatController.FocusTier : 0;
            bool showFocus = focusTier >= 2;
            if (!showFocus && combo < 2)
            {
                _comboPunchTimer = 0f;
                flowComboBadgeRoot.transform.localScale = Vector3.one;
                flowComboBadgeRoot.SetActive(false);
                return;
            }

            flowComboBadgeRoot.SetActive(true);
            _comboPunchTimer = ComboPunchDuration;

            int bonusPct = Mathf.RoundToInt(bonusMultiplier * 100f);
            if (flowComboBadgeText != null)
            {
                if (showFocus)
                {
                    flowComboBadgeText.text = LocalizationManager.Format("hud_focus_badge", focusTier, bonusPct);
                }
                else
                {
                    flowComboBadgeText.text = bonusPct > 0
                        ? LocalizationManager.Format("hud_flow_badge_pct", combo, bonusPct)
                        : LocalizationManager.Format("hud_flow_badge", combo);
                }

                if (focusTier >= 3 || combo >= 8)
                {
                    flowComboBadgeText.color = new Color(0.957f, 0.875f, 0.620f, 1f); // warm crimson-gold on crimson seal
                }
                else if (focusTier >= 2 || combo >= 3)
                {
                    flowComboBadgeText.color = new Color(0.831f, 0.639f, 0.349f, 1f); // #D4A359 gold
                }
                else
                {
                    flowComboBadgeText.color = new Color(0.937f, 0.902f, 0.835f, 1f); // #EFE6D5 parchment
                }
            }

            if (flowComboBadgeImage != null)
            {
                Sprite targetFrame = (focusTier >= 3 || combo >= 8) && comboCrimsonFrameSprite != null
                    ? comboCrimsonFrameSprite
                    : comboDarkFrameSprite;
                if (targetFrame != null)
                {
                    SumiUiStyle.ApplySlicedFrame(flowComboBadgeImage, targetFrame, Color.white);
                }
            }
        }

        private void HandleEnemyHealthChanged(int current, int max)
        {
            if (enemyHpFill != null)
            {
                enemyHpFill.fillAmount = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            }

            if (enemyHpText != null)
            {
                enemyHpText.supportRichText = true;
                int shield = enemy != null ? enemy.CurrentShield : 0;
                enemyHpText.text = shield > 0
                    ? $"{current} / {max}  <color=#D4A359>{LocalizationManager.Format("hud_enemy_shield", shield)}</color>"
                    : $"{current} / {max}";
            }
        }

        private void HandleEnemyAttackProgressChanged(float normalizedProgress)
        {
            if (enemyAttackFill != null)
            {
                enemyAttackFill.fillAmount = Mathf.Clamp01(normalizedProgress);
            }
        }

        private void HandleCombatEnded(CombatState finalState)
        {
            // When managed by RunManager, RunManager controls the result overlay title and action button.
            if (combatController != null && combatController.IsManagedByRun)
            {
                return;
            }

            _customResultAction = null;

            if (resultPanel != null)
            {
                resultPanel.SetActive(true);
            }

            if (resultTitleText != null)
            {
                bool isVictory = finalState == CombatState.Victory;
                resultTitleText.text = isVictory ? "VICTORY" : "DEFEAT";
                resultTitleText.color = isVictory ? victoryTextColor : defeatTextColor;
            }

            if (restartButtonLabel != null)
            {
                restartButtonLabel.text = "Yeniden Başla";
            }
        }

        private void HandleCombatRestarted()
        {
            _customResultAction = null;
            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }

            RefreshEnemyInfoLabel();
        }

        private void HandleRestartClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();

            if (_customResultAction != null)
            {
                Action action = _customResultAction;
                _customResultAction = null;
                _customMainMenuAction = null;
                action.Invoke();
                return;
            }

            combatController?.RestartCombat();
        }

        private void HandleMainMenuReturnClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            Action action = _customMainMenuAction;
            _customResultAction = null;
            _customMainMenuAction = null;
            HideResultOverlay();
            action?.Invoke();
        }

        private void HandleNextEnemyClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            combatController?.NextTestEnemy();
        }
    }
}
