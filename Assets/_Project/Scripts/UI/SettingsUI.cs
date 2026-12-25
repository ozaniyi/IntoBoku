using Game.Audio;
using Game.Core;
using Game.Feedback;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Persistent Sumi-e Settings modal (Ambience Volume, SFX Volume with release test click,
    /// Screen Shake toggle, Android Haptics toggle). Never modifies Time.timeScale so it opens
    /// and closes safely from both Main Menu and Pause Menu.
    /// </summary>
    public class SettingsUI : MonoBehaviour
    {
        [Header("Panel")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text titleText;

        [Header("Audio Sliders")]
        [SerializeField] private Text ambienceTitleText;
        [SerializeField] private Slider ambienceSlider;
        [SerializeField] private Text ambiencePercentText;
        [SerializeField] private Text sfxTitleText;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Text sfxPercentText;

        [Header("Toggles")]
        [SerializeField] private Button languageButton;
        [SerializeField] private Text languageLabel;
        [SerializeField] private Button screenShakeButton;
        [SerializeField] private Image screenShakeButtonImage;
        [SerializeField] private Text screenShakeLabel;

        [SerializeField] private Button hapticsButton;
        [SerializeField] private Image hapticsButtonImage;
        [SerializeField] private Text hapticsLabel;

        [Header("Footer")]
        [SerializeField] private Button replayTutorialButton;
        [SerializeField] private Button closeButton;

        [Header("Theme Sprites")]
        [SerializeField] private Sprite toggleOnSprite;  // UIFrame_5 crimson seal
        [SerializeField] private Sprite toggleOffSprite; // UIFrame_2 dark ink

        public bool IsOpen => _isShowing;

        private bool _isShowing;
        private bool _sfxPointerUpWired;

        private void Awake()
        {
            WireSfxReleaseTest();
            if (!_isShowing && panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (ambienceSlider != null) ambienceSlider.onValueChanged.AddListener(HandleAmbienceChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(HandleSfxChanged);
            if (languageButton != null) languageButton.onClick.AddListener(HandleLanguageToggle);
            if (screenShakeButton != null) screenShakeButton.onClick.AddListener(HandleScreenShakeToggle);
            if (hapticsButton != null) hapticsButton.onClick.AddListener(HandleHapticsToggle);
            if (replayTutorialButton != null) replayTutorialButton.onClick.AddListener(HandleReplayTutorialClicked);
            if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);
            LocalizationManager.OnLanguageChanged += RefreshAllControls;
        }

        private void OnDisable()
        {
            if (ambienceSlider != null) ambienceSlider.onValueChanged.RemoveListener(HandleAmbienceChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(HandleSfxChanged);
            if (languageButton != null) languageButton.onClick.RemoveListener(HandleLanguageToggle);
            if (screenShakeButton != null) screenShakeButton.onClick.RemoveListener(HandleScreenShakeToggle);
            if (hapticsButton != null) hapticsButton.onClick.RemoveListener(HandleHapticsToggle);
            if (replayTutorialButton != null) replayTutorialButton.onClick.RemoveListener(HandleReplayTutorialClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
            LocalizationManager.OnLanguageChanged -= RefreshAllControls;
        }

        public void Show()
        {
            _isShowing = true;
            WireSfxReleaseTest();
            RefreshAllControls();

            GameObject target = panelRoot != null ? panelRoot : gameObject;
            target.SetActive(true);
            target.transform.SetAsLastSibling();
        }

        public void Hide()
        {
            _isShowing = false;
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void RefreshAllControls()
        {
            if (titleText != null) titleText.text = LocalizationManager.Get("settings_title");
            if (ambienceTitleText != null) ambienceTitleText.text = LocalizationManager.Get("settings_music");
            if (sfxTitleText != null) sfxTitleText.text = LocalizationManager.Get("settings_sfx");
            if (languageLabel != null) languageLabel.text = LocalizationManager.Get("settings_lang");

            if (replayTutorialButton != null)
            {
                Text lbl = replayTutorialButton.GetComponentInChildren<Text>(true);
                if (lbl != null) lbl.text = LocalizationManager.Get("settings_replay_tut");
            }
            if (closeButton != null)
            {
                Text lbl = closeButton.GetComponentInChildren<Text>(true);
                if (lbl != null) lbl.text = LocalizationManager.Get("settings_close");
            }

            float ambVol = AudioManager.Instance != null
                ? AudioManager.Instance.AmbienceVolume
                : PlayerPrefs.GetFloat(AudioManager.AmbienceVolumePrefKey, 0.65f);
            float sfxVol = AudioManager.Instance != null
                ? AudioManager.Instance.MasterVolume
                : PlayerPrefs.GetFloat(AudioManager.VolumePrefKey, 0.85f);

            if (ambienceSlider != null) ambienceSlider.SetValueWithoutNotify(ambVol);
            if (ambiencePercentText != null) ambiencePercentText.text = $"{Mathf.RoundToInt(ambVol * 100f)}%";

            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfxVol);
            if (sfxPercentText != null) sfxPercentText.text = $"{Mathf.RoundToInt(sfxVol * 100f)}%";

            RefreshToggleVisual(
                AudioManager.ScreenShakeEnabled,
                screenShakeButtonImage,
                screenShakeLabel,
                LocalizationManager.Get("settings_shake"));

            bool hapticsOn = HapticManager.Instance != null
                ? HapticManager.Instance.IsEnabled
                : PlayerPrefs.GetInt(HapticManager.HapticsPrefKey, 1) == 1;
            RefreshToggleVisual(
                hapticsOn,
                hapticsButtonImage,
                hapticsLabel,
                LocalizationManager.Get("settings_haptics"));
        }

        private void RefreshToggleVisual(bool isOn, Image bg, Text lbl, string title)
        {
            if (lbl != null)
            {
                lbl.text = $"{title}: {LocalizationManager.Get(isOn ? "state_on" : "state_off")}";
                lbl.color = SumiUiStyle.ParchmentLight;
            }

            if (bg != null)
            {
                Sprite sp = isOn ? toggleOnSprite : toggleOffSprite;
                if (sp != null)
                {
                    SumiUiStyle.ApplySlicedFrame(bg, sp, Color.white);
                }
            }
        }

        private void HandleAmbienceChanged(float value)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetAmbienceVolume(value);
            }
            else
            {
                PlayerPrefs.SetFloat(AudioManager.AmbienceVolumePrefKey, Mathf.Clamp01(value));
                PlayerPrefs.Save();
            }

            if (ambiencePercentText != null)
            {
                ambiencePercentText.text = $"{Mathf.RoundToInt(value * 100f)}%";
            }
        }

        private void HandleSfxChanged(float value)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetMasterVolume(value);
            }
            else
            {
                PlayerPrefs.SetFloat(AudioManager.VolumePrefKey, Mathf.Clamp01(value));
                PlayerPrefs.Save();
            }

            ProceduralSfxManager.Instance?.SetMasterVolume(value);

            if (sfxPercentText != null)
            {
                sfxPercentText.text = $"{Mathf.RoundToInt(value * 100f)}%";
            }
        }

        private void HandleLanguageToggle()
        {
            LocalizationManager.ToggleLanguage();
            AudioManager.Instance?.PlayUiClick();
            HapticManager.Instance?.Light();
        }

        private void HandleScreenShakeToggle()
        {
            bool next = !AudioManager.ScreenShakeEnabled;
            AudioManager.SetScreenShakeEnabled(next);
            AudioManager.Instance?.PlayUiClick();
            HapticManager.Instance?.Light();
            RefreshToggleVisual(next, screenShakeButtonImage, screenShakeLabel, LocalizationManager.Get("settings_shake"));
        }

        private void HandleHapticsToggle()
        {
            bool next;
            if (HapticManager.Instance != null)
            {
                HapticManager.Instance.ToggleEnabled();
                next = HapticManager.Instance.IsEnabled;
            }
            else
            {
                next = PlayerPrefs.GetInt(HapticManager.HapticsPrefKey, 1) != 1;
                PlayerPrefs.SetInt(HapticManager.HapticsPrefKey, next ? 1 : 0);
                PlayerPrefs.Save();
            }

            AudioManager.Instance?.PlayUiClick();
            RefreshToggleVisual(next, hapticsButtonImage, hapticsLabel, LocalizationManager.Get("settings_haptics"));
        }

        private void HandleReplayTutorialClicked()
        {
            AudioManager.Instance?.PlayUiClick();
            HapticManager.Instance?.Light();
            Hide();
            RunManager runMgr = FindFirstObjectByType<RunManager>(FindObjectsInactive.Include);
            runMgr?.StartInteractiveTutorial();
        }

        private void HandleCloseClicked()
        {
            AudioManager.Instance?.PlayUiClick();
            HapticManager.Instance?.Light();
            Hide();
        }

        private void WireSfxReleaseTest()
        {
            if (_sfxPointerUpWired || sfxSlider == null)
            {
                return;
            }

            EventTrigger trigger = sfxSlider.GetComponent<EventTrigger>();
            if (trigger == null)
            {
                trigger = sfxSlider.gameObject.AddComponent<EventTrigger>();
            }

            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ =>
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayUiClick();
                }
                else
                {
                    ProceduralSfxManager.PlayUiClickGlobal();
                }
            });
            trigger.triggers.Add(up);
            _sfxPointerUpWired = true;
        }
    }
}
