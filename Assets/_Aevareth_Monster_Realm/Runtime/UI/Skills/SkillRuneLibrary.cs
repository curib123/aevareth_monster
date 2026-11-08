using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Sprite-only training lookup. Does not load battle prefabs or their sound dependencies.</summary>
    public sealed class SkillRuneLibrary : ScriptableObject
    {
        [SerializeField] private string[] _ids = Array.Empty<string>();
        [SerializeField] private Sprite[] _sprites = Array.Empty<Sprite>();

        public Sprite Find(string skillId)
        {
            for (int i = 0; i < _ids.Length && i < _sprites.Length; i++)
                if (string.Equals(_ids[i], skillId, StringComparison.Ordinal)) return _sprites[i];
#if UNITY_EDITOR
            if (Aevareth.Adventure.BattleSkills.LightningStrikeTestSession &&
                skillId == "electric-lightning-strike")
                return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Skills/rune_electric-lightning-strike.png");
#endif
#if AEVARETH_ANDROID_CHEAT_TEST
            if (Aevareth.Adventure.BattleSkills.LightningStrikeTestSession &&
                skillId == "electric-lightning-strike")
                return Resources.Load<Sprite>("AevarethTestData/rune_electric-lightning-strike");
#endif
            return null;
        }

        public void Configure(BattleSkillPresentation[] presentations)
        {
            if (presentations == null) throw new ArgumentNullException(nameof(presentations));
            _ids = new string[presentations.Length]; _sprites = new Sprite[presentations.Length];
            for (int i = 0; i < presentations.Length; i++)
            {
                if (presentations[i] == null || presentations[i].Artwork == null)
                    throw new ArgumentException("Every skill needs a rune sprite.", nameof(presentations));
                _ids[i] = presentations[i].SkillId; _sprites[i] = presentations[i].Artwork;
            }
        }
    }
}
