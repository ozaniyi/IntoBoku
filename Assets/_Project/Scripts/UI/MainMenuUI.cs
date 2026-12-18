using System;
using Game.Audio;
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
        [SerializeField] private Button quitButton;

        private Action _onPlayClicked;
        private Action _onDojoClicked;
        private Action _onCodexClicked;

        private void Awake()
        {
            TryApplyKanjiFont();
        }

        private void OnEnable()
        {
            if (playButton != null) playButton.onClick.AddListener(HandlePlayClicked);
            if (dojoButton != null) dojoButton.onClick.AddListener(HandleDojoClicked);
            if (codexButton != null) codexButton.onClick.AddListener(HandleCodexClicked);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuitClicked);
        }

        private void OnDisable()
        {
            if (playButton != null) playButton.onClick.RemoveListener(HandlePlayClicked);
            if (dojoButton != null) dojoButton.onClick.RemoveListener(HandleDojoClicked);
            if (codexButton != null) codexButton.onClick.RemoveListener(HandleCodexClicked);
            if (quitButton != null) quitButton.onClick.RemoveListener(HandleQuitClicked);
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
