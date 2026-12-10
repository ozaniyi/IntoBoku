using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Combat
{
    /// <summary>
    /// Renders crisp, pixel-art-compatible calligraphy strokes using pooled LineRenderers.
    /// Keeps previous strokes visible across multi-stroke gestures until ClearAll() is called.
    /// </summary>
    public class InkTrail : MonoBehaviour
    {
        [Header("Visual Settings")]
        [SerializeField] private Color inkColor = new Color(0.102f, 0.102f, 0.102f, 1f); // #1A1A1A
        [SerializeField, Min(0.0625f)] private float lineWidth = 0.3125f; // 5 px at PPU 16 (270x480)
        [SerializeField] private int sortingOrder = 10;
        [SerializeField] private string sortingLayerName = "Default";
        [SerializeField] private Material inkMaterial;

        private readonly List<LineRenderer> _pool = new List<LineRenderer>();
        private readonly List<Vector3> _activeStrokePoints = new List<Vector3>();

        private int _activeStrokeCount;
        private LineRenderer _currentLine;
        private Material _runtimeMaterial;
        private Texture2D _runtimePixelTexture;

        private void Awake()
        {
            EnsureMaterial();
        }

        private void OnDestroy()
        {
            if (_runtimeMaterial != null)
            {
                Destroy(_runtimeMaterial);
            }

            if (_runtimePixelTexture != null)
            {
                Destroy(_runtimePixelTexture);
            }
        }

        /// <summary>
        /// Starts a new visible stroke while keeping any previous strokes on screen.
        /// </summary>
        public void BeginStroke(Vector3 startWorldPosition)
        {
            EnsureMaterial();

            _currentLine = AcquireStrokeLine();
            _currentLine.gameObject.SetActive(true);

            _activeStrokePoints.Clear();
            _activeStrokePoints.Add(startWorldPosition);
            _activeStrokePoints.Add(startWorldPosition);

            _currentLine.positionCount = _activeStrokePoints.Count;
            _currentLine.SetPosition(0, startWorldPosition);
            _currentLine.SetPosition(1, startWorldPosition);
        }

        /// <summary>
        /// Appends a world-space point to the active stroke.
        /// </summary>
        public void AddPoint(Vector3 worldPosition)
        {
            if (_currentLine == null)
            {
                BeginStroke(worldPosition);
                return;
            }

            // Replace the initial duplicate endpoint on the first actual movement.
            if (_activeStrokePoints.Count == 2 && _activeStrokePoints[0] == _activeStrokePoints[1])
            {
                _activeStrokePoints[1] = worldPosition;
                _currentLine.SetPosition(1, worldPosition);
                return;
            }

            _activeStrokePoints.Add(worldPosition);
            _currentLine.positionCount = _activeStrokePoints.Count;
            _currentLine.SetPosition(_activeStrokePoints.Count - 1, worldPosition);
        }

        /// <summary>
        /// Ends the current stroke while leaving its ink trail visible.
        /// </summary>
        public void EndStroke()
        {
            _currentLine = null;
            _activeStrokePoints.Clear();
        }

        /// <summary>
        /// Clears all visible strokes from the canvas.
        /// </summary>
        public void ClearAll()
        {
            for (int i = 0; i < _activeStrokeCount; i++)
            {
                LineRenderer line = _pool[i];
                if (line != null)
                {
                    line.positionCount = 0;
                    line.gameObject.SetActive(false);
                }
            }

            _activeStrokeCount = 0;
            _currentLine = null;
            _activeStrokePoints.Clear();
        }

        private LineRenderer AcquireStrokeLine()
        {
            LineRenderer line;
            if (_activeStrokeCount < _pool.Count && _pool[_activeStrokeCount] != null)
            {
                line = _pool[_activeStrokeCount];
            }
            else
            {
                GameObject strokeObject = new GameObject($"InkStroke_{_activeStrokeCount}");
                strokeObject.transform.SetParent(transform, false);
                line = strokeObject.AddComponent<LineRenderer>();

                if (_activeStrokeCount < _pool.Count)
                {
                    _pool[_activeStrokeCount] = line;
                }
                else
                {
                    _pool.Add(line);
                }
            }

            ConfigureLineRenderer(line);
            _activeStrokeCount++;
            return line;
        }

        private void ConfigureLineRenderer(LineRenderer line)
        {
            line.useWorldSpace = true;
            line.loop = false;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Stretch;
            line.startWidth = lineWidth;
            line.endWidth = lineWidth;
            line.startColor = inkColor;
            line.endColor = inkColor;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingLayerName = sortingLayerName;
            line.sortingOrder = sortingOrder;
            line.sharedMaterial = inkMaterial != null ? inkMaterial : _runtimeMaterial;
        }

        private void EnsureMaterial()
        {
            if (inkMaterial != null || _runtimeMaterial != null)
            {
                return;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            _runtimePixelTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            _runtimePixelTexture.SetPixel(0, 0, Color.white);
            _runtimePixelTexture.Apply(false, true);

            _runtimeMaterial = new Material(shader)
            {
                name = "Runtime_InkTrail",
                mainTexture = _runtimePixelTexture
            };
        }
    }
}
