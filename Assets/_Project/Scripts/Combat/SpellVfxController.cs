using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Combat
{
    /// <summary>
    /// Plays 4-frame 48x48 Sumi-e pixel art spell VFX sequences using a 6-slot UI.Image pool
    /// anchored to Enemy, PlayerShield, or PlayerHp without interrupting rapid back-to-back casts.
    /// </summary>
    public class SpellVfxController : MonoBehaviour
    {
        private class VfxSlot
        {
            public Image Image;
            public RectTransform Rect;
            public Coroutine Routine;
            public bool InUse;
        }

        [Header("Layer & Anchors")]
        [SerializeField] private RectTransform vfxLayer;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private EnemyCombatUnit enemy;
        [SerializeField] private RectTransform playerShieldRect;
        [SerializeField] private RectTransform playerHpRect;

        [Header("Pool & Sizing (1080x1920 Canvas)")]
        [SerializeField, Min(2)] private int poolSize = 6;
        [SerializeField] private float enemyNormalSize = 336f;   // 7x pixel scale for 48x48
        [SerializeField] private float enemyExecuteSize = 432f;  // 9x pixel scale for 大 (Execute)
        [SerializeField] private float hudAnchorSize = 240f;     // 5x pixel scale for Shield/HP HUD
        [SerializeField] private float defaultFrameDuration = 0.065f;
        [SerializeField] private float executeFrameDuration = 0.080f;

        private readonly List<VfxSlot> _pool = new List<VfxSlot>();
        private int _roundRobinIndex;

        private void Awake()
        {
            if (vfxLayer == null) vfxLayer = transform as RectTransform;
            if (targetCamera == null) targetCamera = Camera.main;
            if (enemy == null) enemy = FindFirstObjectByType<EnemyCombatUnit>(FindObjectsInactive.Include);

            EnsurePool();
        }

        private void OnDisable()
        {
            ClearAll();
        }

        public void PlaySpellVfx(SpellData spell)
        {
            PlaySpellVfxInternal(spell, forceArenaCenter: false);
        }

        /// <summary>
        /// Plays any spell's VFX centered in the upper arena (used by Dojo Practice mode).
        /// </summary>
        public void PlaySpellVfxAtArenaCenter(SpellData spell)
        {
            PlaySpellVfxInternal(spell, forceArenaCenter: true);
        }

        private void PlaySpellVfxInternal(SpellData spell, bool forceArenaCenter)
        {
            if (spell == null || spell.vfxFrames == null || spell.vfxFrames.Length == 0)
            {
                return;
            }

            if (!gameObject.activeInHierarchy || vfxLayer == null)
            {
                return;
            }

            EnsurePool();
            VfxSlot slot = AcquireSlot();
            if (slot == null)
            {
                return;
            }

            bool isExecute = spell.spellType == SpellType.Execute;
            SpellVfxAnchor effectiveAnchor = forceArenaCenter ? SpellVfxAnchor.Enemy : spell.vfxAnchor;
            float size = ResolveSize(effectiveAnchor, isExecute);
            float frameDuration = isExecute ? executeFrameDuration : defaultFrameDuration;
            Vector2 anchoredPos = ResolveAnchorPosition(effectiveAnchor);

            slot.Rect.anchoredPosition = anchoredPos;
            slot.Rect.sizeDelta = new Vector2(size, size);
            slot.Image.color = Color.white;
            slot.Image.gameObject.SetActive(true);
            slot.InUse = true;

            slot.Routine = StartCoroutine(PlaySequenceRoutine(slot, spell.vfxFrames, frameDuration));
        }

        public void ClearAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                VfxSlot slot = _pool[i];
                if (slot.Routine != null)
                {
                    StopCoroutine(slot.Routine);
                    slot.Routine = null;
                }

                slot.InUse = false;
                if (slot.Image != null)
                {
                    slot.Image.gameObject.SetActive(false);
                }
            }
        }

        private IEnumerator PlaySequenceRoutine(VfxSlot slot, Sprite[] frames, float frameDuration)
        {
            int count = frames.Length;
            for (int i = 0; i < count; i++)
            {
                Sprite frame = frames[i];
                if (frame != null)
                {
                    slot.Image.sprite = frame;
                }

                bool isLastFrame = (i == count - 1);
                if (!isLastFrame)
                {
                    slot.Image.color = Color.white;
                    yield return new WaitForSecondsRealtime(frameDuration);
                }
                else
                {
                    // First half of final frame at full opacity
                    float half = frameDuration * 0.5f;
                    slot.Image.color = Color.white;
                    yield return new WaitForSecondsRealtime(half);

                    // Second half fades smoothly 1 -> 0
                    float elapsed = 0f;
                    while (elapsed < half)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float a = Mathf.Lerp(1f, 0f, Mathf.Clamp01(elapsed / Mathf.Max(0.001f, half)));
                        slot.Image.color = new Color(1f, 1f, 1f, a);
                        yield return null;
                    }
                }
            }

            slot.Image.color = Color.white;
            slot.Image.gameObject.SetActive(false);
            slot.InUse = false;
            slot.Routine = null;
        }

        private float ResolveSize(SpellVfxAnchor anchor, bool isExecute)
        {
            if (anchor == SpellVfxAnchor.PlayerShield || anchor == SpellVfxAnchor.PlayerHp)
            {
                return hudAnchorSize;
            }

            return isExecute ? enemyExecuteSize : enemyNormalSize;
        }

        private Vector2 ResolveAnchorPosition(SpellVfxAnchor anchor)
        {
            Rect layerRect = vfxLayer.rect;
            float w = layerRect.width > 10f ? layerRect.width : 1080f;
            float h = layerRect.height > 10f ? layerRect.height : 1920f;

            switch (anchor)
            {
                case SpellVfxAnchor.PlayerShield:
                    if (playerShieldRect != null)
                    {
                        return TransformRectCenterToLayer(playerShieldRect);
                    }

                    return new Vector2((0.61f - 0.5f) * w, (0.963f - 0.5f) * h);

                case SpellVfxAnchor.PlayerHp:
                    if (playerHpRect != null)
                    {
                        return TransformRectCenterToLayer(playerHpRect);
                    }

                    return new Vector2((0.255f - 0.5f) * w, (0.963f - 0.5f) * h);

                case SpellVfxAnchor.Enemy:
                default:
                    if (enemy != null && targetCamera != null)
                    {
                        Vector3 vp = targetCamera.WorldToViewportPoint(enemy.transform.position);
                        return new Vector2((vp.x - 0.5f) * w, (vp.y - 0.5f) * h);
                    }

                    return new Vector2(0f, (0.741f - 0.5f) * h);
            }
        }

        private Vector2 TransformRectCenterToLayer(RectTransform targetRect)
        {
            Vector3 worldCenter = targetRect.TransformPoint(targetRect.rect.center);
            Vector3 localPos = vfxLayer.InverseTransformPoint(worldCenter);
            return new Vector2(localPos.x, localPos.y);
        }

        private VfxSlot AcquireSlot()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].InUse)
                {
                    return _pool[i];
                }
            }

            if (_pool.Count == 0)
            {
                return null;
            }

            // Recycle oldest slot if all 6 are simultaneously active
            VfxSlot recycled = _pool[_roundRobinIndex % _pool.Count];
            _roundRobinIndex = (_roundRobinIndex + 1) % _pool.Count;

            if (recycled.Routine != null)
            {
                StopCoroutine(recycled.Routine);
                recycled.Routine = null;
            }

            return recycled;
        }

        private void EnsurePool()
        {
            if (_pool.Count >= poolSize || vfxLayer == null)
            {
                return;
            }

            while (_pool.Count < poolSize)
            {
                int idx = _pool.Count;
                GameObject go = new GameObject($"SpellVfxSlot_{idx}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(vfxLayer, false);

                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(enemyNormalSize, enemyNormalSize);

                Image img = go.GetComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = Color.white;

                go.SetActive(false);

                _pool.Add(new VfxSlot
                {
                    Image = img,
                    Rect = rt,
                    Routine = null,
                    InUse = false
                });
            }
        }
    }
}
