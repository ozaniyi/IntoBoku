using Game.Combat;
using Game.Recognition;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Renders a faint, integer-scaled Kanji ghost silhouette underneath PixelInkCanvas
    /// inside the DrawingArea so players can trace spells directly.
    /// Also exposes an optional single-line TMP_Text hint for tutorials.
    /// </summary>
    public class KanjiGhostGuide : MonoBehaviour
    {
        public static readonly Color DefaultGhostColor = new Color(0.094f, 0.078f, 0.110f, 0.18f); // #18141C @ 18%
        public static readonly Color DefaultHintColor = new Color(0.094f, 0.078f, 0.110f, 0.65f);  // #18141C @ 65%

        [Header("Scene References")]
        [SerializeField] private CombatController combatController;
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private Image ghostImage;
        [SerializeField] private TMP_Text hintLabel;

        [Header("Visual Settings")]
        [SerializeField] private Color ghostColor = new Color(0.094f, 0.078f, 0.110f, 0.18f);
        [SerializeField] private Color hintColor = new Color(0.094f, 0.078f, 0.110f, 0.65f);
        [SerializeField, Min(1)] private int targetPixelScale = 12; // 12x of 24x24 = 288x288
        [SerializeField, Min(1)] private int baseSpriteSize = 24;

        public SpellData CurrentSpell => _currentSpell;
        public bool IsVisible => _isVisible;
        public bool IsLockedUntilCleared => _lockUntilCleared;

        private SpellData _currentSpell;
        private bool _isVisible;
        private bool _lockUntilCleared;
        private float _tempHintTimer;

        private void Awake()
        {
            if (combatController == null)
            {
                combatController = FindFirstObjectByType<CombatController>(FindObjectsInactive.Include);
            }

            if (drawingPad == null)
            {
                drawingPad = FindFirstObjectByType<DrawingPad>(FindObjectsInactive.Include);
            }

            if (ghostImage == null)
            {
                ghostImage = GetComponentInChildren<Image>(true);
            }

            if (hintLabel == null)
            {
                hintLabel = GetComponentInChildren<TMP_Text>(true);
            }

            if (ghostImage != null)
            {
                ghostImage.raycastTarget = false;
                ghostImage.preserveAspect = true;
                ghostImage.color = ghostColor;
            }

            if (hintLabel != null)
            {
                hintLabel.raycastTarget = false;
                hintLabel.color = hintColor;
            }

            HideGuide();
        }

        private void OnEnable()
        {
            if (combatController != null)
            {
                combatController.OnSpellCast += HandleSpellCast;
                combatController.OnEncounterStarted += HandleEncounterStarted;
                combatController.OnCombatRestarted += HandleCombatRestarted;
                combatController.OnCombatEnded += HandleCombatEnded;
            }
            else if (drawingPad != null)
            {
                drawingPad.OnSpellRecognized += HandleDrawingPadRecognized;
            }
        }

        private void OnDisable()
        {
            if (combatController != null)
            {
                combatController.OnSpellCast -= HandleSpellCast;
                combatController.OnEncounterStarted -= HandleEncounterStarted;
                combatController.OnCombatRestarted -= HandleCombatRestarted;
                combatController.OnCombatEnded -= HandleCombatEnded;
            }

            if (drawingPad != null)
            {
                drawingPad.OnSpellRecognized -= HandleDrawingPadRecognized;
            }
        }

        private void Update()
        {
            if (_tempHintTimer <= 0f)
            {
                return;
            }

            _tempHintTimer -= Time.unscaledDeltaTime;
            if (_tempHintTimer <= 0f)
            {
                _tempHintTimer = 0f;
                if (!_isVisible && hintLabel != null)
                {
                    hintLabel.text = string.Empty;
                    hintLabel.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Shows a short, non-intrusive hint message on HintLabel when no ghost guide is open.
        /// Auto-hides after duration or immediately when the player opens/closes a guide.
        /// </summary>
        public void ShowTemporaryHint(string message, float duration = 2.5f)
        {
            if (_isVisible || hintLabel == null || string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            hintLabel.text = message;
            hintLabel.color = hintColor;
            hintLabel.gameObject.SetActive(true);
            _tempHintTimer = Mathf.Max(0.25f, duration);
        }

        /// <summary>
        /// Displays the ghost Kanji guide for the given spell, with optional single-line hint text.
        /// </summary>
        public void ShowGuide(SpellData spell, string hintText = null, bool lockUntilCleared = false)
        {
            if (spell == null || spell.kanjiIcon == null)
            {
                HideGuide();
                return;
            }

            _currentSpell = spell;
            _lockUntilCleared = lockUntilCleared;
            _isVisible = true;
            _tempHintTimer = 0f;

            if (ghostImage != null)
            {
                ghostImage.sprite = spell.kanjiIcon;
                ghostImage.preserveAspect = true;
                ghostImage.raycastTarget = false;
                ghostImage.color = ghostColor;
                UpdateGhostIntegerSize();
                ghostImage.enabled = true;
                ghostImage.gameObject.SetActive(true);
            }

            if (hintLabel != null)
            {
                bool hasHint = !string.IsNullOrWhiteSpace(hintText);
                hintLabel.text = hasHint ? hintText : string.Empty;
                hintLabel.color = hintColor;
                hintLabel.gameObject.SetActive(hasHint);
            }
        }

        /// <summary>
        /// Hides the ghost Kanji guide and clears any hint text.
        /// </summary>
        public void HideGuide()
        {
            _currentSpell = null;
            _lockUntilCleared = false;
            _isVisible = false;
            _tempHintTimer = 0f;

            if (ghostImage != null)
            {
                ghostImage.enabled = false;
                ghostImage.gameObject.SetActive(false);
            }

            if (hintLabel != null)
            {
                hintLabel.text = string.Empty;
                hintLabel.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Toggles the ghost guide for the given spell (hides if already showing the same spell,
        /// otherwise switches to the new spell).
        /// </summary>
        public void ToggleGuide(SpellData spell)
        {
            if (spell == null)
            {
                HideGuide();
                return;
            }

            if (_isVisible && _currentSpell == spell)
            {
                HideGuide();
                return;
            }

            ShowGuide(spell);
        }

        private void UpdateGhostIntegerSize()
        {
            if (ghostImage == null)
            {
                return;
            }

            RectTransform parentRt = transform.parent as RectTransform;
            int scale = Mathf.Max(1, targetPixelScale);

            if (parentRt != null)
            {
                Rect rect = parentRt.rect;
                if (rect.width > 10f && rect.height > 10f)
                {
                    float maxAvailable = Mathf.Min(rect.width, rect.height) * 0.72f;
                    int maxScale = Mathf.Max(1, Mathf.FloorToInt(maxAvailable / Mathf.Max(1, baseSpriteSize)));
                    scale = Mathf.Min(scale, maxScale);
                }
            }

            float pixelDimension = baseSpriteSize * scale;
            ghostImage.rectTransform.sizeDelta = new Vector2(pixelDimension, pixelDimension);
        }

        private void HandleSpellCast(SpellData castSpell)
        {
            if (_isVisible && !_lockUntilCleared && castSpell != null && castSpell == _currentSpell)
            {
                HideGuide();
            }
        }

        private void HandleDrawingPadRecognized(SpellData recognizedSpell, RecognitionResult result)
        {
            if (_isVisible && !_lockUntilCleared && recognizedSpell != null && recognizedSpell == _currentSpell)
            {
                HideGuide();
            }
        }

        private void HandleEncounterStarted(EnemyData enemyData)
        {
            HideGuide();
        }

        private void HandleCombatRestarted()
        {
            HideGuide();
        }

        private void HandleCombatEnded(CombatState finalState)
        {
            HideGuide();
        }
    }
}
