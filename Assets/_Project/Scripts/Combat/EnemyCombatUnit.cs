using System;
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
        [SerializeField] private Color telegraphTintColor = new Color(0.95f, 0.22f, 0.18f, 1f);
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.88f, 0.88f, 1f);
        [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.1f;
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
        public float HpNormalized => maxHp > 0 ? Mathf.Clamp01((float)_currentHp / maxHp) : 0f;
        public int AttackDamage => attackDamage;
        public float AttackInterval => attackInterval;
        public int FlatArmor => _currentData != null ? Mathf.Max(0, _currentData.flatArmor) : 0;
        public bool IsDead => _currentHp <= 0;
        public bool IsPoisoned => _poisonRemaining > 0f;
        public bool IsEnraged => _isEnraged;
        public float AttackProgress => attackInterval > 0f ? Mathf.Clamp01(_attackTimer / attackInterval) : 0f;
        public bool IsTelegraphing => _isCombatActive && !IsDead && AttackProgress >= telegraphThreshold;

        public event Action<EnemyData> OnEnemyInitialized;
        public event Action<int, int> OnHealthChanged;
        public event Action<float> OnAttackProgressChanged;
        public event Action<int> OnAttackTriggered;
        public event Action<bool> OnPoisonStateChanged;
        public event Action<bool> OnEnrageStateChanged;
        public event Action OnDied;

        private EnemyData _currentData;
        private int _currentHp;
        private float _attackTimer;
        private float _hitFlashTimer;
        private int _poisonDamagePerTick;
        private float _poisonRemaining;
        private float _poisonTickAccumulator;
        private bool _isEnraged;
        private bool _isCombatActive = true;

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

            if (defaultEnemyData != null)
            {
                Initialize(defaultEnemyData);
            }
            else
            {
                ResetUnit();
            }
        }

        private void Update()
        {
            UpdateHitFlash();

            if (!_isCombatActive || IsDead)
            {
                ResetTelegraphTransform();
                return;
            }

            UpdatePoison();
            if (IsDead)
            {
                ResetTelegraphTransform();
                return;
            }

            float speedMultiplier = (_isEnraged && _currentData != null)
                ? Mathf.Max(1f, _currentData.enrageSpeedMultiplier)
                : 1f;

            _attackTimer += Time.deltaTime * speedMultiplier;
            if (_attackTimer >= attackInterval)
            {
                _attackTimer = 0f;
                ResetTelegraphTransform();
                ApplyCurrentVisualColor();
                OnAttackProgressChanged?.Invoke(0f);
                OnAttackTriggered?.Invoke(attackDamage);
            }
            else
            {
                OnAttackProgressChanged?.Invoke(AttackProgress);
                UpdateTelegraphVisuals();
            }
        }

        /// <summary>
        /// Loads stats, armor, enrage settings, and placeholder visuals from an EnemyData asset.
        /// </summary>
        public void Initialize(EnemyData data)
        {
            CaptureBaseTransform();
            _currentData = data;

            if (data != null)
            {
                maxHp = Mathf.Max(1, data.maxHp);
                attackInterval = Mathf.Max(0.1f, data.attackInterval);
                attackDamage = Mathf.Max(1, data.attackDamage);
                baseColor = data.placeholderColor;

                if (data.placeholderScale.x > 0f && data.placeholderScale.y > 0f)
                {
                    _baseScale = new Vector3(data.placeholderScale.x, data.placeholderScale.y, 1f);
                }
            }

            ResetUnit();
            OnEnemyInitialized?.Invoke(_currentData);
        }

        public void SetCombatActive(bool active)
        {
            _isCombatActive = active;
            if (!active)
            {
                ResetTelegraphTransform();
            }
        }

        public void ResetUnit()
        {
            CaptureBaseTransform();

            bool wasPoisoned = _poisonRemaining > 0f;
            bool wasEnraged = _isEnraged;

            _currentHp = maxHp;
            _attackTimer = 0f;
            _hitFlashTimer = 0f;
            _poisonDamagePerTick = 0;
            _poisonRemaining = 0f;
            _poisonTickAccumulator = 0f;
            _isEnraged = false;
            _isCombatActive = true;

            ResetTelegraphTransform();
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
            OnAttackProgressChanged?.Invoke(0f);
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

            int effectiveDamage = (!ignoreArmor && FlatArmor > 0)
                ? Mathf.Max(1, amount - FlatArmor)
                : amount;

            _currentHp = Mathf.Max(0, _currentHp - effectiveDamage);
            TriggerHitFlash();
            CheckEnrageTrigger();
            OnHealthChanged?.Invoke(_currentHp, maxHp);

            if (_currentHp <= 0)
            {
                _isCombatActive = false;
                ResetTelegraphTransform();
                ClearPoisonInternal();
                OnDied?.Invoke();
            }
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

        private void UpdateTelegraphVisuals()
        {
            if (!IsTelegraphing)
            {
                ResetTelegraphTransform();
                return;
            }

            float t = Mathf.InverseLerp(telegraphThreshold, 1f, AttackProgress);
            float pulse = 1f + telegraphScaleBoost * (0.5f + 0.5f * Mathf.Sin(Time.time * 26f)) + (0.04f * t);
            transform.localScale = new Vector3(_baseScale.x * pulse, _baseScale.y * pulse, _baseScale.z);

            float shakeX = Mathf.Sin(Time.time * 52f) * telegraphShakeAmplitude * (0.5f + 0.5f * t);
            float shakeY = Mathf.Cos(Time.time * 44f) * telegraphShakeAmplitude * 0.45f;
            transform.position = _basePosition + new Vector3(shakeX, shakeY, 0f);

            ApplyCurrentVisualColor();
        }

        private void ResetTelegraphTransform()
        {
            if (!_baseTransformCaptured)
            {
                return;
            }

            transform.position = _basePosition;
            transform.localScale = _baseScale;
        }

        private void CaptureBaseTransform()
        {
            if (_baseTransformCaptured)
            {
                return;
            }

            _basePosition = transform.position;
            _baseScale = transform.localScale;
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

        private void ApplyCurrentVisualColor()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            if (_hitFlashTimer > 0f)
            {
                spriteRenderer.color = hitFlashColor;
                return;
            }

            Color activeColor = baseColor;
            if (_isEnraged)
            {
                activeColor = Color.Lerp(baseColor, enrageTintColor, 0.72f);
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
