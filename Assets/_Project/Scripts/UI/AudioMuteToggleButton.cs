using Game.Audio;
using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Reusable Sumi-e Mute/Unmute toggle button synchronized across all screens
    /// (Main Menu & Pause Menu) via AudioManager.OnMuteStateChanged.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class AudioMuteToggleButton : MonoBehaviour
    {
        [SerializeField] private Text labelText;
        [SerializeField] private string onLabel = "Ses: Açık";
        [SerializeField] private string offLabel = "Ses: Kapalı";

        private Button _button;

        private void Awake()
        {
            _button = GetComponent<Button>();
            if (labelText == null)
            {
                labelText = GetComponentInChildren<Text>(true);
            }
        }

        private void OnEnable()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(HandleClicked);
            }

            AudioManager.OnMuteStateChanged += HandleMuteChanged;
            LocalizationManager.OnLanguageChanged += RefreshVisual;
            RefreshVisual();
        }

        private void OnDisable()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClicked);
            }

            AudioManager.OnMuteStateChanged -= HandleMuteChanged;
            LocalizationManager.OnLanguageChanged -= RefreshVisual;
        }

        private void HandleClicked()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.ToggleMute();
            }
            else
            {
                bool muted = PlayerPrefs.GetInt(AudioManager.MutePrefKey, 0) == 1;
                PlayerPrefs.SetInt(AudioManager.MutePrefKey, muted ? 0 : 1);
                PlayerPrefs.Save();
                RefreshVisual();
            }
        }

        private void HandleMuteChanged(bool isMuted)
        {
            RefreshVisual();
        }

        public void RefreshVisual()
        {
            bool muted = AudioManager.Instance != null
                ? AudioManager.Instance.IsMuted
                : PlayerPrefs.GetInt(AudioManager.MutePrefKey, 0) == 1;

            if (labelText != null)
            {
                labelText.text = LocalizationManager.Get(muted ? "audio_btn_off" : "audio_btn_on");
            }
        }
    }
}
