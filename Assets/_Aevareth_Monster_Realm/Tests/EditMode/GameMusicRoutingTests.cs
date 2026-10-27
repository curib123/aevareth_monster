using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class GameMusicRoutingTests
    {
        [TestCase("verdant-reach", "bgm_world_verdant_reach")]
        [TestCase("tideglass-coast", "bgm_world_tideglass_coast")]
        [TestCase("emberfall-peaks", "bgm_world_emberfall_peaks")]
        [TestCase("zephyr-heights", "bgm_world_zephyr_heights")]
        [TestCase("stormforge-reach", "bgm_world_stormforge_reach")]
        [TestCase("frostveil-expanse", "bgm_world_frostveil_expanse")]
        [TestCase("dawnspire-sanctuary", "bgm_world_dawnspire_sanctuary")]
        [TestCase("umbral-hollow", "bgm_world_umbral_hollow")]
        [TestCase("venomfen-marsh", "bgm_world_venomfen_marsh")]
        [TestCase("astral-reverie", "bgm_world_astral_reverie")]
        public void AllTenSavedWorldIdsResolve(string map, string cue)
        { Assert.That(MusicContextResolver.WorldCue(map), Is.EqualTo(cue)); }

        [Test] public void CharacterFirstNeverBorrowsTitleAndTitleRequiresActualView()
        {
            var state = new MusicContextResolver.Snapshot { SceneName = "Character Creation" };
            Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.EqualTo("bgm_character_oath"));
            state.SceneName = "Onboarding";
            Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.Empty);
            state.TitleVisible = true;
            Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.EqualTo("bgm_title_lanterns_at_dawn"));
        }

        [Test] public void AtlasIgnoresInspectedMapAndFieldUsesSavedCurrentMap()
        {
            var state = new MusicContextResolver.Snapshot { SceneName = "World Map", SavedMapId = "astral-reverie" };
            Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.EqualTo("bgm_atlas_ten_seals"));
            state.FieldVisible = true;
            Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.EqualTo("bgm_world_astral_reverie"));
            state.ModalVisible = true;
            var modal = MusicContextResolver.Resolve(state, null);
            Assert.That(modal.CueId, Is.EqualTo("bgm_world_astral_reverie"));
            Assert.That(modal.DuckGain, Is.LessThan(1f));
        }

        [Test] public void ActualIntroClockOverridesWorldAndPausesWithPresentation()
        {
            var state = new MusicContextResolver.Snapshot { SceneName = "World Map", IntroPlaying = true,
                IntroCanAdvance = true, IntroSeconds = 3.25f };
            var playing = MusicContextResolver.Resolve(state, null);
            Assert.That(playing.CueId, Is.EqualTo("score_first_journey_8s"));
            Assert.That(playing.StorySeconds, Is.EqualTo(3.25f));
            Assert.That(playing.Suspended, Is.False);
            state.IntroCanAdvance = false;
            Assert.That(MusicContextResolver.Resolve(state, null).Suspended, Is.True);
            state.IntroPlaying = false;
            Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.EqualTo("bgm_atlas_ten_seals"));
        }

        [Test] public void AuthoredChallengesTakePrecedenceOverOrdinaryBossTrigger()
        {
            var catalog = RealmAdventureCatalog.Load();
            Assert.That(catalog, Is.Not.Null);
            int tower = 0, elite = 0, legendary = 0, superboss = 0;
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                foreach (var challenge in catalog.Challenges)
                {
                    map.Id = challenge.MapId;
                    var node = new MapNodeDefinition { Id = challenge.NodeId, Trigger = NodeTrigger.Boss };
                    string expected = challenge.Superboss ? "bgm_battle_unanswered_star" : challenge.TowerFloor > 0 || challenge.NodeId == "adv-elite"
                        ? "bgm_battle_concord_tower" : challenge.Legendary ? "bgm_battle_legendary" : "bgm_battle_guardian";
                    Assert.That(MusicContextResolver.BattleCue(map, node, catalog), Is.EqualTo(expected), challenge.Id);
                    if (challenge.TowerFloor > 0) tower++;
                    if (challenge.NodeId == "adv-elite") elite++;
                    if (challenge.Legendary) legendary++;
                    if (challenge.Superboss) superboss++;
                }
                Assert.That(tower, Is.EqualTo(20)); Assert.That(elite, Is.EqualTo(10));
                Assert.That(legendary, Is.EqualTo(10)); Assert.That(superboss, Is.EqualTo(1));
                map.Id = "ordinary-test-map";
                foreach (var pair in new Dictionary<NodeTrigger, string> { { NodeTrigger.Wild, "wild" },
                    { NodeTrigger.Trainer, "trainer" }, { NodeTrigger.Boss, "guardian" } })
                    Assert.That(MusicContextResolver.BattleCue(map, new MapNodeDefinition { Id = "regular", Trigger = pair.Key }, catalog),
                        Is.EqualTo("bgm_battle_" + pair.Value));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test] public void ResultFadesOnlyAfterCommitAndOrdinaryHomeDoesNotPlayEpilogue()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var state = new MusicContextResolver.Snapshot { SceneName = "Battle", EncounterMap = map,
                    EncounterNode = new MapNodeDefinition { Trigger = NodeTrigger.Wild } };
                Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.EqualTo("bgm_battle_wild"));
                state.ResultCommitted = true;
                Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.Empty);
                state.SceneName = "Home";
                Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.EqualTo("bgm_home_lanternrest"));
                state.EpiloguePresented = true;
                Assert.That(MusicContextResolver.Resolve(state, null).CueId, Is.EqualTo("bgm_epilogue_concord_homecoming"));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test] public void CatalogHasThirtyOneCuesWithEightSecondScoreAndFourStingers()
        {
            var catalog = GameMusicCatalog.Load();
            Assert.That(catalog.Count, Is.EqualTo(31));
            int loops = 0, stingers = 0;
            foreach (var cue in catalog.Cues)
            {
                if (cue.loop) loops++;
                if (cue.id.StartsWith("stinger_")) stingers++;
                Assert.That(cue.resource, Is.EqualTo("Aevareth/Audio/Music/" + cue.id));
            }
            Assert.That(loops, Is.EqualTo(26)); Assert.That(stingers, Is.EqualTo(4));
            Assert.That(catalog.Find("score_first_journey_8s").durationSeconds, Is.EqualTo(8f));
            Assert.That(catalog.Find("score_first_journey_47s"), Is.Null);
        }

        [Test] public void MissingOrMalformedOptionalCatalogIsSafe()
        {
            Assert.That(GameMusicCatalog.Parse(null).Count, Is.Zero);
            Assert.That(GameMusicCatalog.Parse("invalid json").Count, Is.Zero);
            var invalid = GameMusicCatalog.Parse("{\"cues\":[{\"id\":\"bad\",\"resource\":\"outside-music\"}]}");
            Assert.That(invalid.Find("bad"), Is.Null);
            Assert.That(invalid.LoadAsync("missing"), Is.Null);
        }
    }
}
