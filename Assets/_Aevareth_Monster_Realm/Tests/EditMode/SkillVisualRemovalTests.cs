using System.IO;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillVisualRemovalTests
    {
        [Test]
        public void EverySkillRetainsItsRulesAndRuneWhileCinematicsAreAuthoredIndividually()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(SkillCueImportAuthoring.CatalogPath);
            Assert.That(catalog.Count, Is.EqualTo(BattleSkills.All.Count));
            foreach (var skill in BattleSkills.All)
            {
                Assert.That(skill.DisplayName, Is.Not.Empty, skill.Id);
                Assert.That(skill.Description, Is.Not.Empty, skill.Id);
                Assert.That(SkillArtworkView.Resolve(skill), Is.Not.Null, skill.Id);
                string root = "Assets/_Aevareth_Monster_Realm";
                var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(root + "/Prefabs/Skills/" + skill.Id + ".prefab");
                Assert.That(prefab, Is.Not.Null, skill.Id);
                Assert.That(prefab.SkillId, Is.EqualTo(skill.Id));
                Assert.That(catalog.Find(skill.Id), Is.SameAs(prefab));
                if (prefab.AuthoredSequence == null)
                    Assert.That(prefab.GetComponentInChildren<ParticleSystem>(true), Is.Null, skill.Id);
                else
                {
                    Assert.That(prefab.AuthoredSequence.Sprites, Is.Not.Empty, skill.Id);
                    foreach (var track in prefab.AuthoredSequence.Sprites)
                    {
                        Assert.That(track.Image, Is.Not.Null, skill.Id);
                        Assert.That(track.Frames, Is.Not.Empty, skill.Id);
                        foreach (var frame in track.Frames) Assert.That(frame, Is.Not.Null, skill.Id);
                    }
                }
                Assert.That(prefab.GetComponentInChildren<TrailRenderer>(true), Is.Null, skill.Id);
                var animators = prefab.GetComponentsInChildren<Animator>(true);
                var director = prefab.AuthoredSequence?.Director;
                if (director == null) Assert.That(animators, Is.Empty, skill.Id);
                else
                {
                    Assert.That(animators, Is.EqualTo(new[] { director.GetComponent<Animator>() }), skill.Id);
                    Assert.That(director.playOnAwake, Is.False, skill.Id);
                    Assert.That(director.timeUpdateMode, Is.EqualTo(DirectorUpdateMode.Manual), skill.Id);
                    Assert.That(director.playableAsset, Is.Not.Null, skill.Id);
                }
                Assert.That(prefab.GetComponentInChildren<BattleSkillGraphic>(true), Is.Null, skill.Id);
                Assert.That(prefab.GetComponentInChildren<SkillVfxLayer>(true), Is.Null, skill.Id);
                Assert.That(File.Exists(root + "/Art/VFX/" + skill.Id + "-impact.png"), Is.False, skill.Id);
                Assert.That(File.Exists(root + "/Animations/Skills/" + skill.Id + "-impact.anim"), Is.False, skill.Id);
                if (SkillStatusPresentation.Supports(skill))
                    Assert.That(prefab.GetComponentInChildren<SkillStatusPresentation>(true), Is.Not.Null, skill.Id);
            }
        }
    }
}
