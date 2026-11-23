using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aevareth.Adventure
{
    public static class Elements
    {
        private const string EffectivenessPath = "Aevareth/Adventure/ElementEffectiveness";
        private static int[,] _effectiveness;

        [Serializable]
        private sealed class EffectivenessConfiguration
        {
            public string system;
            public int version, advantagePercent, disadvantagePercent, neutralPercent;
            public EffectivenessRow[] elements;
        }

        [Serializable]
        private sealed class EffectivenessRow
        {
            public string element;
            public string[] advantage, disadvantage, neutral;
        }

        public static IReadOnlyList<MapElement> All { get; } = Array.AsReadOnly(new[]
        {
            MapElement.Grass, MapElement.Water, MapElement.Fire, MapElement.Air, MapElement.Electric,
            MapElement.Ice, MapElement.Light, MapElement.Dark, MapElement.Poison, MapElement.Psychic,
            MapElement.Land, MapElement.Dragonic, MapElement.Mythic,
            MapElement.Metal, MapElement.Crystal, MapElement.Wood, MapElement.Glass, MapElement.Hybrid, MapElement.Tech
        });

        public static string DisplayName(MapElement element) => element.ToString();
        public static string AssetKey(MapElement element)
        {
            if (!IsValid(element)) throw new ArgumentOutOfRangeException(nameof(element));
            return element == MapElement.Grass ? "land" : element == MapElement.Land ? "terra" : element.ToString().ToLowerInvariant();
        }
        public static bool IsValid(MapElement element) => (int)element >= 0 && (int)element < All.Count;
        public static int EffectivenessPercent(MapElement attacker, MapElement defender)
        {
            if (!IsValid(attacker)) throw new ArgumentOutOfRangeException(nameof(attacker));
            if (!IsValid(defender)) throw new ArgumentOutOfRangeException(nameof(defender));
            if (_effectiveness == null) _effectiveness = LoadEffectiveness();
            return _effectiveness[(int)attacker, (int)defender];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEffectiveness() => _effectiveness = null;

        private static int[,] LoadEffectiveness()
        {
            TextAsset asset = Resources.Load<TextAsset>(EffectivenessPath);
            if (asset == null) throw new InvalidOperationException("Missing elemental effectiveness configuration: " + EffectivenessPath);
            return ParseEffectiveness(asset.text);
        }

        private static int[,] ParseEffectiveness(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("Missing elemental effectiveness configuration data.");
            EffectivenessConfiguration config;
            try { config = JsonUtility.FromJson<EffectivenessConfiguration>(text); }
            catch (Exception error) { throw new InvalidOperationException("Invalid elemental effectiveness configuration.", error); }
            if (config == null || config.system != "AevarethElementEffectiveness" || config.version != 1 ||
                config.neutralPercent != 100 || config.advantagePercent <= 100 || config.advantagePercent > 200 ||
                config.disadvantagePercent <= 0 || config.disadvantagePercent >= 100 ||
                config.elements == null || config.elements.Length != All.Count)
                throw new InvalidOperationException("Invalid elemental effectiveness configuration header.");

            var table = new int[All.Count, All.Count];
            var seenRows = new bool[All.Count];
            foreach (var row in config.elements)
            {
                if (row == null) throw new InvalidOperationException("Elemental effectiveness contains an empty row.");
                int attacker = ElementIndex(row.element);
                if (seenRows[attacker]) throw new InvalidOperationException("Duplicate elemental effectiveness row: " + row.element);
                seenRows[attacker] = true;
                var seenTargets = new bool[All.Count];
                FillRow(table, attacker, seenTargets, row.advantage, config.advantagePercent);
                FillRow(table, attacker, seenTargets, row.disadvantage, config.disadvantagePercent);
                FillRow(table, attacker, seenTargets, row.neutral, config.neutralPercent);
                for (int defender = 0; defender < All.Count; defender++)
                    if (!seenTargets[defender]) throw new InvalidOperationException("Missing elemental matchup: " + row.element + " -> " + All[defender]);
            }
            return table;
        }

        private static void FillRow(int[,] table, int attacker, bool[] seenTargets, string[] targets, int percent)
        {
            if (targets == null)
                throw new InvalidOperationException("Elemental effectiveness has an incomplete matchup category.");
            foreach (string name in targets)
            {
                int defender = ElementIndex(name);
                if (seenTargets[defender]) throw new InvalidOperationException("Duplicate elemental matchup: " + name);
                seenTargets[defender] = true;
                table[attacker, defender] = percent;
            }
        }

        private static int ElementIndex(string name)
        {
            foreach (MapElement element in All)
                if (string.Equals(DisplayName(element), name, StringComparison.Ordinal)) return (int)element;
            throw new InvalidOperationException("Unknown elemental effectiveness element: " + name);
        }
    }
}
