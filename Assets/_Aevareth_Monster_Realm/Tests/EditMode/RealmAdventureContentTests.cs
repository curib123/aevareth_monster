using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmAdventureContentTests
    {
        private RealmAdventureCatalog _catalog;
        private readonly List<MapDefinition> _copies=new List<MapDefinition>();
        [SetUp] public void SetUp()=>_catalog=RealmAdventureContent.CreateDefaults();
        [TearDown] public void TearDown()
        { foreach(var map in _copies)UnityEngine.Object.DestroyImmediate(map);_copies.Clear();if(_catalog!=null)UnityEngine.Object.DestroyImmediate(_catalog); }

        [Test] public void TenChaptersHaveIncreasingAuthoredBranchesAndExplicitUnmeasuredBudgets()
        {
            Assert.That(_catalog.Chapters.Select(c=>c.MapId),Is.EqualTo(RealmAdventureContent.WorldIds));
            // These serialized estimates belong to the historical whole-realm expansion. They are not timing samples.
            Assert.That(_catalog.Chapters.First().MinHours,Is.EqualTo(4));Assert.That(_catalog.Chapters.Last().MaxHours,Is.EqualTo(12));
            int previous=0;
            foreach(RealmChapter chapter in _catalog.Chapters)
            {
                // The retired main acts have many more steps; the side branches and hidden trails have three each.
                var branches=_catalog.Quests.Where(q=>q.MapId==chapter.MapId&&q.Optional&&!q.IsLocalJob&&q.ActivityIds.Length<=3&&!q.Id.EndsWith("-legendary-investigation",StringComparison.Ordinal)).ToArray();
                Assert.That(branches.Length,Is.GreaterThanOrEqualTo(previous));previous=branches.Length;
                var world = FallingStarStory.Find(chapter.MapId);
                Assert.That(chapter.MainActivityIds, Is.EqualTo(LocalAdventure.ChapterOrder(world)));
                Assert.That(chapter.MainActivityIds.Length, Is.EqualTo(FallingStarStory.BeatsPerWorld + world.Index / 4));
                Assert.That(_catalog.Quests.Count(q => q.MapId == world.Id && q.IsLocalJob && !q.Retired), Is.EqualTo(1 + world.Index / 3));
                Assert.That(chapter.MainActivityIds.Select(id=>_catalog.FindActivity(id).Prompt).Distinct().Count(),Is.EqualTo(chapter.MainActivityIds.Length));
                Assert.That(branches.All(q=>q.ActivityIds.Length==3),Is.True);
            }
            Assert.That(previous,Is.GreaterThanOrEqualTo(7));
        }

        [Test] public void SavedStoryCatalogUsesIndependentWorldAssets()
        {
            var catalog = RealmAdventureCatalog.Load();
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.HasValidWorldStories(), Is.True);
            var worlds = new SerializedObject(catalog).FindProperty("_worldStories");
            Assert.That(worlds, Is.Not.Null, "The saved catalog needs authored world story references.");
            Assert.That(worlds.arraySize, Is.EqualTo(10));
            var paths = new HashSet<string>();
            for (int i = 0; i < worlds.arraySize; i++)
            {
                var asset = worlds.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(asset, Is.Not.Null);
                Assert.That(paths.Add(AssetDatabase.GetAssetPath(asset)), Is.True, "Every world needs its own story asset.");
                var fields = new SerializedObject(asset);
                string worldId = fields.FindProperty("WorldId").stringValue;
                Assert.That(worldId, Is.EqualTo(RealmAdventureContent.WorldIds[i]));
                foreach (string collection in new[] { "Chapters", "Activities", "Quests", "Challenges" })
                {
                    var entries = fields.FindProperty(collection);
                    Assert.That(entries.arraySize, Is.GreaterThan(0), worldId + "/" + collection);
                    for (int j = 0; j < entries.arraySize; j++)
                        Assert.That(entries.GetArrayElementAtIndex(j).FindPropertyRelative("MapId").stringValue, Is.EqualTo(worldId));
                }
            }
            Assert.That(catalog.Chapters.Length, Is.EqualTo(10));
            int jobs = FallingStarStory.Worlds.Sum(w => LocalAdventure.Jobs(w.Index).Length);
            int inquiries = FallingStarStory.Worlds.Sum(w => LocalAdventure.Investigations(w.Index).Length);
            Assert.That(catalog.Activities.Length, Is.EqualTo(785 + 70 + jobs * 2 + inquiries + 1), "Archive, story, job offers and tasks, investigations, Rowan.");
            Assert.That(catalog.Quests.Length, Is.EqualTo(95 + 10 + jobs + inquiries));
            Assert.That(catalog.Activities.Select(a => a.Id), Is.EquivalentTo(_catalog.Activities.Select(a => a.Id)));
            Assert.That(catalog.Quests.Select(q => q.Id), Is.EquivalentTo(_catalog.Quests.Select(q => q.Id)));
            Assert.That(catalog.Challenges.Length, Is.EqualTo(51));
        }

        [Test] public void EditingOneWorldStoryDoesNotChangeAnotherWorld()
        {
            var source = RealmAdventureCatalog.Load();
            var copy = UnityEngine.Object.Instantiate(source);
            var verdant = UnityEngine.Object.Instantiate(source.WorldStories[0]);
            var tideglass = UnityEngine.Object.Instantiate(source.WorldStories[1]);
            try
            {
                var catalogFields = new SerializedObject(copy);
                var worlds = catalogFields.FindProperty("_worldStories");
                worlds.GetArrayElementAtIndex(0).objectReferenceValue = verdant;
                worlds.GetArrayElementAtIndex(1).objectReferenceValue = tideglass;
                catalogFields.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(copy.HasValidWorldStories(), Is.True);
                string tideglassBefore = JsonUtility.ToJson(tideglass);
                string id = verdant.Activities[0].Id;
                string originalTitle = copy.FindActivity(id).Title;
                var storyFields = new SerializedObject(verdant);
                storyFields.FindProperty("Activities").GetArrayElementAtIndex(0).FindPropertyRelative("Title").stringValue = originalTitle + " (edited)";
                storyFields.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(copy.FindActivity(id).Title, Is.EqualTo(originalTitle + " (edited)"));
                Assert.That(JsonUtility.ToJson(tideglass), Is.EqualTo(tideglassBefore));
                storyFields.FindProperty("WorldId").stringValue = "broken-world";
                storyFields.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(copy.HasValidWorldStories(), Is.False, "A story asset cannot claim another world's identity.");
                Assert.That(copy.IsWorldStoryValid("verdant-reach"), Is.False);
                Assert.That(copy.IsWorldStoryValid("tideglass-coast"), Is.True);
                Assert.That(copy.FindActivity(tideglass.Activities[0].Id), Is.Not.Null);
                var session = new WorldSession();
                var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
                Assert.That(session.TryInitializeAdventure(copy, CommerceCatalog.Load(), "leafkit", new[] { starter }), Is.True, session.LastError);
                storyFields.FindProperty("WorldId").stringValue = "verdant-reach";
                storyFields.FindProperty("Activities").GetArrayElementAtIndex(0).FindPropertyRelative("Id").stringValue = tideglass.Activities[0].Id;
                storyFields.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(copy.IsWorldStoryValid("verdant-reach"), Is.False);
                Assert.That(copy.IsWorldStoryValid("tideglass-coast"), Is.False);
                Assert.That(copy.IsWorldStoryValid("emberfall-peaks"), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(copy);
                UnityEngine.Object.DestroyImmediate(verdant);
                UnityEngine.Object.DestroyImmediate(tideglass);
            }
        }

        [Test] public void EveryPuzzleHasRecoverableWrongAnswersAndDistinctAuthoredClues()
        {
            var puzzles=_catalog.Activities.Where(a=>a.Kind==AdventureKind.Puzzle).ToArray();
            Assert.That(puzzles.Length,Is.GreaterThanOrEqualTo(200));
            var field = FallingStarStory.Worlds.SelectMany(w => LocalAdventure.Investigations(w.Index).Select(t => t.Id(w.Id))).ToHashSet();
            foreach(var puzzle in puzzles)
            {
                Assert.That(puzzle.Choices,Has.Length.EqualTo(field.Contains(puzzle.Id) ? 2 : 4),puzzle.Id);
                Assert.That(puzzle.Choices.Count(c=>c.Correct),Is.EqualTo(1),puzzle.Id);
                Assert.That(puzzle.Choices.Where(c=>!c.Correct).All(c=>!string.IsNullOrWhiteSpace(c.Response)&&c.GrantedFlags.Length==0),Is.True,puzzle.Id);
                if (field.Contains(puzzle.Id))
                {
                    Assert.That(puzzle.Choices.Single(c => c.Correct).Id, Is.EqualTo("restore"), puzzle.Id);
                    Assert.That(puzzle.Choices.Select(c => c.Caption), Is.Unique, puzzle.Id);
                }
                else Assert.That(puzzle.Choices.Single(c=>c.Id=="hint").Correct,Is.False,puzzle.Id);
            }
            Assert.That(puzzles.Select(p=>p.Prompt).Distinct().Count(),Is.GreaterThanOrEqualTo(180));
            Assert.That(puzzles.Select(p=>Array.FindIndex(p.Choices,c=>c.Correct)).Distinct().Count(),Is.GreaterThan(1),"Solutions must not always occupy the first UI button.");
        }

        [Test] public void EachRealmAwardsTheNewElixirsThroughExistingQuestRewards()
        {
            foreach(string map in RealmAdventureContent.WorldIds)
            {
                var finale=_catalog.FindActivity(FallingStarStory.BeatId(map,FallingStarStory.BeatsPerWorld));
                foreach(string id in new[]{ItemIds.EmpowerElixir,ItemIds.WeakeningFlask})Assert.That(finale.Rewards.Count(grant=>grant.ItemId==id&&grant.Count==1),Is.EqualTo(1),map);
                Assert.That(finale.Rewards.Count(grant=>grant.ItemId.StartsWith("prism-",StringComparison.Ordinal)&&grant.Count==2+FallingStarStory.Find(map).Index/3),Is.EqualTo(1),map);
            }
        }

        [Test] public void EveryWorldsSevenStepsCompleteInOrderWithNoSkippingAndTheirOwnFlags()
        {
            foreach(RealmChapter chapter in _catalog.Chapters)
            {
                var flags=new HashSet<string>(StringComparer.Ordinal);
                for(int index=0;index<chapter.MainActivityIds.Length;index++)
                {
                    AdventureActivity activity=_catalog.FindActivity(chapter.MainActivityIds[index]);
                    // A step cannot be done before the one ahead of it, and each step has a single correct way to finish it.
                    if(index>0)Assert.That(activity.RequiredFlags.All(flags.Contains),Is.True,activity.Id+" prerequisites");
                    if(index>0)Assert.That(activity.RequiredFlags.Contains(AdventureFlags.Done(chapter.MainActivityIds[index-1])),Is.True,activity.Id);
                    Assert.That(activity.Choices.Count(c=>c.Correct),Is.EqualTo(1),activity.Id);
                    Resolve(activity,activity.Choices.Single(c=>c.Correct).Id,flags);
                }
                Assert.That(chapter.MainActivityIds.Select(AdventureFlags.Done).All(flags.Contains),Is.True,chapter.MapId);
            }
        }

        [Test] public void LegendaryInvestigationsCannotConcludeBeforeTheirActualCaptureChallenge()
        {
            foreach(var challenge in _catalog.Challenges.Where(c=>c.Legendary))
            {
                var quest=_catalog.Quests.Single(q=>q.Id==challenge.Id+"-investigation");
                var trace=_catalog.FindActivity(quest.ActivityIds[0]);var invite=_catalog.FindActivity(quest.ActivityIds[1]);var resolution=_catalog.FindActivity(quest.ActivityIds[2]);
                var flags=new HashSet<string>(StringComparer.Ordinal){AdventureFlags.EpilogueDone};
                Resolve(trace,"records",flags);Resolve(invite,"solve",flags);
                Assert.That(challenge.RequiredFlags.All(flags.Contains),Is.True);
                Assert.That(resolution.RequiredFlags.All(flags.Contains),Is.False);
                flags.Add(AdventureFlags.Done(challenge.Id));
                Resolve(resolution,"record",flags);
                Assert.That(quest.ActivityIds.Select(AdventureFlags.Done).All(flags.Contains),Is.True);
            }
        }

        [Test] public void TwentyTowerFloorsAreSequentialAndSuperbossRequiresEarnedPostgameMilestones()
        {
            var floors=_catalog.Challenges.Where(c=>c.TowerFloor>0).OrderBy(c=>c.TowerFloor).ToArray();
            Assert.That(floors.Select(c=>c.TowerFloor),Is.EqualTo(Enumerable.Range(1,20)));
            var flags=new HashSet<string>(StringComparer.Ordinal){AdventureFlags.EpilogueDone};
            for(int index=0;index<floors.Length;index++)
            {
                Assert.That(floors[index].RequiredFlags.All(flags.Contains),Is.True);
                if(index+1<floors.Length)Assert.That(floors[index+1].RequiredFlags.All(flags.Contains),Is.False);
                flags.Add(AdventureFlags.Done(floors[index].Id));
            }
            var boss=_catalog.Challenges.Single(c=>c.Superboss);Assert.That(boss.RequiredFlags.All(flags.Contains),Is.False);
            foreach(var challenge in _catalog.Challenges.Where(c=>c.Champion||c.Legendary))flags.Add(AdventureFlags.Done(challenge.Id));
            Assert.That(boss.RequiredFlags.All(flags.Contains),Is.True);
            Assert.That(_catalog.Challenges.Count(c=>c.Champion),Is.EqualTo(10));Assert.That(_catalog.Challenges.Count(c=>c.Legendary),Is.EqualTo(10));
        }

        [Test] public void SavedMapsKeepTheirCanonicalGraphAndEveryLiveActivityOwnsARealInteraction()
        {
            var maps=Copies();
            var saved=RealmAdventureCatalog.Load();
            // The saved catalog is the one bound to the saved maps. Every live (not retired) activity owns exactly one place, and no place is
            // listed twice. (The earlier whole-map validator is not used: it also rejects the free-roaming wild spots, which were never camps.)
            foreach(var map in maps)
            {
                Assert.That(map.Nodes.Select(n=>n.Id).Distinct(StringComparer.Ordinal).Count(),Is.EqualTo(map.Nodes.Length),"Duplicate node ids: "+map.Id);
                foreach(var activity in saved.Activities.Where(a=>a.MapId==map.Id&&!saved.IsRetired(a)))
                    Assert.That(map.Nodes.Count(n=>n.Id==activity.NodeId&&n.AdventureId==activity.Id),Is.EqualTo(1),"Every live activity owns an actual place: "+activity.Id);
                Assert.That(AssetDatabase.AssetPathToGUID(Path(map.Id)),Is.Not.Empty,map.Id);
                foreach(var story in FallingStarStory.Worlds.Where(w=>w.Id==map.Id))
                    foreach(var beat in story.Beats)
                        Assert.That(map.Nodes.Count(n=>n.Id==beat.NodeId&&n.AdventureId==beat.Id),Is.EqualTo(1),beat.Id);
            }
        }

        [Test] public void TheEarlierRealmBuilderRefusesToRebindTheFallingStarMainRoad()
        {
            var map=Copies().First();
            var error=Assert.Throws<InvalidOperationException>(()=>RealmContentBuilder.Configure(map,_catalog));
            Assert.That(error.Message,Does.Contain("Falling Star"));
        }

        [Test] public void EveryBattleAndEveryPostgameChallengeHasAnAdjacentFreeCamp()
        {
            var maps=Copies();
            var saved=RealmAdventureCatalog.Load();
            foreach(var map in maps)
            {
                // The free-roaming wild spots ("roaming-wild-n") and secret refuges ("secret-...") are open-field encounters, not campaign battles, and never had a camp.
                foreach(string id in map.Nodes.Where(n=>n.Id!=VerdantSecretEncounterAuthoring.LocationId && !n.Id.StartsWith("roaming-wild-",StringComparison.Ordinal) && !n.Id.StartsWith("secret-",StringComparison.Ordinal) && (n.Trigger==NodeTrigger.Wild||n.Trigger==NodeTrigger.Trainer||n.Trigger==NodeTrigger.Boss)).Select(n=>n.Id))
                {
                    var battle=map.Nodes.Single(n=>n.Id==id);
                    Assert.That(battle.NeighborNodeIds.Any(neighbor=>saved.FindAt(map.Id,neighbor)?.Kind==AdventureKind.Camp),Is.True,map.Id+"/"+id);
                }
            }
            Assert.That(saved.Activities.Count(a=>a.Kind==AdventureKind.Camp),Is.EqualTo(174));
            Assert.That(saved.Activities.Where(a=>a.Kind==AdventureKind.Camp).All(a=>a.RewardCoins==0&&a.RewardExperience==0&&a.Rewards.Length==0),Is.True);
        }

        [TestCase("dawnspire-sanctuary", LocalAdventure.SunTerraceCamp, 89.32f)]
        [TestCase("venomfen-marsh", LocalAdventure.ReedbedCamp, 73.90f)]
        [TestCase("venomfen-marsh", LocalAdventure.MarshLandingCamp, 122.50f)]
        [TestCase("venomfen-marsh", LocalAdventure.SpringCamp, 233.20f)]
        [Timeout(180000)]
        public void RoadsideRestHealsAnInjuredCompanionAndReturnsBeforeTakingAnyJob(string region, string campId, float x)
        {
            var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters" })
                .Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
            bool rested = false;
            GuidedCampaignWalk.Play("route-a", null, (session, map, _, phase) =>
            {
                if (rested || map.Id != region || phase != "start") return;
                var origin = session.GetCurrentNode(map);
                var camp = map.Nodes.Single(n => n.Id == campId);
                using var course = ExplorationWorldAudit.OpenCourse.Open(region);
                var points = course.Root.GetComponentsInChildren<Aevareth.UI.PlatformerStoryPoint>(true);
                var socket = points.Single(p => p.Matches(region, camp.Id));
                // The Spring's desired center overlaps a neighbor's spacing. The saved supported berth is 1.25 units west.
                float landing = campId == LocalAdventure.SpringCamp ? 231.95f : x;
                Assert.That(socket.GuidePosition.x, Is.EqualTo(landing).Within(.02f), campId);
                Assert.That(Mathf.Abs(socket.GuidePosition.x - x), Is.LessThanOrEqualTo(1.26f), campId);
                if (campId == LocalAdventure.MarshLandingCamp)
                {
                    var crossing = course.Root.GetComponentsInChildren<BoxCollider2D>(true).Single(c => c.name == "Crossing 3");
                    Assert.That(crossing.enabled && !crossing.isTrigger, Is.True);
                    Assert.That(crossing.transform.position.x, Is.EqualTo(127.75f).Within(.02f));
                    var checkpoint = (Transform)new SerializedObject(socket).FindProperty("_checkpoint").objectReferenceValue;
                    var motor = course.Root.GetComponentInChildren<Aevareth.UI.PlatformerMotor>(true);
                    var bodyCollider = motor.GetComponent<Collider2D>();
                    var bodySize = new SerializedObject(bodyCollider).FindProperty("m_Size").vector2Value;
                    float playerHalfWidth = Mathf.Abs(bodyCollider.transform.lossyScale.x) * bodySize.x * .5f;
                    Assert.That(playerHalfWidth, Is.GreaterThan(0f));
                    var campArt = course.Root.GetComponentsInChildren<Transform>(true).Single(tr => tr.name == "Course Visual - " + campId);
                    float beamLeft = crossing.transform.TransformPoint(crossing.offset - Vector2.right * crossing.size.x * .5f).x;
                    foreach (float xPosition in new[] { socket.GuidePosition.x, checkpoint.position.x, campArt.position.x })
                        Assert.That(xPosition + playerHalfWidth + .15f, Is.LessThan(beamLeft), "The standing player and ground artwork clear the raised crossing.");
                    foreach (string id in LocalAdventure.MarshEncounters)
                    {
                        Assert.That(camp.NeighborNodeIds, Does.Contain(id));
                        var slot = points.Single(p => p.Matches(region, id));
                        Assert.That(Vector2.Distance(slot.GuidePosition, socket.GuidePosition), Is.LessThan(22f), id);
                        Assert.That(slot.GuidePosition.y, Is.EqualTo(socket.GuidePosition.y).Within(.15f));
                    }
                }
                // Create a wounded party member in this isolated test journey. Travel and healing use the normal session.
                typeof(WorldProgress).GetMethod("SetMonsterHp", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(session.Progress, new object[] { starter.Id, 1 });
                Assert.That(session.Progress.GetMonsterHp(starter), Is.EqualTo(1));
                void Travel(string id)
                {
                    Assert.That(session.TryBeginPlatformerTravel(map, id), Is.True, session.LastError);
                    Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                }
                Travel(camp.Id);
                var rest = session.GetAdventureActivity(map, camp);
                Assert.That(rest.Kind, Is.EqualTo(AdventureKind.Camp));
                int coins = session.Progress.Coins, crystals = session.Progress.Crystals;
                Assert.That(session.TryResolveAdventureActivity(RealmAdventureCatalog.Load(), rest.Id, "rest", starter.Id,
                    monsters, Guid.NewGuid().ToString("N")), Is.True, session.LastError);
                Assert.That(session.Progress.GetMonsterHp(starter), Is.EqualTo(session.Progress.GetMonsterStats(starter).MaxHp));
                Assert.That(session.Progress.Coins, Is.EqualTo(coins));
                Assert.That(session.Progress.Crystals, Is.EqualTo(crystals));
                Travel(origin.Id);
                rested = true;
            });
            Assert.That(rested, Is.True);
        }

        [TestCase("umbral-hollow", "adv-umbral-hollow-act-civilian-names-trial-a", "Corvin's Vigil Match", 74)]
        [TestCase("venomfen-marsh", "adv-venomfen-marsh-act-clinic-samples-trial-a", "Vela's Clinic Field Drill", 84)]
        public void RoadDuelOpensAfterTheClueAndStartsTheAuthoredOpponent(string region, string id, string title, int level)
        {
            bool opened = false, locked = false;
            GuidedCampaignWalk.Play("route-a", null, (session, map, _, phase) =>
            {
                if (opened || map.Id != region || session.Progress.CurrentMapId != region) return;
                var node = map.Nodes.Single(n => n.Id == id);
                if (!session.IsAdventureComplete(FallingStarStory.BeatId(region, 5)))
                {
                    Assert.That(session.IsUnlocked(map, node), Is.False);
                    locked = true;
                    return;
                }
                Assert.That(locked, Is.True);
                var origin = session.GetCurrentNode(map);
                Assert.That(session.TryBeginPlatformerTravel(map, id), Is.True, session.LastError);
                Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                Assert.That(session.VisitNode(map, id, 17), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(node.Title, Is.EqualTo(title));
                Assert.That(session.Encounter.IsTrainer, Is.True);
                Assert.That(session.Encounter.Enemy, Is.EqualTo(node.TrainerMonster));
                Assert.That(session.Encounter.Level, Is.EqualTo(level));
                Assert.That(node.TrainerTeam, Has.Length.EqualTo(4));
                session.CancelEncounter();
                Assert.That(session.TryBeginPlatformerTravel(map, origin.Id), Is.True, session.LastError);
                Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                opened = true;
            });
            Assert.That(opened, Is.True);
        }

        [Test] public void EveryWorldHasARealBattleBeforeItsGuardianAndTheGuardianKeepsItsOriginalGates()
        {
            var maps=Copies();
            foreach(var map in maps)
            {
                var story=FallingStarStory.Find(map.Id);
                var battles=story.Beats.Where(b=>b.Kind==StoryBeatKind.Battle).ToArray();
                Assert.That(battles.Length,Is.EqualTo(2),map.Id+": one calming battle and the Guardian.");
                foreach(var beat in battles)
                {
                    var node=map.Nodes.Single(n=>n.Id==beat.NodeId);
                    Assert.That(new[]{NodeTrigger.Wild,NodeTrigger.Trainer,NodeTrigger.Boss}.Contains(node.Trigger),Is.True,beat.Id+" fights: "+node.Trigger);
                    if(node.Trigger==NodeTrigger.Trainer||node.Trigger==NodeTrigger.Boss)Assert.That(node.TrainerMonster,Is.Not.Null,beat.Id);
                }
                var guardian=map.Nodes.Single(n=>n.Id=="guardian");
                Assert.That(guardian.Trigger,Is.EqualTo(NodeTrigger.Boss));
                Assert.That(guardian.PrerequisiteNodeIds,Is.EqualTo(new[]{"shrine"}));
                Assert.That(guardian.RequiredStoryFlag,Is.EqualTo(map.Id+"-shrine"));
            }
        }

        [Test] public void EveryRewardUsesFinitePositiveKnownItemsAndNoCampOffersCurrencyFarming()
        {
            var known=new HashSet<string>(new[]{ItemIds.VitalDraught,ItemIds.EmpowerTonic,ItemIds.WeakeningVial,ItemIds.GreaterVitalDraught,ItemIds.EmpowerElixir,ItemIds.WeakeningFlask},StringComparer.Ordinal);
            foreach(string element in new[]{"land","water","fire","air","electric","ice","light","dark","poison","psychic"})known.Add("prism-"+element);
            foreach(var activity in _catalog.Activities)
            {
                Assert.That(activity.RewardCoins,Is.GreaterThanOrEqualTo(0));Assert.That(activity.RewardExperience,Is.GreaterThanOrEqualTo(0));
                foreach(var reward in activity.Rewards){Assert.That(known.Contains(reward.ItemId),Is.True,reward.ItemId);Assert.That(reward.Count,Is.GreaterThan(0));}
            }
            Assert.That(_catalog.Activities.Count(a=>a.Id.EndsWith("-main-5",StringComparison.Ordinal)&&a.Rewards.Single(reward=>reward.ItemId.StartsWith("prism-",StringComparison.Ordinal)).Count==2),Is.EqualTo(10));
        }

        private MapDefinition[] Copies()
        {
            foreach(string id in RealmAdventureContent.WorldIds)
            {
                var original=AssetDatabase.LoadAssetAtPath<MapDefinition>(Path(id));Assert.That(original,Is.Not.Null,id);
                var copy=UnityEngine.Object.Instantiate(original);_copies.Add(copy);
            }
            return _copies.ToArray();
        }
        private static string Path(string id)=>"Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/"+id+".asset";
        private static void Resolve(AdventureActivity activity,string choiceId,HashSet<string> flags)
        {
            Assert.That(activity.RequiredFlags.All(flags.Contains),Is.True,activity.Id+" prerequisites");
            var choice=activity.Choices.Single(c=>c.Id==choiceId);Assert.That(choice.Correct,Is.True,activity.Id);
            Assert.That(choice.RequiredFlags.All(flags.Contains),Is.True,activity.Id+" choice prerequisites");
            foreach(string flag in choice.GrantedFlags)flags.Add(flag);flags.Add(AdventureFlags.Done(activity.Id));
        }
    }
}
