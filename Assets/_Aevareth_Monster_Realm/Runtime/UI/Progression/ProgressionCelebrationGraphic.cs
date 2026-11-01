using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Bounded, texture-free elemental particles and alchemy rings for progression.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ProgressionCelebrationGraphic : MaskableGraphic
    {
        private MapElement _element;
        private float _time;
        private bool _evolution, _still;
        public void SetFrame(MapElement element, float time, bool evolution, bool still)
        {
            if (_still && still && _element == element && _evolution == evolution) return;
            _element=element;_time=Mathf.Clamp01(time);_evolution=evolution;_still=still;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 center=rectTransform.rect.center;
            float fade=_still?1f:Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.18f,_time))*
                (1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.76f,1f,_time)));
            Color tint=MapElementGraphic.ElementColor(_element);tint.a=.58f*fade;
            Color gold=new Color(1f,.82f,.42f,.56f*fade);
            float spin=_still?0:_time*1.8f;
            float growth=_still?1f:Mathf.Lerp(.9f,1f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.4f,_time)));
            Ring(mesh,center,196*growth,2,spin,tint);
            Ring(mesh,center,213*growth,1,-spin,gold);
            for(int i=0;i<10;i++)
            {
                float angle=i*Mathf.PI*.2f+spin;
                Vector2 direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Diamond(mesh,center+direction*(213*growth),6,gold);
            }
            if(_still) return;
            int count=_evolution?30:20;
            for(int i=0;i<count;i++)
            {
                float travel=Mathf.Repeat(_time*(1f+i%3*.12f)+i*.371f,1);
                float angle=i*2.399963f+spin;
                Vector2 direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Vector2 point=center+direction*(130+travel*145);
                Color particle=tint;particle.a=(1-travel)*.82f*fade;
                float size=5+i%4*1.8f;
                Element(mesh,point,size,angle,particle);
            }
        }
        private void Element(VertexHelper mesh,Vector2 point,float size,float angle,Color tint)
        {
            switch(_element)
            {
                case MapElement.Fire:
                    Quad(mesh,point+Vector2.up*size*2.4f,point+Vector2.right*size,point-Vector2.up*size,point-Vector2.right*size,tint);
                    Line(mesh,point-Vector2.up*size,point-Vector2.up*size*3,1,tint);break;
                case MapElement.Water:
                    Ring(mesh,point,size,1.3f,0,tint,12);
                    Line(mesh,point-Vector2.right*size*1.4f-Vector2.up*size*1.7f,point+Vector2.right*size*1.4f-Vector2.up*size*1.7f,1,tint);break;
                case MapElement.Ice:
                    for(int j=0;j<3;j++) { Vector2 ray=Direction(j*Mathf.PI/3)*size*1.5f;Line(mesh,point-ray,point+ray,1.2f,tint); }
                    Diamond(mesh,point,size*.4f,tint);break;
                case MapElement.Grass:
                    if(((int)(angle*10)&1)==0) Quad(mesh,point+new Vector2(-size,-size),point+new Vector2(size,-size),point+new Vector2(size*.65f,size),point+new Vector2(-size*.7f,size*.9f),tint);
                    else { Quad(mesh,point-Vector2.one*size,point+new Vector2(size,-size*.3f),point+Vector2.one*size,point+new Vector2(-size,size*.3f),tint);Line(mesh,point-Vector2.one*size,point+Vector2.one*size,1,new Color(1f,1f,1f,tint.a)); }break;
                case MapElement.Air:
                    for(int j=0;j<10;j++) Line(mesh,point+Direction(j*.5f+angle)*(size*j/8f),point+Direction((j+1)*.5f+angle)*(size*(j+1)/8f),1.2f,tint);break;
                case MapElement.Electric:
                    Line(mesh,point+new Vector2(size,size*2),point+new Vector2(-size*.4f,0),2,tint);
                    Line(mesh,point+new Vector2(-size*.4f,0),point+new Vector2(size*.5f,.1f),2,tint);
                    Line(mesh,point+new Vector2(size*.5f,.1f),point-new Vector2(size,size*2),2,tint);break;
                case MapElement.Light:
                    Line(mesh,point-Vector2.up*size*2,point+Vector2.up*size*2,2,tint);
                    Line(mesh,point-Vector2.right*size,point+Vector2.right*size,2,tint);Diamond(mesh,point,size*.6f,tint);break;
                case MapElement.Dark:
                    for(int j=0;j<10;j++) Line(mesh,point+Direction(j*.45f+angle)*size,point+Direction((j+1)*.45f+angle)*size,2.5f,tint);
                    Diamond(mesh,point-Vector2.up*size*1.8f,size*.4f,tint);break;
                case MapElement.Poison:
                    Ring(mesh,point,size,1.5f,0,tint,10);Ring(mesh,point+new Vector2(size,size)*.9f,size*.5f,1,0,tint,8);
                    Line(mesh,point-Vector2.up*size,point-Vector2.up*size*2.5f,1,tint);break;
                case MapElement.Psychic:
                    Diamond(mesh,point,size*1.3f,tint);Ring(mesh,point,size*1.8f,1,angle,tint,12);break;
            }
        }
        private static Vector2 Direction(float angle)=>new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        private static void Diamond(VertexHelper mesh,Vector2 p,float size,Color tint)=>Quad(mesh,p+Vector2.up*size,p+Vector2.right*size,p-Vector2.up*size,p-Vector2.right*size,tint);
        private static void Ring(VertexHelper mesh,Vector2 p,float radius,float width,float angle,Color tint,int segments=72)
        {
            for(int i=0;i<segments;i++)
            {
                Vector2 a=Direction(i*Mathf.PI*2/segments+angle),b=Direction((i+1)*Mathf.PI*2/segments+angle);
                Quad(mesh,p+a*(radius-width),p+a*(radius+width),p+b*(radius+width),p+b*(radius-width),tint);
            }
        }
        private static void Line(VertexHelper mesh,Vector2 a,Vector2 b,float width,Color tint)
        { Vector2 side=new Vector2(-(b-a).y,(b-a).x).normalized*width;Quad(mesh,a-side,a+side,b+side,b-side,tint); }
        private static void Quad(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
        {
            int start=mesh.currentVertCount;mesh.AddVert(a,tint,Vector2.zero);mesh.AddVert(b,tint,Vector2.zero);mesh.AddVert(c,tint,Vector2.zero);mesh.AddVert(d,tint,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
        }
    }
}
