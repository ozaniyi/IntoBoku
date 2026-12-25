using Game.Audio;
using Game.Core;
using Game.Feedback;
using Game.Recognition;
using Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Combat
{
    /// <summary>
    /// Coordinates all combat juice and feedback via existing combat/UI events:
    /// Kanji Ink Stamp flash, enemy recoil/lunge, pixel-snapped camera shake,
    /// pixel-art particle bursts, floating combat text, and procedural SFX.
    /// </summary>
    public class CombatFeedbackController : MonoBehaviour
    {
        private const float PixelUnit = 1f / 16f; // PPU 16 pixel snap for PixelPerfectCamera

        [Header("Core References")]
        [SerializeField] private CombatController combatController;
        [SerializeField] private EnemyCombatUnit enemy;
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private SpellCooldownManager cooldownManager;
        [SerializeField] private Camera targetCamera;

        [Header("Feedback Systems")]
        [SerializeField] private FloatingTextManager floatingTextManager;
        [SerializeField] private SpellVfxController spellVfxController;
        [SerializeField] private CombatVfxController combatVfxController;
        [SerializeField] private ScreenVignetteFlash screenVignette;
        [SerializeField] private InkSplatterEffect inkSplatterEffect;
        [SerializeField] private ProceduralSfxManager sfxManager;
        [SerializeField] private ParticleSystem pixelBurstParticles;

        [Header("Kanji Ink Stamp Flash")]
        [SerializeField] private Text kanjiStampText;
        [SerializeField, Min(0.1f)] private float stampDuration = 0.35f;
        [SerializeField] private float stampStartAlpha = 0.55f;
        [SerializeField] private float stampStartScale = 0.85f;
        [SerializeField] private float stampEndScale = 1.30f;

        private Vector3 _cameraOrigin;
        private bool _cameraOriginCaptured;
        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeIntensity;

        private float _stampTimer;
        private Font _kanjiStampFont;

        private Coroutine _hitstopRoutine;
        private bool _hitstopActive;
        private int _lastFocusTierNotified;
        private const float HitstopTimeScale = 0.05f;

        private void Awake()
        {
            if (combatController == null) combatController = FindFirstObjectByType<CombatController>();
            if (enemy == null) enemy = FindFirstObjectByType<EnemyCombatUnit>(FindObjectsInactive.Include);
            if (drawingPad == null) drawingPad = FindFirstObjectByType<DrawingPad>();
            if (cooldownManager == null) cooldownManager = FindFirstObjectByType<SpellCooldownManager>();
            if (targetCamera == null) targetCamera = Camera.main;
            if (floatingTextManager == null) floatingTextManager = FindFirstObjectByType<FloatingTextManager>(FindObjectsInactive.Include);
            if (spellVfxController == null) spellVfxController = FindFirstObjectByType<SpellVfxController>(FindObjectsInactive.Include);
            if (combatVfxController == null) combatVfxController = FindFirstObjectByType<CombatVfxController>(FindObjectsInactive.Include);
            if (combatVfxController == null) combatVfxController = gameObject.AddComponent<CombatVfxController>();
            if (screenVignette == null) screenVignette = FindFirstObjectByType<ScreenVignetteFlash>(FindObjectsInactive.Include);
            if (inkSplatterEffect == null) inkSplatterEffect = FindFirstObjectByType<InkSplatterEffect>(FindObjectsInactive.Include);
            if (sfxManager == null) sfxManager = FindFirstObjectByType<ProceduralSfxManager>();

            CaptureCameraOrigin();
            InitKanjiStamp();
        }

        private void OnEnable()
        {
            if (combatController != null)
            {
                combatController.OnSpellResolved += HandleSpellResolved;
                combatController.OnSpellCastDetailed += HandleSpellCastDetailed;
                combatController.OnComboChanged += HandleComboChangedForAudio;
                combatController.OnEncounterStarted += HandleEncounterStartedForAmbience;
                combatController.OnPlayerBlockedAttack += HandlePlayerBlocked;
                combatController.OnRelicCustomFeedback += HandleRelicCustomFeedback;
                combatController.OnPlayerDamaged += HandlePlayerDamaged;
                combatController.OnPlayerHealed += HandlePlayerHealed;
                combatController.OnCombatEnded += HandleCombatEnded;
                combatController.OnCombatRestarted += HandleCombatRestarted;
            }

            if (enemy != null)
            {
                enemy.OnDamaged += HandleEnemyDamaged;
                enemy.OnAttackTriggered += HandleEnemyAttackTriggered;
                enemy.OnRitualPerformed += HandleEnemyRitualPerformed;
                enemy.OnIronShieldPerformed += HandleEnemyIronShieldPerformed;
                enemy.OnShieldAbsorbed += HandleEnemyShieldAbsorbed;
                enemy.OnSecondPhaseEntered += HandleEnemySecondPhaseEntered;
                enemy.OnDied += HandleEnemyDied;
            }

            if (cooldownManager != null)
            {
                cooldownManager.OnSpellCastBlockedByCooldown += HandleSpellBlockedByCooldown;
            }

            if (drawingPad != null)
            {
                drawingPad.OnSpellFailed += HandleSpellFailed;
            }
        }

        private void OnDisable()
        {
            if (combatController != null)
            {
                combatController.OnSpellResolved -= HandleSpellResolved;
                combatController.OnSpellCastDetailed -= HandleSpellCastDetailed;
                combatController.OnComboChanged -= HandleComboChangedForAudio;
                combatController.OnEncounterStarted -= HandleEncounterStartedForAmbience;
                combatController.OnPlayerBlockedAttack -= HandlePlayerBlocked;
                combatController.OnRelicCustomFeedback -= HandleRelicCustomFeedback;
                combatController.OnPlayerDamaged -= HandlePlayerDamaged;
                combatController.OnPlayerHealed -= HandlePlayerHealed;
                combatController.OnCombatEnded -= HandleCombatEnded;
                combatController.OnCombatRestarted -= HandleCombatRestarted;
            }

            if (enemy != null)
            {
                enemy.OnDamaged -= HandleEnemyDamaged;
                enemy.OnAttackTriggered -= HandleEnemyAttackTriggered;
                enemy.OnRitualPerformed -= HandleEnemyRitualPerformed;
                enemy.OnIronShieldPerformed -= HandleEnemyIronShieldPerformed;
                enemy.OnShieldAbsorbed -= HandleEnemyShieldAbsorbed;
                enemy.OnSecondPhaseEntered -= HandleEnemySecondPhaseEntered;
                enemy.OnDied -= HandleEnemyDied;
            }

            if (cooldownManager != null)
            {
                cooldownManager.OnSpellCastBlockedByCooldown -= HandleSpellBlockedByCooldown;
            }

            if (drawingPad != null)
            {
                drawingPad.OnSpellFailed -= HandleSpellFailed;
            }

            CancelHitstopImmediate();
            RestoreCameraPosition();
            screenVignette?.ClearImmediate();
        }

        private void Update()
        {
            UpdateCameraShake();
            UpdateKanjiStamp();
        }

        private void HandleSpellResolved(SpellData spell, bool isExecuteBonus)
        {
            if (spell == null)
            {
                return;
            }

            TriggerKanjiStamp(spell.kanjiSymbol);
            spellVfxController?.PlaySpellVfx(spell);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySpell(spell);
            }
            else
            {
                sfxManager?.PlaySpellCast(spell.spellType);
            }

            Vector3 burstPos = GetBurstPositionForSpell(spell.spellType);
            Color burstColor = GetParticleColorForSpell(spell);
            int burstCount = (spell.spellType == SpellType.Execute || spell.damage >= 35) ? 24 : 14;
            EmitPixelBurst(burstPos, burstColor, burstCount);

            switch (spell.spellType)
            {
                case SpellType.Attack:
                    TriggerCameraShake(spell.damage >= 35 ? 0.28f : 0.18f, 0.11f);
                    break;

                case SpellType.Shield:
                    floatingTextManager?.ShowPlayerShieldGain(Mathf.Max(1, spell.shieldAmount));
                    break;

                case SpellType.Stun:
                    floatingTextManager?.ShowEnemyStunned();
                    TriggerCameraShake(0.24f, 0.11f);
                    break;

                case SpellType.Poison:
                    TriggerCameraShake(0.18f, 0.11f);
                    break;

                case SpellType.Heal:
                    screenVignette?.FlashHeal();
                    break;

                case SpellType.Execute:
                    TriggerCameraShake(isExecuteBonus ? 0.48f : 0.34f, 0.22f);
                    break;
            }
        }

        private void HandleSpellCastDetailed(SpellData spell, float score, bool isPerfect, int currentCombo)
        {
            Vector2 burstScreenPos = drawingPad != null ? drawingPad.LastStrokeScreenPosition : Vector2.zero;
            inkSplatterEffect?.SpawnSpellBurst(burstScreenPos, isPerfect);

            if (isPerfect)
            {
                floatingTextManager?.ShowPerfectDraw();
                screenVignette?.FlashPerfectGold();
                AudioManager.Instance?.PlayPerfectDraw();
                HapticManager.Instance?.Perfect();
            }
            else if (spell != null && spell.spellType == SpellType.Execute)
            {
                HapticManager.Instance?.Heavy();
            }
            else
            {
                HapticManager.Instance?.Light();
            }
        }

        private void HandleEnemyDamaged(int effectiveDamage, bool isPoisonDot, bool wasArmored)
        {
            bool isPerfect = !isPoisonDot && combatController != null && combatController.LastCastWasPerfect;
            bool isHeavyOrExecute = !isPoisonDot && (effectiveDamage >= 45 || isPerfect);
            floatingTextManager?.ShowEnemyDamage(effectiveDamage, isHeavyOrExecute, isPoisonDot);

            if (isPoisonDot)
            {
                if (enemy != null)
                {
                    EmitPixelBurst(enemy.transform.position, new Color(0.23f, 0.65f, 0.28f, 1f), 8);
                }
                return;
            }

            if (enemy != null)
            {
                combatVfxController?.PlayHitSlash(enemy.transform.position, isHeavyOrExecute);
            }

            enemy?.TriggerRecoil(isHeavyOrExecute ? 0.45f : 0.30f, 0.14f);
            sfxManager?.PlayEnemyHit(wasArmored);
            HapticManager.Instance?.Medium();

            if (isHeavyOrExecute)
            {
                TriggerCameraShake(0.28f, 0.16f);
                TriggerHitstop(0.045f);
            }
            else
            {
                TriggerCameraShake(0.14f, 0.10f);
            }
        }

        private void HandleEncounterStartedForAmbience(EnemyData data)
        {
            _lastFocusTierNotified = 0;
            bool isBoss = data != null && (data.archetype == EnemyArchetype.Boss || data.hasSecondPhase);
            AudioManager.Instance?.SetAmbienceIntensity(isBoss ? AmbienceIntensity.Boss : AmbienceIntensity.Calm);
        }

        private void HandleComboChangedForAudio(int combo, float bonusMultiplier)
        {
            int focusTier = combatController != null ? combatController.FocusTier : 0;
            if (focusTier >= 2 && focusTier > _lastFocusTierNotified)
            {
                AudioManager.Instance?.PlayFocusUp(focusTier);
            }

            _lastFocusTierNotified = focusTier;
        }

        private void HandleEnemyAttackTriggered(int damage)
        {
            enemy?.TriggerAttackLunge(0.90f, 0.22f);
            AudioClip customSfx = enemy != null && enemy.CurrentData != null ? enemy.CurrentData.customAttackSfx : null;
            bool isPhaseTwo = enemy != null && enemy.IsPhaseTwoActive;
            AudioManager.Instance?.PlayEnemyAttack(customSfx, isPhaseTwo);
        }

        private void HandleEnemyRitualPerformed(int shieldAmount, int healAmount)
        {
            floatingTextManager?.ShowEnemyRitual(shieldAmount, healAmount);
            AudioManager.Instance?.PlayEnemyRitual();
            if (enemy != null)
            {
                EmitPixelBurst(enemy.transform.position, new Color(0.831f, 0.639f, 0.349f, 1f), 14);
            }
        }

        private void HandleEnemySecondPhaseEntered(string announcement)
        {
            floatingTextManager?.ShowBossPhaseTwo(announcement);
            TriggerCameraShake(0.45f, 0.26f);
            TriggerHitstop(0.06f);
            screenVignette?.FlashPlayerHurt();
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayBossPhase2();
                AudioManager.Instance.SetAmbienceIntensity(AmbienceIntensity.BossPhase2);
            }
            else
            {
                sfxManager?.PlaySpellCast(SpellType.Execute);
            }
            HapticManager.Instance?.Heavy();
            if (enemy != null)
            {
                combatVfxController?.PlayBossPhaseTransition(enemy.transform.position);
                EmitPixelBurst(enemy.transform.position, new Color(0.702f, 0.149f, 0.118f, 1f), 28);
            }
        }

        private void HandleEnemyDied()
        {
            TriggerCameraShake(0.40f, 0.22f);
            TriggerHitstop(0.06f);
            if (enemy != null)
            {
                combatVfxController?.PlayEnemyDeathDissolve(enemy.transform.position);
                EmitPixelBurst(enemy.transform.position, new Color(0.15f, 0.12f, 0.10f, 1f), 26);
            }
        }

        private void HandleEnemyIronShieldPerformed(int shieldGain)
        {
            AudioManager.Instance?.PlaySpellByType(SpellType.Shield);
            HapticManager.Instance?.Light();
            floatingTextManager?.ShowRelicFeedback(LocalizationManager.Format("ft_iron_shield", shieldGain), new Color(0.831f, 0.639f, 0.349f, 1f));
        }

        private void HandleEnemyShieldAbsorbed(int absorbed, bool shieldBroken)
        {
            if (shieldBroken)
            {
                AudioManager.Instance?.PlayShieldBreak();
            }
            else
            {
                AudioManager.Instance?.PlayShieldHit();
            }
            HapticManager.Instance?.Medium();
            if (enemy != null)
            {
                combatVfxController?.PlayShieldImpact(enemy.transform.position, shieldBroken);
            }

            if (shieldBroken)
            {
                TriggerCameraShake(0.28f, 0.16f);
                TriggerHitstop(0.05f);
            }

            floatingTextManager?.ShowEnemyShieldFeedback(absorbed, shieldBroken);
        }

        private void HandleRelicCustomFeedback(string message, Color color)
        {
            floatingTextManager?.ShowRelicFeedback(message, color);
        }

        private void HandlePlayerBlocked()
        {
            floatingTextManager?.ShowPlayerBlocked();
            screenVignette?.FlashShieldBlock();
            TriggerCameraShake(0.15f, 0.09f);
            sfxManager?.PlayShieldBlock();
            HapticManager.Instance?.Medium();
            EmitPixelBurst(new Vector3(0f, 4.5f, 0f), new Color(0.24f, 0.56f, 0.78f, 1f), 14);
        }

        private void HandlePlayerDamaged(int damage)
        {
            floatingTextManager?.ShowPlayerDamage(damage);
            screenVignette?.FlashPlayerHurt();
            sfxManager?.PlayPlayerHurt();
            HapticManager.Instance?.Heavy();
            TriggerCameraShake(0.36f, 0.20f);
        }

        private void HandlePlayerHealed(int healedAmount)
        {
            if (healedAmount > 0)
            {
                floatingTextManager?.ShowPlayerHeal(healedAmount);
            }
        }

        private void HandleSpellBlockedByCooldown(SpellData spell, float remaining)
        {
            floatingTextManager?.ShowPadCooldownWarning();
            sfxManager?.PlaySpellFail();
        }

        private void HandleSpellFailed(RecognitionResult result)
        {
            floatingTextManager?.ShowPadInvalidWarning();
            sfxManager?.PlaySpellFail();
        }

        private void HandleCombatEnded(CombatState finalState)
        {
            CancelHitstopImmediate();
            RestoreCameraPosition();
            AudioManager.Instance?.SetAmbienceIntensity(AmbienceIntensity.Calm);
            spellVfxController?.ClearAll();
            screenVignette?.ClearImmediate();
            inkSplatterEffect?.ClearAll();

            if (finalState == CombatState.Victory)
            {
                sfxManager?.PlayVictory();
            }
            else if (finalState == CombatState.Defeat)
            {
                sfxManager?.PlayDefeat();
            }
        }

        private void HandleCombatRestarted()
        {
            CancelHitstopImmediate();
            RestoreCameraPosition();
            floatingTextManager?.ClearAll();
            spellVfxController?.ClearAll();
            combatVfxController?.ClearAll();
            screenVignette?.ClearImmediate();
            inkSplatterEffect?.ClearAll();

            if (kanjiStampText != null)
            {
                _stampTimer = 0f;
                kanjiStampText.enabled = false;
            }
        }

        private void TriggerHitstop(float duration)
        {
            // Never interfere when Pause menu (Time.timeScale == 0) is active
            if (!isActiveAndEnabled || Time.timeScale <= 0f)
            {
                return;
            }

            if (_hitstopRoutine != null)
            {
                StopCoroutine(_hitstopRoutine);
                _hitstopRoutine = null;
            }

            _hitstopRoutine = StartCoroutine(HitstopRoutine(Mathf.Clamp(duration, 0.03f, 0.07f)));
        }

        private System.Collections.IEnumerator HitstopRoutine(float duration)
        {
            _hitstopActive = true;
            Time.timeScale = HitstopTimeScale;
            yield return new WaitForSecondsRealtime(duration);

            // Only restore to 1f if Pause didn't freeze Time.timeScale to 0 in the meantime
            if (_hitstopActive && Time.timeScale > 0f && Time.timeScale < 1f)
            {
                Time.timeScale = 1f;
            }

            _hitstopActive = false;
            _hitstopRoutine = null;
        }

        private void CancelHitstopImmediate()
        {
            if (_hitstopRoutine != null)
            {
                StopCoroutine(_hitstopRoutine);
                _hitstopRoutine = null;
            }

            if (_hitstopActive)
            {
                if (Time.timeScale > 0f && Time.timeScale < 1f)
                {
                    Time.timeScale = 1f;
                }
                _hitstopActive = false;
            }
        }

        private void TriggerCameraShake(float intensity, float duration)
        {
            if (!AudioManager.ScreenShakeEnabled)
            {
                return;
            }

            CaptureCameraOrigin();
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimer = Mathf.Max(_shakeTimer, _shakeDuration);
        }

        private void UpdateCameraShake()
        {
            if (_shakeTimer <= 0f || targetCamera == null || !_cameraOriginCaptured)
            {
                return;
            }

            _shakeTimer -= Time.unscaledDeltaTime;
            if (_shakeTimer <= 0f)
            {
                RestoreCameraPosition();
                return;
            }

            float decay = Mathf.Clamp01(_shakeTimer / _shakeDuration);
            float amp = _shakeIntensity * decay;

            // Snap shake offset to PPU 16 pixel grid so PixelPerfectCamera stays sharp
            float rawX = Random.Range(-amp, amp);
            float rawY = Random.Range(-amp, amp);
            float snapX = Mathf.Round(rawX / PixelUnit) * PixelUnit;
            float snapY = Mathf.Round(rawY / PixelUnit) * PixelUnit;

            targetCamera.transform.position = _cameraOrigin + new Vector3(snapX, snapY, 0f);
        }

        private void RestoreCameraPosition()
        {
            _shakeTimer = 0f;
            _shakeIntensity = 0f;
            if (targetCamera != null && _cameraOriginCaptured)
            {
                targetCamera.transform.position = _cameraOrigin;
            }
        }

        private void CaptureCameraOrigin()
        {
            if (!_cameraOriginCaptured && targetCamera != null)
            {
                _cameraOrigin = targetCamera.transform.position;
                _cameraOriginCaptured = true;
            }
        }

        private void InitKanjiStamp()
        {
            if (kanjiStampText == null)
            {
                return;
            }

            string[] candidates = { "Yu Gothic Bold", "Yu Gothic UI Bold", "Yu Gothic", "MS Gothic" };
            try
            {
                _kanjiStampFont = Font.CreateDynamicFontFromOSFont(candidates, 180);
                if (_kanjiStampFont != null)
                {
                    kanjiStampText.font = _kanjiStampFont;
                }
            }
            catch
            {
                _kanjiStampFont = null;
            }

            kanjiStampText.enabled = false;
        }

        private void TriggerKanjiStamp(string kanjiSymbol)
        {
            if (kanjiStampText == null || string.IsNullOrEmpty(kanjiSymbol))
            {
                return;
            }

            kanjiStampText.text = kanjiSymbol;
            kanjiStampText.enabled = true;
            kanjiStampText.rectTransform.localScale = new Vector3(stampStartScale, stampStartScale, 1f);

            Color c = kanjiStampText.color;
            c.a = stampStartAlpha;
            kanjiStampText.color = c;

            _stampTimer = stampDuration;
        }

        private void UpdateKanjiStamp()
        {
            if (_stampTimer <= 0f || kanjiStampText == null)
            {
                return;
            }

            _stampTimer -= Time.unscaledDeltaTime;
            if (_stampTimer <= 0f)
            {
                _stampTimer = 0f;
                kanjiStampText.enabled = false;
                return;
            }

            float progress = 1f - (_stampTimer / stampDuration);
            float scale = Mathf.Lerp(stampStartScale, stampEndScale, progress);
            kanjiStampText.rectTransform.localScale = new Vector3(scale, scale, 1f);

            Color c = kanjiStampText.color;
            c.a = Mathf.Lerp(stampStartAlpha, 0f, progress * progress);
            kanjiStampText.color = c;
        }

        private void EmitPixelBurst(Vector3 worldPos, Color color, int count)
        {
            if (pixelBurstParticles == null)
            {
                return;
            }

            pixelBurstParticles.transform.position = worldPos;
            ParticleSystem.MainModule main = pixelBurstParticles.main;
            main.startColor = color;
            pixelBurstParticles.Emit(count);
        }

        private Vector3 GetBurstPositionForSpell(SpellType type)
        {
            if (type == SpellType.Heal || type == SpellType.Shield)
            {
                return new Vector3(0f, 4.0f, 0f);
            }

            return enemy != null ? enemy.transform.position : new Vector3(0f, 7.23f, 0f);
        }

        private static Color GetParticleColorForSpell(SpellData spell)
        {
            switch (spell.spellType)
            {
                case SpellType.Attack:
                    return spell.damage >= 30
                        ? new Color(0.92f, 0.36f, 0.14f, 1f)  // Alev: orange/red
                        : new Color(0.55f, 0.12f, 0.10f, 1f); // Kesik: ink crimson
                case SpellType.Shield:
                    return new Color(0.71f, 0.54f, 0.24f, 1f); // Toprak: earth brown/gold
                case SpellType.Stun:
                    return new Color(0.92f, 0.74f, 0.14f, 1f); // Bastır: yellow
                case SpellType.Poison:
                    return new Color(0.23f, 0.65f, 0.28f, 1f); // Ay: poison green
                case SpellType.Heal:
                    return new Color(0.16f, 0.66f, 0.72f, 1f); // Nehir: blue/turquoise
                case SpellType.Execute:
                    return new Color(0.36f, 0.05f, 0.09f, 1f); // İnfaz: deep crimson/black
                default:
                    return new Color(0.15f, 0.15f, 0.15f, 1f);
            }
        }
    }
}
