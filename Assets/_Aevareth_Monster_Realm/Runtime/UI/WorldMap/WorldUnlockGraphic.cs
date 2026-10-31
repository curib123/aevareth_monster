using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Bounded native UI rune rings, compass rays and rising elemental sparks.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WorldUnlockGraphic : MaskableGraphic
    {
        private float _clock, _light;
        private bool _still;
        public void SetFrame(float clock,float light,bool still)
        {
            if (_still == still && still && Mathf.Approximately(_light,light)) return;
            _clock=clock; _light=light; _still=still;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 center=rectTransform.rect.center;
            float rotation=_still?0:_clock*.24f;
            Color gold=new Color(1,.83f,.43f,.85f);
            Color halo=color;
            halo.a=(_still?.20f:(.12f+.08f*Mathf.Sin(_clock*1.4f)))*(.35f+.65f*_light);
            Ring(mesh,center,322,5,0,halo);
            Ring(mesh,center,250,4,0,gold);
            Ring(mesh,center,267,3,rotation,gold);
            Ring(mesh,center,288,1.5f,-rotation,color);
            Ring(mesh,center,309,2,rotation,new Color(.7f,.89f,1,.6f));
            for(int i=0;i<12;i++)
            {
                float angle=i*Mathf.PI/6+rotation;
                Vector2 ray=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Vector2 side=new Vector2(-ray.y,ray.x);
                Quad(mesh,center+ray*279,center+ray*297-side*5,center+ray*315,center+ray*297+side*5,gold);
            }
            if (_still) return;
            for(int i=0;i<28;i++)
            {
                float t=Mathf.Repeat(_clock*.21f+i*.371f,1);
                float angle=i*2.399963f;
                Vector2 point=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(240+t*190);
                Color tint=Color.Lerp(gold,color,(i%3)/2f);
                tint.a=Mathf.Sin(Mathf.PI*t)*(.22f+.48f*_light);
                float size=2.5f+(i%3);
                Quad(mesh,point+Vector2.up*size,point+Vector2.right*size,point-Vector2.up*size,point-Vector2.right*size,tint);
            }
        }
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
