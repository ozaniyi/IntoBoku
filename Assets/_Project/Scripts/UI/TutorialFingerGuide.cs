using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Lightweight procedural Sumi-e brush-tip / finger animation overlaid on DrawingPad
    /// for the interactive first-launch tutorial (Kesik 一 and 3-stroke Toprak 土).
    /// Automatically hides while the player is actively touching/drawing and reappears smoothly if idle.
    /// </summary>
    public class TutorialFingerGuide : MonoBehaviour
    {
        public enum GuidePattern
        {
            None,
            Kesik,
            Toprak
        }

        private struct StrokeSegment
        {
            public Vector2 StartNorm;
            public Vector2 EndNorm;
            public float Duration;
            public float PauseAfter;
        }

        private static readonly StrokeSegment[] KesikStrokes =
        {
            new StrokeSegment { StartNorm = new Vector2(0.22f, 0.50f), EndNorm = new Vector2(0.78f, 0.50f), Duration = 0.72f, PauseAfter = 0.65f }
        };

        private static readonly StrokeSegment[] ToprakStrokes =
        {
            new StrokeSegment { StartNorm = new Vector2(0.34f, 0.68f), EndNorm = new Vector2(0.66f, 0.68f), Duration = 0.45f, PauseAfter = 0.28f },
            new StrokeSegment { StartNorm = new Vector2(0.50f, 0.80f), EndNorm = new Vector2(0.50f, 0.28f), Duration = 0.52f, PauseAfter = 0.28f },
            new StrokeSegment { StartNorm = new Vector2(0.22f, 0.28f), EndNorm = new Vector2(0.78f, 0.28f), Duration = 0.62f, PauseAfter = 0.75f }
        };

        private static readonly Color CrimsonTrail = new Color(0.702f, 0.149f, 0.118f, 0.72f); // #B3261E
        private static readonly Color GoldTrail = new Color(0.831f, 0.639f, 0.349f, 0.72f);    // #D4A359

        [SerializeField] private RectTransform drawingArea;
        [SerializeField] private int trailDotCount = 10;

        private RectTransform _rootRt;
        private CanvasGroup _canvasGroup;
        private RectTransform _pointerRt;
        private Image _pointerImage;
        private RectTransform[] _trailDots;
        private Image[] _trailImages;
        private float[] _trailAges;
        private Texture2D _pointerTex;
        private Texture2D _dotTex;

        private GuidePattern _pattern = GuidePattern.None;
        private StrokeSegment[] _activeStrokes;
        private int _strokeIdx;
        private float _strokeElapsed;
        private float _trailSpawnAccum;
        private int _trailHead;
        private float _resumeDelayTimer;
        private bool _initialized;

        private void Awake()
        {
            EnsureVisuals();
            Hide();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            ClearTrailDots();
        }

        private void OnDestroy()
        {
            StopAllCoroutines();
            if (_pointerTex != null) Destroy(_pointerTex);
            if (_dotTex != null) Destroy(_dotTex);
        }

        public void SetDrawingArea(RectTransform area)
        {
            drawingArea = area;
        }

        public void PlayKesik()
        {
            EnsureVisuals();
            _pattern = GuidePattern.Kesik;
            _activeStrokes = KesikStrokes;
            ResetAnimationCycle();
            gameObject.SetActive(true);
        }

        public void PlayToprak()
        {
            EnsureVisuals();
            _pattern = GuidePattern.Toprak;
            _activeStrokes = ToprakStrokes;
            ResetAnimationCycle();
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            _pattern = GuidePattern.None;
            _activeStrokes = null;
            if (this == null)
            {
                return;
            }

            StopAllCoroutines();
            ClearTrailDots();
            if (_canvasGroup != null) _canvasGroup.alpha = 0f;
            if (gameObject != null && gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (_pattern == GuidePattern.None || _activeStrokes == null || _activeStrokes.Length == 0)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            bool userTouching = IsUserPressingPointer();
            if (userTouching)
            {
                _resumeDelayTimer = 0.65f;
                if (_canvasGroup != null) _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, 0f, dt * 8f);
                return;
            }

            if (_resumeDelayTimer > 0f)
            {
                _resumeDelayTimer -= dt;
                if (_resumeDelayTimer <= 0f)
                {
                    ResetAnimationCycle();
                }
                return;
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, 1f, dt * 4.5f);
            }

            TickStrokeAnimation(dt);
            TickTrailDots(dt);
        }

        private void TickStrokeAnimation(float dt)
        {
            StrokeSegment seg = _activeStrokes[_strokeIdx];
            _strokeElapsed += dt;

            Rect rect = _rootRt != null && _rootRt.rect.width > 10f
                ? _rootRt.rect
                : new Rect(-500f, -400f, 1000f, 800f);

            if (_strokeElapsed <= seg.Duration)
            {
                float t = Mathf.Clamp01(_strokeElapsed / Mathf.Max(0.05f, seg.Duration));
                // Smooth ease-in-out calligraphy motion
                float smooth = t * t * (3f - 2f * t);
                Vector2 normPos = Vector2.Lerp(seg.StartNorm, seg.EndNorm, smooth);
                Vector2 localPos = new Vector2(
                    (normPos.x - 0.5f) * rect.width,
                    (normPos.y - 0.5f) * rect.height);

                if (_pointerRt != null)
                {
                    _pointerRt.anchoredPosition = localPos;
                    _pointerRt.localScale = Vector3.one * 0.94f;
                }
                if (_pointerImage != null)
                {
                    _pointerImage.color = Color.white;
                }

                _trailSpawnAccum += dt;
                if (_trailSpawnAccum >= 0.045f)
                {
                    _trailSpawnAccum = 0f;
                    SpawnTrailDot(localPos);
                }
            }
            else if (_strokeElapsed <= seg.Duration + seg.PauseAfter)
            {
                // Finger lifted between strokes
                if (_pointerRt != null)
                {
                    _pointerRt.localScale = Vector3.one * 1.08f;
                }
                if (_pointerImage != null)
                {
                    _pointerImage.color = new Color(1f, 1f, 1f, 0.45f);
                }
            }
            else
            {
                _strokeElapsed = 0f;
                _strokeIdx = (_strokeIdx + 1) % _activeStrokes.Length;
                if (_strokeIdx == 0)
                {
                    ClearTrailDots();
                }
            }
        }

        private void SpawnTrailDot(Vector2 localPos)
        {
            if (_trailDots == null || _trailDots.Length == 0)
            {
                return;
            }

            int idx = _trailHead;
            _trailHead = (_trailHead + 1) % _trailDots.Length;

            _trailDots[idx].anchoredPosition = localPos;
            _trailDots[idx].localScale = Vector3.one;
            _trailDots[idx].gameObject.SetActive(true);
            _trailAges[idx] = 0f;

            if (_trailImages[idx] != null)
            {
                _trailImages[idx].color = (idx % 2 == 0) ? CrimsonTrail : GoldTrail;
            }
        }

        private void TickTrailDots(float dt)
        {
            if (_trailDots == null) return;
            const float dotLifetime = 0.55f;

            for (int i = 0; i < _trailDots.Length; i++)
            {
                if (!_trailDots[i].gameObject.activeSelf) continue;
                _trailAges[i] += dt;
                float t = Mathf.Clamp01(_trailAges[i] / dotLifetime);
                if (t >= 1f)
                {
                    _trailDots[i].gameObject.SetActive(false);
                    continue;
                }

                Color c = _trailImages[i].color;
                c.a = Mathf.Lerp(0.72f, 0f, t);
                _trailImages[i].color = c;
                float s = Mathf.Lerp(1.0f, 0.45f, t);
                _trailDots[i].localScale = new Vector3(s, s, 1f);
            }
        }

        private void ResetAnimationCycle()
        {
            _strokeIdx = 0;
            _strokeElapsed = 0f;
            _trailSpawnAccum = 0f;
            ClearTrailDots();
        }

        private void ClearTrailDots()
        {
            if (_trailDots == null) return;
            for (int i = 0; i < _trailDots.Length; i++)
            {
                if (_trailDots[i] != null) _trailDots[i].gameObject.SetActive(false);
            }
        }

        private bool IsUserPressingPointer()
        {
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            {
                return true;
            }

            if (Pointer.current != null && Pointer.current.press.isPressed)
            {
                return true;
            }

            return false;
        }

        private void EnsureVisuals()
        {
            if (_initialized) return;

            _rootRt = GetComponent<RectTransform>();
            if (_rootRt == null) _rootRt = gameObject.AddComponent<RectTransform>();
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            Sprite dotSprite = BuildDotSprite();
            Sprite pointerSprite = BuildBrushPointerSprite();

            int count = Mathf.Max(6, trailDotCount);
            _trailDots = new RectTransform[count];
            _trailImages = new Image[count];
            _trailAges = new float[count];

            for (int i = 0; i < count; i++)
            {
                GameObject dotGo = new GameObject($"TrailDot_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                dotGo.transform.SetParent(transform, false);
                RectTransform drt = dotGo.GetComponent<RectTransform>();
                drt.sizeDelta = new Vector2(20f, 20f);
                Image dimg = dotGo.GetComponent<Image>();
                dimg.sprite = dotSprite;
                dimg.raycastTarget = false;
                dotGo.SetActive(false);
                _trailDots[i] = drt;
                _trailImages[i] = dimg;
            }

            GameObject ptrGo = new GameObject("BrushPointer", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            ptrGo.transform.SetParent(transform, false);
            _pointerRt = ptrGo.GetComponent<RectTransform>();
            _pointerRt.sizeDelta = new Vector2(68f, 68f);
            _pointerRt.pivot = new Vector2(0.25f, 0.75f);
            _pointerImage = ptrGo.GetComponent<Image>();
            _pointerImage.sprite = pointerSprite;
            _pointerImage.preserveAspect = true;
            _pointerImage.raycastTarget = false;

            _initialized = true;
        }

        private Sprite BuildDotSprite()
        {
            const int sz = 16;
            _dotTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color32[] px = new Color32[sz * sz];
            Color32 white = new Color32(255, 255, 255, 255);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = x - 7.5f;
                    float dy = y - 7.5f;
                    if (dx * dx + dy * dy <= 42f) px[y * sz + x] = white;
                }
            }
            _dotTex.SetPixels32(px);
            _dotTex.Apply(false, true);
            return Sprite.Create(_dotTex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16f);
        }

        private Sprite BuildBrushPointerSprite()
        {
            const int sz = 32;
            _pointerTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color32[] px = new Color32[sz * sz];
            Color32 ink = new Color32(0x18, 0x14, 0x1C, 255);
            Color32 crimson = new Color32(0xB3, 0x26, 0x1E, 255);
            Color32 gold = new Color32(0xD4, 0xA3, 0x59, 255);
            Color32 parch = new Color32(0xEF, 0xE6, 0xD5, 255);

            // Crisp diagonal calligraphy brush pointing to top-left tip (x=6, y=25)
            for (int i = 0; i < 20; i++)
            {
                int cx = 6 + i;
                int cy = 25 - i;
                int rad = i < 5 ? (1 + i / 2) : (i < 9 ? 3 : 2);
                Color32 col = i < 6 ? crimson : (i < 9 ? gold : ink);
                for (int dy = -rad; dy <= rad; dy++)
                {
                    for (int dx = -rad; dx <= rad; dx++)
                    {
                        int x = cx + dx;
                        int y = cy + dy;
                        if (x >= 0 && x < sz && y >= 0 && y < sz && dx * dx + dy * dy <= rad * rad + 1)
                        {
                            bool edge = dx * dx + dy * dy >= rad * rad;
                            px[y * sz + x] = edge && i >= 6 ? parch : col;
                        }
                    }
                }
            }

            _pointerTex.SetPixels32(px);
            _pointerTex.Apply(false, true);
            return Sprite.Create(_pointerTex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16f);
        }
    }
}
