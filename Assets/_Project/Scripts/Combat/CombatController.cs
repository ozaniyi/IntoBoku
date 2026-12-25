using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core;
using Game.Recognition;
using Game.Relics;
using Game.Run;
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
        [SerializeField] private RelicManager relicManager;

        [Header("Player Stats")]
        [SerializeField, Min(1)] private int maxPlayerHp = 100;

        [Header("Perfect Draw & Flow Combo")]
        [SerializeField, Range(0.65f, 0.99f)] private float perfectScoreThreshold = 0.85f;
        [SerializeField, Range(0f, 1f)] private float perfectBonusMultiplier = 0.20f;

        [Header("Test Encounter Roster (Keys 1-4 or Next Enemy button)")]
        public List<EnemyData> testEnemies = new List<EnemyData>();
        [SerializeField] private int startingEnemyIndex = 0;
        [SerializeField] private bool isManagedByRun = false;

        public int MaxPlayerHp => maxPlayerHp;
        public int CurrentPlayerHp => _currentPlayerHp;
        public int ShieldCharges => _shieldCharges;
        public int BonusShieldPoints => _bonusShieldPoints;
        public int CurrentCombo => _currentCombo;
        public int FocusTier { get; private set; }
        public int RunAttackDamageBonus => _runAttackDamageBonus;
        public int ActiveAscensionLevel => _isPracticeMode ? 0 : _activeAscensionLevel;
        public bool LastCastWasPerfect { get; private set; }
        public CombatState State => _state;
        public EnemyCombatUnit Enemy => enemy;
        public EnemyData CurrentEnemyData => _currentEnemyData;
        public int CurrentEnemyIndex => _currentEnemyIndex;
        public bool IsManagedByRun => isManagedByRun;
        public bool IsPracticeMode => _isPracticeMode;

        public event Action<int, int> OnPlayerHealthChanged;
        public event Action<int> OnShieldChanged;
        public event Action<int, int> OnShieldDetailedChanged;
        public event Action<int, float> OnComboChanged;
        public event Action<SpellData> OnSpellCast;
        public event Action<SpellData, bool> OnSpellResolved;
        public event Action<SpellData, float, bool, int> OnSpellCastDetailed;
        public event Action<int> OnPlayerHealed;
        public event Action<int> OnPlayerDamaged;
        public event Action OnPlayerBlockedAttack;
        public event Action<string, Color> OnRelicCustomFeedback;
        public event Action<EnemyData> OnEncounterStarted;
        public event Action<CombatState> OnCombatEnded;
        public event Action OnCombatRestarted;
        public event Action OnPracticeEnemyDefeated;
        public event Action OnPracticePlayerDepleted;

        private int _currentPlayerHp;
        private int _shieldCharges;
        private int _bonusShieldPoints;
        private int _consecutiveSuccessDraws;
        private int _currentCombo;
        private int _runAttackDamageBonus;
        private int _activeAscensionLevel;
        private bool _calmMindUsedThisCombat;
        private readonly HashSet<string> _upgradedSpellIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private CombatState _state = CombatState.Active;
        private EnemyData _currentEnemyData;
        private int _currentEnemyIndex;
        private bool _isPracticeMode;

        private bool RelicsActive => !_isPracticeMode && relicManager != null;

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

            if (relicManager == null)
            {
                relicManager = FindFirstObjectByType<RelicManager>(FindObjectsInactive.Include);
            }

            _currentPlayerHp = maxPlayerHp;
            _shieldCharges = 0;
            _bonusShieldPoints = 0;
            _consecutiveSuccessDraws = 0;
            _currentCombo = 0;
            FocusTier = 0;
            _calmMindUsedThisCombat = false;
            LastCastWasPerfect = false;
            _state = CombatState.Active;
        }

        private void OnEnable()
        {
            if (drawingPad != null)
            {
                drawingPad.OnSpellRecognized += HandleSpellRecognized;
                drawingPad.OnSpellFailed += HandleSpellFailedForRelics;
            }

            if (enemy != null)
            {
                enemy.OnAttackTriggered += HandleEnemyAttack;
                enemy.OnShieldAbsorbed += HandleEnemyShieldAbsorbedForRelics;
                enemy.OnDied += HandleEnemyDied;
            }
        }

        private void OnDisable()
        {
            if (drawingPad != null)
            {
                drawingPad.OnSpellRecognized -= HandleSpellRecognized;
                drawingPad.OnSpellFailed -= HandleSpellFailedForRelics;
            }

            if (enemy != null)
            {
                enemy.OnAttackTriggered -= HandleEnemyAttack;
                enemy.OnShieldAbsorbed -= HandleEnemyShieldAbsorbedForRelics;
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
            if (enabled)
            {
                _activeAscensionLevel = 0;
            }
        }

        public void SetActiveAscensionLevel(int level)
        {
            _activeAscensionLevel = _isPracticeMode ? 0 : Mathf.Clamp(level, 0, RunStatsTracker.MaxAscensionLevel);
        }

        /// <summary>
        /// Updates the player's max HP for the active run (e.g., permanent Max HP bonuses from Shrines).
        /// </summary>
        public void SetMaxPlayerHp(int newMaxHp)
        {
            maxPlayerHp = Mathf.Max(1, newMaxHp);
            _currentPlayerHp = Mathf.Clamp(_currentPlayerHp, 0, maxPlayerHp);
            OnPlayerHealthChanged?.Invoke(_currentPlayerHp, maxPlayerHp);
        }

        /// <summary>
        /// Sets the persistent flat attack damage bonus earned during the active run (e.g., Campfire Sharpen).
        /// Ignored automatically while in Dojo practice mode.
        /// </summary>
        public void SetRunAttackDamageBonus(int bonus)
        {
            _runAttackDamageBonus = Mathf.Max(0, bonus);
        }

        public bool IsSpellUpgraded(SpellData spell)
        {
            return !_isPracticeMode &&
                   spell != null &&
                   !string.IsNullOrEmpty(spell.spellId) &&
                   _upgradedSpellIds.Contains(spell.spellId);
        }

        public void SetUpgradedSpellIds(IEnumerable<string> ids)
        {
            _upgradedSpellIds.Clear();
            if (ids == null) return;
            foreach (string id in ids)
            {
                if (!string.IsNullOrEmpty(id)) _upgradedSpellIds.Add(id);
            }
        }

        public void ClearUpgradedSpells()
        {
            _upgradedSpellIds.Clear();
        }

        /// <summary>
        /// Restores player HP to full and clears shields during endless Dojo practice without interrupting drawing.
        /// </summary>
        public void RestorePlayerFullInPractice()
        {
            _currentPlayerHp = maxPlayerHp;
            _shieldCharges = 0;
            _bonusShieldPoints = 0;
            OnPlayerHealthChanged?.Invoke(_currentPlayerHp, maxPlayerHp);
            OnShieldChanged?.Invoke(_shieldCharges);
            OnShieldDetailedChanged?.Invoke(_shieldCharges, _bonusShieldPoints);
        }

        public void ResetCombo()
        {
            if (_currentCombo != 0 || FocusTier != 0)
            {
                _currentCombo = 0;
                FocusTier = 0;
                OnComboChanged?.Invoke(0, 0f);
            }
        }

        public static float GetComboBonusMultiplier(int combo)
        {
            if (combo >= 8) return 0.30f;
            if (combo >= 5) return 0.20f;
            if (combo >= 3) return 0.10f;
            return 0f;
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
            StartEncounter(enemyData, maxPlayerHp, isElite: false);
        }

        /// <summary>
        /// Starts a combat encounter against enemyData preserving the player's current run HP,
        /// with optional runtime Elite scaling (+35% HP, +20% Damage).
        /// </summary>
        public void StartEncounter(EnemyData enemyData, int startingPlayerHp, bool isElite = false)
        {
            _currentEnemyData = enemyData;
            _state = CombatState.Active;
            _currentPlayerHp = Mathf.Clamp(startingPlayerHp, 1, maxPlayerHp);
            _shieldCharges = 0;
            _bonusShieldPoints = 0;
            _consecutiveSuccessDraws = 0;
            _currentCombo = 0;
            FocusTier = 0;
            _calmMindUsedThisCombat = false;
            LastCastWasPerfect = false;

            if (RelicsActive && relicManager.HasRelic(RelicId.InkArmor))
            {
                _bonusShieldPoints += 12;
                relicManager.NotifyTriggered(RelicId.InkArmor);
            }

            cooldownManager?.ResetAll();

            if (enemy != null)
            {
                if (enemyData != null)
                {
                    float hpMult = _isPracticeMode ? 1f : RunStatsTracker.GetEnemyHpMultiplier(_activeAscensionLevel);
                    float dmgMult = _isPracticeMode ? 1f : RunStatsTracker.GetEnemyDamageMultiplier(_activeAscensionLevel);
                    enemy.Initialize(enemyData, isElite, hpMult, dmgMult);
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
            OnShieldDetailedChanged?.Invoke(_shieldCharges, _bonusShieldPoints);
            OnComboChanged?.Invoke(0, 0f);
            OnEncounterStarted?.Invoke(_currentEnemyData);
            OnCombatRestarted?.Invoke();

            // Kızıl Fırça (CrimsonBrush): Start normal combat with 10 opening damage & Flow x1
            // Skipped in Dojo (RelicsActive == false) and during Tutorial (enemy.IsAttackTimerPaused == true)
            if (RelicsActive &&
                relicManager.HasRelic(RelicId.CrimsonBrush) &&
                enemy != null &&
                !enemy.IsAttackTimerPaused &&
                !enemy.IsDead)
            {
                _currentCombo = 1;
                OnComboChanged?.Invoke(_currentCombo, GetComboBonusMultiplier(_currentCombo));
                relicManager.NotifyTriggered(RelicId.CrimsonBrush);
                enemy.TakeDamage(10);
            }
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
            bool triggerSharpBrush = false;

            _currentCombo++;
            bool isPerfect = result.Score >= perfectScoreThreshold;
            LastCastWasPerfect = isPerfect;

            // Kanji Focus Combo: +1 Focus (max 3, +10% per tier up to +30%) on accurate draws (>= 75% or Perfect)
            if (isPerfect || result.Score >= 0.75f)
            {
                FocusTier = Mathf.Min(3, FocusTier + 1);
            }
            else
            {
                FocusTier = 0;
            }

            float comboBonus = Mathf.Max(GetComboBonusMultiplier(_currentCombo), FocusTier * 0.10f);
            float perfectBonus = isPerfect ? perfectBonusMultiplier : 0f;
            float drawMasteryMultiplier = 1f + comboBonus + perfectBonus;

            if (RelicsActive && relicManager.HasRelic(RelicId.SharpBrush))
            {
                _consecutiveSuccessDraws++;
                if (_consecutiveSuccessDraws >= 3)
                {
                    triggerSharpBrush = true;
                    _consecutiveSuccessDraws = 0;
                }
            }

            switch (spell.spellType)
            {
                case SpellType.Attack:
                    enemy?.TakeDamage(ApplyDamageModifiers(spell, spell.damage, triggerSharpBrush, drawMasteryMultiplier));
                    break;

                case SpellType.Shield:
                    _shieldCharges += Mathf.Max(1, spell.shieldAmount);
                    int extraShield = 0;
                    if (RelicsActive && relicManager.HasRelic(RelicId.IronEarth))
                    {
                        extraShield += 5;
                        relicManager.NotifyTriggered(RelicId.IronEarth);
                    }

                    if (IsSpellUpgraded(spell))
                    {
                        // Toprak+ (Seviye II): +35% shield bonus
                        extraShield += Mathf.CeilToInt(Mathf.Max(10, 10 + extraShield) * 0.35f);
                    }

                    if (drawMasteryMultiplier > 1.001f)
                    {
                        int baseShieldValue = extraShield > 0 ? extraShield : 10;
                        int bonusFromDraw = Mathf.CeilToInt(baseShieldValue * (comboBonus + perfectBonus));
                        extraShield += Mathf.Max(1, bonusFromDraw);
                    }

                    if (extraShield > 0)
                    {
                        _bonusShieldPoints += extraShield;
                    }

                    OnShieldChanged?.Invoke(_shieldCharges);
                    OnShieldDetailedChanged?.Invoke(_shieldCharges, _bonusShieldPoints);
                    break;

                case SpellType.Stun:
                    if (enemy != null)
                    {
                        enemy.TakeDamage(ApplyDamageModifiers(spell, spell.damage, triggerSharpBrush, drawMasteryMultiplier));
                        if (!enemy.IsDead)
                        {
                            float pushback = IsSpellUpgraded(spell)
                                ? Mathf.Clamp01(spell.stunPushbackPercent * 1.25f)
                                : spell.stunPushbackPercent;
                            enemy.PushbackAttackTimer(pushback);
                        }
                    }
                    break;

                case SpellType.Poison:
                    if (enemy != null)
                    {
                        if (spell.damage > 0)
                        {
                            enemy.TakeDamage(ApplyDamageModifiers(spell, spell.damage, triggerSharpBrush, drawMasteryMultiplier));
                        }

                        if (!enemy.IsDead && spell.dotDamagePerTick > 0 && spell.dotDurationSeconds > 0f)
                        {
                            int dotTick = IsSpellUpgraded(spell)
                                ? Mathf.CeilToInt(spell.dotDamagePerTick * 1.30f)
                                : spell.dotDamagePerTick;
                            enemy.ApplyPoison(dotTick, spell.dotDurationSeconds);
                        }
                    }
                    break;

                case SpellType.Heal:
                    if (spell.healAmount > 0)
                    {
                        int baseHeal = IsSpellUpgraded(spell)
                            ? Mathf.CeilToInt(spell.healAmount * 1.35f)
                            : spell.healAmount;
                        int finalHeal = drawMasteryMultiplier > 1.001f
                            ? Mathf.CeilToInt(baseHeal * drawMasteryMultiplier)
                            : baseHeal;
                        int beforeHp = _currentPlayerHp;
                        _currentPlayerHp = Mathf.Min(maxPlayerHp, _currentPlayerHp + finalHeal);
                        OnPlayerHealthChanged?.Invoke(_currentPlayerHp, maxPlayerHp);
                        OnPlayerHealed?.Invoke(Mathf.Max(0, _currentPlayerHp - beforeHp));
                    }
                    break;

                case SpellType.Execute:
                    if (enemy != null)
                    {
                        triggeredExecuteBonus = enemy.HpNormalized <= spell.executeHpThreshold;
                        int baseDamage = triggeredExecuteBonus
                            ? spell.damage + spell.executeBonusDamage
                            : spell.damage;
                        int finalDamage = ApplyDamageModifiers(spell, baseDamage, triggerSharpBrush, drawMasteryMultiplier);
                        if (triggeredExecuteBonus)
                        {
                            Debug.Log($"[CombatController] EXECUTE triggered! Dealing {finalDamage} damage.");
                        }

                        enemy.TakeDamage(finalDamage);
                    }
                    break;
            }

            if (isPerfect && RelicsActive && relicManager.HasRelic(RelicId.GoldenSeal))
            {
                _bonusShieldPoints += 4;
                OnShieldChanged?.Invoke(_shieldCharges);
                OnShieldDetailedChanged?.Invoke(_shieldCharges, _bonusShieldPoints);
                relicManager.NotifyTriggered(RelicId.GoldenSeal);
                OnRelicCustomFeedback?.Invoke(LocalizationManager.Format("ft_shield_gain", 4), new Color(0.831f, 0.639f, 0.349f, 1f));
            }

            // Mürekkep Kalbi (InkHeart): At ODAK x3, every successful draw grants +5 Shield
            if (FocusTier >= 3 && RelicsActive && relicManager.HasRelic(RelicId.InkHeart))
            {
                _bonusShieldPoints += 5;
                OnShieldChanged?.Invoke(_shieldCharges);
                OnShieldDetailedChanged?.Invoke(_shieldCharges, _bonusShieldPoints);
                relicManager.NotifyTriggered(RelicId.InkHeart);
                OnRelicCustomFeedback?.Invoke(LocalizationManager.Format("ft_shield_gain", 5), new Color(0.831f, 0.639f, 0.349f, 1f));
            }

            OnComboChanged?.Invoke(_currentCombo, comboBonus);
            OnSpellCast?.Invoke(spell);
            OnSpellResolved?.Invoke(spell, triggeredExecuteBonus);
            OnSpellCastDetailed?.Invoke(spell, result.Score, isPerfect, _currentCombo);
        }

        private void HandleSpellFailedForRelics(RecognitionResult result)
        {
            _consecutiveSuccessDraws = 0;

            if (RelicsActive &&
                relicManager.HasRelic(RelicId.CalmMind) &&
                !_calmMindUsedThisCombat &&
                _currentCombo > 0)
            {
                _calmMindUsedThisCombat = true;
                relicManager.NotifyTriggered(RelicId.CalmMind);
                OnRelicCustomFeedback?.Invoke(LocalizationManager.Get("ft_flow_saved"), new Color(0.831f, 0.639f, 0.349f, 1f));
                return;
            }

            ResetCombo();
        }

        private void HandleEnemyShieldAbsorbedForRelics(int absorbed, bool shieldBroken)
        {
            if (!shieldBroken || _state != CombatState.Active || !RelicsActive)
            {
                return;
            }

            // Kırık Mührün Yankısı (BrokenSealEcho): On shield break, +18 bonus dmg & +1 Focus
            if (relicManager.HasRelic(RelicId.BrokenSealEcho))
            {
                FocusTier = Mathf.Min(3, FocusTier + 1);
                float bonus = Mathf.Max(GetComboBonusMultiplier(_currentCombo), FocusTier * 0.10f);
                OnComboChanged?.Invoke(_currentCombo, bonus);
                relicManager.NotifyTriggered(RelicId.BrokenSealEcho);
                OnRelicCustomFeedback?.Invoke(LocalizationManager.Get("ft_echo"), new Color(0.831f, 0.639f, 0.349f, 1f));

                if (enemy != null && !enemy.IsDead)
                {
                    enemy.TakeDamage(18, ignoreArmor: true);
                }
            }
        }

        private int ApplyDamageModifiers(SpellData spell, int baseDamage, bool triggerSharpBrush, float drawMasteryMultiplier)
        {
            if (baseDamage <= 0 || spell == null)
            {
                return baseDamage;
            }

            int modified = baseDamage;

            // Seviye II (+) Kanji Upgrade scaling
            if (IsSpellUpgraded(spell))
            {
                float upgradeMult = spell.spellType == SpellType.Stun ? 1.25f : 1.30f;
                modified = Mathf.CeilToInt(modified * upgradeMult);
            }

            // Campfire Ink Sharpening (+N flat damage to all damaging spells in normal runs only)
            if (!_isPracticeMode && _runAttackDamageBonus > 0)
            {
                modified += _runAttackDamageBonus;
            }

            if (RelicsActive)
            {
                // Usta Kesik: 一 (Kesik) +3 flat damage
                if (spell.spellId == "kesik" && relicManager.HasRelic(RelicId.MasterSlash))
                {
                    modified += 3;
                    relicManager.NotifyTriggered(RelicId.MasterSlash);
                }

                // Yıldırım Mührü: 下 (Bastır) +10 flat damage
                if ((spell.spellId == "bastir" || spell.spellType == SpellType.Stun) && relicManager.HasRelic(RelicId.ThunderSeal))
                {
                    modified += 10;
                    relicManager.NotifyTriggered(RelicId.ThunderSeal);
                }

                // Kor Mühür: 火 (Alev) +30% damage
                if (spell.spellId == "alev" && relicManager.HasRelic(RelicId.EmberSeal))
                {
                    modified = Mathf.RoundToInt(modified * 1.30f);
                    relicManager.NotifyTriggered(RelicId.EmberSeal);
                }

                // Kızıl Kıvılcım (CrimsonSpark): Alev & Zehir +25% dmg, Perfect draws +6 bonus dmg
                if (relicManager.HasRelic(RelicId.CrimsonSpark))
                {
                    bool triggeredSpark = false;
                    if (spell.spellId == "alev" || spell.spellId == "zehir" || spell.spellType == SpellType.Poison)
                    {
                        modified = Mathf.RoundToInt(modified * 1.25f);
                        triggeredSpark = true;
                    }

                    if (LastCastWasPerfect)
                    {
                        modified += 6;
                        triggeredSpark = true;
                    }

                    if (triggeredSpark)
                    {
                        relicManager.NotifyTriggered(RelicId.CrimsonSpark);
                    }
                }

                // Keskin Fırça: Every 3rd consecutive draw +35% damage
                if (triggerSharpBrush)
                {
                    modified = Mathf.RoundToInt(modified * 1.35f);
                    relicManager.NotifyTriggered(RelicId.SharpBrush);
                }

                // Sarsılmaz İrade: Below 40% HP, all damaging spells +25% damage
                if (_currentPlayerHp < maxPlayerHp * 0.40f && relicManager.HasRelic(RelicId.UnbreakableWill))
                {
                    modified = Mathf.RoundToInt(modified * 1.25f);
                    relicManager.NotifyTriggered(RelicId.UnbreakableWill);
                }
            }

            // Apply Perfect Draw (+20%) + Flow Combo (+10%/+20%/+30%) with CeilToInt so small values feel rewarding
            if (drawMasteryMultiplier > 1.001f)
            {
                modified = Mathf.CeilToInt(modified * drawMasteryMultiplier);
            }

            return modified;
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
                OnShieldDetailedChanged?.Invoke(_shieldCharges, _bonusShieldPoints);
                OnPlayerBlockedAttack?.Invoke();
                Debug.Log($"[CombatController] Shield blocked {damage} damage! Remaining shields: {_shieldCharges}");
                return;
            }

            if (_bonusShieldPoints > 0)
            {
                int absorbed = Mathf.Min(_bonusShieldPoints, damage);
                _bonusShieldPoints -= absorbed;
                damage -= absorbed;
                OnShieldChanged?.Invoke(_shieldCharges);
                OnShieldDetailedChanged?.Invoke(_shieldCharges, _bonusShieldPoints);

                if (damage <= 0)
                {
                    OnPlayerBlockedAttack?.Invoke();
                    return;
                }
            }

            _currentPlayerHp = Mathf.Max(0, _currentPlayerHp - damage);
            if (FocusTier > 0)
            {
                FocusTier = 0;
                OnComboChanged?.Invoke(_currentCombo, GetComboBonusMultiplier(_currentCombo));
            }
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
            ResetCombo();
            enemy?.SetCombatActive(false);

            if (drawingPad != null)
            {
                drawingPad.CancelCurrentGesture();
                drawingPad.enabled = false;
            }

            if (finalState == CombatState.Victory && RelicsActive && relicManager.HasRelic(RelicId.BloodCalligraphy))
            {
                int beforeHp = _currentPlayerHp;
                _currentPlayerHp = Mathf.Min(maxPlayerHp, _currentPlayerHp + 10);
                OnPlayerHealthChanged?.Invoke(_currentPlayerHp, maxPlayerHp);
                if (_currentPlayerHp > beforeHp)
                {
                    OnPlayerHealed?.Invoke(_currentPlayerHp - beforeHp);
                }
                relicManager.NotifyTriggered(RelicId.BloodCalligraphy);
            }

            Debug.Log($"[CombatController] Combat ended: {finalState}");
            OnCombatEnded?.Invoke(finalState);
        }
    }
}
