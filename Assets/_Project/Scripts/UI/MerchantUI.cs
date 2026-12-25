using System;
using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using Game.Core;
using Game.Feedback;
using Game.Relics;
using Game.Run;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Traveling Merchant (Gezgin Tüccar) shop modal with 4 purchasable items:
    /// 2 unowned Relics (55 Koban each, falling back to +12 Max HP for 45 Koban),
    /// Ink Sharpening (+2 run attack damage for 40 Koban), and Healing Potion (+35 HP for 30 Koban).
    /// Protected by _isShowing so Unity's first-activation Awake() never hides an active Show() call.
    /// </summary>
    public class MerchantUI : MonoBehaviour
    {
        public const int RelicCost = 55;
        public const int MaxHpFallbackCost = 45;
        public const int MaxHpFallbackAmount = 12;
        public const int SharpenCost = 40;
        public const int SharpenBonusAmount = 2;
        public const int HealPotionCost = 30;
        public const int HealPotionAmount = 35;

        private static readonly Color CrimsonUnaffordable = new Color(0.702f, 0.149f, 0.118f, 1f); // #B3261E
        private static readonly Color GoldPriceColor = new Color(0.831f, 0.639f, 0.349f, 1f);      // #D4A359
        private static readonly Color SoldCardTint = new Color(0.74f, 0.70f, 0.64f, 0.85f);
        private static readonly Color SoldTextColor = new Color(0.45f, 0.41f, 0.38f, 1f);

        private enum OfferKind
        {
            Relic,
            MaxHpFallback,
            Sharpen,
            HealPotion
        }

        [Serializable]
        public class ShopSlotView
        {
            public Image cardFrame;
            public Image iconImage;
            public Text nameText;
            public Text descriptionText;
            public Button buyButton;
            public Image buyButtonImage;
            public Text buyButtonLabel;
        }

        private class ShopOfferState
        {
            public OfferKind kind;
            public RelicData relic;
            public int cost;
            public bool isSold;
        }

        [Header("Panel & Header")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Image merchantIconImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Image kobanIconImage;
        [SerializeField] private Text kobanAmountText;
        [SerializeField] private Text hpStatusText;

        [Header("4 Shop Slots")]
        [SerializeField] private ShopSlotView[] slots = new ShopSlotView[4];

        [Header("Footer")]
        [SerializeField] private Button returnToMapButton;

        [Header("Icons & Theme Sprites")]
        [SerializeField] private Sprite cardFrameSprite;       // UIFrame_3
        [SerializeField] private Sprite buyButtonNormalSprite; // UIFrame_2
        [SerializeField] private Sprite buyButtonDisabledSprite; // UIFrame_4
        [SerializeField] private Sprite sharpenIconSprite;     // KanjiIcon_1
        [SerializeField] private Sprite healPotionIconSprite;  // KanjiIcon_6
        [SerializeField] private Sprite maxHpFallbackIconSprite; // MapIcon_3

        private readonly ShopOfferState[] _offers = new ShopOfferState[4];
        private Func<int> _getKoban;
        private Func<int> _getCurrentHp;
        private Func<int> _getMaxHp;
        private Func<int, bool> _trySpendKoban;
        private Action<RelicData> _onGrantRelic;
        private Action<int> _onGrantMaxHp;
        private Action<int> _onGrantSharpen;
        private Action<int> _onGrantHeal;
        private Action _onReturnToMap;

        private bool _isShowing;
        private bool _slotListenersWired;

        private void Awake()
        {
            WireSlotListeners();
            if (!_isShowing && panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (returnToMapButton != null)
            {
                returnToMapButton.onClick.AddListener(HandleReturnClicked);
            }
        }

        private void OnDisable()
        {
            if (returnToMapButton != null)
            {
                returnToMapButton.onClick.RemoveListener(HandleReturnClicked);
            }
        }

        public void Show(
            List<RelicData> offeredRelics,
            Func<int> getKoban,
            Func<int> getCurrentHp,
            Func<int> getMaxHp,
            Func<int, bool> trySpendKoban,
            Action<RelicData> onGrantRelic,
            Action<int> onGrantMaxHp,
            Action<int> onGrantSharpen,
            Action<int> onGrantHeal,
            Action onReturnToMap,
            float priceMultiplier = 1f)
        {
            _isShowing = true;
            _getKoban = getKoban;
            _getCurrentHp = getCurrentHp;
            _getMaxHp = getMaxHp;
            _trySpendKoban = trySpendKoban;
            _onGrantRelic = onGrantRelic;
            _onGrantMaxHp = onGrantMaxHp;
            _onGrantSharpen = onGrantSharpen;
            _onGrantHeal = onGrantHeal;
            _onReturnToMap = onReturnToMap;

            WireSlotListeners();
            BuildOffers(offeredRelics, priceMultiplier);

            if (titleText != null)
            {
                titleText.text = LocalizationManager.Get("merch_title");
            }

            if (returnToMapButton != null)
            {
                Text lbl = returnToMapButton.GetComponentInChildren<Text>(true);
                if (lbl != null) lbl.text = LocalizationManager.Get("res_return_map");
            }

            RefreshAllUI();

            GameObject target = panelRoot != null ? panelRoot : gameObject;
            target.SetActive(true);
            target.transform.SetAsLastSibling();
        }

        public void Hide()
        {
            _isShowing = false;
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

        private void BuildOffers(List<RelicData> offeredRelics, float priceMultiplier)
        {
            int relicCost = RunStatsTracker.ApplyPriceMultiplierRoundedToFive(RelicCost, priceMultiplier);
            int maxHpCost = RunStatsTracker.ApplyPriceMultiplierRoundedToFive(MaxHpFallbackCost, priceMultiplier);
            int sharpenCost = RunStatsTracker.ApplyPriceMultiplierRoundedToFive(SharpenCost, priceMultiplier);
            int healCost = RunStatsTracker.ApplyPriceMultiplierRoundedToFive(HealPotionCost, priceMultiplier);

            RelicData relic0 = offeredRelics != null && offeredRelics.Count > 0 ? offeredRelics[0] : null;
            RelicData relic1 = offeredRelics != null && offeredRelics.Count > 1 ? offeredRelics[1] : null;

            _offers[0] = relic0 != null
                ? new ShopOfferState { kind = OfferKind.Relic, relic = relic0, cost = relicCost, isSold = false }
                : new ShopOfferState { kind = OfferKind.MaxHpFallback, cost = maxHpCost, isSold = false };

            _offers[1] = relic1 != null
                ? new ShopOfferState { kind = OfferKind.Relic, relic = relic1, cost = relicCost, isSold = false }
                : new ShopOfferState { kind = OfferKind.MaxHpFallback, cost = maxHpCost, isSold = false };

            _offers[2] = new ShopOfferState
            {
                kind = OfferKind.Sharpen,
                cost = sharpenCost,
                isSold = false
            };

            _offers[3] = new ShopOfferState
            {
                kind = OfferKind.HealPotion,
                cost = healCost,
                isSold = false
            };
        }

        private void WireSlotListeners()
        {
            if (_slotListenersWired || slots == null)
            {
                return;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                int slotIndex = i;
                ShopSlotView view = slots[i];
                if (view != null && view.buyButton != null)
                {
                    view.buyButton.onClick.AddListener(() => HandleSlotPurchaseClicked(slotIndex));
                }
            }

            _slotListenersWired = true;
        }

        private void HandleSlotPurchaseClicked(int index)
        {
            if (!_isShowing || index < 0 || index >= _offers.Length)
            {
                return;
            }

            ShopOfferState offer = _offers[index];
            if (offer == null || offer.isSold)
            {
                return;
            }

            if (offer.kind == OfferKind.HealPotion && IsPlayerHpFull())
            {
                return;
            }

            if (_trySpendKoban == null || !_trySpendKoban(offer.cost))
            {
                RefreshAllUI();
                return;
            }

            offer.isSold = true;

            switch (offer.kind)
            {
                case OfferKind.Relic:
                    _onGrantRelic?.Invoke(offer.relic);
                    AudioManager.Instance?.PlayRelicPick();
                    break;

                case OfferKind.MaxHpFallback:
                    _onGrantMaxHp?.Invoke(MaxHpFallbackAmount);
                    AudioManager.Instance?.PlayRelicPick();
                    break;

                case OfferKind.Sharpen:
                    _onGrantSharpen?.Invoke(SharpenBonusAmount);
                    AudioManager.Instance?.PlayRelicPick();
                    break;

                case OfferKind.HealPotion:
                    _onGrantHeal?.Invoke(HealPotionAmount);
                    AudioManager.Instance?.PlaySpellByType(SpellType.Heal);
                    break;
            }

            HapticManager.Instance?.Light();
            RefreshAllUI();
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

        private bool IsPlayerHpFull()
        {
            int cur = _getCurrentHp != null ? _getCurrentHp() : 0;
            int max = _getMaxHp != null ? _getMaxHp() : 1;
            return cur >= max;
        }

        private void RefreshAllUI()
        {
            int koban = _getKoban != null ? _getKoban() : 0;
            int curHp = _getCurrentHp != null ? _getCurrentHp() : 0;
            int maxHp = _getMaxHp != null ? _getMaxHp() : 100;
            bool hpFull = curHp >= maxHp;

            if (kobanAmountText != null)
            {
                kobanAmountText.text = $"{koban} Koban";
            }

            if (hpStatusText != null)
            {
                hpStatusText.text = $"HP: {curHp} / {maxHp}";
            }

            if (slots == null)
            {
                return;
            }

            for (int i = 0; i < slots.Length && i < _offers.Length; i++)
            {
                RefreshSlot(slots[i], _offers[i], koban, hpFull);
            }
        }

        private void RefreshSlot(ShopSlotView view, ShopOfferState offer, int currentKoban, bool hpFull)
        {
            if (view == null || offer == null)
            {
                return;
            }

            string title;
            string desc;
            Sprite icon;

            switch (offer.kind)
            {
                case OfferKind.Relic:
                    title = offer.relic != null ? LocalizationManager.GetRelicName(offer.relic) : "Relic";
                    desc = offer.relic != null ? LocalizationManager.GetRelicDescription(offer.relic) : string.Empty;
                    icon = offer.relic != null ? offer.relic.icon : null;
                    break;

                case OfferKind.MaxHpFallback:
                    title = LocalizationManager.Format("merch_maxhp_name", MaxHpFallbackAmount);
                    desc = LocalizationManager.Format("merch_maxhp_desc", MaxHpFallbackAmount);
                    icon = maxHpFallbackIconSprite;
                    break;

                case OfferKind.Sharpen:
                    title = LocalizationManager.Get("merch_sharpen_name");
                    desc = LocalizationManager.Format("merch_sharpen_desc", SharpenBonusAmount);
                    icon = sharpenIconSprite;
                    break;

                default: // HealPotion
                    title = LocalizationManager.Get("merch_potion_name");
                    desc = LocalizationManager.Format("merch_potion_desc", HealPotionAmount);
                    icon = healPotionIconSprite;
                    break;
            }

            if (view.nameText != null)
            {
                view.nameText.text = title;
                view.nameText.color = offer.isSold ? SoldTextColor : SumiUiStyle.DeepInk;
            }

            if (view.descriptionText != null)
            {
                view.descriptionText.text = desc;
                view.descriptionText.color = offer.isSold ? SoldTextColor : SumiUiStyle.DeepInk;
            }

            if (view.iconImage != null)
            {
                view.iconImage.sprite = icon;
                view.iconImage.enabled = icon != null;
                view.iconImage.preserveAspect = true;
                view.iconImage.color = offer.isSold ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            }

            if (view.cardFrame != null && cardFrameSprite != null)
            {
                SumiUiStyle.ApplySlicedFrame(view.cardFrame, cardFrameSprite, offer.isSold ? SoldCardTint : Color.white);
            }

            bool isHealFullBlocked = !offer.isSold && offer.kind == OfferKind.HealPotion && hpFull;
            bool canAfford = currentKoban >= offer.cost;
            bool canBuy = !offer.isSold && !isHealFullBlocked && canAfford;

            if (view.buyButton != null)
            {
                view.buyButton.interactable = canBuy;
            }

            if (view.buyButtonImage != null)
            {
                Sprite btnSprite = canBuy
                    ? buyButtonNormalSprite
                    : (buyButtonDisabledSprite != null ? buyButtonDisabledSprite : buyButtonNormalSprite);
                if (btnSprite != null)
                {
                    SumiUiStyle.ApplySlicedFrame(view.buyButtonImage, btnSprite, Color.white);
                }
            }

            if (view.buyButtonLabel != null)
            {
                if (offer.isSold)
                {
                    view.buyButtonLabel.text = LocalizationManager.Get("merch_sold");
                    view.buyButtonLabel.color = new Color(0.72f, 0.68f, 0.60f, 1f);
                }
                else if (isHealFullBlocked)
                {
                    view.buyButtonLabel.text = LocalizationManager.Get("merch_full_hp");
                    view.buyButtonLabel.color = new Color(0.72f, 0.68f, 0.60f, 1f);
                }
                else
                {
                    view.buyButtonLabel.text = LocalizationManager.Format("merch_koban", offer.cost);
                    view.buyButtonLabel.color = canAfford ? GoldPriceColor : CrimsonUnaffordable;
                }
            }
        }
    }
}
