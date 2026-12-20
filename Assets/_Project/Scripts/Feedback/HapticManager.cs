using System;
using UnityEngine;

namespace Game.Feedback
{
    /// <summary>
    /// Layered Android Haptics manager using Android Vibrator + VibrationEffect (API 26+)
    /// with legacy vibrate(long) fallback, full try/catch safety, and silent no-op in Editor/PC.
    /// </summary>
    public class HapticManager : MonoBehaviour
    {
        public const string HapticsPrefKey = "IntoBoku_HapticsEnabled";

        public static HapticManager Instance { get; private set; }
        public static event Action<bool> OnHapticsStateChanged;

        public bool IsEnabled => _isEnabled;

        private bool _isEnabled = true;
        private float _lastVibrateUnscaledTime = -10f;
        private const float MinVibrateCooldown = 0.08f;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _vibrator;
        private AndroidJavaClass _vibrationEffectClass;
        private int _sdkInt;
        private bool _androidInitialized;
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _isEnabled = PlayerPrefs.GetInt(HapticsPrefKey, 1) == 1;
            InitializeAndroidVibrator();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetEnabled(bool enabled)
        {
            if (_isEnabled == enabled)
            {
                return;
            }

            _isEnabled = enabled;
            PlayerPrefs.SetInt(HapticsPrefKey, _isEnabled ? 1 : 0);
            PlayerPrefs.Save();
            OnHapticsStateChanged?.Invoke(_isEnabled);
        }

        public void ToggleEnabled()
        {
            SetEnabled(!_isEnabled);
            if (_isEnabled)
            {
                Light();
            }
        }

        /// <summary>15ms subtle tap: normal spell cast, UI/Relic pick.</summary>
        public void Light()
        {
            VibrateOneShot(15, 70);
        }

        /// <summary>28ms crisp pulse: shield block, enemy hit, chest open.</summary>
        public void Medium()
        {
            VibrateOneShot(28, 145);
        }

        /// <summary>45ms strong thud: player hurt, Boss Phase II, Execute (大).</summary>
        public void Heavy()
        {
            VibrateOneShot(45, 230);
        }

        /// <summary>Double-tap signature (18ms -> 35ms gap -> 28ms): Perfect Draw (85%+).</summary>
        public void Perfect()
        {
            if (!_isEnabled || (Time.unscaledTime - _lastVibrateUnscaledTime) < MinVibrateCooldown)
            {
                return;
            }

            _lastVibrateUnscaledTime = Time.unscaledTime;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                EnsureAndroidInitialized();
                if (_vibrator == null) return;

                long[] timings = new long[] { 0, 18, 35, 28 };
                if (_sdkInt >= 26 && _vibrationEffectClass != null)
                {
                    int[] amplitudes = new int[] { 0, 115, 0, 215 };
                    using (AndroidJavaObject effect = _vibrationEffectClass.CallStatic<AndroidJavaObject>("createWaveform", timings, amplitudes, -1))
                    {
                        if (effect != null)
                        {
                            _vibrator.Call("vibrate", effect);
                        }
                    }
                }
                else
                {
                    _vibrator.Call("vibrate", timings, -1);
                }
            }
            catch
            {
                // Safely ignore on devices without vibrator hardware
            }
#endif
        }

        private void VibrateOneShot(long milliseconds, int amplitude)
        {
            if (!_isEnabled || (Time.unscaledTime - _lastVibrateUnscaledTime) < MinVibrateCooldown)
            {
                return;
            }

            _lastVibrateUnscaledTime = Time.unscaledTime;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                EnsureAndroidInitialized();
                if (_vibrator == null) return;

                if (_sdkInt >= 26 && _vibrationEffectClass != null)
                {
                    int clampedAmp = Mathf.Clamp(amplitude, 1, 255);
                    using (AndroidJavaObject effect = _vibrationEffectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, clampedAmp))
                    {
                        if (effect != null)
                        {
                            _vibrator.Call("vibrate", effect);
                        }
                    }
                }
                else
                {
                    _vibrator.Call("vibrate", milliseconds);
                }
            }
            catch
            {
                // Safely ignore on devices without vibrator hardware
            }
#endif
        }

        private void InitializeAndroidVibrator()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            EnsureAndroidInitialized();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void EnsureAndroidInitialized()
        {
            if (_androidInitialized)
            {
                return;
            }

            _androidInitialized = true;
            try
            {
                using (AndroidJavaClass versionClass = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    _sdkInt = versionClass.GetStatic<int>("SDK_INT");
                }

                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity != null)
                    {
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    }
                }

                if (_sdkInt >= 26)
                {
                    _vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                }
            }
            catch
            {
                _vibrator = null;
            }
        }
#endif
    }
}
