using System;
using Game.Combat;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// Generates clean, pleasant procedural SFX clips in memory via AudioClip.Create.
    /// Supports optional Inspector AudioClip overrides and a master volume slider.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ProceduralSfxManager : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const string VolumePrefKey = "MinHo_SfxMasterVolume";

        public static ProceduralSfxManager Instance { get; private set; }

        [Header("Mixer")]
        [Range(0f, 1f)]
        [SerializeField] private float masterVolume = 0.65f;

        public float MasterVolume => masterVolume;

        [Header("Optional Custom AudioClip Overrides")]
        [SerializeField] private AudioClip overrideAttackClip;
        [SerializeField] private AudioClip overrideShieldClip;
        [SerializeField] private AudioClip overrideStunClip;
        [SerializeField] private AudioClip overridePoisonClip;
        [SerializeField] private AudioClip overrideHealClip;
        [SerializeField] private AudioClip overrideExecuteClip;
        [SerializeField] private AudioClip overrideSpellFailClip;
        [SerializeField] private AudioClip overrideEnemyHitClip;
        [SerializeField] private AudioClip overrideEnemyArmoredHitClip;
        [SerializeField] private AudioClip overrideShieldBlockClip;
        [SerializeField] private AudioClip overridePlayerHurtClip;
        [SerializeField] private AudioClip overrideUiClickClip;
        [SerializeField] private AudioClip overrideVictoryClip;
        [SerializeField] private AudioClip overrideDefeatClip;

        private AudioSource _audioSource;

        private AudioClip _procAttack;
        private AudioClip _procShield;
        private AudioClip _procStun;
        private AudioClip _procPoison;
        private AudioClip _procHeal;
        private AudioClip _procExecute;
        private AudioClip _procFail;
        private AudioClip _procHit;
        private AudioClip _procArmoredHit;
        private AudioClip _procBlock;
        private AudioClip _procPlayerHurt;
        private AudioClip _procUiClick;
        private AudioClip _procVictory;
        private AudioClip _procDefeat;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;

            if (PlayerPrefs.HasKey(VolumePrefKey))
            {
                masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefKey, masterVolume));
            }

            GenerateProceduralClips();
        }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(VolumePrefKey, masterVolume);
            PlayerPrefs.Save();
            AudioManager.Instance?.SetMasterVolume(masterVolume);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static void PlayUiClickGlobal()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayUiClick();
                return;
            }

            if (Instance != null)
            {
                Instance.PlayUiClick();
            }
        }

        public void PlaySpellCast(SpellType type)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySpellByType(type);
                return;
            }
            switch (type)
            {
                case SpellType.Attack:
                    PlayClip(overrideAttackClip, _procAttack, 0.78f);
                    break;
                case SpellType.Shield:
                    PlayClip(overrideShieldClip, _procShield, 0.80f);
                    break;
                case SpellType.Stun:
                    PlayClip(overrideStunClip, _procStun, 0.85f);
                    break;
                case SpellType.Poison:
                    PlayClip(overridePoisonClip, _procPoison, 0.78f);
                    break;
                case SpellType.Heal:
                    PlayClip(overrideHealClip, _procHeal, 0.78f);
                    break;
                case SpellType.Execute:
                    PlayClip(overrideExecuteClip, _procExecute, 0.92f);
                    break;
            }
        }

        public void PlaySpellFail()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayDrawFail();
                return;
            }

            PlayClip(overrideSpellFailClip, _procFail, 0.70f);
        }

        public void PlayEnemyHit(bool wasArmored)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayEnemyHit();
                return;
            }

            if (wasArmored)
            {
                PlayClip(overrideEnemyArmoredHitClip, _procArmoredHit, 0.78f);
            }
            else
            {
                PlayClip(overrideEnemyHitClip, _procHit, 0.75f);
            }
        }

        public void PlayShieldBlock()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayShieldBlock();
                return;
            }

            PlayClip(overrideShieldBlockClip, _procBlock, 0.85f);
        }

        public void PlayPlayerHurt()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayPlayerHurt();
                return;
            }

            PlayClip(overridePlayerHurtClip, _procPlayerHurt, 0.85f);
        }

        public void PlayUiClick()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayUiClick();
                return;
            }

            PlayClip(overrideUiClickClip, _procUiClick, 0.55f);
        }

        public void PlayVictory()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayVictory();
                return;
            }

            PlayClip(overrideVictoryClip, _procVictory, 0.82f);
        }

        public void PlayDefeat()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayDefeat();
                return;
            }

            PlayClip(overrideDefeatClip, _procDefeat, 0.82f);
        }

        private void PlayClip(AudioClip overrideClip, AudioClip fallbackProcedural, float volumeScale)
        {
            if (_audioSource == null || masterVolume <= 0.001f)
            {
                return;
            }

            AudioClip clip = overrideClip != null ? overrideClip : fallbackProcedural;
            if (clip != null)
            {
                _audioSource.PlayOneShot(clip, masterVolume * volumeScale);
            }
        }

        private void GenerateProceduralClips()
        {
            // Attack: brisk brush slash swoosh + crisp chime
            _procAttack = CreateClip("SFX_Attack", 0.16f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.01f);
                float freq = Mathf.Lerp(560f, 220f, t / dur);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f;
                float overtone = Mathf.Sin(2f * Mathf.PI * (freq * 2.0f) * t) * 0.20f * Mathf.Exp(-t * 18f);
                float brushNoise = PseudoNoise(t) * 0.18f * Mathf.Exp(-t * 22f);
                return (tone + overtone + brushNoise) * env;
            });

            // Shield: warm resonant earth fifth (G3 + D4)
            _procShield = CreateClip("SFX_Shield", 0.28f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.015f) * Mathf.Exp(-t * 5.5f);
                float s1 = Mathf.Sin(2f * Mathf.PI * 196f * t) * 0.55f;
                float s2 = Mathf.Sin(2f * Mathf.PI * 293.66f * t) * 0.35f;
                float s3 = Mathf.Sin(2f * Mathf.PI * 392f * t) * 0.15f * Mathf.Exp(-t * 10f);
                return (s1 + s2 + s3) * env;
            });

            // Stun: downward push thud + crisp resonant bell ping
            _procStun = CreateClip("SFX_Stun", 0.24f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.008f) * Mathf.Exp(-t * 8f);
                float dropFreq = Mathf.Lerp(320f, 95f, t / dur);
                float thud = Mathf.Sin(2f * Mathf.PI * dropFreq * t) * 0.55f;
                float ping = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.30f * Mathf.Exp(-t * 14f);
                return (thud + ping) * env;
            });

            // Poison: subtle watery descending shimmer
            _procPoison = CreateClip("SFX_Poison", 0.26f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.015f) * Mathf.Exp(-t * 5f);
                float wobble = Mathf.Sin(2f * Mathf.PI * 22f * t) * 35f;
                float freq = Mathf.Lerp(420f, 240f, t / dur) + wobble;
                float wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.50f;
                float fizz = PseudoNoise(t) * 0.12f * Mathf.Exp(-t * 12f);
                return (wave + fizz) * env;
            });

            // Heal: gentle ascending pentatonic arpeggio (C5 -> E5 -> G5)
            _procHeal = CreateSequenceClip("SFX_Heal", new[] { 523.25f, 659.25f, 783.99f }, 0.095f, 0.55f);

            // Execute: dramatic low sub-punch + sharp high metallic slash
            _procExecute = CreateClip("SFX_Execute", 0.30f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.006f) * Mathf.Exp(-t * 6.5f);
                float subFreq = Mathf.Lerp(180f, 52f, t / dur);
                float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * 0.65f;
                float slice = Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.25f * Mathf.Exp(-t * 18f);
                float ring = Mathf.Sin(2f * Mathf.PI * 1980f * t) * 0.14f * Mathf.Exp(-t * 22f);
                return (sub + slice + ring) * env;
            });

            // Spell Fail: short muted low thud
            _procFail = CreateClip("SFX_Fail", 0.14f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.008f) * Mathf.Exp(-t * 12f);
                float freq = Mathf.Lerp(155f, 92f, t / dur);
                return Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f * env;
            });

            // Enemy Hit (Unarmored): crisp punchy impact
            _procHit = CreateClip("SFX_Hit", 0.11f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.004f) * Mathf.Exp(-t * 22f);
                float freq = Mathf.Lerp(260f, 80f, t / dur);
                float body = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.65f;
                float snap = PseudoNoise(t) * 0.25f * Mathf.Exp(-t * 35f);
                return (body + snap) * env;
            });

            // Enemy Hit (Armored): impact + crisp metallic clang overtones
            _procArmoredHit = CreateClip("SFX_ArmoredHit", 0.17f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.004f) * Mathf.Exp(-t * 14f);
                float body = Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.35f * Mathf.Exp(-t * 20f);
                float clang1 = Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.35f;
                float clang2 = Mathf.Sin(2f * Mathf.PI * 2135f * t) * 0.22f * Mathf.Exp(-t * 10f);
                return (body + clang1 + clang2) * env;
            });

            // Shield Block: solid resonant wood/iron block
            _procBlock = CreateClip("SFX_Block", 0.18f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.005f) * Mathf.Exp(-t * 12f);
                float tone1 = Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.50f;
                float tone2 = Mathf.Sin(2f * Mathf.PI * 495f * t) * 0.32f;
                return (tone1 + tone2) * env;
            });

            // Player Hurt: low heavy impact
            _procPlayerHurt = CreateClip("SFX_PlayerHurt", 0.20f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.006f) * Mathf.Exp(-t * 10f);
                float freq = Mathf.Lerp(130f, 52f, t / dur);
                float thud = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.70f;
                float grit = PseudoNoise(t) * 0.15f * Mathf.Exp(-t * 25f);
                return (thud + grit) * env;
            });

            // UI Click: soft wood/parchment tap
            _procUiClick = CreateClip("SFX_UiClick", 0.045f, (t, dur) =>
            {
                float env = SmoothEnv(t, dur, 0.003f) * Mathf.Exp(-t * 45f);
                float freq = Mathf.Lerp(740f, 420f, t / dur);
                return Mathf.Sin(2f * Mathf.PI * freq * t) * 0.50f * env;
            });

            // Victory: ascending Japanese pentatonic fanfare (D5 -> E5 -> A5 -> D6)
            _procVictory = CreateSequenceClip("SFX_Victory", new[] { 587.33f, 659.25f, 880.00f, 1174.66f }, 0.11f, 0.55f);

            // Defeat: descending solemn minor cadence (A4 -> F4 -> E4 -> D4)
            _procDefeat = CreateSequenceClip("SFX_Defeat", new[] { 440.00f, 349.23f, 329.63f, 293.66f }, 0.14f, 0.52f);
        }

        private static AudioClip CreateClip(string clipName, float duration, Func<float, float, float> sampleFunc)
        {
            int sampleCount = Mathf.Max(1, Mathf.CeilToInt(duration * SampleRate));
            float[] data = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / SampleRate;
                data[i] = Mathf.Clamp(sampleFunc(t, duration), -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSequenceClip(string clipName, float[] notes, float noteDuration, float amplitude)
        {
            float totalDuration = notes.Length * noteDuration + 0.08f;
            int sampleCount = Mathf.Max(1, Mathf.CeilToInt(totalDuration * SampleRate));
            float[] data = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / SampleRate;
                int noteIdx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / noteDuration));
                float localT = t - noteIdx * noteDuration;
                float freq = notes[noteIdx];

                float env = SmoothEnv(localT, noteDuration + 0.06f, 0.008f) * Mathf.Exp(-localT * 9f);
                float wave = Mathf.Sin(2f * Mathf.PI * freq * localT) * 0.75f
                           + Mathf.Sin(2f * Mathf.PI * freq * 2f * localT) * 0.25f * Mathf.Exp(-localT * 14f);

                data[i] = Mathf.Clamp(wave * env * amplitude, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float SmoothEnv(float t, float duration, float attackTime)
        {
            if (t < 0f || t > duration)
            {
                return 0f;
            }

            float attack = attackTime > 0f ? Mathf.Clamp01(t / attackTime) : 1f;
            float releaseWindow = Mathf.Min(0.03f, duration * 0.35f);
            float release = t > duration - releaseWindow
                ? Mathf.Clamp01((duration - t) / Mathf.Max(0.001f, releaseWindow))
                : 1f;
            return attack * release;
        }

        private static float PseudoNoise(float t)
        {
            float v = Mathf.Sin(t * 43758.5453f) * 14375.5453f;
            return (v - Mathf.Floor(v)) * 2f - 1f;
        }
    }
}
