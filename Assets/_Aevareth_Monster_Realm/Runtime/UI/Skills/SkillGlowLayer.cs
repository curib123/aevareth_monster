using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Presentation only: per-vertex data for an elemental glow layer ("Aevareth/UI/Skill Elemental Glow"). It writes the
    /// current frame's UV rectangle (so halo taps never read a neighbouring atlas cell) and the battle presentation clock
    /// (so the elemental motion pauses, holds and rewinds with the cast instead of running on its own timer). One shared
    /// material per skill; nothing is instanced and nothing is allocated per frame.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class SkillGlowLayer : BaseMeshEffect
    {
        private const AdditionalCanvasShaderChannels Channels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
        private float _clock;
        private bool _warned;

        /// <summary>Cast seconds sent to the shader (frozen at zero for Reduced Motion and Reduced Flash).</summary>
        public float Clock => _clock;

        public void SetClock(float seconds)
        {
            seconds = float.IsNaN(seconds) || float.IsInfinity(seconds) ? 0f : Mathf.Max(0f, seconds);
            if (Mathf.Abs(seconds - _clock) < .0005f) return;
            _clock = seconds;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        /// <summary>True when the hosting canvas carries the glow data. Otherwise the layer stays hidden rather than drawing a wrong halo.</summary>
        public bool CanRender
        {
            get
            {
                var canvas = graphic != null ? graphic.canvas : null;
                if (canvas == null) return false;
                if ((canvas.additionalShaderChannels & Channels) == Channels) return true;
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning("Enable TexCoord1 and TexCoord2 on the canvas hosting skill casts to show elemental glow layers.", this);
                }
                return false;
            }
        }

        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive() || vertices.currentVertCount == 0) return;
            var image = graphic as Image;
            Sprite sprite = image != null ? image.overrideSprite : null;
            Vector4 frame = sprite != null ? DataUtility.GetOuterUV(sprite) : new Vector4(0f, 0f, 1f, 1f);
            var clock = new Vector4(_clock, 0f, 0f, 0f);
            var vertex = new UIVertex();
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                vertex.uv1 = frame;
                vertex.uv2 = clock;
                vertices.SetUIVertex(vertex, i);
            }
        }
    }
}
