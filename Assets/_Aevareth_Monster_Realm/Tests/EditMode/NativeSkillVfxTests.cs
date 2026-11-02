using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class NativeSkillVfxTests
    {
        private static IEnumerable<TestCaseData> Skills()
        {foreach(var skill in BattleSkills.All)yield return new TestCaseData(skill.Id).SetName("NativeLayers_"+skill.Id);}

        [TestCaseSource(nameof(Skills))]
        public void EveryAuthoredSkillHasBoundedNativeLayersAndAnAnimatedAccent(string id)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot+"/"+id+".prefab");
            Assert.That(prefab,Is.Not.Null);
            var particles=prefab.GetComponentsInChildren<ParticleSystem>(true);
            Assert.That(particles.Length,Is.InRange(4,5),id+" requires layered native particles.");
            Assert.That(particles.Sum(p=>p.main.maxParticles),Is.LessThanOrEqualTo(192));
            foreach(var system in particles)
            {
                Assert.That(system.collision.enabled,Is.False);Assert.That(system.lights.enabled,Is.False);
                var renderer=system.GetComponent<ParticleSystemRenderer>();
                Assert.That(renderer.sharedMaterial,Is.Not.Null);
                Assert.That(renderer.sharedMaterial.shader.name,Does.StartWith("Aevareth/"));
                Assert.That(renderer.shadowCastingMode,Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
            }
            Assert.That(prefab.GetComponentsInChildren<TrailRenderer>(true).Length,Is.InRange(1,2));
            var native=prefab.GetComponent<SkillVfxLayer>();
            Assert.That(native,Is.Not.Null);
            var animator=new SerializedObject(native).FindProperty("_animator").objectReferenceValue as Animator;
            Assert.That(animator,Is.Not.Null,id+" retains its original native accent animator.");
            Assert.That(animator.runtimeAnimatorController,Is.Not.Null);
        }

        [Test]
        public void NativeGroundReactionWidthUsesTheActualCanvasScale()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot+"/fire-ember-shot.prefab");
            var parent=new GameObject("Scaled native ground",typeof(RectTransform),typeof(Canvas));
            try
            {
                ((RectTransform)parent.transform).sizeDelta=new Vector2(1080,1920);parent.transform.localScale=Vector3.one*.01f;
                var instance=Object.Instantiate(prefab,parent.transform,false);
                instance.Sample(new Vector2(315,1040),new Vector2(805,1335),instance.LocalTime(.59f),false,false);
                var line=instance.GetComponentInChildren<LineRenderer>();
                Assert.That(line.widthMultiplier/line.transform.lossyScale.x,Is.LessThan(16),"Line widths must remain logical pixels as Canvas scale changes.");
            }
            finally{Object.DestroyImmediate(parent);}
        }

        [Test]
        public void NativeContactStartsAtTheActualImpactAndResetClearsPooledState()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot+"/fire-ember-shot.prefab");
            var parent=new GameObject("Native particle sampling",typeof(RectTransform),typeof(Canvas));
            try
            {
                ((RectTransform)parent.transform).sizeDelta=new Vector2(1080,1920);
                var instance=Object.Instantiate(prefab,parent.transform,false);
                var systems=instance.GetComponentsInChildren<ParticleSystem>(true);
                Assert.That(systems.Length,Is.GreaterThanOrEqualTo(4));
                var contact=systems.Single(p=>p.name=="Contact");
                var from=new Vector2(310,1010);var to=new Vector2(800,1320);
                instance.Sample(from,to,instance.LocalTime(.529f),false,false);Assert.That(contact.particleCount,Is.Zero);
                instance.Sample(from,to,instance.LocalTime(.53f),false,false);Assert.That(contact.particleCount,Is.GreaterThan(0));
                instance.ResetEffect();Assert.That(systems.Sum(p=>p.particleCount),Is.Zero);
                Assert.That(instance.GetComponentsInChildren<TrailRenderer>(true).Sum(t=>t.positionCount),Is.Zero);
                instance.gameObject.SetActive(false);instance.gameObject.SetActive(true);
                Assert.That(systems.Sum(p=>p.particleCount),Is.Zero);
            }
            finally{Object.DestroyImmediate(parent);}
        }

        [TestCase("water-bubble-shot", false)]
        [TestCase("electric-spark-bolt", true)]
        [TestCase("fire-ember-shot", false)]
        [TestCase("fire-blazing-claw", true)]
        public void AuthoredFramesStayWithTheLeadingDeliveryParticles(string id, bool mirrored)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot+"/"+id+".prefab");
            Assert.That(prefab,Is.Not.Null);
            var parent=new GameObject("Layered delivery",typeof(RectTransform),typeof(Canvas));
            try
            {
                ((RectTransform)parent.transform).sizeDelta=new Vector2(1080,1920);
                var instance=Object.Instantiate(prefab,parent.transform,false);
                var image=instance.transform.Find("Authored Impact Frames");
                var flight=instance.GetComponentsInChildren<ParticleSystem>(true).Single(p=>p.name=="Flight");
                var particles=new ParticleSystem.Particle[88];
                Vector2 from=mirrored?new Vector2(800,1320):new Vector2(310,1010);
                Vector2 to=mirrored?new Vector2(310,1010):new Vector2(800,1320);
                instance.BeginCast(1,false);
                foreach(float time in new[]{.40f,.48f,.529f})
                {
                    instance.Sample(from,to,instance.LocalTime(time),false,false);
                    Assert.That(flight.GetParticles(particles),Is.GreaterThan(0),id);
                    Vector3 lead=flight.transform.TransformPoint(particles[0].position);
                    Assert.That(Vector3.Distance(image.position,lead),Is.LessThan(100f),
                        id+" frame artwork must travel with the leading elemental particles.");
                }
                instance.Sample(from,to,instance.LocalTime(.53f),false,false);
                Vector2 expected=((RectTransform)instance.transform).rect.min+
                    Vector2.Scale(to/new Vector2(1080,1920),((RectTransform)instance.transform).rect.size);
                Assert.That(Vector2.Distance(((RectTransform)image).anchoredPosition,expected),Is.LessThan(.1f));
            }
            finally{Object.DestroyImmediate(parent);}
        }
        [Test] public void DirectTargetSlashesBeginAtContactInBothDirectionsForEveryDirectSkill()
        {
            var parent=new GameObject("Direct contact timing",typeof(RectTransform),typeof(Canvas));
            try
            {
                ((RectTransform)parent.transform).sizeDelta=new Vector2(1080,1920);
                foreach(var skill in BattleSkills.All.Where(s=>s.Role==SkillRole.Direct))
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot+"/"+skill.Id+".prefab");
                    var instance=Object.Instantiate(prefab,parent.transform,false);
                    try
                    {
                        var trails=instance.GetComponentsInChildren<TrailRenderer>(true);
                        foreach(bool mirrored in new[]{false,true})
                        {
                            Vector2 from=mirrored?new Vector2(800,1320):new Vector2(310,1010);
                            Vector2 to=mirrored?new Vector2(310,1010):new Vector2(800,1320);
                            foreach(float before in new[]{.27f,.40f,.529f})
                            {
                                instance.Sample(from,to,instance.LocalTime(before),false,false);
                                Assert.That(trails.Sum(t=>t.positionCount),Is.Zero,skill.Id+" must not slash the target before contact.");
                            }
                            instance.Sample(from,to,instance.LocalTime(.53f),false,false);
                            Assert.That(trails.Sum(t=>t.positionCount),Is.GreaterThan(0),skill.Id+" contact must show the slash.");
                            instance.Sample(from,to,instance.LocalTime(.56f),true,false);
                            Assert.That(trails.Sum(t=>t.positionCount),Is.Zero,"Reduced motion clears direct ribbons.");
                            instance.ResetEffect();
                        }
                    }
                    finally{Object.DestroyImmediate(instance.gameObject);}
                }
            }
            finally{Object.DestroyImmediate(parent);}
        }
    }
}
