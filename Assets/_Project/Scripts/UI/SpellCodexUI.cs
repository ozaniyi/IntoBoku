using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Audio;
using Game.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Scrollable in-game Kanji Codex displaying all 7 spells with Kanji symbol, name,
    /// stroke count, cooldown, Turkish combat effect, and locked status when viewed mid-run.
    /// </summary>
    public class SpellCodexUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Transform entriesContainer;
        [SerializeField] private Button closeButton;
        [SerializeField] private Sprite pixelSprite;

        private readonly List<GameObject> _spawnedEntries = new List<GameObject>();
        private Action _onClosed;
        private Font _uiFont;
        private Font _kanjiFont;

        public bool IsOpen => panelRoot != null ? panelRoot.activeSelf : gameObject.activeSelf;

        private void Awake()
        {
            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            TryInitKanjiFont();
        }

        private void OnEnable()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(HandleCloseClicked);
            }
        }

        private void OnDisable()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
            }
        }

        public void Show(
            IReadOnlyList<SpellData> allSpells,
            IReadOnlyList<SpellData> unlockedSpells,
            bool highlightLockedInRun,
            Action onClosed = null)
        {
            _onClosed = onClosed;

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
            else
            {
                gameObject.SetActive(true);
            }

            RebuildEntries(allSpells, unlockedSpells, highlightLockedInRun);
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

        private void HandleCloseClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            Hide();
            Action cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        private void RebuildEntries(
            IReadOnlyList<SpellData> allSpells,
            IReadOnlyList<SpellData> unlockedSpells,
            bool highlightLockedInRun)
        {
            ClearEntries();
            if (allSpells == null || entriesContainer == null)
            {
                return;
            }

            HashSet<SpellData> unlockedSet = new HashSet<SpellData>();
            if (unlockedSpells != null)
            {
                for (int i = 0; i < unlockedSpells.Count; i++)
                {
                    if (unlockedSpells[i] != null)
                    {
                        unlockedSet.Add(unlockedSpells[i]);
                    }
                }
            }

            for (int i = 0; i < allSpells.Count; i++)
            {
                SpellData spell = allSpells[i];
                if (spell == null)
                {
                    continue;
                }

                bool isLocked = highlightLockedInRun && !unlockedSet.Contains(spell);
                CreateCodexRow(spell, isLocked);
            }
        }

        private void CreateCodexRow(SpellData spell, bool isLocked)
        {
            GameObject rowGo = new GameObject($"CodexRow_{spell.spellId}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            rowGo.transform.SetParent(entriesContainer, false);
            _spawnedEntries.Add(rowGo);

            LayoutElement le = rowGo.GetComponent<LayoutElement>();
            le.preferredHeight = 166f;
            le.minHeight = 166f;

            Image border = rowGo.GetComponent<Image>();
            border.sprite = pixelSprite;
            border.color = isLocked
                ? new Color(0.45f, 0.40f, 0.35f, 0.65f)
                : new Color(0.18f, 0.14f, 0.10f, 1f);
            border.raycastTarget = false;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(rowGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(4f, 4f);
            fillRt.offsetMax = new Vector2(-4f, -4f);

            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = pixelSprite;
            fillImg.color = isLocked
                ? new Color(0.86f, 0.82f, 0.74f, 0.72f)
                : new Color(0.95f, 0.90f, 0.78f, 1f);
            fillImg.raycastTarget = false;

            // Left: Big Kanji symbol
            GameObject kanjiGo = new GameObject("Kanji", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            kanjiGo.transform.SetParent(fillGo.transform, false);
            RectTransform kRt = kanjiGo.GetComponent<RectTransform>();
            kRt.anchorMin = new Vector2(0.02f, 0.08f);
            kRt.anchorMax = new Vector2(0.22f, 0.92f);
            kRt.offsetMin = Vector2.zero;
            kRt.offsetMax = Vector2.zero;

            Text kTxt = kanjiGo.GetComponent<Text>();
            kTxt.font = _kanjiFont != null ? _kanjiFont : _uiFont;
            kTxt.fontSize = 76;
            kTxt.fontStyle = FontStyle.Bold;
            kTxt.alignment = TextAnchor.MiddleCenter;
            kTxt.color = isLocked
                ? new Color(0.32f, 0.28f, 0.24f, 0.65f)
                : new Color(0.10f, 0.10f, 0.10f, 1f);
            kTxt.text = !string.IsNullOrEmpty(spell.kanjiSymbol) ? spell.kanjiSymbol : "?";
            kTxt.raycastTarget = false;

            // Right: Title/meta + description
            GameObject infoGo = new GameObject("Info", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            infoGo.transform.SetParent(fillGo.transform, false);
            RectTransform iRt = infoGo.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.24f, 0.08f);
            iRt.anchorMax = new Vector2(0.97f, 0.92f);
            iRt.offsetMin = Vector2.zero;
            iRt.offsetMax = Vector2.zero;

            int strokes = spell.templateStrokes != null ? spell.templateStrokes.Count : 0;
            string cdText = spell.cooldownSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            string lockTag = isLocked ? "  [Sandıktan Açılır]" : (spell.isStarterSpell ? "" : "  [Sandık]");

            Text iTxt = infoGo.GetComponent<Text>();
            iTxt.font = _uiFont;
            iTxt.fontSize = 25;
            iTxt.fontStyle = FontStyle.Bold;
            iTxt.alignment = TextAnchor.MiddleLeft;
            iTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            iTxt.verticalOverflow = VerticalWrapMode.Overflow;
            iTxt.color = isLocked
                ? new Color(0.36f, 0.32f, 0.28f, 0.78f)
                : new Color(0.14f, 0.12f, 0.10f, 1f);
            iTxt.text = $"{spell.displayName}  ({strokes} Hamle • {cdText}s){lockTag}\n{DescribeSpell(spell)}";
            iTxt.raycastTarget = false;
        }

        private void ClearEntries()
        {
            for (int i = 0; i < _spawnedEntries.Count; i++)
            {
                if (_spawnedEntries[i] != null)
                {
                    Destroy(_spawnedEntries[i]);
                }
            }

            _spawnedEntries.Clear();
        }

        private static string DescribeSpell(SpellData spell)
        {
            switch (spell.spellType)
            {
                case SpellType.Attack:
                    return $"Saldırı: Düşmana {spell.damage} hasar verir.";
                case SpellType.Shield:
                    return $"Kalkan: +{spell.shieldAmount} kalkan yükü kazandırır (gelen saldırıyı bloklar).";
                case SpellType.Stun:
                    return $"Sersemletme: {spell.damage} hasar + saldırı barını %{Mathf.RoundToInt(spell.stunPushbackPercent * 100f)} geri iter.";
                case SpellType.Poison:
                    return $"Zehir: {spell.damage} anlık + {spell.dotDurationSeconds:0}sn boyunca {spell.dotDamagePerTick}/sn zırh delen zehir.";
                case SpellType.Heal:
                    return $"İyileştirme: +{spell.healAmount} HP yeniler.";
                case SpellType.Execute:
                    return $"İnfaz: {spell.damage} hasar (düşman <=%{Mathf.RoundToInt(spell.executeHpThreshold * 100f)} HP ise +{spell.executeBonusDamage} bonus).";
                default:
                    return spell.displayName;
            }
        }

        private void TryInitKanjiFont()
        {
            string[] candidates = { "Yu Gothic Bold", "Yu Gothic UI Bold", "Yu Gothic", "MS Gothic" };
            try
            {
                _kanjiFont = Font.CreateDynamicFontFromOSFont(candidates, 76);
            }
            catch
            {
                _kanjiFont = null;
            }
        }
    }
}
