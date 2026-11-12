using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Aevareth.UI;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Title, Starter Selection, Atlas, Home and the Verdant Reach field share Character Creation's calm harp sound.</summary>
    public sealed class CalmHarpMusicTests
    {
        // Rendered by tools/audio/compose-calm-harp-music.py; the sessions beside it are the editable source.
        private static readonly Dictionary<string, string> Expected = new Dictionary<string, string>
        {
            {"bgm_title_lanterns_at_dawn", "aa6ace23ff326105b3a07ffbae41e3a943af0aff95ca69c741752b9124423b39"},
            {"bgm_starter_first_bond", "6da80bc1a21ca068dc094cc7cce5dfdddcabcfbb4a8eb2e5ac01c181183a45e9"},
            {"bgm_atlas_ten_seals", "7991f5aae42be9a5ff9c988da4b2184c960b5520166159ebc441f9180a0b83d9"},
            {"bgm_home_lanternrest", "16bdc5945fc6be83f5a7ce3102372ac17e96f6883713033080ad71467b11f8e7"},
            {"bgm_world_verdant_reach", "89cd829521319ec3099060d473453820e2df14367b925053fd151638dd2f4869"},
        };

        [Test] public void TheFiveScreensKeepTheNewHarpRecordingsAndNotTheRetiredOnes()
        {
            using (var catalog = GameMusicCatalog.Load())
            using (var sha = SHA256.Create())
                foreach (var pair in Expected)
                {
                    var cue = catalog.Find(pair.Key);
                    Assert.That(cue, Is.Not.Null, pair.Key);
                    string path = "Assets/_Aevareth_Monster_Realm/Resources/" + cue.resource + ".ogg";
                    string actual = System.BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
                    Assert.That(actual, Is.EqualTo(pair.Value), pair.Key + " must keep the calm harp recording.");
                }
        }

        [Test] public void EachCueSharesCharacterCreationsGentleSixEightLoopAndMatchedLevel()
        {
            using (var catalog = GameMusicCatalog.Load())
            {
                var reference = catalog.Find("bgm_character_oath");
                Assert.That(reference, Is.Not.Null);
                foreach (string id in Expected.Keys)
                {
                    var cue = catalog.Find(id);
                    Assert.That(cue.loop, Is.True, id);
                    Assert.That(cue.beatsPerBar, Is.EqualTo(6), id);
                    Assert.That(cue.beatUnit, Is.EqualTo(8), id);
                    Assert.That(cue.bpm, Is.InRange(90f, 110f), id);
                    Assert.That(cue.durationSeconds, Is.InRange(50f, 80f), id);
                    Assert.That(cue.gain, Is.EqualTo(reference.gain), id + " is mastered to the same level as Character Creation.");
                    Assert.That(cue.transitionSeconds, Is.EqualTo(reference.transitionSeconds), id);
                }
            }
        }
    }
}
