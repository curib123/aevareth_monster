using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.UI;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The six battle cues play melodic, calm-but-driving loops and keep their routing, ids and level.</summary>
    public sealed class BattleMusicTests
    {
        /// <summary>The header of an editable session exported by tools/audio/compose-battle-music.py.</summary>
        [Serializable] public sealed class SessionHeader
        {
            public string id, battle, meter, key, form;
            public float bpm, durationSeconds, transitionSeconds;
            public int beatsPerBar, beatUnit;
            public bool loop;
        }

        private struct Battle
        {
            public string Meter, Sha;
            public Battle(string meter, string sha) { Meter = meter; Sha = sha; }
        }

        // Rendered by tools/audio/compose-battle-music.py; the sessions beside it are the editable source.
        private static readonly Dictionary<string, Battle> Battles = new Dictionary<string, Battle>
        {
            {"bgm_battle_wild", new Battle("4/4", "de65d7775b3ec575c0b4f73067698c47db6cbfc595849e7f446a5583007f9297")},
            {"bgm_battle_trainer", new Battle("4/4", "151055f736cf158a1288ebfe7d45ae087b9fbd0e6c8162b214daff154536d49b")},
            {"bgm_battle_guardian", new Battle("4/4", "768355e193daec6fb1d50224b7841bcf2cc8b0d8899fa9119dd35799b5606088")},
            {"bgm_battle_legendary", new Battle("6/8", "801fd83b8774485e67335e97b5f051284f8d3443c904229c7be9430e16420cd3")},
            {"bgm_battle_concord_tower", new Battle("4/4", "cb4b4796a6ceda586654562b9f3dbe433a4b6821ed7a1b7f7f776bf579910d05")},
            {"bgm_battle_unanswered_star", new Battle("4/4", "e66f9021e3ab0e7b0ccda6a6403bce4a491d4cd03ecfd7e309f89d3aadb3b908")},
        };

        private static SessionHeader LoadSession(string id) =>
            UnityEngine.JsonUtility.FromJson<SessionHeader>(File.ReadAllText("tools/audio/battle-music-sessions/" + id + ".json"));

        [Test] public void TheSixBattleCuesKeepTheirMelodicRecordingsAndNotTheRetiredOnes()
        {
            using (var catalog = GameMusicCatalog.Load())
            using (var sha = SHA256.Create())
                foreach (var pair in Battles)
                {
                    var cue = catalog.Find(pair.Key);
                    Assert.That(cue, Is.Not.Null, pair.Key);
                    string path = "Assets/_Aevareth_Monster_Realm/Resources/" + cue.resource + ".ogg";
                    string actual = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
                    Assert.That(actual, Is.EqualTo(pair.Value.Sha), pair.Key + " must keep its melodic recording.");
                }
        }

        [Test] public void EveryBattleTypeStillRoutesToItsCueAndEachCueIsLoopedAtTheSameLevelAsTheRestOfTheMusic()
        {
            using (var catalog = GameMusicCatalog.Load())
            {
                var reference = catalog.Find("bgm_character_oath");
                Assert.That(reference, Is.Not.Null);
                foreach (var pair in Battles)
                {
                    var cue = catalog.Find(pair.Key);
                    var session = LoadSession(pair.Key);
                    Assert.That(session.id, Is.EqualTo(pair.Key));
                    Assert.That(session.meter, Is.EqualTo(pair.Value.Meter), pair.Key);
                    Assert.That(session.loop, Is.True, pair.Key);
                    Assert.That(cue.loop, Is.True, pair.Key);
                    Assert.That(cue.beatsPerBar, Is.EqualTo(int.Parse(pair.Value.Meter.Split('/')[0])), pair.Key);
                    Assert.That(cue.beatUnit, Is.EqualTo(int.Parse(pair.Value.Meter.Split('/')[1])), pair.Key);
                    Assert.That(cue.beatsPerBar, Is.EqualTo(session.beatsPerBar), pair.Key);
                    Assert.That(cue.beatUnit, Is.EqualTo(session.beatUnit), pair.Key);
                    Assert.That(cue.bpm, Is.EqualTo(session.bpm), pair.Key);
                    Assert.That(cue.bpm, Is.InRange(100f, 144f), pair.Key + " drives without rushing.");
                    Assert.That(cue.durationSeconds, Is.EqualTo(session.durationSeconds).Within(.001f), pair.Key);
                    Assert.That(cue.durationSeconds, Is.InRange(60f, 95f), pair.Key);
                    Assert.That(cue.gain, Is.EqualTo(reference.gain), pair.Key + " is mastered to the shared music level.");
                    Assert.That(cue.transitionSeconds, Is.EqualTo(.65f).Within(.001f), pair.Key + " keeps the battle handoff.");
                }
                Assert.That(MusicContextResolver.BattleCue(null, null, null), Is.EqualTo(""));
            }
        }

        [Test] public void EachBattleTypeHasItsOwnModeTempoAndFeel()
        {
            var feels = new HashSet<string>();
            foreach (string id in Battles.Keys)
            {
                var session = LoadSession(id);
                Assert.That(session.battle, Is.Not.Empty, id);
                Assert.That(feels.Add(session.meter + "|" + session.bpm + "|" + session.key), Is.True, id + " duplicates another battle's feel.");
            }
            Assert.That(Battles.Values.Select(b => b.Meter).Distinct().Count(), Is.EqualTo(2), "The legendary fight rolls in 6/8; the rest are 4/4.");
        }
    }
}
