using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Lightweight, Android-friendly procedural 2D Sumi-e VFX pool (PPU 16, Point filter, zero custom shaders).
    /// Renders diagonal brush slashes, ink/crimson droplets, shield impact rings/shards,
    /// and enemy ink-dissolve bursts in World Space using Time.unscaledDeltaTime.
    /// </summary>
    public class CombatVfxController : MonoBehaviour
    {
        private static readonly Color DeepInk = new Color(0.094f, 0.078f, 0.110f, 1f);     // #18141C
        private static readonly Color Crimson = new Color(0.702f, 0.149f, 0.118f, 1f);     // #B3261E
        private static readonly Color Gold = new Color(0.831f, 0.639f, 0.349f, 1f);        // #D4A359
        private static readonly Color Parchment = new Color(0.937f, 0.902f, 0.835f, 1f);   // #EFE6D5
        private static readonly Color SteelLight = new Color(0.82f, 0.85f, 0.89f, 1f);

        private enum VfxKind
        {
            Slash,
            Droplet,
            Ring,
            Shard
        }

        private class VfxParticle
        {
            public GameObject Go;
            public Transform Tr;
            public SpriteRenderer Sr;
            public VfxKind Kind;
            public bool Active;
            public float Elapsed;
            public float Duration;
            public Vector3 Velocity;
            public float Gravity;
            public float AngularVelocity;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public Color BaseColor;
        }

        [Header("Sorting")]
        [SerializeField] private int vfxSortingOrder = 55;
        [SerializeField] private int initialPoolSize = 48;

        private readonly List<VfxParticle> _pool = new List<VfxParticle>();
        private Sprite _slashSprite;
        private Sprite _dropletSprite;
        private Sprite _ringSprite;
        private Sprite _shardSprite;
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>();
        private bool _initialized;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedTextures.Count; i++)
            {
                if (_ownedTextures[i] != null)
                {
                    Destroy(_ownedTextures[i]);
                }
            }
            _ownedTextures.Clear();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                VfxParticle p = _pool[i];
                if (!p.Active)
                {
                    continue;
                }

                p.Elapsed += dt;
                float t = Mathf.Clamp01(p.Elapsed / p.Duration);

                if (p.Elapsed >= p.Duration)
                {
                    p.Active = false;
                    p.Go.SetActive(false);
                    continue;
                }

                // Motion + gravity
                p.Velocity.y -= p.Gravity * dt;
                p.Tr.position += p.Velocity * dt;

                if (Mathf.Abs(p.AngularVelocity) > 0.01f)
                {
                    p.Tr.Rotate(0f, 0f, p.AngularVelocity * dt);
                }

                // Ease-out scale interpolation
                float easeOut = 1f - (1f - t) * (1f - t);
                p.Tr.localScale = Vector3.LerpUnclamped(p.StartScale, p.EndScale, easeOut);

                // Alpha fade
                float fadeStart = p.Kind == VfxKind.Slash ? 0.30f : 0.45f;
                float alpha = t < fadeStart
                    ? 1f
                    : Mathf.Lerp(1f, 0f, (t - fadeStart) / (1f - fadeStart));
                Color c = p.BaseColor;
                c.a = alpha;
                p.Sr.color = c;
            }
        }

        /// <summary>
        /// Spawns a diagonal Sumi-e brush slash across the enemy plus 6-10 ink/crimson droplets.
        /// Crit / Perfect hits produce a wider gold-accented slash and extra droplets.
        /// </summary>
        public void PlayHitSlash(Vector3 worldPos, bool isCritOrPerfect)
        {
            EnsureInitialized();

            float angle = Random.value < 0.5f ? Random.Range(-42f, -20f) : Random.Range(20f, 42f);
            Vector3 center = worldPos + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.20f, 0.25f), 0f);

            // Primary ink/crimson brush slash
            SpawnParticle(
                VfxKind.Slash,
                _slashSprite,
                center,
                angle,
                Vector3.zero,
                0f,
                0f,
                isCritOrPerfect ? new Vector3(0.55f, 0.90f, 1f) : new Vector3(0.45f, 0.70f, 1f),
                isCritOrPerfect ? new Vector3(2.35f, 1.35f, 1f) : new Vector3(1.75f, 0.95f, 1f),
                isCritOrPerfect ? Crimson : DeepInk,
                isCritOrPerfect ? 0.21f : 0.17f,
                vfxSortingOrder + 2);

            // Gold accent core slash on crit/perfect
            if (isCritOrPerfect)
            {
                SpawnParticle(
                    VfxKind.Slash,
                    _slashSprite,
                    center,
                    angle,
                    Vector3.zero,
                    0f,
                    0f,
                    new Vector3(0.50f, 0.55f, 1f),
                    new Vector3(2.55f, 0.72f, 1f),
                    Gold,
                    0.19f,
                    vfxSortingOrder + 3);
            }

            // Ink / crimson / gold droplets
            int dropCount = isCritOrPerfect ? 10 : 7;
            for (int i = 0; i < dropCount; i++)
            {
                float rad = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(2.4f, isCritOrPerfect ? 6.8f : 5.2f);
                Vector3 vel = new Vector3(Mathf.Cos(rad) * speed, Mathf.Sin(rad) * speed + 1.1f, 0f);
                float sz = Random.Range(0.75f, isCritOrPerfect ? 1.55f : 1.25f);

                Color col;
                if (isCritOrPerfect && i % 3 == 0) col = Gold;
                else if (i % 2 == 0) col = DeepInk;
                else col = Crimson;

                SpawnParticle(
                    VfxKind.Droplet,
                    _dropletSprite,
                    center + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.25f, 0.25f), 0f),
                    Random.Range(0f, 360f),
                    vel,
                    9.5f,
                    Random.Range(-220f, 220f),
                    new Vector3(sz, sz, 1f),
                    new Vector3(sz * 0.35f, sz * 0.35f, 1f),
                    col,
                    Random.Range(0.24f, 0.38f),
                    vfxSortingOrder + 1);
            }
        }

        /// <summary>
        /// Spawns a metallic gold-steel ring on shield absorb, or a bold shatter burst when shield breaks to 0.
        /// </summary>
        public void PlayShieldImpact(Vector3 worldPos, bool shieldBroken)
        {
            EnsureInitialized();

            // Outer ring
            SpawnParticle(
                VfxKind.Ring,
                _ringSprite,
                worldPos,
                Random.Range(0f, 360f),
                Vector3.zero,
                0f,
                shieldBroken ? 90f : 40f,
                new Vector3(0.55f, 0.55f, 1f),
                shieldBroken ? new Vector3(2.45f, 2.45f, 1f) : new Vector3(1.65f, 1.65f, 1f),
                shieldBroken ? Gold : SteelLight,
                shieldBroken ? 0.24f : 0.18f,
                vfxSortingOrder + 2);

            if (shieldBroken)
            {
                // Inner crimson-parchment break ring
                SpawnParticle(
                    VfxKind.Ring,
                    _ringSprite,
                    worldPos,
                    0f,
                    Vector3.zero,
                    0f,
                    -110f,
                    new Vector3(0.35f, 0.35f, 1f),
                    new Vector3(1.95f, 1.95f, 1f),
                    Parchment,
                    0.20f,
                    vfxSortingOrder + 3);
            }

            int shardCount = shieldBroken ? 12 : 6;
            for (int i = 0; i < shardCount; i++)
            {
                float rad = (Mathf.PI * 2f * i / shardCount) + Random.Range(-0.22f, 0.22f);
                float speed = Random.Range(shieldBroken ? 3.8f : 2.2f, shieldBroken ? 7.4f : 4.2f);
                Vector3 vel = new Vector3(Mathf.Cos(rad) * speed, Mathf.Sin(rad) * speed + 1.0f, 0f);
                float sz = Random.Range(0.85f, shieldBroken ? 1.55f : 1.10f);
                Color col = (i % 3 == 0) ? Gold : (i % 3 == 1 ? SteelLight : DeepInk);

                SpawnParticle(
                    VfxKind.Shard,
                    shieldBroken ? _shardSprite : _dropletSprite,
                    worldPos,
                    Random.Range(0f, 360f),
                    vel,
                    11.0f,
                    Random.Range(-420f, 420f),
                    new Vector3(sz, sz, 1f),
                    new Vector3(sz * 0.4f, sz * 0.4f, 1f),
                    col,
                    Random.Range(0.24f, shieldBroken ? 0.40f : 0.28f),
                    vfxSortingOrder + 2);
            }
        }

        /// <summary>
        /// Spawns a dramatic ink & crimson eclipse shockwave around the Boss when entering Phase II.
        /// </summary>
        public void PlayBossPhaseTransition(Vector3 worldPos)
        {
            EnsureInitialized();

            // Outer deep-ink eclipse ring
            SpawnParticle(
                VfxKind.Ring,
                _ringSprite,
                worldPos,
                0f,
                Vector3.zero,
                0f,
                -55f,
                new Vector3(0.55f, 0.55f, 1f),
                new Vector3(3.15f, 3.15f, 1f),
                DeepInk,
                0.36f,
                vfxSortingOrder + 1);

            // Inner crimson-gold surge ring
            SpawnParticle(
                VfxKind.Ring,
                _ringSprite,
                worldPos,
                45f,
                Vector3.zero,
                0f,
                85f,
                new Vector3(0.35f, 0.35f, 1f),
                new Vector3(2.45f, 2.45f, 1f),
                Crimson,
                0.30f,
                vfxSortingOrder + 2);

            const int count = 22;
            for (int i = 0; i < count; i++)
            {
                float rad = (Mathf.PI * 2f * i / count) + Random.Range(-0.15f, 0.15f);
                float speed = Random.Range(2.6f, 6.8f);
                Vector3 vel = new Vector3(Mathf.Cos(rad) * speed, Mathf.Sin(rad) * speed + 0.8f, 0f);
                float sz = Random.Range(0.95f, 1.75f);
                Color col = (i % 3 == 0) ? Crimson : (i % 5 == 0 ? Gold : DeepInk);

                SpawnParticle(
                    VfxKind.Droplet,
                    i % 2 == 0 ? _shardSprite : _dropletSprite,
                    worldPos,
                    Random.Range(0f, 360f),
                    vel,
                    4.2f,
                    Random.Range(-300f, 300f),
                    new Vector3(sz, sz, 1f),
                    new Vector3(sz * 0.25f, sz * 0.25f, 1f),
                    col,
                    Random.Range(0.30f, 0.46f),
                    vfxSortingOrder + 3);
            }
        }

        /// <summary>
        /// Spawns a dramatic Sumi-e ink dispersion burst (#18141C + #B3261E) when an enemy is defeated.
        /// </summary>
        public void PlayEnemyDeathDissolve(Vector3 worldPos)
        {
            EnsureInitialized();

            // Expanding ink shock ring
            SpawnParticle(
                VfxKind.Ring,
                _ringSprite,
                worldPos,
                0f,
                Vector3.zero,
                0f,
                35f,
                new Vector3(0.75f, 0.75f, 1f),
                new Vector3(2.80f, 2.80f, 1f),
                DeepInk,
                0.28f,
                vfxSortingOrder + 1);

            const int count = 20;
            for (int i = 0; i < count; i++)
            {
                float rad = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(1.8f, 6.4f);
                Vector3 offset = new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(-0.9f, 0.9f), 0f);
                Vector3 vel = new Vector3(Mathf.Cos(rad) * speed, Mathf.Sin(rad) * speed + 1.6f, 0f);
                float sz = Random.Range(0.9f, 1.85f);

                Color col = (i % 4 == 0) ? Crimson : (i % 9 == 0 ? Gold : DeepInk);

                SpawnParticle(
                    VfxKind.Droplet,
                    i % 3 == 0 ? _shardSprite : _dropletSprite,
                    worldPos + offset,
                    Random.Range(0f, 360f),
                    vel,
                    6.8f,
                    Random.Range(-260f, 260f),
                    new Vector3(sz, sz, 1f),
                    new Vector3(sz * 0.20f, sz * 0.20f, 1f),
                    col,
                    Random.Range(0.26f, 0.42f),
                    vfxSortingOrder + 2);
            }
        }

        public void ClearAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                _pool[i].Active = false;
                if (_pool[i].Go != null)
                {
                    _pool[i].Go.SetActive(false);
                }
            }
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _slashSprite = CreateBrushSlashSprite();
            _dropletSprite = CreateDropletSprite();
            _ringSprite = CreateRingSprite();
            _shardSprite = CreateShardSprite();

            for (int i = 0; i < initialPoolSize; i++)
            {
                _pool.Add(CreatePoolEntry(i));
            }

            _initialized = true;
        }

        private void SpawnParticle(
            VfxKind kind,
            Sprite sprite,
            Vector3 worldPos,
            float rotationDeg,
            Vector3 velocity,
            float gravity,
            float angularVelocity,
            Vector3 startScale,
            Vector3 endScale,
            Color color,
            float duration,
            int sortingOrder)
        {
            VfxParticle p = Acquire();
            p.Kind = kind;
            p.Active = true;
            p.Elapsed = 0f;
            p.Duration = Mathf.Max(0.05f, duration);
            p.Velocity = velocity;
            p.Gravity = gravity;
            p.AngularVelocity = angularVelocity;
            p.StartScale = startScale;
            p.EndScale = endScale;
            p.BaseColor = color;

            p.Tr.position = new Vector3(worldPos.x, worldPos.y, 0f);
            p.Tr.rotation = Quaternion.Euler(0f, 0f, rotationDeg);
            p.Tr.localScale = startScale;

            p.Sr.sprite = sprite;
            p.Sr.color = color;
            p.Sr.sortingOrder = sortingOrder;
            p.Go.SetActive(true);
        }

        private VfxParticle Acquire()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].Active)
                {
                    return _pool[i];
                }
            }

            VfxParticle created = CreatePoolEntry(_pool.Count);
            _pool.Add(created);
            return created;
        }

        private VfxParticle CreatePoolEntry(int index)
        {
            GameObject go = new GameObject($"SumiVfx_{index}", typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            sr.sortingOrder = vfxSortingOrder;
            go.SetActive(false);

            return new VfxParticle
            {
                Go = go,
                Tr = go.transform,
                Sr = sr,
                Active = false
            };
        }

        private Sprite CreateBrushSlashSprite()
        {
            const int w = 48;
            const int h = 16;
            Texture2D tex = CreateBlankTexture(w, h);
            Color32[] pixels = new Color32[w * h];

            for (int x = 0; x < w; x++)
            {
                float nx = (x / (float)(w - 1)) * 2f - 1f; // -1..1
                float thickness = Mathf.Clamp01(1f - nx * nx) * 5.2f;
                int halfH = Mathf.RoundToInt(thickness);
                int cy = h / 2 + Mathf.RoundToInt(Mathf.Sin(nx * 1.4f) * 1.5f);

                for (int y = 0; y < h; y++)
                {
                    int dy = Mathf.Abs(y - cy);
                    if (dy <= halfH)
                    {
                        // Subtle dry-brush speckle on outer pixel edge
                        bool isEdge = dy == halfH && ((x * 7 + y * 13) % 3 == 0);
                        if (!isEdge)
                        {
                            byte alpha = dy == halfH ? (byte)195 : (byte)255;
                            pixels[y * w + x] = new Color32(255, 255, 255, alpha);
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
        }

        private Sprite CreateDropletSprite()
        {
            const int size = 6;
            Texture2D tex = CreateBlankTexture(size, size);
            Color32[] pixels = new Color32[size * size];
            Color32 white = new Color32(255, 255, 255, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - 2.5f;
                    float dy = y - 2.5f;
                    if (dx * dx + dy * dy <= 6.2f)
                    {
                        pixels[y * size + x] = white;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
        }

        private Sprite CreateRingSprite()
        {
            const int size = 32;
            Texture2D tex = CreateBlankTexture(size, size);
            Color32[] pixels = new Color32[size * size];
            Color32 white = new Color32(255, 255, 255, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - 15.5f;
                    float dy = y - 15.5f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= 11.2f && dist <= 14.2f)
                    {
                        pixels[y * size + x] = white;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
        }

        private Sprite CreateShardSprite()
        {
            const int size = 8;
            Texture2D tex = CreateBlankTexture(size, size);
            Color32[] pixels = new Color32[size * size];
            Color32 white = new Color32(255, 255, 255, 255);

            for (int y = 0; y < size; y++)
            {
                int halfW = y < 4 ? (y + 1) : (7 - y);
                for (int x = 3 - halfW; x <= 4 + halfW; x++)
                {
                    if (x >= 0 && x < size)
                    {
                        pixels[y * size + x] = white;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
        }

        private Texture2D CreateBlankTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            _ownedTextures.Add(tex);
            return tex;
        }
    }
}
