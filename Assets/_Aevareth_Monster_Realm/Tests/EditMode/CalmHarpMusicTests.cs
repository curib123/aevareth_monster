using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Aevareth.UI;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Title, Starter Selection, Atlas, Home and every elemental field share Character Creation's calm harp sound.</summary>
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
            {"bgm_world_tideglass_coast", "0881311954e18a9960d34a936cbf997b8d99c1a83057e7c759c99943db8ea0b7"},
            {"bgm_world_emberfall_peaks", "770f857356d0c4c8a59130dbfe4157e2fccb51ecba437c5854c972712256e18d"},
            {"bgm_world_zephyr_heights", "a17f1d265ea62533699e5f98cc8be64faeceff54b28ccbf41801cb92dd48b3e6"},
            {"bgm_world_stormforge_reach", "7bdbb59482469a3402c49d26b97a408f5f29771392ee33aa55509d68a0fd350f"},
            {"bgm_world_frostveil_expanse", "99305daa56c40d1994ed5ef3beb3c502a46eaf08d12d9383ce0667144980866f"},
            {"bgm_world_dawnspire_sanctuary", "9bde6ae1d1a213f33845dc7b754eec05104cc9e0347b0848dd03bd036efe90a1"},
            {"bgm_world_umbral_hollow", "e81bde457f979390df958a626d3450fa9f3132576f8156b3fecd3edbc10cff47"},
            {"bgm_world_venomfen_marsh", "ba8ffce826922480771e8cd6a368b7f82e2fefed6f133453b4966ebe1e96075c"},
            {"bgm_world_astral_reverie", "d9d9443654b3c1300743ab1cd1806c9780e288bc54298db681a54245b8792147"},
        };

        [Test] public void TheFourteenCalmCuesKeepTheirHarpRecordingsAndNotTheRetiredOnes()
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

        [Test] public void EveryElementalFieldHasACalmCueAndTheSavedWorldIdsStillRouteToThem()
        {
            foreach (string map in new[] { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights",
                "stormforge-reach", "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" })
                Assert.That(Expected.ContainsKey(MusicContextResolver.WorldCue(map)), Is.True, map);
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
                    Assert.That(cue.bpm, Is.InRange(70f, 115f), id);
                    Assert.That(cue.durationSeconds, Is.InRange(50f, 100f), id);
                    Assert.That(cue.gain, Is.EqualTo(reference.gain), id + " is mastered to the same level as Character Creation.");
                    Assert.That(cue.transitionSeconds, Is.EqualTo(reference.transitionSeconds), id);
                }
            }
        }
    }
}
