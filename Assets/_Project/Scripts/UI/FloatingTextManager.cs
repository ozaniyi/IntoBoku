using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Spawns animated floating combat numbers and status callouts on the 1080x1920 HD Canvas
    /// with scale punch, upward drift, and smooth 0.8s fade-out.
    /// </summary>
    public class FloatingTextManager : MonoBehaviour
    {
        private class FloatingEntry
        {
            public RectTransform Rect;
            public Text Label;
            public Outline Outline;
            public Vector2 StartPos;
            public float ArcDriftX;
            public float PunchScale;
            public float Elapsed;
            public float Duration;
            public float FloatDistance;
            public Color BaseColor;
            public bool Active;
        }

        [Header("Container & Timing")]
        [SerializeField] private RectTransform spawnLayer;
        [SerializeField] private Font boldFont;
        [SerializeField] private float defaultDuration = 0.80f;
        [SerializeField] private float defaultFloatDistance = 125f;
        [SerializeField] private float horizontalJitter = 44f;

        [Header("Colors")]
        [SerializeField] private Color normalDamageColor = new Color(0.80f, 0.22f, 0.12f, 1f);
        [SerializeField] private Color heavyDamageColor = new Color(0.85f, 0.62f, 0.08f, 1f);
        [SerializeField] private Color poisonDamageColor = new Color(0.18f, 0.56f, 0.24f, 1f);
        [SerializeField] private Color shieldColor = new Color(0.17f, 0.44f, 0.64f, 1f);
        [SerializeField] private Color healColor = new Color(0.12f, 0.54f, 0.28f, 1f);
        [SerializeField] private Color stunColor = new Color(0.86f, 0.64f, 0.04f, 1f);
        [SerializeField] private Color warningColor = new Color(0.76f, 0.34f, 0.10f, 1f);
        [SerializeField] private Color invalidColor = new Color(0.62f, 0.16f, 0.16f, 1f);

        private readonly List<FloatingEntry> _pool = new List<FloatingEntry>();
        private Font _uiFont;

        private void Awake()
        {
            _uiFont = boldFont != null ? boldFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (spawnLayer == null)
            {
                spawnLayer = transform as RectTransform;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _pool.Count; i++)
            {
                FloatingEntry entry = _pool[i];
                if (!entry.Active)
                {
                    continue;
                }

                entry.Elapsed += dt;
                float t = Mathf.Clamp01(entry.Elapsed / entry.Duration);

                // Calligraphic arc drift + ease-out upward lift
                float easeOut = 1f - (1f - t) * (1f - t);
                float arcOffsetX = entry.ArcDriftX * t;
                entry.Rect.anchoredPosition = entry.StartPos + new Vector2(arcOffsetX, entry.FloatDistance * easeOut);

                // Quick scale punch over first 20% of lifetime
                float scale = t < 0.20f
                    ? Mathf.Lerp(entry.PunchScale, 1.0f, t / 0.20f)
                    : 1.0f;
                entry.Rect.localScale = new Vector3(scale, scale, 1f);

                // Smooth fade-out in final 40%
                float alpha = t < 0.60f
                    ? 1f
                    : Mathf.Lerp(1f, 0f, (t - 0.60f) / 0.40f);
                Color c = entry.BaseColor;
                c.a = alpha;
                entry.Label.color = c;

                if (entry.Outline != null)
                {
                    Color oc = entry.Outline.effectColor;
                    oc.a = alpha * 0.85f;
                    entry.Outline.effectColor = oc;
                }

                if (entry.Elapsed >= entry.Duration)
                {
                    entry.Active = false;
                    entry.Rect.gameObject.SetActive(false);
                }
            }
        }

        public void ShowEnemyDamage(int amount, bool isHeavyOrExecute, bool isPoison)
        {
            if (amount <= 0)
            {
                return;
            }

            if (isPoison)
            {
                SpawnNormalized(new Vector2(0.50f, 0.72f), $"-{amount}", poisonDamageColor, 42, 0.80f, 90f, true);
                return;
            }

            if (isHeavyOrExecute)
            {
                SpawnNormalized(new Vector2(0.50f, 0.75f), $"-{amount}!", heavyDamageColor, 64, 0.85f, 110f, true, punchScale: 1.58f, arcRangeX: 52f);
                return;
            }

            SpawnNormalized(new Vector2(0.50f, 0.74f), $"-{amount}", normalDamageColor, 50, 0.80f, 95f, true, punchScale: 1.34f, arcRangeX: 44f);
        }

        public void ShowEnemyShieldFeedback(int absorbed, bool shieldBroken)
        {
            if (shieldBroken)
            {
                SpawnNormalized(new Vector2(0.50f, 0.67f), LocalizationManager.Get("ft_guard_broken"), new Color(0.831f, 0.639f, 0.349f, 1f), 48, 0.95f, 95f, false, punchScale: 1.58f, arcRangeX: 0f);
            }
            else
            {
                SpawnNormalized(new Vector2(0.50f, 0.67f), LocalizationManager.Format("ft_shield_hit", absorbed), new Color(0.82f, 0.85f, 0.89f, 1f), 40, 0.80f, 80f, true, punchScale: 1.32f, arcRangeX: 30f);
            }
        }

        public void ShowEnemyStunned()
        {
            SpawnNormalized(new Vector2(0.50f, 0.66f), LocalizationManager.Get("ft_suppressed"), stunColor, 44, 0.80f, 80f, false);
        }

        public void ShowPlayerShieldGain(int amount)
        {
            SpawnNormalized(new Vector2(0.61f, 0.91f), LocalizationManager.Format("ft_shield_gain", amount), shieldColor, 40, 0.80f, 90f, false);
        }

        public void ShowRelicFeedback(string message, Color color)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            SpawnNormalized(new Vector2(0.50f, 0.56f), message, color, 42, 0.85f, 85f, false);
        }

        public void ShowPlayerBlocked()
        {
            SpawnNormalized(new Vector2(0.50f, 0.88f), LocalizationManager.Get("ft_blocked"), shieldColor, 46, 0.80f, 95f, false);
        }

        public void ShowPlayerHeal(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            SpawnNormalized(new Vector2(0.26f, 0.91f), $"+{amount} HP", healColor, 44, 0.80f, 90f, false);
        }

        public void ShowPlayerDamage(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            SpawnNormalized(new Vector2(0.26f, 0.91f), $"-{amount} HP", normalDamageColor, 46, 0.80f, 90f, false);
        }

        public void ShowPadCooldownWarning()
        {
            SpawnNormalized(new Vector2(0.50f, 0.48f), LocalizationManager.Get("ft_cooldown"), warningColor, 38, 0.65f, 70f, false);
        }

        public void ShowPadInvalidWarning()
        {
            SpawnNormalized(new Vector2(0.50f, 0.48f), LocalizationManager.Get("ft_retry"), invalidColor, 36, 0.65f, 65f, false);
        }

        public void ShowBossPhaseTwo(string announcement)
        {
            string msg = LocalizationManager.IsEnglish || string.IsNullOrEmpty(announcement)
                ? LocalizationManager.Get("ft_phase2_default")
                : announcement;
            SpawnNormalized(new Vector2(0.50f, 0.78f), msg, new Color(0.702f, 0.149f, 0.118f, 1f), 50, 1.30f, 75f, false);
        }

        public void ShowEnemyRitual(int shieldAmount, int healAmount)
        {
            string msg = LocalizationManager.Format("ft_ritual", shieldAmount, healAmount);
            SpawnNormalized(new Vector2(0.50f, 0.76f), msg, new Color(0.831f, 0.639f, 0.349f, 1f), 38, 0.95f, 80f, false);
        }

        public void ShowPerfectDraw()
        {
            SpawnNormalized(new Vector2(0.50f, 0.64f), LocalizationManager.Get("ft_perfect"), new Color(0.831f, 0.639f, 0.349f, 1f), 46, 0.85f, 75f, false);
        }

        public void ClearAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                _pool[i].Active = false;
                if (_pool[i].Rect != null)
                {
                    _pool[i].Rect.gameObject.SetActive(false);
                }
            }
        }

        private void SpawnNormalized(
            Vector2 normalizedAnchor,
            string text,
            Color color,
            int fontSize,
            float duration,
            float floatDistance,
            bool applyJitter,
            float punchScale = 1.38f,
            float arcRangeX = 0f)
        {
            if (spawnLayer == null)
            {
                return;
            }

            FloatingEntry entry = AcquireEntry();
            Rect rect = spawnLayer.rect;
            float w = rect.width > 10f ? rect.width : 1080f;
            float h = rect.height > 10f ? rect.height : 1920f;

            float jitterX = applyJitter ? Random.Range(-horizontalJitter, horizontalJitter) : 0f;
            float jitterY = applyJitter ? Random.Range(-18f, 18f) : 0f;

            Vector2 startPos = new Vector2(
                (normalizedAnchor.x - 0.5f) * w + jitterX,
                (normalizedAnchor.y - 0.5f) * h + jitterY);

            entry.StartPos = startPos;
            entry.ArcDriftX = arcRangeX > 0.1f ? Random.Range(-arcRangeX, arcRangeX) : 0f;
            entry.PunchScale = Mathf.Max(1.0f, punchScale);
            entry.Elapsed = 0f;
            entry.Duration = duration > 0f ? duration : defaultDuration;
            entry.FloatDistance = floatDistance > 0f ? floatDistance : defaultFloatDistance;
            entry.BaseColor = color;
            entry.Active = true;

            entry.Rect.anchoredPosition = startPos;
            entry.Rect.localScale = new Vector3(entry.PunchScale, entry.PunchScale, 1f);
            entry.Label.text = text;
            entry.Label.fontSize = fontSize;
            entry.Label.color = color;
            entry.Rect.gameObject.SetActive(true);
        }

        private FloatingEntry AcquireEntry()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].Active && _pool[i].Rect != null)
                {
                    return _pool[i];
                }
            }

            GameObject go = new GameObject($"FloatingText_{_pool.Count}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            go.transform.SetParent(spawnLayer, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(600f, 120f);

            Text label = go.GetComponent<Text>();
            label.font = _uiFont;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;

            Outline outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0.094f, 0.078f, 0.110f, 0.90f); // #18141C deep ink contour
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            FloatingEntry created = new FloatingEntry
            {
                Rect = rt,
                Label = label,
                Outline = outline,
                Active = false
            };

            _pool.Add(created);
            return created;
        }
    }
}
