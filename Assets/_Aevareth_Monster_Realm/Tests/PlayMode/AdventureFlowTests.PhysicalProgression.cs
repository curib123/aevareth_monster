using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(480000)]
        public IEnumerator FreshJourneyWalksToAndWinsItsFirstStoryEncounter()
        {
            ValidationSession.RequireSafeStorage();
            const string starter = "flampio";
            new JourneyProfileStore(ProfilePath).Save(LessonProfile(starter, HomeTutorialStatus.Completed,
                HomeTutorialStatus.Completed, true));

            yield return OpenMap();
            var world = AppRoot.Instance.World;
            var map = CurrentMapScreen().CurrentMap;
            var chapter = FallingStarStory.Find(map.Id);
            Assert.That(map.Id, Is.EqualTo(RealmAdventureContent.WorldIds[0]));
            Assert.That(world.Progress.GetMonsterLevel(starter), Is.EqualTo(GameBalance.Current.StarterLevel));
            Assert.That(world.Progress.GetMonsterExperience(starter), Is.EqualTo(MonsterGrowth.ExperienceForLevel(GameBalance.Current.StarterLevel)));
            Assert.That(chapter.Beats.Take(3).Any(beat => world.IsAdventureComplete(beat.Id)), Is.False);

            var points = ActiveCampaignCourse().GetComponentsInChildren<PlatformerStoryPoint>(true);
            float keeperX = points.Single(point => point.Matches(map.Id, chapter.Beats[0].NodeId)).GuidePosition.x;
            float wildX = points.Single(point => point.Matches(map.Id, chapter.Beats[2].NodeId)).GuidePosition.x;
            var drive = new LiveCourseRun(this, map, starter);
            const string cache = "exploration-cache-3";
            var beforeCache = world.Progress;
            yield return drive.Reach(cache, () => world.Progress.HasCompleted(map.Id, cache));
            var savedCache = new WorldSession(WorldPath).Progress;
            Assert.That(savedCache.HasCompleted(map.Id, cache), Is.True);
            Assert.That(savedCache.Coins > beforeCache.Coins || savedCache.Inventory.Any(item => item.Value > beforeCache.GetItemCount(item.Key)),
                Is.True, "The optional cache must deposit a real reward.");

            foreach (var beat in chapter.Beats.Take(3))
            {
                yield return drive.Reach(beat.NodeId, () => world.IsAdventureComplete(beat.Id));
                Assert.That(new WorldSession(WorldPath).IsAdventureComplete(beat.Id), Is.True, beat.Objective);
            }

            Assert.That(drive.Battles, Does.Contain(chapter.Beats[2].NodeId));
            Assert.That(drive.UnitsWalked, Is.GreaterThanOrEqualTo(Mathf.Abs(wildX - keeperX) - 2f),
                "The live motor must cover the distance between the opening story locations.");
            string summary = FormattableString.Invariant(
                $"LIVE_PROGRESSION {map.Id} route=balanced-opening distance={drive.UnitsWalked:F1} battles={drive.Battles.Count} wins={drive.Battles.Count} level={world.Progress.GetMonsterLevel(starter)} xp={world.Progress.GetMonsterExperience(starter)} coins={world.Progress.Coins}");
            TestContext.WriteLine(summary);
        }

        /// <summary>Drives a live course until its physics trigger and authored modal complete the target.</summary>
        private sealed class LiveCourseRun
        {
            private const int MaxInteractionsPerStop = 16;
            private readonly AdventureFlowTests _test;
            private readonly MapDefinition _map;
            private readonly string _starter;
            public readonly List<string> Battles = new List<string>();
            public float UnitsWalked { get; private set; }

            public LiveCourseRun(AdventureFlowTests test, MapDefinition map, string starter)
            {
                _test = test;
                _map = map;
                _starter = starter;
            }

            public IEnumerator Reach(string nodeId, Func<bool> complete)
            {
                for (int interaction = 0; interaction < MaxInteractionsPerStop && !complete(); interaction++)
                {
                    yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen, "The save must restore its live course.");
                    yield return WalkUntilInteraction(nodeId, complete);
                    yield return WaitFor(() => !CurrentMapScreen().IsPlatformerDiscoveryPlaying,
                        "The authored discovery presentation must finish before the next interaction.");
                    var dialogue = Object.FindAnyObjectByType<StoryDialogueView>();
                    var encounter = AppRoot.Instance.World.Encounter;
                    if (encounter != null)
                    {
                        yield return Fight(encounter);
                        continue;
                    }
                    if (dialogue != null && dialogue.IsOpen)
                    {
                        yield return _test.FinishStorySection();
                        continue;
                    }
                    if (!complete())
                        yield return WaitFor(() => !CurrentMapScreen().IsModalOpen || (dialogue != null && dialogue.IsOpen),
                            "A pending course presentation must release movement or show its dialogue before " + nodeId + ".");
                }
                Assert.That(complete(), Is.True, "Too many incidental interactions on the way to " + nodeId);
            }

            private IEnumerator WalkUntilInteraction(string nodeId, Func<bool> complete)
            {
                var screen = CurrentMapScreen();
                var course = ActiveCampaignCourse();
                var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true)
                    .Single(item => item.Matches(_map.Id, nodeId));
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = CampaignPlayerBody(motor);
                var controls = course.GetComponentsInChildren<PlatformerTouchControls>().Single();
                var hitbox = point.GetComponent<BoxCollider2D>();
                var shape = body.GetComponent<Collider2D>();
                float timeScale = Time.timeScale;
                bool controlsEnabled = controls.enabled;
                Vector2 previous = body.position;
                float previousFixedTime = Time.fixedTime;
                int stalled = 0;
                var fixedUpdate = new WaitForFixedUpdate();
                try
                {
                    // Own the same motor input used by keyboard and touch while the real scene runs fixed physics.
                    controls.enabled = false;
                    motor.SetInputEnabled(true);
                    Time.timeScale = 3f;
                    float deadline = Time.realtimeSinceStartup + 60f;
                    while (!complete() && !screen.IsModalOpen && Time.realtimeSinceStartup < deadline)
                    {
                        bool active = point.isActiveAndEnabled && hitbox.isActiveAndEnabled;
                        float goalX = active ? hitbox.bounds.center.x : point.GuidePosition.x;
                        float remaining = goalX - body.position.x;
                        if (active && point.RequiresTap && screen.CanProcessPlatformerStory && point.TryTap())
                        {
                            yield return null;
                            continue;
                        }

                        motor.SetMove(Mathf.Clamp(remaining * 5f, -1f, 1f));
                        motor.SetRunning(Mathf.Abs(remaining) > 2f);
                        bool closeBelowTrigger = active && Mathf.Abs(remaining) < .35f && shape.bounds.max.y < hitbox.bounds.min.y;
                        if (motor.Grounded && (closeBelowTrigger || stalled >= 8 && Mathf.Abs(remaining) > .25f))
                        {
                            motor.RequestJump();
                            stalled = 0;
                        }
                        yield return fixedUpdate;

                        Vector2 position = body.position;
                        float distance = Vector2.Distance(previous, position);
                        float elapsed = Mathf.Max(Time.fixedDeltaTime, Time.fixedTime - previousFixedTime);
                        Assert.That(distance, Is.LessThanOrEqualTo(.1f + (motor.MoveSpeed * 2f + 13f) * elapsed),
                            "Movement unexpectedly reset the live player near " + nodeId);
                        UnitsWalked += distance;
                        stalled = Mathf.Abs(position.x - previous.x) < .005f ? stalled + 1 : 0;
                        previous = position;
                        previousFixedTime = Time.fixedTime;
                    }
                    Assert.That(complete() || screen.IsModalOpen, Is.True,
                        $"Could not reach live {_map.Id}/{nodeId}; player={body.position}, target={point.GuidePosition}, last error={AppRoot.Instance.World.LastError}");
                }
                finally
                {
                    Time.timeScale = timeScale;
                    if (motor != null) motor.ClearInput();
                    if (controls != null) controls.enabled = controlsEnabled;
                }
            }

            private IEnumerator Fight(EncounterContext encounter)
            {
                var world = AppRoot.Instance.World;
                var node = encounter.Node;
                int startXp = world.Progress.GetMonsterExperience(_starter);
                int startCoins = world.Progress.Coins;
                yield return _test.FinishTrainerIntroductionIfPresent();
                yield return _test.FinishStorySection();
                yield return WaitForScene(BattlePath);
                Assert.That(world.Encounter, Is.SameAs(encounter));
                var state = CurrentBattleScreen().State;
                int startLevel = state.PlayerLevel;
                int startHp = state.PlayerHp;
                yield return _test.WinCurrentBattle();
                yield return FinishResultProgression();
                int earnedXp = world.Progress.GetMonsterExperience(_starter) - startXp;
                int earnedCoins = world.Progress.Coins - startCoins;
                TestContext.WriteLine(FormattableString.Invariant(
                    $"LIVE_BATTLE {_map.Id}/{node.Id} starter={_starter} level={startLevel} enemy={encounter.Enemy.Id} enemyLevel={encounter.Level} turns={state.TurnNumber} hpBefore={startHp} hpAfter={state.PlayerHp} xp={earnedXp} coins={earnedCoins} result=victory"));
                Assert.That(earnedXp, Is.GreaterThan(0), node.Id + " experience must come from the real battle result.");
                Assert.That(earnedCoins, Is.GreaterThanOrEqualTo(node.RewardCoins));
                Assert.That(new WorldSession(WorldPath).Progress.GetMonsterExperience(_starter), Is.EqualTo(startXp + earnedXp));
                Battles.Add(node.Id);
                yield return _test.Click(FindButton("BattleReturnButton"));
                yield return WaitForScene(MapPath);
                if (CurrentMapScreen().IsWorldUnlockOpen)
                    yield return _test.Click(FindButton("WorldUnlockSkipButton"));
                yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen, "Battle return must restore the authored course.");
            }
        }
    }
}
