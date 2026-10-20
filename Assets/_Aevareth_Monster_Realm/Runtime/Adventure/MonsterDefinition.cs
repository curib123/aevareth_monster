using UnityEngine;

namespace Aevareth.Adventure
{
    public enum MapElement { Grass, Water, Fire }

    [CreateAssetMenu(menuName = "Aevareth/Monster", fileName = "Monster")]
    public sealed class MonsterDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        public MapElement Element;
        public Sprite Front;
        public Sprite Back;
        public int MaxHp = 60;
        public int Attack = 12;
    }
}
