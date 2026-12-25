using System;
using System.Collections;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Data-driven enemy combatant supporting EnemyData initialization, flat armor mitigation,
    /// armor-ignoring poison DoT, 80% attack telegraph pulse/shake, and Boss enrage.
    /// </summary>
    public class EnemyCombatUnit : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private EnemyData defaultEnemyData;

        [Header("Fallback Stats (used if no EnemyData assigned)")]
        [SerializeField, Min(1)] private int maxHp = 100;
        [SerializeField, Min(0.1f)] private float attackInterval = 4.0f;
        [SerializeField, Min(1)] private int attackDamage = 15;

        [Header("Visual Feedback")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color baseColor = new Color(0.42f, 0.11f, 0.11f, 1f);
        [SerializeField] private Color poisonTintColor = new Color(0.28f, 0.48f, 0.22f, 1f);
        [SerializeField] private Color enrageTintColor = new Color(0.58f, 0.04f, 0.12f, 1f);
        [SerializeField] private Color phaseTwoTintColor = new Color(0.702f, 0.149f, 0.118f, 1f); // #B3261E
        [SerializeField] private Color telegraphTintColor = new Color(0.95f, 0.22f, 0.18f, 1f);
        [SerializeField] private Color hitFlashColor = new Color(0.988f, 0.973f, 0.918f, 1f); // #FCF8EA
        [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.08f;
        [SerializeField, Min(0.1f)] private float poisonTickInterval = 1.0f;

        [Header("Telegraph Settings")]
        [SerializeField, Range(0.5f, 0.99f)] private float telegraphThreshold = 0.80f;
        [SerializeField] private float telegraphScaleBoost = 0.08f;
        [SerializeField] private float telegraphShakeAmplitude = 0.09f;

        public EnemyData CurrentData => _currentData;
        public string EnemyName => _currentData != null && !string.IsNullOrEmpty(_currentData.enemyName)
            ? _currentData.enemyName
            : "Düşman";
        public int MaxHp => maxHp;
        public int CurrentHp => _currentHp;
        public int CurrentShield => _currentShield;
        public bool IsElite => _isElite;
        public float HpNormalized => maxHp > 0 ? Mathf.Clamp01((float)_currentHp / maxHp) : 0f;
        public int AttackDamage => attackDamage;
        public int CurrentEffectiveAttackDamage
        {
            get
            {
                float dmg = attackDamage;
                if (_nextAttackIsHeavyStrike && _currentData != null && _currentData.hasIronShieldCycle)
                {
                    dmg = Mathf.Max(1, _currentData.ironShieldFollowupHeavyDamage);
                    if (_isElite) dmg *= 1.20f;
                    dmg *= _externalDamageMultiplier;
                }

                if (_isPhaseTwoActive && _currentData != null)
                {
                    dmg *= Mathf.Max(1f, _currentData.secondPhaseDamageMultiplier);
                }

                return Mathf.Max(1, Mathf.RoundToInt(dmg));
            }
        }
        public bool IsNextActionIronShield => _currentData != null &&
                                              _currentData.hasIronShieldCycle &&
                                              ((_actionCount + 1) % Mathf.Max(2, _currentData.ironShieldEveryNActions) == 0);
        public bool IsNextActionHeavyStrike => _nextAttackIsHeavyStrike && !IsNextActionIronShield;
        public int CurrentEffectiveIronShieldAmount
        {
            get
            {
                if (_currentData == null) return 16;
                float s = Mathf.Max(1, _currentData.ironShieldAmount);
                if (_isElite) s *= 1.20f;
                return Mathf.Max(1, Mathf.RoundToInt(s));
            }
        }
        public bool IsNextActionMultiHit => _currentData != null &&
                                            _currentData.hasMultiHitCycle &&
                                            ((_actionCount + 1) % Mathf.Max(2, _currentData.multiHitEveryNActions) == 0);
        public int CurrentMultiHitCount => _currentData != null ? Mathf.Max(2, _currentData.multiHitCount) : 2;
        public int CurrentEffectiveMultiHitDamage
        {
            get
            {
                float dmg = _currentData != null ? Mathf.Max(1, _currentData.multiHitDamagePerHit) : 7f;
                if (_isElite) dmg *= 1.20f;
                dmg *= _externalDamageMultiplier;
                if (_isPhaseTwoActive && _currentData != null) dmg *= Mathf.Max(1f, _currentData.secondPhaseDamageMultiplier);
                return Mathf.Max(1, Mathf.RoundToInt(dmg));
            }
        }
        public float AttackInterval => attackInterval;
        public int FlatArmor => _currentData != null ? Mathf.Max(0, _currentData.flatArmor) : 0;
        public bool IsDead => _currentHp <= 0;
        public bool IsPoisoned => _poisonRemaining > 0f;
        public bool IsEnraged => _isEnraged;
        public bool IsPhaseTwoActive => _isPhaseTwoActive;
        public bool IsNextActionRitual => _currentData != null &&
                                          _currentData.hasRitualCycle &&
                                          ((_actionCount + 1) % Mathf.Max(2, _currentData.ritualEveryNActions) == 0);
        public float AttackProgress => attackInterval > 0f ? Mathf.Clamp01(_attackTimer / attackInterval) : 0f;
        public bool IsTelegraphing => _isCombatActive && !IsDead && AttackProgress >= telegraphThreshold;
        public bool IsAttackTimerPaused { get; set; }

        public event Action<EnemyData> OnEnemyInitialized;
        public event Action<int, int> OnHealthChanged;
        public event Action<int> OnShieldChanged;
        public event Action<int, bool, bool> OnDamaged;
        public event Action<float> OnAttackProgressChanged;
        public event Action<int> OnAttackTriggered;
        public event Action<int, int> OnRitualPerformed;
        public event Action<int> OnIronShieldPerformed;
        public event Action<int, bool> OnShieldAbsorbed;
        public event Action OnIntentChanged;
        public event Action<bool> OnPoisonStateChanged;
        public event Action<bool> OnEnrageStateChanged;
        public event Action<string> OnSecondPhaseEntered;
        public event Action OnDied;

        private EnemyData _currentData;
        private int _currentHp;
        private int _currentShield;
        private int _actionCount;
        private bool _isElite;
        private float _externalDamageMultiplier = 1f;
        private bool _nextAttackIsHeavyStrike;
        private Coroutine _multiHitRoutine;
        private float _attackTimer;
        private float _hitFlashTimer;
        private int _poisonDamagePerTick;
        private float _poisonRemaining;
        private float _poisonTickAccumulator;
        private bool _isEnraged;
        private bool _isPhaseTwoActive;
        private bool _isCombatActive = true;

        private float _recoilTimer;
        private float _recoilDuration;
        private float _recoilDistance;
        private float _recoilDirX;

        private float _lungeTimer;
        private float _lungeDuration;
        private float _lungeDistance;

        private float _deathDissolveTimer;
        private const float DeathDissolveDuration = 0.28f;

        private bool _usesCustomSprite;
        private Sprite _placeholderSprite;
        private Material _originalMaterial;
        private Material _solidFlashMaterial;
        private float _idleAnimTimer;
        private float _attackSpriteTimer;
        private float _hurtSpriteTimer;
        private Coroutine _attackAnimRoutine;
        private Sprite _activeAttackAnimFrame;

        private Vector3 _anchorPosition;
        private Vector3 _basePosition;
        private Vector3 _baseScale;
        private bool _baseTransformCaptured;

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            CaptureBaseTransform();
            SetupFlashMaterial();

            if (defaultEnemyData != null)
            {
                Initialize(defaultEnemyData);
            }
            else
            {
                ResetUnit();
            }
        }

        private void OnDisable()
        {
            StopMultiHitRoutine();
            StopAttackAnimRoutine();
            RestoreOriginalMaterial();
        }

        private void OnDestroy()
        {
            RestoreOriginalMaterial();
            if (_solidFlashMaterial != null)
            {
                Destroy(_solidFlashMaterial);
                _solidFlashMaterial = null;
            }
        }

        private void Update()
        {
            UpdateHitFlash();
            UpdateMotionTimers();
            UpdateSpriteAnimation();
            UpdateDeathDissolve();

            if (!_isCombatActive || IsDead)
            {
                if (_deathDissolveTimer <= 0f)
                {
                    ApplyCombinedTransform();
                }
                return;
            }

            UpdatePoison();
            if (IsDead)
            {
                ApplyCombinedTransform();
                return;
            }

            if (IsAttackTimerPaused)
            {
                ApplyCombinedTransform();
                if (_isPhaseTwoActive) ApplyCurrentVisualColor();
                return;
            }

            float speedMultiplier = 1f;
            if (_isEnraged && _currentData != null)
            {
                speedMultiplier *= Mathf.Max(1f, _currentData.enrageSpeedMultiplier);
            }

            if (_isPhaseTwoActive && _currentData != null)
            {
                speedMultiplier *= Mathf.Max(1f, _currentData.secondPhaseSpeedMultiplier);
            }

            _attackTimer += Time.deltaTime * speedMultiplier;
            if (_attackTimer >= attackInterval)
            {
                _attackTimer = 0f;
                bool performRitual = IsNextActionRitual;
                bool performIronShield = !performRitual && IsNextActionIronShield;
                bool performMultiHit = !performRitual && !performIronShield && IsNextActionMultiHit;
                _actionCount++;

                ApplyCombinedTransform();
                ApplyCurrentVisualColor();
                OnAttackProgressChanged?.Invoke(0f);

                if (performRitual && _currentData != null)
                {
                    int shieldGain = Mathf.Max(0, _currentData.ritualShieldAmount);
                    int healGain = Mathf.Max(0, _currentData.ritualHealAmount);
                    if (shieldGain > 0) AddShield(shieldGain);
                    if (healGain > 0) Heal(healGain);
                    PlayShieldAnimation();
                    OnRitualPerformed?.Invoke(shieldGain, healGain);
                }
                else if (performIronShield && _currentData != null)
                {
                    int shieldGain = CurrentEffectiveIronShieldAmount;
                    AddShield(shieldGain);
                    _nextAttackIsHeavyStrike = true;
                    PlayShieldAnimation();
                    OnIronShieldPerformed?.Invoke(shieldGain);
                }
                else if (performMultiHit && _currentData != null)
                {
                    StopMultiHitRoutine();
                    _multiHitRoutine = StartCoroutine(PerformMultiHitRoutine(
                        CurrentMultiHitCount,
                        CurrentEffectiveMultiHitDamage,
                        Mathf.Max(0.05f, _currentData.multiHitInterval)));
                }
                else
                {
                    int finalDmg = CurrentEffectiveAttackDamage;
                    _nextAttackIsHeavyStrike = false;
                    OnAttackTriggered?.Invoke(finalDmg);
                }

                OnIntentChanged?.Invoke();
            }
            else
            {
                OnAttackProgressChanged?.Invoke(AttackProgress);
                ApplyCombinedTransform();
                if (IsTelegraphing || _isPhaseTwoActive)
                {
                    ApplyCurrentVisualColor();
                }
            }
        }

        /// <summary>
        /// Loads stats, optional runtime Elite scaling (+35% HP, +20% Attack without mutating the asset),
        /// armor, enrage/phase2, and pixel art visuals from an EnemyData asset.
        /// </summary>
        public void Initialize(EnemyData data, bool isElite = false, float hpMultiplier = 1f, float damageMultiplier = 1f)
        {
            CaptureBaseTransform();
            StopMultiHitRoutine();
            StopAttackAnimRoutine();
            _currentData = data;
            _isElite = isElite;
            _externalDamageMultiplier = Mathf.Max(0.1f, damageMultiplier);
            _idleAnimTimer = 0f;
            _attackSpriteTimer = 0f;
            _hurtSpriteTimer = 0f;

            if (data != null)
            {
                float totalHpMult = (isElite ? 1.35f : 1f) * Mathf.Max(0.1f, hpMultiplier);
                float totalDmgMult = (isElite ? 1.20f : 1f) * _externalDamageMultiplier;
                maxHp = Mathf.Max(1, Mathf.RoundToInt(data.maxHp * totalHpMult));
                attackInterval = Mathf.Max(0.1f, data.attackInterval);
                attackDamage = Mathf.Max(1, Mathf.RoundToInt(data.attackDamage * totalDmgMult));

                if (data.HasCustomSprites)
                {
                    _usesCustomSprite = true;
                    baseColor = Color.white;
                    float scale = Mathf.Max(1f, data.spriteScale);
                    _baseScale = new Vector3(scale, scale, 1f);
                    _basePosition = _anchorPosition + new Vector3(data.spriteOffset.x, data.spriteOffset.y, 0f);
                }
                else
                {
                    _usesCustomSprite = false;
                    baseColor = data.placeholderColor;
                    _basePosition = _anchorPosition;
                    if (data.placeholderScale.x > 0f && data.placeholderScale.y > 0f)
                    {
                        _baseScale = new Vector3(data.placeholderScale.x, data.placeholderScale.y, 1f);
                    }
                }
            }
            else
            {
                _usesCustomSprite = false;
                _basePosition = _anchorPosition;
            }

            ResetUnit();
            OnEnemyInitialized?.Invoke(_currentData);
        }

        public void SetCombatActive(bool active)
        {
            _isCombatActive = active;
            if (!active)
            {
                StopMultiHitRoutine();
                StopAttackAnimRoutine();
                ResetTelegraphTransform();
            }
        }

        public void ResetUnit()
        {
            CaptureBaseTransform();
            StopMultiHitRoutine();
            StopAttackAnimRoutine();

            bool wasPoisoned = _poisonRemaining > 0f;
            bool wasEnraged = _isEnraged;

            _currentHp = maxHp;
            _currentShield = 0;
            _actionCount = 0;
            _nextAttackIsHeavyStrike = false;
            _attackTimer = 0f;
            _hitFlashTimer = 0f;
            _recoilTimer = 0f;
            _lungeTimer = 0f;
            _deathDissolveTimer = 0f;
            _idleAnimTimer = 0f;
            _attackSpriteTimer = 0f;
            _hurtSpriteTimer = 0f;
            _poisonDamagePerTick = 0;
            _poisonRemaining = 0f;
            _poisonTickAccumulator = 0f;
            _isEnraged = false;
            _isPhaseTwoActive = false;
            _isCombatActive = true;
            IsAttackTimerPaused = false;

            ResetTelegraphTransform();
            ApplyActiveSprite();
            ApplyCurrentVisualColor();

            if (wasPoisoned)
            {
                OnPoisonStateChanged?.Invoke(false);
            }

            if (wasEnraged)
            {
                OnEnrageStateChanged?.Invoke(false);
            }

            OnHealthChanged?.Invoke(_currentHp, maxHp);
            OnShieldChanged?.Invoke(_currentShield);
            OnAttackProgressChanged?.Invoke(0f);
            OnIntentChanged?.Invoke();
        }

        /// <summary>
        /// Applies damage to the enemy. Direct attacks are reduced by flatArmor (minimum 1 damage)
        /// unless ignoreArmor is true (e.g. Poison DoT ticks).
        /// </summary>
        public void TakeDamage(int amount, bool ignoreArmor = false)
        {
            if (IsDead || amount <= 0)
            {
                return;
            }

            bool wasMitigatedByArmor = !ignoreArmor && FlatArmor > 0;
            int effectiveDamage = wasMitigatedByArmor
                ? Mathf.Max(1, amount - FlatArmor)
                : amount;

            int remainingDamage = effectiveDamage;
            bool shieldBroken = false;
            if (_currentShield > 0 && !ignoreArmor)
            {
                int absorbed = Mathf.Min(_currentShield, remainingDamage);
                _currentShield -= absorbed;
                remainingDamage -= absorbed;
                shieldBroken = _currentShield == 0;
                OnShieldChanged?.Invoke(_currentShield);
                OnShieldAbsorbed?.Invoke(absorbed, shieldBroken);
            }

            _currentHp = Mathf.Max(0, _currentHp - remainingDamage);
            TriggerHitFlash();
            if (shieldBroken && _currentHp > 0)
            {
                // Tactical Shield Break reward: push back enemy attack timer by 40%
                PushbackAttackTimer(0.40f);
            }
            CheckEnrageTrigger();
            CheckSecondPhaseTrigger();
            OnDamaged?.Invoke(effectiveDamage, ignoreArmor, wasMitigatedByArmor);
            OnHealthChanged?.Invoke(_currentHp, maxHp);

            if (_currentHp <= 0)
            {
                _isCombatActive = false;
                _hitFlashTimer = 0f;
                _deathDissolveTimer = DeathDissolveDuration;
                StopAttackAnimRoutine();
                RestoreOriginalMaterial();
                ResetTelegraphTransform();
                ClearPoisonInternal();
                OnDied?.Invoke();
            }
        }

        public void AddShield(int amount)
        {
            if (IsDead || amount <= 0)
            {
                return;
            }

            _currentShield += amount;
            OnShieldChanged?.Invoke(_currentShield);
        }

        public void Heal(int amount)
        {
            if (IsDead || amount <= 0)
            {
                return;
            }

            _currentHp = Mathf.Min(maxHp, _currentHp + amount);
            OnHealthChanged?.Invoke(_currentHp, maxHp);
        }

        /// <summary>
        /// Applies or refreshes a poison DoT effect dealing armor-ignoring damage every second.
        /// </summary>
        public void ApplyPoison(int damagePerTick, float durationSeconds)
        {
            if (IsDead || damagePerTick <= 0 || durationSeconds <= 0f)
            {
                return;
            }

            bool wasPoisoned = _poisonRemaining > 0f;
            _poisonDamagePerTick = damagePerTick;
            _poisonRemaining = durationSeconds;
            if (!wasPoisoned)
            {
                _poisonTickAccumulator = 0f;
            }

            ApplyCurrentVisualColor();

            if (!wasPoisoned)
            {
                OnPoisonStateChanged?.Invoke(true);
            }
        }

        /// <summary>
        /// Pushes the enemy attack progress bar backward by a fraction (0..1) of the attack interval,
        /// clamped at 0.
        /// </summary>
        public void PushbackAttackTimer(float percent)
        {
            if (IsDead || percent <= 0f)
            {
                return;
            }

            float reduction = attackInterval * Mathf.Clamp01(percent);
            _attackTimer = Mathf.Max(0f, _attackTimer - reduction);

            if (!IsTelegraphing)
            {
                ResetTelegraphTransform();
                ApplyCurrentVisualColor();
            }

            OnAttackProgressChanged?.Invoke(AttackProgress);
        }

        private IEnumerator PerformMultiHitRoutine(int hitCount, int damagePerHit, float interval)
        {
            for (int i = 0; i < hitCount; i++)
            {
                if (IsDead || !_isCombatActive)
                {
                    break;
                }

                OnAttackTriggered?.Invoke(damagePerHit);
                if (i < hitCount - 1)
                {
                    yield return new WaitForSeconds(interval);
                }
            }

            _multiHitRoutine = null;
        }

        private void StopMultiHitRoutine()
        {
            if (_multiHitRoutine != null)
            {
                StopCoroutine(_multiHitRoutine);
                _multiHitRoutine = null;
            }
        }

        private void CheckEnrageTrigger()
        {
            if (_isEnraged || IsDead || _currentData == null || !_currentData.hasEnrage)
            {
                return;
            }

            if (HpNormalized <= _currentData.enrageHpThreshold)
            {
                _isEnraged = true;
                ApplyCurrentVisualColor();
                OnEnrageStateChanged?.Invoke(true);
                Debug.Log($"[EnemyCombatUnit] {EnemyName} ÖFKELENDİ! Saldırı hızı x{_currentData.enrageSpeedMultiplier:0.0}");
            }
        }

        private void CheckSecondPhaseTrigger()
        {
            if (_isPhaseTwoActive || IsDead || _currentData == null || !_currentData.hasSecondPhase)
            {
                return;
            }

            if (HpNormalized <= _currentData.secondPhaseHpThreshold)
            {
                _isPhaseTwoActive = true;
                if (_currentData.secondPhaseShieldBonus > 0)
                {
                    AddShield(_currentData.secondPhaseShieldBonus);
                }

                ApplyCurrentVisualColor();
                string title = string.IsNullOrEmpty(_currentData.secondPhaseAnnouncement)
                    ? "FAZ II: KIZIL ÖFKE"
                    : _currentData.secondPhaseAnnouncement;
                OnSecondPhaseEntered?.Invoke(title);
                OnIntentChanged?.Invoke();
                Debug.Log($"[EnemyCombatUnit] {EnemyName} -> {title}!");
            }
        }

        private void UpdatePoison()
        {
            if (_poisonRemaining <= 0f)
            {
                return;
            }

            float dt = Time.deltaTime;
            _poisonRemaining -= dt;
            _poisonTickAccumulator += dt;

            while (_poisonTickAccumulator >= poisonTickInterval && !IsDead)
            {
                _poisonTickAccumulator -= poisonTickInterval;
                TakeDamage(_poisonDamagePerTick, ignoreArmor: true);
            }

            if (_poisonRemaining <= 0f && !IsDead)
            {
                ClearPoisonInternal();
            }
        }

        /// <summary>
        /// Triggers a brief upward/sideways recoil shake and optional hurtSprite override (0.18s) when struck.
        /// </summary>
        public void TriggerRecoil(float distance = 0.32f, float duration = 0.14f)
        {
            _recoilDistance = distance;
            _recoilDuration = Mathf.Max(0.02f, duration);
            _recoilTimer = _recoilDuration;
            _recoilDirX = UnityEngine.Random.value < 0.5f ? -1f : 1f;

            if (_usesCustomSprite && _currentData != null && _currentData.hurtSprite != null)
            {
                _hurtSpriteTimer = 0.18f;
                ApplyActiveSprite();
            }
        }

        /// <summary>
        /// Triggers a quick downward lunge toward the player and optional attackSprite override (0.25s).
        /// </summary>
        public void TriggerAttackLunge(float distance = 0.85f, float duration = 0.22f)
        {
            _lungeDistance = distance;
            _lungeDuration = Mathf.Max(0.05f, duration);
            _lungeTimer = _lungeDuration;

            if (_usesCustomSprite && _currentData != null)
            {
                if (_currentData.HasAttackFrames)
                {
                    StopAttackAnimRoutine();
                    _attackSpriteTimer = 0f;
                    if (isActiveAndEnabled)
                    {
                        _attackAnimRoutine = StartCoroutine(PlayAttackFramesRoutine(
                            _currentData.attackFrames,
                            _currentData.attackFrameDuration));
                    }
                }
                else if (_currentData.attackSprite != null)
                {
                    StopAttackAnimRoutine();
                    _attackSpriteTimer = 0.25f;
                    ApplyActiveSprite();
                }
            }
        }

        /// <summary>
        /// Plays the optional 3-frame shield-casting animation (e.g., Demir Keşiş / Gölge Rahip)
        /// and smoothly returns to the Idle loop without triggering attackFrames.
        /// Null/empty safe for enemies without shieldFrames.
        /// </summary>
        public void PlayShieldAnimation()
        {
            if (_usesCustomSprite && _currentData != null && _currentData.HasShieldFrames)
            {
                StopAttackAnimRoutine();
                _attackSpriteTimer = 0f;
                if (isActiveAndEnabled)
                {
                    _attackAnimRoutine = StartCoroutine(PlayAttackFramesRoutine(
                        _currentData.shieldFrames,
                        _currentData.shieldFrameDuration));
                }
            }
        }

        private void StopAttackAnimRoutine()
        {
            if (_attackAnimRoutine != null)
            {
                StopCoroutine(_attackAnimRoutine);
                _attackAnimRoutine = null;
            }

            _activeAttackAnimFrame = null;
        }

        private System.Collections.IEnumerator PlayAttackFramesRoutine(Sprite[] frames, float frameDuration)
        {
            float dur = Mathf.Max(0.02f, frameDuration);
            for (int i = 0; i < frames.Length; i++)
            {
                if (IsDead || !_usesCustomSprite)
                {
                    break;
                }

                if (frames[i] != null)
                {
                    _activeAttackAnimFrame = frames[i];
                    ApplyActiveSprite();
                }

                yield return new WaitForSeconds(dur);
            }

            _activeAttackAnimFrame = null;
            _attackAnimRoutine = null;
            ApplyActiveSprite();
        }

        private void UpdateSpriteAnimation()
        {
            if (!_usesCustomSprite || _currentData == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_hurtSpriteTimer > 0f)
            {
                _hurtSpriteTimer = Mathf.Max(0f, _hurtSpriteTimer - dt);
            }

            if (_attackSpriteTimer > 0f)
            {
                _attackSpriteTimer = Mathf.Max(0f, _attackSpriteTimer - dt);
            }

            if (!IsDead && _currentData.idleFrames != null && _currentData.idleFrames.Length > 1)
            {
                float rate = Mathf.Max(0.1f, _currentData.idleFrameRate);
                _idleAnimTimer += dt * rate;
            }

            ApplyActiveSprite();
        }

        private void ApplyActiveSprite()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            if (!_usesCustomSprite || _currentData == null)
            {
                if (_placeholderSprite != null && spriteRenderer.sprite != _placeholderSprite)
                {
                    spriteRenderer.sprite = _placeholderSprite;
                }

                return;
            }

            if (_hurtSpriteTimer > 0f && _currentData.hurtSprite != null)
            {
                spriteRenderer.sprite = _currentData.hurtSprite;
                return;
            }

            if (_activeAttackAnimFrame != null)
            {
                spriteRenderer.sprite = _activeAttackAnimFrame;
                return;
            }

            if (_attackSpriteTimer > 0f && _currentData.attackSprite != null)
            {
                spriteRenderer.sprite = _currentData.attackSprite;
                return;
            }

            Sprite[] frames = _currentData.idleFrames;
            if (frames != null && frames.Length > 0)
            {
                int idx = Mathf.FloorToInt(_idleAnimTimer) % frames.Length;
                if (idx < 0) idx = 0;

                Sprite target = frames[idx];
                if (target == null)
                {
                    for (int i = 0; i < frames.Length; i++)
                    {
                        if (frames[i] != null)
                        {
                            target = frames[i];
                            break;
                        }
                    }
                }

                if (target != null)
                {
                    spriteRenderer.sprite = target;
                }
            }
        }

        private void UpdateDeathDissolve()
        {
            if (_deathDissolveTimer <= 0f || spriteRenderer == null)
            {
                return;
            }

            _deathDissolveTimer = Mathf.Max(0f, _deathDissolveTimer - Time.unscaledDeltaTime);
            float t = 1f - (_deathDissolveTimer / DeathDissolveDuration);

            // Fade to transparent deep ink while compressing cleanly
            Color inkColor = new Color(0.094f, 0.078f, 0.110f, 1f - t);
            spriteRenderer.color = Color.Lerp(baseColor, inkColor, Mathf.Clamp01(t * 1.4f));
            Color c = spriteRenderer.color;
            c.a = Mathf.Lerp(1f, 0f, t * t);
            spriteRenderer.color = c;

            if (_baseTransformCaptured)
            {
                float sx = Mathf.Lerp(1f, 1.15f, t);
                float sy = Mathf.Lerp(1f, 0.55f, t);
                transform.localScale = new Vector3(_baseScale.x * sx, _baseScale.y * sy, _baseScale.z);
            }
        }

        private void UpdateMotionTimers()
        {
            if (_recoilTimer > 0f)
            {
                _recoilTimer = Mathf.Max(0f, _recoilTimer - Time.deltaTime);
            }

            if (_lungeTimer > 0f)
            {
                _lungeTimer = Mathf.Max(0f, _lungeTimer - Time.deltaTime);
            }
        }

        private void ApplyCombinedTransform()
        {
            if (!_baseTransformCaptured)
            {
                return;
            }

            Vector3 offset = Vector3.zero;
            float scaleX = 1f;
            float scaleY = 1f;

            if (IsTelegraphing)
            {
                float t = Mathf.InverseLerp(telegraphThreshold, 1f, AttackProgress);
                float teleScale = 1f + telegraphScaleBoost * (0.5f + 0.5f * Mathf.Sin(Time.time * 26f)) + (0.04f * t);
                scaleX *= teleScale;
                scaleY *= teleScale;
                offset.x += Mathf.Sin(Time.time * 52f) * telegraphShakeAmplitude * (0.5f + 0.5f * t);
                offset.y += Mathf.Cos(Time.time * 44f) * telegraphShakeAmplitude * 0.45f;
            }

            if (_recoilTimer > 0f && _recoilDuration > 0f)
            {
                float norm = _recoilTimer / _recoilDuration; // 1 -> 0
                float squash = Mathf.Sin(norm * Mathf.PI);
                scaleX *= Mathf.Lerp(1f, 1.07f, squash);
                scaleY *= Mathf.Lerp(1f, 0.93f, squash);
                offset.x += Mathf.Sin(norm * Mathf.PI * 5f) * _recoilDistance * _recoilDirX;
                offset.y += squash * _recoilDistance * 0.25f;
            }

            if (_lungeTimer > 0f && _lungeDuration > 0f)
            {
                float progress = 1f - (_lungeTimer / _lungeDuration); // 0 -> 1
                float curve = Mathf.Sin(progress * Mathf.PI);
                offset.y -= curve * _lungeDistance;
                float lungeScale = 1f + 0.08f * curve;
                scaleX *= lungeScale;
                scaleY *= lungeScale;
            }

            if (_isPhaseTwoActive && !IsDead)
            {
                float phasePulse = 1.06f + 0.02f * Mathf.Sin(Time.unscaledTime * 5.2f);
                scaleX *= phasePulse;
                scaleY *= phasePulse;
            }

            transform.position = _basePosition + offset;
            transform.localScale = new Vector3(_baseScale.x * scaleX, _baseScale.y * scaleY, _baseScale.z);
        }

        private void ResetTelegraphTransform()
        {
            if (!_baseTransformCaptured)
            {
                return;
            }

            _recoilTimer = 0f;
            _lungeTimer = 0f;
            transform.position = _basePosition;
            transform.localScale = _baseScale;
        }

        private void CaptureBaseTransform()
        {
            if (_baseTransformCaptured)
            {
                return;
            }

            _anchorPosition = transform.position;
            _basePosition = _anchorPosition;
            _baseScale = transform.localScale;
            if (spriteRenderer != null)
            {
                _placeholderSprite = spriteRenderer.sprite;
            }

            _baseTransformCaptured = true;
        }

        private void ClearPoisonInternal()
        {
            bool wasPoisoned = _poisonRemaining > 0f;
            _poisonDamagePerTick = 0;
            _poisonRemaining = 0f;
            _poisonTickAccumulator = 0f;
            ApplyCurrentVisualColor();

            if (wasPoisoned)
            {
                OnPoisonStateChanged?.Invoke(false);
            }
        }

        private void TriggerHitFlash()
        {
            _hitFlashTimer = hitFlashDuration;
            ApplyCurrentVisualColor();
        }

        private void UpdateHitFlash()
        {
            if (_hitFlashTimer <= 0f)
            {
                return;
            }

            _hitFlashTimer -= Time.deltaTime;
            if (_hitFlashTimer <= 0f)
            {
                _hitFlashTimer = 0f;
                ApplyCurrentVisualColor();
            }
        }

        private void SetupFlashMaterial()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            _originalMaterial = spriteRenderer.sharedMaterial;
            Shader flashShader = Shader.Find("GUI/Text Shader");
            if (flashShader != null)
            {
                _solidFlashMaterial = new Material(flashShader)
                {
                    name = "Runtime_EnemySolidWhiteFlash"
                };
            }
        }

        private void RestoreOriginalMaterial()
        {
            if (spriteRenderer != null && _originalMaterial != null && spriteRenderer.sharedMaterial != _originalMaterial)
            {
                spriteRenderer.sharedMaterial = _originalMaterial;
            }
        }

        private void ApplyCurrentVisualColor()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            if (_hitFlashTimer > 0f)
            {
                if (_solidFlashMaterial != null)
                {
                    spriteRenderer.sharedMaterial = _solidFlashMaterial;
                }

                spriteRenderer.color = hitFlashColor;
                return;
            }

            RestoreOriginalMaterial();

            Color activeColor = baseColor;
            if (_isEnraged)
            {
                activeColor = Color.Lerp(baseColor, enrageTintColor, 0.72f);
            }

            if (_isPhaseTwoActive)
            {
                float pulse = 0.24f + 0.14f * (0.5f + 0.5f * Mathf.Sin(Time.time * 6.5f));
                activeColor = Color.Lerp(activeColor, phaseTwoTintColor, pulse);
            }

            if (_poisonRemaining > 0f)
            {
                activeColor = Color.Lerp(activeColor, poisonTintColor, 0.58f);
            }

            if (IsTelegraphing)
            {
                float flashWave = 0.35f + 0.35f * Mathf.Sin(Time.time * 28f);
                activeColor = Color.Lerp(activeColor, telegraphTintColor, flashWave);
            }

            spriteRenderer.color = activeColor;
        }
    }
}
