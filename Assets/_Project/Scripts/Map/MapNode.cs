using System;
using System.Collections.Generic;
using Game.Combat;

namespace Game.Map
{
    /// <summary>
    /// Represents a single selectable room node within a 6-row roguelike run map.
    /// </summary>
    [Serializable]
    public class MapNode
    {
        public int id;
        public int row;
        public int column;
        public MapNodeType nodeType;
        public EnemyData assignedEnemy;
        public List<int> nextNodeIds = new List<int>();
        public bool isVisited;

        public MapNode(int id, int row, int column, MapNodeType nodeType, EnemyData assignedEnemy = null)
        {
            this.id = id;
            this.row = row;
            this.column = column;
            this.nodeType = nodeType;
            this.assignedEnemy = assignedEnemy;
            this.isVisited = false;
        }
    }
}
