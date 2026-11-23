using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Bounded native renderers sampled by the existing presentation clock.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillVfxLayer : MonoBehaviour
    {
        [SerializeField] private SkillVfxRecipe _recipe;
        [SerializeField] private ParticleSystem[] _layers;
        [SerializeField] private TrailRenderer[] _trails;
        [SerializeField] private LineRenderer _ground;
        [SerializeField] private Animator _animator;
        [SerializeField] private RectTransform _accent;
        [SerializeField] private Image _accentArt;
        private ParticleSystem.Particle[] _particles;
        private readonly Vector3[] _ribbon=new Vector3[14];
        private readonly Vector3[] _ring=new Vector3[48];
        private RectTransform _rect;
        private int _castSeed;
        private bool _critical,_animationReady;
        private bool _quiet;
        private static readonly int CastState=Animator.StringToHash("Cast");
        private const float Tau=Mathf.PI*2;
        public SkillVfxRecipe Recipe=>_recipe;
        public int LiveParticles
        {get{int count=0;if(_layers!=null)foreach(var layer in _layers)if(layer!=null)count+=layer.particleCount;return count;}}

        public void Configure(SkillVfxRecipe recipe,ParticleSystem[] layers,TrailRenderer[] trails,
            LineRenderer ground,Animator animator,RectTransform accent,Image art)
        {_recipe=recipe;_layers=layers;_trails=trails;_ground=ground;_animator=animator;_accent=accent;_accentArt=art;_castSeed=recipe.Seed;}
        private void EnsureReady()
        {
            if(_rect==null)_rect=(RectTransform)transform;
            if(_particles==null)_particles=new ParticleSystem.Particle[88];
            if(_castSeed==0)_castSeed=_recipe.Seed;
        }
        public void Begin(int serial,bool critical)
        {EnsureReady();ResetEffect();_castSeed=_recipe.Seed^(serial*7919);_critical=critical;}

        public void Sample(Vector2 from,Vector2 to,float time,bool reduced,bool blocked,bool reducedFlash=false)
        {
            EnsureReady();
            if(_layers==null||_layers.Length!=4)return;
            time=Mathf.Clamp01(time);
            if(time<=0||time>=1){ResetEffect();return;}
            _quiet=reduced||reducedFlash;
            Charge(from,time,reduced);
            Flight(from,to,time,reduced);
            Contact(from,to,time,reduced,blocked);
            Aftermath(from,to,time,reduced);
            Ribbons(from,to,time,reduced);
            Ground(to,time,reduced,blocked);
            Accent(from,to,time,reduced);
        }
        private float Random(int index,int salt=0)
        {unchecked{uint x=(uint)(_castSeed+index*374761393+salt*668265263);x=(x^(x>>13))*1274126177;return (x^(x>>16))*(1f/uint.MaxValue);}}
        private Vector3 Local(Vector2 point)
        {return new Vector3(_rect.rect.xMin+point.x*_rect.rect.width/1080f,_rect.rect.yMin+point.y*_rect.rect.height/1920f,-.04f);}
        private static Vector2 Polar(float angle,float radius,float squash=1)
        {return new Vector2(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius*squash);}
        private Vector2 Path(Vector2 from,Vector2 to,float progress)
        {
            Vector2 delta=to-from;
            Vector2 normal=delta.sqrMagnitude>1?new Vector2(-delta.y,delta.x).normalized:Vector2.up;
            float curve=Mathf.Sin(progress*Mathf.PI)*_recipe.Bend;
            if(_recipe.Element==MapElement.Electric)curve+=Mathf.Sin(progress*31+_recipe.Variant)*18*Mathf.Sin(progress*Mathf.PI);
            if(_recipe.Element==MapElement.Psychic)curve+=Mathf.Sin(progress*Tau)*35;
            return Vector2.Lerp(from,to,progress)+normal*curve;
        }
        /// <summary>The leading delivery point in logical portrait coordinates.</summary>
        public Vector2 DeliveryPoint(Vector2 from,Vector2 to,float time)
        {
            if(_recipe.Self)return from;
            float progress=Mathf.InverseLerp(.27f,.53f,time);
            return _recipe.Role==SkillRole.Direct
                ? Vector2.Lerp(from,to,Mathf.SmoothStep(0,1,progress))
                : Path(from,to,progress);
        }
        private float Envelope(AnimationCurve curve,float age,float fallback)
        {return curve==null?fallback:Mathf.Clamp01(curve.Evaluate(age));}
        private float Spread=>_recipe.DesignVersion>=2?_recipe.Spread:1;
        private float Intensity=>_recipe.DesignVersion>=2?_recipe.Intensity:1;

        // Each topology is useful in all four phases. Elemental motion then gives it a material identity.
        // Fixed arithmetic and preallocated particle buffers make random-access seeking allocation-free.
        private Vector2 Formation(SkillVfxShape shape,int index,int count,float age,float radius,bool reduced)
        {
            float u=index/(float)Mathf.Max(1,count-1),random=Random(index,13);
            float turn=reduced?0:age*_recipe.Spin*(_recipe.Formation>=6?-1:1);
            float angle=index*2.399963f+turn;
            int branches=3+_recipe.Formation%5;
            switch(shape)
            {
                case SkillVfxShape.Converge:return Polar(angle,radius*(reduced?.6f:1-age*.78f),.7f);
                case SkillVfxShape.Crown:return Polar(index%branches*Tau/branches+turn,radius*(.75f+u*.25f),.5f)+Vector2.up*(index/branches%3)*radius*.23f;
                case SkillVfxShape.Lattice:
                    float sector=Tau/branches;
                    float facet=Mathf.Cos(Mathf.PI/branches)/Mathf.Cos(Mathf.Repeat(angle+sector*.5f,sector)-sector*.5f);
                    return Polar(angle,radius*facet,.85f);
                case SkillVfxShape.Vortex:return Polar(angle-turn*2,radius*(.22f+random*.78f)*(reduced?1:1-age*.55f),.65f);
                case SkillVfxShape.Fountain:return new Vector2((u-.5f)*radius*1.8f,Mathf.Sin(u*Mathf.PI)*radius*.6f+(reduced?0:age*radius*.7f));
                case SkillVfxShape.Lance:return new Vector2((u-.5f)*radius*2.2f,Mathf.Sin(u*Mathf.PI)*radius*.08f*(index%2==0?1:-1));
                case SkillVfxShape.Crescent:return Polar(-1.4f+u*2.8f+(_recipe.Formation>=6?Mathf.PI:0)+turn*.2f,radius*(.7f+index%3*.16f),.8f);
                case SkillVfxShape.Orbit:return Polar(angle,radius*(.72f+index%3*.18f),index%2==0?.32f:.88f);
                case SkillVfxShape.Rain:return new Vector2((u-.5f)*radius*1.8f,(random-.5f)*radius-(reduced?0:age*radius));
                case SkillVfxShape.Fragments:return Polar(index%branches*Tau/branches+turn*.25f,radius*(.2f+random*.8f),.8f);
                case SkillVfxShape.Eruption:return new Vector2((index%branches-(branches-1)*.5f)*radius*.32f,(random-.4f)*radius+(reduced?0:age*radius*1.1f));
                case SkillVfxShape.Wave:return new Vector2((u-.5f)*radius*2,Mathf.Sin(u*Tau*2+turn)*radius*.32f);
                case SkillVfxShape.Fork:return Polar(index%branches*Tau/branches+(random-.5f)*.12f,radius*(.25f+u*.75f),.8f);
                case SkillVfxShape.Petals:return Polar(angle,radius*(.62f+.38f*Mathf.Cos(angle*branches)),.7f);
                case SkillVfxShape.Lens:return Polar(angle+index%3*Mathf.PI/3,radius,.28f+index%3*.19f);
                default:return Polar(angle,radius*(.25f+u*.75f),.65f);
            }
        }

        private Vector2 ElementShape(Vector2 point,int index,float age,float radius,bool reduced)
        {
            float r=Random(index,17),motion=reduced?0:age;
            switch(_recipe.Element)
            {
                case MapElement.Grass:point.y+=Mathf.Sin(point.x/Mathf.Max(1,radius)*6+index%3)*radius*.16f;point.x+=Mathf.Sin(motion*8+r*6)*motion*24;break;
                case MapElement.Water:point.y=point.y*.64f+Mathf.Sin(point.x/Mathf.Max(1,radius)*5-motion*5)*radius*.18f;break;
                case MapElement.Fire:point.x*=.70f;point.y+=radius*(r*.5f+motion*.7f);break;
                case MapElement.Air:point.x*=1.22f;point.y+=Mathf.Sin(index*.75f+motion*7)*radius*.20f;break;
                case MapElement.Electric:point.x=Mathf.Round(point.x/18)*18;point.y+=((index%3)-1)*radius*.12f+Mathf.Sin(motion*22+index)*motion*12;break;
                case MapElement.Ice:point.x=Mathf.Round(point.x/24)*24;point.y=Mathf.Round(point.y/22)*22;break;
                case MapElement.Light:point*=index%4==0?1.25f:.87f;point.y+=motion*radius*.18f;break;
                case MapElement.Dark:point*=1-motion*.38f;point.y-=radius*.14f;break;
                case MapElement.Poison:point.y*=.70f;point.x+=Mathf.Sin(index*1.7f+motion*4)*radius*.18f;point.y+=motion*radius*.45f;break;
                case MapElement.Land:point.x=Mathf.Round(point.x/20)*20;point.y=point.y*.45f-motion*radius*.25f;break;
                case MapElement.Dragonic:point.x*=.75f;point.y+=Mathf.Abs(point.x)*.4f+Mathf.Sin(index*2.1f)*radius*.1f;break;
                case MapElement.Mythic:point+=Polar(index*2.4f+motion*.7f,radius*.12f,.6f);break;
                case MapElement.Metal:point.x=Mathf.Round(point.x/14)*14;break;
                case MapElement.Crystal:point*=1+Mathf.Abs(Mathf.Sin(index*1.7f))*.25f;break;
                case MapElement.Wood:point.y*=.8f;break;
                case MapElement.Glass:point*=.9f;break;
                case MapElement.Hybrid:point.x*=index%2==0?1.1f:.9f;break;
                case MapElement.Tech:point=new Vector2(Mathf.Round(point.x/10)*10,Mathf.Round(point.y/10)*10);break;
                case MapElement.Psychic:
                    float angle=(index%3-1)*.48f+motion*.65f;
                    point=new Vector2(point.x*Mathf.Cos(angle)-point.y*Mathf.Sin(angle),point.x*Mathf.Sin(angle)+point.y*Mathf.Cos(angle));break;
            }
            return point;
        }
        private void Particle(int index,Vector2 position,float size,float age,float alpha,float rotation,int salt=0,bool atmosphere=false)
        {
            // Bound complete billboards in portrait space, rather than a per-renderer shader matrix.
            // Fading at the edge avoids visible particles accumulating along the clamped boundary.
            float margin=Mathf.Max(4,size*.75f);
            float left=atmosphere?20:30,right=atmosphere?1060:1050;
            float bottom=atmosphere?120:830,top=atmosphere?1800:1600;
            float edge=Mathf.Min(Mathf.Min(position.x-left,right-position.x),Mathf.Min(position.y-bottom,top-position.y));
            alpha*=Mathf.Clamp01(edge/margin);
            position.x=Mathf.Clamp(position.x,left+margin,right-margin);
            position.y=Mathf.Clamp(position.y,bottom+margin,top-margin);
            Color color=Color.Lerp(_recipe.Primary,_recipe.Secondary,Random(index,salt));
            if(_recipe.Behavior==SkillBehavior.Cleanse)color=Color.Lerp(color,Color.white,.45f);
            color.a=Mathf.Min(_quiet?.36f:1,Mathf.Clamp01(alpha)*Intensity);
            _particles[index]=new ParticleSystem.Particle
            {
                position=Local(position),velocity=Vector3.zero,startSize=Mathf.Max(1,size)*_rect.rect.width/1080f,
                rotation=rotation,startColor=color,startLifetime=1,remainingLifetime=Mathf.Clamp(1-age,.001f,1),
                randomSeed=(uint)(_castSeed+index*31+salt*7919)
            };
        }
        private void Commit(int layer,int count)
        {
            var system=_layers[layer];if(system==null)return;
            if(!system.isPaused){system.Play(false);system.Pause(false);}
            system.SetParticles(_particles,Mathf.Clamp(count,0,system.main.maxParticles));
        }
        private void Charge(Vector2 from,float time,bool reduced)
        {
            if(time>=.30f){Commit(0,0);return;}
            float age=Mathf.Clamp01(time/.30f),alpha=Envelope(_recipe.ChargeEnvelope,age,Mathf.Sin(age*Mathf.PI)*.72f);
            int count=reduced?6:24;
            for(int i=0;i<count;i++)
            {
                float angle=i*Tau/count+(reduced?0:age*_recipe.Spin)+Random(i)*.18f;
                float radius=reduced?70:(100-age*45)*_recipe.Size;
                Vector2 offset=Formation(_recipe.ChargeShape,i,count,age,radius*Spread,reduced);
                Vector2 point=from+ElementShape(offset,i,age,radius,reduced);
                Particle(i,point,(14+Random(i,1)*24)*_recipe.Size,age*.7f,alpha,angle*Mathf.Rad2Deg,1);
            }
            Commit(0,count);
        }
        private void Flight(Vector2 from,Vector2 to,float time,bool reduced)
        {
            bool support=_recipe.Self;
            if(time<.27f||time>(support?.74f:.55f)||reduced){Commit(1,0);return;}
            // The leading particle must reach the target at the contact cue; the
            // short interval after contact is reserved for its fading trail.
            float age=Mathf.InverseLerp(.27f,support?.74f:.53f,time);
            int count=support?24:28;
            for(int i=0;i<count;i++)
            {
                float spread=Random(i,2),angle=i*2.399963f+age*_recipe.Spin;
                Vector2 point;
                float size;
                if(support)
                {
                    float radius=(75+age*65)*_recipe.Size*Spread;
                    point=from+ElementShape(Formation(_recipe.FlightShape,i,count,age,radius,false),i,age,radius,false);
                    size=20+spread*30;
                }
                else if(_recipe.Role==SkillRole.Direct)
                {
                    point=DeliveryPoint(from,to,time)+ElementShape(Polar(angle,12+spread*26,.5f),i,age,22,false);
                    size=18+spread*30;
                }
                else
                {
                    float u=Mathf.Clamp01(age-i/(float)count*.23f);
                    float width=(_recipe.Behavior==SkillBehavior.Piercing?7:27)*Spread;
                    var offset=Formation(_recipe.FlightShape,i,count,age,width,false);
                    point=Path(from,to,u)+ElementShape(offset,i,age,width,false);
                    size=(i<4?48:16+spread*24)*_recipe.Size;
                }
                Particle(i,point,size,age*.55f,Envelope(_recipe.FlightEnvelope,age,Mathf.Sin(Mathf.Clamp01(age*1.4f)*Mathf.PI*.85f)*.86f),angle*Mathf.Rad2Deg,2);
            }
            Commit(1,count);
        }
        private void Contact(Vector2 from,Vector2 target,float time,bool reduced,bool blocked)
        {
            if(time<.52999f||time>=.93f){Commit(2,0);return;}
            float age=Mathf.InverseLerp(.53f,.93f,time);
            int count=Mathf.Clamp(reduced?10:blocked?24:_recipe.ContactParticles,0,_particles.Length);
            float force=_recipe.Size*(_critical?1.16f:1)*(blocked?.55f:1);
            for(int i=0;i<count;i++)
            {
                float random=Random(i,3),angle=i*2.399963f+Random(i,7)*.35f;
                float radius=reduced?42:(12+random*75+age*(95+random*150))*force;
                if(_recipe.Element==MapElement.Dark)radius=reduced?42:(1-age)*(90+random*150)*force;
                Vector2 offset=Formation(_recipe.ContactShape,i,count,age,radius*Spread,reduced);
                offset=ElementShape(offset,i,age,radius,reduced);
                if(!reduced)offset=ElementMotion(offset,age,random);
                if(_recipe.Self)
                {
                    angle=i*Tau/count+(reduced?0:age*_recipe.Spin);
                    if(_recipe.Role==SkillRole.Shield)
                    {
                        // Faceted perimeter stays outside the creature's face.
                        float facet=.9f+.1f*Mathf.Cos(angle*6);
                        offset=ElementShape(Formation(_recipe.ContactShape,i,count,age,(105+age*30)*force*facet,reduced),i,age,110*force,reduced);
                    }
                    else
                    {
                        offset=ElementShape(Formation(_recipe.ContactShape,i,count,age,(95+age*40)*force,reduced),i,age,100*force,reduced);
                        offset.y+=(i%3-1)*65+(reduced?0:age*85);
                    }
                }
                else if(_recipe.Role==SkillRole.Direct&&!reduced)
                {
                    // Three separate claw crescents, or a reversed fang arc for drain variants.
                    float sweep=-1.25f+i/(float)count*2.5f+(_recipe.Variant==1?Mathf.PI:0);
                    offset=ElementShape(Polar(sweep,(76+i%3*24+age*105)*force,.8f),i,age,100*force,false);
                }
                else if(_recipe.Role==SkillRole.Debuff)
                    offset=ElementShape(Formation(_recipe.ContactShape,i,count,age,(60+random*55)*(1-age*.4f),reduced),i,age,85,reduced);
                if(_recipe.Behavior==SkillBehavior.Piercing&&!reduced)
                {
                    Vector2 direction=(target-from).normalized;
                    offset=direction*offset.x+new Vector2(-direction.y,direction.x)*offset.y*.35f;
                }
                float size=(_recipe.Role==SkillRole.Direct?12+random*24:17+random*31)*force*(1-age*.5f);
                Particle(i,target+offset,size,age,Envelope(_recipe.ContactEnvelope,age,Mathf.Pow(1-age,1.2f))*(blocked?.62f:.95f),angle*Mathf.Rad2Deg+(reduced?0:age*180*_recipe.Spin),3);
            }
            Commit(2,count);
        }
        private Vector2 ElementMotion(Vector2 offset,float age,float random)
        {
            switch(_recipe.Element)
            {
                case MapElement.Grass:offset.x+=Mathf.Sin(age*9+random*6)*age*45;offset.y-=age*age*100;break;
                case MapElement.Water:offset.y-=age*age*220;break;
                case MapElement.Fire:offset.y+=age*age*150;break;
                case MapElement.Air:offset+=Polar(age*7+random*Tau,age*65,.65f);break;
                case MapElement.Electric:offset.x+=Mathf.Sin(age*31+random*12)*25*(1-age);break;
                case MapElement.Ice:offset.y-=age*age*160;break;
                case MapElement.Light:offset.y+=age*80;break;
                case MapElement.Dark:offset+=Polar(age*4+random*Tau,age*35);break;
                case MapElement.Poison:offset.y+=age*age*100;offset.x+=Mathf.Sin(age*7+random*6)*30;break;
                case MapElement.Land:offset.x*=.85f;offset.y-=age*age*260;break;
                case MapElement.Dragonic:offset.x+=Mathf.Sin(age*5+random*3)*age*38;offset.y-=age*age*65;break;
                case MapElement.Mythic:offset+=Polar(random*Tau+age,age*28,.45f);offset.y+=age*24;break;
                case MapElement.Metal:offset.y-=age*age*180;break;
                case MapElement.Crystal:offset*=1+age*.3f;break;
                case MapElement.Wood:offset.y-=age*age*120;offset.x+=Mathf.Sin(age*3+random*6)*age*10;break;
                case MapElement.Glass:offset.y+=age*16;break;
                case MapElement.Hybrid:offset.x+=(random>.5f?1:-1)*age*30;break;
                case MapElement.Tech:offset=new Vector2(Mathf.Round(offset.x/8)*8,Mathf.Round(offset.y/8)*8);break;
                case MapElement.Psychic:offset=Polar(Mathf.Atan2(offset.y,offset.x)+age*3,offset.magnitude,.7f);break;
            }
            return offset;
        }
        private void Aftermath(Vector2 from,Vector2 to,float time,bool reduced)
        {
            var system=_layers[3];
            if(system==null)return;
            // Reserve a few of the existing mist particles for environmental accents.
            // They stay near the portrait edges so that battle text remains legible.
            int budget=Mathf.Min(system.main.maxParticles,_particles.Length);
            int atmosphere=reduced?0:Mathf.Min(8,budget);
            float age=Mathf.InverseLerp(.56f,1,time);
            int count=time<.56f?0:Mathf.Min(reduced?5:20,budget-atmosphere);
            for(int i=0;i<count;i++)
            {
                float random=Random(i,4),angle=i*2.399963f;
                Vector2 point;
                if(_recipe.Behavior==SkillBehavior.Drain&&!reduced)
                    point=Path(to,from,Mathf.Clamp01(age*1.3f-random*.25f))+Polar(angle,14);
                else
                {
                    float radius=(35+random*100)*_recipe.Size*Spread;
                    Vector2 offset=Formation(_recipe.AfterglowShape,i,count,age,radius,reduced);
                    offset=ElementShape(offset,i,age*.55f,radius,reduced);
                    if(_recipe.Behavior==SkillBehavior.Cleanse&&!reduced)offset.y+=age*125;
                    else if(_recipe.Behavior==SkillBehavior.Sunder&&!reduced)offset.y-=age*age*145;
                    point=to+offset+Vector2.down*(_recipe.Self?15:65);
                }
                Particle(i,point,(12+random*26)*_recipe.Size,age,Envelope(_recipe.AfterglowEnvelope,age,Mathf.Pow(1-age,1.6f)*.55f),angle*Mathf.Rad2Deg+(reduced?0:age*90*_recipe.Spin),4);
            }
            if(atmosphere>0)Atmosphere(count,atmosphere,time);
            Commit(3,count+atmosphere);
        }
        private void Atmosphere(int offset,int count,float time)
        {
            float fadeIn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.20f,time));
            float fadeOut=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,.98f,time));
            // A broad, soft response to contact; flash reduction removes the extra pulse.
            float impact=_quiet?0:Mathf.Max(0,1-Mathf.Abs(time-.57f)/.12f);
            float alpha=(_quiet?.055f:.09f+impact*.045f)*fadeIn*fadeOut;
            for(int i=0;i<count;i++)
            {
                float seed=Random(i,21),height=Random(i,22),side=i%2==0?1:-1;
                float x=side>0?Mathf.Lerp(80,225,seed):Mathf.Lerp(1000,855,seed);
                float y=Mathf.Lerp(240,1680,(i+.15f+height*.7f)/count);
                float travel=(time-.25f)*(30+Random(i,23)*55);
                switch(_recipe.Element)
                {
                    case MapElement.Grass: x+=Mathf.Sin(time*4+seed*6)*22; y-=travel*.35f; break;
                    case MapElement.Water: x+=Mathf.Sin(time*3+height*7)*18; y-=travel*.7f; break;
                    case MapElement.Fire: x+=Mathf.Sin(time*5+height*8)*12; y+=travel; break;
                    case MapElement.Air: x+=side*travel*.75f; y+=Mathf.Sin(time*5+seed*6)*20; break;
                    case MapElement.Electric: x+=Mathf.Sin(time*13+seed*8)*5; y+=travel*.24f; break;
                    case MapElement.Ice: x+=Mathf.Sin(time*2+height*6)*10; y-=travel*.8f; break;
                    case MapElement.Light: y+=travel*.7f; break;
                    case MapElement.Dark: x-=side*travel*.4f; y-=travel*.28f; break;
                    case MapElement.Poison: x+=Mathf.Sin(time*3+height*6)*20; y+=travel*.65f; break;
                    case MapElement.Psychic: x+=Mathf.Sin(time*4+height*6)*24; y+=Mathf.Cos(time*3+seed*6)*16; break;
                    case MapElement.Land: x+=Mathf.Sin(time+seed*6)*6; y-=travel*.9f; break;
                    case MapElement.Dragonic: x+=side*Mathf.Sin(time*2+height*5)*14; y+=travel*.3f; break;
                    case MapElement.Mythic: x+=Mathf.Sin(time*2+height*6)*12; y+=Mathf.Cos(time*2+seed*6)*8; break;
                    case MapElement.Metal: y-=travel*.6f; break;
                    case MapElement.Crystal: x+=Mathf.Sin(time+seed*6)*4; y+=travel*.2f; break;
                    case MapElement.Wood: x+=Mathf.Sin(time*.8f+seed*6)*10; y-=travel*.7f; break;
                    case MapElement.Glass: y+=travel*.15f; break;
                    case MapElement.Hybrid: x+=side*Mathf.Sin(time+height*4)*10; break;
                    case MapElement.Tech: y+=Mathf.Round(travel*.5f/12)*12; break;
                }
                float size=(38+Random(i,24)*44)*Mathf.Clamp(_recipe.Spread,.6f,1.25f);
                Particle(offset+i,new Vector2(x,y),size,time,alpha,seed*360+time*_recipe.Spin*25,21,true);
            }
        }
        private void Ribbons(Vector2 from,Vector2 to,float time,bool reduced)
        {
            if(_trails==null)return;
            bool support=_recipe.Self,direct=_recipe.Role==SkillRole.Direct;
            float finish=support?.78f:direct?.72f:.64f;
            // Target-centered claw arcs are contact effects, not release/approach effects.
            if(reduced||time<(direct?.53f:.27f)||time>=finish){foreach(var trail in _trails)if(trail!=null)trail.Clear();return;}
            float age=Mathf.InverseLerp(.27f,.53f,time);
            float alpha=time<.53f?Mathf.SmoothStep(0,1,age*3):1-Mathf.InverseLerp(.53f,finish,time);
            for(int trailIndex=0;trailIndex<_trails.Length;trailIndex++)
            {
                var trail=_trails[trailIndex];if(trail==null)continue;
                for(int i=0;i<_ribbon.Length;i++)
                {
                    float u=i/(float)(_ribbon.Length-1);Vector2 point;
                    if(support)
                        point=from+ElementShape(Polar(u*Mathf.PI*1.55f+time*_recipe.Spin+trailIndex*Mathf.PI,(95+trailIndex*28)*_recipe.Size,.73f),i,age,60,false);
                    else if(direct)
                        point=to+ElementShape(Polar(-1.5f+u*2.8f+trailIndex*.55f+(_recipe.Variant==1?Mathf.PI:0),(80+trailIndex*32)*_recipe.Size,.75f),i,Mathf.Clamp01(age),60,false);
                    else if(_recipe.Behavior==SkillBehavior.Drain&&time>.53f)
                        point=Path(to,from,Mathf.Clamp01((time-.53f)*4-u*.22f));
                    else
                    {
                        float progress=Mathf.Clamp01(age-(1-u)*.32f);
                        point=Path(from,to,progress)+Vector2.up*Mathf.Sin(progress*Tau+trailIndex*Mathf.PI)*trailIndex*12;
                    }
                    _ribbon[i]=_rect.TransformPoint(Local(point));
                }
                Color color=trailIndex==0?_recipe.Secondary:_recipe.Primary;color.a=Mathf.Min(_quiet?.28f:1,alpha*(trailIndex==0?.68f:.42f)*Intensity);
                trail.startColor=color;trail.endColor=new Color(color.r,color.g,color.b,0);
                trail.widthMultiplier=(direct?25:support?11:_recipe.Behavior==SkillBehavior.Piercing?10:19)*_recipe.Size*(_recipe.DesignVersion>=2?_recipe.TrailWidth:1)*(trailIndex==0?1:.52f)*_rect.lossyScale.x;
                trail.Clear();trail.AddPositions(_ribbon);
            }
        }
        private void Ground(Vector2 target,float time,bool reduced,bool blocked)
        {
            if(_ground==null)return;
            if(time<.53f||time>.91f){_ground.positionCount=0;return;}
            float age=Mathf.InverseLerp(.53f,.91f,time);
            float height=Mathf.Lerp(180,110,Mathf.InverseLerp(1000,1400,target.y));
            Vector2 center=target-Vector2.up*height;
            float radius=(reduced?80:70+Mathf.Sqrt(age)*120)*_recipe.Size*(blocked?.6f:1);
            for(int i=0;i<_ring.Length;i++)
            {
                float angle=i*Tau/_ring.Length;
                float ripple=GroundContour(angle,age,reduced);
                Vector2 point=center+Polar(angle,radius*ripple,.25f);
                point.x=Mathf.Clamp(point.x,40,1040);point.y=Mathf.Clamp(point.y,840,1590);
                _ring[i]=Local(point);
            }
            Color color=_recipe.Primary;color.a=(1-age)*(_quiet?.22f:.46f)*Intensity;
            _ground.startColor=_ground.endColor=color;_ground.widthMultiplier=(5+_recipe.Size*2)*(1-age*.7f)*_rect.lossyScale.x;
            _ground.positionCount=_ring.Length;_ground.SetPositions(_ring);
        }
        private float GroundContour(float angle,float age,bool reduced)
        {
            if(reduced)return 1;
            int sides=_recipe.Role==SkillRole.Shield?6:3+_recipe.Formation%5;
            float detail=_recipe.Variant==1?.12f:.07f;
            switch(_recipe.Element)
            {
                case MapElement.Grass:return 1+Mathf.Cos(angle*sides)*.18f;
                case MapElement.Water:return 1+Mathf.Sin(angle*3-age*5)*detail;
                case MapElement.Fire:return 1+Mathf.Abs(Mathf.Sin(angle*5))*detail*2;
                case MapElement.Air:return 1+Mathf.Sin(angle*2+age*5)*.14f;
                case MapElement.Electric:return 1+(Mathf.Repeat(angle/(Tau/12),1)<.5f?detail:-detail);
                case MapElement.Ice:return Mathf.Cos(Mathf.PI/6)/Mathf.Cos(Mathf.Repeat(angle+Mathf.PI/6,Tau/6)-Mathf.PI/6);
                case MapElement.Light:return 1+Mathf.Cos(angle*8)*detail;
                case MapElement.Dark:return (1-age*.35f)*(1+Mathf.Sin(angle*3-age*3)*detail);
                case MapElement.Poison:return 1+Mathf.Sin(angle*5+age*2)*.13f;
                case MapElement.Land:return 1+Mathf.Round(Mathf.Sin(angle*4)*3)*.035f;
                case MapElement.Dragonic:return 1+Mathf.Abs(Mathf.Cos(angle*3))*.16f;
                case MapElement.Mythic:return 1+Mathf.Sin(angle*3+age)*Mathf.Cos(angle*2-age)*.10f;
                case MapElement.Metal:return 1+Mathf.Round(Mathf.Cos(angle*6)*2)*.04f;
                case MapElement.Crystal:return 1+Mathf.Abs(Mathf.Sin(angle*5))*.14f;
                case MapElement.Wood:return 1+Mathf.Sin(angle*8)*.03f;
                case MapElement.Glass:return 1;
                case MapElement.Hybrid:return 1+Mathf.Sign(Mathf.Sin(angle))*.06f;
                case MapElement.Tech:return 1+Mathf.Round(Mathf.Sin(angle*4)*2)*.05f;
                default:return 1+Mathf.Cos(angle*(_recipe.Variant==1?3:2)+age*2)*.18f;
            }
        }
        private void Accent(Vector2 from,Vector2 to,float time,bool reduced)
        {
            if(_animator==null||_accent==null)return;
            _accent.anchoredPosition=Local(time<.53f?from:to);
            if(Application.isPlaying)
            {
                if(!_animationReady){_animator.Rebind();_animator.speed=0;_animationReady=true;}
                _animator.Play(CastState,0,time);_animator.Update(0);
            }
            // Static Editor captures approximate the accent; runtime samples the shared clip.
            else if(_accentArt!=null)
            {
                float alpha=time<.27f?Mathf.Sin(time/.27f*Mathf.PI)*.24f:
                    Mathf.Sin(Mathf.Clamp01((time-.53f)/.30f)*Mathf.PI)*.42f;
                Color color=_recipe.Secondary;color.a=Mathf.Max(0,alpha);_accentArt.color=color;
            }
            if(_accentArt!=null)
            {
                Color tint=_recipe.Secondary;tint.a=Mathf.Min(_quiet?.22f:1,_accentArt.color.a*Intensity);_accentArt.color=tint;
                if(reduced)
                {
                    _accentArt.rectTransform.localScale=Vector3.one;
                    _accentArt.rectTransform.localRotation=Quaternion.identity;
                }
            }
            if(reduced){_accent.localScale=Vector3.one;_accent.localRotation=Quaternion.identity;}
        }
        public void ResetEffect()
        {
            if(_layers!=null)foreach(var layer in _layers)if(layer!=null)layer.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            if(_trails!=null)foreach(var trail in _trails)if(trail!=null){trail.emitting=false;trail.Clear();}
            if(_ground!=null)_ground.positionCount=0;
            if(_accentArt!=null){Color color=_accentArt.color;color.a=0;_accentArt.color=color;}
            if(_accent!=null){_accent.localScale=Vector3.one;_accent.localRotation=Quaternion.identity;}
            if(_accentArt!=null){_accentArt.rectTransform.localScale=Vector3.one;_accentArt.rectTransform.localRotation=Quaternion.identity;}
            _animationReady=false;
        }
        private void OnEnable(){EnsureReady();ResetEffect();}
        private void OnDisable(){ResetEffect();}
    }
}
