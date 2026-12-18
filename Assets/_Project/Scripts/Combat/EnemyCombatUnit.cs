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
        public float HpNormalized => maxHp > 0 ? Mathf.Clamp01((float)_currentHp / maxHp) : 0f;
        public int AttackDamage => attackDamage;
        public float AttackInterval => attackInterval;
        public int FlatArmor => _currentData != null ? Mathf.Max(0, _currentData.flatArmor) : 0;
        public bool IsDead => _currentHp <= 0;
        public bool IsPoisoned => _poisonRemaining > 0f;
        public bool IsEnraged => _isEnraged;
        public float AttackProgress => attackInterval > 0f ? Mathf.Clamp01(_attackTimer / attackInterval) : 0f;
        public bool IsTelegraphing => _isCombatActive && !IsDead && AttackProgress >= telegraphThreshold;
        public bool IsAttackTimerPaused { get; set; }

        public event Action<EnemyData> OnEnemyInitialized;
        public event Action<int, int> OnHealthChanged;
        public event Action<int, bool, bool> OnDamaged;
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

        private float _recoilTimer;
        private float _recoilDuration;
        private float _recoilDistance;
        private float _recoilDirX;

        private float _lungeTimer;
        private float _lungeDuration;
        private float _lungeDistance;

        private bool _usesCustomSprite;
        private Sprite _placeholderSprite;
        private Material _originalMaterial;
        private Material _solidFlashMaterial;
        private float _idleAnimTimer;
        private float _attackSpriteTimer;
        private float _hurtSpriteTimer;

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

            if (!_isCombatActive || IsDead)
            {
                ApplyCombinedTransform();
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
                return;
            }

            float speedMultiplier = (_isEnraged && _currentData != null)
                ? Mathf.Max(1f, _currentData.enrageSpeedMultiplier)
                : 1f;

            _attackTimer += Time.deltaTime * speedMultiplier;
            if (_attackTimer >= attackInterval)
            {
                _attackTimer = 0f;
                ApplyCombinedTransform();
                ApplyCurrentVisualColor();
                OnAttackProgressChanged?.Invoke(0f);
                OnAttackTriggered?.Invoke(attackDamage);
            }
            else
            {
                OnAttackProgressChanged?.Invoke(AttackProgress);
                ApplyCombinedTransform();
                if (IsTelegraphing)
                {
                    ApplyCurrentVisualColor();
                }
            }
        }

        /// <summary>
        /// Loads stats, armor, enrage settings, and pixel art or placeholder visuals from an EnemyData asset.
        /// </summary>
        public void Initialize(EnemyData data)
        {
            CaptureBaseTransform();
            _currentData = data;
            _idleAnimTimer = 0f;
            _attackSpriteTimer = 0f;
            _hurtSpriteTimer = 0f;

            if (data != null)
            {
                maxHp = Mathf.Max(1, data.maxHp);
                attackInterval = Mathf.Max(0.1f, data.attackInterval);
                attackDamage = Mathf.Max(1, data.attackDamage);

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
            _recoilTimer = 0f;
            _lungeTimer = 0f;
            _idleAnimTimer = 0f;
            _attackSpriteTimer = 0f;
            _hurtSpriteTimer = 0f;
            _poisonDamagePerTick = 0;
            _poisonRemaining = 0f;
            _poisonTickAccumulator = 0f;
            _isEnraged = false;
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

            bool wasMitigatedByArmor = !ignoreArmor && FlatArmor > 0;
            int effectiveDamage = wasMitigatedByArmor
                ? Mathf.Max(1, amount - FlatArmor)
                : amount;

            _currentHp = Mathf.Max(0, _currentHp - effectiveDamage);
            TriggerHitFlash();
            CheckEnrageTrigger();
            OnDamaged?.Invoke(effectiveDamage, ignoreArmor, wasMitigatedByArmor);
            OnHealthChanged?.Invoke(_currentHp, maxHp);

            if (_currentHp <= 0)
            {
                _isCombatActive = false;
                _hitFlashTimer = 0f;
                RestoreOriginalMaterial();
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

            if (_usesCustomSprite && _currentData != null && _currentData.attackSprite != null)
            {
                _attackSpriteTimer = 0.25f;
                ApplyActiveSprite();
            }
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
