using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Aevareth: The Falling Star. Content rules, saved structure, strict linear order and the battle-step and migration authority.</summary>
    public sealed class FallingStarStoryTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] HardWords =
        {
            "mechanism", "evidence", "ledger", "testimony", "provenance", "witness", "hearing", "charter", "inspection", "custody",
            "unverified", "corroborat", "independent", "consent", "ceremon", "petition", "tribunal", "archive", "doctrine", "dispute"
        };

        private static int Words(string text) => text.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;

        [Test] public void TenWorldsInTheAuthoredOrderEachHaveSevenOrderedSteps()
        {
            Assert.That(FallingStarStory.Worlds.Select(w => w.Id), Is.EqualTo(RealmAdventureContent.WorldIds));
            foreach (var world in FallingStarStory.Worlds)
            {
                Assert.That(world.Beats.Length, Is.EqualTo(FallingStarStory.BeatsPerWorld), world.Id);
                for (int i = 0; i < world.Beats.Length; i++)
                {
                    Assert.That(world.Beats[i].Number, Is.EqualTo(i + 1), world.Id);
                    Assert.That(world.Beats[i].Id, Is.EqualTo(world.Id + "-star-" + (i + 1)));
                    Assert.That(world.Beats[i].WorldId, Is.EqualTo(world.Id));
                }
                Assert.That(world.Beats.Select(b => b.NodeId).Distinct().Count(), Is.EqualTo(world.Beats.Length), world.Id + " steps must be at different places.");
                Assert.That(world.Beats[5].NodeId, Is.EqualTo("guardian"), world.Id);
                Assert.That(world.Beats[5].Kind, Is.EqualTo(StoryBeatKind.Battle), world.Id);
            }
        }

        [Test] public void ObjectivesAreShortAndDialogueUsesSimpleEnglish()
        {
            foreach (var beat in FallingStarStory.Worlds.SelectMany(w => w.Beats))
            {
                int objective = Words(beat.Objective);
                Assert.That(objective, Is.InRange(4, 10), beat.Id + ": " + beat.Objective);
                Assert.That(beat.Prompt.Length, Is.LessThanOrEqualTo(6), beat.Id);
                Assert.That(beat.Response.Length, Is.LessThanOrEqualTo(3), beat.Id);
                foreach (string turn in beat.Prompt.Concat(beat.Response))
                {
                    string text = turn.Substring(turn.IndexOf(": ", StringComparison.Ordinal) + 2);
                    Assert.That(Words(text), Is.LessThanOrEqualTo(22), beat.Id + ": " + turn);
                    foreach (string hard in HardWords) Assert.That(text.ToLowerInvariant(), Does.Not.Contain(hard), beat.Id + ": " + turn);
                    Assert.That(text, Does.Not.Contain("{next"), beat.Id + " has an unfilled placeholder.");
                }
                if (beat.Kind != StoryBeatKind.Battle) Assert.That(beat.Prompt.Length, Is.InRange(3, 6), beat.Id);
            }
        }

        [Test] public void TheLastWorldFinishesTheCampaignAndNoWorldMentionsTheOldPlot()
        {
            var last = FallingStarStory.Worlds.Last().Last;
            Assert.That(FallingStarStory.CreateActivity(last).Choices[0].GrantedFlags, Does.Contain(FallingStarStory.RestoredFlag));
            Assert.That(FallingStarStory.Worlds.Take(9).SelectMany(w => w.Beats).Select(FallingStarStory.CreateActivity)
                .SelectMany(a => a.Choices).SelectMany(c => c.GrantedFlags), Does.Not.Contain(FallingStarStory.RestoredFlag));
            foreach (var beat in FallingStarStory.Worlds.SelectMany(w => w.Beats))
                foreach (string line in beat.Prompt.Concat(beat.Response).Append(beat.Title))
                    Assert.That(line.ToLowerInvariant(), Does.Not.Contain("lantern road"), beat.Id);
        }

        [Test] public void SpeakersAreExistingCharactersOrTheHero()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(Root + "Resources/Aevareth/UI/StoryDialogueCatalog.asset");
            var names = catalog.Characters.Where(c => c != null).Select(c => c.Name).ToHashSet();
            foreach (var beat in FallingStarStory.Worlds.SelectMany(w => w.Beats))
                foreach (string turn in beat.Prompt.Concat(beat.Response).Append(beat.Speaker))
                {
                    string speaker = turn.Contains(": ") ? turn.Substring(0, turn.IndexOf(": ", StringComparison.Ordinal)) : turn;
                    Assert.That(speaker == FallingStarStory.HeroSpeaker || names.Contains(speaker), Is.True, beat.Id + ": unknown speaker '" + speaker + "'");
                }
        }

        [Test] public void EachStepOpensOnlyAfterTheOneBeforeIt()
        {
            var catalog = RealmAdventureContent.CreateDefaults();
            try
            {
                foreach (var world in FallingStarStory.Worlds)
                {
                    var chapter = catalog.Chapters.Single(c => c.MapId == world.Id);
                    Assert.That(chapter.MainActivityIds, Is.EqualTo(LocalAdventure.ChapterOrder(world)), world.Id);
                    for (int i = 0; i < world.Beats.Length; i++)
                    {
                        var activity = catalog.FindActivity(world.Beats[i].Id);
                        Assert.That(activity, Is.Not.Null, world.Beats[i].Id);
                        int position = Array.IndexOf(chapter.MainActivityIds,activity.Id);
                        Assert.That(activity.RequiredFlags, position == 0 ? (IResolveConstraint)Is.Empty : Is.EqualTo(new[] { AdventureFlags.Done(chapter.MainActivityIds[position - 1]) }), activity.Id);
                        Assert.That(activity.Postgame, Is.False);
                        Assert.That(activity.Kind == AdventureKind.Challenge, Is.EqualTo(world.Beats[i].Kind == StoryBeatKind.Battle), activity.Id);
                    }
                    Assert.That(catalog.FindQuest(FallingStarStory.QuestId(world.Id)).Optional, Is.False);
                }
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        [Test] public void TheEarlierMainStoryIsRetiredButEveryEarlierIdSurvives()
        {
            var before = RealmAdventureContent.CreateDefaults();
            try
            {
                foreach (var world in FallingStarStory.Worlds)
                {
                    var promise = before.FindQuest(world.Id + "-promise");
                    Assert.That(promise, Is.Not.Null);
                    Assert.That(promise.Retired && promise.Optional, Is.True, world.Id + " earlier promise stays in the catalog, out of play.");
                    foreach (var quest in before.Quests.Where(q => q.MapId == world.Id && q.Id.Contains("-act-")))
                        Assert.That(quest.Retired, Is.True, quest.Id);
                    Assert.That(before.FindActivity(world.Id + "-main-1"), Is.Not.Null, "Earlier activity ids stay valid for saved progress.");
                    Assert.That(before.IsRetired(before.FindActivity(world.Id + "-main-1")), Is.True);
                    Assert.That(before.IsRetired(before.FindActivity(world.Id + "-star-1")), Is.False);
                }
                Assert.That(before.Activities.Length, Is.GreaterThanOrEqualTo(785 + FallingStarStory.Worlds.Length * FallingStarStory.BeatsPerWorld));
            }
            finally { Object.DestroyImmediate(before); }
        }

        [Test] public void SavedCatalogAndMapsCarryTheStory()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<RealmAdventureCatalog>(Root + "Resources/Aevareth/Adventure/RealmAdventureCatalog.asset");
            Assert.That(catalog, Is.Not.Null);
            foreach (var world in FallingStarStory.Worlds)
            {
                Assert.That(catalog.IsWorldStoryValid(world.Id), Is.True, world.Id);
                var chapter = catalog.Chapters.Single(c => c.MapId == world.Id);
                Assert.That(chapter.MainActivityIds, Is.EqualTo(LocalAdventure.ChapterOrder(world)), world.Id);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world.Id + ".asset");
                foreach (var beat in world.Beats)
                {
                    var activity = catalog.FindActivity(beat.Id);
                    Assert.That(activity, Is.Not.Null, beat.Id);
                    Assert.That(activity.Objective, Is.EqualTo(beat.Objective));
                    var node = map.Nodes.Single(n => n != null && n.Id == beat.NodeId);
                    Assert.That(node.AdventureId, Is.EqualTo(beat.Id), beat.Id);
                    // The Guardian keeps its original gate (the shrine just before it); every other step stands alone.
                    Assert.That(node.PrerequisiteNodeIds, node.Id == "guardian" ? (IResolveConstraint)Is.EqualTo(new[] { "shrine" }) : Is.Empty,
                        beat.Id + " must not chain through the earlier road stops.");
                    int position=Array.IndexOf(chapter.MainActivityIds,beat.Id);
                    string[] gate = position == 0 ? new string[0] : new[] { AdventureFlags.Done(chapter.MainActivityIds[position-1]) };
                    Assert.That(node.AdventureRequiredFlags, Is.EqualTo(gate), beat.Id);
                    var fights = new[] { NodeTrigger.Trainer, NodeTrigger.Wild, NodeTrigger.Boss };
                    // A battle step is a real fight; a talking step may stand where a neighbor used to duel (the trainer and team stay saved).
                    if (beat.Kind == StoryBeatKind.Battle) Assert.That(fights.Contains(node.Trigger), Is.True, beat.Id + " trigger " + node.Trigger);
                }
                Assert.That(catalog.Quests.Where(q => q.MapId == world.Id && !q.Optional).Select(q => q.Id),
                    Is.EquivalentTo(new[] { FallingStarStory.QuestId(world.Id) }.Concat(LocalAdventure.Investigations(world.Index).Select(t=>t.Id(world.Id)))), world.Id);
            }
        }

        [Test] public void NoStopStaysShutBehindAFlagOfTheEarlierStoryAndEveryRoadOutOfAWorldOpensWithItsLastStep()
        {
            foreach (var world in FallingStarStory.Worlds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world.Id + ".asset");
                string lastDone = AdventureFlags.Done(world.Beats[world.Beats.Length - 1].Id);
                foreach (var node in map.Nodes.Where(n => n != null))
                {
                    bool earlier(string flag) => !string.IsNullOrEmpty(flag) && (flag.StartsWith("lanterns-") || flag == "concord-homecoming");
                    Assert.That(earlier(node.RequiredStoryFlag), Is.False, world.Id + "/" + node.Id + " waits on an earlier-story flag nothing grants.");
                    Assert.That((node.AdventureRequiredFlags ?? new string[0]).Any(earlier), Is.False, world.Id + "/" + node.Id);
                }
                // Both ways out of Tideglass (on to Emberfall, and the road back to Verdant) and the usual passage elsewhere open with the last step.
                foreach (string id in new[] { "world-passage", "sigil-passage" })
                {
                    var passage = map.Nodes.FirstOrDefault(n => n != null && n.Id == id);
                    if (passage != null) Assert.That(passage.AdventureRequiredFlags, Is.EqualTo(new[] { lastDone }), world.Id + "/" + id);
                }
            }
            var verdant = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            Assert.That(verdant.Nodes.Single(n => n.AdventureId == "concord-epilogue").AdventureRequiredFlags,
                Is.EqualTo(new[] { FallingStarStory.RestoredFlag }), "The Home epilogue follows the restored star.");
        }

        // --- Authority ------------------------------------------------------------------------------------------------------

        private string _folder, _path;
        private WorldSession _world;
        private RealmAdventureCatalog _catalog;
        private CommerceCatalog _commerce;
        private MapDefinition _map;
        private MonsterDefinition _monster;

        private void Build()
        {
            _folder = Path.Combine(Path.GetTempPath(), "aevareth-star-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "world.json");
            File.WriteAllText(_path, "{\"version\":13,\"currentMapId\":\"star-test\",\"coins\":10,\"currentNodes\":[{\"mapId\":\"star-test\",\"nodeId\":\"talk\"}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":100}]}");
            _world = new WorldSession(_path);
            _commerce = CommerceCatalog.CreateDefaults();
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = "leafkit"; _monster.DisplayName = "Leafkit"; _monster.MaxHp = 100; _monster.Attack = 12;
            _monster.SkillProgression = new[] { BattleSkills.ForElement(_monster.Element)[0].Id };
            var beats = new[]
            {
                new StoryBeat { Id = "star-test-star-1", Number = 1, WorldId = "star-test", NodeId = "talk", Kind = StoryBeatKind.Talk, Speaker = "A", Title = "One", Objective = "Talk to the keeper now", Coins = 30, Response = new[] { "A: ok" } },
                new StoryBeat { Id = "star-test-star-2", Number = 2, WorldId = "star-test", NodeId = "duel", Kind = StoryBeatKind.Battle, Speaker = "A", Title = "Two", Objective = "Win the friendly duel", Coins = 50 },
                new StoryBeat { Id = "star-test-star-3", Number = 3, WorldId = "star-test", NodeId = "boss", Kind = StoryBeatKind.Battle, Speaker = "A", Title = "Three", Objective = "Calm the Guardian", Coins = 0 },
                new StoryBeat { Id = "star-test-star-4", Number = 4, WorldId = "star-test", NodeId = "thanks", Kind = StoryBeatKind.Celebrate, Speaker = "A", Title = "Four", Objective = "Return and share the news", Coins = 80, Response = new[] { "A: thanks" } },
            };
            var activities = beats.Select(FallingStarStory.CreateActivity).ToList();
            _catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            _catalog.Activities = activities.ToArray();
            _catalog.Chapters = new[] { new RealmChapter { MapId = "star-test", MainActivityIds = beats.Select(b => b.Id).ToArray() } };
            _catalog.Quests = new[] { new RealmQuest { Id = "star-test-star", MapId = "star-test", ActivityIds = beats.Select(b => b.Id).ToArray() } };
            _map = ScriptableObject.CreateInstance<MapDefinition>();
            _map.Id = "star-test";
            _map.Nodes = new[]
            {
                new MapNodeDefinition { Id = "talk", Title = "One", AdventureId = beats[0].Id },
                new MapNodeDefinition { Id = "duel", Title = "Two", Trigger = NodeTrigger.Trainer, AdventureId = beats[1].Id, AllowReplay = false,
                    AdventureRequiredFlags = new[] { AdventureFlags.Done(beats[0].Id) }, TrainerMonster = _monster, Level = 3 },
                new MapNodeDefinition { Id = "boss", Title = "Three", Trigger = NodeTrigger.Boss, AdventureId = beats[2].Id, AllowReplay = false,
                    AdventureRequiredFlags = new[] { AdventureFlags.Done(beats[1].Id) }, TrainerMonster = _monster, Level = 3 },
                new MapNodeDefinition { Id = "thanks", Title = "Four", Trigger = NodeTrigger.Npc, AdventureId = beats[3].Id, AllowReplay = false,
                    AdventureRequiredFlags = new[] { AdventureFlags.Done(beats[2].Id) } },
            };
            Assert.That(_world.TryInitializeAdventure(_catalog, _commerce, "leafkit", new[] { _monster }), Is.True, _world.LastError);
        }

        [TearDown] public void TearDown()
        {
            if (_catalog != null) Object.DestroyImmediate(_catalog);
            if (_commerce != null) Object.DestroyImmediate(_commerce);
            if (_map != null) Object.DestroyImmediate(_map);
            if (_monster != null) Object.DestroyImmediate(_monster);
            if (_folder != null && Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private bool Resolve(string id, string choice) => _world.TryResolveAdventureActivity(_catalog, id, choice, "leafkit", new[] { _monster }, Guid.NewGuid().ToString("N"));
        private void At(string node)
        {
            typeof(WorldSession).GetProperty("Progress").GetValue(_world);
            var progress = _world.Progress;
            typeof(WorldProgress).GetMethod("SetCurrentNode", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Invoke(progress, new object[] { "star-test", node });
        }

        [Test] public void OnlyTheActiveStepCanFinishAndTheFutureOnesStayClosed()
        {
            Build();
            _world.GetAdventureActivity(_map, _map.Nodes[0]);
            At("thanks");
            Assert.That(Resolve("star-test-star-4", FallingStarStory.ContinueChoice), Is.False, "A later step cannot be finished early.");
            Assert.That(_world.IsAdventureComplete("star-test-star-4"), Is.False);
            At("talk");
            Assert.That(Resolve("star-test-star-1", FallingStarStory.ContinueChoice), Is.True, _world.LastError);
            Assert.That(_world.IsAdventureComplete("star-test-star-1"), Is.True);
            Assert.That(_world.Progress.Coins, Is.EqualTo(40), "The step's coins are granted once.");
            Assert.That(Resolve("star-test-star-1", FallingStarStory.ContinueChoice), Is.True);
            Assert.That(_world.Progress.Coins, Is.EqualTo(40), "Revisiting a finished step never repeats its reward.");
        }

        [Test] public void ABattleStepIsFinishedOnlyByWinningItsBattleAndOnlyWhenItIsActive()
        {
            Build();
            _world.GetAdventureActivity(_map, _map.Nodes[0]);
            string error = _world.AdventureActivityError(_catalog.FindActivity("star-test-star-2"));
            Assert.That(error, Is.Not.Empty);
            Assert.That(Resolve("star-test-star-2", FallingStarStory.VictoryChoice), Is.False, "A battle step cannot be finished by choosing a response.");
            Assert.That(_world.IsAdventureComplete("star-test-star-2"), Is.False);

            // Winning the duel before its step is active earns nothing toward the story.
            At("duel");
            _world.CompleteNode(_map, _map.Nodes[0]);
            Assert.That(_world.IsAdventureComplete("star-test-star-1"), Is.False);
            Assert.That(_world.IsUnlocked(_map, _map.Nodes[1]), Is.False, "The duel stays closed until the step before it is finished.");

            At("talk");
            Assert.That(Resolve("star-test-star-1", FallingStarStory.ContinueChoice), Is.True, _world.LastError);
            Assert.That(_world.IsUnlocked(_map, _map.Nodes[1]), Is.True);
        }

        [Test] public void ArrowAndMarkerTargetTheActiveStepWhereverThePlayerStands()
        {
            Build();
            Assert.That(ExplorationGuidance.Destination(_world, _map)?.Id, Is.EqualTo("talk"));
            At("thanks");
            Assert.That(ExplorationGuidance.Destination(_world, _map)?.Id, Is.EqualTo("talk"), "Standing at a later step never moves the objective.");
            At("talk");
            Assert.That(Resolve("star-test-star-1", FallingStarStory.ContinueChoice), Is.True, _world.LastError);
            At("thanks");
            Assert.That(ExplorationGuidance.Destination(_world, _map)?.Id, Is.EqualTo("duel"), "Objective now sits behind the player.");
        }

        private void Grant(params string[] flags)
        {
            var grant = typeof(WorldProgress).GetMethod("GrantStoryFlag", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            foreach (string flag in flags) grant.Invoke(_world.Progress, new object[] { flag });
        }

        [Test] public void TheFinalStepOfAWhoseGuardianIsBeatenGrantsTheWorldCrystalsExactlyOnce()
        {
            Build();
            // The Guardian was beaten first; the closing talk step is what finishes the world.
            Grant(AdventureFlags.Done("star-test-star-1"), AdventureFlags.Done("star-test-star-2"), AdventureFlags.Done("star-test-star-3"));
            At("boss");
            Assert.That(_world.CompleteNode(_map, _map.Nodes[2]), Is.True, _world.LastError);
            int crystals = _world.Progress.Crystals;
            At("thanks");
            Assert.That(Resolve("star-test-star-4", FallingStarStory.ContinueChoice), Is.True, _world.LastError);
            Assert.That(_world.Progress.Crystals, Is.EqualTo(crystals + GameBalance.Current.WorldCompletionCrystalReward));
            Assert.That(Resolve("star-test-star-4", FallingStarStory.ContinueChoice), Is.True);
            Assert.That(_world.Progress.Crystals, Is.EqualTo(crystals + GameBalance.Current.WorldCompletionCrystalReward), "The world's crystals are paid once.");
            Assert.That(_world.HasPendingStoryChange("star-test-star-4"), Is.True, "The finished step waits to show its visible change.");
        }

        // --- Migration ------------------------------------------------------------------------------------------------------

        [Test] public void MigrationMarksOnlyBeatenWorldsAsFinishedWithoutRewardsAndRunsOnce()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aevareth-star-migrate-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "world.json");
            try
            {
                File.WriteAllText(path, "{\"version\":13,\"currentMapId\":\"verdant-reach\",\"coins\":123,\"completedNodes\":[\"verdant-reach/guardian\",\"tideglass-coast/guardian\"]}");
                var world = new WorldSession(path);
                var progress = world.Progress;
                int coins = progress.Coins;
                Assert.That(FallingStarStory.Migrate(progress), Is.True);
                foreach (var beat in FallingStarStory.Find("verdant-reach").Beats.Concat(FallingStarStory.Find("tideglass-coast").Beats))
                    Assert.That(progress.HasStoryFlag(AdventureFlags.Done(beat.Id)), Is.True, beat.Id);
                foreach (var beat in FallingStarStory.Find("emberfall-peaks").Beats)
                    Assert.That(progress.HasStoryFlag(AdventureFlags.Done(beat.Id)), Is.False, "A world that is not beaten starts its story fresh.");
                Assert.That(progress.Coins, Is.EqualTo(coins), "Migration grants no coins, items or experience.");
                Assert.That(progress.HasStoryFlag(FallingStarStory.RestoredFlag), Is.False);
                Assert.That(FallingStarStory.Migrate(progress), Is.False, "Migration runs once.");
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        [Test] public void AllTenGuardiansBeatenEarnTheClosingMilestoneThroughMigration()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aevareth-star-migrate-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "world.json");
            try
            {
                File.WriteAllText(path, "{\"version\":13,\"currentMapId\":\"verdant-reach\",\"completedNodes\":[" +
                    string.Join(",", RealmAdventureContent.WorldIds.Select(w => "\"" + w + "/guardian\"")) + "]}");
                var progress = new WorldSession(path).Progress;
                Assert.That(FallingStarStory.Migrate(progress), Is.True);
                Assert.That(progress.HasStoryFlag(FallingStarStory.RestoredFlag), Is.True);
                Assert.That(PostgameRules.MainAdventureComplete(progress), Is.True);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        [Test] public void TheJournalReadsOnlySavedProgress()
        {
            Assert.That(CampaignJournal.Objective(null), Does.StartWith("Verdant Reach"));
            Assert.That(StoryChronicle.Entries(null), Is.Empty);
            Assert.That(CampaignJournal.TryGetDestination(null, out string map, out string node), Is.True);
            Assert.That(map, Is.EqualTo("verdant-reach"));
            Assert.That(node, Is.EqualTo(FallingStarStory.Find("verdant-reach").Beats[0].NodeId));
        }
    }
}
