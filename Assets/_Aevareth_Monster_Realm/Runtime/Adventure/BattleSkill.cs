using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>A shared skill definition. Per-battle energy belongs to BattleState.</summary>
    public sealed class BattleSkill
    {
        public string Id { get; }
        public string DisplayName { get; }
        public MapElement Element { get; }
        public int EnergyCost { get; }
        public int PowerPercent { get; }

        internal BattleSkill(string id, string displayName, MapElement element, int energyCost, int powerPercent)
        {
            Id = id;
            DisplayName = displayName;
            Element = element;
            EnergyCost = energyCost;
            PowerPercent = powerPercent;
        }
    }

    public static class BattleSkills
    {
        private static readonly IReadOnlyList<BattleSkill> Grass = Create(MapElement.Grass,
            "Leaf Dart", "Vine Lash", "Thorn Volley", "Verdant Surge");
        private static readonly IReadOnlyList<BattleSkill> Water = Create(MapElement.Water,
            "Bubble Shot", "Aqua Burst", "Aqua Slash", "Tidal Wave");
        private static readonly IReadOnlyList<BattleSkill> Fire = Create(MapElement.Fire,
            "Ember Shot", "Flame Burst", "Blazing Claw", "Inferno Wave");

        public static IReadOnlyList<BattleSkill> ForElement(MapElement element)
        {
            switch (element)
            {
                case MapElement.Grass: return Grass;
                case MapElement.Water: return Water;
                case MapElement.Fire: return Fire;
                default: throw new ArgumentOutOfRangeException(nameof(element), element, "Unknown battle element.");
            }
        }

        private static IReadOnlyList<BattleSkill> Create(MapElement element, params string[] names)
        {
            var skills = new BattleSkill[names.Length];
            for (int i = 0; i < skills.Length; i++)
            {
                string id = element.ToString().ToLowerInvariant() + "-" + names[i].ToLowerInvariant().Replace(' ', '-');
                skills[i] = new BattleSkill(id, names[i], element, (i + 1) * 10, 125 + i * 75);
            }
            return Array.AsReadOnly(skills);
        }
    }
}
