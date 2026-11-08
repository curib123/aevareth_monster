using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>
    /// Second set of eight original, editor-authored skill scores. This tool changes
    /// existing canonical prefabs in place; no runtime screen objects or combat logic
    /// are created. Run explicitly in a clean, idle Unity Editor and commit the
    /// generated prefabs/audio/.meta files after native validation.
    /// </summary>
    public static class SecondBatchSkillAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string AudioRoot = Root + "Audio/Skills/SecondBatch/";
        private const string AtlasRoot = Root + "Art/VFX/SecondBatch/";
        private const string Label = "aevareth-skill-batch-02";
        public static readonly string[] SkillIds =
        {
            "grass-bramble-feast", "grass-earthguard", "grass-cleansing-grove",
            "grass-eroding-roots", "grass-worldroot-rupture",
            "water-aqua-slash", "water-tide-focus", "water-aqua-wall"
        };

        private sealed class Score
        {
            public readonly string Id;
            public readonly float Duration, Release, Contact, Recovery;
            public readonly int Style;
            public Score(string id, float duration, float release, float contact, float recovery, int style)
            { Id=id; Duration=duration; Release=release; Contact=contact; Recovery=recovery; Style=style; }
        }

        private static readonly Score[] Scores =
        {
            new Score("grass-bramble-feast",3.15f,.35f,.65f,.84f,0), // draining triple thorn strike
            new Score("grass-earthguard",2.55f,.34f,.67f,.84f,1), // earthen crown
            new Score("grass-cleansing-grove",2.75f,.36f,.68f,.85f,2), // cleansing canopy shield
            new Score("grass-eroding-roots",3.05f,.38f,.69f,.86f,3), // constricting root curse
            new Score("grass-worldroot-rupture",4.30f,.43f,.77f,.90f,4), // rising forest eruption
            new Score("water-aqua-slash",2.75f,.34f,.63f,.83f,5), // cresting water blade
            new Score("water-tide-focus",2.50f,.34f,.65f,.83f,6), // rhythmic tidal focus
            new Score("water-aqua-wall",2.65f,.36f,.68f,.86f,7) // rising liquid bulwark
        };

        [MenuItem("Tools/Aevareth/Skills/Author Next Eight Skill Cinematics")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            // Preflight every identity and required shared asset before touching a prefab.
            foreach(var score in Scores)
            {
                var skill=BattleSkills.Find(score.Id);
                var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab(score.Id));
                if(skill==null || owner==null || owner.SkillId!=score.Id || owner.Artwork==null)
                    throw new InvalidOperationException("Missing canonical skill/prefab/art: "+score.Id);
                if(owner.AuthoredSequence!=null &&
                    !AssetDatabase.GetLabels(owner.gameObject).Contains(Label))
                    throw new InvalidOperationException("Preserving existing custom animation: "+score.Id);
                if(AssetDatabase.LoadAssetAtPath<Texture2D>(Atlas(score.Id))==null)
                    throw new InvalidOperationException("Import the 16-frame Batch 02 ZIP before authoring: "+score.Id);
                var preset=Preset(skill);
                if(preset==null || preset.ParticleMaterial==null ||
                    preset.ChargeMask==null || preset.DeliveryMask==null ||
                    preset.ImpactMask==null || preset.AftermathMask==null)
                    throw new InvalidOperationException("Missing cinematic foundation preset: "+score.Id);
            }
            foreach(var name in new[]{"Circle","Ring","Slash","Spark","Cloud","Streak","Sigil"})
                if(CinematicVfxFoundationAuthoring.Sprite(name)==null)
                    throw new InvalidOperationException("Missing foundation mask "+name);
            Directory.CreateDirectory(AudioRoot);
            foreach(var score in Scores)
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab(score.Id));
                if(AssetDatabase.GetLabels(asset).Contains(Label))
                {
                    // Upgrade the first draft's procedural masks to the new artist
                    // supplied 16-frame atlas without replacing combat/prefab IDs.
                    var prior=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab(score.Id));
                    if(prior.AuthoredSequence==null || prior.AuthoredSequence.Sprites.Length!=4 ||
                        !prior.AuthoredSequence.Sprites.All(t=>t.Frames.Length==4))
                    {
                        var existingRoot=PrefabUtility.LoadPrefabContents(Prefab(score.Id));
                        try
                        {
                            InstallAtlas(existingRoot,score);
                            if(PrefabUtility.SaveAsPrefabAsset(existingRoot,Prefab(score.Id))==null)
                                throw new InvalidOperationException("Could not upgrade "+score.Id);
                        }
                        finally { PrefabUtility.UnloadPrefabContents(existingRoot); }
                    }
                    Validate(score);
                    continue;
                }
                var cues=CreateCues(score);
                var root=PrefabUtility.LoadPrefabContents(Prefab(score.Id));
                try
                {
                    Build(root,score,cues);
                    InstallAtlas(root,score);
                    if(PrefabUtility.SaveAsPrefabAsset(root,Prefab(score.Id))==null)
                        throw new InvalidOperationException("Failed to save "+score.Id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                asset=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab(score.Id));
                AssetDatabase.SetLabels(asset,AssetDatabase.GetLabels(asset).Concat(new[]{Label}).Distinct().ToArray());
                Validate(score);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_BATCH_02_AUTHORED: eight canonical prefabs, distinct cast scores, per-skill audio and head-anchored persistent status effects.");
        }

        public static string Atlas(string id)=>AtlasRoot+id+".png";
        private static string Prefab(string id)=>Root+"Prefabs/Skills/"+id+".prefab";
        private static ElementalVfxPreset Preset(BattleSkill skill)=>
            AssetDatabase.LoadAssetAtPath<ElementalVfxPreset>(
                CinematicVfxFoundationAuthoring.Root+"Presets/"+skill.Element+".asset");
        private static Sprite Mask(string name)=>CinematicVfxFoundationAuthoring.Sprite(name);

        private static void Build(GameObject root,Score spec,AudioClip[] cues)
        {
            var owner=root.GetComponent<BattleSkillPresentation>();
            var skill=BattleSkills.Find(spec.Id);
            var preset=Preset(skill);
            bool self=skill.Kind==SkillKind.Buff || skill.Kind==SkillKind.Shield;
            bool direct=skill.Kind==SkillKind.Direct;
            bool attack=skill.DealsDamage;
            var caster=SkillAuthoredSequence.Anchor.Caster;
            var target=SkillAuthoredSequence.Anchor.Target;
            var recipient=self?caster:target;
            var score=root.AddComponent<SkillAuthoredSequence>();
            score.ElementPreset=preset;
            score.QualityProfiles=new[]{"Low","Medium","High"}.Select(q=>
                AssetDatabase.LoadAssetAtPath<SkillVfxQualityProfile>(
                    CinematicVfxFoundationAuthoring.Root+"Quality/"+q+".asset")).ToArray();
            score.EmissionOffset=self?new Vector2(0,160):new Vector2(70,105);
            score.ProjectileArc=direct?0:spec.Style==4?105:spec.Style==3?50:65;
            score.ProjectileProgress=Curve(0,0,.25f,.08f,.7f,.74f,1,1);
            score.CasterLean=direct?Curve(0,0,.2f,-8,spec.Release,-13,spec.Contact,9,.82f,0,1,0):
                Curve(0,0,.16f,-4,spec.Release,-2,spec.Contact,3,1,0);
            score.CasterLift=direct?Curve(0,0,.20f,-8,spec.Release,5,spec.Contact,26,.80f,0,1,0):
                Curve(0,0,.22f,7,spec.Release,14,spec.Contact,0,1,0);
            score.CasterAdvance=direct?Curve(0,0,.22f,-.045f,spec.Release,-.075f,spec.Contact,.92f,.78f,.35f,1,0):
                Curve(0,0,1,0);
            score.CasterScaleX=Curve(0,1,spec.Release,1.045f,spec.Contact,1.012f,1,1);
            score.CasterScaleY=Curve(0,1,spec.Release,.97f,spec.Contact,1.02f,1,1);
            score.AuthoredTargetReaction=attack;
            score.TargetRecoil=attack?Curve(0,0,spec.Contact-.001f,0,spec.Contact,direct?30:42,.83f,0,1,0):Curve(0,0,1,0);
            score.TargetLift=attack?Curve(0,0,spec.Contact-.001f,0,spec.Contact,16,.88f,0,1,0):Curve(0,0,1,0);
            score.CameraZoom=Curve(0,1,spec.Release,1.04f,spec.Contact,spec.Style==4?1.13f:1.075f,.88f,1.02f,1,1);
            score.CameraPanX=Curve(0,0,spec.Release,10,spec.Contact,attack?-14:6,1,0);
            score.CameraPanY=Curve(0,0,spec.Release,-14,spec.Contact,attack?9:-12,1,0);
            score.CameraShake=attack?Curve(0,0,spec.Contact-.001f,0,spec.Contact,spec.Style==4?8:3,.88f,0,1,0):Curve(0,0,1,0);
            score.CameraTilt=attack?Curve(0,0,spec.Release,-.3f,spec.Contact,.6f,1,0):Curve(0,0,1,0);

            Color key=Color.Lerp(preset.Primary,preset.Secondary,.18f+(spec.Style%3)*.13f);
            Color highlight=Color.Lerp(preset.Secondary,Color.white,.23f);
            var layers=new List<SkillAuthoredSequence.SpriteTrack>();
            layers.Add(Layer(root,"01 - Gathering elemental sigil",preset.ChargeMask,caster,
                .05f,spec.Release,new Vector2(220,145),new Vector2(0,90),key,.52f,-95));
            layers.Add(Layer(root,"02 - Reversing charge crescent",Mask("Ring"),caster,
                .16f,spec.Release,new Vector2(170,100),new Vector2(0,125),highlight,.32f,180));

            // Each entry receives a distinct choreography, rather than the same
            // tinted projectile template or duplicated combat implementation.
            switch(spec.Style)
            {
                case 0: // Bramble Feast: three close strikes, then a life-drain curl.
                    for(int i=0;i<3;i++)layers.Add(Layer(root,"Thorn appetite strike "+(i+1),Mask("Slash"),target,
                        spec.Contact+i*.022f,spec.Contact+.17f+i*.022f,new Vector2(300-i*22,155),
                        new Vector2((i-1)*35,(i-1)*38),i==1?highlight:key,.85f,-85+i*80));
                    layers.Add(Layer(root,"Returning vine pulse",Mask("Ring"),caster,spec.Contact+.12f,.92f,
                        new Vector2(240,130),new Vector2(0,115),key,.43f,145));
                    break;
                case 1: // Earthguard: protected layered crown, not a body-sized barrier.
                    for(int i=0;i<3;i++)layers.Add(Layer(root,"Interlocking stone crown "+i,
                        i==1?Mask("Sigil"):Mask("Ring"),caster,spec.Release+i*.028f,.91f,
                        new Vector2(160+i*36,100+i*18),new Vector2(0,215+i*18),i==1?highlight:key,.73f,70+i*90));
                    break;
                case 2: // Cleansing Grove: shield petals converge to a bright center.
                    for(int i=0;i<3;i++)layers.Add(Layer(root,"Purifying canopy petal "+i,
                        i==1?Mask("Spark"):Mask("Slash"),caster,.27f+i*.048f,.91f,
                        new Vector2(150+i*27,140+i*12),new Vector2((i-1)*48,235),
                        i==1?highlight:key,.64f,(i-1)*112));
                    break;
                case 3: // Eroding Roots: ground snare rises into a compact curse sigil.
                    layers.Add(Layer(root,"Crawling wither filament",Mask("Streak"),SkillAuthoredSequence.Anchor.Projectile,
                        spec.Release,spec.Contact,new Vector2(230,70),Vector2.zero,key,.77f,-20));
                    for(int i=0;i<2;i++)layers.Add(Layer(root,"Binding curse ring "+i,Mask("Ring"),
                        target,spec.Contact-.05f+i*.04f,.91f,new Vector2(260+i*36,150+i*18),
                        new Vector2(0,155),i==0?key:highlight,.68f,(i==0?-1:1)*160));
                    break;
                case 4: // Worldroot Rupture: a giant widening eruption at the enemy.
                    layers.Add(Layer(root,"Worldroot energy seed",Mask("Sigil"),SkillAuthoredSequence.Anchor.Projectile,
                        spec.Release,spec.Contact,new Vector2(200,200),Vector2.zero,key,.75f,110));
                    for(int i=0;i<3;i++)layers.Add(Layer(root,"Ancient forest detonation "+i,
                        i==1?Mask("Spark"):Mask("Ring"),target,spec.Contact+i*.035f,
                        Mathf.Min(.98f,spec.Contact+.20f+i*.035f),
                        new Vector2(410+i*105,260+i*65),new Vector2(0,i*48-55),
                        i==1?highlight:key,.86f,40+i*48));
                    break;
                case 5: // Aqua Slash: converging diagonal tidal blades.
                    for(int i=0;i<3;i++)layers.Add(Layer(root,"Cresting water cut "+i,Mask("Slash"),
                        target,spec.Contact+i*.026f,spec.Contact+.19f+i*.026f,
                        new Vector2(355-i*35,200+i*15),new Vector2((i-1)*40,(i-1)*45),
                        i==1?highlight:key,.86f,-70+i*70));
                    layers.Add(Layer(root,"Displaced spray ripple",Mask("Ring"),target,spec.Contact+.12f,.92f,
                        new Vector2(380,150),Vector2.zero,highlight,.44f,60));
                    break;
                case 6: // Tide Focus: concentric quiet waves and floating droplets.
                    for(int i=0;i<3;i++)layers.Add(Layer(root,"Tidal focus harmonic "+i,Mask("Ring"),caster,
                        .24f+i*.045f,.91f,new Vector2(150+i*48,95+i*26),
                        new Vector2(0,220+i*22),i==1?highlight:key,.55f,(i==1?-1:1)*90));
                    break;
                case 7: // Aqua Wall: a vertical surge collapses into overhead ward.
                    for(int i=0;i<3;i++)layers.Add(Layer(root,"Rising water bulwark "+i,
                        i==1?Mask("Sigil"):Mask("Cloud"),caster,spec.Release+i*.045f,.91f,
                        new Vector2(210+i*30,175+i*35),new Vector2(0,220+i*10),
                        i==1?highlight:key,.63f,(i-1)*45));
                    break;
            }
            if(spec.Style==3 || spec.Style==4) // Projectile delivery belongs to offensive magic.
                layers.Add(Layer(root,"Elemental delivery streak",Mask("Streak"),
                    SkillAuthoredSequence.Anchor.Projectile,spec.Release,spec.Contact,
                    new Vector2(240,70),Vector2.zero,key,.65f,0));
            layers.Add(Layer(root,"Contact star",Mask("Spark"),recipient,spec.Contact,
                spec.Contact+.13f,new Vector2(self?195:265,self?180:265),
                self?new Vector2(0,215):Vector2.zero,highlight,.9f,20));
            layers.Add(Layer(root,"Dissolving motes",preset.AftermathMask,recipient,
                spec.Contact+.07f,.98f,new Vector2(self?180:330,self?130:215),
                self?new Vector2(0,230):Vector2.zero,key,.36f,95));
            score.Sprites=layers.ToArray();

            var motes=Particles(root,"Charge particles",preset.ParticleMaterial,preset.ImpactMask,
                caster,.08f,spec.Release,12,14,21,true,preset.Primary);
            var delivery=Particles(root,"Flow particles",preset.ParticleMaterial,preset.AftermathMask,
                direct?caster:recipient,spec.Release,spec.Contact,12,16,35,true,highlight);
            if(self){motes.Offset=new Vector2(0,165);delivery.Offset=new Vector2(0,210);}
            score.Particles=new[]{motes,delivery};
            var burst=Particles(root,"Contact burst",preset.ParticleMaterial,preset.ImpactMask,
                recipient,spec.Contact,.90f,16,0,spec.Style==4?105:62,false,highlight);
            burst.Impact=true;burst.Essential=true;burst.SuppressWhenBlocked=attack;
            if(self)burst.Offset=new Vector2(0,220);
            score.UseParticleImpacts=true;
            score.ImpactParticles=new[]{burst};
            if(attack)
            {
                var child=new GameObject("Tapered strike afterimage",typeof(LineRenderer));
                child.layer=root.layer;child.transform.SetParent(root.transform,false);
                var line=child.GetComponent<LineRenderer>();line.useWorldSpace=false;
                line.sharedMaterial=preset.ParticleMaterial;line.positionCount=0;
                line.widthCurve=Curve(0,0,.6f,.7f,1,0);line.enabled=false;
                line.sortingOrder=16;line.numCapVertices=2;
                score.Trails=new[]{new SkillAuthoredSequence.TrailTrack
                {
                    Line=line,Anchor=direct?caster:SkillAuthoredSequence.Anchor.Projectile,
                    Start=spec.Release,End=spec.Contact+.035f,Width=direct?13:18,
                    History=.05f,OrbitRadius=direct?48:0,Tint=key
                }};
            }
            owner.Configure(skill,null,null,owner.Artwork,cues[0],cues[1],cues[2],
                spec.Duration,cues[3],cues[4]);
            owner.ConfigureSequence(null,.08f,spec.Release,spec.Contact,spec.Recovery,1,.036f);
            owner.ConfigureAuthoredSequence(score);
            if(SkillStatusPresentation.Supports(skill))AddStatus(root,skill,preset,cues,spec.Style);
            score.ResetEffect();
        }

        /// <summary>
        /// Replace batch-02 procedural sample masks with the sixteen original
        /// atlas frames. Existing particle and camera tracks remain Inspector-owned.
        /// Reauthoring is permitted only on the batch-02 labeled prefabs.
        /// </summary>
        private static void InstallAtlas(GameObject root,Score spec)
        {
            var owner=root.GetComponent<BattleSkillPresentation>();
            var score=owner.AuthoredSequence;
            if(score==null)throw new InvalidOperationException("Author the sequence first: "+spec.Id);
            var skill=BattleSkills.Find(spec.Id);
            var frames=ImportFrames(Atlas(spec.Id),"b02-"+spec.Id);
            if(frames.Length!=16 || frames.Any(frame=>frame==null))
                throw new InvalidOperationException("Expected 16 frames for "+spec.Id);
            foreach(var previous in score.Sprites)
                if(previous!=null && previous.Image!=null)
                    UnityEngine.Object.DestroyImmediate(previous.Image.gameObject);
            bool self=skill.Kind==SkillKind.Shield || skill.Kind==SkillKind.Buff;
            bool ultimate=spec.Style==4;
            var caster=SkillAuthoredSequence.Anchor.Caster;
            var target=SkillAuthoredSequence.Anchor.Target;
            var projectile=SkillAuthoredSequence.Anchor.Projectile;
            var receiver=self?caster:target;
            Vector2 castSize= self?new Vector2(190,185):ultimate?
                new Vector2(420,395):new Vector2(345,325);
            Vector2 impactSize=ultimate?new Vector2(565,490):
                self?new Vector2(205,198):new Vector2(410,370);
            // The first 8 frames build energy, then contact peaks for 4
            // frames and the final 4 dissipate. Buff/shield cast sprites use
            // the same visible-head anchor as their persistent effect icons.
            score.AnchorCasterSpritesAboveMonster=self;
            score.CasterTopGap=12;
            var initial=skill.Kind==SkillKind.Debuff?target:caster;
            score.Sprites=new[]
            {
                Track(root,"Atlas - gather",frames.Take(4).ToArray(),initial,
                    .045f,spec.Release,castSize,
                    skill.Kind==SkillKind.Debuff?new Vector2(0,160):Vector2.zero,
                    4f/Mathf.Max(.1f,(spec.Release-.045f)*spec.Duration),
                    false,false,Curve(0,.55f,.8f,1,1,1.04f),
                    Curve(0,0,.16f,.82f,.9f,1,1,.94f)),
                Track(root,"Atlas - growing power",frames.Skip(4).Take(4).ToArray(),
                    self?caster:skill.Kind==SkillKind.Ranged?projectile:target,
                    spec.Release,spec.Contact,castSize,
                    skill.Kind==SkillKind.Debuff?new Vector2(0,155):Vector2.zero,
                    4f/Mathf.Max(.1f,(spec.Contact-spec.Release)*spec.Duration),
                    false,false,Curve(0,.82f,.6f,1.04f,1,1.12f),Curve(0,.9f,1,1)),
                Track(root,"Atlas - full activation",frames.Skip(8).Take(4).ToArray(),
                    receiver,spec.Contact,.87f,impactSize,
                    self?Vector2.zero:skill.Kind==SkillKind.Debuff?new Vector2(0,155):Vector2.zero,
                    4f/Mathf.Max(.1f,(.87f-spec.Contact)*spec.Duration),
                    false,false,Curve(0,.78f,.4f,1.04f,1,1.1f),Curve(0,1,.85f,1,1,.9f)),
                Track(root,"Atlas - dissipating fragments",frames.Skip(12).Take(4).ToArray(),
                    receiver,.87f,.995f,impactSize*.93f,
                    self?Vector2.zero:skill.Kind==SkillKind.Debuff?new Vector2(0,155):Vector2.zero,
                    4f/Mathf.Max(.1f,.125f*spec.Duration),false,false,
                    Curve(0,1,1,.78f),Curve(0,.86f,.42f,.6f,1,0))
            };
            if(SkillStatusPresentation.Supports(skill))
                InstallStatusAtlas(root,skill,frames,owner);
            score.ResetEffect();
        }

        private static void InstallStatusAtlas(GameObject root,BattleSkill skill,
            Sprite[] frames,BattleSkillPresentation owner)
        {
            var status=root.GetComponentInChildren<SkillStatusPresentation>(true);
            if(status==null)throw new InvalidOperationException("Missing persistent status prefab "+skill.Id);
            if(status.Aura!=null)
            {
                var oldAura=status.Aura;
                status.ConfigureAura(null);
                UnityEngine.Object.DestroyImmediate(oldAura.gameObject);
            }
            var art=status.Artwork;
            if(art!=null)
            {
                foreach(var loop in art.Loops)
                    if(loop.Image!=null)UnityEngine.Object.DestroyImmediate(loop.Image.gameObject);
                if(art.Reaction!=null)UnityEngine.Object.DestroyImmediate(art.Reaction.gameObject);
            }
            else art=status.gameObject.AddComponent<SkillPersistentArtwork>();
            art.FollowMonsterHead=true;art.HeadGap=12f;
            var active=frames.Skip(8).Take(4).ToArray();
            Vector2 size=skill.Kind==SkillKind.Debuff?new Vector2(165,158):
                skill.Kind==SkillKind.Shield?new Vector2(165,175):
                new Vector2(155,155);
            var icon=Track(status.gameObject,"Batch 02 overhead status",active,
                SkillAuthoredSequence.Anchor.Caster,0,1,size,Vector2.zero,6,true,false,
                Curve(0,1,1,1),Curve(0,1,1,1)).Image;
            art.Loops=new[]{new SkillPersistentArtwork.LoopTrack
            {
                Image=icon,Frames=active,Position=Vector2.zero,Size=size,
                MinimumHits=0,FramesPerSecond=6,Bob=1,Sway=0,
                ScalePulse=.014f,OpacityPulse=.05f,Opacity=.96f,CycleSeconds=.75f
            }};
            art.Reaction=Track(status.gameObject,"Batch 02 consumed hit and exit",
                frames.Skip(12).Take(4).ToArray(),
                SkillAuthoredSequence.Anchor.Caster,0,1,size,Vector2.zero,9,
                false,false,Curve(0,1,1,1),Curve(0,1,1,0)).Image;
            art.ReactionFrames=frames.Skip(12).Take(4).ToArray();
            art.ReactionOrigin=Vector2.zero;art.ReactionTravel=new Vector2(5,4);
            art.ExitTravel=new Vector2(0,12);art.ExitStartFrame=2;
            art.HitFrameCount=2;art.ReactionDuration=.34f;
            if(art.Voice==null)
                art.Voice=status.gameObject.AddComponent<AudioSource>();
            art.Voice.playOnAwake=false;art.Voice.loop=false;art.Voice.spatialBlend=0;
            art.HitCue=owner.Cue(3);art.ExitCue=owner.RecoveryCue;
            status.ConfigureArtwork(art);art.Stop();status.gameObject.SetActive(false);
        }

        private static SkillAuthoredSequence.SpriteTrack Layer(GameObject root,string name,Sprite sprite,
            SkillAuthoredSequence.Anchor anchor,float start,float end,Vector2 size,Vector2 offset,
            Color tint,float alpha,float rotation)
        {
            if(sprite==null)throw new InvalidOperationException("Missing authored sprite: "+name);
            var track=Track(root,name,new[]{sprite},anchor,start,end,size,offset,1,false,false,
                Curve(0,.38f,.35f,.92f,.72f,1,1,1.12f),
                Curve(0,0,.16f,alpha,.73f,alpha*.82f,1,0));
            track.Image.color=tint;track.Rotation=Curve(0,-rotation*.28f,1,rotation);
            return track;
        }

        private static void AddStatus(GameObject root,BattleSkill skill,
            ElementalVfxPreset preset,AudioClip[] cues,int style)
        {
            var status=root.GetComponentInChildren<SkillStatusPresentation>(true);
            if(status==null)
                throw new InvalidOperationException("Missing saved status template for "+skill.Id);
            // Do not replace pre-existing artist-authored status rigs.
            if(status.Artwork!=null || status.Aura!=null)return;
            var rig=new GameObject("Persistent overhead "+skill.Kind,
                typeof(RectTransform),typeof(SkillAuraPresentation));
            rig.layer=root.layer;rig.transform.SetParent(status.transform,false);
            var aura=rig.GetComponent<SkillAuraPresentation>();
            aura.Preset=preset;aura.FollowMonsterHead=true;aura.HeadGap=12f;
            aura.OrbitRadius=34;aura.OrbitHeight=40;aura.OrbitSpeed=.74f+style*.07f;
            var bands=new List<Image>();
            for(int i=0;i<2;i++)
            {
                string mask=skill.Kind==SkillKind.Debuff?"Cloud":
                    skill.Kind==SkillKind.Shield?"Ring":"Slash";
                var track=Layer(rig,"Overhead living band "+i,Mask(mask),
                    SkillAuthoredSequence.Anchor.Caster,0,1,
                    new Vector2(125+i*28,62+i*12),Vector2.zero,
                    i==0?preset.Primary:preset.Secondary,.42f,i==0?95:-120);
                track.Image.raycastTarget=false;
                bands.Add(track.Image);
            }
            aura.Bands=bands.ToArray();
            var icon=Layer(rig,"Overhead element sigil",Mask("Sigil"),
                SkillAuthoredSequence.Anchor.Caster,0,1,
                new Vector2(62,62),Vector2.zero,preset.Secondary,.82f,0);
            aura.Icons=new[]{icon.Image};
            var motes=Particles(rig,"Overhead ambient particles",preset.ParticleMaterial,
                preset.ImpactMask,SkillAuthoredSequence.Anchor.Caster,0,1,
                10,5,12,true,preset.Secondary);
            aura.Systems=new[]{motes.System};
            aura.Voice=rig.AddComponent<AudioSource>();
            aura.Voice.playOnAwake=false;aura.Voice.loop=false;aura.Voice.spatialBlend=0;
            aura.HitCue=cues[3];aura.ExitCue=cues[4];
            status.ConfigureAura(aura);status.gameObject.SetActive(false);
        }

        // Generate separate, deterministic original phase cues for every skill.
        // This is explicitly editor-only; the runtime only references imported WAVs.
        private static AudioClip[] CreateCues(Score spec)
        {
            var result=new AudioClip[5];
            string[] names={"Charge","Release","Impact","Block","Recovery"};
            for(int phase=0;phase<names.Length;phase++)
            {
                string path=AudioRoot+spec.Id+"-"+names[phase]+".wav";
                if(!File.Exists(path))WriteCue(path,spec.Style,phase);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var importer=AssetImporter.GetAtPath(path) as AudioImporter;
                if(importer==null)throw new InvalidOperationException("WAV import failed: "+path);
                importer.forceToMono=true;
                var settings=importer.defaultSampleSettings;
                settings.loadType=AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat=AudioCompressionFormat.ADPCM;
                settings.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate;
                settings.sampleRateOverride=22050;
                importer.defaultSampleSettings=settings;
                importer.SaveAndReimport();
                result[phase]=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if(result[phase]==null)throw new InvalidOperationException("Missing imported cue: "+path);
            }
            return result;
        }

        private static void WriteCue(string path,int style,int phase)
        {
            const int rate=22050;
            float[] duration={.48f,.35f,.43f,.28f,.52f};
            int samples=Mathf.CeilToInt(duration[phase]*rate);
            float fundamental=115f+style*17f+phase*45f;
            uint noise=(uint)(2003+style*771+phase*131);
            using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
            using(var writer=new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+samples*2);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
                writer.Write((short)1);writer.Write((short)1);writer.Write(rate);
                writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(samples*2);
                for(int i=0;i<samples;i++)
                {
                    float u=i/(float)samples,t=i/(float)rate;
                    float attack=Mathf.SmoothStep(0,1,Mathf.Clamp01(u/.09f));
                    float envelope=attack*Mathf.Pow(1-u,phase==2?.72f:1.25f);
                    float sweep=phase==0?(.7f+u*.8f):phase==2?(1.6f-u):1.15f;
                    float v=Mathf.Sin(2*Mathf.PI*fundamental*sweep*t);
                    v+=.27f*Mathf.Sin(2*Mathf.PI*(fundamental*2.02f)*t);
                    v+=.14f*Mathf.Sin(2*Mathf.PI*(fundamental*.52f)*t);
                    noise=unchecked(noise*1664525u+1013904223u);
                    float hiss=((noise&65535u)/32767.5f-1f)*(phase==2?.29f:.11f);
                    float pulse=phase==0?(.7f+.3f*Mathf.Sin(t*28)):1f;
                    float mixed=(v*.56f+hiss)*envelope*pulse;
                    writer.Write((short)Mathf.Clamp(mixed*16000f,-31000f,31000f));
                }
            }
        }

        public static void Validate(string id)
        {
            var spec=Scores.SingleOrDefault(s=>s.Id==id);
            if(spec==null)throw new ArgumentOutOfRangeException(nameof(id));
            Validate(spec);
        }

        private static void Validate(Score spec)
        {
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab(spec.Id));
            var skill=BattleSkills.Find(spec.Id);
            var sequence=owner!=null?owner.AuthoredSequence:null;
            if(owner==null || skill==null || owner.SkillId!=skill.Id ||
                sequence==null || owner.Artwork==null ||
                sequence.Sprites.Length!=4 || sequence.Sprites.Any(t=>t.Image==null ||
                    t.Frames.Length!=4 || t.Frames.Any(f=>f==null)) ||
                AssetDatabase.LoadAllAssetsAtPath(Atlas(spec.Id)).OfType<Sprite>().Count()!=16 ||
                sequence.Particles.Length!=2 || sequence.ImpactParticles.Length!=1 ||
                sequence.Particles.Any(t=>t.System==null) ||
                !sequence.ImpactParticles[0].Essential ||
                !sequence.UseParticleImpacts ||
                owner.Cues.Count!=4 || owner.Cues.Any(c=>c==null) ||
                owner.RecoveryCue==null || Mathf.Abs(owner.Duration-spec.Duration)>.005f ||
                Mathf.Abs(owner.ContactTime-spec.Contact)>.005f)
                throw new InvalidOperationException("Incomplete saved second-batch skill: "+spec.Id);
            if(SkillStatusPresentation.Supports(skill))
            {
                var status=owner.GetComponentInChildren<SkillStatusPresentation>(true);
                if(status==null || (status.Artwork==null && status.Aura==null) ||
                    status.Aura!=null && (!status.Aura.FollowMonsterHead || status.Aura.HeadGap>18f))
                    throw new InvalidOperationException("Missing overhead status for "+spec.Id);
            }
        }
    }
}
