#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(1800000)]
        public IEnumerator AllTenHiddenLegendaryTapsRevealBeforeTheLiveEncounterDialogueBattleAndExactCourseReturn()
        {
            ValidationSession.RequireSafeStorage();
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            // Already visited legacy checkpoints isolate the new discovery presentation from
            // campaign unlock scenarios. Canonical worlds, monsters, scenes and rules are unchanged.
            string positions = string.Join(",", RealmAdventureContent.WorldIds.Select(id =>
                "{\"mapId\":\"" + id + "\",\"nodeId\":\"arrival\",\"facing\":0}"));
            string completed = string.Join(",", RealmAdventureContent.WorldIds.SelectMany(id =>
                new[] { "\"" + id + "/arrival\"", "\"" + id + "/wild-ruins\"" }));
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"activeMonsterId\":\"flampio\",\"equippedMonsterIds\":[\"flampio\"]," +
                "\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(30) + "}]," +
                "\"storyFlags\":[\"realm-expansion-legacy-cohort\"],\"currentMapId\":\"verdant-reach\",\"currentNodes\":[" + positions +
                "],\"completedNodes\":[" + completed + "]}");
            yield return LoadScene(MapPath);
            foreach (string worldId in RealmAdventureContent.WorldIds)
            {
                var screen = CurrentMapScreen();
                if (screen.IsPlatformerOpen) yield return OpenJourneyWorldSelection();
                yield return EnterWorld(worldId);
                screen = CurrentMapScreen();
                Assert.That(screen.isActiveAndEnabled, Is.True, worldId + " uses the live saved WorldMapScreen owner.");
                var map = screen.CurrentMap;
                var secret = map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
                var legendary = WorldSession.HiddenLegendary(secret);
                var world = AppRoot.Instance.World;
                var course = ActiveCampaignCourse();
                var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(worldId, secret.Id));
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = CampaignPlayerBody(motor);
                Assert.That(point.RestoreCheckpoint(), Is.True, worldId);
                yield return WaitFor(() => motor.Grounded && screen.CanProcessPlatformerStory,
                    worldId + " must settle at the real refuge and accept normal input.");
                var dialogue = SceneComponent<StoryDialogueView>();
                yield return new WaitForSecondsRealtime(.25f);
                Assert.That(world.Encounter, Is.Null, worldId + " standing in the live trigger does not reveal a monster.");
                Assert.That(dialogue.IsOpen, Is.False, worldId + " idle discoveries do not open dialogue.");
                yield return TapLegendaryRefuge(course, point, worldId);
                Assert.That(world.Encounter?.Enemy.Id, Is.EqualTo(legendary.Id), worldId + " a real pointer tap commits the canonical Legendary encounter.");
                Assert.That(screen.IsPlatformerDiscoveryPlaying, Is.True, worldId + " the reaction keeps the actual encounter UI deferred.");
                Assert.That(dialogue.IsOpen, Is.False, worldId + " the monster introduction cannot cover the elemental reveal.");
                Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MapPath), worldId + " battle cannot load before the reveal.");
                float entryX = body.position.x;
                yield return WaitFor(() => !screen.IsPlatformerDiscoveryPlaying && dialogue.IsOpen,
                    worldId + " completion must execute the live owner's existing ShowEncounter path.");
                Assert.That(dialogue.CurrentText, Does.Contain("1% of its maximum HP or less"), worldId + " explains the Legendary capture threshold.");
                Assert.That(dialogue.CurrentText, Does.Contain(Elements.DisplayName(legendary.Element) + " Prism"), worldId + " names the matching Prism.");
                var portrait = (Image)typeof(StoryDialogueView).GetField("_portrait", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dialogue);
                Assert.That(portrait.sprite, Is.SameAs(legendary.GetFrontForLevel(1)), worldId);
                Assert.That(world.Encounter.Map.Id, Is.EqualTo(worldId));
                Assert.That(world.Encounter.Node.Id, Is.EqualTo(secret.Id));
                Assert.That(new WorldSession(WorldPath).Progress.HasStoryFlag(WorldSession.LegendaryDiscoveredFlag(legendary.Id)), Is.True, worldId);
                yield return FinishStorySection();
                yield return WaitForScene(BattlePath);
                Assert.That(CurrentBattleScreen().State, Is.Not.Null, worldId + " the actual saved Battle scene initializes.");
                Assert.That(CurrentBattleScreen().State.EnemyLevel, Is.EqualTo(1), worldId);
                Assert.That(FindImage("Enemy Front Art").sprite, Is.SameAs(legendary.GetFrontForLevel(1)), worldId);
                yield return WaitForBattleAction();
                yield return ConfirmBattleRetreat();
                yield return WaitForBattleAction();
                yield return Click(FindButton("BattleReturnButton"));
                yield return WaitForScene(MapPath);
                yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen && CurrentMapScreen().CanProcessPlatformerStory,
                    worldId + " battle return reopens the actual authored course.");
                Assert.That(CurrentMapScreen().CurrentMap.Id, Is.EqualTo(worldId));
                var returned = ActiveCampaignCourse();
                var returnedBody = CampaignPlayerBody(returned.GetComponentInChildren<PlatformerMotor>());
                Assert.That(returnedBody.position.x, Is.EqualTo(entryX).Within(.12f), worldId + " preserves the live battle-entry position.");
                yield return new WaitForSecondsRealtime(.25f);
                Assert.That(world.Encounter, Is.Null, worldId + " returning beside a refuge cannot automatically reopen its encounter.");
                Assert.That(world.Progress.GetCurrentNodeId(worldId), Is.EqualTo(secret.Id));
                Assert.That(world.HasNodeEvent(map, secret), Is.True, worldId + " a retreated Legendary remains available through the existing rules.");
                Assert.That(new WorldSession(WorldPath).Progress.HasStoryFlag(WorldSession.LegendaryDiscoveredFlag(legendary.Id)), Is.True, worldId);
                TestContext.WriteLine(worldId + ": native pointer -> reveal -> live Legendary dialogue -> saved Battle scene -> retreat -> exact course return passed.");
            }
        }

        [UnityTest]
        public IEnumerator LegendaryDefeatReturnsToTheCourseAndAtlasDepartureReopensItsRefuge()
        {
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"activeMonsterId\":\"flampio\"," +
                "\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(30) + "}]}");
            yield return LoadScene(MapPath);
            var map = CurrentMapScreen().CurrentMap;
            var secret = map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
            var legendary = WorldSession.HiddenLegendary(secret);
            yield return OpenFixtureBattle(map, secret);
            var battle = CurrentBattleScreen().State;
            while (!battle.IsOver)
            {
                int attack = Enumerable.Range(0, battle.Skills.Count).Where(battle.CanUseSkill)
                    .OrderByDescending(index => battle.Skills[index].PowerPercent).First();
                yield return Click(FindButton("BattleMoveButton" + attack));
                yield return WaitForBattleAction();
            }
            Assert.That(battle.Victory && !battle.Captured, Is.True);
            var notice = FindText("ResultDescription");
            Assert.That(notice.isActiveAndEnabled, Is.True);
            Assert.That(notice.text, Does.Contain("return to its refuge"));
            var world = AppRoot.Instance.World;
            Assert.That(new WorldSession(WorldPath).IsHiddenLegendaryAvailable(map, secret), Is.False);
            yield return WaitFor(() => !SceneComponent<ProgressionSequenceController>().IsPlaying,
                "The authored progress presentation must finish before leaving the result.");
            CapturePrismPreview("legendary-defeat-revisit-notice");
            yield return null;
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            yield return WaitFor(() => CurrentMapScreen().CanProcessPlatformerStory, "The original visit resumes after battle.");
            Assert.That(world.HasNodeEvent(map, secret), Is.False);
            Assert.That(world.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(secret.Id));

            yield return OpenJourneyWorldSelection();
            Assert.That(new WorldSession(WorldPath).IsHiddenLegendaryAvailable(map, secret), Is.True);
            yield return EnterWorld(map.Id);
            var course = ActiveCampaignCourse();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, secret.Id));
            yield return WaitFor(() => course.GetComponentInChildren<PlatformerMotor>().Grounded &&
                CurrentMapScreen().CanProcessPlatformerStory, "The reopened same-world refuge is ready for interaction.");
            yield return TapLegendaryRefuge(course, point, map.Id);
            Assert.That(world.Encounter?.Enemy.Id, Is.EqualTo(legendary.Id));
            Assert.That(CurrentMapScreen().IsPlatformerDiscoveryPlaying, Is.True);
            yield return WaitFor(() => SceneComponent<StoryDialogueView>().IsOpen, "The same Legendary reveals again on the new visit.");
            Assert.That(world.Progress.HasStoryFlag(WorldSession.LegendaryDiscoveredFlag(legendary.Id)), Is.True);
        }

        private IEnumerator TapLegendaryRefuge(PlatformerAdventureView course, PlatformerStoryPoint point, string worldId)
        {
            course.CourseCamera.GetComponent<PlatformerCamera>().SnapToTarget();
            var hitbox = point.GetComponent<BoxCollider2D>();
            var position = (Vector2)course.CourseCamera.WorldToScreenPoint(hitbox.transform.TransformPoint(hitbox.offset));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);
            Assert.That(hits, Is.Not.Empty, worldId + " the authored touch surface receives the sprite tap.");
            Assert.That(ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject),
                Is.SameAs(course.GetComponentInChildren<PlatformerTouchControls>().gameObject),
                worldId + " the tap reaches the real gesture surface through the native EventSystem.");
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position }); yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position }.WithButton(MouseButton.Left)); yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position }); yield return null;
        }
    }
}
#endif
