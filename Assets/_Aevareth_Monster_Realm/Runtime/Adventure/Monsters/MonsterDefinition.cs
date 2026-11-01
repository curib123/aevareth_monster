using UnityEngine;

namespace Aevareth.Adventure
{
    public enum MapElement { Grass = 0, Water = 1, Fire = 2, Air = 3, Electric = 4, Ice = 5, Light = 6, Dark = 7, Poison = 8, Psychic = 9 }

    [CreateAssetMenu(menuName = "Aevareth/Monster", fileName = "Monster")]
    public sealed class MonsterDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        [TextArea(2, 4)] public string FamilyDescription;
        public MapElement Element;
        [Tooltip("Skill IDs in learning order: level 1, then every five levels through level 100.")]
        public string[] SkillProgression = System.Array.Empty<string>();
        public Sprite Front;
        public Sprite Back;
        public Sprite[] EvolutionFront = System.Array.Empty<Sprite>();
        public Sprite[] EvolutionBack = System.Array.Empty<Sprite>();
        public int MaxHp = 60;
        public int Attack = 12;
        public int Defence = 6;
        public int CritPercent = 5;
        public PassiveKind Passive;
        [Range(0,2)] public int Rarity;
        public int GetEvolutionStage(int level) => MonsterGrowth.EvolutionStageForLevel(level, Mathf.Max(1, EvolutionFront?.Length ?? 0));
        public Sprite GetFrontForLevel(int level)
        {
            int index = GetEvolutionStage(level) - 1;
            return EvolutionFront != null && index < EvolutionFront.Length && EvolutionFront[index] != null ? EvolutionFront[index] : Front;
        }
        public Sprite GetBackForLevel(int level)
        {
            int index = GetEvolutionStage(level) - 1;
            return EvolutionBack != null && index < EvolutionBack.Length && EvolutionBack[index] != null ? EvolutionBack[index] : Back != null ? Back : GetFrontForLevel(level);
        }
    }
}
