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
            foreach(var challenge in _catalog.Challenges.Where(c=>c.RequiresCapture))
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
            foreach(var challenge in _catalog.Challenges.Where(c=>c.Champion||c.RequiresCapture))flags.Add(AdventureFlags.Done(challenge.Id));
            Assert.That(boss.RequiredFlags.All(flags.Contains),Is.True);
            Assert.That(_catalog.Challenges.Count(c=>c.Champion),Is.EqualTo(10));Assert.That(_catalog.Challenges.Count(c=>c.RequiresCapture),Is.EqualTo(10));
        }


        [Test] public void TheEarlierRealmBuilderRefusesToRebindTheRetiredConcordRoad()
        {
            var map=Copies().First();
            var error=Assert.Throws<InvalidOperationException>(()=>RealmContentBuilder.Configure(map,_catalog));
            Assert.That(error.Message,Does.Contain("retired Concord road"));
            Assert.That(_catalog.Chapters.All(c=>c.MainActivityIds.Length==0),Is.True);
            Assert.That(_catalog.Quests.Where(q=>!q.Optional),Is.Empty);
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
