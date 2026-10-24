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

        public void Sample(Vector2 from,Vector2 to,float time,bool reduced,bool blocked)
        {
            EnsureReady();
            if(_layers==null||_layers.Length!=4)return;
            time=Mathf.Clamp01(time);
            if(time<=0||time>=1){ResetEffect();return;}
            Charge(from,time,reduced);
            Flight(from,to,time,reduced);
            Contact(to,time,reduced,blocked);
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
        private void Particle(int index,Vector2 position,float size,float age,float alpha,float rotation,int salt=0)
        {
            // Bound complete billboards in portrait space, rather than a per-renderer shader matrix.
            // Fading at the edge avoids visible particles accumulating along the clamped boundary.
            float margin=Mathf.Max(4,size*.75f);
            float edge=Mathf.Min(Mathf.Min(position.x-30,1050-position.x),Mathf.Min(position.y-830,1600-position.y));
            alpha*=Mathf.Clamp01(edge/margin);
            position.x=Mathf.Clamp(position.x,30+margin,1050-margin);
            position.y=Mathf.Clamp(position.y,830+margin,1600-margin);
            Color color=Color.Lerp(_recipe.Primary,_recipe.Secondary,Random(index,salt));
            if(_recipe.Behavior==SkillBehavior.Cleanse)color=Color.Lerp(color,Color.white,.45f);
            color.a=Mathf.Clamp01(alpha);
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
            float age=Mathf.Clamp01(time/.30f),alpha=Mathf.Sin(age*Mathf.PI)*.72f;
            int count=reduced?6:_recipe.Role==SkillRole.Ultimate?36:24;
            for(int i=0;i<count;i++)
            {
                float angle=i*Tau/count+(reduced?0:age*_recipe.Spin)+Random(i)*.18f;
                float radius=reduced?70:(100-age*45)*_recipe.Size;
                Vector2 point=from+Polar(angle,radius,.62f);
                Particle(i,point,(14+Random(i,1)*24)*_recipe.Size,age*.7f,alpha,angle*Mathf.Rad2Deg,1);
            }
            Commit(0,count);
        }
        private void Flight(Vector2 from,Vector2 to,float time,bool reduced)
        {
            bool support=_recipe.Self;
            if(time<.27f||time>(support?.74f:.55f)||reduced){Commit(1,0);return;}
            float age=Mathf.InverseLerp(.27f,support?.74f:.55f,time);
            int count=support?24:28;
            for(int i=0;i<count;i++)
            {
                float spread=Random(i,2),angle=i*2.399963f+age*_recipe.Spin;
                Vector2 point;
                float size;
                if(support)
                {
                    point=from+Polar(angle,(75+age*65)*_recipe.Size,.75f);
                    point.y+=(spread-.5f)*65;
                    size=20+spread*30;
                }
                else if(_recipe.Role==SkillRole.Direct)
                {
                    float reach=Mathf.SmoothStep(0,1,age);
                    point=Vector2.Lerp(from,to,reach)+Polar(angle,12+spread*26,.5f);
                    size=18+spread*30;
                }
                else
                {
                    float u=Mathf.Clamp01(age-i/(float)count*.23f);
                    point=Path(from,to,u)+Polar(angle,spread*(_recipe.Behavior==SkillBehavior.Piercing?7:24),.8f);
                    size=(i<4?48:16+spread*24)*_recipe.Size;
                }
                Particle(i,point,size,age*.55f,Mathf.Sin(Mathf.Clamp01(age*1.4f)*Mathf.PI*.85f)*.86f,angle*Mathf.Rad2Deg,2);
            }
            Commit(1,count);
        }
        private void Contact(Vector2 target,float time,bool reduced,bool blocked)
        {
            if(time<.52999f||time>=.93f){Commit(2,0);return;}
            float age=Mathf.InverseLerp(.53f,.93f,time);
            int count=reduced?10:blocked?24:_recipe.ContactParticles;
            float force=_recipe.Size*(_critical?1.16f:1)*(blocked?.55f:1);
            for(int i=0;i<count;i++)
            {
                float random=Random(i,3),angle=i*2.399963f+Random(i,7)*.35f;
                float radius=reduced?42:(12+random*75+age*(95+random*150))*force;
                if(_recipe.Element==MapElement.Dark)radius=reduced?42:(1-age)*(90+random*150)*force;
                Vector2 offset=Polar(angle,radius,.75f);
                if(!reduced)offset=ElementMotion(offset,age,random);
                if(_recipe.Self)
                {
                    angle=i*Tau/count+(reduced?0:age*_recipe.Spin);
                    if(_recipe.Role==SkillRole.Shield)
                    {
                        // Faceted perimeter stays outside the creature's face.
                        float facet=.9f+.1f*Mathf.Cos(angle*6);
                        offset=Polar(angle,(105+age*30)*force*facet,.95f);
                    }
                    else
                    {
                        offset=Polar(angle,(95+age*40)*force,.55f);
                        offset.y+=(i%3-1)*65+(reduced?0:age*85);
                    }
                }
                else if(_recipe.Role==SkillRole.Direct&&!reduced)
                {
                    // Three separate claw crescents, or a reversed fang arc for drain variants.
                    float sweep=-1.25f+i/(float)count*2.5f+(_recipe.Variant==1?Mathf.PI:0);
                    offset=Polar(sweep,(76+i%3*24+age*105)*force,.8f);
                }
                else if(_recipe.Role==SkillRole.Debuff)
                    offset=Polar(angle+(reduced?0:age*_recipe.Spin),(60+random*55)*(1-age*.4f),.85f);
                if(_recipe.Role==SkillRole.Ultimate&&!reduced)
                    offset=FinisherShape(i,count,angle,age,random,force);
                float size=(_recipe.Role==SkillRole.Direct?12+random*24:17+random*31)*force*(1-age*.5f);
                Particle(i,target+offset,size,age,Mathf.Pow(1-age,1.2f)*(blocked?.62f:.95f),angle*Mathf.Rad2Deg+(reduced?0:age*180*_recipe.Spin),3);
            }
            Commit(2,count);
        }
        private Vector2 FinisherShape(int index,int count,float angle,float age,float random,float force)
        {
            float radius=(50+random*120+age*170)*force;
            float turn=_recipe.Variant==1?Mathf.PI*.2f:0;
            switch(_recipe.Element)
            {
                case MapElement.Grass:return new Vector2(Mathf.Sin(angle)*radius,(index%5-2)*24+age*220-80)*force;
                case MapElement.Water:return Polar(angle+turn,(110+age*160)*force,.45f)+Vector2.up*Mathf.Sin(angle*4+age*9)*35;
                case MapElement.Fire:return new Vector2(Mathf.Sin(angle)*radius*.7f,(random-.25f)*radius+age*220);
                case MapElement.Air:return Polar(angle+age*8+turn,radius,.65f);
                case MapElement.Electric:return Polar(index%5*Tau/5+turn+(random-.5f)*.15f,radius,.9f);
                case MapElement.Ice:return new Vector2((index%7-3)*37*force,random*radius-age*180);
                case MapElement.Light:return Polar(index%7*Tau/7+turn,radius,.8f);
                case MapElement.Dark:return Polar(angle-age*6+turn,(1-age)*(80+random*170)*force,.7f);
                case MapElement.Poison:return Polar(angle+turn,radius*.8f,.5f)+Vector2.up*age*170;
                default:return Polar(angle+age*5+turn,(100+index%3*38)*force,index%2==0?.42f:.85f);
            }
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
                case MapElement.Psychic:offset=Polar(Mathf.Atan2(offset.y,offset.x)+age*3,offset.magnitude,.7f);break;
            }
            return offset;
        }
        private void Aftermath(Vector2 from,Vector2 to,float time,bool reduced)
        {
            if(time<.56f){Commit(3,0);return;}
            float age=Mathf.InverseLerp(.56f,1,time);
            int count=reduced?5:_recipe.Role==SkillRole.Ultimate?32:20;
            for(int i=0;i<count;i++)
            {
                float random=Random(i,4),angle=i*2.399963f;
                Vector2 point;
                if(_recipe.Behavior==SkillBehavior.Drain&&!reduced)
                    point=Path(to,from,Mathf.Clamp01(age*1.3f-random*.25f))+Polar(angle,14);
                else
                {
                    float radius=(35+random*100)*_recipe.Size;
                    point=to+Polar(angle,radius,.45f)+Vector2.down*75;
                    if(!reduced)point+=ElementMotion(Vector2.zero,age,random)+Vector2.up*(age*(30+random*80));
                }
                Particle(i,point,(15+random*32)*_recipe.Size,age,Mathf.Pow(1-age,1.6f)*.55f,angle*Mathf.Rad2Deg+(reduced?0:age*90),4);
            }
            Commit(3,count);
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
                        point=from+Polar(u*Mathf.PI*1.55f+time*_recipe.Spin+trailIndex*Mathf.PI,(95+trailIndex*28)*_recipe.Size,.73f);
                    else if(direct)
                        point=to+Polar(-1.5f+u*2.8f+trailIndex*.55f,(80+trailIndex*32)*_recipe.Size,.75f);
                    else if(_recipe.Behavior==SkillBehavior.Drain&&time>.53f)
                        point=Path(to,from,Mathf.Clamp01((time-.53f)*4-u*.22f));
                    else
                    {
                        float progress=Mathf.Clamp01(age-(1-u)*.32f);
                        point=Path(from,to,progress)+Vector2.up*Mathf.Sin(progress*Tau+trailIndex*Mathf.PI)*trailIndex*12;
                    }
                    _ribbon[i]=_rect.TransformPoint(Local(point));
                }
                Color color=trailIndex==0?_recipe.Secondary:_recipe.Primary;color.a=alpha*(trailIndex==0?.82f:.50f);
                trail.startColor=color;trail.endColor=new Color(color.r,color.g,color.b,0);
                trail.widthMultiplier=(direct?25:support?11:_recipe.Behavior==SkillBehavior.Piercing?10:19)*_recipe.Size*(trailIndex==0?1:.52f)*_rect.lossyScale.x;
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
                float ripple=_recipe.Variant==1?1+Mathf.Sin(angle*8)*.07f:1;
                Vector2 point=center+Polar(angle,radius*ripple,.25f);
                point.x=Mathf.Clamp(point.x,40,1040);point.y=Mathf.Clamp(point.y,840,1590);
                _ring[i]=Local(point);
            }
            Color color=_recipe.Primary;color.a=(1-age)*.58f;
            _ground.startColor=_ground.endColor=color;_ground.widthMultiplier=(5+_recipe.Size*2)*(1-age*.7f)*_rect.lossyScale.x;
            _ground.positionCount=_ring.Length;_ground.SetPositions(_ring);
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
                Color tint=_recipe.Secondary;tint.a=_accentArt.color.a;_accentArt.color=tint;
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
            _animationReady=false;
        }
        private void OnEnable(){EnsureReady();ResetEffect();}
        private void OnDisable(){ResetEffect();}
    }
}
