using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Bounded native UI rune rings, compass rays and rising elemental sparks.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WorldUnlockGraphic : MaskableGraphic
    {
        private float _progress, _light, _ripple;
        private bool _still, _reducedFlash;

        public void SetFrame(float progress, float light, float ripple, bool still, bool reducedFlash)
        {
            if (_still == still && still && _reducedFlash == reducedFlash && Mathf.Approximately(_light, light)) return;
            _progress = progress;
            _light = light;
            _ripple = ripple;
            _still = still;
            _reducedFlash = reducedFlash;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 center = rectTransform.rect.center;
            float drawIn = _still ? 1f : Ease(0f, .24f, _progress);
            float release = _still ? 1f : Ease(.24f, .64f, _progress);
            float rotation = _still ? 0f : .47f * drawIn + .26f * release;
            float radius = Mathf.Lerp(18f, 0f, drawIn) + 13f * release;
            Color gold = new Color(1f, .83f, .43f, .85f);
            Color element = color;

            Color halo = element;
            halo.a = Mathf.Lerp(.07f, .25f, _light);
            Ring(mesh, center, 322f, 5f, 0f, halo);
            Ring(mesh, center, 240f + radius, 3.5f, 0f, gold);
            Ring(mesh, center, 257f + radius, 2f, rotation, gold);
            Ring(mesh, center, 280f + radius, 1.5f, -rotation, element);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f + rotation;
                Vector2 ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 side = new Vector2(-ray.y, ray.x);
                float orbit = 291f + radius;
                float width = Mathf.Lerp(3f, 6f, _light);
                Quad(mesh, center + ray * (orbit - 8f), center + ray * orbit - side * width,
                    center + ray * (orbit + 10f), center + ray * orbit + side * width, gold);
            }
            if (_still) return;

            if (!_reducedFlash && _ripple > 0f)
            {
                Color wave = Color.Lerp(element, gold, .4f);
                wave.a = .30f * _ripple;
                Ring(mesh, center, Mathf.Lerp(250f, 342f, Ease(.24f, .48f, _progress)), 2.4f, 0f, wave);
            }
            float sparks = Ease(.16f, .36f, _progress) * (1f - Ease(.73f, .96f, _progress));
            if (sparks <= 0f) return;
            for (int i = 0; i < 22; i++)
            {
                float t = Mathf.Repeat(_progress * 1.18f + i * .371f, 1f);
                float angle = i * 2.399963f + rotation * .25f;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = center + direction * (250f + t * 88f);
                Color tint = Color.Lerp(gold, element, (i % 3) / 2f);
                tint.a = Mathf.Sin(Mathf.PI * t) * sparks * (_reducedFlash ? .16f : .4f);
                float size = 2f + i % 3;
                Quad(mesh, point + Vector2.up * size, point + Vector2.right * size,
                    point - Vector2.up * size, point - Vector2.right * size, tint);
            }
        }

        private static float Ease(float start, float end, float progress) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, progress));

        private static void Ring(VertexHelper mesh,Vector2 center,float radius,float width,float rotation,Color tint)
        {
            for(int i=0;i<96;i++)
            {
                float a=i*Mathf.PI*2/96+rotation,b=(i+1)*Mathf.PI*2/96+rotation;
                Vector2 x=new Vector2(Mathf.Cos(a),Mathf.Sin(a)),y=new Vector2(Mathf.Cos(b),Mathf.Sin(b));
                Quad(mesh,center+x*(radius-width),center+x*(radius+width),center+y*(radius+width),center+y*(radius-width),tint);
            }
        }
        private static void Quad(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
        {
            int start=mesh.currentVertCount;
            mesh.AddVert(a,tint,Vector2.zero); mesh.AddVert(b,tint,Vector2.zero);
            mesh.AddVert(c,tint,Vector2.zero); mesh.AddVert(d,tint,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2); mesh.AddTriangle(start,start+2,start+3);
        }
    }
}
