using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.CinematicAssetAuthoring;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Narrow explicit replacement of five cast prefabs; never runs on import or Play entry.</summary>
    public static partial class CinematicVfxDemoAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm/";
        public static readonly string[] Ids = { "grass-vine-lash", "water-bubble-shot", "fire-kindle", "poison-virulent-bloom", "psychic-psycho-shield" };
        private const string Label = "aevareth-cinematic-six-demo";

        [MenuItem("Tools/Aevareth/Skills/Author Six Cinematic Demonstrations")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession) throw new InvalidOperationException("Use a closed scoped batch Editor.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (string id in Ids)
            {
                string path = Root + "Prefabs/Skills/" + id + ".prefab";
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) throw new InvalidOperationException("Missing canonical skill " + id);
                if (AssetDatabase.GetLabels(asset).Contains(Label)) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Replace(root, BattleSkills.Find(id));
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AssetDatabase.SetLabels(asset, AssetDatabase.GetLabels(asset).Concat(new[] { Label }).Distinct().ToArray());
            }
            EnsureImpactReactions();
            EnsureCameraScores();
            AuthorPassive();
            AssetDatabase.SaveAssets();
            Debug.Log("CINEMATIC_DEMOS_AUTHORED: five canonical cast GUIDs preserved; other 115 cast prefabs untouched.");
        }

        private static void Replace(GameObject root, BattleSkill skill)
        {
            var owner = root.GetComponent<BattleSkillPresentation>();
            Sprite retainedArtwork = owner.Artwork;
            // Remove the replaced hierarchy and components, rather than leaving a second drawable path.
            for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            foreach (var component in root.GetComponents<Component>())
                if (!(component is Transform) && !(component is CanvasRenderer) && component != owner) Object.DestroyImmediate(component);
            root.layer = 5;
            var preset = AssetDatabase.LoadAssetAtPath<ElementalVfxPreset>(CinematicVfxFoundationAuthoring.Root + "Presets/" + skill.Element + ".asset");
            if (preset == null) throw new InvalidOperationException("Author the shared foundation first.");
            bool direct = skill.Kind == SkillKind.Direct, ranged = skill.Kind == SkillKind.Ranged;
            bool support = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            float duration = direct ? 2.45f : ranged ? 2.8f : skill.Kind == SkillKind.Debuff ? 3.05f : 2.65f;
            float release = direct ? .34f : ranged ? .38f : .36f;
            float contact = direct ? .52f : ranged ? .64f : .57f;
            var cues = new[] { "Charge", "Release", "Impact", "Block", "Recovery" }.Select(p =>
                AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "Audio/Skills/Cinematic/" + skill.Element + "-" + p + ".wav")).ToArray();
            if (cues.Any(c => c == null)) throw new InvalidOperationException("Missing original phase audio.");
            owner.Configure(skill, null, null, retainedArtwork, cues[0], cues[1], cues[2], duration, cues[3], cues[4]);
            owner.ConfigureNative(null); owner.ConfigureCinematic(null); owner.ConfigureImpactFrames(null, null, null);
            owner.ConfigureSequence(null, .06f, release, contact, .83f, support ? .25f : .85f, .04f);
            var score = root.AddComponent<SkillAuthoredSequence>(); owner.ConfigureAuthoredSequence(score);
            score.ElementPreset = preset;
            score.QualityProfiles = new[] { "Low", "Medium", "High" }.Select(q =>
                AssetDatabase.LoadAssetAtPath<SkillVfxQualityProfile>(CinematicVfxFoundationAuthoring.Root + "Quality/" + q + ".asset")).ToArray();
            score.ProjectileArc = preset.Arc;
            score.ProjectileProgress = Curve(0,0,.25f,.08f,.7f,.48f,1,1);
            score.EmissionOffset = direct ? new Vector2(28, 60) : new Vector2(65, 70);
            score.CasterAdvance = direct ? Curve(0,0,.18f,-.045f,release,-.065f,contact,1,contact+.07f,.96f,.81f,.12f,1,0) : Curve(0,0,1,0);
            score.CasterLift = direct ? Curve(0,0,.2f,-8,release,0,contact,32,.69f,5,.88f,0,1,0) : Curve(0,0,.2f,-3,release,8,contact,0,1,0);
            score.CasterLean = direct ? Curve(0,0,.2f,-7,release,-10,contact,12,.7f,3,1,0) : Curve(0,0,.23f,-3,release,4,.73f,0,1,0);
            score.CasterScaleX = Curve(0,1,.23f,1.04f,release,.97f,contact,1.04f,.86f,1,1,1);
            score.CasterScaleY = Curve(0,1,.23f,.96f,release,1.04f,contact,.97f,.86f,1,1,1);
            score.AuthoredTargetReaction = true;
            score.TargetRecoil = support ? Curve(0,0,1,0) : Curve(0,0,contact-.001f,0,contact,direct?38:24,contact+.07f,12,.9f,0,1,0);
            score.TargetLift = support ? Curve(0,0,1,0) : Curve(0,0,contact-.001f,0,contact,9,contact+.09f,15,.89f,0,1,0);
            score.TargetLean = support ? Curve(0,0,1,0) : Curve(0,0,contact-.001f,0,contact,-5,.9f,0,1,0);
            score.TargetScaleX = support ? Curve(0,1,1,1) : Curve(0,1,contact-.001f,1,contact,1.07f,contact+.07f,.98f,.88f,1,1,1);
            score.TargetScaleY = support ? Curve(0,1,1,1) : Curve(0,1,contact-.001f,1,contact,.94f,contact+.07f,1.02f,.88f,1,1,1);
            score.CameraZoom = support ? Curve(0,1,1,1) : Curve(0,1,contact-.04f,1,contact,direct?1.075f:1.06f,.77f,1,1,1);
            score.CameraPanX = Curve(0,0,contact-.03f,0,contact,direct?-9:7,.8f,0,1,0);
            score.CameraTilt = support ? Curve(0,0,1,0) : Curve(0,0,contact-.01f,0,contact,direct?-.4f:.25f,.76f,0,1,0);
            score.CameraShake = support ? Curve(0,0,1,0) : Curve(0,0,contact-.001f,0,contact,direct?4.5f:3.2f,contact+.1f,1,.8f,0,1,0);
            var caster = SkillAuthoredSequence.Anchor.Caster;
            var recipient = support ? caster : SkillAuthoredSequence.Anchor.Target;
            var sprites = new List<SkillAuthoredSequence.SpriteTrack>();
            // Ground seal is deliberately elliptical; the airborne focal core remains round.
            sprites.Add(Layer(root, "Anticipation ground seal", preset.ChargeMask, caster, .035f, release+.04f,
                new Vector2(310,105), new Vector2(-score.EmissionOffset.x,-score.EmissionOffset.y-135), preset.Primary, .3f, preset.Spin));
            if (direct)
            {
                sprites.Add(Layer(root,"Briar crescent windup",preset.DeliveryMask,caster,.15f,contact,new Vector2(245,210),new Vector2(30,8),preset.Primary,.55f,160));
                for(int i=0;i<3;i++)
                {
                    var cut = Layer(root,"Thorn crosscut " + i,preset.ImpactMask,recipient,contact+i*.012f,contact+.19f+i*.012f,
                        new Vector2(350-i*45,170),new Vector2(0,i*24-24),i==1?preset.Secondary:preset.Primary,.9f,35+i*70);
                    sprites.Add(cut);
                }
            }
            else if(ranged)
            {
                var pearl=Layer(root,"Condensed tidal pearl",CinematicVfxFoundationAuthoring.Sprite("Circle"),SkillAuthoredSequence.Anchor.Projectile,
                    .12f,contact,new Vector2(150,150),Vector2.zero,preset.Secondary,.85f,0);
                pearl.EndAtContact=true; pearl.Scale=Curve(0,.1f,.5f,1,.88f,.7f,1,.45f); sprites.Add(pearl);
                for(int i=0;i<2;i++) sprites.Add(Layer(root,"Counter rotating water lens " + i,preset.ChargeMask,SkillAuthoredSequence.Anchor.Projectile,
                    .2f+i*.035f,contact,new Vector2(220+i*42,110+i*20),Vector2.zero,preset.Primary,.55f,(i==0?1:-1)*240));
                sprites.Add(Layer(root,"Pressure crown at collision",preset.ImpactMask,recipient,contact,contact+.22f,new Vector2(410,205),Vector2.zero,preset.Secondary,.85f,80));
            }
            else
            {
                for(int i=0;i<3;i++)
                {
                    var size=skill.Kind==SkillKind.Debuff?new Vector2(290,145):skill.Kind==SkillKind.Shield?new Vector2(270,270):new Vector2(85,220);
                    sprites.Add(Layer(root,"Ritual layer " + i,skill.Kind==SkillKind.Buff?CinematicVfxFoundationAuthoring.Sprite("Slash"):preset.ImpactMask,
                        recipient,release+i*.04f,.92f,size,new Vector2((i-1)*65,i*36-30),i==1?preset.Secondary:preset.Primary,.55f,(i-1)*110));
                }
            }
            sprites.Add(Layer(root,"Local contact glint",CinematicVfxFoundationAuthoring.Sprite("Spark"),recipient,contact,contact+.07f,
                new Vector2(support?175:240,support?175:240),Vector2.zero,preset.Secondary,.8f,15));
            sprites.Add(Layer(root,"Elemental dissipating aftermath",preset.AftermathMask,recipient,contact+.09f,.98f,
                new Vector2(310,210),new Vector2(0,-25),preset.Primary,.33f,preset.Spin*.25f));
            score.Sprites = sprites.ToArray();
            score.Particles = new[] {
                ElementParticles(root,"Gathering motes",preset,caster,.04f,release,12,12,14,true),
                ElementParticles(root,"Delivery filament",preset,direct?caster:ranged?SkillAuthoredSequence.Anchor.Projectile:recipient,release,contact,20,32,30,true),
                ElementParticles(root,"Elemental aftermath",preset,recipient,contact+.04f,.98f,24,9,40,true)
            };
            score.UseParticleImpacts = true;
            var burst=ElementParticles(root,"Synchronized contact burst",preset,recipient,contact,.93f,32,0,preset.Speed,false);
            burst.Impact=true; burst.Essential=true;
            score.ImpactParticles = new[] { burst };
            score.Trails = new[] { Trail(root,preset,release,contact+.025f,support||skill.Kind==SkillKind.Debuff?recipient:SkillAuthoredSequence.Anchor.Projectile,
                ranged?0:skill.Kind==SkillKind.Shield?130:direct?70:95,ranged?18:10) };
            score.Meshes = new[] { GroundMesh(root,preset,recipient,contact,.94f) };
            if (SkillStatusPresentation.Supports(skill)) AuthorStatus(root,skill,preset,cues);
            // Existing optional GPU contact graph, always accompanied by the essential CPU burst.
            var graphAsset=AssetDatabase.LoadAssetAtPath<UnityEngine.VFX.VisualEffectAsset>(Root+"Art/VFX/SkillImpactGlints.vfx");
            if(graphAsset!=null)
            {
                var child=new GameObject("High tier contact glints"); child.layer=5; child.transform.SetParent(root.transform,false);
                child.transform.localScale=Vector3.one*24;
                var effect=child.AddComponent<UnityEngine.VFX.VisualEffect>(); effect.visualEffectAsset=graphAsset;
                var graph=child.AddComponent<SkillImpactGraph>(); graph.Configure(effect); score.ImpactGraph=graph;
            }
            score.ResetEffect();
        }

        private static SkillAuthoredSequence.SpriteTrack Layer(GameObject root,string name,Sprite sprite,SkillAuthoredSequence.Anchor anchor,
            float start,float end,Vector2 size,Vector2 offset,Color color,float alpha,float spin)
        {
            var track=Track(root,name,new[]{sprite},anchor,start,end,size,offset,1,false,false,
                Curve(0,.3f,.2f,.85f,.55f,1,1,1.16f),Curve(0,0,.12f,alpha,.6f,alpha*.75f,1,0));
            track.Image.color=color; track.Rotation=Curve(0,spin*.12f,1,spin); return track;
        }

        private static void EnsureImpactReactions()
        {
            foreach(string id in Ids)
            {
                string path=Root+"Prefabs/Skills/"+id+".prefab";
                var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(path);
                if(prefab.AuthoredSequence.ImpactParticles.Any(p=>p.OnlyWhenBlocked))continue;
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var owner=root.GetComponent<BattleSkillPresentation>();var score=owner.AuthoredSequence;
                    foreach(var impact in score.ImpactParticles)impact.SuppressWhenBlocked=true;
                    var quiet=ElementParticles(root,"Quiet ward contact reaction",score.ElementPreset,
                        BattleSkills.Find(id).Kind==SkillKind.Buff||BattleSkills.Find(id).Kind==SkillKind.Shield?SkillAuthoredSequence.Anchor.Caster:SkillAuthoredSequence.Anchor.Target,
                        owner.ContactTime,owner.ContactTime+.17f,8,0,8,false);
                    quiet.Impact=quiet.Essential=quiet.OnlyWhenBlocked=true;
                    var main=quiet.System.main;main.startSize=9;main.startColor=score.ElementPreset.Secondary;
                    var shape=quiet.System.shape;shape.shapeType=ParticleSystemShapeType.Circle;shape.radius=24;shape.arc=360;
                    var noise=quiet.System.noise;noise.enabled=false;
                    score.ImpactParticles=score.ImpactParticles.Concat(new[]{quiet}).ToArray();
                    score.ResetEffect();PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
        }

        internal static SkillAuthoredSequence.ParticleTrack ElementParticles(GameObject root,string name,ElementalVfxPreset preset,
            SkillAuthoredSequence.Anchor anchor,float start,float end,int count,float rate,float speed,bool loop)
        {
            var track=Particles(root,name,preset.ParticleMaterial,preset.ImpactMask,anchor,start,end,count,rate,speed,loop,preset.Primary);
            var system=track.System; var main=system.main; main.startColor=preset.Primary;
            main.startSize=new ParticleSystem.MinMaxCurve(6, preset.Formation==ElementalFormation.Miasma?40:18);
            main.startLifetime=new ParticleSystem.MinMaxCurve(.22f,.65f); main.gravityModifier=preset.Gravity;
            main.startRotation=new ParticleSystem.MinMaxCurve(-Mathf.PI,Mathf.PI);
            var rotation=system.rotationOverLifetime; rotation.enabled=true; rotation.z=preset.Spin*Mathf.Deg2Rad;
            var shape=system.shape;
            shape.shapeType=preset.Formation==ElementalFormation.Orbit?ParticleSystemShapeType.Donut:ParticleSystemShapeType.Circle;
            shape.radius=loop?45:7; shape.arc=preset.FanAngle;
            var velocity=system.velocityOverLifetime; velocity.space=ParticleSystemSimulationSpace.Local;
            switch(preset.Formation)
            {
                case ElementalFormation.Petals:
                    main.startSize3D=true;main.startSizeX=new ParticleSystem.MinMaxCurve(5,10);main.startSizeY=new ParticleSystem.MinMaxCurve(16,27);main.startSizeZ=1;
                    shape.radiusThickness=.15f;break;
                case ElementalFormation.Fountain:
                    velocity.enabled=true;velocity.y=22;main.gravityModifier=.25f;break;
                case ElementalFormation.Eruption:
                    shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=18;shape.rotation=new Vector3(-90,0,0);
                    velocity.enabled=true;velocity.y=35;main.gravityModifier=-.1f;break;
                case ElementalFormation.Crystal:
                    shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(65,8,4);main.gravityModifier=.5f;
                    main.startLifetime=new ParticleSystem.MinMaxCurve(.2f,.48f);break;
                case ElementalFormation.Cyclone:
                    shape.radius=55;shape.arc=360;velocity.enabled=true;velocity.orbitalZ=5;velocity.radial=-18;break;
                case ElementalFormation.Fork:
                    shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(85,2,1);
                    main.startSize3D=true;main.startSizeX=4;main.startSizeY=35;main.startSizeZ=1;
                    main.startLifetime=new ParticleSystem.MinMaxCurve(.07f,.16f);break;
                case ElementalFormation.Orbit:
                    shape.radius=60;shape.donutRadius=7;velocity.enabled=true;velocity.orbitalZ=2;velocity.radial=-6;break;
                case ElementalFormation.Miasma:
                    shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=55;main.startSize=new ParticleSystem.MinMaxCurve(24,45);
                    main.startLifetime=new ParticleSystem.MinMaxCurve(.55f,.85f);break;
                case ElementalFormation.Eclipse:
                    shape.shapeType=ParticleSystemShapeType.SphereShell;shape.radius=65;velocity.enabled=true;velocity.radial=-28;
                    main.startSize=new ParticleSystem.MinMaxCurve(18,32);break;
                case ElementalFormation.Radiance:
                    shape.shapeType=ParticleSystemShapeType.CircleEdge;shape.radius=12;shape.arc=360;
                    main.startSize=new ParticleSystem.MinMaxCurve(5,12);main.startLifetime=new ParticleSystem.MinMaxCurve(.14f,.32f);break;
            }
            var noise=system.noise; noise.enabled=preset.Formation==ElementalFormation.Miasma||preset.Formation==ElementalFormation.Fountain;
            noise.strength=preset.Formation==ElementalFormation.Miasma?12:5; noise.frequency=.3f; noise.quality=ParticleSystemNoiseQuality.Low;
            var renderer=system.GetComponent<ParticleSystemRenderer>(); renderer.sortingOrder=16;
            renderer.maxParticleSize=.12f;
            track.Essential=true; return track;
        }

        private static SkillAuthoredSequence.TrailTrack Trail(GameObject root,ElementalVfxPreset preset,float start,float end,SkillAuthoredSequence.Anchor anchor,float orbit,float width)
        {
            var child=new GameObject("Authored tapered elemental trail"); child.layer=5; child.transform.SetParent(root.transform,false);
            var line=child.AddComponent<LineRenderer>(); line.useWorldSpace=false; line.sharedMaterial=preset.ParticleMaterial;
            line.numCapVertices=2; line.numCornerVertices=2; line.textureMode=LineTextureMode.Stretch; line.sortingOrder=16;
            line.widthCurve=Curve(0,0,.6f,.6f,1,1); line.positionCount=0; line.enabled=false;
            return new SkillAuthoredSequence.TrailTrack { Line=line,Start=start,End=end,Anchor=anchor,OrbitRadius=orbit,Width=width,Tint=preset.Primary };
        }

        private static SkillAuthoredSequence.MeshTrack GroundMesh(GameObject root,ElementalVfxPreset preset,SkillAuthoredSequence.Anchor anchor,float start,float end)
        {
            string meshPath=CinematicVfxFoundationAuthoring.Root+"Materials/ContactAnnulus.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(mesh==null)
            {
                mesh=new Mesh { name="Cinematic contact annulus" }; const int segments=48;
                var vertices=new Vector3[segments*2]; var uv=new Vector2[vertices.Length]; var colors=new Color[vertices.Length]; var triangles=new int[segments*6];
                for(int i=0;i<segments;i++)
                {
                    float angle=i*Mathf.PI*2/segments; var p=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle));
                    vertices[i*2]=p*.5f; vertices[i*2+1]=p*.43f; uv[i*2]=(Vector2)vertices[i*2]+Vector2.one*.5f; uv[i*2+1]=(Vector2)vertices[i*2+1]+Vector2.one*.5f;
                    colors[i*2]=colors[i*2+1]=Color.white; int n=(i+1)%segments*2;
                    int j=i*6; triangles[j]=i*2;triangles[j+1]=n;triangles[j+2]=i*2+1;triangles[j+3]=n;triangles[j+4]=n+1;triangles[j+5]=i*2+1;
                }
                mesh.vertices=vertices;mesh.uv=uv;mesh.colors=colors;mesh.triangles=triangles;mesh.RecalculateBounds(); AssetDatabase.CreateAsset(mesh,meshPath);
            }
            string materialPath=CinematicVfxFoundationAuthoring.Root+"Materials/ContactAnnulus.mat";
            var material=CreateMaterial(materialPath,CinematicVfxFoundationAuthoring.Root+"Textures/Noise.png","Contact annulus");
            material.SetTexture("_BaseMap",Texture2D.whiteTexture); material.SetFloat("_Cull",0); EditorUtility.SetDirty(material);
            var child=new GameObject("Perspective contact shock ring",typeof(MeshFilter),typeof(MeshRenderer));child.layer=5;child.transform.SetParent(root.transform,false);
            child.GetComponent<MeshFilter>().sharedMesh=mesh; var renderer=child.GetComponent<MeshRenderer>(); renderer.sharedMaterial=material;
            renderer.sortingOrder=9; renderer.enabled=false;
            return new SkillAuthoredSequence.MeshTrack {Renderer=renderer,Anchor=anchor,Start=start,End=end,Size=new Vector2(390,115),Offset=new Vector2(0,-150),Tint=preset.Primary};
        }

        private static void AuthorStatus(GameObject root,BattleSkill skill,ElementalVfxPreset preset,AudioClip[] cues)
        {
            var status=SkillStatusPresentation.Create(root.transform,skill,preset.Primary);
            status.ConfigureArtwork(null);
            var rig=new GameObject("Persistent elemental aura",typeof(RectTransform),typeof(SkillAuraPresentation));rig.layer=5;rig.transform.SetParent(status.transform,false);
            var aura=rig.GetComponent<SkillAuraPresentation>(); aura.Preset=preset;
            var bands=new List<Image>();
            if(skill.Kind!=SkillKind.Shield)
                for(int i=0;i<3;i++)
                {
                    var t=Layer(rig,"Persistent energy band "+i,skill.Kind==SkillKind.Buff?CinematicVfxFoundationAuthoring.Sprite("Slash"):preset.AftermathMask,
                        SkillAuthoredSequence.Anchor.Caster,0,1,skill.Kind==SkillKind.Buff?new Vector2(75,170):new Vector2(220,115),Vector2.zero,preset.Primary,.3f,0);
                    bands.Add(t.Image);
                }
            aura.Bands=bands.ToArray();
            if(skill.Kind==SkillKind.Shield)
            {
                aura.Icons=new Image[3];
                for(int i=0;i<3;i++)
                {
                    var t=Layer(rig,"Orbiting psychic ward "+(i+1),preset.ImpactMask,SkillAuthoredSequence.Anchor.Caster,0,1,new Vector2(80,96),Vector2.zero,preset.Secondary,.8f,0);
                    var canvas=t.Image.gameObject.AddComponent<Canvas>(); canvas.overrideSorting=true; canvas.sortingOrder=14;
                    aura.Icons[i]=t.Image;
                }
            }
            var particles=ElementParticles(rig,"Persistent low overdraw energy",preset,SkillAuthoredSequence.Anchor.Caster,0,1,16,8,22,true);
            particles.System.transform.localPosition=new Vector3(0,120,-.1f); aura.Systems=new[]{particles.System};
            aura.Voice=rig.AddComponent<AudioSource>();aura.Voice.playOnAwake=false;aura.Voice.spatialBlend=0;
            aura.HitCue=cues[3];aura.ExitCue=cues[4];status.ConfigureAura(aura);status.gameObject.SetActive(false);
        }
    }
}
