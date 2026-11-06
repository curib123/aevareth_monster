using UnityEngine;

namespace Aevareth.UI
{
    [CreateAssetMenu(menuName = "Aevareth/Skills/VFX Quality Profile")]
    public sealed class SkillVfxQualityProfile : ScriptableObject
    {
        [Range(8, 128)] public int ParticleCap = 48;
        [Range(.1f, 1)] public float EmissionScale = .65f;
        [Range(4, 32)] public int TrailPoints = 16;
        public bool AllowGpuGraph;
        [Range(1, 8)] public int DecorativeLayers = 4;
    }
}
