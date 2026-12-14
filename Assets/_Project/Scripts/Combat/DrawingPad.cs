using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Recognition;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Combat
{
    /// <summary>
    /// Captures mouse and touch strokes inside a bounded drawing area, supports multi-stroke symbols,
    /// renders ink trails, and evaluates gestures via the pure C# $P Point-Cloud Recognizer.
    /// </summary>
    public class DrawingPad : MonoBehaviour
    {
        [Header("Input (New Input System)")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string actionMapName = "Drawing";
        [SerializeField] private string pressActionName = "Press";
        [SerializeField] private string positionActionName = "Position";

        [Header("Scene References")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private RectTransform drawingArea;
        [SerializeField] private InkTrail inkTrail;

        [Header("Recognition Settings")]
        [SerializeField, Min(0.05f)] private float multiStrokeTimeout = 0.40f;
        [SerializeField, Range(0f, 1f)] private float matchThreshold = PointCloudRecognizer.DefaultMatchThreshold;
        [SerializeField, Range(0f, 0.5f)] private float strokeMismatchPenalty = PointCloudRecognizer.DefaultStrokeMismatchPenalty;
        [SerializeField, Min(0.01f)] private float minPointDistance = 0.125f; // 2 px at PPU 16
        [SerializeField, Min(0f)] private float minGestureLength = 0.5f;      // 8 px at PPU 16
        [SerializeField] private float inkPlaneZ = 0f;

        [Header("Active Spells")]
        public List<SpellData> activeSpells = new List<SpellData>();

        public event Action<SpellData, RecognitionResult> OnSpellRecognized;
        public event Action<RecognitionResult> OnSpellFailed;

        private readonly List<Point2D> _recordedPoints = new List<Point2D>();
        private readonly List<GestureTemplate> _compiledTemplates = new List<GestureTemplate>();
        private readonly Dictionary<string, SpellData> _spellsByTemplateName = new Dictionary<string, SpellData>();

        private PointCloudRecognizer _recognizer;
        private InputAction _pressAction;
        private InputAction _positionAction;
        private InputActionMap _activeActionMap;
        private bool _ownsFallbackActions;

        private bool _isDrawing;
        private bool _isWaitingForNextStroke;
        private float _multiStrokeTimer;
        private float _accumulatedLength;
        private int _currentStrokeId = -1;
        private Vector3 _lastWorldPoint;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            if (inkTrail == null)
            {
                inkTrail = GetComponentInChildren<InkTrail>();
                if (inkTrail == null)
                {
                    GameObject trailObject = new GameObject("InkTrail");
                    trailObject.transform.SetParent(transform, false);
                    inkTrail = trailObject.AddComponent<InkTrail>();
                }
            }

            SetupInputActions();
            RebuildTemplates();
        }

        private void OnEnable()
        {
            if (_activeActionMap != null)
            {
                _activeActionMap.Enable();
            }
            else
            {
                _pressAction?.Enable();
                _positionAction?.Enable();
            }
        }

        private void OnDisable()
        {
            if (_activeActionMap != null)
            {
                _activeActionMap.Disable();
            }
            else
            {
                _pressAction?.Disable();
                _positionAction?.Disable();
            }

            CancelCurrentGesture();
        }

        private void OnDestroy()
        {
            if (_ownsFallbackActions)
            {
                _pressAction?.Dispose();
                _positionAction?.Dispose();
            }
        }

        private void Update()
        {
            if (_pressAction == null || _positionAction == null)
            {
                return;
            }

            if (_pressAction.WasPressedThisFrame())
            {
                Vector2 screenPos = ReadPointerPosition();
                if (IsInsideDrawingArea(screenPos))
                {
                    BeginStroke(screenPos);
                }
            }

            if (_isDrawing)
            {
                Vector2 screenPos = ReadPointerPosition();

                if (_pressAction.IsPressed())
                {
                    ContinueStroke(screenPos);
                }

                if (_pressAction.WasReleasedThisFrame() || !_pressAction.IsPressed())
                {
                    EndStroke(screenPos);
                }
            }
            else if (_isWaitingForNextStroke)
            {
                _multiStrokeTimer -= Time.unscaledDeltaTime;
                if (_multiStrokeTimer <= 0f)
                {
                    EvaluateAndReset();
                }
            }
        }

        /// <summary>
        /// Replaces activeSpells with the provided list and immediately recompiles $P templates.
        /// </summary>
        public void SetActiveSpells(IReadOnlyList<SpellData> spells)
        {
            activeSpells.Clear();
            if (spells != null)
            {
                for (int i = 0; i < spells.Count; i++)
                {
                    if (spells[i] != null)
                    {
                        activeSpells.Add(spells[i]);
                    }
                }
            }

            RebuildTemplates();
        }

        /// <summary>
        /// Recompiles normalized $P templates (including all variants) from activeSpells.
        /// </summary>
        public void RebuildTemplates()
        {
            _recognizer = new PointCloudRecognizer(
                matchThreshold,
                PointCloudRecognizer.DefaultNumPoints,
                strokeMismatchPenalty);
            _compiledTemplates.Clear();
            _spellsByTemplateName.Clear();

            if (activeSpells == null)
            {
                return;
            }

            for (int i = 0; i < activeSpells.Count; i++)
            {
                SpellData spell = activeSpells[i];
                if (spell == null)
                {
                    continue;
                }

                List<GestureTemplate> spellTemplates = spell.ToGestureTemplates();
                for (int t = 0; t < spellTemplates.Count; t++)
                {
                    GestureTemplate template = spellTemplates[t];
                    if (template == null || !template.IsValid)
                    {
                        continue;
                    }

                    _compiledTemplates.Add(template);
                    _spellsByTemplateName[template.Name] = spell;
                }
            }
        }

        /// <summary>
        /// Resolves a user-friendly display name for a template identifier.
        /// </summary>
        public string ResolveDisplayName(string templateName)
        {
            if (!string.IsNullOrEmpty(templateName) &&
                _spellsByTemplateName.TryGetValue(templateName, out SpellData spell) &&
                spell != null &&
                !string.IsNullOrEmpty(spell.displayName))
            {
                return spell.displayName;
            }

            return string.IsNullOrEmpty(templateName) ? "None" : templateName;
        }

        /// <summary>
        /// Immediately cancels any in-progress strokes and clears the canvas without triggering recognition.
        /// </summary>
        public void CancelCurrentGesture()
        {
            _isDrawing = false;
            _isWaitingForNextStroke = false;
            _multiStrokeTimer = 0f;
            _accumulatedLength = 0f;
            _currentStrokeId = -1;
            _recordedPoints.Clear();
            inkTrail?.ClearAll();
        }

        private void SetupInputActions()
        {
            if (inputActions != null)
            {
                _activeActionMap = inputActions.FindActionMap(actionMapName, false);
                if (_activeActionMap != null)
                {
                    _pressAction = _activeActionMap.FindAction(pressActionName, false);
                    _positionAction = _activeActionMap.FindAction(positionActionName, false);
                }
            }

            if (_pressAction == null || _positionAction == null)
            {
                _activeActionMap = null;
                _ownsFallbackActions = true;
                _pressAction = new InputAction("Press", InputActionType.Button, "<Pointer>/press");
                _positionAction = new InputAction("Position", InputActionType.Value, "<Pointer>/position");
            }
        }

        private Vector2 ReadPointerPosition()
        {
            Vector2 pos = _positionAction.ReadValue<Vector2>();
            if (pos == Vector2.zero && Pointer.current != null)
            {
                pos = Pointer.current.position.ReadValue();
            }

            return pos;
        }

        private void BeginStroke(Vector2 screenPosition)
        {
            _isWaitingForNextStroke = false;
            _multiStrokeTimer = 0f;
            _isDrawing = true;
            _currentStrokeId++;

            Vector3 worldPoint = ScreenToInkWorldPoint(screenPosition);
            _lastWorldPoint = worldPoint;

            _recordedPoints.Add(new Point2D(worldPoint.x, worldPoint.y, _currentStrokeId));
            inkTrail?.BeginStroke(worldPoint);
        }

        private void ContinueStroke(Vector2 screenPosition)
        {
            Vector3 worldPoint = ScreenToInkWorldPoint(screenPosition);
            float distance = Vector2.Distance(_lastWorldPoint, worldPoint);

            if (distance < minPointDistance)
            {
                return;
            }

            _accumulatedLength += distance;
            _lastWorldPoint = worldPoint;

            _recordedPoints.Add(new Point2D(worldPoint.x, worldPoint.y, _currentStrokeId));
            inkTrail?.AddPoint(worldPoint);
        }

        private void EndStroke(Vector2 screenPosition)
        {
            Vector3 worldPoint = ScreenToInkWorldPoint(screenPosition);
            float distance = Vector2.Distance(_lastWorldPoint, worldPoint);
            if (distance > 0.02f)
            {
                _accumulatedLength += distance;
                _lastWorldPoint = worldPoint;
                _recordedPoints.Add(new Point2D(worldPoint.x, worldPoint.y, _currentStrokeId));
                inkTrail?.AddPoint(worldPoint);
            }

            inkTrail?.EndStroke();
            _isDrawing = false;
            _isWaitingForNextStroke = true;
            _multiStrokeTimer = multiStrokeTimeout;
        }

        private void EvaluateAndReset()
        {
            _isWaitingForNextStroke = false;

            if (_recordedPoints.Count >= 2 && _accumulatedLength >= minGestureLength)
            {
                if (_recognizer == null)
                {
                    RebuildTemplates();
                }

                RecognitionResult[] allScores = _recognizer.ScoreAll(_recordedPoints, _compiledTemplates);
                RecognitionResult result = RecognitionResult.None;

                if (allScores.Length > 0)
                {
                    // Keep the highest-scoring variant per spell (preserving activeSpells order for clean logging).
                    Dictionary<string, RecognitionResult> bestPerTemplate = new Dictionary<string, RecognitionResult>();
                    List<string> orderedKeys = new List<string>();

                    for (int i = 0; i < allScores.Length; i++)
                    {
                        RecognitionResult entry = allScores[i];
                        if (!bestPerTemplate.TryGetValue(entry.TemplateName, out RecognitionResult existing))
                        {
                            bestPerTemplate[entry.TemplateName] = entry;
                            orderedKeys.Add(entry.TemplateName);
                        }
                        else if (entry.Score > existing.Score)
                        {
                            bestPerTemplate[entry.TemplateName] = entry;
                        }
                    }

                    System.Text.StringBuilder sb = new System.Text.StringBuilder("[Scores] ");
                    for (int i = 0; i < orderedKeys.Count; i++)
                    {
                        RecognitionResult entry = bestPerTemplate[orderedKeys[i]];
                        if (i > 0)
                        {
                            sb.Append(" | ");
                        }

                        string entryName = ResolveDisplayName(entry.TemplateName);
                        string entryScore = entry.Score.ToString("0.00", CultureInfo.InvariantCulture);
                        sb.Append(entryName).Append(": ").Append(entryScore);

                        if (i == 0 || entry.Score > result.Score)
                        {
                            result = entry;
                        }
                    }

                    Debug.Log(sb.ToString());
                }

                string formattedScore = result.Score.ToString("0.00", CultureInfo.InvariantCulture);

                if (result.IsMatch &&
                    _spellsByTemplateName.TryGetValue(result.TemplateName, out SpellData matchedSpell))
                {
                    Debug.Log($"[DrawingPad] MATCH: {matchedSpell.displayName} (Score: {formattedScore})");
                    OnSpellRecognized?.Invoke(matchedSpell, result);
                }
                else
                {
                    string bestName = ResolveDisplayName(result.TemplateName);
                    Debug.Log($"[DrawingPad] FAIL: Best={bestName} (Score: {formattedScore})");
                    OnSpellFailed?.Invoke(result);
                }
            }

            _recordedPoints.Clear();
            _accumulatedLength = 0f;
            _currentStrokeId = -1;
            inkTrail?.ClearAll();
        }

        private bool IsInsideDrawingArea(Vector2 screenPosition)
        {
            if (drawingArea != null)
            {
                Canvas parentCanvas = drawingArea.GetComponentInParent<Canvas>();
                Camera uiCamera = null;
                if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                {
                    uiCamera = parentCanvas.worldCamera != null ? parentCanvas.worldCamera : targetCamera;
                }

                return RectTransformUtility.RectangleContainsScreenPoint(drawingArea, screenPosition, uiCamera);
            }

            if (targetCamera != null)
            {
                Vector3 viewportPoint = targetCamera.ScreenToViewportPoint(screenPosition);
                return viewportPoint.x >= 0f && viewportPoint.x <= 1f &&
                       viewportPoint.y >= 0f && viewportPoint.y <= 0.55f;
            }

            return screenPosition.y >= 0f && screenPosition.y <= Screen.height * 0.55f;
        }

        private Vector3 ScreenToInkWorldPoint(Vector2 screenPosition)
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null)
            {
                return new Vector3(screenPosition.x, screenPosition.y, inkPlaneZ);
            }

            float clampedX = Mathf.Clamp(screenPosition.x, 0f, Screen.width);
            float clampedY = Mathf.Clamp(screenPosition.y, 0f, Screen.height);
            float depth = Mathf.Abs(inkPlaneZ - cam.transform.position.z);

            Vector3 worldPoint = cam.ScreenToWorldPoint(new Vector3(clampedX, clampedY, depth));
            worldPoint.z = inkPlaneZ;
            return worldPoint;
        }
    }
}
