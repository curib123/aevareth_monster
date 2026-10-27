using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit isolated upgrade; existing prefab objects and GUIDs are retained.</summary>
    public static class NativeSkillVfxSceneBuilder
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        private const string Art=Root+"/Art/VFX";
        private const string Anim=Root+"/Animations/Skills";
        public static void BuildAndRender(){Build();SkillPresentationPreviewSceneBuilder.RenderPreviews();}
        public static void Build(){BuildVfxOnly();}
        public static void BuildVfxOnly()
        {
            RequireIsolation();
            StartupSceneBuilder.EnsureFolder(Art);StartupSceneBuilder.EnsureFolder(Anim);
            Texture2D atlas=Atlas();Texture2D ribbon=Ribbon();
            Material glow=Material("Elemental Glow",atlas,1.25f,BlendMode.OneMinusSrcAlpha,.82f);
            Material mist=Material("Elemental Mist",atlas,.9f,BlendMode.OneMinusSrcAlpha);
            Material trailMaterial=Material("Elemental Ribbon",ribbon,1.25f,BlendMode.OneMinusSrcAlpha,.72f);
            AnimatorController controller=Controller();
            var audit=new List<Audit>();
            foreach(var skill in BattleSkills.All)
            {
                string path=ElementalSkillAssetBuilder.PrefabRoot+"/"+skill.Id+".prefab";
                GameObject root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var presentation=root.GetComponent<BattleSkillPresentation>();
                    var native=root.GetComponent<SkillVfxLayer>();
                    if(native==null)native=root.AddComponent<SkillVfxLayer>();
                    var recipe=SkillVfxRecipes.UpgradeDesign(native.Recipe,SkillVfxRecipes.For(skill));
                    // Upgrade owned components in place: local IDs, external references and
                    // artists' module/material/transform/clip/timing/audio tuning survive reruns.
                    var layersRoot=Child(root.transform,"Native Elemental Layers");
                    var systems=new ParticleSystem[4];int[] budgets={40,28,88,36};
                    string[] names={"Charge","Flight","Contact","Aftermath"};
                    for(int layer=0;layer<systems.Length;layer++)
                        systems[layer]=Particles(names[layer],layersRoot,budgets[layer],layer==3?mist:glow,
                            layer==3?12:layer==0&&recipe.Self?10:(int)skill.Element);
                    var trails=new TrailRenderer[2];
                    for(int i=0;i<2;i++)
                    {
                        var child=Child(layersRoot,"Energy Ribbon "+(i+1));
                        var trail=child.GetComponent<TrailRenderer>();
                        if(trail!=null){trails[i]=trail;continue;}
                        trail=child.gameObject.AddComponent<TrailRenderer>();trail.sharedMaterial=trailMaterial;
                        trail.time=.35f;trail.minVertexDistance=1;trail.emitting=false;trail.autodestruct=false;
                        trail.alignment=LineAlignment.View;trail.textureMode=LineTextureMode.Stretch;
                        trail.numCapVertices=2;trail.numCornerVertices=2;
                        trail.widthCurve=AnimationCurve.Linear(0,1,1,0);
                        trail.shadowCastingMode=ShadowCastingMode.Off;trail.receiveShadows=false;
                        trail.lightProbeUsage=LightProbeUsage.Off;trail.reflectionProbeUsage=ReflectionProbeUsage.Off;
                        trail.sortingOrder=1002+i;trails[i]=trail;
                    }
                    var ring=Child(layersRoot,"Ground Reaction");
                    var ground=ring.GetComponent<LineRenderer>();
                    if(ground==null)
                    {
                        ground=ring.gameObject.AddComponent<LineRenderer>();ground.sharedMaterial=trailMaterial;
                        ground.useWorldSpace=false;ground.loop=true;ground.positionCount=0;
                        ground.alignment=LineAlignment.View;ground.textureMode=LineTextureMode.Stretch;
                        ground.numCornerVertices=2;ground.shadowCastingMode=ShadowCastingMode.Off;
                        ground.receiveShadows=false;ground.lightProbeUsage=LightProbeUsage.Off;
                        ground.reflectionProbeUsage=ReflectionProbeUsage.Off;ground.sortingOrder=999;
                    }
                    var accentRect=Child(root.transform,"Animated Cast Accent",true) as RectTransform;
                    var glyph=Child(accentRect,"Glyph",true) as RectTransform;
                    var image=glyph.GetComponent<Image>();
                    if(image==null)
                    {
                        image=glyph.gameObject.AddComponent<Image>();glyph.sizeDelta=new Vector2(180,180);
                        image.sprite=presentation.Artwork;image.color=Color.clear;image.preserveAspect=true;image.raycastTarget=false;
                    }
                    var animator=accentRect.GetComponent<Animator>();
                    if(animator==null)
                    {
                        animator=accentRect.gameObject.AddComponent<Animator>();accentRect.sizeDelta=new Vector2(180,180);
                        animator.updateMode=AnimatorUpdateMode.UnscaledTime;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    }
                    if(animator.runtimeAnimatorController==null)animator.runtimeAnimatorController=controller;
                    native.Configure(recipe,systems,trails,ground,animator,accentRect,image);
                    presentation.ConfigureNative(native);
                    int particleBudget=root.GetComponentsInChildren<ParticleSystem>(true).Sum(p=>p.main.maxParticles);
                    int trailBudget=root.GetComponentsInChildren<TrailRenderer>(true).Length;
                    if(particleBudget>192||trailBudget>2)
                        throw new InvalidOperationException(skill.Id+" exceeds the native mobile budget; preserve and review the authored modules before rebuilding.");
                    if(PrefabUtility.SaveAsPrefabAsset(root,path)==null)throw new InvalidOperationException("Cannot upgrade "+path);
                    audit.Add(new Audit{Id=skill.Id,Motif=recipe.Motif,Element=Elements.DisplayName(skill.Element),
                        Role=skill.Role.ToString(),Behavior=skill.Behavior.ToString(),ParticleBudget=particleBudget,
                        TrailBudget=trailBudget,Seed=recipe.Seed,Prefab=path,Guid=AssetDatabase.AssetPathToGUID(path),
                        DesignVersion=recipe.DesignVersion,Charge=recipe.ChargeShape.ToString(),Flight=recipe.FlightShape.ToString(),
                        Contact=recipe.ContactShape.ToString(),Afterglow=recipe.AfterglowShape.ToString()});
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(!string.IsNullOrEmpty(output))
            {Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"native-vfx-audit.json"),JsonUtility.ToJson(new AuditDocument{Skills=audit.ToArray()},true));}
            Debug.Log("Upgraded "+audit.Count+" existing skill prefabs with bounded native elemental layers.");
        }
        private static Transform Child(Transform parent,string name,bool rect=false)
        {
            var existing=parent.Find(name);if(existing!=null)return existing;
            var go=rect?new GameObject(name,typeof(RectTransform)):new GameObject(name);
            go.layer=5;go.transform.SetParent(parent,false);return go.transform;
        }
        internal static void RequireIsolation()
        {
            if(PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")
                throw new InvalidOperationException("Native skill authoring requires the isolated validation project.");
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Author skills outside Play Mode.");
        }
        private static ParticleSystem Particles(string name,Transform parent,int budget,Material material,int tile)
        {
            var child=Child(parent,name);var go=child.gameObject;
            var system=go.GetComponent<ParticleSystem>();
            if(system!=null)return system;
            system=go.AddComponent<ParticleSystem>();
            var main=system.main;main.loop=false;main.playOnAwake=false;main.duration=1.6f;
            main.startLifetime=1;main.startSpeed=0;main.startSize=24;main.maxParticles=budget;
            main.simulationSpace=ParticleSystemSimulationSpace.Local;main.scalingMode=ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime=true;main.stopAction=ParticleSystemStopAction.None;
            var emission=system.emission;emission.enabled=false;
            var shape=system.shape;shape.enabled=false;
            var sheet=system.textureSheetAnimation;sheet.enabled=true;sheet.numTilesX=4;sheet.numTilesY=4;
            // Particle sheets enumerate from the top; the baked texture is authored bottom-up.
            int frame=(3-tile/4)*4+tile%4;
            sheet.animation=ParticleSystemAnimationType.WholeSheet;sheet.frameOverTime=0;sheet.startFrame=frame/16f;
            var color=system.colorOverLifetime;color.enabled=true;
            var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.82f,.65f),new GradientAlphaKey(0,1)});
            color.color=gradient;
            var size=system.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,.3f));
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;
            renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.alignment=ParticleSystemRenderSpace.View;
            renderer.maxParticleSize=.25f;renderer.minParticleSize=0;renderer.sortingOrder=name=="Aftermath"?1000:1001;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>{ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV});
            system.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);return system;
        }
        private static Material Material(string name,Texture texture,float glow,BlendMode destination,float rim=0)
        {
            string path=Art+"/"+name.Replace(' ','-').ToLowerInvariant()+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material!=null)return material;
            var shader=Shader.Find("Aevareth/Elemental Cast");if(shader==null)throw new InvalidOperationException("Elemental shader did not import.");
            material=new Material(shader);AssetDatabase.CreateAsset(material,path);
            material.shader=shader;material.SetTexture("_MainTex",texture);material.SetFloat("_Glow",glow);
            material.SetFloat("_Rim",rim);
            material.SetFloat("_DstBlend",(float)destination);EditorUtility.SetDirty(material);return material;
        }
        private static AnimatorController Controller()
        {
            string clipPath=Anim+"/ElementalCastAccent.anim";
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if(clip==null)
            {
                clip=new AnimationClip{name="Elemental Cast Accent",frameRate=30};AssetDatabase.CreateAsset(clip,clipPath);
                clip.SetCurve("Glyph",typeof(Image),"m_Color.a",new AnimationCurve(new Keyframe(0,0),new Keyframe(.15f,.28f),new Keyframe(.27f,0),new Keyframe(.52f,0),new Keyframe(.55f,.5f),new Keyframe(.78f,0),new Keyframe(1,0)));
                foreach(string axis in new[]{"x","y"})clip.SetCurve("Glyph",typeof(Transform),"m_LocalScale."+axis,
                    new AnimationCurve(new Keyframe(0,.65f),new Keyframe(.27f,1.15f),new Keyframe(.53f,.8f),new Keyframe(.78f,1.5f),new Keyframe(1,1)));
                clip.SetCurve("Glyph",typeof(Transform),"localEulerAnglesRaw.z",AnimationCurve.Linear(0,-12,1,16));
                EditorUtility.SetDirty(clip);
            }
            string path=Anim+"/ElementalCastAccent.controller";
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if(controller==null)
            {
                controller=AnimatorController.CreateAnimatorControllerAtPath(path);
                var state=controller.layers[0].stateMachine.AddState("Cast");state.motion=clip;
                controller.layers[0].stateMachine.defaultState=state;
            }
            return controller;
        }
        private static Texture2D Atlas()
        {
            string path=Art+"/elemental-shapes.png";
            var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(existing!=null)return existing;
            const int cell=128;var texture=new Texture2D(cell*4,cell*4,TextureFormat.RGBA32,false);
            var pixels=new Color32[cell*4*cell*4];
            for(int tile=0;tile<16;tile++)for(int y=0;y<cell;y++)for(int x=0;x<cell;x++)
            {
                float px=(x+.5f)/cell*2-1,py=(y+.5f)/cell*2-1;
                float radius=Mathf.Sqrt(px*px+py*py),angle=Mathf.Atan2(py,px);
                float edge=0;
                switch(tile)
                {
                    case 0:edge=1-Mathf.Sqrt(px*px*2+py*py*.7f);edge*=1-Mathf.Abs(px)*.4f;break;
                    case 1:edge=1-Mathf.Sqrt(px*px*1.5f+Mathf.Pow(py+.12f,2)*.8f);edge-=Mathf.Max(0,py)*Mathf.Abs(px)*.5f;break;
                    case 2:edge=1-Mathf.Sqrt(px*px*1.4f+Mathf.Pow(py+.16f,2)*.8f)-Mathf.Sin(py*8+px*4)*.09f;break;
                    case 3:edge=1-Mathf.Sqrt(px*px*.7f+py*py*4)-Mathf.Sin(px*5)*py*.4f;break;
                    case 4:edge=.25f-Mathf.Abs(px+Mathf.Sin(py*5)*.22f);edge*=1-Mathf.Abs(py);break;
                    case 5:edge=1-Mathf.Abs(px)*1.4f-Mathf.Abs(py)*.8f;break;
                    case 6:edge=Mathf.Max(.16f-Mathf.Abs(px),.16f-Mathf.Abs(py))*(1-radius);edge+=Mathf.Pow(Mathf.Max(0,1-radius),4)*.5f;break;
                    case 7:edge=1-radius+Mathf.Sin(angle*3+radius*9)*.12f;break;
                    case 8:edge=1-radius+Mathf.Sin(angle*5)*.08f;break;
                    case 9:edge=.16f-Mathf.Abs(radius-.65f);edge=Mathf.Max(edge,Mathf.Max(.08f-Mathf.Abs(px),.08f-Mathf.Abs(py))*(1-radius));break;
                    case 10:edge=.18f-Mathf.Abs(radius-.62f);break;
                    case 11:edge=Mathf.Max(.12f-Mathf.Abs(px),.12f-Mathf.Abs(py))*(1-radius);break;
                    case 12:edge=1-radius+Mathf.Sin(px*15+py*9)*Mathf.Sin(py*14-px*6)*.13f;break;
                    case 13:edge=1-Mathf.Abs(px)*1.2f-Mathf.Abs(py)*1.1f;break;
                    default:edge=1-radius;break;
                }
                float alpha=Mathf.Clamp01(edge*5)*Mathf.Clamp01((1-radius)*8);
                if(tile==12)alpha=Mathf.Pow(Mathf.Clamp01(edge),1.8f)*.7f;
                float grain=.9f+.1f*Mathf.Sin(x*3.19f+y*7.13f+tile);
                byte value=(byte)Mathf.Clamp((.73f+Mathf.Max(0,edge)*.27f)*grain*255,0,255);
                int offset=(tile/4*cell+y)*(cell*4)+tile%4*cell+x;
                pixels[offset]=new Color32(value,value,value,(byte)(alpha*255));
            }
            texture.SetPixels32(pixels);texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
            return Import(path);
        }
        private static Texture2D Ribbon()
        {
            string path=Art+"/elemental-ribbon.png";
            var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(existing!=null)return existing;
            var texture=new Texture2D(256,32,TextureFormat.RGBA32,false);var pixels=new Color32[256*32];
            for(int y=0;y<32;y++)for(int x=0;x<256;x++)
            {
                float side=Mathf.Pow(Mathf.Max(0,1-Mathf.Abs((y+.5f)/16-1)),1.8f);
                float tail=Mathf.SmoothStep(0,.12f,(x+.5f)/256)*Mathf.SmoothStep(0,.08f,1-(x+.5f)/256);
                float grain=.88f+.12f*Mathf.Sin(x*.43f+y*.6f);
                pixels[y*256+x]=new Color32(255,255,255,(byte)(side*tail*grain*255));
            }
            texture.SetPixels32(pixels);texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);return Import(path);
        }
        private static Texture2D Import(string path)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Default;
            importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=true;
            importer.mipmapEnabled=false;importer.isReadable=false;importer.wrapMode=TextureWrapMode.Clamp;
            importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        [Serializable] private sealed class AuditDocument{public Audit[] Skills;}
        [Serializable] private sealed class Audit
        {public string Id,Motif,Element,Role,Behavior,Prefab,Guid,Charge,Flight,Contact,Afterglow;public int ParticleBudget,TrailBudget,Seed,DesignVersion;}
    }
}
