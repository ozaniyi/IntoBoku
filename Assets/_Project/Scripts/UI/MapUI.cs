using System;
using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using Game.Core;
using Game.Map;
using Game.Run;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Renders the 6-row Sumi-e Pixel Art vertical roguelike map:
    /// UIFrame_3 / UIFrame_5 9-slice room cards, 24x24 pixel art room icons,
    /// breathing pulse on selectable rooms, Red Hanko (MapIcon_6) stamp on completed rooms,
    /// and dashed Sumi-e pixel ink paths.
    /// </summary>
    public class MapUI : MonoBehaviour
    {
        [Header("Root Panel")]
        [SerializeField] private GameObject panelRoot;

        [Header("Top Status Bar")]
        [SerializeField] private Text hpStatusText;
        [SerializeField] private Text spellsStatusText;
        [SerializeField] private Text floorStatusText;

        [Header("Map Graph Layers")]
        [SerializeField] private ScrollRect mapScrollRect;
        [SerializeField] private RectTransform mapContainer;
        [SerializeField] private RectTransform linesLayer;
        [SerializeField] private RectTransform nodesLayer;
        [SerializeField] private float rowVerticalSpacing = 245f;
        [SerializeField] private Sprite pixelSprite;
        [SerializeField] private Sprite nodeCardFrameSprite;   // UIFrame_3
        [SerializeField] private Sprite bossCardFrameSprite;   // UIFrame_5
        [SerializeField] private Font boldFont;

        [Header("24x24 Pixel Art Map Icons")]
        [SerializeField] private Sprite combatIcon;            // MapIcon_1
        [SerializeField] private Sprite eliteIcon;             // MapIcon_2
        [SerializeField] private Sprite restIcon;              // MapIcon_3
        [SerializeField] private Sprite chestIcon;             // MapIcon_4
        [SerializeField] private Sprite bossIcon;              // MapIcon_5
        [SerializeField] private Sprite completedHankoIcon;    // MapIcon_6
        [SerializeField] private Sprite shrineIcon;            // MapIcon_Shrine
        [SerializeField] private Sprite merchantIcon;          // MapIcon_Merchant

        [Header("Sumi-e Path Palette")]
        [SerializeField] private Color pathVisitedColor = new Color(24f / 255f, 20f / 255f, 28f / 255f, 0.92f);  // #18141C
        [SerializeField] private Color pathActiveColor = new Color(168f / 255f, 40f / 255f, 40f / 255f, 0.95f);  // #A82828
        [SerializeField] private Color pathLockedColor = new Color(142f / 255f, 132f / 255f, 118f / 255f, 0.72f); // #8E8476

        [Header("Selectable Breathing Animation")]
        [SerializeField] private float pulseSpeed = 3.8f;
        [SerializeField] private float pulseMinScale = 1.00f;
        [SerializeField] private float pulseMaxScale = 1.06f;

        private readonly List<GameObject> _spawnedVisuals = new List<GameObject>();
        private readonly List<RectTransform> _selectableNodeRects = new List<RectTransform>();
        private Font _uiFont;
        private Font _kanjiFont;

        private void Awake()
        {
            _uiFont = boldFont != null ? boldFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            TryInitKanjiFont();
        }

        private void Update()
        {
            if (_selectableNodeRects.Count == 0)
            {
                return;
            }

            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
            float scale = Mathf.Lerp(pulseMinScale, pulseMaxScale, wave);
            Vector3 s = new Vector3(scale, scale, 1f);

            for (int i = 0; i < _selectableNodeRects.Count; i++)
            {
                if (_selectableNodeRects[i] != null)
                {
                    _selectableNodeRects[i].localScale = s;
                }
            }
        }

        public void Show(
            IReadOnlyList<MapNode> nodes,
            int currentNodeId,
            int currentHp,
            int maxHp,
            IReadOnlyList<SpellData> unlockedSpells,
            Func<MapNode, bool> isSelectablePredicate,
            Action<int> onNodeSelected,
            int ascensionLevel = 0)
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
            else
            {
                gameObject.SetActive(true);
            }

            UpdateTopStatusBar(nodes, currentNodeId, currentHp, maxHp, unlockedSpells, ascensionLevel);
            RebuildGraph(nodes, currentNodeId, isSelectablePredicate, onNodeSelected);
            FocusActiveFloorInScrollRect(nodes, currentNodeId);
        }

        public void Hide()
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void UpdateTopStatusBar(
            IReadOnlyList<MapNode> nodes,
            int currentNodeId,
            int currentHp,
            int maxHp,
            IReadOnlyList<SpellData> unlockedSpells,
            int ascensionLevel)
        {
            if (hpStatusText != null)
            {
                hpStatusText.text = $"HP: {currentHp}/{maxHp}";
            }

            if (spellsStatusText != null)
            {
                if (_kanjiFont != null)
                {
                    spellsStatusText.font = _kanjiFont;
                }

                List<string> symbols = new List<string>();
                if (unlockedSpells != null)
                {
                    for (int i = 0; i < unlockedSpells.Count; i++)
                    {
                        SpellData sp = unlockedSpells[i];
                        if (sp != null && !string.IsNullOrEmpty(sp.kanjiSymbol))
                        {
                            symbols.Add(sp.kanjiSymbol);
                        }
                    }
                }

                spellsStatusText.text = string.Join(" ", symbols.ToArray());
            }

            if (floorStatusText != null)
            {
                int floor = 1;
                if (currentNodeId >= 0 && nodes != null)
                {
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        if (nodes[i].id == currentNodeId)
                        {
                            floor = Mathf.Min(MapGenerator.TotalRows, nodes[i].row + 2);
                            break;
                        }
                    }
                }

                floorStatusText.supportRichText = true;
                string baseFloor = LocalizationManager.Format("map_floor", floor, MapGenerator.TotalRows);
                floorStatusText.text = ascensionLevel > 0
                    ? $"{baseFloor} <color=#D4A359>• {RunStatsTracker.GetAscensionShortTag(ascensionLevel)}</color>"
                    : baseFloor;
            }
        }

        private void RebuildGraph(
            IReadOnlyList<MapNode> nodes,
            int currentNodeId,
            Func<MapNode, bool> isSelectablePredicate,
            Action<int> onNodeSelected)
        {
            ClearSpawned();

            if (nodes == null || nodes.Count == 0 || mapContainer == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();

            // Size mapContainer height cleanly for 9 scrollable floors so touch targets never squish
            float viewportHeight = 1480f;
            if (mapScrollRect != null && mapScrollRect.viewport != null && mapScrollRect.viewport.rect.height > 10f)
            {
                viewportHeight = mapScrollRect.viewport.rect.height;
            }

            float targetHeight = Mathf.Max(viewportHeight, (MapGenerator.TotalRows - 1) * rowVerticalSpacing + 340f);
            if (mapScrollRect != null)
            {
                mapContainer.sizeDelta = new Vector2(mapContainer.sizeDelta.x, targetHeight);
                Canvas.ForceUpdateCanvases();
            }

            Rect rect = mapContainer.rect;
            float width = rect.width > 10f ? rect.width : 980f;
            float height = rect.height > 10f ? rect.height : targetHeight;

            int[] rowCounts = new int[MapGenerator.TotalRows];
            for (int i = 0; i < nodes.Count; i++)
            {
                int r = Mathf.Clamp(nodes[i].row, 0, MapGenerator.TotalRows - 1);
                rowCounts[r]++;
            }

            Dictionary<int, Vector2> positionsById = new Dictionary<int, Vector2>();
            Dictionary<int, MapNode> nodeById = new Dictionary<int, MapNode>();

            for (int i = 0; i < nodes.Count; i++)
            {
                MapNode node = nodes[i];
                nodeById[node.id] = node;

                int r = Mathf.Clamp(node.row, 0, MapGenerator.TotalRows - 1);
                int countInRow = Mathf.Max(1, rowCounts[r]);

                float normY = Mathf.Lerp(0.06f, 0.94f, (float)r / (MapGenerator.TotalRows - 1));
                float normX;
                if (countInRow == 1)
                {
                    normX = 0.50f;
                }
                else if (countInRow == 2)
                {
                    normX = node.column == 0 ? 0.30f : 0.70f;
                }
                else
                {
                    normX = Mathf.Lerp(0.18f, 0.82f, (float)node.column / (countInRow - 1));
                }

                float posX = (normX - 0.5f) * width;
                float posY = (normY - 0.5f) * height;
                positionsById[node.id] = new Vector2(posX, posY);
            }

            // 1. Draw dashed Sumi-e pixel ink paths behind nodes
            RectTransform lineParent = linesLayer != null ? linesLayer : mapContainer;
            for (int i = 0; i < nodes.Count; i++)
            {
                MapNode from = nodes[i];
                Vector2 startPos = positionsById[from.id];

                for (int j = 0; j < from.nextNodeIds.Count; j++)
                {
                    int targetId = from.nextNodeIds[j];
                    if (!positionsById.TryGetValue(targetId, out Vector2 endPos) ||
                        !nodeById.TryGetValue(targetId, out MapNode targetNode))
                    {
                        continue;
                    }

                    bool isActivePath = from.id == currentNodeId &&
                                        isSelectablePredicate != null &&
                                        isSelectablePredicate(targetNode);
                    bool isVisitedPath = from.isVisited && targetNode.isVisited;

                    Color dashColor;
                    float thickness;
                    if (isActivePath)
                    {
                        dashColor = pathActiveColor;
                        thickness = 8f;
                    }
                    else if (isVisitedPath)
                    {
                        dashColor = pathVisitedColor;
                        thickness = 8f;
                    }
                    else
                    {
                        dashColor = pathLockedColor;
                        thickness = 6f;
                    }

                    CreateDashedInkPath(lineParent, startPos, endPos, dashColor, thickness);
                }
            }

            // 2. Spawn 9-slice room nodes with 24x24 pixel art icons
            RectTransform nodeParent = nodesLayer != null ? nodesLayer : mapContainer;
            for (int i = 0; i < nodes.Count; i++)
            {
                MapNode node = nodes[i];
                bool isSelectable = isSelectablePredicate != null && isSelectablePredicate(node);
                CreateNodeButton(nodeParent, node, positionsById[node.id], isSelectable, onNodeSelected);
            }
        }

        private void CreateDashedInkPath(RectTransform parent, Vector2 from, Vector2 to, Color color, float thickness)
        {
            Vector2 diff = to - from;
            float totalDist = diff.magnitude;
            if (totalDist < 20f)
            {
                return;
            }

            Vector2 dir = diff / totalDist;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            const float endMargin = 48f;
            const float dashLength = 18f;
            const float gapLength = 14f;
            float stride = dashLength + gapLength;

            float usableDist = totalDist - endMargin * 2f;
            if (usableDist <= 8f)
            {
                return;
            }

            int dashCount = Mathf.Max(1, Mathf.FloorToInt((usableDist + gapLength) / stride));
            float actualSpan = dashCount * dashLength + (dashCount - 1) * gapLength;
            float startOffset = endMargin + (usableDist - actualSpan) * 0.5f;

            for (int d = 0; d < dashCount; d++)
            {
                float centerDist = startOffset + d * stride + dashLength * 0.5f;
                Vector2 pos = from + dir * centerDist;

                GameObject dashGo = new GameObject("MapDash", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                dashGo.transform.SetParent(parent, false);
                _spawnedVisuals.Add(dashGo);

                RectTransform rt = dashGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = new Vector2(dashLength, thickness);
                rt.localRotation = Quaternion.Euler(0f, 0f, angle);

                Image img = dashGo.GetComponent<Image>();
                img.sprite = pixelSprite;
                img.color = color;
                img.raycastTarget = false;
            }
        }

        private void FocusActiveFloorInScrollRect(IReadOnlyList<MapNode> nodes, int currentNodeId)
        {
            if (mapScrollRect == null)
            {
                return;
            }

            int targetRow = 0;
            if (currentNodeId >= 0 && nodes != null)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (nodes[i].id == currentNodeId)
                    {
                        targetRow = Mathf.Min(MapGenerator.TotalRows - 1, nodes[i].row + 1);
                        break;
                    }
                }
            }

            float norm = (float)targetRow / Mathf.Max(1, MapGenerator.TotalRows - 1);
            Canvas.ForceUpdateCanvases();
            mapScrollRect.verticalNormalizedPosition = Mathf.Clamp01(norm);
        }

        private void CreateNodeButton(
            RectTransform parent,
            MapNode node,
            Vector2 anchoredPos,
            bool isSelectable,
            Action<int> onNodeSelected)
        {
            bool isBoss = node.nodeType == MapNodeType.Boss;
            bool isElite = node.nodeType == MapNodeType.Elite;
            bool useCrimsonFrame = isBoss || isElite;
            // Boss node ~20% larger for crisp visual hierarchy
            Vector2 size = isBoss ? new Vector2(292f, 172f) : new Vector2(240f, 144f);

            GameObject nodeGo = new GameObject($"MapNode_{node.id}_{node.nodeType}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            nodeGo.transform.SetParent(parent, false);
            _spawnedVisuals.Add(nodeGo);

            RectTransform nodeRt = nodeGo.GetComponent<RectTransform>();
            nodeRt.anchorMin = new Vector2(0.5f, 0.5f);
            nodeRt.anchorMax = new Vector2(0.5f, 0.5f);
            nodeRt.pivot = new Vector2(0.5f, 0.5f);
            nodeRt.anchoredPosition = anchoredPos;
            nodeRt.sizeDelta = size;

            if (isSelectable)
            {
                _selectableNodeRects.Add(nodeRt);
            }

            Image cardImg = nodeGo.GetComponent<Image>();
            cardImg.raycastTarget = isSelectable;

            Sprite chosenFrame = useCrimsonFrame && bossCardFrameSprite != null
                ? bossCardFrameSprite
                : nodeCardFrameSprite;
            bool useLightText = useCrimsonFrame && bossCardFrameSprite != null;

            Color cardTint;
            if (isSelectable)
            {
                cardTint = Color.white;
            }
            else if (node.isVisited)
            {
                cardTint = new Color(0.84f, 0.81f, 0.77f, 0.88f);
            }
            else
            {
                cardTint = new Color(0.86f, 0.83f, 0.78f, 0.55f);
            }

            if (chosenFrame != null)
            {
                SumiUiStyle.ApplySlicedFrame(cardImg, chosenFrame, cardTint);
            }
            else
            {
                cardImg.sprite = pixelSprite;
                cardImg.color = cardTint;
            }

            // Room 24x24 Pixel Art Icon (top ~56%)
            Sprite roomIcon = ResolveRoomIcon(node);
            if (roomIcon != null)
            {
                GameObject iconGo = new GameObject("RoomIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconGo.transform.SetParent(nodeGo.transform, false);

                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.20f, 0.38f);
                iconRt.anchorMax = new Vector2(0.80f, 0.88f);
                iconRt.offsetMin = Vector2.zero;
                iconRt.offsetMax = Vector2.zero;

                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = roomIcon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                iconImg.color = isSelectable
                    ? Color.white
                    : (node.isVisited ? new Color(1f, 1f, 1f, 0.75f) : new Color(1f, 1f, 1f, 0.55f));
            }

            // Short crisp PixelifySans-Bold label below icon (bottom ~34%)
            GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelGo.transform.SetParent(nodeGo.transform, false);
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = new Vector2(0.08f, 0.08f);
            labelRt.anchorMax = new Vector2(0.92f, 0.38f);
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;

            Text label = labelGo.GetComponent<Text>();
            label.font = boldFont != null ? boldFont : _uiFont;
            label.fontSize = isBoss ? 27 : 22;
            label.fontStyle = FontStyle.Normal;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;

            Color baseTextColor = useLightText ? SumiUiStyle.ParchmentLight : SumiUiStyle.DeepInk;
            if (!isSelectable)
            {
                baseTextColor.a = node.isVisited ? 0.78f : 0.55f;
            }

            label.color = baseTextColor;
            label.text = FormatShortLabel(node);

            // Completed Red Hanko Stamp (MapIcon_6) in top-right corner
            if (node.isVisited && completedHankoIcon != null)
            {
                GameObject hankoGo = new GameObject("CompletedHanko", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                hankoGo.transform.SetParent(nodeGo.transform, false);

                RectTransform hRt = hankoGo.GetComponent<RectTransform>();
                hRt.anchorMin = new Vector2(1f, 1f);
                hRt.anchorMax = new Vector2(1f, 1f);
                hRt.pivot = new Vector2(0.5f, 0.5f);
                hRt.anchoredPosition = new Vector2(-24f, -24f);
                hRt.sizeDelta = new Vector2(64f, 64f);
                hRt.localRotation = Quaternion.Euler(0f, 0f, -8f);

                Image hImg = hankoGo.GetComponent<Image>();
                hImg.sprite = completedHankoIcon;
                hImg.preserveAspect = true;
                hImg.raycastTarget = false;
                hImg.color = Color.white;
            }

            Button button = nodeGo.GetComponent<Button>();
            button.targetGraphic = cardImg;
            button.interactable = isSelectable;

            if (isSelectable && onNodeSelected != null)
            {
                int capturedId = node.id;
                button.onClick.AddListener(() =>
                {
                    ProceduralSfxManager.PlayUiClickGlobal();
                    onNodeSelected(capturedId);
                });
            }
        }

        private Sprite ResolveRoomIcon(MapNode node)
        {
            switch (node.nodeType)
            {
                case MapNodeType.Combat:
                    return combatIcon;

                case MapNodeType.Elite:
                    return eliteIcon != null ? eliteIcon : combatIcon;

                case MapNodeType.Rest:
                    return restIcon != null ? restIcon : combatIcon;

                case MapNodeType.Chest:
                    return chestIcon != null ? chestIcon : combatIcon;

                case MapNodeType.Shrine:
                    return shrineIcon != null ? shrineIcon : restIcon;

                case MapNodeType.Merchant:
                    return merchantIcon != null ? merchantIcon : chestIcon;

                case MapNodeType.Boss:
                    return bossIcon != null ? bossIcon : combatIcon;

                default:
                    return combatIcon;
            }
        }

        private static string FormatShortLabel(MapNode node)
        {
            switch (node.nodeType)
            {
                case MapNodeType.Combat:
                    return node.assignedEnemy != null ? node.assignedEnemy.enemyName : "Savaş";
                case MapNodeType.Elite:
                    return "Elit Savaş";
                case MapNodeType.Chest:
                    return "Sandık";
                case MapNodeType.Rest:
                    return "Dinlen";
                case MapNodeType.Shrine:
                    return "Tapınak";
                case MapNodeType.Merchant:
                    return "Tüccar";
                case MapNodeType.Boss:
                    return node.assignedEnemy != null ? LocalizationManager.GetEnemyName(node.assignedEnemy) : LocalizationManager.Get("map_node_boss");
                default:
                    return node.nodeType.ToString();
            }
        }

        private void ClearSpawned()
        {
            _selectableNodeRects.Clear();

            for (int i = 0; i < _spawnedVisuals.Count; i++)
            {
                if (_spawnedVisuals[i] != null)
                {
                    Destroy(_spawnedVisuals[i]);
                }
            }

            _spawnedVisuals.Clear();
        }

        private void TryInitKanjiFont()
        {
            string[] candidates = { "Yu Gothic Bold", "Yu Gothic UI Bold", "Yu Gothic", "MS Gothic" };
            try
            {
                _kanjiFont = Font.CreateDynamicFontFromOSFont(candidates, 34);
            }
            catch
            {
                _kanjiFont = null;
            }
        }
    }
}
