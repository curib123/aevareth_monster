using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldProgress
    {
        public const int FarmCapacity = 3;
        private readonly Dictionary<string, int> _monsterHealth = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly string[] _farmSlots = { "", "", "" };
        private void InitializeSanctuary(IEnumerable<KeyValuePair<string, int>> health, string[] slots)
        {
            if (health != null) foreach (var record in health) _monsterHealth.Add(record.Key, record.Value);
            if (slots != null) Array.Copy(slots, _farmSlots, Math.Min(slots.Length, FarmCapacity));
        }
        public int GetMonsterHp(MonsterDefinition monster)
        {
            if (monster == null) return 0;
            int max = GetMonsterStats(monster).MaxHp;
            return _monsterHealth.TryGetValue(monster.Id, out int hp) ? Math.Max(0, Math.Min(max, hp)) : max;
        }
        public string GetFarmMonster(int slot) => slot >= 0 && slot < FarmCapacity ? _farmSlots[slot] : string.Empty;
        public bool IsResting(string monsterId) => !string.IsNullOrEmpty(monsterId) && Array.IndexOf(_farmSlots, monsterId) >= 0;
        internal void SetMonsterHp(string id, int hp) => _monsterHealth[id] = Math.Max(0, hp);
        internal void SetFarmMonster(int slot, string id) => _farmSlots[slot] = id ?? string.Empty;
        internal string[] CopyFarmSlots() => (string[])_farmSlots.Clone();
        internal IEnumerable<KeyValuePair<string, int>> MonsterHealth => _monsterHealth;
    }
}
