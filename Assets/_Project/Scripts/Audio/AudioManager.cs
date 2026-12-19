using System;
using Game.Combat;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// Centralized Sumi-e SFX AudioManager with Inspector-wired WAV clips,
    /// subtle random pitch variation (0.94 - 1.06), master volume, and PlayerPrefs-persisted mute state.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AudioManager : MonoBehaviour
    {
        public const string MutePrefKey = "IntoBoku_SfxMuted";
        public const string VolumePrefKey = "MinHo_SfxMasterVolume";

        public static AudioManager Instance { get; private set; }

        public static event Action<bool> OnMuteStateChanged;

        [Header("Mixer")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.80f;
        [SerializeField] private float defaultPitchMin = 0.94f;
        [SerializeField] private float defaultPitchMax = 1.06f;

        [Header("UI & Flow SFX")]
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip chestOpenClip;
        [SerializeField] private AudioClip relicPickClip;
        [SerializeField] private AudioClip relicTriggerClip;

        [Header("Drawing SFX")]
        [SerializeField] private AudioClip brushStartClip;
        [SerializeField] private AudioClip drawFailClip;
        [SerializeField] private AudioClip perfectDrawClip;

        [Header("Spell SFX (All 7 Kanji Spells)")]
        [SerializeField] private AudioClip spellSlashClip;   // 一 Kesik
        [SerializeField] private AudioClip spellEarthClip;   // 土 Toprak
        [SerializeField] private AudioClip spellStunClip;    // 下 Bastır
        [SerializeField] private AudioClip spellFireClip;    // 火 Alev
        [SerializeField] private AudioClip spellPoisonClip;  // 天 Zehir
        [SerializeField] private AudioClip spellHealClip;    // 十 Şifa
        [SerializeField] private AudioClip spellExecuteClip; // 大 İnfaz

        [Header("Combat & Enemy SFX")]
        [SerializeField] private AudioClip enemyHitClip;
        [SerializeField] private AudioClip playerHurtClip;
        [SerializeField] private AudioClip shieldBlockClip;
        [SerializeField] private AudioClip enemyRitualClip;
        [SerializeField] private AudioClip bossPhase2Clip;
        [SerializeField] private AudioClip victoryClip;
        [SerializeField] private AudioClip defeatClip;

        public bool IsMuted => _isMuted;
        public float MasterVolume => masterVolume;

        private AudioSource _audioSource;
        private bool _isMuted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;

            _isMuted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;
            if (PlayerPrefs.HasKey(VolumePrefKey))
            {
                masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefKey, masterVolume));
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetMuted(bool muted)
        {
            if (_isMuted == muted)
            {
                return;
            }

            _isMuted = muted;
            PlayerPrefs.SetInt(MutePrefKey, _isMuted ? 1 : 0);
            PlayerPrefs.Save();
            OnMuteStateChanged?.Invoke(_isMuted);
        }

        public void ToggleMute()
        {
            SetMuted(!_isMuted);
            if (!_isMuted)
            {
                PlayUiClick();
            }
        }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(VolumePrefKey, masterVolume);
            PlayerPrefs.Save();
        }

        public void PlaySfx(AudioClip clip, float volumeScale = 1f, bool randomizePitch = true)
        {
            if (_isMuted || clip == null || _audioSource == null || masterVolume <= 0.001f)
            {
                return;
            }

            _audioSource.pitch = randomizePitch
                ? UnityEngine.Random.Range(defaultPitchMin, defaultPitchMax)
                : 1f;
            _audioSource.PlayOneShot(clip, Mathf.Clamp01(masterVolume * volumeScale));
        }

        // --- Convenience semantic triggers ---
        public void PlayUiClick() => PlaySfx(uiClickClip, 0.72f, true);
        public void PlayChestOpen() => PlaySfx(chestOpenClip, 0.90f, false);
        public void PlayRelicPick() => PlaySfx(relicPickClip, 0.88f, false);
        public void PlayRelicTrigger() => PlaySfx(relicTriggerClip, 0.76f, true);
        public void PlayBrushStart() => PlaySfx(brushStartClip, 0.48f, true);
        public void PlayDrawFail() => PlaySfx(drawFailClip, 0.75f, true);
        public void PlayPerfectDraw() => PlaySfx(perfectDrawClip, 0.82f, false);
        public void PlayEnemyHit() => PlaySfx(enemyHitClip, 0.82f, true);
        public void PlayPlayerHurt() => PlaySfx(playerHurtClip, 0.88f, true);
        public void PlayShieldBlock() => PlaySfx(shieldBlockClip, 0.86f, true);
        public void PlayEnemyRitual() => PlaySfx(enemyRitualClip, 0.85f, false);
        public void PlayBossPhase2() => PlaySfx(bossPhase2Clip, 0.96f, false);
        public void PlayVictory() => PlaySfx(victoryClip, 0.88f, false);
        public void PlayDefeat() => PlaySfx(defeatClip, 0.86f, false);

        public void PlaySpell(SpellData spell)
        {
            if (spell == null)
            {
                return;
            }

            switch (spell.spellId)
            {
                case "kesik":
                    PlaySfx(spellSlashClip, 0.85f, true);
                    return;
                case "toprak":
                    PlaySfx(spellEarthClip, 0.88f, true);
                    return;
                case "bastir":
                    PlaySfx(spellStunClip, 0.88f, true);
                    return;
                case "alev":
                    PlaySfx(spellFireClip, 0.90f, true);
                    return;
                case "zehir":
                    PlaySfx(spellPoisonClip, 0.84f, true);
                    return;
                case "sifa":
                    PlaySfx(spellHealClip, 0.86f, false);
                    return;
                case "infaz":
                    PlaySfx(spellExecuteClip, 0.95f, false);
                    return;
            }

            PlaySpellByType(spell.spellType);
        }

        public void PlaySpellByType(SpellType type)
        {
            switch (type)
            {
                case SpellType.Attack:
                    PlaySfx(spellSlashClip, 0.85f, true);
                    break;
                case SpellType.Shield:
                    PlaySfx(spellEarthClip, 0.88f, true);
                    break;
                case SpellType.Stun:
                    PlaySfx(spellStunClip, 0.88f, true);
                    break;
                case SpellType.Poison:
                    PlaySfx(spellPoisonClip, 0.84f, true);
                    break;
                case SpellType.Heal:
                    PlaySfx(spellHealClip, 0.86f, false);
                    break;
                case SpellType.Execute:
                    PlaySfx(spellExecuteClip, 0.95f, false);
                    break;
            }
        }
    }
}
