using System;
using System.Collections;
using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using Game.Core;
using Game.Recognition;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Full Dojo (Practice) mode with a Sumi-e Setup Panel (Enemy selection + Passive/Aggressive mode)
    /// and an endless practice arena that runs real combat damage, shield, heal, DoT, VFX, and Game Feel
    /// without triggering Run Victory/Defeat or CombatTutorialController.
    /// </summary>
    public class DojoPracticeController : MonoBehaviour
    {
        [Header("Setup Panel References")]
        [SerializeField] private GameObject dojoSetupPanelRoot;
        [SerializeField] private Transform enemyListContainer;
        [SerializeField] private Button passiveModeButton;
        [SerializeField] private Button aggressiveModeButton;
        [SerializeField] private Text modeDescriptionText;
        [SerializeField] private Button startDojoButton;
        [SerializeField] private Button setupBackButton;

        [Header("Setup Theme Assets")]
        [SerializeField] private Sprite cardFrameSprite;      // UIFrame_3 (unselected enemy)
        [SerializeField] private Sprite darkButtonSprite;     // UIFrame_2 (unselected mode)
        [SerializeField] private Sprite crimsonButtonSprite;  // UIFrame_5 (selected highlight)
        [SerializeField] private Font boldFont;
        [SerializeField] private Font regularFont;
        [SerializeField] private List<EnemyData> fallbackEnemies = new List<EnemyData>();

        [Header("Arena Dojo UI References")]
        [SerializeField] private GameObject dojoPanelRoot;
        [SerializeField] private Button backToMenuButton;
        [SerializeField] private Button changeSetupButton;
        [SerializeField] private Button guideToggleButton;
        [SerializeField] private Text guideToggleLabel;
        [SerializeField] private CanvasGroup feedbackGroup;
        [SerializeField] private Image feedbackKanjiIcon;
        [SerializeField] private Text feedbackText;

        [Header("Shared Scene Systems")]
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private SpellDockUI spellDockUI;
        [SerializeField] private KanjiGhostGuide kanjiGhostGuide;
        [SerializeField] private SpellVfxController spellVfxController;
        [SerializeField] private FloatingTextManager floatingTextManager;
        [SerializeField] private CombatController combatController;
        [SerializeField] private EnemyCombatUnit enemyUnit;
        [SerializeField] private CombatFeedbackController combatFeedbackController;
        [SerializeField] private CombatTutorialController combatTutorialController;

        [Header("Shared Scene Roots & HUD Bars")]
        [SerializeField] private GameObject battleBackground;
        [SerializeField] private GameObject drawingAreaCanvas;
        [SerializeField] private GameObject combatHudCanvas;
        [SerializeField] private GameObject combatWorldRoot;
        [SerializeField] private RectTransform playerHpBarRect;
        [SerializeField] private RectTransform shieldIndicatorRect;
        [SerializeField] private RectTransform enemyInfoTextRect;
        [SerializeField] private RectTransform enemyHpBarRect;
        [SerializeField] private GameObject enemyAttackBarGo;
        [SerializeField] private GameObject[] alwaysHiddenInDojo;

        [Header("Feedback Visuals")]
        [SerializeField] private Color matchFeedbackColor = new Color(0.094f, 0.078f, 0.110f, 1f);  // #18141C
        [SerializeField] private Color failFeedbackColor = new Color(0.478f, 0.231f, 0.180f, 1f);   // #7A3B2E
        [SerializeField] private Color systemFeedbackColor = new Color(0.659f, 0.157f, 0.157f, 1f); // #A82828
        [SerializeField] private float matchFeedbackDuration = 1.65f;
        [SerializeField] private float failFeedbackDuration = 1.15f;
        [SerializeField] private float enemyRespawnDelay = 0.60f;

        public bool IsDojoActive => _isArenaActive || (dojoSetupPanelRoot != null && dojoSetupPanelRoot.activeSelf);

        private readonly List<SpellData> _allSpells = new List<SpellData>();
        private readonly List<EnemyData> _enemies = new List<EnemyData>();
        private readonly List<Button> _enemyOptionButtons = new List<Button>();
        private readonly List<Image> _enemyOptionImages = new List<Image>();
        private readonly List<Text> _enemyOptionLabels = new List<Text>();

        private Action _onExitToMainMenu;
        private bool _isArenaActive;
        private bool _guideEnabled = true;
        private bool _isAggressiveMode;
        private int _selectedEnemyIndex;
        private SpellData _selectedSpell;
        private Coroutine _respawnRoutine;

        private float _feedbackTimer;
        private float _feedbackDuration;
        private bool _feedbackActive;

        private bool _hudAnchorsCaptured;
        private Vector2 _origPlayerHpMin, _origPlayerHpMax;
        private Vector2 _origShieldMin, _origShieldMax;
        private Vector2 _origEnemyInfoMin, _origEnemyInfoMax;
        private Vector2 _origEnemyHpMin, _origEnemyHpMax;

        private void Awake()
        {
            if (drawingPad == null) drawingPad = FindFirstObjectByType<DrawingPad>(FindObjectsInactive.Include);
            if (spellDockUI == null) spellDockUI = FindFirstObjectByType<SpellDockUI>(FindObjectsInactive.Include);
            if (kanjiGhostGuide == null) kanjiGhostGuide = FindFirstObjectByType<KanjiGhostGuide>(FindObjectsInactive.Include);
            if (spellVfxController == null) spellVfxController = FindFirstObjectByType<SpellVfxController>(FindObjectsInactive.Include);
            if (floatingTextManager == null) floatingTextManager = FindFirstObjectByType<FloatingTextManager>(FindObjectsInactive.Include);
            if (combatController == null) combatController = FindFirstObjectByType<CombatController>(FindObjectsInactive.Include);
            if (enemyUnit == null) enemyUnit = FindFirstObjectByType<EnemyCombatUnit>(FindObjectsInactive.Include);
            if (combatFeedbackController == null) combatFeedbackController = FindFirstObjectByType<CombatFeedbackController>(FindObjectsInactive.Include);
            if (combatTutorialController == null) combatTutorialController = FindFirstObjectByType<CombatTutorialController>(FindObjectsInactive.Include);

            CaptureOriginalHudAnchors();

            if (dojoSetupPanelRoot != null) dojoSetupPanelRoot.SetActive(false);
            if (dojoPanelRoot != null) dojoPanelRoot.SetActive(false);

            ClearFeedbackImmediate();
        }

        private void OnEnable()
        {
            if (passiveModeButton != null) passiveModeButton.onClick.AddListener(HandleSelectPassiveMode);
            if (aggressiveModeButton != null) aggressiveModeButton.onClick.AddListener(HandleSelectAggressiveMode);
            if (startDojoButton != null) startDojoButton.onClick.AddListener(HandleStartDojoClicked);
            if (setupBackButton != null) setupBackButton.onClick.AddListener(HandleBackToMenuClicked);

            if (backToMenuButton != null) backToMenuButton.onClick.AddListener(HandleBackToMenuClicked);
            if (changeSetupButton != null) changeSetupButton.onClick.AddListener(HandleChangeSetupClicked);
            if (guideToggleButton != null) guideToggleButton.onClick.AddListener(HandleGuideToggleClicked);
        }

        private void OnDisable()
        {
            if (passiveModeButton != null) passiveModeButton.onClick.RemoveListener(HandleSelectPassiveMode);
            if (aggressiveModeButton != null) aggressiveModeButton.onClick.RemoveListener(HandleSelectAggressiveMode);
            if (startDojoButton != null) startDojoButton.onClick.RemoveListener(HandleStartDojoClicked);
            if (setupBackButton != null) setupBackButton.onClick.RemoveListener(HandleBackToMenuClicked);

            if (backToMenuButton != null) backToMenuButton.onClick.RemoveListener(HandleBackToMenuClicked);
            if (changeSetupButton != null) changeSetupButton.onClick.RemoveListener(HandleChangeSetupClicked);
            if (guideToggleButton != null) guideToggleButton.onClick.RemoveListener(HandleGuideToggleClicked);
        }

        private void Update()
        {
            if (!_isArenaActive || !_feedbackActive)
            {
                return;
            }

            _feedbackTimer -= Time.unscaledDeltaTime;
            if (_feedbackTimer <= 0f)
            {
                ClearFeedbackImmediate();
                return;
            }

            if (feedbackGroup != null)
            {
                float progress = 1f - Mathf.Clamp01(_feedbackTimer / Mathf.Max(0.01f, _feedbackDuration));
                feedbackGroup.alpha = progress < 0.65f
                    ? 1f
                    : Mathf.Lerp(1f, 0f, (progress - 0.65f) / 0.35f);
            }
        }

        /// <summary>
        /// Opens the Dojo Setup Panel from Main Menu so the player can choose an enemy and Passive/Aggressive mode.
        /// </summary>
        public void OpenSetup(
            IReadOnlyList<SpellData> allSpells,
            IReadOnlyList<EnemyData> availableEnemies,
            Action onExitToMainMenu)
        {
            _onExitToMainMenu = onExitToMainMenu;

            _allSpells.Clear();
            if (allSpells != null)
            {
                for (int i = 0; i < allSpells.Count; i++)
                {
                    if (allSpells[i] != null) _allSpells.Add(allSpells[i]);
                }
            }

            _enemies.Clear();
            if (availableEnemies != null)
            {
                for (int i = 0; i < availableEnemies.Count; i++)
                {
                    if (availableEnemies[i] != null && !_enemies.Contains(availableEnemies[i]))
                    {
                        _enemies.Add(availableEnemies[i]);
                    }
                }
            }

            if (_enemies.Count == 0 && fallbackEnemies != null)
            {
                for (int i = 0; i < fallbackEnemies.Count; i++)
                {
                    if (fallbackEnemies[i] != null && !_enemies.Contains(fallbackEnemies[i]))
                    {
                        _enemies.Add(fallbackEnemies[i]);
                    }
                }
            }

            _selectedEnemyIndex = 0;
            _isAggressiveMode = false; // Default: Pasif (Hedef)

            CleanupArenaState(keepSetupOpen: true);
            BuildEnemySelectionButtons();
            RefreshSetupVisuals();

            if (dojoSetupPanelRoot != null)
            {
                dojoSetupPanelRoot.SetActive(true);
            }
            AudioManager.Instance?.PlayMusic(MusicTrack.MenuAndMap);
        }

        /// <summary>
        /// Silently closes both Setup and Arena without firing exit callbacks (used by RunManager resets).
        /// </summary>
        public void ForceCloseSilent()
        {
            _onExitToMainMenu = null;
            CleanupArenaState(keepSetupOpen: false);
            if (dojoSetupPanelRoot != null)
            {
                dojoSetupPanelRoot.SetActive(false);
            }
        }

        private void StartDojoArena()
        {
            if (dojoSetupPanelRoot != null)
            {
                dojoSetupPanelRoot.SetActive(false);
            }

            CaptureOriginalHudAnchors();

            _isArenaActive = true;
            _guideEnabled = true;
            _selectedSpell = null;

            // Keep CombatTutorialController completely off during Dojo.
            if (combatTutorialController != null) combatTutorialController.enabled = false;
            if (combatController != null)
            {
                combatController.enabled = true;
                combatController.SetPracticeMode(true);
            }

            if (combatFeedbackController != null) combatFeedbackController.enabled = true;

            if (combatWorldRoot != null) combatWorldRoot.SetActive(true);
            if (battleBackground != null) battleBackground.SetActive(true);
            if (drawingAreaCanvas != null) drawingAreaCanvas.SetActive(true);
            if (combatHudCanvas != null) combatHudCanvas.SetActive(true);
            if (dojoPanelRoot != null) dojoPanelRoot.SetActive(true);

            ApplyDojoHudLayout(_isAggressiveMode);
            UpdateGuideToggleVisual();
            ClearFeedbackImmediate();

            if (drawingPad != null)
            {
                drawingPad.SetActiveSpells(_allSpells);
                drawingPad.CancelCurrentGesture();
                drawingPad.enabled = true;
                drawingPad.OnSpellRecognized -= HandleDojoSpellRecognized;
                drawingPad.OnSpellFailed -= HandleDojoSpellFailed;
                drawingPad.OnSpellRecognized += HandleDojoSpellRecognized;
                drawingPad.OnSpellFailed += HandleDojoSpellFailed;
            }

            if (spellDockUI != null)
            {
                spellDockUI.SetSlotClickOverride(HandleDojoSlotSelected);
                spellDockUI.BindSpells();
                spellDockUI.RefreshAllSlots();
            }

            if (combatController != null)
            {
                combatController.OnPracticeEnemyDefeated -= HandlePracticeEnemyDefeated;
                combatController.OnPracticePlayerDepleted -= HandlePracticePlayerDepleted;
                combatController.OnPracticeEnemyDefeated += HandlePracticeEnemyDefeated;
                combatController.OnPracticePlayerDepleted += HandlePracticePlayerDepleted;

                EnemyData chosenEnemy = (_selectedEnemyIndex >= 0 && _selectedEnemyIndex < _enemies.Count)
                    ? _enemies[_selectedEnemyIndex]
                    : null;

                ArenaBackgroundController bgCtrl = FindFirstObjectByType<ArenaBackgroundController>(FindObjectsInactive.Include);
                bgCtrl?.ApplyZoneForDojoEnemy(chosenEnemy);

                bool isBoss = chosenEnemy != null && (chosenEnemy.archetype == EnemyArchetype.Boss || chosenEnemy.hasSecondPhase);
                AudioManager.Instance?.PlayMusic(isBoss ? MusicTrack.Boss : MusicTrack.Battle, forceRestart: isBoss);

                combatController.StartEncounter(chosenEnemy);
            }

            if (enemyUnit != null)
            {
                enemyUnit.IsAttackTimerPaused = !_isAggressiveMode;
            }

            kanjiGhostGuide?.HideGuide();
            spellVfxController?.ClearAll();
            floatingTextManager?.ClearAll();
        }

        private void CleanupArenaState(bool keepSetupOpen)
        {
            if (_respawnRoutine != null)
            {
                StopCoroutine(_respawnRoutine);
                _respawnRoutine = null;
            }

            _isArenaActive = false;
            _selectedSpell = null;

            if (drawingPad != null)
            {
                drawingPad.OnSpellRecognized -= HandleDojoSpellRecognized;
                drawingPad.OnSpellFailed -= HandleDojoSpellFailed;
                drawingPad.CancelCurrentGesture();
                drawingPad.enabled = false;
            }

            if (combatController != null)
            {
                combatController.OnPracticeEnemyDefeated -= HandlePracticeEnemyDefeated;
                combatController.OnPracticePlayerDepleted -= HandlePracticePlayerDepleted;
                combatController.ResetCombo();
                combatController.SetPracticeMode(false);
            }

            if (enemyUnit != null)
            {
                enemyUnit.IsAttackTimerPaused = false;
                enemyUnit.SetCombatActive(false);
            }

            kanjiGhostGuide?.HideGuide();
            spellVfxController?.ClearAll();
            floatingTextManager?.ClearAll();
            ClearFeedbackImmediate();

            if (spellDockUI != null)
            {
                spellDockUI.SetSlotClickOverride(null);
            }

            RestoreNormalHudLayout();

            if (dojoPanelRoot != null) dojoPanelRoot.SetActive(false);
            if (!keepSetupOpen && dojoSetupPanelRoot != null) dojoSetupPanelRoot.SetActive(false);

            if (combatWorldRoot != null) combatWorldRoot.SetActive(false);
            if (battleBackground != null) battleBackground.SetActive(false);
            if (drawingAreaCanvas != null) drawingAreaCanvas.SetActive(false);
            if (combatHudCanvas != null) combatHudCanvas.SetActive(false);

            if (combatController != null) combatController.enabled = true;
            if (combatFeedbackController != null) combatFeedbackController.enabled = true;
            if (combatTutorialController != null) combatTutorialController.enabled = true;
        }

        private void HandleSelectPassiveMode()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            _isAggressiveMode = false;
            RefreshSetupVisuals();
        }

        private void HandleSelectAggressiveMode()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            _isAggressiveMode = true;
            RefreshSetupVisuals();
        }

        private void HandleStartDojoClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            StartDojoArena();
        }

        private void HandleChangeSetupClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            CleanupArenaState(keepSetupOpen: true);
            BuildEnemySelectionButtons();
            RefreshSetupVisuals();
            if (dojoSetupPanelRoot != null)
            {
                dojoSetupPanelRoot.SetActive(true);
            }
            AudioManager.Instance?.PlayMusic(MusicTrack.MenuAndMap);
        }

        private void HandleBackToMenuClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            CleanupArenaState(keepSetupOpen: false);
            Action callback = _onExitToMainMenu;
            _onExitToMainMenu = null;
            callback?.Invoke();
        }

        private void HandleGuideToggleClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            _guideEnabled = !_guideEnabled;
            UpdateGuideToggleVisual();
            RefreshGhostGuideForSelection();
        }

        private void HandleDojoSlotSelected(SpellData spell)
        {
            if (!_isArenaActive || spell == null)
            {
                return;
            }

            _selectedSpell = spell;
            RefreshGhostGuideForSelection();
        }

        private void RefreshGhostGuideForSelection()
        {
            if (kanjiGhostGuide == null)
            {
                return;
            }

            if (_guideEnabled && _selectedSpell != null)
            {
                kanjiGhostGuide.ShowGuide(_selectedSpell, _selectedSpell.displayName, lockUntilCleared: true);
            }
            else
            {
                kanjiGhostGuide.HideGuide();
            }
        }

        private void HandleDojoSpellRecognized(SpellData spell, RecognitionResult result)
        {
            if (!_isArenaActive || spell == null)
            {
                return;
            }

            int percent = Mathf.Clamp(Mathf.RoundToInt(result.Score * 100f), 0, 100);
            ShowFeedback(spell.kanjiIcon, $"{spell.displayName} — %{percent}", matchFeedbackColor, matchFeedbackDuration);
        }

        private void HandleDojoSpellFailed(RecognitionResult result)
        {
            if (!_isArenaActive)
            {
                return;
            }

            ShowFeedback(null, "Tanınmadı", failFeedbackColor, failFeedbackDuration);
        }

        private void HandlePracticeEnemyDefeated()
        {
            if (!_isArenaActive)
            {
                return;
            }

            ShowFeedback(null, "Hedef Yenilendi", systemFeedbackColor, 1.35f);
            if (_respawnRoutine != null)
            {
                StopCoroutine(_respawnRoutine);
            }

            _respawnRoutine = StartCoroutine(RespawnEnemyRoutine());
        }

        private IEnumerator RespawnEnemyRoutine()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.2f, enemyRespawnDelay));
            _respawnRoutine = null;

            if (_isArenaActive && combatController != null)
            {
                combatController.RespawnEnemyInPractice(pauseAttackTimer: !_isAggressiveMode);
            }
        }

        private void HandlePracticePlayerDepleted()
        {
            if (!_isArenaActive)
            {
                return;
            }

            ShowFeedback(null, "Can Yenilendi", systemFeedbackColor, 1.35f);
        }

        private void BuildEnemySelectionButtons()
        {
            if (enemyListContainer == null)
            {
                return;
            }

            for (int i = enemyListContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(enemyListContainer.GetChild(i).gameObject);
            }

            _enemyOptionButtons.Clear();
            _enemyOptionImages.Clear();
            _enemyOptionLabels.Clear();

            Font labelFont = boldFont != null ? boldFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (int i = 0; i < _enemies.Count; i++)
            {
                EnemyData data = _enemies[i];
                GameObject btnGo = new GameObject($"EnemyOption_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
                btnGo.transform.SetParent(enemyListContainer, false);

                LayoutElement le = btnGo.GetComponent<LayoutElement>();
                float itemHeight = _enemies.Count >= 5 ? 82f : 100f;
                le.minHeight = itemHeight;
                le.preferredHeight = itemHeight;

                Image bg = btnGo.GetComponent<Image>();
                SumiUiStyle.ApplySlicedFrame(bg, cardFrameSprite, Color.white);

                Button btn = btnGo.GetComponent<Button>();
                btn.transition = Selectable.Transition.None;
                int capturedIndex = i;
                btn.onClick.AddListener(() =>
                {
                    ProceduralSfxManager.PlayUiClickGlobal();
                    _selectedEnemyIndex = capturedIndex;
                    RefreshSetupVisuals();
                });

                GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                lblGo.transform.SetParent(btnGo.transform, false);
                RectTransform lblRt = lblGo.GetComponent<RectTransform>();
                lblRt.anchorMin = Vector2.zero;
                lblRt.anchorMax = Vector2.one;
                lblRt.offsetMin = new Vector2(20f, 6f);
                lblRt.offsetMax = new Vector2(-20f, -6f);

                Text lbl = lblGo.GetComponent<Text>();
                lbl.font = labelFont;
                lbl.fontSize = _enemies.Count >= 7 ? 22 : (_enemies.Count >= 6 ? 24 : (_enemies.Count >= 5 ? 28 : 32));
                lbl.alignment = TextAnchor.MiddleCenter;
                lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 18;
                lbl.resizeTextMaxSize = 26;
                lbl.raycastTarget = false;
                string extraTag = data.flatArmor > 0
                    ? LocalizationManager.Format("dojo_tag_armor", data.flatArmor)
                    : (data.hasRitualCycle ? LocalizationManager.Get("dojo_tag_ritual")
                    : (data.hasIronShieldCycle ? LocalizationManager.Get("dojo_tag_iron_shield")
                    : (data.hasMultiHitCycle ? LocalizationManager.Get("dojo_tag_twin")
                    : (data.hasSecondPhase ? LocalizationManager.Get("dojo_tag_boss") : string.Empty))));
                string eName = LocalizationManager.GetEnemyName(data);
                lbl.text = _enemies.Count >= 6
                    ? $"{eName}\nHP {data.maxHp}{extraTag}"
                    : $"{eName}  •  HP {data.maxHp}{extraTag}";

                _enemyOptionButtons.Add(btn);
                _enemyOptionImages.Add(bg);
                _enemyOptionLabels.Add(lbl);
            }
        }

        private void RefreshSetupVisuals()
        {
            for (int i = 0; i < _enemyOptionImages.Count; i++)
            {
                bool selected = (i == _selectedEnemyIndex);
                Sprite targetSprite = selected ? crimsonButtonSprite : cardFrameSprite;
                SumiUiStyle.ApplySlicedFrame(_enemyOptionImages[i], targetSprite, Color.white);

                if (i < _enemyOptionLabels.Count && _enemyOptionLabels[i] != null)
                {
                    _enemyOptionLabels[i].color = selected ? SumiUiStyle.ParchmentLight : SumiUiStyle.DeepInk;
                }
            }

            if (passiveModeButton != null)
            {
                SumiUiStyle.ApplySlicedFrame(
                    passiveModeButton.GetComponent<Image>(),
                    !_isAggressiveMode ? crimsonButtonSprite : darkButtonSprite,
                    Color.white);
            }

            if (aggressiveModeButton != null)
            {
                SumiUiStyle.ApplySlicedFrame(
                    aggressiveModeButton.GetComponent<Image>(),
                    _isAggressiveMode ? crimsonButtonSprite : darkButtonSprite,
                    Color.white);
            }

            if (modeDescriptionText != null)
            {
                modeDescriptionText.text = _isAggressiveMode
                    ? LocalizationManager.Get("dojo_aggressive_desc")
                    : LocalizationManager.Get("dojo_passive_desc");
            }

            if (passiveModeButton != null) { Text t = passiveModeButton.GetComponentInChildren<Text>(true); if (t != null) t.text = LocalizationManager.Get("dojo_passive_btn"); }
            if (aggressiveModeButton != null) { Text t = aggressiveModeButton.GetComponentInChildren<Text>(true); if (t != null) t.text = LocalizationManager.Get("dojo_aggressive_btn"); }
            if (startDojoButton != null) { Text t = startDojoButton.GetComponentInChildren<Text>(true); if (t != null) t.text = LocalizationManager.Get("dojo_start_btn"); }
            if (setupBackButton != null) { Text t = setupBackButton.GetComponentInChildren<Text>(true); if (t != null) t.text = LocalizationManager.Get("camp_back"); }
            if (backToMenuButton != null) { Text t = backToMenuButton.GetComponentInChildren<Text>(true); if (t != null) t.text = LocalizationManager.Get("dojo_back_menu"); }
            if (changeSetupButton != null) { Text t = changeSetupButton.GetComponentInChildren<Text>(true); if (t != null) t.text = LocalizationManager.Get("dojo_change_btn"); }
        }

        private void CaptureOriginalHudAnchors()
        {
            if (_hudAnchorsCaptured)
            {
                return;
            }

            if (playerHpBarRect != null) { _origPlayerHpMin = playerHpBarRect.anchorMin; _origPlayerHpMax = playerHpBarRect.anchorMax; }
            if (shieldIndicatorRect != null) { _origShieldMin = shieldIndicatorRect.anchorMin; _origShieldMax = shieldIndicatorRect.anchorMax; }
            if (enemyInfoTextRect != null) { _origEnemyInfoMin = enemyInfoTextRect.anchorMin; _origEnemyInfoMax = enemyInfoTextRect.anchorMax; }
            if (enemyHpBarRect != null) { _origEnemyHpMin = enemyHpBarRect.anchorMin; _origEnemyHpMax = enemyHpBarRect.anchorMax; }
            _hudAnchorsCaptured = true;
        }

        private void ApplyDojoHudLayout(bool aggressive)
        {
            if (alwaysHiddenInDojo != null)
            {
                for (int i = 0; i < alwaysHiddenInDojo.Length; i++)
                {
                    if (alwaysHiddenInDojo[i] != null) alwaysHiddenInDojo[i].SetActive(false);
                }
            }

            if (playerHpBarRect != null) playerHpBarRect.gameObject.SetActive(aggressive);
            if (shieldIndicatorRect != null) shieldIndicatorRect.gameObject.SetActive(aggressive);
            if (enemyAttackBarGo != null) enemyAttackBarGo.SetActive(aggressive);

            if (enemyInfoTextRect != null) enemyInfoTextRect.gameObject.SetActive(true);
            if (enemyHpBarRect != null) enemyHpBarRect.gameObject.SetActive(true);

            if (aggressive)
            {
                // Shift HUD bars cleanly below DojoTopBar (0.942..0.986) with >= 22px gap,
                // updating SafeAreaFitter base anchors so OnEnable never snaps them back.
                SetHudRectAnchors(playerHpBarRect, new Vector2(_origPlayerHpMin.x, 0.890f), new Vector2(_origPlayerHpMax.x, 0.930f));
                SetHudRectAnchors(shieldIndicatorRect, new Vector2(_origShieldMin.x, 0.890f), new Vector2(_origShieldMax.x, 0.930f));
                SetHudRectAnchors(enemyInfoTextRect, new Vector2(_origEnemyInfoMin.x, 0.858f), new Vector2(_origEnemyInfoMax.x, 0.884f));
                SetHudRectAnchors(enemyHpBarRect, new Vector2(_origEnemyHpMin.x, 0.822f), new Vector2(_origEnemyHpMax.x, 0.854f));
            }
            else
            {
                RestoreHudAnchorsOnly();
            }
        }

        private void RestoreNormalHudLayout()
        {
            RestoreHudAnchorsOnly();

            if (playerHpBarRect != null) playerHpBarRect.gameObject.SetActive(true);
            if (shieldIndicatorRect != null) shieldIndicatorRect.gameObject.SetActive(true);
            if (enemyAttackBarGo != null) enemyAttackBarGo.SetActive(true);
            if (enemyInfoTextRect != null) enemyInfoTextRect.gameObject.SetActive(true);
            if (enemyHpBarRect != null) enemyHpBarRect.gameObject.SetActive(true);
        }

        private void RestoreHudAnchorsOnly()
        {
            if (!_hudAnchorsCaptured)
            {
                return;
            }

            SetHudRectAnchors(playerHpBarRect, _origPlayerHpMin, _origPlayerHpMax);
            SetHudRectAnchors(shieldIndicatorRect, _origShieldMin, _origShieldMax);
            SetHudRectAnchors(enemyInfoTextRect, _origEnemyInfoMin, _origEnemyInfoMax);
            SetHudRectAnchors(enemyHpBarRect, _origEnemyHpMin, _origEnemyHpMax);
        }

        private static void SetHudRectAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            if (rt == null)
            {
                return;
            }

            SafeAreaFitter safe = rt.GetComponent<SafeAreaFitter>();
            if (safe != null)
            {
                safe.OverrideInitialAnchors(min, max);
            }
            else
            {
                rt.anchorMin = min;
                rt.anchorMax = max;
            }
        }

        private void ShowFeedback(Sprite icon, string message, Color textColor, float duration)
        {
            if (feedbackKanjiIcon != null)
            {
                bool hasIcon = icon != null;
                feedbackKanjiIcon.sprite = icon;
                feedbackKanjiIcon.preserveAspect = true;
                feedbackKanjiIcon.raycastTarget = false;
                feedbackKanjiIcon.color = Color.white;
                feedbackKanjiIcon.gameObject.SetActive(hasIcon);
            }

            if (feedbackText != null)
            {
                feedbackText.text = message;
                feedbackText.color = textColor;
            }

            if (feedbackGroup != null)
            {
                feedbackGroup.alpha = 1f;
                feedbackGroup.gameObject.SetActive(true);
            }

            _feedbackDuration = Mathf.Max(0.2f, duration);
            _feedbackTimer = _feedbackDuration;
            _feedbackActive = true;
        }

        private void ClearFeedbackImmediate()
        {
            _feedbackActive = false;
            _feedbackTimer = 0f;

            if (feedbackGroup != null)
            {
                feedbackGroup.alpha = 0f;
                feedbackGroup.gameObject.SetActive(false);
            }

            if (feedbackKanjiIcon != null)
            {
                feedbackKanjiIcon.gameObject.SetActive(false);
            }

            if (feedbackText != null)
            {
                feedbackText.text = string.Empty;
            }
        }

        private void UpdateGuideToggleVisual()
        {
            if (guideToggleLabel != null)
            {
                guideToggleLabel.text = _guideEnabled ? "Rehber: Açık" : "Rehber: Kapalı";
            }
        }
    }
}
