using System;
using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using Game.Map;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Renders the 6-row vertical roguelike map, ink connection lines, top run status bar
    /// (HP, unlocked Kanji symbols, current floor), and clickable accessible room nodes.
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
        [SerializeField] private RectTransform mapContainer;
        [SerializeField] private RectTransform linesLayer;
        [SerializeField] private RectTransform nodesLayer;
        [SerializeField] private Sprite pixelSprite;

        [Header("Visual Palette")]
        [SerializeField] private Color lineActiveColor = new Color(0.18f, 0.14f, 0.10f, 0.85f);
        [SerializeField] private Color lineDimColor = new Color(0.28f, 0.23f, 0.18f, 0.30f);
        [SerializeField] private Color combatSelectableColor = new Color(0.95f, 0.86f, 0.72f, 1f);
        [SerializeField] private Color chestSelectableColor = new Color(0.96f, 0.88f, 0.62f, 1f);
        [SerializeField] private Color restSelectableColor = new Color(0.80f, 0.90f, 0.76f, 1f);
        [SerializeField] private Color bossSelectableColor = new Color(0.88f, 0.72f, 0.72f, 1f);
        [SerializeField] private Color visitedNodeColor = new Color(0.76f, 0.72f, 0.65f, 0.80f);
        [SerializeField] private Color lockedNodeColor = new Color(0.84f, 0.79f, 0.70f, 0.55f);
        [SerializeField] private Color selectableBorderColor = new Color(0.10f, 0.10f, 0.10f, 1f);
        [SerializeField] private Color lockedBorderColor = new Color(0.45f, 0.40f, 0.34f, 0.50f);

        private readonly List<GameObject> _spawnedVisuals = new List<GameObject>();
        private Font _uiFont;
        private Font _kanjiFont;

        private void Awake()
        {
            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            TryInitKanjiFont();
        }

        public void Show(
            IReadOnlyList<MapNode> nodes,
            int currentNodeId,
            int currentHp,
            int maxHp,
            IReadOnlyList<SpellData> unlockedSpells,
            Func<MapNode, bool> isSelectablePredicate,
            Action<int> onNodeSelected)
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
            else
            {
                gameObject.SetActive(true);
            }

            UpdateTopStatusBar(nodes, currentNodeId, currentHp, maxHp, unlockedSpells);
            RebuildGraph(nodes, currentNodeId, isSelectablePredicate, onNodeSelected);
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
            IReadOnlyList<SpellData> unlockedSpells)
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

                floorStatusText.text = $"Kat: {floor}/{MapGenerator.TotalRows}";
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
            Rect rect = mapContainer.rect;
            float width = rect.width > 10f ? rect.width : 1000f;
            float height = rect.height > 10f ? rect.height : 1520f;

            // Count nodes per row to compute balanced horizontal placement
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

                float normY = Mathf.Lerp(0.09f, 0.91f, (float)r / (MapGenerator.TotalRows - 1));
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

            // 1. Draw ink connection lines behind nodes
            RectTransform lineParent = linesLayer != null ? linesLayer : mapContainer;
            for (int i = 0; i < nodes.Count; i++)
            {
                MapNode from = nodes[i];
                Vector2 startPos = positionsById[from.id];

                for (int j = 0; j < from.nextNodeIds.Count; j++)
                {
                    int targetId = from.nextNodeIds[j];
                    if (!positionsById.TryGetValue(targetId, out Vector2 endPos))
                    {
                        continue;
                    }

                    bool highlightLine = from.id == currentNodeId &&
                                         nodeById.TryGetValue(targetId, out MapNode targetNode) &&
                                         isSelectablePredicate != null &&
                                         isSelectablePredicate(targetNode);

                    CreateInkLine(lineParent, startPos, endPos, highlightLine ? lineActiveColor : lineDimColor, highlightLine ? 8f : 5f);
                }
            }

            // 2. Spawn interactive room nodes
            RectTransform nodeParent = nodesLayer != null ? nodesLayer : mapContainer;
            for (int i = 0; i < nodes.Count; i++)
            {
                MapNode node = nodes[i];
                bool isSelectable = isSelectablePredicate != null && isSelectablePredicate(node);
                bool isCurrent = node.id == currentNodeId;
                CreateNodeButton(nodeParent, node, positionsById[node.id], isSelectable, isCurrent, onNodeSelected);
            }
        }

        private void CreateInkLine(RectTransform parent, Vector2 from, Vector2 to, Color color, float thickness)
        {
            GameObject lineGo = new GameObject("MapLine", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            lineGo.transform.SetParent(parent, false);
            _spawnedVisuals.Add(lineGo);

            Vector2 diff = to - from;
            float dist = diff.magnitude;
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

            RectTransform rt = lineGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (from + to) * 0.5f;
            rt.sizeDelta = new Vector2(dist, thickness);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);

            Image img = lineGo.GetComponent<Image>();
            img.sprite = pixelSprite;
            img.color = color;
            img.raycastTarget = false;
        }

        private void CreateNodeButton(
            RectTransform parent,
            MapNode node,
            Vector2 anchoredPos,
            bool isSelectable,
            bool isCurrent,
            Action<int> onNodeSelected)
        {
            bool isBoss = node.nodeType == MapNodeType.Boss;
            Vector2 size = isBoss ? new Vector2(310f, 136f) : new Vector2(236f, 118f);

            // Outer frame acts as crisp ink border
            GameObject frameGo = new GameObject($"MapNode_{node.id}_{node.nodeType}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            frameGo.transform.SetParent(parent, false);
            _spawnedVisuals.Add(frameGo);

            RectTransform frameRt = frameGo.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.anchoredPosition = anchoredPos;
            frameRt.sizeDelta = size;

            Image borderImg = frameGo.GetComponent<Image>();
            borderImg.sprite = pixelSprite;
            borderImg.color = isSelectable ? selectableBorderColor : lockedBorderColor;
            borderImg.raycastTarget = isSelectable;

            // Inner parchment fill
            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(frameGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            float borderPad = isSelectable ? 6f : 3f;
            fillRt.offsetMin = new Vector2(borderPad, borderPad);
            fillRt.offsetMax = new Vector2(-borderPad, -borderPad);

            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = pixelSprite;
            fillImg.color = ResolveNodeFillColor(node, isSelectable);
            fillImg.raycastTarget = false;

            // Label
            GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelGo.transform.SetParent(fillGo.transform, false);
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(6f, 4f);
            labelRt.offsetMax = new Vector2(-6f, -4f);

            Text label = labelGo.GetComponent<Text>();
            label.font = _uiFont;
            label.fontSize = isBoss ? 30 : 25;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.color = isSelectable
                ? new Color(0.10f, 0.10f, 0.10f, 1f)
                : new Color(0.32f, 0.28f, 0.24f, 0.78f);
            label.text = FormatNodeLabel(node, isCurrent);

            Button button = frameGo.GetComponent<Button>();
            button.targetGraphic = fillImg;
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

        private Color ResolveNodeFillColor(MapNode node, bool isSelectable)
        {
            if (node.isVisited)
            {
                return visitedNodeColor;
            }

            if (!isSelectable)
            {
                return lockedNodeColor;
            }

            switch (node.nodeType)
            {
                case MapNodeType.Chest: return chestSelectableColor;
                case MapNodeType.Rest: return restSelectableColor;
                case MapNodeType.Boss: return bossSelectableColor;
                default: return combatSelectableColor;
            }
        }

        private static string FormatNodeLabel(MapNode node, bool isCurrent)
        {
            string prefix = node.isVisited ? (isCurrent ? "[BURADASIN]\n" : "[GEÇİLDİ]\n") : string.Empty;

            switch (node.nodeType)
            {
                case MapNodeType.Combat:
                {
                    string enemyName = node.assignedEnemy != null ? node.assignedEnemy.enemyName : "Düşman";
                    return $"{prefix}SAVAŞ\n{enemyName}";
                }

                case MapNodeType.Chest:
                    return $"{prefix}SANDIK\nYeni Kanji";

                case MapNodeType.Rest:
                    return $"{prefix}DİNLEN\n+35 HP";

                case MapNodeType.Boss:
                {
                    string bossName = node.assignedEnemy != null ? node.assignedEnemy.enemyName : "Patron";
                    return $"{prefix}BOSS\n{bossName}";
                }

                default:
                    return node.nodeType.ToString();
            }
        }

        private void ClearSpawned()
        {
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
