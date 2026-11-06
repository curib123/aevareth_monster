using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    public enum ElementalFormation { Petals, Fountain, Eruption, Crystal, Cyclone, Fork, Orbit, Miasma, Eclipse, Radiance }

    /// <summary>Authored visual vocabulary. Never queried by combat rules.</summary>
    [CreateAssetMenu(menuName = "Aevareth/Skills/Elemental VFX Preset")]
    public sealed class ElementalVfxPreset : ScriptableObject
    {
        public MapElement Element;
        public ElementalFormation Formation;
        public Color Primary = Color.white, Secondary = Color.white;
        public Sprite ChargeMask, DeliveryMask, ImpactMask, AftermathMask;
        public Material ParticleMaterial;
        [Range(0, 360)] public float FanAngle = 90;
        public float Spin, Arc, Speed = 90, Gravity, Persistence = .7f;
        public Vector2 Stretch = Vector2.one;
        public AnimationCurve Envelope = AnimationCurve.EaseInOut(0, 0, 1, 1);
    }
}
