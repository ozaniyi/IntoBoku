using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Lightweight, zero-allocation object-pooled pixel-art ink splatter overlay inside DrawingArea.
    /// Emits crisp 4x4 - 8x8 square droplets on fast brush flicks and spell recognition bursts
    /// without touching $P point collection or blocking pointer raycasts.
    /// </summary>
    public class InkSplatterEffect : MonoBehaviour
    {
        private class Droplet
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Position;
            public Vector2 Velocity;
            public Color BaseColor;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private static readonly Color InkColor = new Color(0.094f, 0.078f, 0.110f, 1f);     // #18141C
        private static readonly Color CrimsonColor = new Color(0.702f, 0.149f, 0.118f, 1f); // #B3261E
        private static readonly Color GoldColor = new Color(0.831f, 0.639f, 0.349f, 1f);    // #D4A359

        [Header("Pool & Brush Flick Settings")]
        [SerializeField, Range(16, 64)] private int poolSize = 44;
        [SerializeField] private float minFlickSpeedPxPerSec = 780f;
        [SerializeField] private float flickCooldown = 0.028f;
        [SerializeField] private float dropletDrag = 6.5f;

        private RectTransform _containerRect;
        private Camera _uiCamera;
        private Droplet[] _pool;
        private int _nextIndex;
        private float _lastFlickTime;

        private void Awake()
        {
            _containerRect = transform as RectTransform;
            ResolveUiCamera();
            InitializePool();
        }

        private void OnDisable()
        {
            ClearAll();
        }

        private void Update()
        {
            if (_pool == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            float damp = Mathf.Exp(-dropletDrag * dt);

            for (int i = 0; i < _pool.Length; i++)
            {
                Droplet d = _pool[i];
                if (!d.Active)
                {
                    continue;
                }

                d.Elapsed += dt;
                if (d.Elapsed >= d.Duration)
                {
                    d.Active = false;
                    d.Image.enabled = false;
                    continue;
                }

                d.Velocity *= damp;
                d.Position += d.Velocity * dt;
                d.Rect.anchoredPosition = d.Position;

                float t = Mathf.Clamp01(d.Elapsed / d.Duration);
                Color c = d.BaseColor;
                c.a = Mathf.Lerp(0.95f, 0f, t * t);
                d.Image.color = c;
            }
        }

        /// <summary>
        /// Spawns 1-2 dark ink droplets when brush movement exceeds the flick speed threshold.
        /// </summary>
        public void TrySpawnFlickSplatter(Vector2 screenPosition, Vector2 screenVelocity)
        {
            if (!gameObject.activeInHierarchy || _pool == null)
            {
                return;
            }

            float scale = Mathf.Max(0.5f, Screen.width / 1080f);
            float normalizedSpeed = screenVelocity.magnitude / scale;
            if (normalizedSpeed < minFlickSpeedPxPerSec)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now - _lastFlickTime < flickCooldown)
            {
                return;
            }

            _lastFlickTime = now;

            if (!ScreenToLocal(screenPosition, out Vector2 localPos))
            {
                return;
            }

            Vector2 dir = screenVelocity.normalized;
            int count = UnityEngine.Random.value < 0.45f ? 2 : 1;

            for (int i = 0; i < count; i++)
            {
                float angleOffset = UnityEngine.Random.Range(-55f, 55f) * Mathf.Deg2Rad;
                float cos = Mathf.Cos(angleOffset);
                float sin = Mathf.Sin(angleOffset);
                Vector2 scatterDir = new Vector2(dir.x * cos - dir.y * sin, dir.x * sin + dir.y * cos);

                float speed = UnityEngine.Random.Range(140f, 340f);
                float size = UnityEngine.Random.Range(0, 3) == 0 ? 8f : (UnityEngine.Random.value < 0.5f ? 4f : 6f);
                float dur = UnityEngine.Random.Range(0.25f, 0.40f);

                SpawnDroplet(
                    localPos + scatterDir * UnityEngine.Random.Range(4f, 14f),
                    scatterDir * speed,
                    size,
                    InkColor,
                    dur);
            }
        }

        /// <summary>
        /// Spawns an 8-12 droplet ink burst on spell recognition (crimson accents normally, gold on Perfect Draw).
        /// </summary>
        public void SpawnSpellBurst(Vector2 screenPosition, bool isPerfect)
        {
            if (!gameObject.activeInHierarchy || _pool == null)
            {
                return;
            }

            Vector2 origin;
            if (screenPosition.sqrMagnitude <= 1f || !ScreenToLocal(screenPosition, out origin))
            {
                origin = Vector2.zero;
            }

            int count = isPerfect ? 12 : 9;
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.28f, 0.28f);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float speed = UnityEngine.Random.Range(isPerfect ? 220f : 160f, isPerfect ? 520f : 380f);
                float size = UnityEngine.Random.value < 0.45f ? 8f : 6f;
                float dur = UnityEngine.Random.Range(0.28f, 0.42f);

                Color col;
                if (isPerfect)
                {
                    col = (i % 3 == 0) ? InkColor : GoldColor;
                }
                else
                {
                    col = (i % 3 == 0) ? CrimsonColor : InkColor;
                }

                SpawnDroplet(origin + dir * UnityEngine.Random.Range(6f, 18f), dir * speed, size, col, dur);
            }
        }

        public void ClearAll()
        {
            if (_pool == null)
            {
                return;
            }

            for (int i = 0; i < _pool.Length; i++)
            {
                _pool[i].Active = false;
                if (_pool[i].Image != null)
                {
                    _pool[i].Image.enabled = false;
                }
            }
        }

        private void SpawnDroplet(Vector2 localPos, Vector2 velocity, float sizePx, Color color, float duration)
        {
            Droplet d = _pool[_nextIndex];
            _nextIndex = (_nextIndex + 1) % _pool.Length;

            d.Position = localPos;
            d.Velocity = velocity;
            d.BaseColor = color;
            d.Elapsed = 0f;
            d.Duration = duration;
            d.Active = true;

            d.Rect.anchoredPosition = localPos;
            d.Rect.sizeDelta = new Vector2(sizePx, sizePx);
            d.Image.color = color;
            d.Image.enabled = true;
        }

        private void InitializePool()
        {
            int count = Mathf.Clamp(poolSize, 16, 64);
            _pool = new Droplet[count];

            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"InkDrop_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(transform, false);

                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(6f, 6f);

                Image img = go.GetComponent<Image>();
                img.raycastTarget = false;
                img.color = InkColor;
                img.enabled = false;

                _pool[i] = new Droplet
                {
                    Rect = rt,
                    Image = img,
                    Active = false
                };
            }
        }

        private bool ScreenToLocal(Vector2 screenPosition, out Vector2 localPoint)
        {
            if (_containerRect == null)
            {
                localPoint = Vector2.zero;
                return false;
            }

            if (_uiCamera == null)
            {
                ResolveUiCamera();
            }

            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_containerRect, screenPosition, _uiCamera, out localPoint);
        }

        private void ResolveUiCamera()
        {
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                _uiCamera = parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main;
            }
            else
            {
                _uiCamera = null;
            }
        }
    }
}
