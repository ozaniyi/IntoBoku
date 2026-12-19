using System;
using System.Collections.Generic;
using Game.Combat;

namespace Game.Map
{
    /// <summary>
    /// Enemy pool passed to MapGenerator so each floor assigns appropriate archetypes.
    /// </summary>
    [Serializable]
    public struct MapEnemyPool
    {
        public EnemyData fastEnemy;     // Mürekkep Gölgesi
        public EnemyData armoredEnemy;  // Zırhlı Samuray
        public EnemyData ritualEnemy;   // Gölge Rahip
        public EnemyData shinobiEnemy;  // Gölge Shinobi
        public EnemyData ironMonkEnemy; // Demir Keşiş
        public EnemyData heavyEnemy;    // Kızıl Oni
        public EnemyData bossEnemy;     // Karanlık Şogun
    }

    /// <summary>
    /// Pure C# generator for a 9-floor (Row 0..Row 8) vertical roguelike node graph
    /// with branching Elite combats (Floors 4-7), Shrines, Chests, Campfires, and Floor 9 Boss.
    /// </summary>
    public static class MapGenerator
    {
        public const int TotalRows = 9;
        public const int TotalFloors = TotalRows;

        public static List<MapNode> Generate(MapEnemyPool pool, int? seed = null)
        {
            Random rng = seed.HasValue ? new Random(seed.Value) : new Random();
            List<MapNode> allNodes = new List<MapNode>();
            List<MapNode>[] rows = new List<MapNode>[TotalRows];
            int nextId = 0;

            bool secondEliteOnRow5 = rng.Next(0, 2) == 0;

            for (int r = 0; r < TotalRows; r++)
            {
                rows[r] = BuildRow(r, pool, rng, secondEliteOnRow5, ref nextId);
                allNodes.AddRange(rows[r]);
            }

            // Inject 1 or 2 Shrine (Event) nodes into middle floors (Rows 1..6 / Kat 2..7)
            // without replacing Row 0, Row 7 prep, Boss, Elite, Chest, or Rest nodes.
            InjectMiddleFloorShrines(rows, rng);

            // Inject 1 Merchant (Gezgin Tüccar) node into mid-late floors (Rows 3..6 / Kat 4..7)
            InjectMidLateMerchant(rows, rng);

            // Connect each row r to row r + 1 cleanly (no dead ends, no orphans)
            for (int r = 0; r < TotalRows - 1; r++)
            {
                ConnectRows(rows[r], rows[r + 1], rng);
            }

            return allNodes;
        }

        private static void InjectMidLateMerchant(List<MapNode>[] rows, Random rng)
        {
            List<int> candidateRows = new List<int> { 3, 4, 5, 6 }; // Kat 4..7
            for (int i = candidateRows.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                int tmp = candidateRows[i];
                candidateRows[i] = candidateRows[j];
                candidateRows[j] = tmp;
            }

            for (int i = 0; i < candidateRows.Count; i++)
            {
                List<MapNode> rowNodes = rows[candidateRows[i]];
                List<MapNode> combatNodes = new List<MapNode>();
                for (int n = 0; n < rowNodes.Count; n++)
                {
                    if (rowNodes[n].nodeType == MapNodeType.Combat)
                    {
                        combatNodes.Add(rowNodes[n]);
                    }
                }

                if (combatNodes.Count > 0)
                {
                    MapNode chosen = combatNodes[rng.Next(0, combatNodes.Count)];
                    chosen.nodeType = MapNodeType.Merchant;
                    chosen.assignedEnemy = null;
                    return;
                }
            }
        }

        private static void InjectMiddleFloorShrines(List<MapNode>[] rows, Random rng)
        {
            List<int> candidateRows = new List<int> { 1, 2, 3, 4, 5, 6 };
            for (int i = candidateRows.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                int tmp = candidateRows[i];
                candidateRows[i] = candidateRows[j];
                candidateRows[j] = tmp;
            }

            int targetShrines = rng.Next(1, 3); // 1 or 2 Shrines per run
            int placed = 0;

            for (int i = 0; i < candidateRows.Count && placed < targetShrines; i++)
            {
                List<MapNode> rowNodes = rows[candidateRows[i]];
                List<MapNode> combatNodes = new List<MapNode>();
                for (int n = 0; n < rowNodes.Count; n++)
                {
                    if (rowNodes[n].nodeType == MapNodeType.Combat)
                    {
                        combatNodes.Add(rowNodes[n]);
                    }
                }

                if (combatNodes.Count > 0)
                {
                    MapNode chosen = combatNodes[rng.Next(0, combatNodes.Count)];
                    chosen.nodeType = MapNodeType.Shrine;
                    chosen.assignedEnemy = null;
                    placed++;
                }
            }
        }

        private static List<MapNode> BuildRow(int row, MapEnemyPool pool, Random rng, bool secondEliteOnRow5, ref int nextId)
        {
            List<MapNode> rowNodes = new List<MapNode>();

            switch (row)
            {
                case 0: // Kat 1: Starting Normal Combat (Mürekkep Gölgesi)
                {
                    int count = rng.Next(2, 4);
                    for (int c = 0; c < count; c++)
                    {
                        rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, pool.fastEnemy));
                    }
                    break;
                }

                case 1: // Kat 2: Combat (Fast/Armored/Ritual) + 1 Chest
                {
                    int count = rng.Next(2, 4);
                    int chestCol = rng.Next(0, count);
                    for (int c = 0; c < count; c++)
                    {
                        if (c == chestCol)
                        {
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Chest));
                        }
                        else
                        {
                            EnemyData enemy = PickFrom(rng, pool.fastEnemy, pool.armoredEnemy, pool.ritualEnemy);
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, enemy));
                        }
                    }
                    break;
                }

                case 2: // Kat 3: Combat (Armored/Ritual/Shinobi) + 1 Campfire
                {
                    int count = rng.Next(2, 4);
                    int restCol = rng.Next(0, count);
                    for (int c = 0; c < count; c++)
                    {
                        if (c == restCol)
                        {
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Rest));
                        }
                        else
                        {
                            EnemyData enemy = PickFrom(rng, pool.armoredEnemy, pool.ritualEnemy, pool.shinobiEnemy);
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, enemy));
                        }
                    }
                    break;
                }

                case 3: // Kat 4: Branching Elite Combat (1) + Normal Combats (Kat 4-7 Elite window)
                {
                    int count = rng.Next(2, 4);
                    int eliteCol = rng.Next(0, count);
                    for (int c = 0; c < count; c++)
                    {
                        if (c == eliteCol)
                        {
                            EnemyData eliteEnemy = PickFrom(rng, pool.armoredEnemy, pool.ritualEnemy, pool.shinobiEnemy, pool.ironMonkEnemy, pool.heavyEnemy);
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Elite, eliteEnemy));
                        }
                        else
                        {
                            EnemyData enemy = PickFrom(rng, pool.armoredEnemy, pool.ritualEnemy, pool.shinobiEnemy, pool.ironMonkEnemy, pool.heavyEnemy);
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, enemy));
                        }
                    }
                    break;
                }

                case 4: // Kat 5: Combat (Shinobi/Ritual/Heavy) + 1 Chest
                {
                    int count = rng.Next(2, 4);
                    int chestCol = rng.Next(0, count);
                    for (int c = 0; c < count; c++)
                    {
                        if (c == chestCol)
                        {
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Chest));
                        }
                        else
                        {
                            EnemyData enemy = PickFrom(rng, pool.shinobiEnemy, pool.ritualEnemy, pool.ironMonkEnemy, pool.heavyEnemy);
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, enemy));
                        }
                    }
                    break;
                }

                case 5: // Kat 6: Campfire + Combat (or optional 2nd branching Elite)
                {
                    int count = rng.Next(2, 4);
                    int specialCol = rng.Next(0, count);
                    for (int c = 0; c < count; c++)
                    {
                        if (c == specialCol)
                        {
                            if (secondEliteOnRow5)
                            {
                                EnemyData eliteEnemy = PickFrom(rng, pool.heavyEnemy, pool.ironMonkEnemy, pool.shinobiEnemy, pool.ritualEnemy, pool.armoredEnemy);
                                rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Elite, eliteEnemy));
                            }
                            else
                            {
                                rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Rest));
                            }
                        }
                        else
                        {
                            EnemyData enemy = PickFrom(rng, pool.shinobiEnemy, pool.ironMonkEnemy, pool.heavyEnemy, pool.ritualEnemy);
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, enemy));
                        }
                    }
                    break;
                }

                case 6: // Kat 7: Late Combat (Heavy/Shinobi/Ritual) + Campfire or Chest
                {
                    int count = rng.Next(2, 4);
                    int specialCol = rng.Next(0, count);
                    for (int c = 0; c < count; c++)
                    {
                        if (c == specialCol)
                        {
                            rowNodes.Add(new MapNode(nextId++, row, c, secondEliteOnRow5 ? MapNodeType.Rest : MapNodeType.Chest));
                        }
                        else
                        {
                            EnemyData enemy = PickFrom(rng, pool.heavyEnemy, pool.ironMonkEnemy, pool.shinobiEnemy, pool.ritualEnemy);
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, enemy));
                        }
                    }
                    break;
                }

                case 7: // Kat 8: Pre-Boss Preparation (guaranteed Campfire + Chest/Combat)
                {
                    bool restFirst = rng.Next(0, 2) == 0;
                    MapNodeType otherType = rng.Next(0, 2) == 0 ? MapNodeType.Chest : MapNodeType.Combat;
                    EnemyData prepEnemy = otherType == MapNodeType.Combat
                        ? PickFrom(rng, pool.heavyEnemy, pool.ironMonkEnemy, pool.shinobiEnemy)
                        : null;

                    rowNodes.Add(restFirst
                        ? new MapNode(nextId++, row, 0, MapNodeType.Rest)
                        : new MapNode(nextId++, row, 0, otherType, prepEnemy));
                    rowNodes.Add(restFirst
                        ? new MapNode(nextId++, row, 1, otherType, prepEnemy)
                        : new MapNode(nextId++, row, 1, MapNodeType.Rest));
                    break;
                }

                case 8: // Kat 9: Final Boss (Karanlık Şogun)
                default:
                {
                    rowNodes.Add(new MapNode(nextId++, row, 0, MapNodeType.Boss, pool.bossEnemy));
                    break;
                }
            }

            return rowNodes;
        }

        private static EnemyData PickFrom(Random rng, params EnemyData[] options)
        {
            List<EnemyData> valid = new List<EnemyData>();
            for (int i = 0; i < options.Length; i++)
            {
                if (options[i] != null) valid.Add(options[i]);
            }

            if (valid.Count == 0) return null;
            return valid[rng.Next(0, valid.Count)];
        }

        private static void ConnectRows(List<MapNode> currentRow, List<MapNode> nextRow, Random rng)
        {
            int currCount = currentRow.Count;
            int nextCount = nextRow.Count;

            if (currCount == 0 || nextCount == 0)
            {
                return;
            }

            if (nextCount == 1)
            {
                int targetId = nextRow[0].id;
                for (int i = 0; i < currCount; i++)
                {
                    AddUniqueConnection(currentRow[i], targetId);
                }
                return;
            }

            bool[] hasIncoming = new bool[nextCount];

            for (int i = 0; i < currCount; i++)
            {
                float normalized = currCount == 1 ? 0.5f : (float)i / (currCount - 1);
                int nearest = (int)Math.Round(normalized * (nextCount - 1));
                nearest = Math.Max(0, Math.Min(nextCount - 1, nearest));

                AddUniqueConnection(currentRow[i], nextRow[nearest].id);
                hasIncoming[nearest] = true;

                if (rng.Next(0, 100) < 60)
                {
                    int neighbor = nearest + (rng.Next(0, 2) == 0 ? -1 : 1);
                    if (neighbor >= 0 && neighbor < nextCount)
                    {
                        AddUniqueConnection(currentRow[i], nextRow[neighbor].id);
                        hasIncoming[neighbor] = true;
                    }
                }
            }

            for (int j = 0; j < nextCount; j++)
            {
                if (!hasIncoming[j])
                {
                    float normalized = nextCount == 1 ? 0.5f : (float)j / (nextCount - 1);
                    int nearestSource = (int)Math.Round(normalized * (currCount - 1));
                    nearestSource = Math.Max(0, Math.Min(currCount - 1, nearestSource));
                    AddUniqueConnection(currentRow[nearestSource], nextRow[j].id);
                }
            }
        }

        private static void AddUniqueConnection(MapNode from, int targetId)
        {
            if (!from.nextNodeIds.Contains(targetId))
            {
                from.nextNodeIds.Add(targetId);
            }
        }
    }
}
