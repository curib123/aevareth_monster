using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public static class Elements
    {
        public static IReadOnlyList<MapElement> All { get; } = Array.AsReadOnly(new[]
        {
            MapElement.Grass, MapElement.Water, MapElement.Fire, MapElement.Air, MapElement.Electric,
            MapElement.Ice, MapElement.Light, MapElement.Dark, MapElement.Poison, MapElement.Psychic
        });

        public static string DisplayName(MapElement element) => element == MapElement.Grass ? "Land" : element.ToString();
        public static bool IsValid(MapElement element) => (int)element >= 0 && (int)element < All.Count;
        public static int EffectivenessPercent(MapElement attacker, MapElement defender)
        {
            if (!IsValid(attacker) || !IsValid(defender)) throw new ArgumentOutOfRangeException(nameof(attacker));
            var rules=GameBalance.Current;
            if (attacker == defender) return rules.NeutralPercent;
            return Strong(attacker, defender) ? rules.StrongPercent : Strong(defender, attacker) ? rules.WeakPercent : rules.NeutralPercent;
        }

        internal static bool Strong(MapElement a, MapElement d)
        {
            switch (a)
            {
                case MapElement.Grass: return d == MapElement.Water || d == MapElement.Electric;
                case MapElement.Water: return d == MapElement.Fire || d == MapElement.Poison;
                case MapElement.Fire: return d == MapElement.Grass || d == MapElement.Ice;
                case MapElement.Air: return d == MapElement.Grass || d == MapElement.Poison;
                case MapElement.Electric: return d == MapElement.Water || d == MapElement.Air;
                case MapElement.Ice: return d == MapElement.Air || d == MapElement.Psychic;
                case MapElement.Light: return d == MapElement.Dark || d == MapElement.Ice;
                case MapElement.Dark: return d == MapElement.Psychic || d == MapElement.Electric;
                case MapElement.Poison: return d == MapElement.Light || d == MapElement.Dark;
                case MapElement.Psychic: return d == MapElement.Poison || d == MapElement.Light;
                default: return false;
            }
        }
    }
}
