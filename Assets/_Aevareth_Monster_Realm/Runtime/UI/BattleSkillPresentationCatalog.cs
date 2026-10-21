using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Presentation-only prefab lookup. Skill rules stay in the battle domain.</summary>
    [CreateAssetMenu(menuName = "Aevareth/Battle Skill Presentation Catalog")]
    public sealed class BattleSkillPresentationCatalog : ScriptableObject
    {
        [SerializeField] private BattleSkillPresentation[] _prefabs = Array.Empty<BattleSkillPresentation>();

        public int Count => _prefabs.Length;

        public BattleSkillPresentation Find(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            for (int i = 0; i < _prefabs.Length; i++)
                if (_prefabs[i] != null && string.Equals(_prefabs[i].SkillId, skillId, StringComparison.Ordinal))
                    return _prefabs[i];
            return null;
        }

        public void Configure(BattleSkillPresentation[] prefabs)
        {
            if (prefabs == null) throw new ArgumentNullException(nameof(prefabs));
            for (int i = 0; i < prefabs.Length; i++)
            {
                if (prefabs[i] == null || string.IsNullOrEmpty(prefabs[i].SkillId))
                    throw new ArgumentException("Every skill presentation needs a prefab and skill ID.", nameof(prefabs));
                for (int j = 0; j < i; j++)
                    if (prefabs[j].SkillId == prefabs[i].SkillId)
                        throw new ArgumentException("Duplicate skill presentation: " + prefabs[i].SkillId, nameof(prefabs));
            }
            _prefabs = (BattleSkillPresentation[])prefabs.Clone();
        }
    }
}
