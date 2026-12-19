using UnityEngine;

namespace Game.Relics
{
    /// <summary>
    /// Data-driven passive Relic (Tılsım) definition.
    /// </summary>
    [CreateAssetMenu(fileName = "Relic_New", menuName = "Game/Relic Data")]
    public class RelicData : ScriptableObject
    {
        public RelicId id;
        public string displayName;
        [TextArea(2, 4)]
        public string description;
        public Sprite icon;
    }
}
