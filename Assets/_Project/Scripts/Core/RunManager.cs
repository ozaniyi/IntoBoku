using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Map;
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
        [SerializeField, Min(1)] private int chestFallbackHealAmount = 25;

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
        [SerializeField] private DojoPracticeController dojoPracticeController;

        public int MaxHp => maxHp;
        public int CurrentHp => _currentHp;
        public int CurrentNodeId => _currentNodeId;
        public bool IsRunActive => _isRunActive;
        public IReadOnlyList<MapNode> CurrentMap => _mapNodes;

        public event Action OnRunStateChanged;

        private readonly List<MapNode> _mapNodes = new List<MapNode>();
        private int _currentHp;
        private int _currentNodeId = -1;
        private MapNode _activeNode;
        private bool _isRunActive;

        private void Awake()
        {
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
                ReturnToMainMenu();
            }
            else
            {
                StartNewRun();
            }
        }

        /// <summary>
        /// Cleanly ends any active run/combat, restores Time.timeScale = 1f, and displays the Main Menu.
        /// </summary>
        public void ReturnToMainMenu()
        {
            _isRunActive = false;
            Time.timeScale = 1f;

            pauseMenuUI?.SetPauseAvailable(false);
            dojoPracticeController?.ForceCloseSilent();
            spellCodexUI?.Hide();
            mapUI?.Hide();
            chestPanelUI?.Hide();
            restPanelUI?.Hide();
            combatHudUI?.HideResultOverlay();
            SetCombatVisible(false);

            mainMenuUI?.Show(StartNewRun, OpenCodexFromMainMenu, OpenDojoFromMainMenu);
            OnRunStateChanged?.Invoke();
        }

        public void OpenDojoFromMainMenu()
        {
            _isRunActive = false;
            Time.timeScale = 1f;

            mainMenuUI?.Hide();
            spellCodexUI?.Hide();
            mapUI?.Hide();
            chestPanelUI?.Hide();
            restPanelUI?.Hide();
            pauseMenuUI?.ForceCloseWithoutRestoringPad();
            pauseMenuUI?.SetPauseAvailable(false);
            combatHudUI?.HideResultOverlay();

            dojoPracticeController?.OpenSetup(allSpells, CollectAvailableEnemies(), ReturnToMainMenu);
        }

        private List<EnemyData> CollectAvailableEnemies()
        {
            List<EnemyData> list = new List<EnemyData>();
            if (enemyPool.fastEnemy != null && !list.Contains(enemyPool.fastEnemy)) list.Add(enemyPool.fastEnemy);
            if (enemyPool.armoredEnemy != null && !list.Contains(enemyPool.armoredEnemy)) list.Add(enemyPool.armoredEnemy);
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

            _currentHp = maxHp;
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

            mapUI?.Hide();
            chestPanelUI?.Hide();
            restPanelUI?.Hide();

            switch (target.nodeType)
            {
                case MapNodeType.Combat:
                case MapNodeType.Boss:
                    EnterCombatNode(target);
                    break;

                case MapNodeType.Chest:
                    EnterChestNode();
                    break;

                case MapNodeType.Rest:
                    EnterRestNode();
                    break;
            }

            OnRunStateChanged?.Invoke();
        }

        private void EnterCombatNode(MapNode node)
        {
            SetCombatVisible(true);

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

            combatController?.StartEncounter(node.assignedEnemy, _currentHp);
        }

        private void EnterChestNode()
        {
            SetCombatVisible(false);
            List<SpellData> lockedSpells = GetLockedSpells();

            if (lockedSpells.Count > 0)
            {
                SpellData randomReward = lockedSpells[UnityEngine.Random.Range(0, lockedSpells.Count)];
                chestPanelUI?.ShowSpellReward(randomReward, () => ClaimChestSpell(randomReward));
            }
            else
            {
                chestPanelUI?.ShowFallbackHealReward(chestFallbackHealAmount, ClaimChestFallbackHeal);
            }
        }

        private void EnterRestNode()
        {
            SetCombatVisible(false);
            restPanelUI?.Show(_currentHp, maxHp, restHealAmount, ConfirmRestHeal);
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
            _currentHp = Mathf.Min(maxHp, _currentHp + chestFallbackHealAmount);
            chestPanelUI?.Hide();
            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        public void ConfirmRestHeal()
        {
            _currentHp = Mathf.Min(maxHp, _currentHp + restHealAmount);
            restPanelUI?.Hide();
            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        public void ReturnToMapAfterCombat()
        {
            combatHudUI?.HideResultOverlay();
            SetCombatVisible(false);
            ShowMap();
            OnRunStateChanged?.Invoke();
        }

        private void HandleCombatEnded(CombatState finalState)
        {
            if (combatController != null)
            {
                _currentHp = Mathf.Clamp(combatController.CurrentPlayerHp, 0, maxHp);
            }

            if (finalState == CombatState.Victory)
            {
                bool isBoss = _activeNode != null && _activeNode.nodeType == MapNodeType.Boss;
                if (isBoss)
                {
                    combatHudUI?.ShowCustomResultOverlay(
                        "KOŞU ZAFERİ!",
                        true,
                        "Yeni Koşu",
                        StartNewRun);
                }
                else
                {
                    combatHudUI?.ShowCustomResultOverlay(
                        "ZAFER!",
                        true,
                        "Haritaya Dön",
                        ReturnToMapAfterCombat);
                }
            }
            else
            {
                combatHudUI?.ShowCustomResultOverlay(
                    "YENİLGİ",
                    false,
                    "Yeni Koşu",
                    StartNewRun);
            }

            OnRunStateChanged?.Invoke();
        }

        private void ShowMap()
        {
            mapUI?.Show(
                _mapNodes,
                _currentNodeId,
                _currentHp,
                maxHp,
                unlockedSpells,
                IsNodeSelectable,
                SelectNode);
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
