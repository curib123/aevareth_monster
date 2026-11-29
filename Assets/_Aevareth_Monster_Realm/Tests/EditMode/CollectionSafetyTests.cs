using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CollectionSafetyTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory, _path;
        private readonly DateTime _now = new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc);

        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "AevarethCollectionSafety", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
        }
        [TearDown] public void TearDown()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset);
            _assets.Clear();
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }
        private MonsterDefinition Monster(string id, MonsterKind kind = MonsterKind.Wild)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); _assets.Add(monster);
            monster.Id = monster.DisplayName = id; monster.Kind = kind;
            return monster;
        }
        private CommerceCatalog Commerce()
        { var commerce = CommerceCatalog.CreateDefaults(); _assets.Add(commerce); return commerce; }
        private WorldSession Save(IEnumerable<string> captured, string extra = "")
        {
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"capturedMonsterIds\":[" +
                string.Join(",", captured.Select(id => "\"" + id + "\"")) + "]" + extra + "}");
            return Reopen();
        }
        private WorldSession Reopen() => new WorldSession(_path, () => _now);

        [Test] public void DivineReleaseIsRejectedWhileOrdinaryReleaseStillWorks()
        {
            var starter = Monster("starter"); var divine = Monster("divine", MonsterKind.Divine); var wild = Monster("wild");
            var catalog = new[] { starter, divine, wild };
            var world = Save(new[] { divine.Id, wild.Id });
            string saved = File.ReadAllText(_path);
            Assert.That(world.TryRemoveMonster(divine.Id, starter.Id, catalog), Is.False);
            Assert.That(world.LastError, Does.Contain("Divine"));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(world.TryRemoveMonster(wild.Id, starter.Id, catalog), Is.True, world.LastError);
            Assert.That(Reopen().Progress.CapturedMonsterIds, Is.EqualTo(new[] { divine.Id }));
        }

        [Test] public void LegacyReleasedDivineReturnsOnceWithItsProgressAndNeverGrantsUnacquiredOrRetiredFamilies()
        {
            var starter = Monster("starter"); var divine = Monster("divine", MonsterKind.Divine);
            var seenOnly = Monster("seen-only", MonsterKind.Divine); var retired = Monster("retired", MonsterKind.Divine); retired.IsRetired = true;
            var wild = Monster("released-wild"); var skill = BattleSkills.ForElement(MapElement.Grass)[0];
            var catalog = new[] { starter, divine, seenOnly, retired, wild };
            var world = Save(Array.Empty<string>(), ",\"seenMonsterIds\":[\"seen-only\"],\"monsterExperience\":[" +
                "{\"monsterId\":\"divine\",\"experience\":200},{\"monsterId\":\"retired\",\"experience\":200},{\"monsterId\":\"released-wild\",\"experience\":200}]," +
                "\"monsterHealth\":[{\"monsterId\":\"divine\",\"hp\":11}],\"skillUses\":[{\"monsterId\":\"divine\",\"skillId\":\"" + skill.Id + "\",\"spent\":2}]");
            Assert.That(world.TryUpdateRecovery(starter.Id, catalog), Is.True, world.LastError);
            Assert.That(world.Progress.CapturedMonsterIds, Is.EqualTo(new[] { divine.Id }));
            Assert.That(world.Progress.GetMonsterExperience(divine.Id), Is.EqualTo(200));
            Assert.That(world.Progress.GetMonsterHp(divine), Is.EqualTo(11));
            Assert.That(world.Progress.GetSkillUses(divine.Id, skill), Is.EqualTo(skill.MaxUses - 2));
            var reopened = Reopen();
            Assert.That(reopened.TryUpdateRecovery(starter.Id, catalog), Is.True, reopened.LastError);
            Assert.That(reopened.Progress.CapturedMonsterIds, Is.EqualTo(new[] { divine.Id }));
            string saved = File.ReadAllText(_path);
            Assert.That(reopened.TrySetMonsterSleeping(wild, true), Is.False, "Retained experience alone is not current ownership.");
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }

        [Test] public void FailedLegacyRecallSaveDoesNotPublishOwnershipAndCanBeRetried()
        {
            var starter = Monster("starter"); var divine = Monster("divine", MonsterKind.Divine); var catalog = new[] { starter, divine };
            var world = Save(Array.Empty<string>(), ",\"monsterExperience\":[{\"monsterId\":\"divine\",\"experience\":200}]");
            var before = world.Progress; string saved = File.ReadAllText(_path);
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(world.TryUpdateRecovery(starter.Id, catalog), Is.False);
            Assert.That(world.Progress, Is.SameAs(before)); Assert.That(world.Progress.CapturedMonsterIds, Is.Empty);
            Directory.Delete(_path); File.WriteAllText(_path, saved);
            Assert.That(world.TryUpdateRecovery(starter.Id, catalog), Is.True, world.LastError);
            Assert.That(Reopen().Progress.CapturedMonsterIds, Is.EqualTo(new[] { divine.Id }));
        }

        [Test] public void ExpandedCodexClaimsOnlyNewMilestonesAndKeepsCompletionClaimAcrossRosterChanges()
        {
            var catalog = Enumerable.Range(0, 174).Select(index => Monster("family-" + index)).ToArray();
            var retired = Monster("retired"); retired.IsRetired = true;
            var completeCatalog = catalog.Concat(new[] { catalog[0], retired }).ToArray();
            var milestones = CodexMilestones.ForCatalog(completeCatalog);
            Assert.That(milestones.Select(milestone => milestone.RequiredOwned), Is.EqualTo(new[] { 10, 25, 50, 75, 100, 125, 150, 174 }));
            var world = Save(catalog.Skip(1).Select(monster => monster.Id), ",\"commerceClaims\":[\"codex-owned-10\",\"codex-owned-25\",\"codex-owned-50\"]");
            var commerce = Commerce();
            Assert.That(world.TryClaimCodexRewards(commerce, catalog[0].Id, completeCatalog, "expanded-codex"), Is.True, world.LastError);
            int expectedCoins = GameBalance.Current.CodexRewardCoins.Skip(3).Sum();
            int expectedCrystals = GameBalance.Current.CodexRewardCrystals.Skip(3).Sum();
            Assert.That(world.Progress.Coins, Is.EqualTo(expectedCoins)); Assert.That(world.Progress.Crystals, Is.EqualTo(expectedCrystals));
            foreach (var milestone in milestones) Assert.That(world.Progress.HasCommerceClaim(milestone.ClaimId), Is.True);
            Assert.That(world.Progress.HasStoryFlag("adventure-codex-75"), Is.True);
            var reopened = Reopen();
            Assert.That(reopened.TryClaimCodexRewards(commerce, catalog[0].Id, catalog.Take(173).ToArray(), "repeat-codex"), Is.True);
            Assert.That(reopened.Progress.Coins, Is.EqualTo(expectedCoins)); Assert.That(reopened.Progress.Crystals, Is.EqualTo(expectedCrystals));
        }
    }
}
