using System;
using System.IO;
using System.Threading;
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
            Assert.That(loaded.CharacterName, Is.Empty);
            Assert.That(loaded.CharacterAge, Is.Zero);
            Assert.That(loaded.HasCharacter, Is.False);
            Assert.That(loaded.HasCharacterDetails, Is.False);
            Assert.That(loaded.IsComplete, Is.False);
            Assert.That(File.Exists(_filePath), Is.False,
                "Reading a new journey should not create a save before a choice is confirmed.");
        }

        [Test]
        public void VersionTwoProfileRestoresKnownCharacterChoices()
        {
            File.WriteAllText(_filePath,
                "{\"version\":2,\"characterId\":\"wanderer\",\"starterId\":\"aquafin\",\"characterName\":\"Aelia\",\"characterAge\":21}");

            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.EqualTo("wanderer"));
            Assert.That(loaded.StarterId, Is.EqualTo("aquafin"));
            Assert.That(loaded.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(loaded.CharacterAge, Is.EqualTo(21));
            Assert.That(loaded.IsComplete, Is.True);
        }

        [TestCase("wanderer", "leafkit")]
        [TestCase("wayfarer", "aquafin")]
        [TestCase("wanderer", "flampio")]
        public void ConfirmedChoicesRoundTripToANewStore(string characterId, string starterId)
        {
            new JourneyProfileStore(_filePath).Save(new JourneyProfile(characterId, starterId, "  Aelia  ", 21));

            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.EqualTo(characterId));
            Assert.That(loaded.StarterId, Is.EqualTo(starterId));
            Assert.That(loaded.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(loaded.CharacterAge, Is.EqualTo(21));
            Assert.That(loaded.HasCharacterDetails, Is.True);
            Assert.That(loaded.IsComplete, Is.True);
            Assert.That(File.ReadAllText(_filePath), Does.Contain("\"version\": "+JourneyProfile.CurrentSchemaVersion));
        }

        [Test]
        public void CharacterOnlySaveResumesAnIncompleteJourney()
        {
            new JourneyProfileStore(_filePath).Save(new JourneyProfile("wayfarer"));

            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(loaded.StarterId, Is.Empty);
            Assert.That(loaded.HasCharacter, Is.True);
            Assert.That(loaded.HasCharacterDetails, Is.False);
            Assert.That(loaded.IsComplete, Is.False);
        }

        [TestCase("wanderer", "aquafin")]
        [TestCase("wayfarer", "")]
        public void LegacyChoicesLoadWithoutRewritingOrInventingCharacterDetails(string characterId, string starterId)
        {
            string source = "{\"version\":1,\"characterId\":\"" + characterId +
                "\",\"starterId\":\"" + starterId + "\"}";
            File.WriteAllText(_filePath, source);
            byte[] originalBytes = File.ReadAllBytes(_filePath);

            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.EqualTo(characterId));
            Assert.That(loaded.StarterId, Is.EqualTo(starterId));
            Assert.That(loaded.CharacterName, Is.Empty);
            Assert.That(loaded.CharacterAge, Is.Zero);
            Assert.That(loaded.HasCharacterDetails, Is.False);
            Assert.That(loaded.IsComplete, Is.False,
                "Legacy starter choices do not replace the required character details.");
            Assert.That(File.ReadAllBytes(_filePath), Is.EqualTo(originalBytes));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(1));
        }

        [Test]
        public void SavingCharacterDetailsBeforeChoosingAStarterPreservesThePartialJourney()
        {
            var store = new JourneyProfileStore(_filePath);
            store.Save(new JourneyProfile("wayfarer", characterName: "Aelia", characterAge: 21));

            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(loaded.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(loaded.CharacterAge, Is.EqualTo(21));
            Assert.That(loaded.StarterId, Is.Empty);
            Assert.That(loaded.HasCharacterDetails, Is.True);
            Assert.That(loaded.IsComplete, Is.False);
        }

        [Test]
        public void VersionTwoWithoutDetailsKeepsChoicesButRequiresCharacterDetails()
        {
            File.WriteAllText(_filePath,
                "{\"version\":2,\"characterId\":\"wanderer\",\"starterId\":\"leafkit\"}");

            var loaded = new JourneyProfileStore(_filePath).Load();

            Assert.That(loaded.CharacterId, Is.EqualTo("wanderer"));
            Assert.That(loaded.StarterId, Is.EqualTo("leafkit"));
            Assert.That(loaded.HasCharacterDetails, Is.False);
            Assert.That(loaded.IsComplete, Is.False);
        }

        [TestCase("{broken json")]
        [TestCase("{\"version\":99,\"characterId\":\"wanderer\",\"starterId\":\"leafkit\"}")]
        [TestCase("{\"characterId\":\"wanderer\",\"starterId\":\"leafkit\"}")]
        [TestCase("{\"version\":1,\"characterId\":\"unknown\",\"starterId\":\"leafkit\"}")]
        [TestCase("{\"version\":1,\"characterId\":\"wanderer\",\"starterId\":\"unknown\"}")]
        [TestCase("{\"version\":1,\"characterId\":\"\",\"starterId\":\"aquafin\"}")]
        [TestCase("{\"version\":2,\"characterId\":\"wanderer\",\"starterId\":\"aquafin\",\"characterName\":\"Aelia\",\"characterAge\":0}")]
        [TestCase("{\"version\":2,\"characterId\":\"wanderer\",\"starterId\":\"aquafin\",\"characterName\":\"\",\"characterAge\":21}")]
        [TestCase("{\"version\":2,\"characterId\":\"wanderer\",\"starterId\":\"aquafin\",\"characterName\":\"Ae\\nlia\",\"characterAge\":21}")]
        [TestCase("{\"version\":2,\"characterId\":\"wanderer\",\"starterId\":\"aquafin\",\"characterName\":\"Aelia\",\"characterAge\":121}")]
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

            store.Save(new JourneyProfile("wayfarer", "aquafin", "Aelia", 21));

            string[] backups = Directory.GetFiles(_directory, "profile.json.backup-*");
            Assert.That(backups, Has.Length.EqualTo(1));
            Assert.That(File.ReadAllText(backups[0]), Is.EqualTo(original));
            Assert.That(new JourneyProfileStore(_filePath).Load().StarterId, Is.EqualTo("aquafin"));
        }

        [Test]
        public void SavingNewChoicesKeepsThePreviousJourneyRecoverable()
        {
            var store = new JourneyProfileStore(_filePath);
            store.Save(new JourneyProfile("wayfarer", "aquafin", "Aelia", 21));

            store.Save(new JourneyProfile("wanderer", "flampio", "Bryn", 32));

            var current = new JourneyProfileStore(_filePath).Load();
            Assert.That(current.CharacterId, Is.EqualTo("wanderer"));
            Assert.That(current.StarterId, Is.EqualTo("flampio"));
            Assert.That(current.CharacterName, Is.EqualTo("Bryn"));
            Assert.That(current.CharacterAge, Is.EqualTo(32));
            string[] backups = Directory.GetFiles(_directory, "profile.json.backup-*");
            Assert.That(backups, Has.Length.EqualTo(1));
            var previous = new JourneyProfileStore(backups[0]).Load();
            Assert.That(previous.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(previous.StarterId, Is.EqualTo("aquafin"));
            Assert.That(previous.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(previous.CharacterAge, Is.EqualTo(21));
        }

        [Test, Platform("Win")]
        public void SavingRetriesATemporaryReplacementLockWithoutLosingThePreviousProfile()
        {
            var store = new JourneyProfileStore(_filePath);
            var original = new JourneyProfile("wayfarer", "aquafin", "Aelia", 21);
            var updated = new JourneyProfile("wanderer", "flampio", "Bryn", 32);
            store.Save(original);
            byte[] previous = File.ReadAllBytes(_filePath);

            using (var reader = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var release = new Timer(_ => reader.Dispose(), null, 500, Timeout.Infinite))
                Assert.DoesNotThrow(() => store.Save(updated),
                    "A brief reader that denies replacement must not lose an otherwise valid saved choice.");

            Assert.That(store.Load().CharacterName, Is.EqualTo(updated.CharacterName));
            string[] backups = Directory.GetFiles(_directory, "profile.json.backup-*");
            Assert.That(backups, Has.Length.EqualTo(1), "Replacement retries preserve one original backup.");
            Assert.That(File.ReadAllBytes(backups[0]), Is.EqualTo(previous));
            Assert.That(Directory.GetFiles(_directory, "profile.json.tmp-*"), Is.Empty);
        }

        [Test, Platform("Win")]
        public void PersistentReplacementLockPreservesTheOriginalProfileAndCleansThePendingFile()
        {
            var store = new JourneyProfileStore(_filePath);
            store.Save(new JourneyProfile("wayfarer", "aquafin", "Aelia", 21));
            byte[] previous = File.ReadAllBytes(_filePath);

            using (var reader = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                IOException error = Assert.Throws<IOException>(() => store.Save(new JourneyProfile("wanderer", "flampio", "Bryn", 32)));
                TestContext.WriteLine("PROFILE_REPLACE_LOCK type=" + error.GetType().Name + "; hresult=0x" + error.HResult.ToString("X8") + "; message=" + error.Message);
                Assert.That(File.ReadAllBytes(_filePath), Is.EqualTo(previous), "A rejected replacement cannot truncate or remove the saved journey.");
            }

            string[] backups = Directory.GetFiles(_directory, "profile.json.backup-*");
            Assert.That(backups, Has.Length.EqualTo(1));
            Assert.That(File.ReadAllBytes(backups[0]), Is.EqualTo(previous));
            Assert.That(Directory.GetFiles(_directory, "profile.json.tmp-*"), Is.Empty);
        }

        [TestCase("A", 1)]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWX", 120)]
        [TestCase("  Aelia  ", 21)]
        [TestCase("Aelia Moon", 44)]
        public void ValidDetailsRespectNameAndAgeBoundaries(string characterName, int characterAge)
        {
            var profile = new JourneyProfile("wanderer", "aquafin", characterName, characterAge);

            Assert.That(profile.CharacterName, Is.EqualTo(characterName.Trim()));
            Assert.That(profile.CharacterAge, Is.EqualTo(characterAge));
            Assert.That(profile.HasCharacterDetails, Is.True);
            Assert.That(profile.IsComplete, Is.True);
        }

        [TestCase("", 21)]
        [TestCase(null, 21)]
        [TestCase("   ", 21)]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXY", 21)]
        [TestCase("Ae\nlia", 21)]
        [TestCase("Aelia\t", 21)]
        [TestCase("\rAelia", 21)]
        [TestCase("Ae\0lia", 21)]
        [TestCase("Ae\u0085lia", 21)]
        [TestCase("Aelia", 0)]
        [TestCase("Aelia", -1)]
        [TestCase("Aelia", 121)]
        public void InvalidCharacterDetailsCannotCreateAProfile(string characterName, int characterAge)
        {
            Assert.That(() => new JourneyProfile("wanderer", "aquafin", characterName, characterAge),
                Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void CharacterDetailsRequireAnAdventurer()
        {
            Assert.Throws<ArgumentException>(() => new JourneyProfile(characterName: "Aelia", characterAge: 21));
            Assert.Throws<InvalidOperationException>(() => new JourneyProfile().WithCharacterDetails("Aelia", 21));
        }

        [Test]
        public void AddingDetailsPreservesLegacyBodyAndStarterChoices()
        {
            var legacy = new JourneyProfile("wayfarer", "aquafin");

            var updated = legacy.WithCharacterDetails("  Aelia  ", 21);

            Assert.That(legacy.HasCharacterDetails, Is.False);
            Assert.That(legacy.IsComplete, Is.False);
            Assert.That(updated.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(updated.StarterId, Is.EqualTo("aquafin"));
            Assert.That(updated.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(updated.CharacterAge, Is.EqualTo(21));
            Assert.That(updated.IsComplete, Is.True);
        }

        [TestCase("", 0)]
        [TestCase("  ", 0)]
        [TestCase("Aelia", 121)]
        public void UpdatingDetailsRequiresAValidPair(string characterName, int characterAge)
        {
            var profile = new JourneyProfile("wanderer", "aquafin", "Aelia", 21);

            Assert.That(() => profile.WithCharacterDetails(characterName, characterAge),
                Throws.InstanceOf<ArgumentException>());
            Assert.That(profile.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(profile.CharacterAge, Is.EqualTo(21));
        }

        [Test]
        public void ChangingBodyRetainsDetailsAndClearsTheStarterDraft()
        {
            var profile = new JourneyProfile("wanderer", "aquafin", "Aelia", 21);

            var updated = profile.WithCharacter("wayfarer");

            Assert.That(updated.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(updated.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(updated.CharacterAge, Is.EqualTo(21));
            Assert.That(updated.StarterId, Is.Empty);
            Assert.That(updated.HasCharacterDetails, Is.True);
            Assert.That(updated.IsComplete, Is.False);
            Assert.That(profile.StarterId, Is.EqualTo("aquafin"));
        }

        [Test]
        public void ReconfirmingBodyRetainsDetailsAndStarter()
        {
            var profile = new JourneyProfile("wanderer", "aquafin", "Aelia", 21);

            var updated = profile.WithCharacter("wanderer");

            Assert.That(updated.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(updated.CharacterAge, Is.EqualTo(21));
            Assert.That(updated.StarterId, Is.EqualTo("aquafin"));
            Assert.That(updated.IsComplete, Is.True);
        }

        [Test]
        public void ChoosingStarterRetainsCharacterDetails()
        {
            var profile = new JourneyProfile("wayfarer", characterName: "Aelia", characterAge: 21);

            var updated = profile.WithStarter("flampio");

            Assert.That(updated.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(updated.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(updated.CharacterAge, Is.EqualTo(21));
            Assert.That(updated.StarterId, Is.EqualTo("flampio"));
            Assert.That(updated.IsComplete, Is.True);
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
            Assert.That(profile.CharacterName, Is.Empty);
            Assert.That(profile.CharacterAge, Is.Zero);
            Assert.That(profile.HasCharacter, Is.False);
            Assert.That(profile.HasCharacterDetails, Is.False);
        }

        [Test]
        public void SavingNullDoesNotOverwriteAnExistingJourney()
        {
            var store = new JourneyProfileStore(_filePath);
            store.Save(new JourneyProfile("wayfarer", "aquafin", "Aelia", 21));

            Assert.Throws<ArgumentNullException>(() => store.Save(null));

            var loaded = new JourneyProfileStore(_filePath).Load();
            Assert.That(loaded.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(loaded.StarterId, Is.EqualTo("aquafin"));
            Assert.That(loaded.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(loaded.CharacterAge, Is.EqualTo(21));
        }
    }
}
