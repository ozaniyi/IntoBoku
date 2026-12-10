using System.Globalization;
using Game.Combat;
using Game.Recognition;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Temporary debug overlay displaying the latest recognized or failed seal name and score.
    /// </summary>
    public class DrawingPadDebugView : MonoBehaviour
    {
        [SerializeField] private DrawingPad drawingPad;
        [SerializeField] private Text debugText;

        [Header("Text Colors")]
        [SerializeField] private Color idleColor = new Color(0.24f, 0.20f, 0.16f, 1f);
        [SerializeField] private Color matchColor = new Color(0.11f, 0.37f, 0.13f, 1f);
        [SerializeField] private Color failColor = new Color(0.61f, 0.11f, 0.11f, 1f);

        private void Awake()
        {
            if (debugText == null)
            {
                debugText = GetComponent<Text>();
            }

            if (debugText != null)
            {
                debugText.color = idleColor;
                debugText.text = "Ready — Draw a seal";
            }
        }

        private void OnEnable()
        {
            if (drawingPad != null)
            {
                drawingPad.OnSpellRecognized += HandleSpellRecognized;
                drawingPad.OnSpellFailed += HandleSpellFailed;
            }
        }

        private void OnDisable()
        {
            if (drawingPad != null)
            {
                drawingPad.OnSpellRecognized -= HandleSpellRecognized;
                drawingPad.OnSpellFailed -= HandleSpellFailed;
            }
        }

        private void HandleSpellRecognized(SpellData spell, RecognitionResult result)
        {
            if (debugText == null)
            {
                return;
            }

            string score = result.Score.ToString("0.00", CultureInfo.InvariantCulture);
            debugText.color = matchColor;
            debugText.text = $"MATCH: {spell.displayName} ({score})";
        }

        private void HandleSpellFailed(RecognitionResult result)
        {
            if (debugText == null)
            {
                return;
            }

            string bestName = drawingPad != null
                ? drawingPad.ResolveDisplayName(result.TemplateName)
                : result.TemplateName;
            string score = result.Score.ToString("0.00", CultureInfo.InvariantCulture);

            debugText.color = failColor;
            debugText.text = $"FAIL: {bestName} ({score})";
        }
    }
}
