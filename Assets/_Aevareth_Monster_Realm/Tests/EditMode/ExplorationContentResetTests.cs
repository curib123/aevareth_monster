using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.Editor;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The retired exploration reset must preserve the published platformer campaign.</summary>
    public sealed class ExplorationContentResetTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void LegacyStoryToggleKeepsThePublishedCampaignAndItsWorldGates()
        {
            var world = new WorldSession { ExplorationContent = false };
            var maps = RealmAdventureCatalog.Load().Worlds;
            Assert.That(maps, Has.Length.EqualTo(GameBalance.CampaignChapterCount + 1));
            Assert.That(maps.Where(world.IsWorldUnlocked), Is.EqualTo(new[] { maps[0] }));
            world.SelectMap(maps[0]);
            var destination = ExplorationGuidance.Destination(world, maps[0]);
            Assert.That(destination, Is.Not.Null);
            Assert.That(destination.StandaloneGameplay, Is.True);
            Assert.That(world.HasNodeEvent(maps[0], destination), Is.True);
        }


        [Test]
        public void ANewJourneyGoesStraightIntoTheFirstWorld()
        {
            var profile = new JourneyProfile("wanderer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Introduction);
            Assert.That(profile.SkipFirstJourney().OnboardingStage, Is.EqualTo(JourneyOnboardingStage.Complete));
            Assert.That(profile.SkipFirstJourney().ShouldOfferHomeTutorial, Is.True, "The Home tutorial is still owed.");
            Assert.Throws<InvalidOperationException>(() => new JourneyProfile("wanderer").SkipFirstJourney());
        }

        [Test]
        public void ResetRefusesToErasePublishedCoursesOrTheirAtlasBindings()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            var paths = new[] { "Scenes/World Map/World Map.unity", "Scenes/Platformer/Verdant Reach.unity",
                "Scenes/Platformer/Aevareth Origin Realm.unity", "Prefabs/VerdantCourse.prefab" };
            var before = paths.ToDictionary(path => path, path => File.ReadAllBytes(Root + path));
            const string dryRun = "AEVARETH_RESET_DRY_RUN";
            string previous = Environment.GetEnvironmentVariable(dryRun);
            Environment.SetEnvironmentVariable(dryRun, null);
            try
            {
                var rejected = Assert.Throws<InvalidOperationException>(ExplorationContentReset.Apply);
                Assert.That(rejected.Message, Does.Contain("unpublished foundation"));
                foreach (var pair in before) Assert.That(File.ReadAllBytes(Root + pair.Key), Is.EqualTo(pair.Value), pair.Key);
            }
            finally { Environment.SetEnvironmentVariable(dryRun, previous); }
        }
    }
}
