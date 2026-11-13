using System;
using UnityEngine;

namespace Aevareth.UI
{
    public enum MonsterEnergyPattern { Bloom, Thorns, Barrier, Renewal, Purify, Revival, Cinders }

    /// <summary>Editor-owned looks; IDs refer to existing items/skills, never create gameplay definitions.</summary>
    [CreateAssetMenu(menuName = "Aevareth/Skills/Monster Energy Catalog")]
    public sealed class MonsterEnergyCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Style
        {
            public string Id;
            public MonsterEnergyPattern Pattern;
            public Color Primary = Color.white, Secondary = Color.white;
            [Min(.01f)] public float Buildup = .22f, Hold = .32f, Fade = .38f;
            [Range(0f, 1f)] public float Rim = .65f, Aura = .45f;
            [Range(.1f, 3f)] public float Speed = 1f;
            [Range(0f, 6.28f)] public float Phase;
            [Range(0, 20)] public int ActivationParticles = 10;
            [Range(0f, 12f)] public float AmbientRate = 4f;
            public float ParticleRise = .35f;
            public Vector2 ParticleStretch = Vector2.one;
            public Material ParticleMaterial;
            public float Duration => Buildup + Hold + Fade;
        }

        public Style[] Styles = Array.Empty<Style>();
        public Style Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Styles.Length; i++) if (Styles[i] != null && Styles[i].Id == id) return Styles[i];
            return null;
        }
    }
}
