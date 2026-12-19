using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Audio;
using Game.Recognition;
using Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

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
        [SerializeField] private PixelInkCanvas pixelInkCanvas;
        [SerializeField] private InkSplatterEffect inkSplatterEffect;
        [SerializeField] private InkTrail inkTrail;

        [Header("Recognition Settings")]
        [SerializeField, Min(0.05f)] private float multiStrokeTimeout = 0.40f;
        [SerializeField, Range(0f, 1f)] private float matchThreshold = PointCloudRecognizer.DefaultMatchThreshold;
        [SerializeField, Range(0f, 0.25f)] private float minRunnerUpMargin = 0.04f;
        [SerializeField, Range(0f, 1f)] private float strictMarginBypassThreshold = 0.62f;
        [SerializeField, Range(0f, 0.5f)] private float strokeMismatchPenalty = PointCloudRecognizer.DefaultStrokeMismatchPenalty;
        [SerializeField, Min(0.01f)] private float minPointDistance = 0.125f; // 2 px at PPU 16
        [SerializeField, Min(0f)] private float minGestureLength = 0.5f;      // 8 px at PPU 16
        [SerializeField, Min(0f)] private float minStrokeLengthPixels = 18f;  // Ignore accidental micro-taps (< 18px at 1080p)
        [SerializeField] private float inkPlaneZ = 0f;

        [Header("Fail Feedback")]
        [SerializeField, Min(0f)] private float padFailShakeDuration = 0.14f;
        [SerializeField, Min(0f)] private float padFailShakeAmplitude = 8f;

        [Header("Active Spells")]
        public List<SpellData> activeSpells = new List<SpellData>();

        public event Action<SpellData, RecognitionResult> OnSpellRecognized;
        public event Action<RecognitionResult> OnSpellFailed;

        public Vector2 LastStrokeScreenPosition => _lastScreenPoint;

        private readonly List<Point2D> _recordedPoints = new List<Point2D>();
        private readonly List<GestureTemplate> _compiledTemplates = new List<GestureTemplate>();
        private readonly Dictionary<string, SpellData> _spellsByTemplateName = new Dictionary<string, SpellData>();

        private PointCloudRecognizer _recognizer;
        private InputAction _pressAction;
        private InputAction _positionAction;
        private InputActionMap _activeActionMap;
        private bool _ownsFallbackActions;

        private bool _isDrawing;
        private int _activeTouchId = -1;
        private bool _isWaitingForNextStroke;
        private float _multiStrokeTimer;
        private float _accumulatedLength;
        private int _currentStrokeId = -1;
        private Vector3 _lastWorldPoint;
        private Vector2 _lastScreenPoint;
        private float _lastScreenSampleTime;
        private int _currentStrokeStartIndex;
        private float _currentStrokeWorldLength;
        private float _currentStrokeScreenLength;

        private Vector2 _padRestAnchoredPos;
        private bool _padRestPosCaptured;
        private float _padShakeTimer;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            if (pixelInkCanvas == null && drawingArea != null)
            {
                pixelInkCanvas = drawingArea.GetComponentInChildren<PixelInkCanvas>(true);
            }

            if (inkSplatterEffect == null && drawingArea != null)
            {
                inkSplatterEffect = drawingArea.GetComponentInChildren<InkSplatterEffect>(true);
            }

            if (pixelInkCanvas != null)
            {
                // Disable legacy LineRenderer trail so both visual layers never overlap.
                if (inkTrail != null)
                {
                    inkTrail.ClearAll();
                    inkTrail.gameObject.SetActive(false);
                }
            }
            else if (inkTrail == null)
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
            CapturePadRestPosition();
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
            UpdatePadFailShake();

            // Dedicated single-finger touch tracking on Android/mobile so palm or 2nd finger never causes stroke jumps.
            if (TryProcessTouchscreenInput())
            {
                if (!_isDrawing && _isWaitingForNextStroke)
                {
                    TickMultiStrokeTimer();
                }

                return;
            }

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
                TickMultiStrokeTimer();
            }
        }

        private void TickMultiStrokeTimer()
        {
            _multiStrokeTimer -= Time.unscaledDeltaTime;
            if (_multiStrokeTimer <= 0f)
            {
                EvaluateAndReset();
            }
        }

        private bool TryProcessTouchscreenInput()
        {
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen == null)
            {
                return false;
            }

            bool anyActiveTouch = false;
            var touches = touchscreen.touches;

            if (_activeTouchId >= 0)
            {
                // Track ONLY the locked primary finger ID until it lifts or cancels
                for (int i = 0; i < touches.Count; i++)
                {
                    TouchControl touch = touches[i];
                    if (touch.touchId.ReadValue() != _activeTouchId)
                    {
                        continue;
                    }

                    anyActiveTouch = true;
                    TouchPhase phase = touch.phase.ReadValue();
                    Vector2 pos = touch.position.ReadValue();

                    if (phase == TouchPhase.Moved || phase == TouchPhase.Stationary)
                    {
                        if (_isDrawing)
                        {
                            ContinueStroke(pos);
                        }
                    }
                    else if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled || phase == TouchPhase.None)
                    {
                        if (_isDrawing)
                        {
                            EndStroke(pos);
                        }

                        _activeTouchId = -1;
                    }

                    return true;
                }

                // Locked finger disappeared cleanly
                if (_isDrawing)
                {
                    EndStroke(ReadPointerPosition());
                }

                _activeTouchId = -1;
                return true;
            }

            // Look for a new finger beginning inside DrawingArea
            for (int i = 0; i < touches.Count; i++)
            {
                TouchControl touch = touches[i];
                TouchPhase phase = touch.phase.ReadValue();
                if (phase == TouchPhase.None)
                {
                    continue;
                }

                anyActiveTouch = true;
                if (phase == TouchPhase.Began)
                {
                    Vector2 pos = touch.position.ReadValue();
                    if (IsInsideDrawingArea(pos))
                    {
                        _activeTouchId = touch.touchId.ReadValue();
                        BeginStroke(pos);
                        return true;
                    }
                }
            }

            return anyActiveTouch;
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
            _activeTouchId = -1;
            _isWaitingForNextStroke = false;
            _multiStrokeTimer = 0f;
            _accumulatedLength = 0f;
            _currentStrokeId = -1;
            _recordedPoints.Clear();
            _currentStrokeStartIndex = 0;
            _currentStrokeWorldLength = 0f;
            _currentStrokeScreenLength = 0f;
            RestorePadPosition();
            pixelInkCanvas?.ClearImmediate();
            inkSplatterEffect?.ClearAll();
            if (pixelInkCanvas == null)
            {
                inkTrail?.ClearAll();
            }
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
            RestorePadPosition();
            _isWaitingForNextStroke = false;
            _multiStrokeTimer = 0f;
            _isDrawing = true;
            _currentStrokeId++;
            _currentStrokeStartIndex = _recordedPoints.Count;
            _currentStrokeWorldLength = 0f;
            _currentStrokeScreenLength = 0f;
            _lastScreenPoint = screenPosition;
            _lastScreenSampleTime = Time.unscaledTime;

            Vector3 worldPoint = ScreenToInkWorldPoint(screenPosition);
            _lastWorldPoint = worldPoint;

            _recordedPoints.Add(new Point2D(worldPoint.x, worldPoint.y, _currentStrokeId));
            AudioManager.Instance?.PlayBrushStart();
            if (pixelInkCanvas != null)
            {
                pixelInkCanvas.BeginStroke(screenPosition);
            }
            else
            {
                inkTrail?.BeginStroke(worldPoint);
            }
        }

        private void ContinueStroke(Vector2 screenPosition)
        {
            if (pixelInkCanvas != null)
            {
                pixelInkCanvas.ContinueStroke(screenPosition);
            }

            Vector2 screenDelta = screenPosition - _lastScreenPoint;
            float screenStep = screenDelta.magnitude;
            if (screenStep > 0.01f)
            {
                float now = Time.unscaledTime;
                float dt = Mathf.Max(0.004f, now - _lastScreenSampleTime);
                inkSplatterEffect?.TrySpawnFlickSplatter(screenPosition, screenDelta / dt);
                _currentStrokeScreenLength += screenStep;
                _lastScreenPoint = screenPosition;
                _lastScreenSampleTime = now;
            }

            Vector3 worldPoint = ScreenToInkWorldPoint(screenPosition);
            float distance = Vector2.Distance(_lastWorldPoint, worldPoint);

            if (distance < minPointDistance)
            {
                return;
            }

            _accumulatedLength += distance;
            _currentStrokeWorldLength += distance;
            _lastWorldPoint = worldPoint;

            _recordedPoints.Add(new Point2D(worldPoint.x, worldPoint.y, _currentStrokeId));
            if (pixelInkCanvas == null)
            {
                inkTrail?.AddPoint(worldPoint);
            }
        }

        private void EndStroke(Vector2 screenPosition)
        {
            Vector2 screenDelta = screenPosition - _lastScreenPoint;
            float screenStep = screenDelta.magnitude;
            if (screenStep > 0.01f)
            {
                float now = Time.unscaledTime;
                float dt = Mathf.Max(0.004f, now - _lastScreenSampleTime);
                inkSplatterEffect?.TrySpawnFlickSplatter(screenPosition, screenDelta / dt);
                _currentStrokeScreenLength += screenStep;
                _lastScreenPoint = screenPosition;
                _lastScreenSampleTime = now;
            }

            Vector3 worldPoint = ScreenToInkWorldPoint(screenPosition);
            float distance = Vector2.Distance(_lastWorldPoint, worldPoint);
            if (distance > 0.02f)
            {
                _accumulatedLength += distance;
                _currentStrokeWorldLength += distance;
                _lastWorldPoint = worldPoint;
                _recordedPoints.Add(new Point2D(worldPoint.x, worldPoint.y, _currentStrokeId));
                if (pixelInkCanvas == null)
                {
                    inkTrail?.AddPoint(worldPoint);
                }
            }

            if (pixelInkCanvas != null)
            {
                pixelInkCanvas.EndStroke(screenPosition);
            }
            else
            {
                inkTrail?.EndStroke();
            }

            _isDrawing = false;

            // Filter accidental micro-taps (< ~18px at 1080p reference) so stray touches never corrupt a Kanji.
            float screenScale = Mathf.Max(0.5f, Screen.width / 1080f);
            float normalizedStrokePx = _currentStrokeScreenLength / screenScale;
            if (minStrokeLengthPixels > 0f && normalizedStrokePx < minStrokeLengthPixels)
            {
                int countToRemove = _recordedPoints.Count - _currentStrokeStartIndex;
                if (countToRemove > 0)
                {
                    _recordedPoints.RemoveRange(_currentStrokeStartIndex, countToRemove);
                }

                _accumulatedLength = Mathf.Max(0f, _accumulatedLength - _currentStrokeWorldLength);
                _currentStrokeId = Mathf.Max(-1, _currentStrokeId - 1);

                if (_recordedPoints.Count == 0)
                {
                    _isWaitingForNextStroke = false;
                    _multiStrokeTimer = 0f;
                    pixelInkCanvas?.ClearImmediate();
                    if (pixelInkCanvas == null)
                    {
                        inkTrail?.ClearAll();
                    }
                    return;
                }
            }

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
                float runnerUpScore = 0f;
                bool hasRunnerUp = false;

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
                            if (i > 0)
                            {
                                runnerUpScore = result.Score;
                                hasRunnerUp = true;
                            }
                            result = entry;
                        }
                        else if (!hasRunnerUp || entry.Score > runnerUpScore)
                        {
                            runnerUpScore = entry.Score;
                            hasRunnerUp = true;
                        }
                    }

                    Debug.Log(sb.ToString());
                }

                // Preserve separation from the runner-up spell in the forgiving score zone so spells don't get confused.
                bool isAmbiguous = result.IsMatch &&
                                   hasRunnerUp &&
                                   result.Score < strictMarginBypassThreshold &&
                                   (result.Score - runnerUpScore) < minRunnerUpMargin;
                if (isAmbiguous)
                {
                    result = new RecognitionResult(result.TemplateName, result.Score, false);
                }

                string formattedScore = result.Score.ToString("0.00", CultureInfo.InvariantCulture);

                if (result.IsMatch &&
                    _spellsByTemplateName.TryGetValue(result.TemplateName, out SpellData matchedSpell))
                {
                    Debug.Log($"[DrawingPad] MATCH: {matchedSpell.displayName} (Score: {formattedScore})");
                    pixelInkCanvas?.PlayMatchFade(ResolveMatchGlowColor(matchedSpell));
                    OnSpellRecognized?.Invoke(matchedSpell, result);
                }
                else
                {
                    string bestName = ResolveDisplayName(result.TemplateName);
                    string reason = isAmbiguous ? " [Ambiguous]" : string.Empty;
                    Debug.Log($"[DrawingPad] FAIL: Best={bestName} (Score: {formattedScore}){reason}");
                    pixelInkCanvas?.PlayFailFade();
                    TriggerPadFailShake();
                    OnSpellFailed?.Invoke(result);
                }
            }
            else
            {
                pixelInkCanvas?.ClearImmediate();
            }

            _recordedPoints.Clear();
            _accumulatedLength = 0f;
            _currentStrokeId = -1;
            if (pixelInkCanvas == null)
            {
                inkTrail?.ClearAll();
            }
        }

        private static Color ResolveMatchGlowColor(SpellData spell)
        {
            if (spell == null)
            {
                return new Color(0.831f, 0.635f, 0.298f, 1f); // #D4A24C warm gold
            }

            switch (spell.spellType)
            {
                case SpellType.Attack:
                case SpellType.Execute:
                    return new Color(0.878f, 0.310f, 0.243f, 1f); // #E04F3E crimson
                default:
                    return new Color(0.831f, 0.635f, 0.298f, 1f); // #D4A24C gold
            }
        }

        private void CapturePadRestPosition()
        {
            if (!_padRestPosCaptured && drawingArea != null)
            {
                _padRestAnchoredPos = drawingArea.anchoredPosition;
                _padRestPosCaptured = true;
            }
        }

        private void TriggerPadFailShake()
        {
            if (drawingArea == null || padFailShakeDuration <= 0f || padFailShakeAmplitude <= 0f)
            {
                return;
            }

            CapturePadRestPosition();
            _padShakeTimer = padFailShakeDuration;
        }

        private void UpdatePadFailShake()
        {
            if (_padShakeTimer <= 0f || drawingArea == null || !_padRestPosCaptured)
            {
                return;
            }

            _padShakeTimer -= Time.unscaledDeltaTime;
            if (_padShakeTimer <= 0f)
            {
                RestorePadPosition();
                return;
            }

            float progress = 1f - Mathf.Clamp01(_padShakeTimer / Mathf.Max(0.01f, padFailShakeDuration));
            float damping = 1f - progress;
            float offsetX = Mathf.Sin(progress * Mathf.PI * 4f) * padFailShakeAmplitude * damping;
            drawingArea.anchoredPosition = _padRestAnchoredPos + new Vector2(offsetX, 0f);
        }

        private void RestorePadPosition()
        {
            _padShakeTimer = 0f;
            if (drawingArea != null && _padRestPosCaptured)
            {
                drawingArea.anchoredPosition = _padRestAnchoredPos;
            }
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
                       viewportPoint.y >= 0f && viewportPoint.y <= 0.462f;
            }

            return screenPosition.y >= 0f && screenPosition.y <= Screen.height * 0.462f;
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
