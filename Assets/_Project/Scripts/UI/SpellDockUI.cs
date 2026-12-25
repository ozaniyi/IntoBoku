using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Audio;
using Game.Combat;
using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    [Serializable]
    public class SpellSlotView
    {
        public Image kanjiIconImage;
        public Text kanjiText;
        public Text nameText;
        public Image cooldownFillImage;
        public Text cooldownText;
        public Image backgroundImage;
    }

    /// <summary>
    /// Thin horizontal dock right above the DrawingArea showing active spells
    /// and their live cooldown overlay & remaining seconds.
    /// </summary>
    public class SpellDockUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private SpellCooldownManager cooldownManager;
        [SerializeField] private CombatController combatController;
        [SerializeField] private KanjiGhostGuide kanjiGhostGuide;
        [SerializeField] private ProceduralSfxManager sfxManager;

        [Header("Slots")]
        [SerializeField] private List<SpellSlotView> slots = new List<SpellSlotView>();

        [Header("Visual Tints")]
        [SerializeField] private Color readyBackgroundColor = Color.white;
        [SerializeField] private Color cooldownBackgroundColor = new Color(0.80f, 0.78f, 0.76f, 1f);

        private readonly Dictionary<SpellData, SpellSlotView> _slotBySpell = new Dictionary<SpellData, SpellSlotView>();
        private Font _kanjiFont;
        private Action<SpellData> _slotClickOverride;

        /// <summary>
        /// Allows external modes (e.g., Dojo Practice) to intercept slot clicks cleanly.
        /// Pass null to restore default KanjiGhostGuide.ToggleGuide behavior.
        /// </summary>
        public void SetSlotClickOverride(Action<SpellData> onSlotClicked)
        {
            _slotClickOverride = onSlotClicked;
        }

        private void Awake()
        {
            if (drawingPad == null)
            {
                drawingPad = FindFirstObjectByType<DrawingPad>();
            }

            if (cooldownManager == null)
            {
                cooldownManager = FindFirstObjectByType<SpellCooldownManager>();
            }

            if (combatController == null)
            {
                combatController = FindFirstObjectByType<CombatController>(FindObjectsInactive.Include);
            }

            if (kanjiGhostGuide == null)
            {
                kanjiGhostGuide = FindFirstObjectByType<KanjiGhostGuide>(FindObjectsInactive.Include);
            }

            if (sfxManager == null)
            {
                sfxManager = FindFirstObjectByType<ProceduralSfxManager>();
            }

            TryInitializeKanjiFont();
        }

        private void OnEnable()
        {
            if (cooldownManager != null)
            {
                cooldownManager.OnCooldownUpdated += HandleCooldownUpdated;
                cooldownManager.OnCooldownFinished += HandleCooldownFinished;
                cooldownManager.OnCooldownsReset += RefreshAllSlots;
            }
            LocalizationManager.OnLanguageChanged += BindSpells;
        }

        private void OnDisable()
        {
            if (cooldownManager != null)
            {
                cooldownManager.OnCooldownUpdated -= HandleCooldownUpdated;
                cooldownManager.OnCooldownFinished -= HandleCooldownFinished;
                cooldownManager.OnCooldownsReset -= RefreshAllSlots;
            }
            LocalizationManager.OnLanguageChanged -= BindSpells;
        }

        private void Start()
        {
            BindSpells();
            RefreshAllSlots();
        }

        public void BindSpells()
        {
            _slotBySpell.Clear();
            int spellCount = drawingPad != null && drawingPad.activeSpells != null
                ? drawingPad.activeSpells.Count
                : 0;

            for (int i = 0; i < slots.Count; i++)
            {
                SpellSlotView slot = slots[i];
                if (slot == null)
                {
                    continue;
                }

                bool hasSpell = i < spellCount && drawingPad.activeSpells[i] != null;
                if (slot.backgroundImage != null)
                {
                    slot.backgroundImage.gameObject.SetActive(hasSpell);
                }

                if (!hasSpell)
                {
                    continue;
                }

                SpellData spell = drawingPad.activeSpells[i];
                _slotBySpell[spell] = slot;

                ConfigureSlotGuideButton(slot, spell);

                bool useIcon = spell.kanjiIcon != null && slot.kanjiIconImage != null;
                if (slot.kanjiIconImage != null)
                {
                    if (useIcon)
                    {
                        slot.kanjiIconImage.sprite = spell.kanjiIcon;
                        slot.kanjiIconImage.preserveAspect = true;
                        slot.kanjiIconImage.raycastTarget = false;
                        slot.kanjiIconImage.color = Color.white;
                    }

                    slot.kanjiIconImage.gameObject.SetActive(useIcon);
                }

                bool isUpgraded = combatController != null && combatController.IsSpellUpgraded(spell);
                string localizedSpellName = LocalizationManager.GetSpellName(spell);
                string formattedName = isUpgraded ? $"{localizedSpellName}+" : localizedSpellName;
                Color nameColor = isUpgraded ? new Color(0.831f, 0.639f, 0.349f, 1f) : SumiUiStyle.DeepInk;

                if (slot.backgroundImage != null)
                {
                    Outline goldBorder = slot.backgroundImage.GetComponent<Outline>();
                    if (isUpgraded)
                    {
                        if (goldBorder == null) goldBorder = slot.backgroundImage.gameObject.AddComponent<Outline>();
                        goldBorder.effectColor = new Color(0.831f, 0.639f, 0.349f, 0.95f); // #D4A359 gold border
                        goldBorder.effectDistance = new Vector2(2.5f, -2.5f);
                        goldBorder.enabled = true;
                    }
                    else if (goldBorder != null)
                    {
                        goldBorder.enabled = false;
                    }
                }

                string glyph = ResolveKanjiGlyph(spell);
                if (slot.kanjiText != null)
                {
                    slot.kanjiText.gameObject.SetActive(!useIcon);
                    if (!useIcon)
                    {
                        if (_kanjiFont != null)
                        {
                            slot.kanjiText.font = _kanjiFont;
                        }

                        slot.kanjiText.text = glyph;
                    }

                    if (slot.nameText != null)
                    {
                        slot.nameText.text = formattedName;
                        slot.nameText.color = nameColor;
                    }
                }
                else if (slot.nameText != null)
                {
                    if (!useIcon && _kanjiFont != null)
                    {
                        slot.nameText.font = _kanjiFont;
                    }

                    slot.nameText.text = useIcon || string.IsNullOrEmpty(glyph)
                        ? formattedName
                        : $"{glyph}\n{formattedName}";
                    slot.nameText.color = nameColor;
                }
            }
        }

        public void RefreshAllSlots()
        {
            foreach (KeyValuePair<SpellData, SpellSlotView> kvp in _slotBySpell)
            {
                SpellData spell = kvp.Key;
                SpellSlotView slot = kvp.Value;
                float remaining = cooldownManager != null ? cooldownManager.GetRemainingCooldown(spell) : 0f;
                ApplySlotCooldown(slot, remaining, spell.cooldownSeconds);
            }
        }

        private void ConfigureSlotGuideButton(SpellSlotView slot, SpellData spell)
        {
            if (slot == null || slot.backgroundImage == null)
            {
                return;
            }

            slot.backgroundImage.raycastTarget = true;
            if (slot.kanjiText != null) slot.kanjiText.raycastTarget = false;
            if (slot.nameText != null) slot.nameText.raycastTarget = false;
            if (slot.cooldownFillImage != null) slot.cooldownFillImage.raycastTarget = false;
            if (slot.cooldownText != null) slot.cooldownText.raycastTarget = false;

            Button btn = slot.backgroundImage.GetComponent<Button>();
            if (btn == null)
            {
                btn = slot.backgroundImage.gameObject.AddComponent<Button>();
            }

            btn.transition = Selectable.Transition.None;
            btn.onClick.RemoveAllListeners();
            SpellData capturedSpell = spell;
            btn.onClick.AddListener(() => HandleSlotClicked(capturedSpell));
        }

        private void HandleSlotClicked(SpellData spell)
        {
            if (spell == null)
            {
                return;
            }

            if (_slotClickOverride != null)
            {
                sfxManager?.PlayUiClick();
                _slotClickOverride.Invoke(spell);
                return;
            }

            if (kanjiGhostGuide == null)
            {
                kanjiGhostGuide = FindFirstObjectByType<KanjiGhostGuide>(FindObjectsInactive.Include);
            }

            kanjiGhostGuide?.ToggleGuide(spell);
            sfxManager?.PlayUiClick();
        }

        private void HandleCooldownUpdated(SpellData spell, float remaining, float total)
        {
            if (spell != null && _slotBySpell.TryGetValue(spell, out SpellSlotView slot))
            {
                ApplySlotCooldown(slot, remaining, total);
            }
        }

        private void HandleCooldownFinished(SpellData spell)
        {
            if (spell != null && _slotBySpell.TryGetValue(spell, out SpellSlotView slot))
            {
                ApplySlotCooldown(slot, 0f, spell.cooldownSeconds);
            }
        }

        private void ApplySlotCooldown(SpellSlotView slot, float remaining, float total)
        {
            if (slot == null)
            {
                return;
            }

            bool onCooldown = remaining > 0f && total > 0f;
            float normalized = onCooldown ? Mathf.Clamp01(remaining / total) : 0f;

            if (slot.cooldownFillImage != null)
            {
                slot.cooldownFillImage.fillAmount = normalized;
                slot.cooldownFillImage.enabled = onCooldown;
            }

            if (slot.cooldownText != null)
            {
                slot.cooldownText.enabled = onCooldown;
                if (onCooldown)
                {
                    slot.cooldownText.text = $"{remaining.ToString("0.0", CultureInfo.InvariantCulture)}s";
                }
            }

            if (slot.backgroundImage != null)
            {
                slot.backgroundImage.color = onCooldown ? cooldownBackgroundColor : readyBackgroundColor;
            }
        }

        private void TryInitializeKanjiFont()
        {
            string[] candidates =
            {
                "Yu Gothic Bold",
                "Yu Gothic UI Bold",
                "Yu Gothic",
                "Meiryo UI",
                "MS Gothic"
            };

            try
            {
                _kanjiFont = Font.CreateDynamicFontFromOSFont(candidates, 54);
            }
            catch
            {
                _kanjiFont = null;
            }
        }

        private static string ResolveKanjiGlyph(SpellData spell)
        {
            return !string.IsNullOrEmpty(spell.kanjiSymbol)
                ? spell.kanjiSymbol
                : GetGlyphHint(spell.spellId);
        }

        private static string GetGlyphHint(string spellId)
        {
            switch (spellId)
            {
                case "kesik": return "一";
                case "toprak": return "土";
                case "bastir": return "下";
                case "alev": return "火";
                case "zehir": return "天";
                case "sifa": return "十";
                case "infaz": return "大";
                default: return string.Empty;
            }
        }
    }
}
