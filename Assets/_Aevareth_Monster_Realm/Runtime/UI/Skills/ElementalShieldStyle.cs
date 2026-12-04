using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Shared artwork and orbit tuning for all skills of one shield element.</summary>
    public sealed class ElementalShieldStyle : ScriptableObject
    {
        public MapElement Element;
        public Texture2D Master;
        public Color Highlight = Color.cyan;
        [Range(2, 8)] public int PanelCount = 3;
        [Range(1.2f, 8f)] public float Period = 2.88f;
        [Range(.2f, .98f)] public float ArcCoverage = .84f;
        [Range(.04f, .36f)] public float BandWidth = .22f;
        [Range(.08f, .5f)] public float Tilt = .27f;
        [Range(.25f, 1f)] public float Opacity = .90f;
        [Range(0f, 1f)] public float Wave = .68f;
        [Range(.12f, .7f)] public float GatherSeconds = .32f;
        [Range(.2f, .65f)] public float ExpireSeconds = .38f;
        [Tooltip("Horizontal dispersal and vertical drift of the released fragments, as fractions of the orbit radii.")]
        public Vector2 ExitDrift = new Vector2(.38f, -.15f);
        [Range(0, 14)] public int Particles = 8;
        [Range(0f, 1f)] public float Recoil = .55f;
        [Range(-1, 1)] public int SpinDirection = 1;
        public Vector2 UvRadii = new Vector2(.30f, .48f);
    }
}
