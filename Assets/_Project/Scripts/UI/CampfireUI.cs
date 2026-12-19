using System;
using Game.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Two-choice Campfire (Kamp Ateşi) decision modal replacing the single-action Rest room:
    /// 1) Dinlen (+35 HP)  2) Mürekkep Bile (+2 flat damage to all attack spells for the run).
    /// Protected by _isShowing so Unity's first-activation Awake() never hides an active Show() call.
    /// </summary>
    public class CampfireUI : MonoBehaviour
    {
        [Header("Panel & Header")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Image campfireIconImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Text statusText;

        [Header("Choice Stage")]
        [SerializeField] private GameObject choicesGroup;
        [SerializeField] private Button restButton;
        [SerializeField] private Image restButtonImage;
        [SerializeField] private Text restButtonLabel;
        [SerializeField] private Button sharpenButton;
        [SerializeField] private Image sharpenButtonImage;
        [SerializeField] private Text sharpenButtonLabel;

        [Header("Outcome Stage")]
        [SerializeField] private GameObject outcomeGroup;
        [SerializeField] private Text outcomeText;
        [SerializeField] private Button returnToMapButton;

        [Header("Theme Sprites")]
        [SerializeField] private Sprite optionNormalSprite;  // UIFrame_3
        [SerializeField] private Sprite optionPressedSprite; // UIFrame_5

        private Action _onRestSelected;
        private Action _onSharpenSelected;
        private Action _onReturnToMap;
        private bool _isShowing;
        private bool _pressHighlightsWired;

        private void Awake()
        {
            WirePressHighlights();
            if (!_isShowing && panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (restButton != null) restButton.onClick.AddListener(HandleRestClicked);
            if (sharpenButton != null) sharpenButton.onClick.AddListener(HandleSharpenClicked);
            if (returnToMapButton != null) returnToMapButton.onClick.AddListener(HandleReturnClicked);
        }

        private void OnDisable()
        {
            if (restButton != null) restButton.onClick.RemoveListener(HandleRestClicked);
            if (sharpenButton != null) sharpenButton.onClick.RemoveListener(HandleSharpenClicked);
            if (returnToMapButton != null) returnToMapButton.onClick.RemoveListener(HandleReturnClicked);
        }

        public void Show(
            int currentHp,
            int maxHp,
            int currentDamageBonus,
            int healAmount,
            int sharpenBonus,
            Action onRestSelected,
            Action onSharpenSelected)
        {
            _isShowing = true;
            _onRestSelected = onRestSelected;
            _onSharpenSelected = onSharpenSelected;
            _onReturnToMap = null;

            WirePressHighlights();
            ResetOptionVisuals();

            if (titleText != null) titleText.text = "KAMP ATEŞİ";
            UpdateStatusText(currentHp, maxHp, currentDamageBonus);

            if (restButtonLabel != null)
            {
                restButtonLabel.text = $"Dinlen\n+{healAmount} HP Yenile";
            }

            if (sharpenButtonLabel != null)
            {
                sharpenButtonLabel.text = $"Mürekkep Bile\nTüm saldırı büyülerine +{sharpenBonus} Hasar";
            }

            if (choicesGroup != null) choicesGroup.SetActive(true);
            if (outcomeGroup != null) outcomeGroup.SetActive(false);

            GameObject target = panelRoot != null ? panelRoot : gameObject;
            target.SetActive(true);
            target.transform.SetAsLastSibling();
        }

        public void ShowOutcome(
            string outcomeMessage,
            int updatedHp,
            int maxHp,
            int updatedDamageBonus,
            Action onReturnToMap)
        {
            _isShowing = true;
            _onRestSelected = null;
            _onSharpenSelected = null;
            _onReturnToMap = onReturnToMap;

            UpdateStatusText(updatedHp, maxHp, updatedDamageBonus);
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
            _onRestSelected = null;
            _onSharpenSelected = null;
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

        private void UpdateStatusText(int hp, int maxHp, int damageBonus)
        {
            if (statusText == null)
            {
                return;
            }

            statusText.text = damageBonus > 0
                ? $"HP: {hp} / {maxHp}  •  Mürekkep Bileme: +{damageBonus} Hasar"
                : $"HP: {hp} / {maxHp}";
        }

        private void HandleRestClicked()
        {
            Action cb = _onRestSelected;
            _onRestSelected = null;
            _onSharpenSelected = null;
            cb?.Invoke();
        }

        private void HandleSharpenClicked()
        {
            Action cb = _onSharpenSelected;
            _onRestSelected = null;
            _onSharpenSelected = null;
            cb?.Invoke();
        }

        private void HandleReturnClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            Action cb = _onReturnToMap;
            _onReturnToMap = null;
            Hide();
            cb?.Invoke();
        }

        private void ResetOptionVisuals()
        {
            if (restButtonImage != null && optionNormalSprite != null)
            {
                SumiUiStyle.ApplySlicedFrame(restButtonImage, optionNormalSprite, Color.white);
            }
            if (restButtonLabel != null) restButtonLabel.color = SumiUiStyle.DeepInk;

            if (sharpenButtonImage != null && optionNormalSprite != null)
            {
                SumiUiStyle.ApplySlicedFrame(sharpenButtonImage, optionNormalSprite, Color.white);
            }
            if (sharpenButtonLabel != null) sharpenButtonLabel.color = SumiUiStyle.DeepInk;
        }

        private void WirePressHighlights()
        {
            if (_pressHighlightsWired)
            {
                return;
            }

            AttachPressHighlight(restButton, restButtonImage, restButtonLabel);
            AttachPressHighlight(sharpenButton, sharpenButtonImage, sharpenButtonLabel);
            _pressHighlightsWired = true;
        }

        private void AttachPressHighlight(Button btn, Image img, Text lbl)
        {
            if (btn == null || img == null)
            {
                return;
            }

            btn.transition = Selectable.Transition.None;
            EventTrigger trigger = btn.GetComponent<EventTrigger>();
            if (trigger == null)
            {
                trigger = btn.gameObject.AddComponent<EventTrigger>();
            }

            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ =>
            {
                if (optionPressedSprite != null) SumiUiStyle.ApplySlicedFrame(img, optionPressedSprite, Color.white);
                if (lbl != null) lbl.color = SumiUiStyle.ParchmentLight;
            });
            trigger.triggers.Add(down);

            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ =>
            {
                if (optionNormalSprite != null) SumiUiStyle.ApplySlicedFrame(img, optionNormalSprite, Color.white);
                if (lbl != null) lbl.color = SumiUiStyle.DeepInk;
            });
            trigger.triggers.Add(up);
        }
    }
}
