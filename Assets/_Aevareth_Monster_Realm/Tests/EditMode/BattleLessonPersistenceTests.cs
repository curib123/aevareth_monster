using System;
using System.IO;
using Aevareth.Core;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Contextual lessons live in the journey profile (schema 6) beside the Home tutorial.</summary>
    public sealed class BattleLessonPersistenceTests
    {
        private string _root;

        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "aevareth-battle-lessons-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        private string ProfileFile => Path.Combine(_root, "profile.json");
        private JourneyProfileStore Store() => new JourneyProfileStore(ProfileFile);

        private static JourneyProfile NewJourneyAtHome()
        {
            var profile = new JourneyProfile("wayfarer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Tutorial, 0, HomeTutorialStatus.Pending, 0);
            for (int page = 0; page < JourneyProfile.TutorialPageCount; page++) profile = profile.AdvanceTutorial(page);
            return profile;
        }

        [Test] public void NewJourneysOweTheBattleCaptureAndItemLessonsOnceOnboardingCompletes()
        {
            var fresh = new JourneyProfile();
            Assert.That(fresh.BattleTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(fresh.CaptureTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(fresh.MonsterManagementTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(fresh.LevelUpTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(fresh.ItemTutorialsOffered, Is.True);
            Assert.That(fresh.ShouldOfferLesson(TutorialLesson.Battle), Is.False, "Not before onboarding finishes.");
            var home = NewJourneyAtHome();
            Assert.That(home.ShouldOfferLesson(TutorialLesson.Battle), Is.True);
            Assert.That(home.ShouldOfferLesson(TutorialLesson.Capture), Is.True);
            Assert.That(home.ShouldOfferLesson(TutorialLesson.MonsterManagement), Is.True);
            Assert.That(home.ShouldOfferLesson(TutorialLesson.LevelUp), Is.True);
            Assert.That(home.ShouldOfferItemTutorial(0), Is.True);
        }

        [Test] public void EstablishedOrPrebuiltCompleteJourneysAreNeverForcedIntoTheNewLessons()
        {
            var complete = new JourneyProfile("wanderer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Complete);
            Assert.That(complete.BattleTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(complete.CaptureTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(complete.MonsterManagementTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(complete.LevelUpTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(complete.ItemTutorialsOffered, Is.False);
            Assert.That(complete.ShouldOfferLesson(TutorialLesson.Battle), Is.False);
            Assert.That(complete.ShouldOfferItemTutorial(0), Is.False);
            Assert.That(complete.AdvanceLesson(TutorialLesson.Battle, 0), Is.SameAs(complete), "A lesson that is not owed never advances.");
        }

        [Test] public void LessonStepsAdvanceInOrderAndIgnoreStaleOrDuplicateRequests()
        {
            var profile = NewJourneyAtHome();
            var one = profile.AdvanceLesson(TutorialLesson.Battle, 0);
            Assert.That(one.BattleTutorialStep, Is.EqualTo(1));
            Assert.That(one.AdvanceLesson(TutorialLesson.Battle, 0), Is.SameAs(one), "A duplicate completion must not skip a step.");
            Assert.That(one.AdvanceLesson(TutorialLesson.Battle, 7), Is.SameAs(one), "A stale or forged step is ignored.");
            Assert.That(one.CaptureTutorialStep, Is.Zero, "Lessons keep separate progress.");
            Assert.That(one.HomeTutorialStep, Is.EqualTo(profile.HomeTutorialStep));
            var capture = one.AdvanceLesson(TutorialLesson.Capture, 0).AdvanceLesson(TutorialLesson.Capture, 1);
            Assert.That(capture.CaptureTutorialStep, Is.EqualTo(2));
            Assert.That(capture.BattleTutorialStep, Is.EqualTo(1));
            var management = capture.AdvanceLesson(TutorialLesson.MonsterManagement, 0);
            Assert.That(management.MonsterManagementTutorialStep, Is.EqualTo(1));
            Assert.That(management.LevelUpTutorialStep, Is.Zero, "Lessons keep separate progress.");
        }

        [Test] public void ALessonThatStartedButDidNotFinishIsRetiredInsteadOfResuming()
        {
            var home = NewJourneyAtHome();
            var started = home.AdvanceLesson(TutorialLesson.Battle, 0).AdvanceLesson(TutorialLesson.Battle, 1);
            Assert.That(started.ShouldOfferLesson(TutorialLesson.Battle), Is.True);
            var retired = started.RetireStartedLessons(TutorialLesson.Battle, TutorialLesson.Capture);
            Assert.That(retired.BattleTutorial, Is.EqualTo(HomeTutorialStatus.Skipped));
            Assert.That(retired.ShouldOfferLesson(TutorialLesson.Battle), Is.False, "A guide is shown once.");
            Assert.That(retired.ShouldOfferLesson(TutorialLesson.Capture), Is.True, "A lesson that never started is still owed.");
            Assert.That(retired.RetireStartedLessons(TutorialLesson.Battle, TutorialLesson.Capture), Is.SameAs(retired));
            var finished = home.CompleteLesson(TutorialLesson.Capture, 3).RetireStartedLessons(TutorialLesson.Capture);
            Assert.That(finished.CaptureTutorial, Is.EqualTo(HomeTutorialStatus.Completed));
        }

        [Test] public void LaunchRetiresEveryHalfWayLessonIncludingTheHomeTour()
        {
            var profile = NewJourneyAtHome().AdvanceHomeTutorial(0).AdvanceLesson(TutorialLesson.MonsterManagement, 0);
            Assert.That(profile.ShouldOfferHomeTutorial, Is.True);
            var all = (TutorialLesson[])Enum.GetValues(typeof(TutorialLesson));
            var launched = profile.RetireStartedLessons(all);
            Assert.That(launched.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Skipped));
            Assert.That(launched.MonsterManagementTutorial, Is.EqualTo(HomeTutorialStatus.Skipped));
            Assert.That(launched.ShouldOfferHomeTutorial, Is.False);
            Assert.That(launched.BattleTutorial, Is.EqualTo(HomeTutorialStatus.Pending), "Lessons that never started are untouched.");
            var store = Store(); store.Save(launched);
            Assert.That(store.Load().HomeTutorial, Is.EqualTo(HomeTutorialStatus.Skipped), "The retirement survives a restart.");
        }

        [Test] public void CompletingOrSkippingOneLessonLeavesTheOthersOwed()
        {
            var profile = NewJourneyAtHome().AdvanceLesson(TutorialLesson.Battle, 0);
            var done = profile.CompleteLesson(TutorialLesson.Battle, 5);
            Assert.That(done.BattleTutorial, Is.EqualTo(HomeTutorialStatus.Completed));
            Assert.That(done.BattleTutorialStep, Is.EqualTo(5));
            Assert.That(done.ShouldOfferLesson(TutorialLesson.Battle), Is.False);
            Assert.That(done.ShouldOfferLesson(TutorialLesson.Capture), Is.True);
            Assert.That(done.CompleteLesson(TutorialLesson.Battle, 9), Is.SameAs(done), "Completion is final.");
            var skipped = done.SkipLesson(TutorialLesson.Capture);
            Assert.That(skipped.CaptureTutorial, Is.EqualTo(HomeTutorialStatus.Skipped));
            Assert.That(skipped.BattleTutorial, Is.EqualTo(HomeTutorialStatus.Completed));
            Assert.That(skipped.MonsterManagementTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(skipped.SkipLesson(TutorialLesson.Capture), Is.SameAs(skipped));
            Assert.That(skipped.HomeTutorial, Is.EqualTo(HomeTutorialStatus.Pending), "The Home tutorial is unaffected.");
        }

        [Test] public void ItemLessonsAreRecordedOncePerBehaviourAndValidated()
        {
            var profile = NewJourneyAtHome();
            var heal = profile.MarkItemTutorialSeen(0);
            Assert.That(heal.HasSeenItemTutorial(0), Is.True);
            Assert.That(heal.ShouldOfferItemTutorial(0), Is.False);
            Assert.That(heal.ShouldOfferItemTutorial(6), Is.True);
            Assert.That(heal.MarkItemTutorialSeen(0), Is.SameAs(heal), "A lesson is recorded once.");
            Assert.That(heal.MarkItemTutorialSeen(-1), Is.SameAs(heal));
            Assert.That(heal.MarkItemTutorialSeen(JourneyProfile.MaxItemTutorials), Is.SameAs(heal));
            Assert.Throws<ArgumentOutOfRangeException>(() => new JourneyProfile("wayfarer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Complete,
                JourneyProfile.TutorialPageCount, HomeTutorialStatus.Completed, 0, HomeTutorialStatus.Pending, 0, HomeTutorialStatus.Pending, 0, true, 1 << JourneyProfile.MaxItemTutorials));
            Assert.Throws<ArgumentOutOfRangeException>(() => new JourneyProfile("wayfarer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Complete,
                JourneyProfile.TutorialPageCount, HomeTutorialStatus.Completed, 0, HomeTutorialStatus.Pending, JourneyProfile.MaxLessonStep + 1));
        }

        [Test] public void EveryLessonFieldSurvivesSaveAndLoad()
        {
            var profile = NewJourneyAtHome().AdvanceHomeTutorial(0).AdvanceLesson(TutorialLesson.Battle, 0).AdvanceLesson(TutorialLesson.Battle, 1)
                .AdvanceLesson(TutorialLesson.MonsterManagement, 0).AdvanceLesson(TutorialLesson.LevelUp, 0)
                .SkipLesson(TutorialLesson.Capture).MarkItemTutorialSeen(2).MarkItemTutorialSeen(5);
            Store().Save(profile);
            Assert.That(File.ReadAllText(ProfileFile), Does.Contain("\"version\": " + JourneyProfile.CurrentSchemaVersion));
            var loaded = Store().Load();
            Assert.That(Store().LastLoadError, Is.Empty);
            Assert.That(loaded.BattleTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(loaded.BattleTutorialStep, Is.EqualTo(2));
            Assert.That(loaded.CaptureTutorial, Is.EqualTo(HomeTutorialStatus.Skipped));
            Assert.That(loaded.MonsterManagementTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(loaded.MonsterManagementTutorialStep, Is.EqualTo(1));
            Assert.That(loaded.LevelUpTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            Assert.That(loaded.LevelUpTutorialStep, Is.EqualTo(1));
            Assert.That(loaded.ItemTutorialsOffered, Is.True);
            Assert.That(loaded.ItemTutorialsSeen, Is.EqualTo((1 << 2) | (1 << 5)));
            Assert.That(loaded.HomeTutorialStep, Is.EqualTo(1));
        }

        [Test] public void DerivedProfilesKeepLessonProgress()
        {
            var profile = NewJourneyAtHome().AdvanceLesson(TutorialLesson.Battle, 0)
                .AdvanceLesson(TutorialLesson.MonsterManagement, 0).MarkItemTutorialSeen(3);
            foreach (var derived in new[] { profile.WithCharacterDetails("Bryn", 30), profile.AdvanceHomeTutorial(0), profile.SkipHomeTutorial(),
                         profile.CompleteHomeTutorial(7), profile.WithStarter("aquafin") })
            {
                Assert.That(derived.BattleTutorialStep, Is.EqualTo(1));
                Assert.That(derived.MonsterManagementTutorialStep, Is.EqualTo(1));
                Assert.That(derived.ItemTutorialsSeen, Is.EqualTo(1 << 3));
                Assert.That(derived.CaptureTutorial, Is.EqualTo(HomeTutorialStatus.Pending));
            }
        }

        [TestCase(1, HomeTutorialStatus.Pending)]
        [TestCase(2, HomeTutorialStatus.NotOffered)]
        [TestCase(3, HomeTutorialStatus.NotOffered)]
        public void VersionFourJourneysOweTheLessonsOnlyWhileTheyStillOweTheHomeTutorial(int homeStatus, HomeTutorialStatus expected)
        {
            File.WriteAllText(ProfileFile, "{\"version\":4,\"characterId\":\"wayfarer\",\"starterId\":\"leafkit\",\"characterName\":\"Aelia\",\"characterAge\":21," +
                "\"onboardingStage\":4,\"tutorialPage\":4,\"homeTutorialStatus\":" + homeStatus + ",\"homeTutorialStep\":2}");
            var loaded = Store().Load();
            Assert.That(Store().LastLoadError, Is.Empty);
            Assert.That(loaded.HomeTutorial, Is.EqualTo((HomeTutorialStatus)homeStatus));
            Assert.That(loaded.BattleTutorial, Is.EqualTo(expected));
            Assert.That(loaded.CaptureTutorial, Is.EqualTo(expected));
            Assert.That(loaded.MonsterManagementTutorial, Is.EqualTo(expected));
            Assert.That(loaded.LevelUpTutorial, Is.EqualTo(expected));
            Assert.That(loaded.ItemTutorialsOffered, Is.EqualTo(expected == HomeTutorialStatus.Pending));
            Assert.That(loaded.BattleTutorialStep, Is.Zero);
        }

        [Test] public void OlderEstablishedJourneysStayFreeOfTheLessons()
        {
            File.WriteAllText(ProfileFile, "{\"version\":3,\"characterId\":\"wayfarer\",\"starterId\":\"leafkit\",\"characterName\":\"Aelia\",\"characterAge\":21,\"onboardingStage\":4,\"tutorialPage\":4}");
            var loaded = Store().Load();
            Assert.That(loaded.BattleTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(loaded.CaptureTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(loaded.MonsterManagementTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(loaded.LevelUpTutorial, Is.EqualTo(HomeTutorialStatus.NotOffered));
            Assert.That(loaded.ItemTutorialsOffered, Is.False);
        }

        [Test] public void CorruptLessonFieldsAreRejectedWithoutTouchingTheFile()
        {
            string original = "{\"version\":5,\"characterId\":\"wayfarer\",\"starterId\":\"leafkit\",\"characterName\":\"Aelia\",\"characterAge\":21," +
                "\"onboardingStage\":4,\"tutorialPage\":4,\"homeTutorialStatus\":2,\"battleTutorialStatus\":9}";
            File.WriteAllText(ProfileFile, original);
            var store = Store();
            var loaded = store.Load();
            Assert.That(store.LastLoadError, Is.Not.Empty);
            Assert.That(loaded.HasCharacter, Is.False);
            Assert.That(File.ReadAllText(ProfileFile), Is.EqualTo(original), "The original document is preserved for recovery.");
        }
    }
}
