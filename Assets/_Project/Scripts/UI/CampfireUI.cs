using System;
using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using Game.Core;
using Game.Feedback;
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

        [Header("Kanji Upgrade Picker Stage")]
        [SerializeField] private GameObject upgradePickerGroup;
        [SerializeField] private Transform upgradeListContainer;
        [SerializeField] private Button upgradeBackButton;
        [SerializeField] private Font boldFont;
        [SerializeField] private Font regularFont;

        [Header("Outcome Stage")]
        [SerializeField] private GameObject outcomeGroup;
        [SerializeField] private Text outcomeText;
        [SerializeField] private Button returnToMapButton;

        [Header("Theme Sprites")]
        [SerializeField] private Sprite optionNormalSprite;  // UIFrame_3
        [SerializeField] private Sprite optionPressedSprite; // UIFrame_5

        private Action _onRestSelected;
        private Action _onSharpenSelected;
        private Action<SpellData> _onUpgradeSpellSelected;
        private Action _onReturnToMap;
        private readonly List<SpellData> _upgradeableSpells = new List<SpellData>();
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
            if (upgradeBackButton != null) upgradeBackButton.onClick.AddListener(HandleUpgradeBackClicked);
            if (returnToMapButton != null) returnToMapButton.onClick.AddListener(HandleReturnClicked);
        }

        private void OnDisable()
        {
            if (restButton != null) restButton.onClick.RemoveListener(HandleRestClicked);
            if (sharpenButton != null) sharpenButton.onClick.RemoveListener(HandleSharpenClicked);
            if (upgradeBackButton != null) upgradeBackButton.onClick.RemoveListener(HandleUpgradeBackClicked);
            if (returnToMapButton != null) returnToMapButton.onClick.RemoveListener(HandleReturnClicked);
        }

        public void Show(
            int currentHp,
            int maxHp,
            int currentDamageBonus,
            int healAmount,
            int sharpenBonus,
            Action onRestSelected,
            Action onSharpenSelected,
            List<SpellData> upgradeableSpells = null,
            Action<SpellData> onUpgradeSpellSelected = null)
        {
            _isShowing = true;
            _onRestSelected = onRestSelected;
            _onSharpenSelected = onSharpenSelected;
            _onUpgradeSpellSelected = onUpgradeSpellSelected;
            _onReturnToMap = null;

            _upgradeableSpells.Clear();
            if (upgradeableSpells != null)
            {
                for (int i = 0; i < upgradeableSpells.Count; i++)
                {
                    if (upgradeableSpells[i] != null) _upgradeableSpells.Add(upgradeableSpells[i]);
                }
            }

            WirePressHighlights();
            ResetOptionVisuals();

            if (titleText != null) titleText.text = LocalizationManager.Get("camp_title");
            UpdateStatusText(currentHp, maxHp, currentDamageBonus);

            if (restButtonLabel != null)
            {
                restButtonLabel.text = LocalizationManager.Format("camp_rest_btn", healAmount);
            }

            if (sharpenButtonLabel != null)
            {
                if (_onUpgradeSpellSelected != null && _upgradeableSpells.Count > 0)
                {
                    sharpenButtonLabel.text = LocalizationManager.Get("camp_upgrade_btn");
                }
                else if (_onUpgradeSpellSelected != null)
                {
                    sharpenButtonLabel.text = LocalizationManager.Get("camp_mastered_btn");
                }
                else
                {
                    sharpenButtonLabel.text = LocalizationManager.Get("camp_upgrade_btn");
                }
            }

            if (upgradeBackButton != null)
            {
                Text bl = upgradeBackButton.GetComponentInChildren<Text>(true);
                if (bl != null) bl.text = LocalizationManager.Get("camp_back");
            }
            if (returnToMapButton != null)
            {
                Text rl = returnToMapButton.GetComponentInChildren<Text>(true);
                if (rl != null) rl.text = LocalizationManager.Get("res_return_map");
            }

            if (choicesGroup != null) choicesGroup.SetActive(true);
            if (upgradePickerGroup != null) upgradePickerGroup.SetActive(false);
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
            _onUpgradeSpellSelected = null;
            _onReturnToMap = onReturnToMap;

            UpdateStatusText(updatedHp, maxHp, updatedDamageBonus);
            if (outcomeText != null) outcomeText.text = outcomeMessage;

            if (choicesGroup != null) choicesGroup.SetActive(false);
            if (upgradePickerGroup != null) upgradePickerGroup.SetActive(false);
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
                ? LocalizationManager.Format("camp_status_bonus", hp, maxHp, damageBonus)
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
            ProceduralSfxManager.PlayUiClickGlobal();
            HapticManager.Instance?.Light();

            if (_onUpgradeSpellSelected != null && _upgradeableSpells.Count > 0 && upgradePickerGroup != null && upgradeListContainer != null)
            {
                OpenUpgradePicker();
                return;
            }

            Action cb = _onSharpenSelected;
            _onRestSelected = null;
            _onSharpenSelected = null;
            cb?.Invoke();
        }

        private void HandleUpgradeBackClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            HapticManager.Instance?.Light();
            if (upgradePickerGroup != null) upgradePickerGroup.SetActive(false);
            if (choicesGroup != null) choicesGroup.SetActive(true);
        }

        private void OpenUpgradePicker()
        {
            if (choicesGroup != null) choicesGroup.SetActive(false);
            if (outcomeGroup != null) outcomeGroup.SetActive(false);
            if (upgradePickerGroup != null) upgradePickerGroup.SetActive(true);

            for (int i = upgradeListContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(upgradeListContainer.GetChild(i).gameObject);
            }

            Font bFont = boldFont != null ? boldFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font rFont = regularFont != null ? regularFont : bFont;

            for (int i = 0; i < _upgradeableSpells.Count; i++)
            {
                SpellData sp = _upgradeableSpells[i];
                GameObject cardGo = new GameObject($"UpgradeSpell_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
                cardGo.transform.SetParent(upgradeListContainer, false);

                LayoutElement le = cardGo.GetComponent<LayoutElement>();
                le.minHeight = 96f;
                le.preferredHeight = 96f;

                Image bg = cardGo.GetComponent<Image>();
                if (optionNormalSprite != null) SumiUiStyle.ApplySlicedFrame(bg, optionNormalSprite, Color.white);

                Button btn = cardGo.GetComponent<Button>();
                btn.targetGraphic = bg;
                SpellData captured = sp;
                btn.onClick.AddListener(() =>
                {
                    HapticManager.Instance?.Light();
                    Action<SpellData> cb = _onUpgradeSpellSelected;
                    _onUpgradeSpellSelected = null;
                    _onRestSelected = null;
                    _onSharpenSelected = null;
                    cb?.Invoke(captured);
                });

                // Kanji Icon on left
                if (sp.kanjiIcon != null)
                {
                    GameObject icGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    icGo.transform.SetParent(cardGo.transform, false);
                    RectTransform icRt = icGo.GetComponent<RectTransform>();
                    icRt.anchorMin = new Vector2(0.03f, 0.14f);
                    icRt.anchorMax = new Vector2(0.18f, 0.86f);
                    icRt.offsetMin = Vector2.zero; icRt.offsetMax = Vector2.zero;
                    Image icImg = icGo.GetComponent<Image>();
                    icImg.sprite = sp.kanjiIcon;
                    icImg.preserveAspect = true;
                    icImg.raycastTarget = false;
                }

                // Title: Kesik -> Kesik+
                GameObject tGo = new GameObject("Name", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                tGo.transform.SetParent(cardGo.transform, false);
                RectTransform tRt = tGo.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0.20f, 0.50f);
                tRt.anchorMax = new Vector2(0.96f, 0.92f);
                tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
                Text tTxt = tGo.GetComponent<Text>();
                string spName = LocalizationManager.GetSpellName(sp);
                tTxt.text = $"{spName} → {spName}+";
                tTxt.font = bFont; tTxt.fontSize = 30;
                tTxt.alignment = TextAnchor.MiddleLeft;
                tTxt.color = SumiUiStyle.DeepInk;
                tTxt.raycastTarget = false;

                // Preview: +%30 Hasar etc.
                GameObject pGo = new GameObject("Preview", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                pGo.transform.SetParent(cardGo.transform, false);
                RectTransform pRt = pGo.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.20f, 0.08f);
                pRt.anchorMax = new Vector2(0.96f, 0.50f);
                pRt.offsetMin = Vector2.zero; pRt.offsetMax = Vector2.zero;
                Text pTxt = pGo.GetComponent<Text>();
                pTxt.text = FormatUpgradePreview(sp);
                pTxt.font = rFont; pTxt.fontSize = 24;
                pTxt.alignment = TextAnchor.MiddleLeft;
                pTxt.color = new Color(0.55f, 0.38f, 0.08f, 1f);
                pTxt.raycastTarget = false;
            }
        }

        public static string FormatUpgradePreview(SpellData spell)
        {
            if (spell == null) return LocalizationManager.Get("upg_attack");
            switch (spell.spellType)
            {
                case SpellType.Shield: return LocalizationManager.Get("upg_shield");
                case SpellType.Stun: return LocalizationManager.Get("upg_stun");
                case SpellType.Heal: return LocalizationManager.Get("upg_heal");
                case SpellType.Poison: return LocalizationManager.Get("upg_poison");
                default: return LocalizationManager.Get("upg_attack");
            }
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
