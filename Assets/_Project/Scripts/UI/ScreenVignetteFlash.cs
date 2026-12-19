using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Full-screen, non-blocking (raycastTarget = false) procedural pixel-art edge vignette
    /// flashing crimson on player damage, steel blue on shield block, and jade on heal.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class ScreenVignetteFlash : MonoBehaviour
    {
        private static readonly Color HurtColor = new Color(168f / 255f, 40f / 255f, 40f / 255f, 1f);   // #A82828
        private static readonly Color BlockColor = new Color(58f / 255f, 110f / 255f, 152f / 255f, 1f); // #3A6E98
        private static readonly Color HealColor = new Color(58f / 255f, 168f / 255f, 104f / 255f, 1f);  // #3AA868
        private static readonly Color GoldColor = new Color(212f / 255f, 163f / 255f, 89f / 255f, 1f);  // #D4A359

        [Header("Procedural Pixel Vignette Texture")]
        [SerializeField] private int texWidth = 54;
        [SerializeField] private int texHeight = 96;

        private RawImage _rawImage;
        private Texture2D _vignetteTexture;
        private Coroutine _flashRoutine;

        private void Awake()
        {
            _rawImage = GetComponent<RawImage>();
            _rawImage.raycastTarget = false;
            BuildProceduralVignetteTexture();
            ClearImmediate();
        }

        private void OnDisable()
        {
            ClearImmediate();
        }

        private void OnDestroy()
        {
            if (_vignetteTexture != null)
            {
                Destroy(_vignetteTexture);
                _vignetteTexture = null;
            }
        }

        public void FlashPlayerHurt()
        {
            PlayFlash(HurtColor, 0.55f, 0.28f);
        }

        public void FlashShieldBlock()
        {
            PlayFlash(BlockColor, 0.30f, 0.20f);
        }

        public void FlashHeal()
        {
            PlayFlash(HealColor, 0.25f, 0.24f);
        }

        public void FlashPerfectGold()
        {
            PlayFlash(GoldColor, 0.28f, 0.22f);
        }

        public void ClearImmediate()
        {
            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
                _flashRoutine = null;
            }

            if (_rawImage != null)
            {
                _rawImage.color = new Color(1f, 1f, 1f, 0f);
                _rawImage.enabled = false;
            }
        }

        private void PlayFlash(Color tint, float startAlpha, float duration)
        {
            if (!gameObject.activeInHierarchy || _rawImage == null)
            {
                return;
            }

            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
            }

            _rawImage.enabled = true;
            _flashRoutine = StartCoroutine(FlashRoutine(tint, startAlpha, duration));
        }

        private IEnumerator FlashRoutine(Color tint, float startAlpha, float duration)
        {
            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, duration);

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float alpha = Mathf.Lerp(startAlpha, 0f, t * t);
                _rawImage.color = new Color(tint.r, tint.g, tint.b, alpha);
                yield return null;
            }

            _rawImage.color = new Color(tint.r, tint.g, tint.b, 0f);
            _rawImage.enabled = false;
            _flashRoutine = null;
        }

        private void BuildProceduralVignetteTexture()
        {
            int w = Mathf.Max(16, texWidth);
            int h = Mathf.Max(16, texHeight);

            _vignetteTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Runtime_PixelVignette",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = ((y + 0.5f) / h) * 2f - 1f; // -1..+1
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w) * 2f - 1f; // -1..+1
                    float edgeDist = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                    float radial = Mathf.Sqrt(nx * nx + ny * ny) * 0.78f;
                    float factor = Mathf.Max(edgeDist, radial);

                    // Clear center (factor < 0.62), stepped pixel-art ramp toward outer screen edges
                    float rawAlpha = Mathf.InverseLerp(0.62f, 1.02f, factor);
                    float steppedAlpha = Mathf.Floor(rawAlpha * 5f) / 5f;
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(steppedAlpha * 255f), 0, 255);
                    pixels[y * w + x] = new Color32(255, 255, 255, a);
                }
            }

            _vignetteTexture.SetPixels32(pixels);
            _vignetteTexture.Apply(false, true);

            if (_rawImage != null)
            {
                _rawImage.texture = _vignetteTexture;
            }
        }
    }
}
