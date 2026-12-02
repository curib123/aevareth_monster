using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class GrassSkillPlaytestTests
    {
        [TestCase("grass-leaf-dart", 2.6f)]
        [TestCase("grass-seed-lance", 3.1f)]
        public void SavedCinematicHasDistinctFramesAudioAndCleanReset(string id, float duration)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            var prefab = catalog.Find(id);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.Duration, Is.EqualTo(duration).Within(.001));
            Assert.That(prefab.Cues.Append(prefab.RecoveryCue).Distinct().Count(), Is.EqualTo(5));
            Assert.That(prefab.Cues.Append(prefab.RecoveryCue).All(clip => clip != null && clip.length > 0), Is.True);
            var instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                ((RectTransform)instance.transform).sizeDelta = new Vector2(1080, 1920);
                var score = instance.AuthoredSequence;
                Assert.That(score, Is.Not.Null);
                Assert.That(score.Sprites.All(track => track.Frames.Length > 0 && track.Frames.All(frame => frame != null)), Is.True);
                foreach (bool reversed in new[] { false, true })
                {
                    Vector2 from = reversed ? new Vector2(800, 1300) : new Vector2(300, 850);
                    Vector2 to = reversed ? new Vector2(300, 850) : new Vector2(800, 1300);
                    foreach (var track in score.Sprites)
                    {
                        float end = track.EndAtContact ? Mathf.Min(track.End, prefab.ContactTime) : track.End;
                        score.Sample(from, to, (track.Start + end) / 2, duration,
                            prefab.LocalTime(.27f), prefab.LocalTime(.53f), false, false);
                        if (track.Suppressed)
                        {
                            Assert.That(track.Image.enabled, Is.False, "Replaced contact artwork remains retained but inactive.");
                            continue;
                        }
                        Assert.That(track.Image.enabled, Is.True);
                        Assert.That(track.Image.color.a, Is.GreaterThan(0));
                    }
                    score.Sample(from, to, .7f, duration, prefab.LocalTime(.27f), prefab.LocalTime(.53f), true, true);
                    Assert.That(score.Particles.Concat(score.ImpactParticles).Where(track => !track.Essential)
                        .All(track => track.System.particleCount == 0), Is.True);
                    score.ResetEffect();
                    Assert.That(score.Sprites.All(track => !track.Image.enabled), Is.True);
                    Assert.That(score.Particles.Concat(score.ImpactParticles).All(track => track.System.particleCount == 0), Is.True);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(instance.gameObject); }
        }

        [Test] public void DeviceSaveReloadsWithCoinsThreeEquippedGrassMonstersAndAllWorldsOpen()
        {
            string directory = Path.Combine(JourneySavePaths.DirectoryPath, "grass-fixture-" + Guid.NewGuid().ToString("N"));
            GrassSkillPlaytestData.Create(directory);
            var session = new WorldSession(Path.Combine(directory, "world-progress.json"));
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.Coins, Is.EqualTo(1000000));
            Assert.That(session.Progress.CompletedNodes, Is.Empty);
            Assert.That(session.CampaignCompleted, Is.False);
            Assert.That(session.Progress.EquippedMonsterIds, Is.EqualTo(GrassSkillPlaytestData.Monsters));
            for (int index = 0; index < GrassSkillPlaytestData.Monsters.Length; index++)
            {
                string id = GrassSkillPlaytestData.Monsters[index];
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/" + id + ".asset");
                Assert.That(session.Progress.GetMonsterLevel(id), Is.EqualTo(100));
                var equipped = session.Progress.GetEquippedSkills(monster);
                Assert.That(equipped.Select(skill => skill?.Id), Is.EqualTo(GrassSkillPlaytestData.EquippedLoadouts[index]));
                Assert.That(equipped.All(skill => skill.Element == MapElement.Grass), Is.True, id);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition", new[] { "Assets/_Aevareth_Monster_Realm/Data/Adventure" }))
                Assert.That(session.IsWorldUnlocked(AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))), Is.True);
            Assert.That(new JourneyProfileStore(Path.Combine(directory, "journey-profile.json")).Load().OnboardingStage, Is.EqualTo(JourneyOnboardingStage.Complete));
            Assert.Throws<InvalidOperationException>(() => GrassSkillPlaytestData.Create(directory));
        }
    }
}
