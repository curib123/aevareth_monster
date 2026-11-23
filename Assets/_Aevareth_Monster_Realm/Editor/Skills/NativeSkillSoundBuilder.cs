using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Original deterministic mono Foley textures; no recordings or external dependencies.</summary>
    public static class NativeSkillSoundBuilder
    {
        private const int Rate=22050;
        /// <summary>Repairs generated/legacy cue bindings without replacing custom artist clips.</summary>
        public static void BuildAndBind()
        {
            NativeSkillVfxSceneBuilder.RequireIsolation();
            var clips=Build();
            foreach(var skill in BattleSkills.All)
            {
                string path=ElementalSkillAssetBuilder.PrefabRoot+"/"+skill.Id+".prefab";
                var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(path);
                if(prefab==null)throw new InvalidOperationException("Missing skill prefab "+path);
                var serialized=new SerializedObject(prefab);bool changed=false;
                for(int phase=0;phase<5;phase++)
                {
                    var property=phase==4?serialized.FindProperty("_recoveryCue"):serialized.FindProperty("_cues").GetArrayElementAtIndex(phase);
                    var current=property.objectReferenceValue;
                    string currentPath=AssetDatabase.GetAssetPath(current);
                    if(current!=null&&!currentPath.StartsWith(ElementalSkillAssetBuilder.AudioRoot+"/",StringComparison.Ordinal))continue;
                    if(current==clips[skill.Id][phase])continue;
                    property.objectReferenceValue=clips[skill.Id][phase];changed=true;
                }
                if(changed){serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(prefab);}
            }
            AssetDatabase.SaveAssets();
        }
        public static Dictionary<string,AudioClip[]> Build()
        {
            NativeSkillVfxSceneBuilder.RequireIsolation();
            string directory=ElementalSkillAssetBuilder.AudioRoot+"/V2";
            StartupSceneBuilder.EnsureFolder(directory);
            var result=new Dictionary<string,AudioClip[]>(StringComparer.Ordinal);
            var paths=new Dictionary<string,string[]>(StringComparer.Ordinal);
            foreach(var skill in BattleSkills.All)
            {
                var skillPaths=new string[5];
                for(int phase=0;phase<5;phase++)
                {
                    string path=directory+"/"+skill.Id+"-"+new[]{"charge","release","impact","block","recovery"}[phase]+".wav";
                    byte[] wave=Synthesize(skill,phase);
                    if(!File.Exists(path)||!Same(File.ReadAllBytes(path),wave))File.WriteAllBytes(path,wave);
                    skillPaths[phase]=path;
                }
                paths.Add(skill.Id,skillPaths);
            }
            // Import in batches: avoid scanning the entire production library 1,200 times.
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach(var skillPaths in paths.Values)foreach(string path in skillPaths)
                {
                    var importer=(AudioImporter)AssetImporter.GetAtPath(path);
                    var settings=importer.defaultSampleSettings;
                    if(settings.loadType==AudioClipLoadType.DecompressOnLoad&&
                        settings.compressionFormat==AudioCompressionFormat.PCM&&
                        settings.sampleRateSetting==AudioSampleRateSetting.OverrideSampleRate&&
                        settings.sampleRateOverride==Rate&&importer.forceToMono&&!importer.loadInBackground)continue;
                    settings.loadType=AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat=AudioCompressionFormat.PCM;
                    settings.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate;settings.sampleRateOverride=Rate;
                    importer.defaultSampleSettings=settings;importer.forceToMono=true;importer.loadInBackground=false;
                    importer.SaveAndReimport();
                }
            }
            finally{AssetDatabase.StopAssetEditing();}
            foreach(var skill in BattleSkills.All)
            {
                var cues=new AudioClip[5];
                for(int phase=0;phase<5;phase++)
                {
                    cues[phase]=AssetDatabase.LoadAssetAtPath<AudioClip>(paths[skill.Id][phase]);
                    if(cues[phase]==null)throw new InvalidOperationException("Missing authored sound "+paths[skill.Id][phase]);
                }
                result.Add(skill.Id,cues);
            }
            return result;
        }
        private static bool Same(byte[] a,byte[] b)
        {if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
        private static double Sine(double phase)=>Math.Sin(phase*Math.PI*2);
        private static byte[] Synthesize(BattleSkill skill,int phase)
        {
            var recipe=SkillVfxRecipes.For(skill);bool ultimate=false;
            double duration=phase==0?(ultimate?.52:.38):phase==1?.28:phase==2?(ultimate?.58:.38):phase==3?.30:.24;
            int count=(int)(Rate*duration);var samples=new double[count];
            uint random=unchecked((uint)(recipe.Seed+phase*73939));double lowNoise=0,airNoise=0,previous=0,peak=0;
            double root=140+(recipe.Seed%73)+recipe.Variant*37;
            double rolePitch=skill.Role==SkillRole.Direct?.65:skill.Role==SkillRole.Shield?1.35:skill.Role==SkillRole.Buff?1.6:ultimate?.55:1;
            root*=rolePitch*(phase==4?1.7:phase==3?1.25:1);
            for(int i=0;i<count;i++)
            {
                double t=i/(double)Rate,u=t/duration;
                random^=random<<13;random^=random>>17;random^=random<<5;
                double noise=random/(double)uint.MaxValue*2-1;
                lowNoise=lowNoise*.91+noise*.09;airNoise=airNoise*.48+noise*.52;
                double hiss=airNoise-lowNoise;
                // Integrate the frequency ramp. Multiplying time by the instantaneous
                // frequency doubled the sweep slope and made releases turn backwards.
                double start=phase==0?.72:phase==1?1.6:phase==2?1.3:1;
                double slope=phase==0?.8:phase==1?-.9:phase==2?-.6:0;
                double p=root*(start*t+slope*t*t/(2*duration)),texture;
                switch(skill.Element)
                {
                    case MapElement.Grass:texture=.52*lowNoise+.22*Sine(p*1.73)*Math.Exp(-u*8)+.18*hiss*Math.Pow(Math.Abs(Sine(t*43)),4);break;
                    case MapElement.Water:texture=.27*Sine(p*1.41+Sine(t*9)*.5)+.38*lowNoise+.16*hiss*(.6+.4*Sine(t*21));break;
                    case MapElement.Fire:texture=.52*lowNoise+.3*hiss*Math.Pow(Math.Abs(Sine(t*57)),5)+.15*Sine(p*.65)*Math.Exp(-u*4);break;
                    case MapElement.Air:texture=.56*hiss*(.6+.4*Sine(t*13))+.3*lowNoise+.04*Sine(p*2.2);break;
                    case MapElement.Electric:texture=.18*Sine(p+Sine(p*3.1)*.7)+.38*hiss*Math.Pow(Math.Abs(Sine(t*73)),3)+.14*Sine(p*.5);break;
                    case MapElement.Ice:texture=.27*Sine(p*3.71)*Math.Exp(-u*7)+.21*Sine(p*5.13)*Math.Exp(-u*10)+.32*hiss;break;
                    case MapElement.Light:texture=.23*Sine(p*2.01)*Math.Exp(-u*2)+.21*Sine(p*2.76)*Math.Exp(-u*4)+.17*Sine(p*4.07)*Math.Exp(-u*6)+.15*hiss;break;
                    case MapElement.Dark:texture=.32*Sine(p*.5+Sine(t*7)*.2)+.36*lowNoise+.12*Sine(p*1.017);break;
                    case MapElement.Land:texture=.55*lowNoise+.2*Sine(p*.57)*Math.Exp(-u*12)+.12*hiss*Math.Exp(-u*20);break;
                    case MapElement.Dragonic:texture=.25*Sine(p*.83+Sine(p*1.7)*.4)+.26*lowNoise+.18*Sine(p*2.4)*Math.Exp(-u*6);break;
                    case MapElement.Mythic:texture=.19*Sine(p*1.5)+.17*Sine(p*2.51)*Math.Exp(-u*4)+.12*Sine(p*3.76)+.12*hiss;break;
                    case MapElement.Metal:texture=.3*Sine(p*.92)*Math.Exp(-u*5)+.18*Sine(p*2.54)*Math.Exp(-u*7)+.15*lowNoise;break;
                    case MapElement.Crystal:texture=.2*Sine(p*2.2)*Math.Exp(-u*5)+.16*Sine(p*3.3)*Math.Exp(-u*6)+.1*hiss;break;
                    case MapElement.Wood:texture=.4*lowNoise*Math.Exp(-u*10)+.22*Sine(p*.6)*Math.Exp(-u*9);break;
                    case MapElement.Glass:texture=.24*Sine(p*2.0)*Math.Exp(-u*3)+.08*hiss;break;
                    case MapElement.Hybrid:texture=.2*Sine(p*.75)+.2*Sine(p*1.5)*Math.Exp(-u*4)+.12*lowNoise;break;
                    case MapElement.Tech:texture=.22*Math.Sign(Sine(p*1.8))*Math.Exp(-u*8)+.15*Sine(p*.4);break;
                    case MapElement.Poison:texture=.22*Sine(p*.8+Sine(t*16))+.4*lowNoise+.22*hiss*Math.Abs(Sine(t*19));break;
                    default:texture=.21*Sine(p*2+Sine(p*.51))+.2*Sine(p*2.037)+.14*Sine(p*3.017)+.2*hiss;break;
                }
                double body=phase==2?Sine(t*(ultimate?55:skill.Role==SkillRole.Direct?85:120)*(1-u*.4))*Math.Exp(-u*9)*.45:
                    phase==3?Sine(t*520)*Math.Exp(-u*8)*.28:phase==1?hiss*Math.Exp(-u*12)*.18:0;
                // Role-specific envelopes distinguish heavy contact, breathable support
                // and narrow piercing attacks without adding a musical earcon.
                if(recipe.Self)texture=texture*.72+.16*Sine(p*3.17)*Math.Exp(-u*4);
                if(skill.Role==SkillRole.Direct)texture+=hiss*.22*Math.Exp(-u*18);
                if(skill.Role==SkillRole.Debuff)texture*=.78+.22*Math.Sin(u*Math.PI*5+recipe.Variant);
                if(skill.Role==SkillRole.Shield)texture+=.12*Sine(p*2.63)*Math.Exp(-u*9);
                if(skill.Behavior==SkillBehavior.Drain)texture+=.12*Sine(p*(.5+u));
                if(skill.Behavior==SkillBehavior.Piercing)texture+=.12*Sine(p*4.1)*Math.Exp(-u*5);
                double envelope=phase==0?Math.Pow(Math.Sin(Math.PI*u),.8)*(.3+.7*u):Math.Exp(-u*(phase==4?4:phase==2?3:5));
                if(ultimate&&phase==2)envelope*=.8+.2*Math.Cos(u*Math.PI*8);
                double fade=Math.Min(1,t/.009)*Math.Min(1,(duration-t)/.022);
                double value=(texture+body)*envelope*fade;
                // Small low-pass keeps bright textures comfortable on phone speakers.
                value=value*.74+previous*.26;previous=value;samples[i]=value;
            }
            // Short, dark early reflections give depth while leaving room for music.
            // They stay inside the authored clip, have no feedback, and cannot leak
            // into a future cast after pooled audio is cancelled.
            int first=(int)(Rate*(.017+(recipe.Seed%7)*.001));
            int second=(int)(Rate*(.033+(recipe.Seed%5)*.001));
            var dry=(double[])samples.Clone();
            double diffuse=recipe.Self?.13:phase==2?.10:.055;
            for(int i=0;i<count;i++)
            {
                double reflection=(i>=first?dry[i-first]:0)*diffuse+(i>=second?dry[i-second]:0)*diffuse*.45;
                samples[i]=(samples[i]+reflection)*Math.Min(1,(count-1-i)/(Rate*.022));
                peak=Math.Max(peak,Math.Abs(samples[i]));
            }
            samples[0]=samples[count-1]=0;
            double limit=phase==0?.30:phase==1?.40:phase==2?(ultimate?.56:.48):phase==3?.36:.22;
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count*2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
                writer.Write((short)1);writer.Write((short)1);writer.Write(Rate);writer.Write(Rate*2);
                writer.Write((short)2);writer.Write((short)16);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(count*2);
                foreach(double sample in samples)writer.Write((short)Math.Round(sample/Math.Max(.0001,peak)*limit*32767));
                return stream.ToArray();
            }
        }
    }
}
