using System;
using Game.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Displays the Rest room panel with current HP and a "+35 HP Dinlen" action button.
    /// </summary>
    public class RestPanelUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text hpInfoText;
        [SerializeField] private Button healButton;
        [SerializeField] private Text healButtonLabel;

        private Action _onConfirmRest;

        private void OnEnable()
        {
            if (healButton != null)
            {
                healButton.onClick.AddListener(HandleHealClicked);
            }
        }

        private void OnDisable()
        {
            if (healButton != null)
            {
                healButton.onClick.RemoveListener(HandleHealClicked);
            }
        }

        public void Show(int currentHp, int maxHp, int healAmount, Action onConfirmRest)
        {
            _onConfirmRest = onConfirmRest;

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
            else
            {
                gameObject.SetActive(true);
            }

            int afterHp = Mathf.Min(maxHp, currentHp + healAmount);

            if (hpInfoText != null)
            {
                hpInfoText.text = $"Mevcut Can: {currentHp} / {maxHp}\nDinlenme Sonrası: {afterHp} / {maxHp}";
            }

            if (healButtonLabel != null)
            {
                healButtonLabel.text = $"+{healAmount} HP Dinlen";
            }
        }

        public void Hide()
        {
            _onConfirmRest = null;
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void HandleHealClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            Action callback = _onConfirmRest;
            _onConfirmRest = null;
            callback?.Invoke();
        }
    }
}
