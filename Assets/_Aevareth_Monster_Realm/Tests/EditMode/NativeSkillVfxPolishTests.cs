using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class NativeSkillVfxPolishTests
    {
        [Test]
        public void EveryNativeMoveHasFourAuthoredPhaseEnvelopesAndADistinctDesign()
        {
            var signatures=new HashSet<string>();
            foreach(var skill in BattleSkills.All)
            {
                var recipe=SkillVfxRecipes.For(skill);
                Assert.That(recipe.DesignVersion,Is.EqualTo(2),skill.Id);
                foreach(var curve in new[]{recipe.ChargeEnvelope,recipe.FlightEnvelope,recipe.ContactEnvelope,recipe.AfterglowEnvelope})
                {
                    Assert.That(curve,Is.Not.Null,skill.Id);
                    Assert.That(curve.length,Is.GreaterThanOrEqualTo(3),skill.Id);
                    Assert.That(curve.Evaluate(1),Is.EqualTo(0).Within(.001f),skill.Id+" must settle to transparent.");
                }
                string signature=recipe.Element+"/"+recipe.ChargeShape+"/"+recipe.FlightShape+"/"+recipe.ContactShape+"/"+recipe.AfterglowShape+"/"+recipe.Formation;
                Assert.That(signatures.Add(signature),Is.True,skill.Id+" repeats another move's phase design.");
                Assert.That(recipe.ContactEnvelope.Evaluate(0),Is.GreaterThan(0),skill.Id+" must read at contact.");
            }
            Assert.That(signatures.Count,Is.EqualTo(120));
        }

        [Test]
        public void AuthoredChargeEnvelopeControlsNativeAlphaAndReducedPresentationCapsIt()
        {
            var recipe=SkillVfxRecipes.For(BattleSkills.All.First());
            recipe.ChargeEnvelope=AnimationCurve.Constant(0,1,0);
            WithLayer(recipe,(layer,systems)=>
            {
                layer.Sample(new Vector2(310,1040),new Vector2(800,1330),.15f,false,false);
                var buffer=new ParticleSystem.Particle[88];
                int count=systems[0].GetParticles(buffer);
                Assert.That(count,Is.GreaterThan(0));
                Assert.That(buffer.Take(count).All(p=>p.startColor.a==0),Is.True,"Native samples must honor the authored envelope.");
            });
            recipe.ChargeEnvelope=AnimationCurve.Constant(0,1,1);
            WithLayer(recipe,(layer,systems)=>
            {
                layer.Sample(new Vector2(310,1040),new Vector2(800,1330),.15f,true,false);
                var buffer=new ParticleSystem.Particle[88];int count=systems[0].GetParticles(buffer);
                Assert.That(count,Is.LessThanOrEqualTo(6));
                Assert.That(buffer.Take(count).Max(p=>p.startColor.a),Is.LessThanOrEqualTo(100),"Reduced motion must retain quiet phase feedback.");
            });
        }

        [Test]
        public void EverySkillUsesBoundedQuietEdgeAtmosphereAndCanSeekAndReset()
        {
            foreach(var skill in BattleSkills.All)
                WithLayer(SkillVfxRecipes.For(skill),(layer,systems)=>
                {
                    var buffer=new ParticleSystem.Particle[88];
                    var from=new Vector2(310,1040);var to=new Vector2(800,1330);
                    layer.Begin(17,false);
                    layer.Sample(from,to,.20f,false,false);
                    int count=systems[3].GetParticles(buffer);
                    Assert.That(count,Is.EqualTo(skill.Role==SkillRole.Ultimate?12:8),skill.Id);
                    Assert.That(buffer.Take(count).Any(p=>p.position.y < -130f),Is.True,skill.Id+" should extend below the arena.");
                    Assert.That(buffer.Take(count).Any(p=>p.startColor.a>0),Is.True,skill.Id+" atmosphere must be visible.");
                    Assert.That(buffer.Take(count).Max(p=>p.startColor.a),Is.LessThanOrEqualTo(40),skill.Id+" atmosphere must not obscure the HUD.");
                    Vector3 position=buffer[0].position;
                    layer.Sample(from,to,.7f,false,false);
                    layer.Sample(from,to,.2f,false,false);systems[3].GetParticles(buffer);
                    Assert.That(buffer[0].position,Is.EqualTo(position),skill.Id+" must seek deterministically.");
                    layer.Sample(from,to,.2f,true,false);
                    Assert.That(systems[3].particleCount,Is.Zero,skill.Id+" reduced motion omits atmospheric movement.");
                    layer.Sample(from,to,.2f,false,false,true);count=systems[3].GetParticles(buffer);
                    Assert.That(buffer.Take(count).Max(p=>p.startColor.a),Is.LessThanOrEqualTo(20),skill.Id+" reduced flash must stay quiet.");
                    layer.Sample(from,to,.6f,false,false);
                    Assert.That(systems[3].particleCount,Is.LessThanOrEqualTo(36),skill.Id);
                    Assert.That(layer.LiveParticles,Is.LessThanOrEqualTo(192),skill.Id);
                    layer.Sample(from,to,1f,false,false);
                    Assert.That(layer.LiveParticles,Is.Zero,skill.Id+" pooled cast must settle completely.");
                });
        }

        [Test]
        public void MigratingLegacyRecipePreservesExistingTuningAndIsIdempotent()
        {
            var authored=SkillVfxRecipes.For(BattleSkills.All.First());
            var old=authored;old.DesignVersion=0;old.Size=2.15f;old.Bend=14;old.Primary=Color.magenta;
            old.ChargeEnvelope=null;old.ContactEnvelope=null;
            var upgraded=SkillVfxRecipes.UpgradeDesign(old,authored);
            Assert.That(upgraded.Size,Is.EqualTo(2.15f));Assert.That(upgraded.Bend,Is.EqualTo(14));
            Assert.That(upgraded.Primary,Is.EqualTo(Color.magenta));
            Assert.That(upgraded.DesignVersion,Is.EqualTo(2));Assert.That(upgraded.ChargeEnvelope,Is.Not.Null);
            upgraded.Intensity=.23f;upgraded.ContactEnvelope=AnimationCurve.Constant(0,1,.17f);
            var repeated=SkillVfxRecipes.UpgradeDesign(upgraded,authored);
            Assert.That(repeated.Intensity,Is.EqualTo(.23f));
            Assert.That(repeated.ContactEnvelope,Is.SameAs(upgraded.ContactEnvelope));
        }

        [Test]
        public void FlashReductionCapsNativeAlphaWithoutRemovingDeliveryMotion()
        {
            var recipe=SkillVfxRecipes.For(BattleSkills.All.First());
            recipe.ChargeEnvelope=AnimationCurve.Constant(0,1,1);recipe.FlightEnvelope=AnimationCurve.Constant(0,1,1);
            WithLayer(recipe,(layer,systems)=>
            {
                var from=new Vector2(310,1040);var to=new Vector2(800,1330);
                var buffer=new ParticleSystem.Particle[88];
                layer.Sample(from,to,.15f,false,false,true);
                int count=systems[0].GetParticles(buffer);
                Assert.That(count,Is.GreaterThan(6),"Flash reduction retains the ordinary formation count.");
                Assert.That(buffer.Take(count).Max(p=>p.startColor.a),Is.LessThanOrEqualTo(100));
                layer.Sample(from,to,.36f,false,false,true);count=systems[1].GetParticles(buffer);
                Assert.That(count,Is.GreaterThan(0),"Flash reduction retains moving delivery particles.");
                Vector3 first=buffer[0].position;
                Assert.That(buffer.Take(count).Max(p=>p.startColor.a),Is.LessThanOrEqualTo(100));
                layer.Sample(from,to,.44f,false,false,true);systems[1].GetParticles(buffer);
                Assert.That(buffer[0].position,Is.Not.EqualTo(first));
            });
        }

        [Test]
        public void RepeatedNativeAuthoringRetainsParticleObjectIdentityAndArtistModuleTuning()
        {
            var owner=new GameObject("Owned native hierarchy");
            try
            {
                var child=new GameObject("Charge");child.transform.SetParent(owner.transform,false);
                var authored=child.AddComponent<ParticleSystem>();authored.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=authored.main;main.maxParticles=17;main.startSize=42;
                child.transform.localPosition=new Vector3(12,34,0);
                var method=typeof(NativeSkillVfxSceneBuilder).GetMethod("Particles",BindingFlags.Static|BindingFlags.NonPublic);
                Assert.That(method,Is.Not.Null);
                var result=method.Invoke(null,new object[]{"Charge",owner.transform,40,null,0});
                Assert.That(result,Is.SameAs(authored),"Rerunning native authoring must preserve prefab local references.");
                Assert.That(owner.GetComponentsInChildren<ParticleSystem>().Length,Is.EqualTo(1));
                Assert.That(authored.main.maxParticles,Is.EqualTo(17));Assert.That(authored.main.startSize.constant,Is.EqualTo(42));
                Assert.That(child.transform.localPosition,Is.EqualTo(new Vector3(12,34,0)));
            }
            finally{Object.DestroyImmediate(owner);}
        }

        [Test]
        public void EveryMoveCanSeekBackwardRepeatAndClearWithinTheNativeParticleBudget()
        {
            foreach(var skill in BattleSkills.All)
                WithLayer(SkillVfxRecipes.For(skill),(layer,systems)=>
                {
                    var buffer=new ParticleSystem.Particle[88];
                    layer.Begin(17,false);
                    var from=new Vector2(310,1040);var to=new Vector2(800,1330);
                    layer.Sample(from,to,.529f,false,false);Assert.That(systems[2].particleCount,Is.Zero,skill.Id);
                    layer.Sample(from,to,.60f,false,false);
                    int count=systems[2].GetParticles(buffer);Assert.That(count,Is.GreaterThan(0),skill.Id);
                    Vector3 first=buffer[0].position;
                    layer.Sample(from,to,.84f,false,false);Assert.That(layer.LiveParticles,Is.LessThanOrEqualTo(192),skill.Id);
                    layer.Sample(from,to,.60f,false,false);systems[2].GetParticles(buffer);
                    Assert.That(buffer[0].position,Is.EqualTo(first),skill.Id+" must seek deterministically.");
                    layer.Sample(from,to,.60f,true,false);Assert.That(systems[2].particleCount,Is.LessThanOrEqualTo(10));
                    layer.ResetEffect();Assert.That(layer.LiveParticles,Is.Zero,skill.Id);
                });
        }

        private static void WithLayer(SkillVfxRecipe recipe,System.Action<SkillVfxLayer,ParticleSystem[]> verify)
        {
            var go=new GameObject("Native VFX contract",typeof(RectTransform),typeof(SkillVfxLayer));
            try
            {
                ((RectTransform)go.transform).sizeDelta=new Vector2(1080,1920);
                var systems=new ParticleSystem[4];int[] budgets={40,28,88,36};
                for(int i=0;i<systems.Length;i++)
                {
                    var child=new GameObject("Layer "+i);child.transform.SetParent(go.transform,false);
                    systems[i]=child.AddComponent<ParticleSystem>();
                    var main=systems[i].main;main.playOnAwake=false;main.maxParticles=budgets[i];
                    main.simulationSpace=ParticleSystemSimulationSpace.Local;
                    var emission=systems[i].emission;emission.enabled=false;
                    systems[i].Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                var layer=go.GetComponent<SkillVfxLayer>();layer.Configure(recipe,systems,null,null,null,null,null);
                verify(layer,systems);
            }
            finally{Object.DestroyImmediate(go);}
        }
    }
}
