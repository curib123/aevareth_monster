using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// Starter details preserve each starter's starting-level stats, four opening moves with learn levels and runes, its
    /// first own-element skill and its first-world matchup, and recommends Leafkit with a badge and as the default choice.
    /// </summary>
    public sealed class StarterInsightTests
    {
        [Test] public void EveryStarterShowsItsStatsOpeningMovesAndFirstWorldMatchupAndLeafkitIsRecommended()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(StarterInsightAuthoring.ScenePath);
                var canvas = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Canvas>()).First(c => c.isRootCanvas);
                canvas.GetComponent<ChoiceSelectionLayout>().ApplyLayout();
                Canvas.ForceUpdateCanvases();
                var screen = canvas.GetComponent<ChoiceSelectionScreen>();
                var app = AppRoot.Instance;
                Assert.That(screen.RecommendedId, Is.EqualTo("leafkit"));
                var fields = new SerializedObject(screen);
                var ids = Enumerable.Range(0, fields.FindProperty("_choiceIds").arraySize)
                    .Select(i => fields.FindProperty("_choiceIds").GetArrayElementAtIndex(i).stringValue).ToArray();
                Assert.That(ids, Is.EqualTo(new[] { "leafkit", "aquafin", "flampio" }), "The recommended starter is the first card.");
                Text[] stats = Texts(fields, "_statValues"), names = Texts(fields, "_skillNames"), levels = Texts(fields, "_skillLevels");
                var icons = Enumerable.Range(0, 4).Select(i => (Image)fields.FindProperty("_skillIcons").GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                var badges = Enumerable.Range(0, 3).Select(i => (GameObject)fields.FindProperty("_recommendedBadges").GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                var advice = (Text)fields.FindProperty("_insightAdvice").objectReferenceValue;
                var elementSkill = (Text)fields.FindProperty("_elementSkill").objectReferenceValue;
                var detailLevel = (Text)fields.FindProperty("_starterDetailsLevel").objectReferenceValue;
                var selectedTitle = (Text)fields.FindProperty("_detailTitle").objectReferenceValue;
                Assert.That(detailLevel, Is.Not.Null, "Run StarterInsightAuthoring.ApplyBatch to author the details presentation.");
                var world = (MapDefinition)fields.FindProperty("_firstWorld").objectReferenceValue;
                Assert.That(world, Is.Not.Null);
                Assert.That(stats.Concat(names).Concat(levels).Concat(new[] { advice, elementSkill }).All(t => t != null), Is.True);
                Assert.That(icons.All(icon => icon != null) && badges.All(badge => badge != null), Is.True);

                for (int choice = 0; choice < ids.Length; choice++)
                {
                    screen.PreviewChoice(choice);
                    screen.PreviewStarterDetails(true);
                    Assert.That(screen.StarterDetailsOpen, Is.True);
                    var monster = (MonsterDefinition)fields.FindProperty("_choiceMonsters").GetArrayElementAtIndex(choice).objectReferenceValue;
                    Assert.That(selectedTitle.text, Is.EqualTo(monster.DisplayName + " · " + Elements.DisplayName(monster.Element)));
                    var startingStats = MonsterStats.For(monster, ChoiceSelectionScreen.StartingLevel);
                    Assert.That(stats.Select(t => t.text), Is.EqualTo(new[] { startingStats.MaxHp.ToString(), startingStats.Offence.ToString(),
                        startingStats.Defence.ToString(), (startingStats.CriticalChance * 100f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%" }), monster.Id);
                    Assert.That(stats.Concat(names).Concat(levels).Concat(new[] { advice, elementSkill, detailLevel })
                        .All(text => text.gameObject.activeInHierarchy), Is.True, "Every existing insight remains readable in Details.");
                    var opening = SkillLearning.Progression(monster).Take(4).ToArray();
                    Assert.That(names.Select(t => t.text), Is.EqualTo(opening.Select(skill => skill.DisplayName)), monster.Id);
                    Assert.That(levels.Select(t => t.text), Is.EqualTo(opening.Select(skill => "Lv " + SkillLearning.UnlockLevel(monster, skill))), monster.Id);
                    Assert.That(icons.All(icon => icon.enabled && icon.sprite != null), Is.True, monster.Id + " shows every opening rune.");
                    var own = SkillLearning.Progression(monster).First(skill => skill.Element == monster.Element);
                    StringAssert.Contains(own.DisplayName, elementSkill.text, monster.Id);
                    Assert.That(elementSkill.text, Is.EqualTo("First " + Elements.DisplayName(monster.Element) + " skill · " +
                        own.DisplayName + " · Lv " + SkillLearning.UnlockLevel(monster, own)), monster.Id);
                    Assert.That(detailLevel.text, Is.EqualTo("Lv " + ChoiceSelectionScreen.StartingLevel), "Stats use the separate starting-level label.");
                    Assert.That(badges.Select(badge => badge.activeSelf), Is.EqualTo(new[] { true, false, false }), "Only the recommended card is badged.");
                    Assert.That(advice.text.Contains("Recommended"), Is.False, "The existing ribbon already identifies the recommendation.");
                    StringAssert.Contains(world.DisplayName, advice.text, monster.Id);
                    int taken = Elements.EffectivenessPercent(world.Element, monster.Element);
                    StringAssert.Contains(taken > 100 ? "extra damage" : taken < 100 ? "Resists" : "normal damage", advice.text, monster.Id);
                    screen.PreviewStarterDetails(false);
                    Assert.That(screen.StarterDetailsOpen, Is.False);
                }
                Assert.That(Elements.EffectivenessPercent(world.Element, MapElement.Grass), Is.LessThanOrEqualTo(
                    Mathf.Min(Elements.EffectivenessPercent(world.Element, MapElement.Water), Elements.EffectivenessPercent(world.Element, MapElement.Fire))),
                    "The recommendation follows the first world's matchups.");
                Assert.That(AppRoot.Instance, Is.SameAs(app), "Editor previews never create a player profile.");
            }
            finally
            {
                if (previous.Any(s => s.isActive && s.isLoaded)) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static Text[] Texts(SerializedObject fields, string name)
        {
            var property = fields.FindProperty(name);
            Assert.That(property.arraySize, Is.EqualTo(4), name);
            return Enumerable.Range(0, 4).Select(i => (Text)property.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        }
    }
}
