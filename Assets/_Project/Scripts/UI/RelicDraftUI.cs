using System;
using System.Collections.Generic;
using Game.Audio;
using Game.Core;
using Game.Feedback;
using Game.Relics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Displays a 3-choice Sumi-e modal ("TILSIM SEÇ") after Chest rewards or Floor 2/4 combat victories.
    /// </summary>
    public class RelicDraftUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Transform cardsContainer;

        [Header("Theme Assets")]
        [SerializeField] private Sprite cardFrameSprite;      // UIFrame_3
        [SerializeField] private Sprite cardPressedSprite;    // UIFrame_5
        [SerializeField] private Font boldFont;
        [SerializeField] private Font regularFont;

        private Action<RelicData> _onRelicSelected;
        private bool _isShowing;

        private void Awake()
        {
            if (!_isShowing && panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        public void Show(IReadOnlyList<RelicData> choices, Action<RelicData> onRelicSelected)
        {
            _onRelicSelected = onRelicSelected;

            if (choices == null || choices.Count == 0)
            {
                Action<RelicData> cb = _onRelicSelected;
                _onRelicSelected = null;
                Hide();
                cb?.Invoke(null);
                return;
            }

            _isShowing = true;
            BuildChoiceCards(choices);

            GameObject target = panelRoot != null ? panelRoot : gameObject;
            target.SetActive(true);
            target.transform.SetAsLastSibling();
        }

        public void Hide()
        {
            _isShowing = false;
            _onRelicSelected = null;
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void BuildChoiceCards(IReadOnlyList<RelicData> choices)
        {
            if (cardsContainer == null)
            {
                return;
            }

            for (int i = cardsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(cardsContainer.GetChild(i).gameObject);
            }

            Font titleFont = boldFont != null ? boldFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font bodyFont = regularFont != null ? regularFont : titleFont;

            for (int i = 0; i < choices.Count; i++)
            {
                RelicData relic = choices[i];
                if (relic == null)
                {
                    continue;
                }

                GameObject cardGo = new GameObject($"RelicCard_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
                cardGo.transform.SetParent(cardsContainer, false);

                LayoutElement le = cardGo.GetComponent<LayoutElement>();
                le.minHeight = 200f;
                le.preferredHeight = 210f;

                Image cardImg = cardGo.GetComponent<Image>();
                SumiUiStyle.ApplySlicedFrame(cardImg, cardFrameSprite, Color.white);

                Button btn = cardGo.GetComponent<Button>();
                btn.transition = Selectable.Transition.None;

                // Left: 24x24 icon at 3x = 72x72
                GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconGo.transform.SetParent(cardGo.transform, false);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0f, 0.5f);
                iconRt.anchorMax = new Vector2(0f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = new Vector2(82f, 0f);
                iconRt.sizeDelta = new Vector2(72f, 72f); // exact 3x of 24x24

                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = relic.icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                iconImg.color = Color.white;

                // Right: Name (top) + Description (bottom)
                GameObject nameGo = new GameObject("NameText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                nameGo.transform.SetParent(cardGo.transform, false);
                RectTransform nameRt = nameGo.GetComponent<RectTransform>();
                nameRt.anchorMin = new Vector2(0f, 0.54f);
                nameRt.anchorMax = new Vector2(1f, 0.90f);
                nameRt.offsetMin = new Vector2(146f, 0f);
                nameRt.offsetMax = new Vector2(-30f, 0f);

                Text nameTxt = nameGo.GetComponent<Text>();
                nameTxt.font = titleFont;
                nameTxt.fontSize = 34;
                nameTxt.alignment = TextAnchor.LowerLeft;
                nameTxt.color = SumiUiStyle.DeepInk;
                nameTxt.raycastTarget = false;
                nameTxt.text = LocalizationManager.GetRelicName(relic);

                GameObject descGo = new GameObject("DescriptionText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                descGo.transform.SetParent(cardGo.transform, false);
                RectTransform descRt = descGo.GetComponent<RectTransform>();
                descRt.anchorMin = new Vector2(0f, 0.10f);
                descRt.anchorMax = new Vector2(1f, 0.52f);
                descRt.offsetMin = new Vector2(146f, 0f);
                descRt.offsetMax = new Vector2(-30f, 0f);

                Text descTxt = descGo.GetComponent<Text>();
                descTxt.font = bodyFont;
                descTxt.fontSize = 24;
                descTxt.alignment = TextAnchor.UpperLeft;
                descTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                descTxt.verticalOverflow = VerticalWrapMode.Overflow;
                descTxt.color = SumiUiStyle.DeepInk;
                descTxt.raycastTarget = false;
                descTxt.text = LocalizationManager.GetRelicDescription(relic);

                // Press highlight: switches UIFrame_3 -> UIFrame_5 while touched
                EventTrigger trigger = cardGo.AddComponent<EventTrigger>();
                var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                downEntry.callback.AddListener(_ =>
                {
                    SumiUiStyle.ApplySlicedFrame(cardImg, cardPressedSprite != null ? cardPressedSprite : cardFrameSprite, Color.white);
                    nameTxt.color = SumiUiStyle.ParchmentLight;
                    descTxt.color = SumiUiStyle.ParchmentLight;
                });
                trigger.triggers.Add(downEntry);

                var upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                upEntry.callback.AddListener(_ =>
                {
                    SumiUiStyle.ApplySlicedFrame(cardImg, cardFrameSprite, Color.white);
                    nameTxt.color = SumiUiStyle.DeepInk;
                    descTxt.color = SumiUiStyle.DeepInk;
                });
                trigger.triggers.Add(upEntry);

                RelicData captured = relic;
                btn.onClick.AddListener(() =>
                {
                    if (AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlayRelicPick();
                    }
                    else
                    {
                        ProceduralSfxManager.PlayUiClickGlobal();
                    }
                    HapticManager.Instance?.Light();
                    Action<RelicData> cb = _onRelicSelected;
                    _onRelicSelected = null;
                    Hide();
                    cb?.Invoke(captured);
                });
            }
        }
    }
}
