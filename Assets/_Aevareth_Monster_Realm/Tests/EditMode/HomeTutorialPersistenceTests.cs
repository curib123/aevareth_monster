using System;
using System.IO;
using Aevareth.Core;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Home tutorial progress lives in the journey profile: autosave, legacy migration and portable saves.</summary>
    public sealed class HomeTutorialPersistenceTests
    {
        private string _root;

        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "aevareth-home-tutorial-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        private JourneyProfileStore Store(string name = "profile.json") => new JourneyProfileStore(Path.Combine(_root, name));

        private static JourneyProfile FinishedOnboarding()
        {
            var profile = new JourneyProfile("wayfarer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Tutorial, 0, HomeTutorialStatus.Pending, 0);
            for (int page = 0; page < JourneyProfile.TutorialPageCount; page++) profile = profile.AdvanceTutorial(page);
            return profile;
        }

        [Test] public void NewJourneyOwesTheTutorialOnlyAfterOnboardingCompletes()
        {
            var fresh = new JourneyProfile();
            Assert.That(fresh.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(fresh.ShouldOfferHomeTutorial, Is.False, "Character creation must finish first.");
            var introduction = new JourneyProfile("wayfarer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Introduction);
            Assert.That(introduction.ShouldOfferHomeTutorial, Is.False);
            var done = FinishedOnboarding();
            Assert.That(done.OnboardingStage, Is.EqualTo(JourneyOnboardingStage.Complete));
            Assert.That(done.ShouldOfferHomeTutorial, Is.True, "Onboarding carries the pending tutorial through to Home.");
            Assert.That(done.HomeTutorialStep, Is.Zero);
        }

        [Test] public void ProfilesBuiltAlreadyCompleteAreNeverForcedThroughIt()
        {
            var complete = new JourneyProfile("wanderer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Complete);
            Assert.That(complete.HomeTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(complete.ShouldOfferHomeTutorial, Is.False);
        }

        [Test] public void StepsAdvanceInOrderAndIgnoreStaleOrDuplicateRequests()
        {
            var profile = FinishedOnboarding();
            var one = profile.AdvanceHomeTutorial(0);
            Assert.That(one.HomeTutorialStep, Is.EqualTo(1));
            Assert.That(one.AdvanceHomeTutorial(0), Is.SameAs(one), "A duplicate completion event must not skip a step.");
            Assert.That(one.AdvanceHomeTutorial(5), Is.SameAs(one), "A stale or forged step must be ignored.");
            Assert.That(one.AdvanceHomeTutorial(1).HomeTutorialStep, Is.EqualTo(2));
            Assert.That(one.ShouldOfferHomeTutorial, Is.True);
        }

        [Test] public void CompletingOrSkippingStopsTheOfferAndKeepsOnboarding()
        {
            var progressed = FinishedOnboarding().AdvanceHomeTutorial(0).AdvanceHomeTutorial(1);
            var completed = progressed.CompleteHomeTutorial(7);
            Assert.That(completed.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Completed));
            Assert.That(completed.ShouldOfferHomeTutorial, Is.False);
            Assert.That(completed.HomeTutorialStep, Is.EqualTo(7));
            Assert.That(completed.AdvanceHomeTutorial(7), Is.SameAs(completed));
            Assert.That(completed.SkipHomeTutorial(), Is.SameAs(completed), "A finished tutorial cannot become skipped.");
            var skipped = progressed.SkipHomeTutorial();
            Assert.That(skipped.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Skipped));
            Assert.That(skipped.ShouldOfferHomeTutorial, Is.False);
            Assert.That(skipped.HomeTutorialStep, Is.EqualTo(2));
            Assert.That(skipped.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(skipped.StarterId, Is.EqualTo("leafkit"));
            Assert.That(skipped.OnboardingStage, Is.EqualTo(JourneyOnboardingStage.Complete));
        }

        [Test] public void ProgressSurvivesSaveAndLoad()
        {
            var store = Store();
            store.Save(FinishedOnboarding().AdvanceHomeTutorial(0).AdvanceHomeTutorial(1).AdvanceHomeTutorial(2));
            var loaded = Store().Load();
            Assert.That(loaded.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(loaded.HomeTutorialStep, Is.EqualTo(3));
            Assert.That(loaded.ShouldOfferHomeTutorial, Is.True);
            Assert.That(File.ReadAllText(Path.Combine(_root, "profile.json")), Does.Contain("\"version\": " + JourneyProfile.CurrentSchemaVersion));

            store.Save(loaded.SkipHomeTutorial());
            var skipped = Store().Load();
            Assert.That(skipped.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Skipped));
            Assert.That(skipped.ShouldOfferHomeTutorial, Is.False);
        }

        [Test] public void EstablishedVersionThreeJourneysAreNotForcedThroughTheTutorial()
        {
            File.WriteAllText(Path.Combine(_root, "profile.json"),
                "{\"version\":3,\"characterId\":\"wayfarer\",\"starterId\":\"leafkit\",\"characterName\":\"Aelia\",\"characterAge\":21,\"onboardingStage\":4,\"tutorialPage\":4}");
            var loaded = Store().Load();
            Assert.That(loaded.OnboardingStage, Is.EqualTo(JourneyOnboardingStage.Complete));
            Assert.That(loaded.HomeTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(loaded.ShouldOfferHomeTutorial, Is.False);
        }

        [Test] public void VersionOneAndTwoJourneysAreNotForcedEither()
        {
            File.WriteAllText(Path.Combine(_root, "v2.json"),
                "{\"version\":2,\"characterId\":\"wanderer\",\"starterId\":\"aquafin\",\"characterName\":\"Aelia\",\"characterAge\":21}");
            File.WriteAllText(Path.Combine(_root, "v1.json"), "{\"version\":1,\"characterId\":\"wanderer\",\"starterId\":\"aquafin\"}");
            Assert.That(Store("v2.json").Load().ShouldOfferHomeTutorial, Is.False);
            Assert.That(Store("v1.json").Load().ShouldOfferHomeTutorial, Is.False);
        }

        [Test] public void VersionThreeJourneyStillOnboardingStillReachesTheTutorial()
        {
            File.WriteAllText(Path.Combine(_root, "profile.json"),
                "{\"version\":3,\"characterId\":\"wayfarer\",\"starterId\":\"leafkit\",\"characterName\":\"Aelia\",\"characterAge\":21,\"onboardingStage\":3,\"tutorialPage\":2}");
            var loaded = Store().Load();
            Assert.That(loaded.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(loaded.ShouldOfferHomeTutorial, Is.False, "Not until onboarding completes.");
            var done = loaded.AdvanceTutorial(2).AdvanceTutorial(3);
            Assert.That(done.ShouldOfferHomeTutorial, Is.True);
        }

        [Test] public void NewerProfileVersionsAreStillRejectedWithoutDataLoss()
        {
            File.WriteAllText(Path.Combine(_root, "profile.json"), "{\"version\":99,\"characterId\":\"wanderer\"}");
            var store = Store();
            var loaded = store.Load();
            Assert.That(loaded.HasCharacter, Is.False);
            Assert.That(store.LastLoadError, Is.Not.Empty);
        }

        [Test] public void ChangingTheStarterOrNameKeepsTutorialProgress()
        {
            var profile = new JourneyProfile("wayfarer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Introduction).WithCharacterDetails("Bryn", 30);
            Assert.That(profile.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            var advanced = FinishedOnboarding().AdvanceHomeTutorial(0).WithCharacterDetails("Bryn", 30);
            Assert.That(advanced.HomeTutorialStep, Is.EqualTo(1));
        }

        [Test] public void TutorialProgressTravelsInPortableSaves()
        {
            string from = Path.Combine(_root, "from"), to = Path.Combine(_root, "to");
            Directory.CreateDirectory(from); Directory.CreateDirectory(to);
            var source = new SaveLocation(from, false, () => string.Empty);
            var destination = new SaveLocation(to, false, () => string.Empty);
            new JourneyProfileStore(source.ProfilePath).Save(FinishedOnboarding().AdvanceHomeTutorial(0).AdvanceHomeTutorial(1));
            File.WriteAllText(source.WorldPath,
                "{\"version\":14,\"currentMapId\":\"verdant-reach\",\"completedNodes\":[],\"storyFlags\":[],\"capturedMonsterIds\":[\"leafkit\"],\"seenMonsterIds\":[\"leafkit\"],\"depletedWildNodes\":[],\"coins\":10,\"currentNodes\":[],\"activeMonsterId\":\"leafkit\",\"equippedMonsterIds\":[\"leafkit\"],\"inventory\":[]}");
            string package = Path.Combine(_root, "tutorial.aevsave");
            var exported = PortableJourneySaves.Export(source, package);
            Assert.That(exported.Success, Is.True, exported.ToString());
            var imported = PortableJourneySaves.Import(destination, package);
            Assert.That(imported.Success, Is.True, imported.ToString());
            var restored = new JourneyProfileStore(destination.ProfilePath).Load();
            Assert.That(restored.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(restored.HomeTutorialStep, Is.EqualTo(2));
            Assert.That(restored.ShouldOfferHomeTutorial, Is.True);
        }
    }
}
