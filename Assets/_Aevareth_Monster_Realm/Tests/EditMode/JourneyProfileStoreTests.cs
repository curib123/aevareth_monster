using System;
using System.IO;
using Aevareth.Core;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    public sealed class JourneyProfileStoreTests
    {
        private string _directory;
        private string _filePath;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-profile-store-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _filePath = Path.Combine(_directory, "profile.json");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string path in Directory.GetFiles(_directory))
                File.Delete(path);
            Directory.Delete(_directory);
        }

        [Test]
        public void MissingProfileStartsAnUnselectedJourney()
        {
            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.Empty);
            Assert.That(loaded.StarterId, Is.Empty);
            Assert.That(loaded.HasCharacter, Is.False);
            Assert.That(loaded.IsComplete, Is.False);
            Assert.That(File.Exists(_filePath), Is.False,
                "Reading a new journey should not create a save before a choice is confirmed.");
        }

        [TestCase("wanderer", "leafkit")]
        [TestCase("wayfarer", "aquafin")]
        [TestCase("wanderer", "flampio")]
        public void ConfirmedChoicesRoundTripToANewStore(string characterId, string starterId)
        {
            new JourneyProfileStore(_filePath).Save(new JourneyProfile(characterId, starterId));

            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.EqualTo(characterId));
            Assert.That(loaded.StarterId, Is.EqualTo(starterId));
            Assert.That(loaded.IsComplete, Is.True);
        }

        [Test]
        public void CharacterOnlySaveResumesAnIncompleteJourney()
        {
            new JourneyProfileStore(_filePath).Save(new JourneyProfile("wayfarer"));

            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(loaded.StarterId, Is.Empty);
            Assert.That(loaded.HasCharacter, Is.True);
            Assert.That(loaded.IsComplete, Is.False);
        }

        [TestCase("{broken json")]
        [TestCase("{\"version\":99,\"characterId\":\"wanderer\",\"starterId\":\"leafkit\"}")]
        [TestCase("{\"characterId\":\"wanderer\",\"starterId\":\"leafkit\"}")]
        [TestCase("{\"version\":1,\"characterId\":\"unknown\",\"starterId\":\"leafkit\"}")]
        [TestCase("{\"version\":1,\"characterId\":\"wanderer\",\"starterId\":\"unknown\"}")]
        [TestCase("{\"version\":1,\"characterId\":\"\",\"starterId\":\"aquafin\"}")]
        public void InvalidSaveStartsNewJourneyAndPreservesSource(string source)
        {
            File.WriteAllText(_filePath, source);

            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.Empty);
            Assert.That(loaded.StarterId, Is.Empty);
            Assert.That(loaded.IsComplete, Is.False);
            Assert.That(File.ReadAllText(_filePath), Is.EqualTo(source),
                "Loading unusable data should preserve the original file for recovery.");
        }

        [Test]
        public void SavingAfterCorruptionPreservesTheOriginalInABackup()
        {
            const string original = "{malformed save with recovery evidence";
            File.WriteAllText(_filePath, original);
            var store = new JourneyProfileStore(_filePath);
            store.Load();

            store.Save(new JourneyProfile("wayfarer", "aquafin"));

            string[] backups = Directory.GetFiles(_directory, "profile.json.backup-*");
            Assert.That(backups, Has.Length.EqualTo(1));
            Assert.That(File.ReadAllText(backups[0]), Is.EqualTo(original));
            Assert.That(new JourneyProfileStore(_filePath).Load().StarterId, Is.EqualTo("aquafin"));
        }

        [Test]
        public void SavingNewChoicesKeepsThePreviousJourneyRecoverable()
        {
            var store = new JourneyProfileStore(_filePath);
            store.Save(new JourneyProfile("wayfarer", "aquafin"));

            store.Save(new JourneyProfile("wanderer", "flampio"));

            var current = new JourneyProfileStore(_filePath).Load();
            Assert.That(current.CharacterId, Is.EqualTo("wanderer"));
            Assert.That(current.StarterId, Is.EqualTo("flampio"));
            string[] backups = Directory.GetFiles(_directory, "profile.json.backup-*");
            Assert.That(backups, Has.Length.EqualTo(1));
            var previous = new JourneyProfileStore(backups[0]).Load();
            Assert.That(previous.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(previous.StarterId, Is.EqualTo("aquafin"));
        }

        [TestCase("unknown", "")]
        [TestCase("wanderer", "unknown")]
        [TestCase("", "aquafin")]
        public void UnsupportedSelectionIdsCannotCreateAProfile(string characterId, string starterId)
        {
            Assert.Throws<ArgumentException>(() => new JourneyProfile(characterId, starterId));
        }

        [Test]
        public void NullIdentifiersCreateAnUnselectedJourney()
        {
            var profile = new JourneyProfile(null, null);

            Assert.That(profile.CharacterId, Is.Empty);
            Assert.That(profile.StarterId, Is.Empty);
            Assert.That(profile.HasCharacter, Is.False);
        }

        [Test]
        public void SavingNullDoesNotOverwriteAnExistingJourney()
        {
            var store = new JourneyProfileStore(_filePath);
            store.Save(new JourneyProfile("wayfarer", "aquafin"));

            Assert.Throws<ArgumentNullException>(() => store.Save(null));

            var loaded = new JourneyProfileStore(_filePath).Load();
            Assert.That(loaded.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(loaded.StarterId, Is.EqualTo("aquafin"));
        }
    }
}
