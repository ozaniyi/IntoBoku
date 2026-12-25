using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Remaps a RectTransform's authored anchors cleanly inside Screen.safeArea
    /// (notch / punch-hole / gesture bar safe) and only updates when safeArea or resolution changes.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        [SerializeField] private bool applyTop = true;
        [SerializeField] private bool applyBottom = true;
        [SerializeField] private bool applyHorizontal = true;

        private RectTransform _rectTransform;
        private Vector2 _initialAnchorMin;
        private Vector2 _initialAnchorMax;
        private bool _capturedInitial;

        private Rect _lastSafeArea = Rect.zero;
        private int _lastWidth = -1;
        private int _lastHeight = -1;

        private void Awake()
        {
            CaptureInitialAnchors();
            ApplyIfChanged(force: true);
        }

        private void OnEnable()
        {
            CaptureInitialAnchors();
            ApplyIfChanged(force: true);
        }

        private void Update()
        {
            ApplyIfChanged(force: false);
        }

        /// <summary>
        /// Updates the authored base anchors (e.g., when Dojo shifts HUD bars below DojoTopBar)
        /// and immediately re-applies Screen.safeArea mapping so OnEnable never snaps them back.
        /// </summary>
        public void OverrideInitialAnchors(Vector2 anchorMin, Vector2 anchorMax)
        {
            CaptureInitialAnchors();
            _initialAnchorMin = anchorMin;
            _initialAnchorMax = anchorMax;
            ApplyIfChanged(force: true);
        }

        private void CaptureInitialAnchors()
        {
            if (_capturedInitial)
            {
                return;
            }

            _rectTransform = GetComponent<RectTransform>();
            _initialAnchorMin = _rectTransform.anchorMin;
            _initialAnchorMax = _rectTransform.anchorMax;
            _capturedInitial = true;
        }

        private void ApplyIfChanged(bool force)
        {
            if (_rectTransform == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safe = Screen.safeArea;
            if (!force &&
                safe == _lastSafeArea &&
                Screen.width == _lastWidth &&
                Screen.height == _lastHeight)
            {
                return;
            }

            _lastSafeArea = safe;
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;

            float safeMinX = applyHorizontal ? Mathf.Clamp01(safe.x / Screen.width) : 0f;
            float safeMaxX = applyHorizontal ? Mathf.Clamp01((safe.x + safe.width) / Screen.width) : 1f;
            float safeMinY = applyBottom ? Mathf.Clamp01(safe.y / Screen.height) : 0f;
            float safeMaxY = applyTop ? Mathf.Clamp01((safe.y + safe.height) / Screen.height) : 1f;

            _rectTransform.anchorMin = new Vector2(
                Mathf.Lerp(safeMinX, safeMaxX, _initialAnchorMin.x),
                Mathf.Lerp(safeMinY, safeMaxY, _initialAnchorMin.y));

            _rectTransform.anchorMax = new Vector2(
                Mathf.Lerp(safeMinX, safeMaxX, _initialAnchorMax.x),
                Mathf.Lerp(safeMinY, safeMaxY, _initialAnchorMax.y));
        }
    }
}
