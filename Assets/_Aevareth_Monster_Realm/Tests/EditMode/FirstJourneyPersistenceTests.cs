using System;
using System.IO;
using System.Reflection;
using Aevareth.Core;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    public sealed class FirstJourneyPersistenceTests
    {
        private string _directory,_path;
        [SetUp] public void SetUp(){_directory=Path.Combine(Path.GetTempPath(),"aevareth-first-journey-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_directory);_path=Path.Combine(_directory,"journey.json");}
        [TearDown] public void TearDown(){foreach(var file in Directory.GetFiles(_directory))File.Delete(file);Directory.Delete(_directory);}

        [Test] public void NewSaveStartsAtCharacterWithoutCreatingAFile()
        {Assert.That(Stage(new JourneyProfileStore(_path).Load()),Is.EqualTo("CharacterSelection"));Assert.That(File.Exists(_path),Is.False);}

        [TestCase(1,"wanderer","leafkit","Complete")]
        [TestCase(2,"wayfarer","aquafin","Complete")]
        [TestCase(2,"wanderer","","StarterSelection")]
        public void ExistingChoicesMigrateWithoutReplayingCompletedStagesOrRewritingTheDocument(int version,string character,string starter,string expected)
        {
            string json="{\"version\":"+version+",\"characterId\":\""+character+"\",\"starterId\":\""+starter+"\",\"characterName\":\"Aelia\",\"characterAge\":21}";
            File.WriteAllText(_path,json);var profile=new JourneyProfileStore(_path).Load();
            Assert.That(Stage(profile),Is.EqualTo(expected));Assert.That(profile.CharacterId,Is.EqualTo(character));Assert.That(profile.StarterId,Is.EqualTo(starter));Assert.That(File.ReadAllText(_path),Is.EqualTo(json));
        }

        [TestCase(0,0,"CharacterSelection")]
        [TestCase(1,0,"StarterSelection")]
        [TestCase(2,0,"Introduction")]
        [TestCase(3,0,"Tutorial")]
        [TestCase(3,2,"Tutorial")]
        [TestCase(4,4,"Complete")]
        public void EveryNewCheckpointAndTutorialPageSurvivesRestart(int stage,int page,string expected)
        {
            File.WriteAllText(_path,"{\"version\":3,\"characterId\":\"wanderer\",\"starterId\":\"leafkit\",\"characterName\":\"Aelia\",\"characterAge\":21,\"onboardingStage\":"+stage+",\"tutorialPage\":"+page+"}");
            var store=new JourneyProfileStore(_path);var profile=store.Load();Assert.That(Stage(profile),Is.EqualTo(expected));
            store.Save(profile);var reloaded=new JourneyProfileStore(_path).Load();Assert.That(Stage(reloaded),Is.EqualTo(expected));Assert.That(Page(reloaded),Is.EqualTo(page));
            Assert.That(reloaded.StarterId,Is.EqualTo("leafkit"));
        }

        [Test] public void FreshChoicesRequireTheCompleteIntroductionAndAllTutorialPages()
        {
            var profile=new JourneyProfile();profile=profile.WithCharacter("wayfarer").WithCharacterDetails("Aelia",21);
            profile=Step(profile,"ConfirmCharacter");RoundTrip(ref profile,"StarterSelection");
            profile=profile.WithStarter("aquafin");profile=Step(profile,"ConfirmStarter");RoundTrip(ref profile,"Introduction");
            profile=Step(profile,"CompleteIntroduction");RoundTrip(ref profile,"Tutorial");
            for(int page=0;page<4;page++)
            {
                var previous=profile;profile=Step(profile,"AdvanceTutorial",page);Assert.That(Page(profile),Is.EqualTo(page+1));
                var stale=Step(profile,"AdvanceTutorial",page);Assert.That(Page(stale),Is.EqualTo(page+1),"Duplicate/stale callbacks cannot skip another page.");
                Assert.That(Page(previous),Is.EqualTo(page));RoundTrip(ref profile,page==3?"Complete":"Tutorial");
            }
            Assert.That(Step(profile,"CompleteIntroduction"),Is.SameAs(profile),"A completed introduction is idempotent.");
        }

        [TestCase("{broken")]
        [TestCase("{\"version\":999,\"characterId\":\"wanderer\"}")]
        [TestCase("{\"version\":3,\"onboardingStage\":99}")]
        public void InvalidDocumentsRemainIntactAndExposeALoadError(string json)
        {
            File.WriteAllText(_path,json);var store=new JourneyProfileStore(_path);store.Load();
            var error=typeof(JourneyProfileStore).GetProperty("LastLoadError");Assert.That(error,Is.Not.Null,"The runtime owner must distinguish an unreadable save from a fresh journey.");
            Assert.That(error.GetValue(store) as string,Is.Not.Empty);Assert.That(File.ReadAllText(_path),Is.EqualTo(json));
        }

        private void RoundTrip(ref JourneyProfile profile,string expected){new JourneyProfileStore(_path).Save(profile);profile=new JourneyProfileStore(_path).Load();Assert.That(Stage(profile),Is.EqualTo(expected));}
        private static string Stage(JourneyProfile profile){var property=typeof(JourneyProfile).GetProperty("OnboardingStage");Assert.That(property,Is.Not.Null,"Saved one-time onboarding checkpoints are missing.");return property.GetValue(profile).ToString();}
        private static int Page(JourneyProfile profile){var property=typeof(JourneyProfile).GetProperty("TutorialPage");Assert.That(property,Is.Not.Null);return (int)property.GetValue(profile);}
        private static JourneyProfile Step(JourneyProfile profile,string name,params object[] args){var method=typeof(JourneyProfile).GetMethod(name,BindingFlags.Public|BindingFlags.Instance);Assert.That(method,Is.Not.Null,name+" checkpoint operation is missing.");return (JourneyProfile)method.Invoke(profile,args);}
    }
}
