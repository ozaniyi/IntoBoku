using System;
using System.Collections.Generic;
using Game.Combat;

namespace Game.Map
{
    /// <summary>
    /// Enemy pool passed to MapGenerator so each row assigns the appropriate enemy archetype.
    /// </summary>
    [Serializable]
    public struct MapEnemyPool
    {
        public EnemyData fastEnemy;     // Mürekkep Gölgesi
        public EnemyData armoredEnemy;  // Zırhlı Samuray
        public EnemyData heavyEnemy;    // Kızıl Oni
        public EnemyData bossEnemy;     // Karanlık Şogun
    }

    /// <summary>
    /// Pure C# generator for a 6-row (Row 0..Row 5) vertical roguelike node graph
    /// with guaranteed reachability (no orphans, no dead ends).
    /// </summary>
    public static class MapGenerator
    {
        public const int TotalRows = 6;

        public static List<MapNode> Generate(MapEnemyPool pool, int? seed = null)
        {
            Random rng = seed.HasValue ? new Random(seed.Value) : new Random();
            List<MapNode> allNodes = new List<MapNode>();
            List<MapNode>[] rows = new List<MapNode>[TotalRows];
            int nextId = 0;

            for (int r = 0; r < TotalRows; r++)
            {
                rows[r] = BuildRow(r, pool, rng, ref nextId);
                allNodes.AddRange(rows[r]);
            }

            // Connect each row r to row r + 1 cleanly (no dead ends, no orphans)
            for (int r = 0; r < TotalRows - 1; r++)
            {
                ConnectRows(rows[r], rows[r + 1], rng);
            }

            return allNodes;
        }

        private static List<MapNode> BuildRow(int row, MapEnemyPool pool, Random rng, ref int nextId)
        {
            List<MapNode> rowNodes = new List<MapNode>();

            switch (row)
            {
                case 0:
                {
                    int count = rng.Next(2, 4); // 2 or 3 Combat (Fast)
                    for (int c = 0; c < count; c++)
                    {
                        rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, pool.fastEnemy));
                    }
                    break;
                }

                case 1:
                {
                    int count = rng.Next(2, 4); // 2 or 3: mixed Combat (Fast/Armored) + at least 1 Chest
                    int chestCol = rng.Next(0, count);
                    for (int c = 0; c < count; c++)
                    {
                        if (c == chestCol)
                        {
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Chest));
                        }
                        else
                        {
                            EnemyData enemy = rng.Next(0, 2) == 0 ? pool.fastEnemy : pool.armoredEnemy;
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, enemy));
                        }
                    }
                    break;
                }

                case 2:
                {
                    int count = rng.Next(2, 4); // 2 or 3: Combat (Armored/Heavy) + at least 1 Rest
                    int restCol = rng.Next(0, count);
                    for (int c = 0; c < count; c++)
                    {
                        if (c == restCol)
                        {
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Rest));
                        }
                        else
                        {
                            EnemyData enemy = rng.Next(0, 2) == 0 ? pool.armoredEnemy : pool.heavyEnemy;
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, enemy));
                        }
                    }
                    break;
                }

                case 3:
                {
                    int count = rng.Next(2, 4); // 2 or 3: Combat (Heavy/Armored) + at least 1 Chest
                    int chestCol = rng.Next(0, count);
                    for (int c = 0; c < count; c++)
                    {
                        if (c == chestCol)
                        {
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Chest));
                        }
                        else
                        {
                            EnemyData enemy = rng.Next(0, 2) == 0 ? pool.heavyEnemy : pool.armoredEnemy;
                            rowNodes.Add(new MapNode(nextId++, row, c, MapNodeType.Combat, enemy));
                        }
                    }
                    break;
                }

                case 4:
                {
                    // 2 nodes: 1 Rest + 1 Combat (Heavy), randomized order
                    bool restFirst = rng.Next(0, 2) == 0;
                    rowNodes.Add(restFirst
                        ? new MapNode(nextId++, row, 0, MapNodeType.Rest)
                        : new MapNode(nextId++, row, 0, MapNodeType.Combat, pool.heavyEnemy));
                    rowNodes.Add(restFirst
                        ? new MapNode(nextId++, row, 1, MapNodeType.Combat, pool.heavyEnemy)
                        : new MapNode(nextId++, row, 1, MapNodeType.Rest));
                    break;
                }

                case 5:
                default:
                {
                    // Single Boss node
                    rowNodes.Add(new MapNode(nextId++, row, 0, MapNodeType.Boss, pool.bossEnemy));
                    break;
                }
            }

            return rowNodes;
        }

        private static void ConnectRows(List<MapNode> currentRow, List<MapNode> nextRow, Random rng)
        {
            int currCount = currentRow.Count;
            int nextCount = nextRow.Count;

            if (currCount == 0 || nextCount == 0)
            {
                return;
            }

            // If nextRow has only 1 node (e.g., Boss), every node in currentRow connects directly to it.
            if (nextCount == 1)
            {
                int targetId = nextRow[0].id;
                for (int i = 0; i < currCount; i++)
                {
                    AddUniqueEdge(currentRow[i], targetId);
                }

                return;
            }

            bool[] hasIncoming = new bool[nextCount];

            // 1. Primary nearest-column connection for each current node (guarantees no dead ends)
            for (int c = 0; c < currCount; c++)
            {
                float norm = currCount > 1 ? (float)c / (currCount - 1) : 0.5f;
                int primaryTarget = (int)Math.Round(norm * (nextCount - 1));
                primaryTarget = Math.Max(0, Math.Min(nextCount - 1, primaryTarget));

                AddUniqueEdge(currentRow[c], nextRow[primaryTarget].id);
                hasIncoming[primaryTarget] = true;

                // Optional secondary adjacent branch for tactical choice (avoid far criss-crosses)
                if (rng.NextDouble() < 0.45)
                {
                    int delta = rng.Next(0, 2) == 0 ? -1 : 1;
                    int altTarget = primaryTarget + delta;
                    if (altTarget >= 0 && altTarget < nextCount)
                    {
                        AddUniqueEdge(currentRow[c], nextRow[altTarget].id);
                        hasIncoming[altTarget] = true;
                    }
                }
            }

            // 2. Orphan repair: ensure every node in nextRow has at least 1 incoming connection
            for (int n = 0; n < nextCount; n++)
            {
                if (hasIncoming[n])
                {
                    continue;
                }

                float normNext = nextCount > 1 ? (float)n / (nextCount - 1) : 0.5f;
                int closestCurr = (int)Math.Round(normNext * (currCount - 1));
                closestCurr = Math.Max(0, Math.Min(currCount - 1, closestCurr));

                AddUniqueEdge(currentRow[closestCurr], nextRow[n].id);
                hasIncoming[n] = true;
            }
        }

        private static void AddUniqueEdge(MapNode from, int targetId)
        {
            if (!from.nextNodeIds.Contains(targetId))
            {
                from.nextNodeIds.Add(targetId);
            }
        }
    }
}
