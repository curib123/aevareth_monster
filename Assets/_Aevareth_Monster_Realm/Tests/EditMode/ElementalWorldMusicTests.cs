using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.UI;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The nine elemental fields after Verdant Reach each play their own calm loop, in the mode and meter of their brief.</summary>
    public sealed class ElementalWorldMusicTests
    {
        /// <summary>The header of an editable session exported by tools/audio/compose-elemental-world-music.py.</summary>
        [Serializable] public sealed class SessionHeader
        {
            public string id, world, element, meter, key, form;
            public float bpm, durationSeconds;
            public int beatsPerBar, beatUnit;
            public bool loop;
        }

        private struct World
        {
            public string Map, Element, Meter, Sha;
            public World(string map, string element, string meter, string sha) { Map = map; Element = element; Meter = meter; Sha = sha; }
        }

        // Rendered by tools/audio/compose-elemental-world-music.py; the sessions beside it are the editable source.
        private static readonly Dictionary<string, World> Worlds = new Dictionary<string, World>
        {
            {"bgm_world_tideglass_coast", new World("tideglass-coast", "Water", "6/8", "86d68e6d014599468e83e88b042ee9bb58cc2f671b555a3cc333849ff1cebef8")},
            {"bgm_world_emberfall_peaks", new World("emberfall-peaks", "Fire", "3/4", "387d48eb8c0d9749ef096a7e6923fae5ed119cf2c112ca37cac52dbf5ddc1e99")},
            {"bgm_world_zephyr_heights", new World("zephyr-heights", "Air", "3/4", "3981a375871bf01d36aa4363348935cbf6588fc683ebf840a2969f3b41489a4b")},
            {"bgm_world_stormforge_reach", new World("stormforge-reach", "Electric", "5/4", "14acc83a9c95f7d7aff1b06ef4f8e5fee8f232ba91dca46958beb752cb1975b4")},
            {"bgm_world_frostveil_expanse", new World("frostveil-expanse", "Ice", "4/4", "643b7e9905608acdbf88a02378464815ffe81ed07d2d311e8a19048e98eafec2")},
            {"bgm_world_dawnspire_sanctuary", new World("dawnspire-sanctuary", "Light", "4/4", "df22ddfc93c0e55de1286f67b7d7a845240270d3973b25f6b0b271297c7bd371")},
            {"bgm_world_umbral_hollow", new World("umbral-hollow", "Dark", "3/2", "28a18ed14eb11359f94c837c14470d3205e56bc762e28fdab4d1817a6e1f88eb")},
            {"bgm_world_venomfen_marsh", new World("venomfen-marsh", "Poison", "7/8", "cb977bca254d4048de724c4c8c835fb1507dad65420749df22c2c1faf8cd0be6")},
            {"bgm_world_astral_reverie", new World("astral-reverie", "Psychic", "4/4", "07d102fc6a1f3349a1f046995b2b155e40839252e237536061eef5e7392f853d")},
        };

        private static SessionHeader LoadSession(string id) =>
            UnityEngine.JsonUtility.FromJson<SessionHeader>(File.ReadAllText("tools/audio/elemental-world-sessions/" + id + ".json"));

        [Test] public void TheNineElementalFieldsKeepTheirOwnRecordingsAndNotTheRetiredOnes()
        {
            using (var catalog = GameMusicCatalog.Load())
            using (var sha = SHA256.Create())
                foreach (var pair in Worlds)
                {
                    var cue = catalog.Find(pair.Key);
                    Assert.That(cue, Is.Not.Null, pair.Key);
                    string path = "Assets/_Aevareth_Monster_Realm/Resources/" + cue.resource + ".ogg";
                    string actual = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
                    Assert.That(actual, Is.EqualTo(pair.Value.Sha), pair.Key + " must keep its elemental recording.");
                }
        }

        [Test] public void EachSavedWorldRoutesToItsOwnElementalCue()
        {
            foreach (var pair in Worlds)
                Assert.That(MusicContextResolver.WorldCue(pair.Value.Map), Is.EqualTo(pair.Key), pair.Value.Map);
        }

        [TestCase("psionic-crystal-nexus", "bgm_world_astral_reverie")]
        [TestCase("eclipse-eternum", "bgm_world_umbral_hollow")]
        [TestCase("aevareth-origin-realm", "bgm_world_zephyr_heights")]
        public void ConvergenceFieldsUseExistingCalmLoops(string mapId, string expectedCue)
        {
            var context = MusicContextResolver.Resolve(new MusicContextResolver.Snapshot
                { SceneName = "World Map", FieldVisible = true, SavedMapId = mapId }, null);
            Assert.That(context.CueId, Is.EqualTo(expectedCue));
            using (var catalog = GameMusicCatalog.Load())
            {
                var cue = catalog.Find(context.CueId);
                Assert.That(cue, Is.Not.Null);
                Assert.That(cue.loop, Is.True);
            }
        }

        [Test] public void EachFieldIsACalmLoopMasteredToCharacterCreationsLevelWithItsBriefsMeter()
        {
            using (var catalog = GameMusicCatalog.Load())
            {
                var reference = catalog.Find("bgm_character_oath");
                Assert.That(reference, Is.Not.Null);
                foreach (var pair in Worlds)
                {
                    var cue = catalog.Find(pair.Key);
                    var session = LoadSession(pair.Key);
                    Assert.That(session.id, Is.EqualTo(pair.Key));
                    Assert.That(session.world, Is.EqualTo(pair.Value.Map), pair.Key);
                    Assert.That(session.element, Is.EqualTo(pair.Value.Element), pair.Key);
                    Assert.That(session.meter, Is.EqualTo(pair.Value.Meter), pair.Key);
                    Assert.That(session.loop, Is.True, pair.Key);
                    Assert.That(cue.loop, Is.True, pair.Key);
                    Assert.That(cue.beatsPerBar, Is.EqualTo(int.Parse(pair.Value.Meter.Split('/')[0])), pair.Key);
                    Assert.That(cue.beatUnit, Is.EqualTo(int.Parse(pair.Value.Meter.Split('/')[1])), pair.Key);
                    Assert.That(cue.beatsPerBar, Is.EqualTo(session.beatsPerBar), pair.Key);
                    Assert.That(cue.beatUnit, Is.EqualTo(session.beatUnit), pair.Key);
                    Assert.That(cue.bpm, Is.EqualTo(session.bpm), pair.Key);
                    Assert.That(cue.bpm, Is.InRange(58f, 90f), pair.Key + " stays unhurried.");
                    Assert.That(cue.durationSeconds, Is.EqualTo(session.durationSeconds).Within(.001f), pair.Key);
                    Assert.That(cue.durationSeconds, Is.InRange(80f, 125f), pair.Key + " is long enough to avoid quick repetition.");
                    Assert.That(cue.gain, Is.EqualTo(reference.gain), pair.Key + " is mastered to the same level as Character Creation.");
                    Assert.That(cue.transitionSeconds, Is.EqualTo(reference.transitionSeconds), pair.Key);
                }
            }
        }

        [Test] public void NoTwoWorldsShareTheSameMeterTempoAndKeyAndEveryElementAppearsOnce()
        {
            var feels = new HashSet<string>();
            var elements = new HashSet<string>();
            foreach (string id in Worlds.Keys)
            {
                var session = LoadSession(id);
                Assert.That(feels.Add(session.meter + "|" + session.bpm + "|" + session.key), Is.True, id + " duplicates another world's feel.");
                Assert.That(elements.Add(session.element), Is.True, id);
            }
            Assert.That(elements.Count, Is.EqualTo(9));
            Assert.That(Worlds.Values.Select(w => w.Meter).Distinct().Count(), Is.GreaterThanOrEqualTo(6), "The worlds use six different meters.");
        }
    }
}
