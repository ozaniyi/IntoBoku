using System.Collections.Generic;
using Game.Audio;
using Game.Core;
using Game.Relics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Horizontal top HUD strip displaying owned Relics as 48x48 (2x) pixel-art icons
    /// across both Map and Combat screens, with punch-scale trigger feedback and tap-to-inspect tooltip.
    /// </summary>
    public class RelicHudBar : MonoBehaviour
    {
        private class RelicIconEntry
        {
            public RelicData Data;
            public RectTransform Rect;
            public Image IconImage;
            public float PunchTimer;
        }

        [Header("References")]
        [SerializeField] private GameObject barRoot;
        [SerializeField] private RelicManager relicManager;
        [SerializeField] private Transform iconsContainer;
        [SerializeField] private GameObject tooltipRoot;
        [SerializeField] private Text tooltipTitleText;
        [SerializeField] private Text tooltipDescriptionText;

        [Header("Animation")]
        [SerializeField] private float punchDuration = 0.34f;
        [SerializeField] private float punchMaxScale = 1.40f;
        [SerializeField] private Color triggerFlashColor = new Color(1f, 0.88f, 0.45f, 1f);

        private readonly List<RelicIconEntry> _entries = new List<RelicIconEntry>();
        private RelicData _inspectedRelic;
        private int _tooltipOpenedFrame = -1;
        private bool _visibilityExplicitlySet;

        private void Awake()
        {
            if (relicManager == null)
            {
                relicManager = FindFirstObjectByType<RelicManager>(FindObjectsInactive.Include);
            }

            HideTooltip();
            if (!_visibilityExplicitlySet)
            {
                SetVisible(false);
            }
        }

        private void OnEnable()
        {
            if (relicManager != null)
            {
                relicManager.OnRelicsChanged += RebuildIcons;
                relicManager.OnRelicTriggered += HandleRelicTriggered;
            }

            RebuildIcons();
        }

        private void OnDisable()
        {
            if (relicManager != null)
            {
                relicManager.OnRelicsChanged -= RebuildIcons;
                relicManager.OnRelicTriggered -= HandleRelicTriggered;
            }

            HideTooltip();
        }

        private void Update()
        {
            // Animate punch-scale feedback on triggered relic icons
            for (int i = 0; i < _entries.Count; i++)
            {
                RelicIconEntry entry = _entries[i];
                if (entry.PunchTimer <= 0f || entry.Rect == null)
                {
                    continue;
                }

                entry.PunchTimer -= Time.unscaledDeltaTime;
                if (entry.PunchTimer <= 0f)
                {
                    entry.PunchTimer = 0f;
                    entry.Rect.localScale = Vector3.one;
                    if (entry.IconImage != null) entry.IconImage.color = Color.white;
                }
                else
                {
                    float progress = 1f - Mathf.Clamp01(entry.PunchTimer / Mathf.Max(0.05f, punchDuration));
                    float curve = Mathf.Sin(progress * Mathf.PI);
                    float scale = Mathf.Lerp(1f, punchMaxScale, curve);
                    entry.Rect.localScale = new Vector3(scale, scale, 1f);
                    if (entry.IconImage != null)
                    {
                        entry.IconImage.color = Color.Lerp(Color.white, triggerFlashColor, curve * 0.75f);
                    }
                }
            }

            // Dismiss tooltip when player taps anywhere else after the opening frame
            if (tooltipRoot != null && tooltipRoot.activeSelf && Time.frameCount > _tooltipOpenedFrame)
            {
                bool pressed = false;
                if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
                {
                    pressed = true;
                }
                else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                {
                    pressed = true;
                }

                if (pressed)
                {
                    HideTooltip();
                }
            }
        }

        public void SetVisible(bool visible)
        {
            _visibilityExplicitlySet = true;
            if (!visible)
            {
                HideTooltip();
            }

            if (relicManager == null)
            {
                relicManager = FindFirstObjectByType<RelicManager>(FindObjectsInactive.Include);
            }

            bool hasRelics = relicManager != null && relicManager.OwnedRelics != null && relicManager.OwnedRelics.Count > 0;
            bool shouldShow = visible && hasRelics;

            if (barRoot != null)
            {
                barRoot.SetActive(shouldShow);
            }
            else
            {
                gameObject.SetActive(shouldShow);
            }
        }

        public void RebuildIcons()
        {
            if (iconsContainer == null)
            {
                return;
            }

            for (int i = iconsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(iconsContainer.GetChild(i).gameObject);
            }

            _entries.Clear();
            HideTooltip();

            if (relicManager == null || relicManager.OwnedRelics == null)
            {
                return;
            }

            IReadOnlyList<RelicData> owned = relicManager.OwnedRelics;
            float iconPx = owned.Count > 10 ? 40f : 48f;
            for (int i = 0; i < owned.Count; i++)
            {
                RelicData relic = owned[i];
                if (relic == null)
                {
                    continue;
                }

                GameObject iconGo = new GameObject($"RelicHudIcon_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
                iconGo.transform.SetParent(iconsContainer, false);

                LayoutElement le = iconGo.GetComponent<LayoutElement>();
                le.minWidth = iconPx;
                le.minHeight = iconPx;
                le.preferredWidth = iconPx;
                le.preferredHeight = iconPx;

                RectTransform rt = iconGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(iconPx, iconPx);

                Image img = iconGo.GetComponent<Image>();
                img.sprite = relic.icon;
                img.preserveAspect = true;
                img.color = Color.white;
                img.raycastTarget = true;

                Button btn = iconGo.GetComponent<Button>();
                btn.transition = Selectable.Transition.None;
                RelicData captured = relic;
                btn.onClick.AddListener(() => HandleIconClicked(captured));

                _entries.Add(new RelicIconEntry
                {
                    Data = relic,
                    Rect = rt,
                    IconImage = img,
                    PunchTimer = 0f
                });
            }
        }

        private void HandleRelicTriggered(RelicData relic)
        {
            if (relic == null)
            {
                return;
            }

            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Data == relic || (_entries[i].Data != null && _entries[i].Data.id == relic.id))
                {
                    _entries[i].PunchTimer = punchDuration;
                    break;
                }
            }
        }

        private void HandleIconClicked(RelicData relic)
        {
            ProceduralSfxManager.PlayUiClickGlobal();

            if (tooltipRoot != null && tooltipRoot.activeSelf && _inspectedRelic == relic)
            {
                HideTooltip();
                return;
            }

            _inspectedRelic = relic;
            _tooltipOpenedFrame = Time.frameCount;

            if (tooltipTitleText != null) tooltipTitleText.text = LocalizationManager.GetRelicName(relic);
            if (tooltipDescriptionText != null) tooltipDescriptionText.text = LocalizationManager.GetRelicDescription(relic);
            if (tooltipRoot != null) tooltipRoot.SetActive(true);
        }

        public void HideTooltip()
        {
            _inspectedRelic = null;
            if (tooltipRoot != null)
            {
                tooltipRoot.SetActive(false);
            }
        }
    }
}
