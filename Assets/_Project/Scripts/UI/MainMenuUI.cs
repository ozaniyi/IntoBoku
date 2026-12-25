using System;
using Game.Audio;
using Game.Core;
using Game.Feedback;
using Game.Run;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Entry Main Menu panel with warm parchment/ink aesthetics: Play, Kanji Codex, and Quit.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text emblemKanjiText;
        [SerializeField] private Button playButton;
        [SerializeField] private Button dojoButton;
        [SerializeField] private Button codexButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button languageToggleButton;
        [SerializeField] private Text languageToggleLabel;
        [SerializeField] private Button quitButton;
        [SerializeField] private Text careerRecordsText;
        [SerializeField] private SettingsUI settingsUI;

        [Header("Ascension (Mürekkep Laneti) Selector")]
        [SerializeField] private GameObject ascensionSelectorRoot;
        [SerializeField] private Button ascensionPrevButton;
        [SerializeField] private Button ascensionNextButton;
        [SerializeField] private Text ascensionLevelText;
        [SerializeField] private Text ascensionSummaryText;

        private Action _onPlayClicked;
        private Action _onDojoClicked;
        private Action _onCodexClicked;

        private void Awake()
        {
            TryApplyKanjiFont();
        }

        private void Start()
        {
            RefreshAscensionSelector();
            RefreshCareerRecordsBanner();
        }

        private void OnEnable()
        {
            if (playButton != null) playButton.onClick.AddListener(HandlePlayClicked);
            if (dojoButton != null) dojoButton.onClick.AddListener(HandleDojoClicked);
            if (codexButton != null) codexButton.onClick.AddListener(HandleCodexClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleSettingsClicked);
            if (languageToggleButton != null) languageToggleButton.onClick.AddListener(HandleLanguageToggleClicked);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuitClicked);
            if (ascensionPrevButton != null) ascensionPrevButton.onClick.AddListener(HandleAscensionPrevClicked);
            if (ascensionNextButton != null) ascensionNextButton.onClick.AddListener(HandleAscensionNextClicked);

            LocalizationManager.OnLanguageChanged += RefreshLocalizedTexts;
            RefreshLocalizedTexts();
        }

        private void OnDisable()
        {
            if (playButton != null) playButton.onClick.RemoveListener(HandlePlayClicked);
            if (dojoButton != null) dojoButton.onClick.RemoveListener(HandleDojoClicked);
            if (codexButton != null) codexButton.onClick.RemoveListener(HandleCodexClicked);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(HandleSettingsClicked);
            if (languageToggleButton != null) languageToggleButton.onClick.RemoveListener(HandleLanguageToggleClicked);
            if (quitButton != null) quitButton.onClick.RemoveListener(HandleQuitClicked);
            if (ascensionPrevButton != null) ascensionPrevButton.onClick.RemoveListener(HandleAscensionPrevClicked);
            if (ascensionNextButton != null) ascensionNextButton.onClick.RemoveListener(HandleAscensionNextClicked);
            LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
        }

        private void RefreshLocalizedTexts()
        {
            SetButtonText(playButton, LocalizationManager.Get("menu_play"));
            SetButtonText(dojoButton, LocalizationManager.Get("menu_dojo"));
            SetButtonText(codexButton, LocalizationManager.Get("menu_codex"));
            SetButtonText(quitButton, LocalizationManager.Get("menu_quit"));
            SetButtonText(settingsButton, LocalizationManager.Get("menu_settings"));

            if (languageToggleLabel != null)
            {
                languageToggleLabel.text = LocalizationManager.IsEnglish ? "EN" : "TR";
            }

            RefreshAscensionSelector();
            RefreshCareerRecordsBanner();
        }

        private static void SetButtonText(Button btn, string text)
        {
            if (btn == null) return;
            Text lbl = btn.GetComponentInChildren<Text>(true);
            if (lbl != null) lbl.text = text;
        }

        private void HandleLanguageToggleClicked()
        {
            LocalizationManager.ToggleLanguage();
            ProceduralSfxManager.PlayUiClickGlobal();
            HapticManager.Instance?.Light();
        }

        public void Show(Action onPlayClicked, Action onCodexClicked, Action onDojoClicked = null)
        {
            _onPlayClicked = onPlayClicked;
            _onCodexClicked = onCodexClicked;
            _onDojoClicked = onDojoClicked;

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
            else
            {
                gameObject.SetActive(true);
            }

            RefreshAscensionSelector();
            RefreshCareerRecordsBanner();
        }

        public void RefreshAscensionSelector()
        {
            if (ascensionSelectorRoot == null)
            {
                return;
            }

            int maxUnlocked = RunStatsTracker.MaxAscensionUnlocked;
            if (maxUnlocked <= 0)
            {
                ascensionSelectorRoot.SetActive(false);
                return;
            }

            ascensionSelectorRoot.SetActive(true);
            CanvasGroup cg = ascensionSelectorRoot.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
            int selected = RunStatsTracker.SelectedAscension;

            if (ascensionLevelText != null)
            {
                ascensionLevelText.text = RunStatsTracker.GetAscensionName(selected);
                ascensionLevelText.color = selected > 0
                    ? new Color(0.702f, 0.149f, 0.118f, 1f) // #B3261E crimson for active curse
                    : SumiUiStyle.DeepInk;
            }

            if (ascensionSummaryText != null)
            {
                ascensionSummaryText.text = RunStatsTracker.GetAscensionSummary(selected);
            }

            if (ascensionPrevButton != null)
            {
                ascensionPrevButton.interactable = selected > 0;
            }

            if (ascensionNextButton != null)
            {
                ascensionNextButton.interactable = selected < maxUnlocked;
            }
        }

        public void RefreshCareerRecordsBanner()
        {
            if (careerRecordsText == null)
            {
                return;
            }

            int totalRuns = RunStatsTracker.CareerTotalRuns;
            if (totalRuns <= 0)
            {
                careerRecordsText.gameObject.SetActive(false);
                return;
            }

            careerRecordsText.gameObject.SetActive(true);
            int maxAsc = RunStatsTracker.MaxAscensionUnlocked;
            string ascPart = maxAsc > 0
                ? LocalizationManager.Format("menu_career_curse", RunStatsTracker.GetAscensionRoman(maxAsc))
                : string.Empty;
            careerRecordsText.text = LocalizationManager.Format(
                "menu_career",
                RunStatsTracker.CareerTotalVictories,
                RunStatsTracker.CareerBestFloor,
                RunStatsTracker.CareerBestCombo,
                ascPart);
        }

        public void Hide()
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void HandlePlayClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            _onPlayClicked?.Invoke();
        }

        private void HandleDojoClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            _onDojoClicked?.Invoke();
        }

        private void HandleCodexClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            _onCodexClicked?.Invoke();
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

        private void HandleAscensionPrevClicked()
        {
            int cur = RunStatsTracker.SelectedAscension;
            if (cur > 0)
            {
                RunStatsTracker.SelectedAscension = cur - 1;
                ProceduralSfxManager.PlayUiClickGlobal();
                HapticManager.Instance?.Light();
                RefreshAscensionSelector();
            }
        }

        private void HandleAscensionNextClicked()
        {
            int cur = RunStatsTracker.SelectedAscension;
            int max = RunStatsTracker.MaxAscensionUnlocked;
            if (cur < max)
            {
                RunStatsTracker.SelectedAscension = cur + 1;
                ProceduralSfxManager.PlayUiClickGlobal();
                HapticManager.Instance?.Light();
                RefreshAscensionSelector();
            }
        }

        private void HandleQuitClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
#if UNITY_EDITOR
            Debug.Log("[MainMenuUI] Çıkış istendi (Editor Play Mode durduruluyor).");
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void TryApplyKanjiFont()
        {
            if (emblemKanjiText == null)
            {
                return;
            }

            string[] candidates = { "Yu Gothic Bold", "Yu Gothic UI Bold", "Yu Gothic", "MS Gothic" };
            try
            {
                Font kanjiFont = Font.CreateDynamicFontFromOSFont(candidates, 150);
                if (kanjiFont != null)
                {
                    emblemKanjiText.font = kanjiFont;
                }
            }
            catch
            {
                // Keep serialized fallback font
            }
        }
    }
}
