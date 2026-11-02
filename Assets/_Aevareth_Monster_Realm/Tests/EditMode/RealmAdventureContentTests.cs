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
            Assert.That(_catalog.Chapters.First().MinHours,Is.EqualTo(4));Assert.That(_catalog.Chapters.Last().MaxHours,Is.EqualTo(12));
            int previous=0;
            foreach(RealmChapter chapter in _catalog.Chapters)
            {
                var branches=_catalog.Quests.Where(q=>q.MapId==chapter.MapId&&q.Optional&&!q.Id.EndsWith("-legendary-investigation",StringComparison.Ordinal)).ToArray();
                Assert.That(branches.Length,Is.GreaterThanOrEqualTo(previous));previous=branches.Length;
                Assert.That(chapter.MainActivityIds,Has.Length.EqualTo(29+3*chapter.Index));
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
            Assert.That(catalog.Activities.Length, Is.EqualTo(785));
            Assert.That(catalog.Quests.Length, Is.EqualTo(95));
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
            foreach(var puzzle in puzzles)
            {
                Assert.That(puzzle.Choices,Has.Length.EqualTo(4),puzzle.Id);
                Assert.That(puzzle.Choices.Count(c=>c.Correct),Is.EqualTo(1),puzzle.Id);
                Assert.That(puzzle.Choices.Where(c=>!c.Correct).All(c=>!string.IsNullOrWhiteSpace(c.Response)&&c.GrantedFlags.Length==0),Is.True,puzzle.Id);
                Assert.That(puzzle.Choices.Single(c=>c.Id=="hint").Correct,Is.False,puzzle.Id);
            }
            Assert.That(puzzles.Select(p=>p.Prompt).Distinct().Count(),Is.GreaterThanOrEqualTo(180));
            Assert.That(puzzles.Select(p=>Array.FindIndex(p.Choices,c=>c.Correct)).Distinct().Count(),Is.GreaterThan(1),"Solutions must not always occupy the first UI button.");
        }

        [Test] public void EachRealmAwardsTheNewElixirsThroughExistingQuestRewards()
        {
            foreach(string map in RealmAdventureContent.WorldIds)
            {
                var finale=_catalog.FindActivity(map+"-main-5");
                foreach(string id in new[]{ItemIds.EmpowerElixir,ItemIds.WeakeningFlask})Assert.That(finale.Rewards.Count(grant=>grant.ItemId==id&&grant.Count==1),Is.EqualTo(1),map);
            }
        }

        [TestCase("route-a")][TestCase("route-b")]
        public void EitherMainApproachHasAnActualWitnessBranchAndCompletableSharedResolution(string chosen)
        {
            foreach(RealmChapter chapter in _catalog.Chapters)
            {
                var flags=new HashSet<string>(StringComparer.Ordinal);
                foreach(string id in chapter.MainActivityIds)
                {
                    AdventureActivity activity=_catalog.FindActivity(id);
                    string preferred=activity.Choices.Any(c=>c.Id==chosen&&c.Correct&&c.RequiredFlags.All(flags.Contains))?chosen:
                        activity.Choices.First(c=>c.Correct&&c.RequiredFlags.All(flags.Contains)).Id;
                    Resolve(activity,preferred,flags);
                    if(id==chapter.MapId+"-main-2")
                    {
                        AdventureActivity witness=_catalog.FindActivity(chapter.MapId+"-"+chosen);
                        Assert.That(witness.RequiredFlags.All(flags.Contains),Is.True);
                        var other=_catalog.FindActivity(chapter.MapId+"-"+(chosen=="route-a"?"route-b":"route-a"));
                        Assert.That(other.RequiredFlags.All(flags.Contains),Is.False);
                        Resolve(witness,"witness",flags);
                    }
                    if(activity.QuestId!=null&&activity.QuestId.Contains("-act-"))
                    {
                        if(id.EndsWith("-mechanism",StringComparison.Ordinal))flags.Add(AdventureFlags.Done(activity.QuestId+"-trial-a"));
                        if(id.EndsWith("-balance",StringComparison.Ordinal))flags.Add(AdventureFlags.Done(activity.QuestId+"-trial-b"));
                    }
                }
                Assert.That(chapter.MainActivityIds.Select(AdventureFlags.Done).All(flags.Contains),Is.True);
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

        [Test] public void BuilderPreservesEveryOriginalPositionEdgeAndGuidWhileBindingPlayableActivities()
        {
            var maps=Copies();
            var positions=maps.ToDictionary(m=>m.Id,m=>m.Nodes.ToDictionary(n=>n.Id,n=>n.FieldPosition));
            var edges=maps.ToDictionary(m=>m.Id,m=>m.Nodes.SelectMany(n=>n.NeighborNodeIds.Select(id=>n.Id+"/"+id)).ToArray());
            var guids=RealmAdventureContent.WorldIds.ToDictionary(id=>id,id=>AssetDatabase.AssetPathToGUID(Path(id)));
            foreach(var map in maps)RealmContentBuilder.Configure(map,_catalog);
            Assert.DoesNotThrow(()=>RealmContentBuilder.Validate(_catalog,maps));
            foreach(var map in maps)
            {
                foreach(var original in positions[map.Id])Assert.That(map.Nodes.Single(n=>n.Id==original.Key).FieldPosition,Is.EqualTo(original.Value));
                var current=map.Nodes.SelectMany(n=>n.NeighborNodeIds.Select(id=>n.Id+"/"+id)).ToArray();
                Assert.That(edges[map.Id].All(current.Contains),Is.True,map.Id);
                Assert.That(AssetDatabase.AssetPathToGUID(Path(map.Id)),Is.EqualTo(guids[map.Id]));
                Assert.That(map.Nodes.Count(n=>n.Id.StartsWith("trail-",StringComparison.Ordinal)&&!string.IsNullOrEmpty(n.AdventureId)),Is.EqualTo(10),map.Id);
                Assert.That(map.Nodes.Single(n=>n.Id=="guardian").AdventureRequiredFlags,Has.Length.EqualTo(29+3*Array.IndexOf(RealmAdventureContent.WorldIds,map.Id)));
            }
        }

        [Test] public void EveryOriginalMainBattleAndEveryPostgameChallengeHasAnAdjacentFreeCamp()
        {
            var maps=Copies();foreach(var map in maps)RealmContentBuilder.Configure(map,_catalog);
            foreach(var map in maps)
            {
                foreach(string id in map.Nodes.Where(n=>n.Id!=VerdantSecretEncounterAuthoring.LocationId && (n.Trigger==NodeTrigger.Wild||n.Trigger==NodeTrigger.Trainer||n.Trigger==NodeTrigger.Boss)).Select(n=>n.Id))
                {
                    var battle=map.Nodes.Single(n=>n.Id==id);
                    Assert.That(battle.NeighborNodeIds.Any(neighbor=>_catalog.FindAt(map.Id,neighbor)?.Kind==AdventureKind.Camp),Is.True,map.Id+"/"+id);
                }
            }
            Assert.That(_catalog.Activities.Count(a=>a.Kind==AdventureKind.Camp),Is.EqualTo(174));
            Assert.That(_catalog.Activities.Where(a=>a.Kind==AdventureKind.Camp).All(a=>a.RewardCoins==0&&a.RewardExperience==0&&a.Rewards.Length==0),Is.True);
        }

        [Test] public void ThreeMainActsPerRealmRequireTwoRealDistinctKeeperVictories()
        {
            var maps=Copies();foreach(var map in maps)RealmContentBuilder.Configure(map,_catalog);
            foreach(var map in maps)
            {
                var acts=RealmAdventureContent.MainActs(_catalog,map.Id);Assert.That(acts,Has.Length.EqualTo(3));
                foreach(var act in acts)
                {
                    Assert.That(act.ActivityIds,Has.Length.EqualTo(8+Array.IndexOf(RealmAdventureContent.WorldIds,map.Id)));
                    foreach(string trial in new[]{"a","b"})
                    {
                        string flag=AdventureFlags.Done(act.Id+"-trial-"+trial);
                        var battle=map.Nodes.Single(n=>n.GrantedStoryFlag==flag);
                        Assert.That(battle.Trigger,Is.EqualTo(NodeTrigger.Trainer));Assert.That(battle.TrainerMonster,Is.Not.Null);
                        Assert.That(_catalog.Activities.Any(a=>a.RequiredFlags.Contains(flag)),Is.True,flag);
                    }
                }
            }
        }

        [Test] public void RepeatedBuilderConfigurationDoesNotDuplicateActivitiesRoutesOrChallengeNodes()
        {
            var maps=Copies();foreach(var map in maps)RealmContentBuilder.Configure(map,_catalog);
            var counts=maps.ToDictionary(m=>m.Id,m=>new[]{m.Nodes.Length,m.FieldRoutes.Length,m.Routes.Length});
            var second=RealmAdventureContent.CreateDefaults();
            try
            {
                foreach(var map in maps)RealmContentBuilder.Configure(map,second);
                RealmContentBuilder.Validate(second,maps);
                foreach(var map in maps)Assert.That(new[]{map.Nodes.Length,map.FieldRoutes.Length,map.Routes.Length},Is.EqualTo(counts[map.Id]),map.Id);
            }
            finally{UnityEngine.Object.DestroyImmediate(second);}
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
