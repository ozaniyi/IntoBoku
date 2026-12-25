using Game.Audio;
using Game.Core;
using Game.Feedback;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Sumi-e Pause Menu button toggling Android Haptics on/off, synchronized with HapticManager.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class HapticsToggleButton : MonoBehaviour
    {
        [SerializeField] private Text labelText;
        [SerializeField] private string onLabel = "Titreşim: Açık";
        [SerializeField] private string offLabel = "Titreşim: Kapalı";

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

            HapticManager.OnHapticsStateChanged += HandleStateChanged;
            LocalizationManager.OnLanguageChanged += RefreshVisual;
            RefreshVisual();
        }

        private void OnDisable()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClicked);
            }

            HapticManager.OnHapticsStateChanged -= HandleStateChanged;
            LocalizationManager.OnLanguageChanged -= RefreshVisual;
        }

        private void HandleClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            if (HapticManager.Instance != null)
            {
                HapticManager.Instance.ToggleEnabled();
            }
            else
            {
                bool enabled = PlayerPrefs.GetInt(HapticManager.HapticsPrefKey, 1) == 1;
                PlayerPrefs.SetInt(HapticManager.HapticsPrefKey, enabled ? 0 : 1);
                PlayerPrefs.Save();
                RefreshVisual();
            }
        }

        private void HandleStateChanged(bool _)
        {
            RefreshVisual();
        }

        public void RefreshVisual()
        {
            bool enabled = HapticManager.Instance != null
                ? HapticManager.Instance.IsEnabled
                : PlayerPrefs.GetInt(HapticManager.HapticsPrefKey, 1) == 1;

            if (labelText != null)
            {
                labelText.text = LocalizationManager.Get(enabled ? "haptics_btn_on" : "haptics_btn_off");
            }
        }
    }
}
