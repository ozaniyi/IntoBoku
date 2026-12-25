using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Low-resolution (135px wide, Point-filtered) pixel art Sumi-e calligraphy canvas.
    /// Supports velocity-sensitive brush pressure, dry-brush #3E3844 edges, occasional fast-flick
    /// 1x1 ink splatter, tapered brush-lift tails, and match-glow / fail-fade animations.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class PixelInkCanvas : MonoBehaviour
    {
        private static readonly Color32 CoreInkColor = new Color32(24, 20, 28, 255);      // #18141C
        private static readonly Color32 DryBrushColor = new Color32(62, 56, 68, 255);     // #3E3844
        private static readonly Color32 ClearPixel = new Color32(0, 0, 0, 0);

        [Header("Pixel Resolution")]
        [SerializeField, Min(32)] private int textureWidth = 135;

        [Header("Sumi-e Brush Settings")]
        [SerializeField] private float pressStartRadius = 2.55f;
        [SerializeField] private float slowBrushRadius = 2.65f;
        [SerializeField] private float fastBrushRadius = 1.15f;
        [SerializeField] private float slowSpeedThreshold = 30f;
        [SerializeField] private float fastSpeedThreshold = 235f;
        [SerializeField, Range(0f, 0.25f)] private float splatterChance = 0.055f;
        [SerializeField] private float tailLengthPixels = 3.2f;

        [Header("Fade Durations")]
        [SerializeField] private float matchFadeDuration = 0.22f;
        [SerializeField] private float failFadeDuration = 0.15f;

        private RawImage _rawImage;
        private RectTransform _rectTransform;
        private Camera _uiCamera;

        private Texture2D _texture;
        private Color32[] _pixels;
        private Color32[] _clearBuffer;
        private int _texWidth;
        private int _texHeight;
        private bool _isDirty;
        private bool _hasInk;

        private bool _isStrokeActive;
        private Vector2 _lastTexPos;
        private Vector2 _lastDirection;
        private float _lastSampleTime;
        private float _smoothedSpeed;
        private float _currentRadius;

        private bool _isFading;
        private float _fadeElapsed;
        private float _fadeDuration;

        private void Awake()
        {
            _rawImage = GetComponent<RawImage>();
            _rectTransform = GetComponent<RectTransform>();
            _rawImage.raycastTarget = false;
            _rawImage.color = Color.white;

            ResolveUiCamera();
            InitializeTexture();
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                Destroy(_texture);
                _texture = null;
            }
        }

        private void Update()
        {
            if (!_isFading)
            {
                return;
            }

            _fadeElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_fadeElapsed / Mathf.Max(0.01f, _fadeDuration));

            Color c = _rawImage.color;
            c.a = Mathf.Lerp(1f, 0f, t * t);
            _rawImage.color = c;

            if (_fadeElapsed >= _fadeDuration)
            {
                ClearImmediate();
            }
        }

        /// <summary>
        /// Starts a new Sumi-e brush stroke at the given screen position.
        /// Immediately cancels any active fade-out so the new stroke begins on a clean canvas.
        /// </summary>
        public void BeginStroke(Vector2 screenPosition)
        {
            EnsureInitialized();

            if (_isFading)
            {
                ClearImmediate();
            }

            if (!ScreenToTexel(screenPosition, out Vector2 texPos))
            {
                return;
            }

            _isStrokeActive = true;
            _lastTexPos = texPos;
            _lastDirection = Vector2.zero;
            _lastSampleTime = Time.unscaledTime;
            _smoothedSpeed = 0f;
            _currentRadius = pressStartRadius;

            StampBrush(texPos, _currentRadius, 0.12f);
            // Subtle 2-3 micro ink droplets on brush press for tactile Sumi-e authenticity
            StampPressMicroSplatter(texPos, 2);
            ApplyIfDirty();
        }

        /// <summary>
        /// Continues the active brush stroke with velocity-sensitive thickness, dry-brush edges,
        /// and occasional 1x1 ink splatter on rapid flicks.
        /// </summary>
        public void ContinueStroke(Vector2 screenPosition)
        {
            if (!_isStrokeActive)
            {
                return;
            }

            EnsureInitialized();

            if (!ScreenToTexel(screenPosition, out Vector2 texPos))
            {
                return;
            }

            Vector2 delta = texPos - _lastTexPos;
            float dist = delta.magnitude;
            if (dist < 0.25f)
            {
                return;
            }

            float now = Time.unscaledTime;
            float dt = Mathf.Max(0.004f, now - _lastSampleTime);
            float rawSpeed = dist / dt;
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, rawSpeed, 0.35f);

            float speedT = Mathf.InverseLerp(slowSpeedThreshold, fastSpeedThreshold, _smoothedSpeed);
            float targetRadius = Mathf.Lerp(slowBrushRadius, fastBrushRadius, speedT);
            float dryness = Mathf.InverseLerp(slowSpeedThreshold * 1.5f, fastSpeedThreshold, _smoothedSpeed);

            Vector2 dir = delta / dist;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / 0.45f));

            for (int s = 1; s <= steps; s++)
            {
                float frac = (float)s / steps;
                Vector2 samplePos = Vector2.Lerp(_lastTexPos, texPos, frac);
                float interpRadius = Mathf.Lerp(_currentRadius, targetRadius, frac * 0.35f);
                StampBrush(samplePos, interpRadius, dryness);

                if (_smoothedSpeed > fastSpeedThreshold * 0.68f && UnityEngine.Random.value < splatterChance)
                {
                    StampSplatter(samplePos, dir);
                }
            }

            _currentRadius = Mathf.Lerp(_currentRadius, targetRadius, 0.35f);
            _lastDirection = dir;
            _lastTexPos = texPos;
            _lastSampleTime = now;

            ApplyIfDirty();
        }

        /// <summary>
        /// Finishes the current stroke with a subtle 2-3px tapered dry-brush lift tail.
        /// </summary>
        public void EndStroke(Vector2 screenPosition)
        {
            if (!_isStrokeActive)
            {
                return;
            }

            ContinueStroke(screenPosition);

            if (_lastDirection.sqrMagnitude > 0.01f)
            {
                const int tailSteps = 5;
                for (int i = 1; i <= tailSteps; i++)
                {
                    float frac = (float)i / tailSteps;
                    Vector2 tailPos = _lastTexPos + _lastDirection * (tailLengthPixels * frac);
                    float tailRadius = Mathf.Lerp(_currentRadius * 0.78f, 0.45f, frac);
                    StampBrush(tailPos, tailRadius, Mathf.Lerp(0.42f, 0.94f, frac));
                }

                if (_smoothedSpeed > fastSpeedThreshold * 0.55f)
                {
                    Vector2 tipPos = _lastTexPos + _lastDirection * tailLengthPixels;
                    StampPressMicroSplatter(tipPos, 2);
                }

                ApplyIfDirty();
            }

            _isStrokeActive = false;
        }

        private void StampPressMicroSplatter(Vector2 center, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(2.4f, 4.6f);
                int px = Mathf.RoundToInt(center.x + Mathf.Cos(ang) * dist);
                int py = Mathf.RoundToInt(center.y + Mathf.Sin(ang) * dist);
                if (px >= 0 && px < _texWidth && py >= 0 && py < _texHeight)
                {
                    _pixels[py * _texWidth + px] = CoreInkColor;
                    _isDirty = true;
                    _hasInk = true;
                }
            }
        }

        /// <summary>
        /// Tints drawn ink with a brief match glow (#D4A24C gold or #E04F3E crimson) and fades out over 0.22s.
        /// </summary>
        public void PlayMatchFade(Color glowTint)
        {
            if (!_hasInk)
            {
                ClearImmediate();
                return;
            }

            EnsureInitialized();
            Color32 tint32 = glowTint;

            for (int i = 0; i < _pixels.Length; i++)
            {
                if (_pixels[i].a > 0)
                {
                    _pixels[i] = Color32.Lerp(_pixels[i], tint32, 0.78f);
                }
            }

            _isDirty = true;
            ApplyIfDirty();

            _isStrokeActive = false;
            _isFading = true;
            _fadeElapsed = 0f;
            _fadeDuration = matchFadeDuration;
            _rawImage.color = Color.white;
        }

        /// <summary>
        /// Quickly fades out an unrecognized gesture over 0.15s.
        /// </summary>
        public void PlayFailFade()
        {
            if (!_hasInk)
            {
                ClearImmediate();
                return;
            }

            _isStrokeActive = false;
            _isFading = true;
            _fadeElapsed = 0f;
            _fadeDuration = failFadeDuration;
            _rawImage.color = Color.white;
        }

        /// <summary>
        /// Immediately clears all pixels to transparent and cancels any fade animation.
        /// </summary>
        public void ClearImmediate()
        {
            EnsureInitialized();

            _isStrokeActive = false;
            _isFading = false;
            _fadeElapsed = 0f;
            _hasInk = false;

            if (_rawImage != null)
            {
                _rawImage.color = Color.white;
            }

            if (_pixels != null && _clearBuffer != null)
            {
                Array.Copy(_clearBuffer, _pixels, _pixels.Length);
                _isDirty = true;
                ApplyIfDirty();
            }
        }

        private void StampBrush(Vector2 center, float radius, float dryness)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - radius));
            int maxX = Mathf.Min(_texWidth - 1, Mathf.CeilToInt(center.x + radius));
            int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - radius));
            int maxY = Mathf.Min(_texHeight - 1, Mathf.CeilToInt(center.y + radius));

            float coreRadius = radius * Mathf.Lerp(0.74f, 0.52f, dryness);
            float coreSq = coreRadius * coreRadius;
            float outerSq = radius * radius;

            for (int y = minY; y <= maxY; y++)
            {
                float dy = (y + 0.5f) - center.y;
                int rowOffset = y * _texWidth;

                for (int x = minX; x <= maxX; x++)
                {
                    float dx = (x + 0.5f) - center.x;
                    float distSq = dx * dx + dy * dy;
                    if (distSq > outerSq)
                    {
                        continue;
                    }

                    int idx = rowOffset + x;
                    bool isCore = distSq <= coreSq;

                    if (isCore)
                    {
                        // Very high dryness occasionally lets dry-brush pigment peek through
                        if (dryness > 0.70f && HashNoise(x, y) < (dryness - 0.65f) * 0.9f)
                        {
                            if (_pixels[idx].a == 0)
                            {
                                _pixels[idx] = DryBrushColor;
                                _isDirty = true;
                                _hasInk = true;
                            }
                        }
                        else
                        {
                            _pixels[idx] = CoreInkColor;
                            _isDirty = true;
                            _hasInk = true;
                        }
                    }
                    else
                    {
                        // Outer bristle edge: organic dry-brush stipple (#3E3844), never overwrites solid core
                        float edgeNoise = HashNoise(x, y);
                        float skipThreshold = Mathf.Lerp(0.18f, 0.58f, dryness);
                        if (edgeNoise >= skipThreshold && _pixels[idx].a == 0)
                        {
                            _pixels[idx] = DryBrushColor;
                            _isDirty = true;
                            _hasInk = true;
                        }
                    }
                }
            }
        }

        private void StampSplatter(Vector2 origin, Vector2 strokeDir)
        {
            Vector2 perp = new Vector2(-strokeDir.y, strokeDir.x);
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            float offsetDist = UnityEngine.Random.Range(2.0f, 4.0f);
            float along = UnityEngine.Random.Range(-1.5f, 1.5f);

            Vector2 pos = origin + perp * (side * offsetDist) + strokeDir * along;
            int px = Mathf.RoundToInt(pos.x);
            int py = Mathf.RoundToInt(pos.y);

            if (px < 0 || px >= _texWidth || py < 0 || py >= _texHeight)
            {
                return;
            }

            int idx = py * _texWidth + px;
            if (_pixels[idx].a == 0)
            {
                _pixels[idx] = UnityEngine.Random.value < 0.65f ? DryBrushColor : CoreInkColor;
                _isDirty = true;
                _hasInk = true;
            }
        }

        private bool ScreenToTexel(Vector2 screenPosition, out Vector2 texPos)
        {
            if (_rectTransform == null)
            {
                texPos = Vector2.zero;
                return false;
            }

            if (_uiCamera == null)
            {
                ResolveUiCamera();
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rectTransform, screenPosition, _uiCamera, out Vector2 localPoint))
            {
                texPos = Vector2.zero;
                return false;
            }

            Rect rect = _rectTransform.rect;
            if (rect.width <= 0.001f || rect.height <= 0.001f)
            {
                texPos = Vector2.zero;
                return false;
            }

            float u = Mathf.Clamp01((localPoint.x - rect.xMin) / rect.width);
            float v = Mathf.Clamp01((localPoint.y - rect.yMin) / rect.height);
            texPos = new Vector2(u * (_texWidth - 1), v * (_texHeight - 1));
            return true;
        }

        private void InitializeTexture()
        {
            Canvas.ForceUpdateCanvases();
            Rect rect = _rectTransform != null ? _rectTransform.rect : new Rect(0f, 0f, 270f, 222f);
            float aspect = rect.width > 1f && rect.height > 1f
                ? rect.height / rect.width
                : (480f * 0.462f) / 270f;

            _texWidth = Mathf.Max(32, textureWidth);
            _texHeight = Mathf.Clamp(Mathf.RoundToInt(_texWidth * aspect), 48, 256);

            _texture = new Texture2D(_texWidth, _texHeight, TextureFormat.RGBA32, false)
            {
                name = "Runtime_PixelInkCanvas",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            int total = _texWidth * _texHeight;
            _pixels = new Color32[total];
            _clearBuffer = new Color32[total];
            for (int i = 0; i < total; i++)
            {
                _clearBuffer[i] = ClearPixel;
                _pixels[i] = ClearPixel;
            }

            _texture.SetPixels32(_pixels);
            _texture.Apply(false);

            if (_rawImage != null)
            {
                _rawImage.texture = _texture;
                _rawImage.color = Color.white;
            }
        }

        private void EnsureInitialized()
        {
            if (_texture == null || _pixels == null)
            {
                InitializeTexture();
            }
        }

        private void ApplyIfDirty()
        {
            if (!_isDirty || _texture == null)
            {
                return;
            }

            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
            _isDirty = false;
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

        private static float HashNoise(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            n = n ^ (n >> 16);
            return (n & 0x7fffffff) / (float)0x7fffffff;
        }
    }
}
