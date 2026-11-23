using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Bounded, texture-free elemental particles and alchemy rings for progression.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ProgressionCelebrationGraphic : MaskableGraphic
    {
        internal const float DefaultEvolutionRevealMoment = .52f;
        private MapElement _element;
        private float _time, _evolutionRevealMoment;
        private bool _evolution, _still;
        public void SetFrame(MapElement element, float time, bool evolution, bool still,
            float evolutionRevealMoment = DefaultEvolutionRevealMoment)
        {
            if (_still && still && _element == element && _evolution == evolution) return;
            _element=element;_time=Mathf.Clamp01(time);_evolution=evolution;_still=still;
            _evolutionRevealMoment = Mathf.Clamp(evolutionRevealMoment, .4f, .6f);
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 center=rectTransform.rect.center;
            if (_evolution)
            {
                DrawEvolution(mesh, center);
                return;
            }
            Rect socket = rectTransform.rect;
            float fit = Mathf.Clamp01(Mathf.Min(socket.width, socket.height) / 650f);
            if (fit <= 0f) return;
            float fade=_still?1f:Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.18f,_time))*
                (1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.76f,1f,_time)));
            Color tint=MapElementGraphic.ElementColor(_element);tint.a=.58f*fade;
            Color gold=new Color(1f,.82f,.42f,.56f*fade);
            float spin=_still?0:_time*1.8f;
            float growth=_still?1f:Mathf.Lerp(.9f,1f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.4f,_time)));
            Ring(mesh,center,196*growth*fit,2*fit,spin,tint);
            Ring(mesh,center,213*growth*fit,fit,-spin,gold);
            for(int i=0;i<10;i++)
            {
                float angle=i*Mathf.PI*.2f+spin;
                Vector2 direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Diamond(mesh,center+direction*(213*growth*fit),6*fit,gold);
            }
            if(_still) return;
            for(int i=0;i<20;i++)
            {
                float travel=Mathf.Repeat(_time*(1f+i%3*.12f)+i*.371f,1);
                float angle=i*2.399963f+spin;
                Vector2 direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Vector2 point=center+direction*((130+travel*145)*fit);
                Color particle=tint;particle.a=(1-travel)*.82f*fade;
                float size=(5+i%4*1.8f)*fit;
                Element(mesh,point,size,angle,particle);
            }
        }

        private void DrawEvolution(VertexHelper mesh, Vector2 center)
        {
            Rect socket = rectTransform.rect;
            // The full progression overlay and the smaller result portrait share this effect.
            float fit = Mathf.Clamp01(Mathf.Min(socket.width, socket.height) / 650f);
            if (fit <= 0f) return;
            float reveal = _evolutionRevealMoment;
            float fade = _still ? 1f : Ease(_time, 0f, .19f) * (1f - Ease(_time, reveal + .17f, 1f));
            float gather = _still ? 0f : Ease(_time, .02f, reveal);
            float spread = _still ? 0f : Ease(_time, reveal, .96f);
            float spin = gather * 1.2f + spread * .35f;
            float ringRadius = (196f - gather * 42f + spread * 61f) * fit;
            Color tint = MapElementGraphic.ElementColor(_element);
            tint.a = (.38f + gather * .2f) * fade;
            Color gold = new Color(1f, .82f, .42f, .46f * fade);
            Color glow = tint;
            glow.a = (.11f + gather * .10f) * fade;
            Halo(mesh, center, ringRadius, 37f * fit, glow);
            Ring(mesh, center, ringRadius, 2f * fit, spin, tint);
            Ring(mesh, center, ringRadius + 13f * fit, fit, -spin, gold);
            for (int i = 0; i < 10; i++)
                Diamond(mesh, center + Direction(i * Mathf.PI * .2f + spin) * (ringRadius + 13f * fit), 5f * fit, gold);
            if (_still) return;

            if (!AevarethUiPreferences.ReducedFlash && _time >= reveal && _time < reveal + .29f)
            {
                float sweep = Ease(_time, reveal, reveal + .29f);
                Color edge = Color.Lerp(gold, tint, .4f);
                edge.a = .42f * Mathf.Sin(sweep * Mathf.PI) * fade;
                Ring(mesh, center, Mathf.Lerp(106f, 290f, sweep) * fit, 3f * fit, spin, edge, 48);
            }
            for (int i = 0; i < 24; i++)
            {
                float delay = (i % 5) * .014f;
                float approach = Ease(_time, .04f + delay, reveal);
                float departure = Ease(_time, reveal + delay, .97f);
                float angle = i * 2.399963f + spin + approach * .55f;
                float radius = (188f - approach * 87f + departure * 174f + (i % 3) * 7f) * fit;
                float size = (4.5f + (i % 4) * 1.35f) * fit;
                Color mote = tint;
                mote.a = (.33f + approach * .28f) * (1f - departure * .52f) * fade;
                Element(mesh, center + Direction(angle) * radius, size, angle, mote);
            }
        }

        internal static float Ease(float time, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        private static void Halo(VertexHelper mesh, Vector2 center, float radius, float falloff, Color glow)
        {
            Color clear = new Color(glow.r, glow.g, glow.b, 0f);
            const int segments = 40;
            for (int i = 0; i <= segments; i++)
            {
                Vector2 direction = Direction(i * (Mathf.PI * 2f / segments));
                int first = mesh.currentVertCount;
                mesh.AddVert(center + direction * (radius - falloff), clear, Vector2.zero);
                mesh.AddVert(center + direction * radius, glow, Vector2.zero);
                mesh.AddVert(center + direction * (radius + falloff), clear, Vector2.zero);
                if (i == 0) continue;
                mesh.AddTriangle(first - 3, first - 2, first + 1);
                mesh.AddTriangle(first - 3, first + 1, first);
                mesh.AddTriangle(first - 2, first - 1, first + 2);
                mesh.AddTriangle(first - 2, first + 2, first + 1);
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
                case MapElement.Land:
                    Quad(mesh,point+new Vector2(-size,-size*.5f),point+new Vector2(size,-size*.5f),point+new Vector2(size*.7f,size*.5f),point+new Vector2(-size*.7f,size*.5f),tint);
                    Line(mesh,point-Vector2.right*size,point+Vector2.right*size,1,new Color(1,1,1,tint.a));break;
                case MapElement.Dragonic:
                    for(int claw=0;claw<3;claw++) Line(mesh,point+new Vector2((claw-1)*size,-size),point+new Vector2((claw-1)*size+size*.4f,size*(1.5f-claw*.2f)),1.5f,tint);break;
                case MapElement.Mythic:
                    for(int star=0;star<3;star++) { Vector2 a=point+Direction(star*2.094f+angle)*size*1.6f,b=point+Direction((star+1)*2.094f+angle)*size*1.6f;Line(mesh,a,b,1,tint);Diamond(mesh,a,size*.3f,tint); }break;
                case MapElement.Metal: Ring(mesh,point,size*1.3f,1.5f,angle,tint,6);Line(mesh,point-Vector2.right*size*.7f,point+Vector2.right*size*.7f,1,tint);break;
                case MapElement.Crystal: for(int c=-1;c<=1;c++) Diamond(mesh,point+new Vector2(c*size*.8f,-Mathf.Abs(c)*size*.4f),size*(.7f-Mathf.Abs(c)*.2f),tint);break;
                case MapElement.Wood: Ring(mesh,point,size*1.4f,1,angle,tint,16);Ring(mesh,point,size*.7f,1,angle,tint,12);break;
                case MapElement.Glass: Diamond(mesh,point,size*1.1f,new Color(tint.r,tint.g,tint.b,tint.a*.5f));Line(mesh,point-Vector2.up*size,point+Vector2.up*size,1,tint);break;
                case MapElement.Hybrid: Ring(mesh,point-Vector2.right*size*.45f,size,1,angle,tint,14);Ring(mesh,point+Vector2.right*size*.45f,size,1,-angle,tint,14);break;
                case MapElement.Tech: Ring(mesh,point,size,1,angle,tint,4);for(int n=0;n<3;n++) Line(mesh,point,point+Direction(n*2.094f+angle)*size*1.8f,1,tint);break;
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
