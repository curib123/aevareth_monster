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
        public static Dictionary<string,AudioClip[]> Build()
        {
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
            var recipe=SkillVfxRecipes.For(skill);bool ultimate=skill.Role==SkillRole.Ultimate;
            double duration=phase==0?(ultimate?.52:.38):phase==1?.28:phase==2?(ultimate?.58:.38):phase==3?.30:.24;
            int count=(int)(Rate*duration);var samples=new double[count];
            uint random=unchecked((uint)(recipe.Seed+phase*73939));double lowNoise=0,previous=0,peak=0;
            double root=140+(recipe.Seed%73)+recipe.Variant*37;
            double rolePitch=skill.Role==SkillRole.Direct?.65:skill.Role==SkillRole.Shield?1.35:skill.Role==SkillRole.Buff?1.6:ultimate?.55:1;
            root*=rolePitch*(phase==4?1.7:phase==3?1.25:1);
            for(int i=0;i<count;i++)
            {
                double t=i/(double)Rate,u=t/duration;
                random^=random<<13;random^=random>>17;random^=random<<5;
                double noise=random/(double)uint.MaxValue*2-1;
                lowNoise=lowNoise*.87+noise*.13;double hiss=noise-lowNoise;
                double sweep=phase==0?.72+u*.8:phase==1?1.6-u*.9:phase==2?1.3-u*.6:1;
                double p=t*root*sweep,tone=Sine(p),texture;
                switch(skill.Element)
                {
                    case MapElement.Grass:texture=.48*lowNoise+.25*Sine(p*1.7)*Math.Exp(-u*6)+.13*hiss*Sine(t*43);break;
                    case MapElement.Water:texture=.44*Sine(p*1.4+Sine(t*9)*.75)+.25*lowNoise+.09*hiss;break;
                    case MapElement.Fire:texture=.48*lowNoise+.22*hiss*Math.Pow(Math.Abs(Sine(t*57)),5)+.24*Sine(p*.65);break;
                    case MapElement.Air:texture=.48*hiss*(.6+.4*Sine(t*13))+.25*lowNoise+.10*Sine(p*2.2);break;
                    case MapElement.Electric:texture=.29*Sine(p+Sine(p*3)*.7)+.28*hiss*Math.Pow(Math.Abs(Sine(t*73)),3)+.2*Sine(p*.5);break;
                    case MapElement.Ice:texture=.35*Sine(p*3.7)*Math.Exp(-u*5)+.28*Sine(p*5.1)*Math.Exp(-u*8)+.18*hiss;break;
                    case MapElement.Light:texture=.26*Sine(p*2)+.23*Sine(p*2.5)+.2*Sine(p*3)+.1*hiss;break;
                    case MapElement.Dark:texture=.42*Sine(p*.5+Sine(t*7)*.3)+.24*lowNoise+.17*Sine(p*1.01);break;
                    case MapElement.Poison:texture=.34*Sine(p*.8+Sine(t*16))+.3*lowNoise+.16*hiss*Math.Abs(Sine(t*19));break;
                    default:texture=.28*Sine(p*2+Sine(p*.51))+.25*Sine(p*2.03)+.17*Sine(p*3.01)+.09*hiss;break;
                }
                double body=phase==2?Sine(t*(ultimate?55:skill.Role==SkillRole.Direct?85:120)*(1-u*.4))*Math.Exp(-u*9)*.45:
                    phase==3?Sine(t*520)*Math.Exp(-u*8)*.28:phase==1?hiss*Math.Exp(-u*12)*.18:0;
                if(recipe.Self)texture=texture*.75+.22*Sine(p*3)*Math.Exp(-u*3);
                if(skill.Behavior==SkillBehavior.Drain)texture+=.12*Sine(p*(.5+u));
                if(skill.Behavior==SkillBehavior.Piercing)texture+=.12*Sine(p*4.1)*Math.Exp(-u*5);
                double envelope=phase==0?Math.Sin(Math.PI*u)*(.35+.65*u):Math.Exp(-u*(phase==4?4:phase==2?3:5));
                if(ultimate&&phase==2)envelope*=.8+.2*Math.Cos(u*Math.PI*8);
                double fade=Math.Min(1,t/.009)*Math.Min(1,(duration-t)/.022);
                double value=(texture+body)*envelope*fade;
                // Small low-pass keeps bright textures comfortable on phone speakers.
                value=value*.78+previous*.22;previous=value;samples[i]=value;peak=Math.Max(peak,Math.Abs(value));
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
