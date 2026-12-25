using System;
using Game.Combat;
using UnityEngine;

namespace Game.Audio
{
    public enum MusicTrack
    {
        None,
        MenuAndMap,
        Battle,
        Boss
    }

    public enum AmbienceIntensity
    {
        Calm,
        Boss,
        BossPhase2
    }

    /// <summary>
    /// Centralized Sumi-e AudioManager: SFX clips, seamless looping Sumi-e ambience with
    /// smooth Boss/Phase II intensity lerping, and PlayerPrefs-persisted audio & screen-shake settings.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AudioManager : MonoBehaviour
    {
        public const string MutePrefKey = "IntoBoku_SfxMuted";
        public const string VolumePrefKey = "MinHo_SfxMasterVolume";
        public const string AmbienceVolumePrefKey = "IntoBoku_AmbienceVolume";
        public const string ScreenShakePrefKey = "IntoBoku_ScreenShakeEnabled";

        public static AudioManager Instance { get; private set; }

        public static event Action<bool> OnMuteStateChanged;
        public static event Action<float> OnAmbienceVolumeChanged;
        public static event Action<float> OnSfxVolumeChanged;
        public static event Action<bool> OnScreenShakeSettingChanged;

        public static bool ScreenShakeEnabled => PlayerPrefs.GetInt(ScreenShakePrefKey, 1) == 1;

        public static void SetScreenShakeEnabled(bool enabled)
        {
            PlayerPrefs.SetInt(ScreenShakePrefKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            OnScreenShakeSettingChanged?.Invoke(enabled);
        }

        [Header("Mixer")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.65f;
        [SerializeField] private float defaultPitchMin = 0.94f;
        [SerializeField] private float defaultPitchMax = 1.06f;

        [Header("Dynamic Music (Dual-AudioSource Crossfade)")]
        [SerializeField] private AudioClip musicMenuAndMapClip; // Ink and Stone
        [SerializeField] private AudioClip musicBattleClip;     // Shadow Strike
        [SerializeField] private AudioClip musicBossClip;       // Shadow Blade
        [SerializeField, Range(0.05f, 1f)] private float musicBaseGain = 0.50f;
        [SerializeField, Range(0.1f, 2.0f)] private float musicCrossfadeDuration = 0.70f;

        [Header("Ambience (Optional)")]
        [SerializeField] private AudioClip ambienceClip;
        [SerializeField, Range(0.05f, 1f)] private float ambienceBaseGain = 0.42f;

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
        [SerializeField] private AudioClip shieldHitClip;
        [SerializeField] private AudioClip shieldBreakClip;
        [SerializeField] private AudioClip focusUpClip;
        [SerializeField] private AudioClip enemySlashClip;
        [SerializeField] private AudioClip enemyHeavyClip;
        [SerializeField] private AudioClip enemyCurseClip;
        [SerializeField] private AudioClip bossSlashClip;
        [SerializeField] private AudioClip enemyRitualClip;
        [SerializeField] private AudioClip bossPhase2Clip;
        [SerializeField] private AudioClip victoryClip;
        [SerializeField] private AudioClip defeatClip;

        public bool IsMuted => _isMuted;
        public float MasterVolume => masterVolume;
        public float AmbienceVolume => ambienceVolume;
        public float MusicVolume => ambienceVolume;
        public MusicTrack CurrentMusicTrack => _currentMusicTrack;

        private AudioSource _audioSource;
        private AudioSource _musicSourceA;
        private AudioSource _musicSourceB;
        private bool _usingSourceA = true;
        private MusicTrack _currentMusicTrack = MusicTrack.None;
        private bool _isCrossfading;
        private float _crossfadeElapsed;
        private float _fadeOutStartWeight;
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
                masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefKey, 0.85f));
            }

            if (PlayerPrefs.HasKey(AmbienceVolumePrefKey))
            {
                ambienceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbienceVolumePrefKey, 0.65f));
            }

            SetupMusicSources();
        }

        private void Start()
        {
            if (_currentMusicTrack == MusicTrack.None && musicMenuAndMapClip != null)
            {
                PlayMusic(MusicTrack.MenuAndMap);
            }
        }

        private void Update()
        {
            UpdateMusicCrossfadeAndVolume();
        }

        private void SetupMusicSources()
        {
            AudioSource[] existing = GetComponents<AudioSource>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] == _audioSource) continue;
                if (_musicSourceA == null) _musicSourceA = existing[i];
                else if (_musicSourceB == null) _musicSourceB = existing[i];
            }

            if (_musicSourceA == null) _musicSourceA = gameObject.AddComponent<AudioSource>();
            if (_musicSourceB == null) _musicSourceB = gameObject.AddComponent<AudioSource>();

            ConfigureMusicSource(_musicSourceA);
            ConfigureMusicSource(_musicSourceB);
        }

        private static void ConfigureMusicSource(AudioSource src)
        {
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.pitch = 1f;
        }

        public void PlayMusic(MusicTrack track, bool forceRestart = false)
        {
            if (_musicSourceA == null || _musicSourceB == null)
            {
                SetupMusicSources();
            }

            AudioSource active = _usingSourceA ? _musicSourceA : _musicSourceB;
            if (track == MusicTrack.None)
            {
                _currentMusicTrack = MusicTrack.None;
                _isCrossfading = true;
                _crossfadeElapsed = 0f;
                _fadeOutStartWeight = 1f;
                return;
            }

            AudioClip targetClip = ResolveMusicClip(track);
            if (targetClip == null)
            {
                return;
            }

            // Seamless continuation if already playing the same track (unless Boss / forceRestart)
            bool mustRestart = forceRestart || track == MusicTrack.Boss;
            if (!mustRestart && _currentMusicTrack == track && active.clip == targetClip && active.isPlaying)
            {
                return;
            }

            AudioSource incoming = _usingSourceA ? _musicSourceB : _musicSourceA;
            AudioSource outgoing = active;

            _usingSourceA = !_usingSourceA;
            _currentMusicTrack = track;

            incoming.clip = targetClip;
            incoming.time = 0f;
            incoming.pitch = 1f;
            incoming.volume = 0f;
            incoming.Play();

            float targetMax = GetEffectiveMusicVolume();
            _fadeOutStartWeight = targetMax > 0.001f ? Mathf.Clamp01(outgoing.volume / targetMax) : (outgoing.isPlaying ? 1f : 0f);
            _crossfadeElapsed = 0f;
            _isCrossfading = true;
        }

        private void UpdateMusicCrossfadeAndVolume()
        {
            if (_musicSourceA == null || _musicSourceB == null)
            {
                return;
            }

            AudioSource incoming = _usingSourceA ? _musicSourceA : _musicSourceB;
            AudioSource outgoing = _usingSourceA ? _musicSourceB : _musicSourceA;
            float maxVol = GetEffectiveMusicVolume();

            if (_isCrossfading)
            {
                _crossfadeElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_crossfadeElapsed / Mathf.Max(0.05f, musicCrossfadeDuration));

                if (_currentMusicTrack == MusicTrack.None)
                {
                    incoming.volume = 0f;
                    outgoing.volume = Mathf.Lerp(_fadeOutStartWeight * maxVol, 0f, t);
                }
                else
                {
                    incoming.volume = maxVol * t;
                    outgoing.volume = _fadeOutStartWeight * maxVol * (1f - t);
                }

                if (t >= 1f)
                {
                    _isCrossfading = false;
                    if (outgoing.isPlaying)
                    {
                        outgoing.Stop();
                    }
                    outgoing.volume = 0f;
                    if (_currentMusicTrack == MusicTrack.None && incoming.isPlaying)
                    {
                        incoming.Stop();
                    }
                }
            }
            else
            {
                if (incoming.isPlaying)
                {
                    incoming.volume = maxVol;
                }
                outgoing.volume = 0f;
            }
        }

        private float GetEffectiveMusicVolume()
        {
            if (_isMuted)
            {
                return 0f;
            }

            return Mathf.Clamp01(ambienceVolume * musicBaseGain);
        }

        private AudioClip ResolveMusicClip(MusicTrack track)
        {
            switch (track)
            {
                case MusicTrack.MenuAndMap: return musicMenuAndMapClip != null ? musicMenuAndMapClip : ambienceClip;
                case MusicTrack.Battle: return musicBattleClip;
                case MusicTrack.Boss: return musicBossClip != null ? musicBossClip : musicBattleClip;
                default: return null;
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
            UpdateMusicCrossfadeAndVolume();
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
            OnSfxVolumeChanged?.Invoke(masterVolume);
        }

        public void SetAmbienceVolume(float volume)
        {
            ambienceVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(AmbienceVolumePrefKey, ambienceVolume);
            PlayerPrefs.Save();
            UpdateMusicCrossfadeAndVolume();
            OnAmbienceVolumeChanged?.Invoke(ambienceVolume);
        }

        public void SetAmbienceIntensity(AmbienceIntensity intensity)
        {
            // Kept for backward compatibility; dynamic tracks switch cleanly via PlayMusic(MusicTrack).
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

        public void PlaySfxWithPitch(AudioClip clip, float volumeScale, float pitch)
        {
            if (_isMuted || clip == null || _audioSource == null || masterVolume <= 0.001f)
            {
                return;
            }

            _audioSource.pitch = Mathf.Clamp(pitch, 0.5f, 1.8f);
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
        public void PlayShieldHit() => PlaySfx(shieldHitClip != null ? shieldHitClip : shieldBlockClip, 0.86f, true);
        public void PlayShieldBreak() => PlaySfx(shieldBreakClip != null ? shieldBreakClip : shieldBlockClip, 0.94f, false);
        public void PlayFocusUp(int focusTier)
        {
            float pitch = focusTier >= 3 ? 1.16f : 1.04f;
            PlaySfxWithPitch(focusUpClip != null ? focusUpClip : relicTriggerClip, 0.82f, pitch);
        }

        public void PlayEnemyAttack(AudioClip customClip, bool isPhaseTwoBoss = false)
        {
            AudioClip target = customClip != null ? customClip : enemySlashClip;
            if (target == null)
            {
                return;
            }

            if (isPhaseTwoBoss)
            {
                PlaySfxWithPitch(target, 0.92f, 0.88f);
            }
            else
            {
                PlaySfx(target, 0.82f, true);
            }
        }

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
