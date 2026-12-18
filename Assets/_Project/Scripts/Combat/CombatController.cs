using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Recognition;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Combat
{
    public enum CombatState
    {
        Active,
        Victory,
        Defeat
    }

    /// <summary>
    /// Orchestrates the core combat loop: encounter loading, player HP/shields,
    /// spell resolution from DrawingPad, cooldown gating, enemy attacks, and Victory/Defeat states.
    /// </summary>
    public class CombatController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private SpellCooldownManager cooldownManager;
        [SerializeField] private EnemyCombatUnit enemy;

        [Header("Player Stats")]
        [SerializeField, Min(1)] private int maxPlayerHp = 100;

        [Header("Test Encounter Roster (Keys 1-4 or Next Enemy button)")]
        public List<EnemyData> testEnemies = new List<EnemyData>();
        [SerializeField] private int startingEnemyIndex = 0;
        [SerializeField] private bool isManagedByRun = false;

        public int MaxPlayerHp => maxPlayerHp;
        public int CurrentPlayerHp => _currentPlayerHp;
        public int ShieldCharges => _shieldCharges;
        public CombatState State => _state;
        public EnemyCombatUnit Enemy => enemy;
        public EnemyData CurrentEnemyData => _currentEnemyData;
        public int CurrentEnemyIndex => _currentEnemyIndex;
        public bool IsManagedByRun => isManagedByRun;
        public bool IsPracticeMode => _isPracticeMode;

        public event Action<int, int> OnPlayerHealthChanged;
        public event Action<int> OnShieldChanged;
        public event Action<SpellData> OnSpellCast;
        public event Action<SpellData, bool> OnSpellResolved;
        public event Action<int> OnPlayerHealed;
        public event Action<int> OnPlayerDamaged;
        public event Action OnPlayerBlockedAttack;
        public event Action<EnemyData> OnEncounterStarted;
        public event Action<CombatState> OnCombatEnded;
        public event Action OnCombatRestarted;
        public event Action OnPracticeEnemyDefeated;
        public event Action OnPracticePlayerDepleted;

        private int _currentPlayerHp;
        private int _shieldCharges;
        private CombatState _state = CombatState.Active;
        private EnemyData _currentEnemyData;
        private int _currentEnemyIndex;
        private bool _isPracticeMode;

        private void Awake()
        {
            if (drawingPad == null)
            {
                drawingPad = FindFirstObjectByType<DrawingPad>();
            }

            if (cooldownManager == null)
            {
                cooldownManager = GetComponent<SpellCooldownManager>();
                if (cooldownManager == null)
                {
                    cooldownManager = FindFirstObjectByType<SpellCooldownManager>();
                }
            }

            if (enemy == null)
            {
                enemy = FindFirstObjectByType<EnemyCombatUnit>();
            }

            _currentPlayerHp = maxPlayerHp;
            _shieldCharges = 0;
            _state = CombatState.Active;
        }

        private void OnEnable()
        {
            if (drawingPad != null)
            {
                drawingPad.OnSpellRecognized += HandleSpellRecognized;
            }

            if (enemy != null)
            {
                enemy.OnAttackTriggered += HandleEnemyAttack;
                enemy.OnDied += HandleEnemyDied;
            }
        }

        private void OnDisable()
        {
            if (drawingPad != null)
            {
                drawingPad.OnSpellRecognized -= HandleSpellRecognized;
            }

            if (enemy != null)
            {
                enemy.OnAttackTriggered -= HandleEnemyAttack;
                enemy.OnDied -= HandleEnemyDied;
            }
        }

        private void Start()
        {
            if (isManagedByRun)
            {
                return;
            }

            if (testEnemies != null && testEnemies.Count > 0)
            {
                SelectTestEnemy(Mathf.Clamp(startingEnemyIndex, 0, testEnemies.Count - 1));
            }
            else
            {
                OnPlayerHealthChanged?.Invoke(_currentPlayerHp, maxPlayerHp);
                OnShieldChanged?.Invoke(_shieldCharges);
            }
        }

        private void Update()
        {
            if (!isManagedByRun)
            {
                HandleDebugEnemyHotkeys();
            }
        }

        /// <summary>
        /// Toggles run-managed mode (disables standalone debug hotkeys and auto-start).
        /// </summary>
        public void SetRunManagedMode(bool managed)
        {
            isManagedByRun = managed;
        }

        /// <summary>
        /// Enables or disables endless Dojo practice mode (prevents Victory/Defeat overlays and run transitions).
        /// </summary>
        public void SetPracticeMode(bool enabled)
        {
            _isPracticeMode = enabled;
        }

        /// <summary>
        /// Restores player HP to full and clears shields during endless Dojo practice without interrupting drawing.
        /// </summary>
        public void RestorePlayerFullInPractice()
        {
            _currentPlayerHp = maxPlayerHp;
            _shieldCharges = 0;
            OnPlayerHealthChanged?.Invoke(_currentPlayerHp, maxPlayerHp);
            OnShieldChanged?.Invoke(_shieldCharges);
        }

        /// <summary>
        /// Respawns the current Dojo practice enemy cleanly with full HP and cleared status effects.
        /// </summary>
        public void RespawnEnemyInPractice(bool pauseAttackTimer)
        {
            _state = CombatState.Active;
            if (enemy != null)
            {
                if (_currentEnemyData != null)
                {
                    enemy.Initialize(_currentEnemyData);
                }
                else
                {
                    enemy.ResetUnit();
                }

                enemy.SetCombatActive(true);
                enemy.IsAttackTimerPaused = pauseAttackTimer;
            }
        }

        /// <summary>
        /// Starts a fresh combat encounter against the provided EnemyData asset with full HP.
        /// </summary>
        public void StartEncounter(EnemyData enemyData)
        {
            StartEncounter(enemyData, maxPlayerHp);
        }

        /// <summary>
        /// Starts a combat encounter against enemyData preserving the player's current run HP.
        /// </summary>
        public void StartEncounter(EnemyData enemyData, int startingPlayerHp)
        {
            _currentEnemyData = enemyData;
            _state = CombatState.Active;
            _currentPlayerHp = Mathf.Clamp(startingPlayerHp, 1, maxPlayerHp);
            _shieldCharges = 0;

            cooldownManager?.ResetAll();

            if (enemy != null)
            {
                if (enemyData != null)
                {
                    enemy.Initialize(enemyData);
                }
                else
                {
                    enemy.ResetUnit();
                }

                enemy.SetCombatActive(true);
            }

            if (drawingPad != null)
            {
                drawingPad.enabled = true;
                drawingPad.CancelCurrentGesture();
            }

            OnPlayerHealthChanged?.Invoke(_currentPlayerHp, maxPlayerHp);
            OnShieldChanged?.Invoke(_shieldCharges);
            OnEncounterStarted?.Invoke(_currentEnemyData);
            OnCombatRestarted?.Invoke();
        }

        /// <summary>
        /// Switches immediately to a specific enemy index in testEnemies.
        /// </summary>
        public void SelectTestEnemy(int index)
        {
            if (testEnemies == null || testEnemies.Count == 0)
            {
                return;
            }

            int clamped = Mathf.Clamp(index, 0, testEnemies.Count - 1);
            EnemyData target = testEnemies[clamped];
            if (target == null)
            {
                return;
            }

            _currentEnemyIndex = clamped;
            StartEncounter(target);
        }

        /// <summary>
        /// Cycles to the next enemy in testEnemies for rapid Play Mode testing.
        /// </summary>
        public void NextTestEnemy()
        {
            if (testEnemies == null || testEnemies.Count == 0)
            {
                RestartCombat();
                return;
            }

            int nextIndex = (_currentEnemyIndex + 1) % testEnemies.Count;
            SelectTestEnemy(nextIndex);
        }

        /// <summary>
        /// Resets player, current enemy, cooldowns, and drawing state for a fresh attempt.
        /// </summary>
        public void RestartCombat()
        {
            if (_currentEnemyData != null)
            {
                StartEncounter(_currentEnemyData);
                return;
            }

            if (testEnemies != null && testEnemies.Count > 0)
            {
                SelectTestEnemy(_currentEnemyIndex);
                return;
            }

            StartEncounter(null);
        }

        private void HandleDebugEnemyHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || testEnemies == null || testEnemies.Count == 0)
            {
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame && testEnemies.Count > 0) SelectTestEnemy(0);
            else if (kb.digit2Key.wasPressedThisFrame && testEnemies.Count > 1) SelectTestEnemy(1);
            else if (kb.digit3Key.wasPressedThisFrame && testEnemies.Count > 2) SelectTestEnemy(2);
            else if (kb.digit4Key.wasPressedThisFrame && testEnemies.Count > 3) SelectTestEnemy(3);
        }

        private void HandleSpellRecognized(SpellData spell, RecognitionResult result)
        {
            if (_state != CombatState.Active || spell == null)
            {
                return;
            }

            if (cooldownManager != null && !cooldownManager.TryStartCooldown(spell))
            {
                string rem = cooldownManager.GetRemainingCooldown(spell).ToString("0.0", CultureInfo.InvariantCulture);
                Debug.Log($"[CombatController] {spell.displayName} is on cooldown ({rem}s remaining).");
                return;
            }

            bool triggeredExecuteBonus = false;

            switch (spell.spellType)
            {
                case SpellType.Attack:
                    enemy?.TakeDamage(spell.damage);
                    break;

                case SpellType.Shield:
                    _shieldCharges += Mathf.Max(1, spell.shieldAmount);
                    OnShieldChanged?.Invoke(_shieldCharges);
                    break;

                case SpellType.Stun:
                    if (enemy != null)
                    {
                        enemy.TakeDamage(spell.damage);
                        if (!enemy.IsDead)
                        {
                            enemy.PushbackAttackTimer(spell.stunPushbackPercent);
                        }
                    }
                    break;

                case SpellType.Poison:
                    if (enemy != null)
                    {
                        if (spell.damage > 0)
                        {
                            enemy.TakeDamage(spell.damage);
                        }

                        if (!enemy.IsDead && spell.dotDamagePerTick > 0 && spell.dotDurationSeconds > 0f)
                        {
                            enemy.ApplyPoison(spell.dotDamagePerTick, spell.dotDurationSeconds);
                        }
                    }
                    break;

                case SpellType.Heal:
                    if (spell.healAmount > 0)
                    {
                        int beforeHp = _currentPlayerHp;
                        _currentPlayerHp = Mathf.Min(maxPlayerHp, _currentPlayerHp + spell.healAmount);
                        OnPlayerHealthChanged?.Invoke(_currentPlayerHp, maxPlayerHp);
                        OnPlayerHealed?.Invoke(Mathf.Max(0, _currentPlayerHp - beforeHp));
                    }
                    break;

                case SpellType.Execute:
                    if (enemy != null)
                    {
                        triggeredExecuteBonus = enemy.HpNormalized <= spell.executeHpThreshold;
                        int finalDamage = triggeredExecuteBonus
                            ? spell.damage + spell.executeBonusDamage
                            : spell.damage;
                        if (triggeredExecuteBonus)
                        {
                            Debug.Log($"[CombatController] EXECUTE triggered! Dealing {finalDamage} damage.");
                        }

                        enemy.TakeDamage(finalDamage);
                    }
                    break;
            }

            OnSpellCast?.Invoke(spell);
            OnSpellResolved?.Invoke(spell, triggeredExecuteBonus);
        }

        private void HandleEnemyAttack(int damage)
        {
            if (_state != CombatState.Active || damage <= 0)
            {
                return;
            }

            if (_shieldCharges > 0)
            {
                _shieldCharges--;
                OnShieldChanged?.Invoke(_shieldCharges);
                OnPlayerBlockedAttack?.Invoke();
                Debug.Log($"[CombatController] Shield blocked {damage} damage! Remaining shields: {_shieldCharges}");
                return;
            }

            _currentPlayerHp = Mathf.Max(0, _currentPlayerHp - damage);
            OnPlayerHealthChanged?.Invoke(_currentPlayerHp, maxPlayerHp);
            OnPlayerDamaged?.Invoke(damage);

            if (_currentPlayerHp <= 0)
            {
                if (_isPracticeMode)
                {
                    RestorePlayerFullInPractice();
                    OnPracticePlayerDepleted?.Invoke();
                    return;
                }

                EndCombat(CombatState.Defeat);
            }
        }

        private void HandleEnemyDied()
        {
            if (_state == CombatState.Active)
            {
                if (_isPracticeMode)
                {
                    OnPracticeEnemyDefeated?.Invoke();
                    return;
                }

                EndCombat(CombatState.Victory);
            }
        }

        private void EndCombat(CombatState finalState)
        {
            _state = finalState;
            enemy?.SetCombatActive(false);

            if (drawingPad != null)
            {
                drawingPad.CancelCurrentGesture();
                drawingPad.enabled = false;
            }

            Debug.Log($"[CombatController] Combat ended: {finalState}");
            OnCombatEnded?.Invoke(finalState);
        }
    }
}
