using System;
using Game.Audio;
using Game.Combat;
using Game.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Top-right Pause button (||), ESC toggle, Time.timeScale freezing, DrawingPad input lock,
    /// live SFX volume slider (persisted via PlayerPrefs), Codex access, and Return to Main Menu.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [Header("HUD Trigger & Panel")]
        [SerializeField] private Button pauseToggleButton;
        [SerializeField] private GameObject pausePanelRoot;

        [Header("Menu Controls")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button codexButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Text sfxVolumeLabel;
        [SerializeField] private Button mainMenuButton;

        [Header("System References")]
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private ProceduralSfxManager sfxManager;
        [SerializeField] private SpellCodexUI spellCodexUI;
        [SerializeField] private SettingsUI settingsUI;

        public bool IsPaused => _isPaused;

        private bool _isPaused;
        private bool _canPause;
        private bool _wasDrawingPadEnabled;

        private Action _onOpenCodex;
        private Action _onReturnToMainMenu;

        private void Awake()
        {
            if (drawingPad == null) drawingPad = FindFirstObjectByType<DrawingPad>();
            if (sfxManager == null) sfxManager = FindFirstObjectByType<ProceduralSfxManager>();
            if (spellCodexUI == null) spellCodexUI = FindFirstObjectByType<SpellCodexUI>(FindObjectsInactive.Include);
            if (settingsUI == null) settingsUI = FindFirstObjectByType<SettingsUI>(FindObjectsInactive.Include);

            if (pausePanelRoot != null)
            {
                pausePanelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (pauseToggleButton != null) pauseToggleButton.onClick.AddListener(HandlePauseButtonClicked);
            if (resumeButton != null) resumeButton.onClick.AddListener(HandleResumeClicked);
            if (codexButton != null) codexButton.onClick.AddListener(HandleCodexClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleSettingsClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(HandleMainMenuClicked);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.AddListener(HandleVolumeChanged);
            LocalizationManager.OnLanguageChanged += RefreshLocalizedTexts;
            RefreshLocalizedTexts();
        }

        private void OnDisable()
        {
            if (pauseToggleButton != null) pauseToggleButton.onClick.RemoveListener(HandlePauseButtonClicked);
            if (resumeButton != null) resumeButton.onClick.RemoveListener(HandleResumeClicked);
            if (codexButton != null) codexButton.onClick.RemoveListener(HandleCodexClicked);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(HandleSettingsClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.RemoveListener(HandleMainMenuClicked);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.RemoveListener(HandleVolumeChanged);
            LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
        }

        private void RefreshLocalizedTexts()
        {
            if (pausePanelRoot != null)
            {
                Transform titleTr = pausePanelRoot.transform.Find("CardFrame/CardFill/TitleText");
                if (titleTr != null)
                {
                    Text t = titleTr.GetComponent<Text>();
                    if (t != null) t.text = LocalizationManager.Get("pause_title");
                }
            }

            SetBtnLabel(resumeButton, "pause_resume");
            SetBtnLabel(codexButton, "menu_codex");
            SetBtnLabel(settingsButton, "menu_settings");
            SetBtnLabel(mainMenuButton, "pause_main_menu");
            SyncVolumeUi();
        }

        private static void SetBtnLabel(Button btn, string key)
        {
            if (btn == null) return;
            Text lbl = btn.GetComponentInChildren<Text>(true);
            if (lbl != null) lbl.text = LocalizationManager.Get(key);
        }

        private void OnDestroy()
        {
            if (_isPaused)
            {
                Time.timeScale = 1f;
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            if (settingsUI != null && settingsUI.IsOpen)
            {
                ProceduralSfxManager.PlayUiClickGlobal();
                settingsUI.Hide();
                return;
            }

            if (spellCodexUI != null && spellCodexUI.IsOpen)
            {
                ProceduralSfxManager.PlayUiClickGlobal();
                spellCodexUI.Hide();
                return;
            }

            if (!_canPause)
            {
                return;
            }

            if (_isPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }

        public void ConfigureCallbacks(Action onOpenCodex, Action onReturnToMainMenu)
        {
            _onOpenCodex = onOpenCodex;
            _onReturnToMainMenu = onReturnToMainMenu;
        }

        public void SetPauseAvailable(bool available)
        {
            _canPause = available;
            if (pauseToggleButton != null)
            {
                pauseToggleButton.gameObject.SetActive(available);
            }

            if (!available && _isPaused)
            {
                ForceCloseWithoutRestoringPad();
            }
        }

        public void Pause()
        {
            if (_isPaused || !_canPause)
            {
                return;
            }

            _isPaused = true;
            Time.timeScale = 0f;

            if (drawingPad != null)
            {
                _wasDrawingPadEnabled = drawingPad.enabled;
                drawingPad.CancelCurrentGesture();
                drawingPad.enabled = false;
            }

            SyncVolumeUi();

            if (pausePanelRoot != null)
            {
                pausePanelRoot.SetActive(true);
            }
        }

        public void Resume()
        {
            if (!_isPaused)
            {
                return;
            }

            _isPaused = false;
            Time.timeScale = 1f;

            settingsUI?.Hide();
            if (pausePanelRoot != null)
            {
                pausePanelRoot.SetActive(false);
            }

            if (drawingPad != null)
            {
                drawingPad.enabled = _wasDrawingPadEnabled;
            }
        }

        public void ForceCloseWithoutRestoringPad()
        {
            _isPaused = false;
            Time.timeScale = 1f;
            settingsUI?.Hide();
            if (pausePanelRoot != null)
            {
                pausePanelRoot.SetActive(false);
            }
        }

        private void HandlePauseButtonClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            if (_isPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }

        private void HandleResumeClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            Resume();
        }

        private void HandleCodexClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            _onOpenCodex?.Invoke();
        }

        private void HandleSettingsClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            if (settingsUI == null)
            {
                settingsUI = FindFirstObjectByType<SettingsUI>(FindObjectsInactive.Include);
            }
            settingsUI?.Show();
        }

        private void HandleMainMenuClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            ForceCloseWithoutRestoringPad();
            _onReturnToMainMenu?.Invoke();
        }

        private void HandleVolumeChanged(float value)
        {
            if (sfxManager == null)
            {
                sfxManager = ProceduralSfxManager.Instance;
            }

            sfxManager?.SetMasterVolume(value);
            AudioManager.Instance?.SetMasterVolume(value);
            UpdateVolumeLabel(value);
        }

        private void SyncVolumeUi()
        {
            if (sfxManager == null)
            {
                sfxManager = ProceduralSfxManager.Instance;
            }

            float vol = AudioManager.Instance != null
                ? AudioManager.Instance.MasterVolume
                : (sfxManager != null ? sfxManager.MasterVolume : 0.65f);
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.SetValueWithoutNotify(vol);
            }

            UpdateVolumeLabel(vol);
        }

        private void UpdateVolumeLabel(float volume)
        {
            if (sfxVolumeLabel != null)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(volume) * 100f);
                sfxVolumeLabel.text = LocalizationManager.Format("pause_sfx_vol", pct);
            }
        }
    }
}
