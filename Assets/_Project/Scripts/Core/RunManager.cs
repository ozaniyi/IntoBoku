using System;
using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using Game.Map;
using Game.Relics;
using Game.Run;
using Game.UI;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Manages persistent roguelike run state (HP, unlocked spells, 6-row map progression)
    /// and coordinates transitions between Map, Combat/Boss, Chest, and Rest screens.
    /// </summary>
    public class RunManager : MonoBehaviour
    {
        [Header("Run Balance")]
        [SerializeField] private bool startWithMainMenu = true;
        [SerializeField, Min(1)] private int maxHp = 100;
        [SerializeField, Min(1)] private int restHealAmount = 35;
        [SerializeField, Min(1)] private int sharpenDamageBonus = 2;
        [SerializeField, Min(1)] private int chestFallbackHealAmount = 25;
        [SerializeField, Min(0)] private int startingKoban = 20;

        [Header("Spell & Enemy Pools")]
        public List<SpellData> allSpells = new List<SpellData>();
        public List<SpellData> unlockedSpells = new List<SpellData>();
        public MapEnemyPool enemyPool;

        [Header("Combat System References")]
        [SerializeField] private CombatController combatController;
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private SpellDockUI spellDockUI;
        [SerializeField] private CombatHudUI combatHudUI;
        [SerializeField] private GameObject combatWorldRoot;     // Enemy object
        [SerializeField] private GameObject battleBackground;    // Optional Dojo/Parchment backdrop
        [SerializeField] private ArenaBackgroundController arenaBackgroundController;
        [SerializeField] private GameObject drawingAreaCanvas;   // DrawingAreaCanvas
        [SerializeField] private GameObject combatHudCanvas;     // CombatHudCanvas
        [SerializeField] private GameObject debugCanvas;         // Optional DebugCanvas

        [Header("Run Screen UIs")]
        [SerializeField] private MainMenuUI mainMenuUI;
        [SerializeField] private PauseMenuUI pauseMenuUI;
        [SerializeField] private SpellCodexUI spellCodexUI;
        [SerializeField] private MapUI mapUI;
        [SerializeField] private ChestPanelUI chestPanelUI;
        [SerializeField] private RestPanelUI restPanelUI;
        [SerializeField] private CampfireUI campfireUI;
        [SerializeField] private ShrineEventUI shrineEventUI;
        [SerializeField] private MerchantUI merchantUI;
        [SerializeField] private DojoPracticeController dojoPracticeController;
        [SerializeField] private TutorialController tutorialController;
        [SerializeField] private RelicManager relicManager;
        [SerializeField] private RelicDraftUI relicDraftUI;
        [SerializeField] private RelicHudBar relicHudBar;
        [SerializeField] private RunStatsTracker runStatsTracker;

        public int MaxHp => _currentMaxHp > 0 ? _currentMaxHp : maxHp;
        public int CurrentHp => _currentHp;
        public int Koban { get; private set; }
        public int RunAttackDamageBonus { get; private set; }
        public int ActiveAscensionLevel { get; private set; }
        public int CurrentNodeId => _currentNodeId;
        public bool IsRunActive => _isRunActive;
        public IReadOnlyList<MapNode> CurrentMap => _mapNodes;

        public event Action OnRunStateChanged;
        public event Action<int> OnKobanChanged;

        private readonly List<MapNode> _mapNodes = new List<MapNode>();
        private readonly List<int> _seenShrineEvents = new List<int>();
        private readonly HashSet<string> _upgradedSpellIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _currentMaxHp;
        private int _currentHp;
        private int _currentNodeId = -1;
        private MapNode _activeNode;
        private bool _isRunActive;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Input.multiTouchEnabled = false;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (combatController == null)
            {
                combatController = FindFirstObjectByType<CombatController>();
            }

            if (drawingPad == null)
            {
                drawingPad = FindFirstObjectByType<DrawingPad>();
            }

            if (spellDockUI == null)
            {
                spellDockUI = FindFirstObjectByType<SpellDockUI>();
            }

            if (combatHudUI == null)
            {
                combatHudUI = FindFirstObjectByType<CombatHudUI>();
            }

            if (relicManager == null)
            {
                relicManager = FindFirstObjectByType<RelicManager>(FindObjectsInactive.Include);
            }

            if (relicDraftUI == null)
            {
                relicDraftUI = FindFirstObjectByType<RelicDraftUI>(FindObjectsInactive.Include);
            }

            if (relicHudBar == null)
            {
                relicHudBar = FindFirstObjectByType<RelicHudBar>(FindObjectsInactive.Include);
            }

            if (shrineEventUI == null)
            {
                shrineEventUI = FindFirstObjectByType<ShrineEventUI>(FindObjectsInactive.Include);
            }

            if (campfireUI == null)
            {
                campfireUI = FindFirstObjectByType<CampfireUI>(FindObjectsInactive.Include);
            }

            if (merchantUI == null)
            {
                merchantUI = FindFirstObjectByType<MerchantUI>(FindObjectsInactive.Include);
            }

            if (runStatsTracker == null)
            {
                runStatsTracker = FindFirstObjectByType<RunStatsTracker>(FindObjectsInactive.Include);
            }

            if (tutorialController == null)
            {
                tutorialController = FindFirstObjectByType<TutorialController>(FindObjectsInactive.Include);
            }

            if (arenaBackgroundController == null)
            {
                arenaBackgroundController = FindFirstObjectByType<ArenaBackgroundController>(FindObjectsInactive.Include);
            }

            _currentMaxHp = maxHp;

            if (combatController != null)
            {
                combatController.SetRunManagedMode(true);
            }

            // Ensure combat & debug layers never flash on frame 0 before Start() opens Main Menu / Map.
            if (debugCanvas != null)
            {
                debugCanvas.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (combatController != null)
            {
                combatController.OnCombatEnded += HandleCombatEnded;
            }
        }

        private void OnDisable()
        {
            if (combatController != null)
            {
                combatController.OnCombatEnded -= HandleCombatEnded;
            }
        }

        private void Start()
        {
            if (pauseMenuUI != null)
            {
                pauseMenuUI.ConfigureCallbacks(OpenCodexFromPause, ReturnToMainMenu);
            }

            if (startWithMainMenu && mainMenuUI != null)
            {
                if (tutorialController != null && !TutorialController.IsTutorialCompleted)
                {
                    StartInteractiveTutorial();
                }
                else
                {
                    ReturnToMainMenu();
                }
            }
            else
            {
                StartNewRun();
            }
        }

        /// <summary>
        /// Launches the standalone 3-step Interactive Tutorial Battle against Mürekkep Gölgesi (60 HP).
        /// Can be triggered automatically on first launch or replayed anytime from SettingsPanel.
        /// </summary>
        public void StartInteractiveTutorial()
        {
            if (tutorialController == null)
            {
                ReturnToMainMenu();
                return;
            }

            _isRunActive = false;
            Time.timeScale = 1f;
            _upgradedSpellIds.Clear();
            combatController?.ClearUpgradedSpells();
            AudioManager.Instance?.SetAmbienceIntensity(AmbienceIntensity.Calm);
            runStatsTracker?.AbortRunWithoutSaving();

            mainMenuUI?.Hide();
            dojoPracticeController?.ForceCloseSilent();
            pauseMenuUI?.ForceCloseWithoutRestoringPad();
            pauseMenuUI?.SetPauseAvailable(false);
            relicDraftUI?.Hide();
            shrineEventUI?.Hide();
            campfireUI?.Hide();
            merchantUI?.Hide();
            relicHudBar?.SetVisible(false);
            spellCodexUI?.Hide();
            mapUI?.Hide();
            chestPanelUI?.Hide();
            restPanelUI?.Hide();
            combatHudUI?.HideResultOverlay();

            SetCombatVisible(true);
            SetCombatKobanBadgeVisible(false);
            arenaBackgroundController?.ApplyZoneForTutorial();
            AudioManager.Instance?.PlayMusic(MusicTrack.Battle);

            List<SpellData> starters = new List<SpellData>();
            if (allSpells != null)
            {
                for (int i = 0; i < allSpells.Count; i++)
                {
                    SpellData sp = allSpells[i];
                    if (sp != null && sp.isStarterSpell && !starters.Contains(sp))
                    {
                        starters.Add(sp);
                    }
                }
            }

            tutorialController.StartTutorial(enemyPool.fastEnemy, starters, ReturnToMainMenu);
        }

        private void SetCombatKobanBadgeVisible(bool visible)
        {
            if (combatHudCanvas == null) return;
            Transform badge = combatHudCanvas.transform.Find("CombatKobanBadge");
            if (badge != null) badge.gameObject.SetActive(visible);
        }

        /// <summary>
        /// Cleanly ends any active run/combat, restores Time.timeScale = 1f, and displays the Main Menu.
        /// </summary>
        public void ReturnToMainMenu()
        {
            _isRunActive = false;
            Time.timeScale = 1f;
            _upgradedSpellIds.Clear();
            combatController?.ClearUpgradedSpells();
            AudioManager.Instance?.SetAmbienceIntensity(AmbienceIntensity.Calm);
            runStatsTracker?.AbortRunWithoutSaving();

            pauseMenuUI?.SetPauseAvailable(false);
            dojoPracticeController?.ForceCloseSilent();
            tutorialController?.ForceCancelSilent();
            relicDraftUI?.Hide();
            shrineEventUI?.Hide();
            campfireUI?.Hide();
            merchantUI?.Hide();
            relicHudBar?.SetVisible(false);
            spellCodexUI?.Hide();
            mapUI?.Hide();
            chestPanelUI?.Hide();
            restPanelUI?.Hide();
            combatHudUI?.HideResultOverlay();
            SetCombatVisible(false);

            mainMenuUI?.Show(StartNewRun, OpenCodexFromMainMenu, OpenDojoFromMainMenu);
            AudioManager.Instance?.PlayMusic(MusicTrack.MenuAndMap);
            OnRunStateChanged?.Invoke();
        }

        public void OpenDojoFromMainMenu()
        {
            _isRunActive = false;
            Time.timeScale = 1f;
            _upgradedSpellIds.Clear();
            combatController?.ClearUpgradedSpells();
            AudioManager.Instance?.SetAmbienceIntensity(AmbienceIntensity.Calm);
            runStatsTracker?.AbortRunWithoutSaving();

            mainMenuUI?.Hide();
            tutorialController?.ForceCancelSilent();
            relicDraftUI?.Hide();
            shrineEventUI?.Hide();
            campfireUI?.Hide();
            merchantUI?.Hide();
            relicHudBar?.SetVisible(false);
            spellCodexUI?.Hide();
            mapUI?.Hide();
            chestPanelUI?.Hide();
            restPanelUI?.Hide();
            pauseMenuUI?.ForceCloseWithoutRestoringPad();
            pauseMenuUI?.SetPauseAvailable(false);
            combatHudUI?.HideResultOverlay();
            combatController?.SetActiveAscensionLevel(0);

            dojoPracticeController?.OpenSetup(allSpells, CollectAvailableEnemies(), ReturnToMainMenu);
        }

        private List<EnemyData> CollectAvailableEnemies()
        {
            List<EnemyData> list = new List<EnemyData>();
            if (enemyPool.fastEnemy != null && !list.Contains(enemyPool.fastEnemy)) list.Add(enemyPool.fastEnemy);
            if (enemyPool.armoredEnemy != null && !list.Contains(enemyPool.armoredEnemy)) list.Add(enemyPool.armoredEnemy);
            if (enemyPool.ritualEnemy != null && !list.Contains(enemyPool.ritualEnemy)) list.Add(enemyPool.ritualEnemy);
            if (enemyPool.shinobiEnemy != null && !list.Contains(enemyPool.shinobiEnemy)) list.Add(enemyPool.shinobiEnemy);
            if (enemyPool.ironMonkEnemy != null && !list.Contains(enemyPool.ironMonkEnemy)) list.Add(enemyPool.ironMonkEnemy);
            if (enemyPool.heavyEnemy != null && !list.Contains(enemyPool.heavyEnemy)) list.Add(enemyPool.heavyEnemy);
            if (enemyPool.bossEnemy != null && !list.Contains(enemyPool.bossEnemy)) list.Add(enemyPool.bossEnemy);

            if (combatController != null && combatController.testEnemies != null)
            {
                for (int i = 0; i < combatController.testEnemies.Count; i++)
                {
                    EnemyData e = combatController.testEnemies[i];
                    if (e != null && !list.Contains(e))
                    {
                        list.Add(e);
                    }
                }
            }

            return list;
        }

        public void OpenCodexFromMainMenu()
        {
            spellCodexUI?.Show(allSpells, unlockedSpells, highlightLockedInRun: false);
        }

        public void OpenCodexFromPause()
        {
            spellCodexUI?.Show(allSpells, unlockedSpells, highlightLockedInRun: true);
        }

        /// <summary>
        /// Resets HP to 100, unlocked spells to starter spells (4), generates a fresh 6-row map,
        /// and opens the Map screen on Floor 1.
        /// </summary>
        public void StartNewRun()
        {
            _isRunActive = true;
            Time.timeScale = 1f;
            combatController?.SetPracticeMode(false);
            tutorialController?.ForceCancelSilent();
            SetCombatKobanBadgeVisible(true);
            relicManager?.ClearRelics();
            _seenShrineEvents.Clear();
            _upgradedSpellIds.Clear();
            combatController?.ClearUpgradedSpells();
            relicDraftUI?.Hide();
            shrineEventUI?.Hide();
            campfireUI?.Hide();
            merchantUI?.Hide();
            relicHudBar?.SetVisible(false);

            ActiveAscensionLevel = RunStatsTracker.SelectedAscension;
            _currentMaxHp = RunStatsTracker.GetStartingMaxHp(ActiveAscensionLevel, maxHp);
            _currentHp = _currentMaxHp;
            Koban = startingKoban;
            RunAttackDamageBonus = 0;
            combatController?.SetActiveAscensionLevel(ActiveAscensionLevel);
            combatController?.SetMaxPlayerHp(_currentMaxHp);
            combatController?.SetRunAttackDamageBonus(0);
            runStatsTracker?.BeginRun();
            OnKobanChanged?.Invoke(Koban);
            _currentNodeId = -1;
            _activeNode = null;

            unlockedSpells.Clear();
            if (allSpells != null)
            {
                for (int i = 0; i < allSpells.Count; i++)
                {
                    SpellData spell = allSpells[i];
                    if (spell != null && spell.isStarterSpell && !unlockedSpells.Contains(spell))
                    {
                        unlockedSpells.Add(spell);
                    }
                }
            }

            _mapNodes.Clear();
            _mapNodes.AddRange(MapGenerator.Generate(enemyPool));

            if (drawingPad != null)
            {
                drawingPad.SetActiveSpells(unlockedSpells);
                drawingPad.CancelCurrentGesture();
                drawingPad.enabled = false;
            }

            mainMenuUI?.Hide();
            spellCodexUI?.Hide();
            pauseMenuUI?.ForceCloseWithoutRestoringPad();
            pauseMenuUI?.SetPauseAvailable(true);
            combatHudUI?.HideResultOverlay();
            combatHudUI?.RefreshTestControlsVisibility();
            chestPanelUI?.Hide();
            restPanelUI?.Hide();
            SetCombatVisible(false);

            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        public void AddKoban(int amount)
        {
            if (amount <= 0 || (combatController != null && combatController.IsPracticeMode))
            {
                return;
            }

            Koban += amount;
            OnKobanChanged?.Invoke(Koban);
            OnRunStateChanged?.Invoke();
        }

        public bool TrySpendKoban(int cost)
        {
            if (cost < 0 || Koban < cost || (combatController != null && combatController.IsPracticeMode))
            {
                return false;
            }

            Koban -= cost;
            OnKobanChanged?.Invoke(Koban);
            OnRunStateChanged?.Invoke();
            return true;
        }

        public void AddAttackDamageBonus(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            RunAttackDamageBonus += amount;
            combatController?.SetRunAttackDamageBonus(RunAttackDamageBonus);
            OnRunStateChanged?.Invoke();
        }

        public bool IsSpellUpgraded(SpellData spell)
        {
            return spell != null && !string.IsNullOrEmpty(spell.spellId) && _upgradedSpellIds.Contains(spell.spellId);
        }

        public bool UpgradeSpell(SpellData spell)
        {
            if (spell == null || string.IsNullOrEmpty(spell.spellId) || !_upgradedSpellIds.Add(spell.spellId))
            {
                return false;
            }

            combatController?.SetUpgradedSpellIds(_upgradedSpellIds);
            OnRunStateChanged?.Invoke();
            return true;
        }

        public List<SpellData> GetUpgradeableSpells()
        {
            List<SpellData> result = new List<SpellData>();
            if (unlockedSpells == null) return result;
            for (int i = 0; i < unlockedSpells.Count; i++)
            {
                SpellData sp = unlockedSpells[i];
                if (sp != null && !IsSpellUpgraded(sp))
                {
                    result.Add(sp);
                }
            }
            return result;
        }

        public bool IsNodeSelectable(MapNode node)
        {
            if (node == null || node.isVisited)
            {
                return false;
            }

            if (_currentNodeId < 0)
            {
                return node.row == 0;
            }

            MapNode current = GetNodeById(_currentNodeId);
            return current != null && current.nextNodeIds.Contains(node.id);
        }

        public void SelectNode(int nodeId)
        {
            MapNode target = GetNodeById(nodeId);
            if (!IsNodeSelectable(target))
            {
                return;
            }

            target.isVisited = true;
            _currentNodeId = target.id;
            _activeNode = target;
            runStatsTracker?.RecordFloorReached(target.row + 1);

            mapUI?.Hide();
            chestPanelUI?.Hide();
            restPanelUI?.Hide();
            campfireUI?.Hide();
            shrineEventUI?.Hide();
            merchantUI?.Hide();

            switch (target.nodeType)
            {
                case MapNodeType.Combat:
                case MapNodeType.Elite:
                case MapNodeType.Boss:
                    EnterCombatNode(target);
                    break;

                case MapNodeType.Chest:
                    EnterChestNode();
                    break;

                case MapNodeType.Rest:
                    EnterRestNode();
                    break;

                case MapNodeType.Shrine:
                    EnterShrineNode();
                    break;

                case MapNodeType.Merchant:
                    EnterMerchantNode();
                    break;
            }

            OnRunStateChanged?.Invoke();
        }

        private void EnterCombatNode(MapNode node)
        {
            SetCombatVisible(true);
            relicHudBar?.SetVisible(true);

            if (drawingPad != null)
            {
                drawingPad.SetActiveSpells(unlockedSpells);
                drawingPad.enabled = true;
            }

            if (spellDockUI != null)
            {
                spellDockUI.BindSpells();
                spellDockUI.RefreshAllSlots();
            }

            if (combatHudUI != null)
            {
                combatHudUI.HideResultOverlay();
                combatHudUI.RefreshTestControlsVisibility();
            }

            bool isElite = node.nodeType == MapNodeType.Elite;
            bool isBoss = node.nodeType == MapNodeType.Boss || (node.assignedEnemy != null && node.assignedEnemy.archetype == EnemyArchetype.Boss);
            arenaBackgroundController?.ApplyZoneForFloor(node.row + 1);
            AudioManager.Instance?.PlayMusic(isBoss ? MusicTrack.Boss : MusicTrack.Battle, forceRestart: isBoss);
            combatController?.SetMaxPlayerHp(MaxHp);
            combatController?.SetRunAttackDamageBonus(RunAttackDamageBonus);
            combatController?.StartEncounter(node.assignedEnemy, _currentHp, isElite);
        }

        private void EnterChestNode()
        {
            SetCombatVisible(false);
            relicHudBar?.SetVisible(false);
            List<SpellData> lockedSpells = GetLockedSpells();

            if (lockedSpells.Count > 0)
            {
                SpellData randomReward = lockedSpells[UnityEngine.Random.Range(0, lockedSpells.Count)];
                chestPanelUI?.ShowSpellReward(randomReward, () => ClaimChestSpell(randomReward));
            }
            else if (_currentHp < MaxHp)
            {
                chestPanelUI?.ShowFallbackHealReward(chestFallbackHealAmount, ClaimChestFallbackHeal);
            }
            else
            {
                chestPanelUI?.ShowFallbackMaxHpReward(10, ClaimChestFallbackMaxHp);
            }
        }

        private void EnterRestNode()
        {
            SetCombatVisible(false);
            relicHudBar?.SetVisible(false);

            int effectiveHeal = (relicManager != null && relicManager.HasRelic(RelicId.GoldenBrushTip))
                ? Mathf.CeilToInt(restHealAmount * 1.25f)
                : restHealAmount;

            if (campfireUI != null)
            {
                List<SpellData> upgradeables = GetUpgradeableSpells();
                campfireUI.Show(
                    _currentHp,
                    MaxHp,
                    RunAttackDamageBonus,
                    effectiveHeal,
                    sharpenDamageBonus,
                    () =>
                    {
                        if (relicManager != null && relicManager.HasRelic(RelicId.GoldenBrushTip))
                        {
                            relicManager.NotifyTriggered(RelicId.GoldenBrushTip);
                        }
                        _currentHp = Mathf.Min(MaxHp, _currentHp + effectiveHeal);
                        AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                        campfireUI.ShowOutcome(
                            LocalizationManager.Format("camp_rest_outcome", effectiveHeal),
                            _currentHp,
                            MaxHp,
                            RunAttackDamageBonus,
                            CompleteShrineAndReturnToMap);
                    },
                    () =>
                    {
                        _currentMaxHp += 10;
                        _currentHp = Mathf.Min(_currentMaxHp, _currentHp + 10);
                        combatController?.SetMaxPlayerHp(_currentMaxHp);
                        AudioManager.Instance?.PlayRelicPick();
                        OnRunStateChanged?.Invoke();
                        campfireUI.ShowOutcome(
                            LocalizationManager.Get("camp_mastered_outcome"),
                            _currentHp,
                            MaxHp,
                            RunAttackDamageBonus,
                            CompleteShrineAndReturnToMap);
                    },
                    upgradeables,
                    selectedSpell =>
                    {
                        UpgradeSpell(selectedSpell);
                        AudioManager.Instance?.PlayRelicPick();
                        string spName = LocalizationManager.GetSpellName(selectedSpell);
                        string msg = LocalizationManager.Format("camp_upgraded_outcome", spName, CampfireUI.FormatUpgradePreview(selectedSpell));
                        campfireUI.ShowOutcome(
                            msg,
                            _currentHp,
                            MaxHp,
                            RunAttackDamageBonus,
                            CompleteShrineAndReturnToMap);
                    });
                return;
            }

            restPanelUI?.Show(_currentHp, MaxHp, effectiveHeal, ConfirmRestHeal);
        }

        private void EnterMerchantNode()
        {
            SetCombatVisible(false);
            relicHudBar?.SetVisible(false);

            if (merchantUI == null)
            {
                ShowMap();
                OnRunStateChanged?.Invoke();
                return;
            }

            List<RelicData> offeredRelics = relicManager != null ? relicManager.GetDraftChoices(2) : null;
            float priceMultiplier = RunStatsTracker.GetMerchantPriceMultiplier(ActiveAscensionLevel);
            merchantUI.Show(
                offeredRelics,
                () => Koban,
                () => _currentHp,
                () => MaxHp,
                TrySpendKoban,
                relic =>
                {
                    if (relic != null)
                    {
                        relicManager?.AddRelic(relic);
                        OnRunStateChanged?.Invoke();
                    }
                },
                maxHpBonus =>
                {
                    _currentMaxHp += maxHpBonus;
                    _currentHp = Mathf.Min(_currentMaxHp, _currentHp + maxHpBonus);
                    combatController?.SetMaxPlayerHp(_currentMaxHp);
                    OnRunStateChanged?.Invoke();
                },
                sharpenBonus =>
                {
                    AddAttackDamageBonus(sharpenBonus);
                },
                healAmount =>
                {
                    _currentHp = Mathf.Min(MaxHp, _currentHp + healAmount);
                    OnRunStateChanged?.Invoke();
                },
                CompleteShrineAndReturnToMap,
                priceMultiplier);
        }

        private void EnterShrineNode()
        {
            SetCombatVisible(false);
            relicHudBar?.SetVisible(false);

            if (shrineEventUI == null)
            {
                ShowMap();
                return;
            }

            int eventIdx = PickUnseenShrineEventIndex();
            _seenShrineEvents.Add(eventIdx);

            switch (eventIdx)
            {
                case 0: // Kanlı Sunak
                {
                    bool canAfford = _currentHp >= 19;
                    string optALabel = LocalizationManager.Get(canAfford ? "shrine_0_a_ok" : "shrine_0_a_no");

                    shrineEventUI.ShowEvent(
                        LocalizationManager.Get("shrine_0_title"),
                        LocalizationManager.Get("shrine_0_desc"),
                        _currentHp,
                        MaxHp,
                        optALabel,
                        canAfford,
                        () =>
                        {
                            _currentHp = Mathf.Max(1, _currentHp - 18);
                            AudioManager.Instance?.PlayPlayerHurt();

                            List<RelicData> choices = relicManager != null ? relicManager.GetDraftChoices(3) : null;
                            if (choices != null && choices.Count > 0)
                            {
                                shrineEventUI.Hide();
                                OfferRelicDraftThenShowMap();
                            }
                            else
                            {
                                _currentMaxHp += 15;
                                _currentHp = Mathf.Min(_currentMaxHp, _currentHp + 15);
                                combatController?.SetMaxPlayerHp(_currentMaxHp);
                                AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                                shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_0_out_all"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                            }
                        },
                        LocalizationManager.Get("shrine_0_b"),
                        () =>
                        {
                            _currentHp = Mathf.Min(MaxHp, _currentHp + 12);
                            AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                            shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_0_out_b"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        currentKoban: Koban);
                    break;
                }

                case 1: // Eski Kaligrafın Mezarı
                {
                    bool canAfford = _currentHp >= 13;
                    string optALabel = LocalizationManager.Get(canAfford ? "shrine_1_a_ok" : "shrine_1_a_no");

                    shrineEventUI.ShowEvent(
                        LocalizationManager.Get("shrine_1_title"),
                        LocalizationManager.Get("shrine_1_desc"),
                        _currentHp,
                        MaxHp,
                        optALabel,
                        canAfford,
                        () =>
                        {
                            _currentHp = Mathf.Max(1, _currentHp - 12);
                            _currentMaxHp += 18;
                            _currentHp = Mathf.Min(_currentMaxHp, _currentHp + 18);
                            combatController?.SetMaxPlayerHp(_currentMaxHp);
                            AudioManager.Instance?.PlayRelicPick();
                            shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_1_out_a"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        LocalizationManager.Get("shrine_1_b"),
                        () =>
                        {
                            _currentHp = Mathf.Min(MaxHp, _currentHp + 18);
                            AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                            shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_1_out_b"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        currentKoban: Koban);
                    break;
                }

                case 2: // Mürekkep Pınarı
                {
                    shrineEventUI.ShowEvent(
                        LocalizationManager.Get("shrine_2_title"),
                        LocalizationManager.Get("shrine_2_desc"),
                        _currentHp,
                        MaxHp,
                        LocalizationManager.Get("shrine_2_a"),
                        true,
                        () =>
                        {
                            bool lucky = UnityEngine.Random.value < 0.50f;
                            if (lucky)
                            {
                                _currentHp = MaxHp;
                                AudioManager.Instance?.PlayRelicPick();
                                List<RelicData> choices = relicManager != null ? relicManager.GetDraftChoices(3) : null;
                                if (choices != null && choices.Count > 0)
                                {
                                    shrineEventUI.Hide();
                                    OfferRelicDraftThenShowMap();
                                }
                                else
                                {
                                    shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_2_out_lucky"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                                }
                            }
                            else
                            {
                                _currentHp = Mathf.Max(1, _currentHp - 15);
                                AudioManager.Instance?.PlayPlayerHurt();
                                shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_2_out_unlucky"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                            }
                        },
                        LocalizationManager.Get("shrine_2_b"),
                        () =>
                        {
                            _currentHp = Mathf.Min(MaxHp, _currentHp + 20);
                            AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                            shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_2_out_b"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        currentKoban: Koban);
                    break;
                }

                case 3: // Altın Dilek Kuyusu
                {
                    bool canAffordWish = Koban >= 25;
                    string optALabel = LocalizationManager.Get(canAffordWish ? "shrine_3_a_ok" : "shrine_3_a_no");

                    shrineEventUI.ShowEvent(
                        LocalizationManager.Get("shrine_3_title"),
                        LocalizationManager.Get("shrine_3_desc"),
                        _currentHp,
                        MaxHp,
                        optALabel,
                        canAffordWish,
                        () =>
                        {
                            if (!TrySpendKoban(25))
                            {
                                return;
                            }

                            AudioManager.Instance?.PlayRelicPick();
                            List<RelicData> choices = relicManager != null ? relicManager.GetDraftChoices(3) : null;
                            if (choices != null && choices.Count > 0)
                            {
                                shrineEventUI.Hide();
                                OfferRelicDraftThenShowMap();
                            }
                            else
                            {
                                _currentMaxHp += 15;
                                _currentHp = Mathf.Min(_currentMaxHp, _currentHp + 15);
                                combatController?.SetMaxPlayerHp(_currentMaxHp);
                                OnRunStateChanged?.Invoke();
                                shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_0_out_all"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                            }
                        },
                        LocalizationManager.Get("shrine_3_b"),
                        () =>
                        {
                            _currentHp = Mathf.Min(MaxHp, _currentHp + 25);
                            AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                            OnRunStateChanged?.Invoke();
                            shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_3_out_b"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        optionBInteractable: true,
                        optionCText: LocalizationManager.Get("shrine_3_c"),
                        onOptionC: () =>
                        {
                            ProceduralSfxManager.PlayUiClickGlobal();
                            shrineEventUI.Hide();
                            CompleteShrineAndReturnToMap();
                        },
                        currentKoban: Koban);
                    break;
                }

                case 4: // Eski Mürekkep Ocağı
                {
                    bool canForge = _currentHp > 15;
                    string optALabel = LocalizationManager.Get(canForge ? "shrine_4_a_ok" : "shrine_4_a_no");

                    shrineEventUI.ShowEvent(
                        LocalizationManager.Get("shrine_4_title"),
                        LocalizationManager.Get("shrine_4_desc"),
                        _currentHp,
                        MaxHp,
                        optALabel,
                        canForge,
                        () =>
                        {
                            _currentHp = Mathf.Max(1, _currentHp - 15);
                            AddAttackDamageBonus(3);
                            AudioManager.Instance?.PlayRelicPick();
                            OnRunStateChanged?.Invoke();
                            shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_4_out_a"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        LocalizationManager.Get("shrine_4_b"),
                        () =>
                        {
                            AddKoban(35);
                            AudioManager.Instance?.PlayRelicPick();
                            shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_4_out_b"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        optionBInteractable: true,
                        optionCText: LocalizationManager.Get("shrine_4_c"),
                        onOptionC: () =>
                        {
                            _currentHp = Mathf.Min(MaxHp, _currentHp + 10);
                            AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                            OnRunStateChanged?.Invoke();
                            shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_4_out_c"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        currentKoban: Koban);
                    break;
                }

                case 5: // Gezgin Keşişin Sınavı
                {
                    bool canSacrifice = MaxHp > 35;
                    bool canDonate = Koban >= 20;
                    string optALabel = LocalizationManager.Get(canSacrifice ? "shrine_5_a_ok" : "shrine_5_a_no");
                    string optBLabel = LocalizationManager.Get(canDonate ? "shrine_5_b_ok" : "shrine_5_b_no");

                    shrineEventUI.ShowEvent(
                        LocalizationManager.Get("shrine_5_title"),
                        LocalizationManager.Get("shrine_5_desc"),
                        _currentHp,
                        MaxHp,
                        optALabel,
                        canSacrifice,
                        () =>
                        {
                            _currentMaxHp = Mathf.Max(1, _currentMaxHp - 10);
                            _currentHp = Mathf.Min(_currentHp, _currentMaxHp);
                            combatController?.SetMaxPlayerHp(_currentMaxHp);
                            AddKoban(40);
                            AudioManager.Instance?.PlayRelicPick();
                            OnRunStateChanged?.Invoke();

                            List<RelicData> choices = relicManager != null ? relicManager.GetDraftChoices(3) : null;
                            if (choices != null && choices.Count > 0)
                            {
                                shrineEventUI.Hide();
                                OfferRelicDraftThenShowMap();
                            }
                            else
                            {
                                shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_5_out_a_all"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                            }
                        },
                        optBLabel,
                        () =>
                        {
                            if (!TrySpendKoban(20))
                            {
                                return;
                            }

                            _currentMaxHp += 15;
                            _currentHp = Mathf.Min(_currentMaxHp, _currentHp + 15);
                            combatController?.SetMaxPlayerHp(_currentMaxHp);
                            AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                            OnRunStateChanged?.Invoke();
                            shrineEventUI.ShowOutcome(LocalizationManager.Get("shrine_5_out_b"), _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        optionBInteractable: canDonate,
                        optionCText: LocalizationManager.Get("shrine_5_c"),
                        onOptionC: () =>
                        {
                            ProceduralSfxManager.PlayUiClickGlobal();
                            shrineEventUI.Hide();
                            CompleteShrineAndReturnToMap();
                        },
                        currentKoban: Koban);
                    break;
                }

                case 6: // Unutulmuş Fırça Tapınağı
                {
                    shrineEventUI.ShowEvent(
                        LocalizationManager.Get("shrine_6_title"),
                        LocalizationManager.Get("shrine_6_desc"),
                        _currentHp,
                        MaxHp,
                        LocalizationManager.Get("shrine_6_a"),
                        true,
                        () =>
                        {
                            _currentHp = Mathf.Max(1, _currentHp - 15);
                            AudioManager.Instance?.PlayRelicPick();
                            List<SpellData> upg = GetUpgradeableSpells();
                            if (upg.Count > 0)
                            {
                                SpellData chosen = upg[UnityEngine.Random.Range(0, upg.Count)];
                                UpgradeSpell(chosen);
                                shrineEventUI.ShowOutcome(
                                    LocalizationManager.Format("shrine_6_out_upg", LocalizationManager.GetSpellName(chosen)),
                                    _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                            }
                            else
                            {
                                _currentMaxHp += 15;
                                _currentHp = Mathf.Min(_currentMaxHp, _currentHp + 15);
                                combatController?.SetMaxPlayerHp(_currentMaxHp);
                                OnRunStateChanged?.Invoke();
                                shrineEventUI.ShowOutcome(
                                    LocalizationManager.Get("shrine_6_out_all"),
                                    _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                            }
                        },
                        LocalizationManager.Get("shrine_6_b"),
                        () =>
                        {
                            AddKoban(30);
                            _currentHp = Mathf.Min(MaxHp, _currentHp + 10);
                            AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                            OnRunStateChanged?.Invoke();
                            shrineEventUI.ShowOutcome(
                                LocalizationManager.Get("shrine_6_out_b"),
                                _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        currentKoban: Koban);
                    break;
                }

                default: // 7: Kırık Kılıç Sunağı
                {
                    bool canOfferKoban = Koban >= 25;
                    bool canLoot = _currentHp > 12;
                    string optALabel = LocalizationManager.Get(canOfferKoban ? "shrine_7_a_ok" : "shrine_7_a_no");
                    string optBLabel = LocalizationManager.Get(canLoot ? "shrine_7_b_ok" : "shrine_7_b_no");

                    shrineEventUI.ShowEvent(
                        LocalizationManager.Get("shrine_7_title"),
                        LocalizationManager.Get("shrine_7_desc"),
                        _currentHp,
                        MaxHp,
                        optALabel,
                        canOfferKoban,
                        () =>
                        {
                            if (!TrySpendKoban(25)) return;
                            AudioManager.Instance?.PlayRelicPick();
                            List<RelicData> pool = relicManager != null ? relicManager.GetDraftChoices(1) : null;
                            if (pool != null && pool.Count > 0)
                            {
                                RelicData granted = pool[0];
                                relicManager.AddRelic(granted);
                                OnRunStateChanged?.Invoke();
                                shrineEventUI.ShowOutcome(
                                    LocalizationManager.Format("shrine_7_out_relic", LocalizationManager.GetRelicName(granted), LocalizationManager.GetRelicDescription(granted)),
                                    _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                            }
                            else
                            {
                                _currentMaxHp += 15;
                                _currentHp = Mathf.Min(_currentMaxHp, _currentHp + 15);
                                combatController?.SetMaxPlayerHp(_currentMaxHp);
                                OnRunStateChanged?.Invoke();
                                shrineEventUI.ShowOutcome(
                                    LocalizationManager.Get("shrine_0_out_all"),
                                    _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                            }
                        },
                        optBLabel,
                        () =>
                        {
                            _currentHp = Mathf.Max(1, _currentHp - 12);
                            AddKoban(65);
                            AudioManager.Instance?.PlayRelicPick();
                            OnRunStateChanged?.Invoke();
                            shrineEventUI.ShowOutcome(
                                LocalizationManager.Get("shrine_7_out_loot"),
                                _currentHp, MaxHp, CompleteShrineAndReturnToMap, Koban);
                        },
                        optionBInteractable: canLoot,
                        optionCText: LocalizationManager.Get("shrine_7_c"),
                        onOptionC: () =>
                        {
                            ProceduralSfxManager.PlayUiClickGlobal();
                            shrineEventUI.Hide();
                            CompleteShrineAndReturnToMap();
                        },
                        currentKoban: Koban);
                    break;
                }
            }
        }

        private int PickUnseenShrineEventIndex()
        {
            const int TotalShrineEvents = 8;
            List<int> unseen = new List<int>();
            for (int i = 0; i < TotalShrineEvents; i++)
            {
                if (!_seenShrineEvents.Contains(i))
                {
                    unseen.Add(i);
                }
            }

            if (unseen.Count == 0)
            {
                _seenShrineEvents.Clear();
                for (int i = 0; i < TotalShrineEvents; i++)
                {
                    unseen.Add(i);
                }
            }

            return unseen[UnityEngine.Random.Range(0, unseen.Count)];
        }

        private void CompleteShrineAndReturnToMap()
        {
            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        public void ClaimChestSpell(SpellData spell)
        {
            if (spell != null && !unlockedSpells.Contains(spell))
            {
                unlockedSpells.Add(spell);
            }

            chestPanelUI?.Hide();
            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        public void ClaimChestFallbackHeal()
        {
            _currentHp = Mathf.Min(MaxHp, _currentHp + chestFallbackHealAmount);
            AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
            chestPanelUI?.Hide();
            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        public void ClaimChestFallbackMaxHp()
        {
            _currentMaxHp += 10;
            _currentHp = Mathf.Min(_currentMaxHp, _currentHp + 10);
            combatController?.SetMaxPlayerHp(_currentMaxHp);
            AudioManager.Instance?.PlayRelicPick();
            chestPanelUI?.Hide();
            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        public void ConfirmRestHeal()
        {
            _currentHp = Mathf.Min(MaxHp, _currentHp + restHealAmount);
            restPanelUI?.Hide();
            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        public void ReturnToMapAfterCombat()
        {
            combatHudUI?.HideResultOverlay();
            SetCombatVisible(false);

            // Guaranteed Relic Draft ONLY after Elite victories (or +15 HP + +2 Sharpen Damage if all Relics are owned)
            if (_activeNode != null && _activeNode.nodeType == MapNodeType.Elite)
            {
                OfferRelicDraftThenShowMap(grantEliteFallbackIfAllOwned: true);
                return;
            }

            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        private void OfferRelicDraftThenShowMap(bool grantEliteFallbackIfAllOwned = false)
        {
            List<RelicData> choices = relicManager != null ? relicManager.GetDraftChoices(3) : null;
            if (relicDraftUI != null && choices != null && choices.Count > 0)
            {
                relicHudBar?.SetVisible(false);
                relicDraftUI.Show(choices, selected =>
                {
                    if (selected != null)
                    {
                        relicManager?.AddRelic(selected);
                    }

                    ShowMap();
                    OnRunStateChanged?.Invoke();
                });
                return;
            }

            if (grantEliteFallbackIfAllOwned)
            {
                _currentHp = Mathf.Min(MaxHp, _currentHp + 15);
                AddAttackDamageBonus(2);
                AudioManager.Instance?.PlayRelicPick();
            }

            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        private void HandleCombatEnded(CombatState finalState)
        {
            AudioManager.Instance?.PlayMusic(MusicTrack.MenuAndMap);
            if (combatController != null)
            {
                _currentHp = Mathf.Clamp(combatController.CurrentPlayerHp, 0, MaxHp);
            }

            if (finalState == CombatState.Victory)
            {
                runStatsTracker?.RecordEnemyDefeated();
                bool isBoss = _activeNode != null && _activeNode.nodeType == MapNodeType.Boss;
                if (isBoss)
                {
                    RunSummaryData summary = runStatsTracker != null
                        ? runStatsTracker.FinalizeRun(true, RunAttackDamageBonus, ActiveAscensionLevel)
                        : default;
                    combatHudUI?.ShowRunEndSummaryOverlay(
                        LocalizationManager.Get("res_run_victory"),
                        true,
                        summary,
                        relicManager != null ? relicManager.OwnedRelics : null,
                        LocalizationManager.Get("res_replay"),
                        StartNewRun,
                        ReturnToMainMenu);
                }
                else
                {
                    bool isElite = _activeNode != null && _activeNode.nodeType == MapNodeType.Elite;
                    int earnedKoban = isElite
                        ? UnityEngine.Random.Range(40, 56)
                        : UnityEngine.Random.Range(18, 27);
                    if (relicManager != null && relicManager.HasRelic(RelicId.MerchantPouch))
                    {
                        earnedKoban = Mathf.CeilToInt(earnedKoban * 1.35f);
                        relicManager.NotifyTriggered(RelicId.MerchantPouch);
                    }

                    if (relicManager != null && relicManager.HasRelic(RelicId.GoldenBrushTip))
                    {
                        earnedKoban += 12;
                        relicManager.NotifyTriggered(RelicId.GoldenBrushTip);
                    }

                    AddKoban(earnedKoban);

                    string victoryTitle = isElite
                        ? LocalizationManager.Format("res_elite_koban", earnedKoban)
                        : LocalizationManager.Format("res_victory_koban", earnedKoban);

                    combatHudUI?.ShowCustomResultOverlay(
                        victoryTitle,
                        true,
                        LocalizationManager.Get("res_return_map"),
                        ReturnToMapAfterCombat);
                }
            }
            else
            {
                RunSummaryData summary = runStatsTracker != null
                    ? runStatsTracker.FinalizeRun(false, RunAttackDamageBonus, ActiveAscensionLevel)
                    : default;
                combatHudUI?.ShowRunEndSummaryOverlay(
                    LocalizationManager.Get("res_defeat"),
                    false,
                    summary,
                    relicManager != null ? relicManager.OwnedRelics : null,
                    LocalizationManager.Get("res_replay"),
                    StartNewRun,
                    ReturnToMainMenu);
            }

            OnRunStateChanged?.Invoke();
        }

        private void ShowMap()
        {
            mapUI?.Show(
                _mapNodes,
                _currentNodeId,
                _currentHp,
                MaxHp,
                unlockedSpells,
                IsNodeSelectable,
                SelectNode,
                ActiveAscensionLevel);
            relicHudBar?.SetVisible(true);
            AudioManager.Instance?.PlayMusic(MusicTrack.MenuAndMap);
        }

        private void SetCombatVisible(bool visible)
        {
            if (combatWorldRoot != null)
            {
                combatWorldRoot.SetActive(visible);
            }

            if (battleBackground != null)
            {
                battleBackground.SetActive(visible);
            }

            if (drawingAreaCanvas != null)
            {
                drawingAreaCanvas.SetActive(visible);
            }

            if (combatHudCanvas != null)
            {
                combatHudCanvas.SetActive(visible);
            }

            if (debugCanvas != null)
            {
                debugCanvas.SetActive(visible);
            }

            if (drawingPad != null)
            {
                if (!visible)
                {
                    drawingPad.CancelCurrentGesture();
                }

                drawingPad.enabled = visible;
            }
        }

        private MapNode GetNodeById(int nodeId)
        {
            for (int i = 0; i < _mapNodes.Count; i++)
            {
                if (_mapNodes[i].id == nodeId)
                {
                    return _mapNodes[i];
                }
            }

            return null;
        }

        private List<SpellData> GetLockedSpells()
        {
            List<SpellData> locked = new List<SpellData>();
            if (allSpells == null)
            {
                return locked;
            }

            for (int i = 0; i < allSpells.Count; i++)
            {
                SpellData spell = allSpells[i];
                if (spell != null && !unlockedSpells.Contains(spell))
                {
                    locked.Add(spell);
                }
            }

            return locked;
        }
    }
}
