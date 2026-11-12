using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The Captured / Equipped list shows the saved party first, in slot order, then every other captured monster.</summary>
    public sealed class MonsterCodexPartyOrderTests
    {
        private static readonly string[] Ids = { "aquafin", "bramblekin", "cindrake", "flampio", "leafkit", "sparkit" };
        private MonsterDefinition[] _catalog;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _catalog = Ids.Select(id =>
            {
                var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
                monster.Id = id; monster.DisplayName = id; monster.EvolutionFront = new Sprite[5];
                return monster;
            }).ToArray();
            _path = Path.Combine(Path.GetTempPath(), "aevareth-party-order-" + Guid.NewGuid().ToString("N") + ".json");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var monster in _catalog) if (monster != null) Object.DestroyImmediate(monster);
            if (File.Exists(_path)) File.Delete(_path);
        }

        private MonsterCodexEntry[] Owned(params string[] captured)
        {
            File.WriteAllText(_path, "{\"version\":14,\"capturedMonsterIds\":[" + string.Join(",", captured.Select(id => "\"" + id + "\"")) + "]}");
            var index = new MonsterCodexIndex(_catalog, new MapDefinition[0], new WorldSession(_path).Progress, "flampio");
            return index.Entries.Where(entry => entry.Owned).ToArray();
        }

        private static string[] Order(System.Collections.Generic.IReadOnlyList<MonsterCodexEntry> entries) => entries.Select(entry => entry.Id).ToArray();

        [Test]
        public void TheFourEquippedMonstersLeadInTheirSlotOrderAndTheRestKeepTheirOrder()
        {
            var owned = Owned("aquafin", "bramblekin", "cindrake", "leafkit", "sparkit");
            Assert.That(Order(owned), Is.EqualTo(new[] { "aquafin", "bramblekin", "cindrake", "flampio", "leafkit", "sparkit" }), "Alphabetical before the change.");
            var ordered = MonsterCodexIndex.PartyFirst(owned, new[] { "sparkit", "flampio", "bramblekin", "leafkit" });
            Assert.That(Order(ordered), Is.EqualTo(new[] { "sparkit", "flampio", "bramblekin", "leafkit", "aquafin", "cindrake" }));
        }

        [Test]
        public void AnIncompletePartyShowsOnlyItsOccupiedSlotsFirst()
        {
            var owned = Owned("aquafin", "bramblekin", "cindrake", "leafkit", "sparkit");
            Assert.That(Order(MonsterCodexIndex.PartyFirst(owned, new[] { "leafkit" })),
                Is.EqualTo(new[] { "leafkit", "aquafin", "bramblekin", "cindrake", "flampio", "sparkit" }));
            Assert.That(Order(MonsterCodexIndex.PartyFirst(owned, new[] { "sparkit", "aquafin" })).Take(2), Is.EqualTo(new[] { "sparkit", "aquafin" }));
            Assert.That(Order(MonsterCodexIndex.PartyFirst(owned, new string[0])), Is.EqualTo(Order(owned)), "No party leaves the order alone.");
            Assert.That(Order(MonsterCodexIndex.PartyFirst(owned, null)), Is.EqualTo(Order(owned)));
        }

        [Test]
        public void NoMonsterAppearsTwiceAndPartyMembersMissingFromTheListAreSkipped()
        {
            var owned = Owned("aquafin", "bramblekin", "leafkit");
            var ordered = MonsterCodexIndex.PartyFirst(owned, new[] { "leafkit", "leafkit", "ghost", "", null, "aquafin", "leafkit" });
            Assert.That(Order(ordered), Is.EqualTo(new[] { "leafkit", "aquafin", "bramblekin", "flampio" }));
            Assert.That(ordered.Select(entry => entry.Id).Distinct().Count(), Is.EqualTo(ordered.Count));
            Assert.That(ordered.Count, Is.EqualTo(owned.Length));
        }

        [Test]
        public void FilteredListsKeepThePartyFirstAmongWhatRemains()
        {
            var owned = Owned("aquafin", "bramblekin", "cindrake", "leafkit", "sparkit");
            var filtered = owned.Where(entry => entry.Id != "sparkit").ToArray();   // e.g. an element or name filter
            Assert.That(Order(MonsterCodexIndex.PartyFirst(filtered, new[] { "sparkit", "leafkit", "bramblekin" })),
                Is.EqualTo(new[] { "leafkit", "bramblekin", "aquafin", "cindrake", "flampio" }));
        }
    }
}
