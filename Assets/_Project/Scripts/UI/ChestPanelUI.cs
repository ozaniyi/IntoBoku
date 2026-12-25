using System;
using System.Globalization;
using Game.Audio;
using Game.Combat;
using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Displays a single random Chest reward (either an unlocked Kanji spell or +25 HP fallback)
    /// with a single "Al ve Devam Et" confirmation button.
    /// </summary>
    public class ChestPanelUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private ChestOpenAnimator chestAnimator;
        [SerializeField] private Text headerTitleText;
        [SerializeField] private Image rewardIconImage;
        [SerializeField] private Text bigSymbolText;
        [SerializeField] private Text rewardNameText;
        [SerializeField] private Text rewardDescriptionText;
        [SerializeField] private Button claimButton;
        [SerializeField] private Text claimButtonLabel;

        [Header("Colors")]
        [SerializeField] private Color kanjiColor = new Color(0.10f, 0.10f, 0.10f, 1f);
        [SerializeField] private Color healSymbolColor = new Color(0.12f, 0.50f, 0.24f, 1f);

        private Action _onClaimed;
        private Font _uiFont;
        private Font _kanjiFont;

        private void Awake()
        {
            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            TryInitKanjiFont();
        }

        private void OnEnable()
        {
            if (claimButton != null)
            {
                claimButton.onClick.AddListener(HandleClaimClicked);
            }
        }

        private void OnDisable()
        {
            if (claimButton != null)
            {
                claimButton.onClick.RemoveListener(HandleClaimClicked);
            }
        }

        public void ShowSpellReward(SpellData spell, Action onClaimed)
        {
            _onClaimed = onClaimed;
            SetVisible(true);
            chestAnimator?.ResetToClosed();

            if (headerTitleText != null)
            {
                headerTitleText.text = "Sandıktan Çıkan Büyü";
            }

            bool useIcon = spell != null && spell.kanjiIcon != null && rewardIconImage != null;
            if (rewardIconImage != null)
            {
                if (useIcon)
                {
                    rewardIconImage.sprite = spell.kanjiIcon;
                    rewardIconImage.preserveAspect = true;
                    rewardIconImage.raycastTarget = false;
                    rewardIconImage.color = Color.white;
                }

                rewardIconImage.gameObject.SetActive(useIcon);
            }

            if (bigSymbolText != null)
            {
                bigSymbolText.gameObject.SetActive(!useIcon);
                if (!useIcon)
                {
                    bigSymbolText.font = _kanjiFont != null ? _kanjiFont : _uiFont;
                    bigSymbolText.fontSize = 165;
                    bigSymbolText.color = kanjiColor;
                    bigSymbolText.text = spell != null && !string.IsNullOrEmpty(spell.kanjiSymbol)
                        ? spell.kanjiSymbol
                        : "?";
                }
            }

            if (rewardNameText != null && spell != null)
            {
                int strokeCount = spell.templateStrokes != null ? spell.templateStrokes.Count : 0;
                rewardNameText.text = $"{LocalizationManager.GetSpellName(spell)}\n{LocalizationManager.Format("codex_strokes", strokeCount)} • {spell.cooldownSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s";
            }

            if (rewardDescriptionText != null && spell != null)
            {
                rewardDescriptionText.text = LocalizationManager.GetSpellShortEffect(spell);
            }

            if (claimButtonLabel != null)
            {
                claimButtonLabel.text = LocalizationManager.Get("chest_claim_btn");
            }
        }

        public void ShowFallbackHealReward(int healAmount, Action onClaimed)
        {
            _onClaimed = onClaimed;
            SetVisible(true);
            chestAnimator?.ResetToClosed();

            if (headerTitleText != null)
            {
                headerTitleText.text = LocalizationManager.Get("chest_title_reward");
            }

            if (rewardIconImage != null)
            {
                rewardIconImage.gameObject.SetActive(false);
            }

            if (bigSymbolText != null)
            {
                bigSymbolText.gameObject.SetActive(true);
                bigSymbolText.font = _uiFont;
                bigSymbolText.fontSize = 96;
                bigSymbolText.color = healSymbolColor;
                bigSymbolText.text = $"+{healAmount} HP";
            }

            if (rewardNameText != null)
            {
                rewardNameText.text = LocalizationManager.Get("chest_title_reward");
            }

            if (rewardDescriptionText != null)
            {
                rewardDescriptionText.text = LocalizationManager.Format("chest_fallback_heal", healAmount);
            }

            if (claimButtonLabel != null)
            {
                claimButtonLabel.text = LocalizationManager.Get("chest_claim_btn");
            }
        }

        public void ShowFallbackMaxHpReward(int maxHpBonus, Action onClaimed)
        {
            _onClaimed = onClaimed;
            SetVisible(true);
            chestAnimator?.ResetToClosed();

            if (headerTitleText != null)
            {
                headerTitleText.text = LocalizationManager.Get("chest_title_reward");
            }

            if (rewardIconImage != null)
            {
                rewardIconImage.gameObject.SetActive(false);
            }

            if (bigSymbolText != null)
            {
                bigSymbolText.gameObject.SetActive(true);
                bigSymbolText.font = _uiFont;
                bigSymbolText.fontSize = 84;
                bigSymbolText.color = healSymbolColor;
                bigSymbolText.text = $"+{maxHpBonus} MAX HP";
            }

            if (rewardNameText != null)
            {
                rewardNameText.text = $"+{maxHpBonus} Maksimum Can!";
            }

            if (rewardDescriptionText != null)
            {
                rewardDescriptionText.text = $"Tüm büyüler açık ve canın dolu!\nMaksimum canın kalıcı olarak +{maxHpBonus} artar.";
            }

            if (claimButtonLabel != null)
            {
                claimButtonLabel.text = "Al ve Devam Et";
            }
        }

        public void Hide()
        {
            _onClaimed = null;
            chestAnimator?.ResetToClosed();
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(visible);
            }
            else
            {
                gameObject.SetActive(visible);
            }
        }

        private void HandleClaimClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            Action cb = _onClaimed;
            _onClaimed = null;
            cb?.Invoke();
        }

        private static string FormatSpellType(SpellType type)
        {
            switch (type)
            {
                case SpellType.Attack: return "Saldırı";
                case SpellType.Shield: return "Kalkan";
                case SpellType.Stun: return "Sersemletme";
                case SpellType.Poison: return "Zehir";
                case SpellType.Heal: return "İyileştirme";
                case SpellType.Execute: return "İnfaz";
                default: return type.ToString();
            }
        }

        private static string BuildSpellDescription(SpellData spell)
        {
            switch (spell.spellType)
            {
                case SpellType.Poison:
                    return $"{spell.damage} anlık hasar + {spell.dotDurationSeconds:0} sn boyunca saniyede {spell.dotDamagePerTick} zehir hasarı (Zırhı deler).";
                case SpellType.Heal:
                    return $"Oyuncu canını +{spell.healAmount} HP yeniler.";
                case SpellType.Execute:
                    int pct = Mathf.RoundToInt(spell.executeHpThreshold * 100f);
                    return $"{spell.damage} hasar verir. Düşman canı <=%{pct} ise +{spell.executeBonusDamage} ek infaz hasarı vurur.";
                case SpellType.Shield:
                    return $"+{spell.shieldAmount} kalkan yükü ekler (gelen saldırıyı bloklar).";
                case SpellType.Stun:
                    return $"{spell.damage} hasar verir ve düşman saldırı barını %{Mathf.RoundToInt(spell.stunPushbackPercent * 100f)} geri iter.";
                default:
                    return $"Düşmana {spell.damage} hasar verir.";
            }
        }

        private void TryInitKanjiFont()
        {
            string[] candidates = { "Yu Gothic Bold", "Yu Gothic UI Bold", "Yu Gothic", "MS Gothic" };
            try
            {
                _kanjiFont = Font.CreateDynamicFontFromOSFont(candidates, 165);
            }
            catch
            {
                _kanjiFont = null;
            }
        }
    }
}
