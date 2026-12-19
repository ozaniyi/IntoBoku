using System.Collections;
using Game.Audio;
using Game.Feedback;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Interactive 2-stage Sumi-e Chest opening sequence (5 pixel art frames: ChestOpen_1..5).
    /// Stage 1: Closed chest waiting for tap/button click.
    /// Stage 2: Tension shake -> Seal break -> Golden flash -> Open chest slides up & reveals reward card.
    /// </summary>
    public class ChestOpenAnimator : MonoBehaviour
    {
        [Header("5-Frame Pixel Art Sequence (ChestOpen_1..5)")]
        public Sprite[] frames = new Sprite[5];

        [Header("Stage 1 — Closed Chest")]
        [SerializeField] private Image chestImage;
        [SerializeField] private Button chestClickButton;
        [SerializeField] private Button openPromptButton;
        [SerializeField] private Text tapHintText;

        [Header("Stage 2 — Flash & Reward Reveal")]
        [SerializeField] private Image goldenFlashOverlay;
        [SerializeField] private CanvasGroup rewardRevealGroup;
        [SerializeField] private RectTransform rewardCardRect;

        [Header("Layout & Motion")]
        [SerializeField] private Vector2 closedPosition = new Vector2(0f, 80f);
        [SerializeField] private Vector2 closedSize = new Vector2(384f, 384f);
        [SerializeField] private Vector2 openPosition = new Vector2(0f, 540f);
        [SerializeField] private Vector2 openSize = new Vector2(240f, 240f);
        [SerializeField] private Color goldenFlashColor = new Color(244f / 255f, 214f / 255f, 124f / 255f, 1f); // #F4D67C

        private bool _isAnimating;
        private bool _isOpened;
        private Coroutine _sequenceCoroutine;
        private Vector2 _rewardCardBaseAnchoredPos;
        private bool _capturedRewardPos;

        private void OnEnable()
        {
            if (chestClickButton != null) chestClickButton.onClick.AddListener(TriggerOpen);
            if (openPromptButton != null) openPromptButton.onClick.AddListener(TriggerOpen);
        }

        private void OnDisable()
        {
            if (chestClickButton != null) chestClickButton.onClick.RemoveListener(TriggerOpen);
            if (openPromptButton != null) openPromptButton.onClick.RemoveListener(TriggerOpen);
        }

        private void Update()
        {
            // Gentle breathing pulse on tap hint & closed chest while waiting in Stage 1
            if (!_isOpened && !_isAnimating && tapHintText != null && tapHintText.gameObject.activeInHierarchy)
            {
                Color c = tapHintText.color;
                c.a = 0.52f + 0.48f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.6f));
                tapHintText.color = c;
            }
        }

        /// <summary>
        /// Resets the chest back to Stage 1 (closed ChestOpen_1, reward hidden) for the next Chest room.
        /// </summary>
        public void ResetToClosed()
        {
            if (_sequenceCoroutine != null)
            {
                StopCoroutine(_sequenceCoroutine);
                _sequenceCoroutine = null;
            }

            _isAnimating = false;
            _isOpened = false;

            CaptureRewardCardBasePos();

            if (chestImage != null)
            {
                SetFrame(0);
                chestImage.preserveAspect = true;
                chestImage.color = Color.white;
                RectTransform rt = chestImage.rectTransform;
                rt.anchoredPosition = closedPosition;
                rt.sizeDelta = closedSize;
                rt.localScale = Vector3.one;
            }

            if (chestClickButton != null)
            {
                chestClickButton.interactable = true;
            }

            if (openPromptButton != null)
            {
                openPromptButton.gameObject.SetActive(true);
                openPromptButton.interactable = true;
            }

            if (tapHintText != null)
            {
                tapHintText.gameObject.SetActive(true);
                Color c = tapHintText.color;
                c.a = 1f;
                tapHintText.color = c;
            }

            if (goldenFlashOverlay != null)
            {
                Color fc = goldenFlashColor;
                fc.a = 0f;
                goldenFlashOverlay.color = fc;
                goldenFlashOverlay.gameObject.SetActive(false);
            }

            if (rewardRevealGroup != null)
            {
                rewardRevealGroup.alpha = 0f;
                rewardRevealGroup.interactable = false;
                rewardRevealGroup.blocksRaycasts = false;
                rewardRevealGroup.gameObject.SetActive(false);
            }

            if (rewardCardRect != null && _capturedRewardPos)
            {
                rewardCardRect.anchoredPosition = _rewardCardBaseAnchoredPos;
                rewardCardRect.localScale = Vector3.one;
            }
        }

        public void TriggerOpen()
        {
            if (_isAnimating || _isOpened)
            {
                return;
            }

            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            ProceduralSfxManager.PlayUiClickGlobal();
            _sequenceCoroutine = StartCoroutine(PlayOpenSequenceRoutine());
        }

        private IEnumerator PlayOpenSequenceRoutine()
        {
            _isAnimating = true;

            if (chestClickButton != null) chestClickButton.interactable = false;
            if (openPromptButton != null) openPromptButton.gameObject.SetActive(false);
            if (tapHintText != null) tapHintText.gameObject.SetActive(false);

            RectTransform chestRt = chestImage != null ? chestImage.rectTransform : null;

            // 1. Tension Shake (~0.32s): ChestOpen_2 + rapid horizontal micro-shake (±7px) + squash (1.05, 0.94)
            SetFrame(1);
            const float shakeDur = 0.32f;
            float t = 0f;
            while (t < shakeDur)
            {
                t += Time.unscaledDeltaTime;
                float norm = Mathf.Clamp01(t / shakeDur);
                if (chestRt != null)
                {
                    float offsetX = Mathf.Sin(t * 62f) * 7.5f * (0.6f + 0.4f * norm);
                    chestRt.anchoredPosition = closedPosition + new Vector2(offsetX, 0f);
                    chestRt.localScale = new Vector3(
                        Mathf.Lerp(1f, 1.05f, norm),
                        Mathf.Lerp(1f, 0.94f, norm),
                        1f);
                }

                yield return null;
            }

            // 2. Seal Break (~0.12s): ChestOpen_3 + upward hop + stretch (0.95, 1.08)
            SetFrame(2);
            ProceduralSfxManager.Instance?.PlayShieldBlock();
            const float breakDur = 0.12f;
            t = 0f;
            while (t < breakDur)
            {
                t += Time.unscaledDeltaTime;
                float norm = Mathf.Clamp01(t / breakDur);
                if (chestRt != null)
                {
                    float hopY = Mathf.Sin(norm * Mathf.PI) * 26f;
                    chestRt.anchoredPosition = closedPosition + new Vector2(0f, hopY);
                    chestRt.localScale = new Vector3(0.95f, 1.08f, 1f);
                }

                yield return null;
            }

            // 3. Golden Light Burst (~0.24s): ChestOpen_4 + #F4D67C flash + scale punch 1.10 -> 1.0
            SetFrame(3);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayChestOpen();
            }
            else
            {
                ProceduralSfxManager.Instance?.PlayVictory();
            }
            HapticManager.Instance?.Medium();

            if (goldenFlashOverlay != null)
            {
                goldenFlashOverlay.gameObject.SetActive(true);
            }

            const float burstDur = 0.24f;
            t = 0f;
            while (t < burstDur)
            {
                t += Time.unscaledDeltaTime;
                float norm = Mathf.Clamp01(t / burstDur);
                float punch = Mathf.Lerp(1.10f, 1.00f, norm);

                if (chestRt != null)
                {
                    chestRt.anchoredPosition = closedPosition;
                    chestRt.localScale = new Vector3(punch, punch, 1f);
                }

                if (goldenFlashOverlay != null)
                {
                    Color fc = goldenFlashColor;
                    fc.a = Mathf.Lerp(0.62f, 0f, norm * norm);
                    goldenFlashOverlay.color = fc;
                }

                yield return null;
            }

            if (goldenFlashOverlay != null)
            {
                goldenFlashOverlay.gameObject.SetActive(false);
            }

            // 4. Open State & Reward Reveal (~0.32s): ChestOpen_5 slides to top (240x240) + reward card rises (0.7 -> 1.0, alpha 0 -> 1)
            SetFrame(4);
            CaptureRewardCardBasePos();

            if (rewardRevealGroup != null)
            {
                rewardRevealGroup.gameObject.SetActive(true);
                rewardRevealGroup.alpha = 0f;
                rewardRevealGroup.interactable = false;
                rewardRevealGroup.blocksRaycasts = false;
            }

            const float revealDur = 0.32f;
            t = 0f;
            while (t < revealDur)
            {
                t += Time.unscaledDeltaTime;
                float norm = Mathf.Clamp01(t / revealDur);
                float easeOut = 1f - (1f - norm) * (1f - norm);

                if (chestRt != null)
                {
                    chestRt.anchoredPosition = Vector2.Lerp(closedPosition, openPosition, easeOut);
                    chestRt.sizeDelta = Vector2.Lerp(closedSize, openSize, easeOut);
                    chestRt.localScale = Vector3.one;
                }

                if (rewardRevealGroup != null)
                {
                    rewardRevealGroup.alpha = easeOut;
                }

                if (rewardCardRect != null && _capturedRewardPos)
                {
                    float s = Mathf.Lerp(0.70f, 1.00f, easeOut);
                    rewardCardRect.localScale = new Vector3(s, s, 1f);
                    rewardCardRect.anchoredPosition = _rewardCardBaseAnchoredPos + new Vector2(0f, Mathf.Lerp(-55f, 0f, easeOut));
                }

                yield return null;
            }

            if (chestRt != null)
            {
                chestRt.anchoredPosition = openPosition;
                chestRt.sizeDelta = openSize;
                chestRt.localScale = Vector3.one;
            }

            if (rewardRevealGroup != null)
            {
                rewardRevealGroup.alpha = 1f;
                rewardRevealGroup.interactable = true;
                rewardRevealGroup.blocksRaycasts = true;
            }

            if (rewardCardRect != null && _capturedRewardPos)
            {
                rewardCardRect.localScale = Vector3.one;
                rewardCardRect.anchoredPosition = _rewardCardBaseAnchoredPos;
            }

            _isAnimating = false;
            _isOpened = true;
            _sequenceCoroutine = null;
        }

        private void SetFrame(int index)
        {
            if (chestImage == null || frames == null || index < 0 || index >= frames.Length)
            {
                return;
            }

            if (frames[index] != null)
            {
                chestImage.sprite = frames[index];
            }
        }

        private void CaptureRewardCardBasePos()
        {
            if (!_capturedRewardPos && rewardCardRect != null)
            {
                _rewardCardBaseAnchoredPos = rewardCardRect.anchoredPosition;
                _capturedRewardPos = true;
            }
        }
    }
}
