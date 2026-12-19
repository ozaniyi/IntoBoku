using System;
using Game.Audio;
using Game.Feedback;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Displays risk-reward Shrine (Tapınak) narrative events with 2 choices and a clean outcome screen.
    /// Protected by _isShowing so Unity's first-activation Awake() never hides an active Show() call.
    /// </summary>
    public class ShrineEventUI : MonoBehaviour
    {
        [Header("Panel & Header")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Image shrineIconImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private Text hpStatusText;

        [Header("Choice Stage")]
        [SerializeField] private GameObject choicesGroup;
        [SerializeField] private Button optionAButton;
        [SerializeField] private Text optionALabel;
        [SerializeField] private Button optionBButton;
        [SerializeField] private Text optionBLabel;
        [SerializeField] private Button optionCButton;
        [SerializeField] private Text optionCLabel;

        [Header("Outcome Stage")]
        [SerializeField] private GameObject outcomeGroup;
        [SerializeField] private Text outcomeText;
        [SerializeField] private Button returnToMapButton;

        private Action _onOptionA;
        private Action _onOptionB;
        private Action _onOptionC;
        private Action _onReturnToMap;
        private bool _isShowing;

        private void Awake()
        {
            if (!_isShowing && panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (optionAButton != null) optionAButton.onClick.AddListener(HandleOptionAClicked);
            if (optionBButton != null) optionBButton.onClick.AddListener(HandleOptionBClicked);
            if (optionCButton != null) optionCButton.onClick.AddListener(HandleOptionCClicked);
            if (returnToMapButton != null) returnToMapButton.onClick.AddListener(HandleReturnClicked);
        }

        private void OnDisable()
        {
            if (optionAButton != null) optionAButton.onClick.RemoveListener(HandleOptionAClicked);
            if (optionBButton != null) optionBButton.onClick.RemoveListener(HandleOptionBClicked);
            if (optionCButton != null) optionCButton.onClick.RemoveListener(HandleOptionCClicked);
            if (returnToMapButton != null) returnToMapButton.onClick.RemoveListener(HandleReturnClicked);
        }

        public void ShowEvent(
            string title,
            string description,
            int currentHp,
            int maxHp,
            string optionAText,
            bool optionAInteractable,
            Action onOptionA,
            string optionBText,
            Action onOptionB,
            bool optionBInteractable = true,
            string optionCText = null,
            Action onOptionC = null,
            int currentKoban = -1)
        {
            _isShowing = true;
            _onOptionA = onOptionA;
            _onOptionB = onOptionB;
            _onOptionC = onOptionC;
            _onReturnToMap = null;

            if (titleText != null) titleText.text = title;
            if (descriptionText != null) descriptionText.text = description;
            UpdateStatusText(currentHp, maxHp, currentKoban);

            if (optionALabel != null) optionALabel.text = optionAText;
            if (optionAButton != null) optionAButton.interactable = optionAInteractable;

            if (optionBLabel != null) optionBLabel.text = optionBText;
            if (optionBButton != null) optionBButton.interactable = optionBInteractable;

            bool hasThirdOption = !string.IsNullOrEmpty(optionCText) && optionCButton != null;
            if (optionCButton != null)
            {
                optionCButton.gameObject.SetActive(hasThirdOption);
                optionCButton.interactable = hasThirdOption;
                if (optionCLabel != null && hasThirdOption)
                {
                    optionCLabel.text = optionCText;
                }
            }

            ApplyChoiceButtonLayout(hasThirdOption);

            if (choicesGroup != null) choicesGroup.SetActive(true);
            if (outcomeGroup != null) outcomeGroup.SetActive(false);

            GameObject target = panelRoot != null ? panelRoot : gameObject;
            target.SetActive(true);
            target.transform.SetAsLastSibling();
        }

        public void ShowOutcome(string outcomeMessage, int updatedHp, int updatedMaxHp, Action onReturnToMap, int updatedKoban = -1)
        {
            _isShowing = true;
            _onOptionA = null;
            _onOptionB = null;
            _onOptionC = null;
            _onReturnToMap = onReturnToMap;

            UpdateStatusText(updatedHp, updatedMaxHp, updatedKoban);
            if (outcomeText != null) outcomeText.text = outcomeMessage;

            if (choicesGroup != null) choicesGroup.SetActive(false);
            if (outcomeGroup != null) outcomeGroup.SetActive(true);

            GameObject target = panelRoot != null ? panelRoot : gameObject;
            target.SetActive(true);
            target.transform.SetAsLastSibling();
        }

        public void Hide()
        {
            _isShowing = false;
            _onOptionA = null;
            _onOptionB = null;
            _onOptionC = null;
            _onReturnToMap = null;

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void UpdateStatusText(int hp, int maxHp, int koban)
        {
            if (hpStatusText == null)
            {
                return;
            }

            hpStatusText.text = koban >= 0
                ? $"HP: {hp} / {maxHp}  •  Koban: {koban}"
                : $"HP: {hp} / {maxHp}";
        }

        private void ApplyChoiceButtonLayout(bool threeOptions)
        {
            RectTransform rtA = optionAButton != null ? optionAButton.GetComponent<RectTransform>() : null;
            RectTransform rtB = optionBButton != null ? optionBButton.GetComponent<RectTransform>() : null;
            RectTransform rtC = optionCButton != null ? optionCButton.GetComponent<RectTransform>() : null;

            if (threeOptions)
            {
                if (rtA != null) { rtA.anchorMin = new Vector2(0f, 0.690f); rtA.anchorMax = new Vector2(1f, 0.980f); rtA.offsetMin = Vector2.zero; rtA.offsetMax = Vector2.zero; }
                if (rtB != null) { rtB.anchorMin = new Vector2(0f, 0.355f); rtB.anchorMax = new Vector2(1f, 0.645f); rtB.offsetMin = Vector2.zero; rtB.offsetMax = Vector2.zero; }
                if (rtC != null) { rtC.anchorMin = new Vector2(0f, 0.020f); rtC.anchorMax = new Vector2(1f, 0.310f); rtC.offsetMin = Vector2.zero; rtC.offsetMax = Vector2.zero; }
            }
            else
            {
                if (rtA != null) { rtA.anchorMin = new Vector2(0f, 0.540f); rtA.anchorMax = new Vector2(1f, 0.960f); rtA.offsetMin = Vector2.zero; rtA.offsetMax = Vector2.zero; }
                if (rtB != null) { rtB.anchorMin = new Vector2(0f, 0.040f); rtB.anchorMax = new Vector2(1f, 0.460f); rtB.offsetMin = Vector2.zero; rtB.offsetMax = Vector2.zero; }
            }
        }

        private void HandleOptionAClicked()
        {
            HapticManager.Instance?.Light();
            Action cb = _onOptionA;
            _onOptionA = null;
            _onOptionB = null;
            _onOptionC = null;
            cb?.Invoke();
        }

        private void HandleOptionBClicked()
        {
            HapticManager.Instance?.Light();
            Action cb = _onOptionB;
            _onOptionA = null;
            _onOptionB = null;
            _onOptionC = null;
            cb?.Invoke();
        }

        private void HandleOptionCClicked()
        {
            HapticManager.Instance?.Light();
            Action cb = _onOptionC;
            _onOptionA = null;
            _onOptionB = null;
            _onOptionC = null;
            cb?.Invoke();
        }

        private void HandleReturnClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            HapticManager.Instance?.Light();
            Action cb = _onReturnToMap;
            _onReturnToMap = null;
            Hide();
            cb?.Invoke();
        }
    }
}
