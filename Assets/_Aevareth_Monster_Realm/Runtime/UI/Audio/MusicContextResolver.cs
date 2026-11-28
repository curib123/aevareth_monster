using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.UI
{
    /// <summary>Read-only presentation observation; never opens a session or calls a save/gameplay command.</summary>
    public sealed class MusicContextResolver
    {
        public const string FirstJourney = "score_first_journey_8s";
        public readonly struct Transition
        {
            public readonly float FadeOutSeconds, FadeInSeconds;
            public Transition(float fadeOutSeconds, float fadeInSeconds)
            { FadeOutSeconds = fadeOutSeconds; FadeInSeconds = fadeInSeconds; }
        }

        /// <summary>Brief context-sensitive handoffs, never simultaneous unrelated melodies or bar waits.</summary>
        public static Transition TransitionFor(string cueId, GameMusicCatalog.Cue metadata = null)
        {
            if (string.IsNullOrEmpty(cueId)) return new Transition(.45f, 0f);
            if (cueId == FirstJourney) return new Transition(.12f, .18f);
            float outgoing = .3f, incoming = .5f;
            if (cueId.StartsWith("bgm_battle_", StringComparison.Ordinal)) { outgoing = .22f; incoming = .42f; }
            else if (cueId == "bgm_epilogue_concord_homecoming") { outgoing = .5f; incoming = .75f; }
            else if (cueId == "bgm_home_lanternrest" || cueId.StartsWith("bgm_world_", StringComparison.Ordinal))
            { outgoing = .4f; incoming = .7f; }
            float total = outgoing + incoming;
            float authored = metadata != null ? metadata.transitionSeconds : 0f;
            if (float.IsNaN(authored) || float.IsInfinity(authored)) authored = 0f;
            if (authored <= 0f && metadata != null && metadata.bpm > 0f && !float.IsInfinity(metadata.bpm))
            {
                int unit = metadata.beatUnit == 2 || metadata.beatUnit == 8 || metadata.beatUnit == 16 ? metadata.beatUnit : 4;
                authored = Mathf.Clamp(90f / metadata.bpm * (4f / unit), .6f, 1.2f);
            }
            if (authored > 0f)
            {
                float ratio = Mathf.Clamp(authored, .3f, 2f) / total;
                outgoing *= ratio; incoming *= ratio;
            }
            return new Transition(outgoing, incoming);
        }
        public readonly struct Context
        {
            public readonly string CueId;
            public readonly float DuckGain;
            public readonly bool Suspended;
            public readonly float StorySeconds;
            public Context(string cueId, float duckGain = 1f, bool suspended = false, float storySeconds = -1f)
            { CueId = cueId ?? string.Empty; DuckGain = duckGain; Suspended = suspended; StorySeconds = storySeconds; }
        }
        public struct Snapshot
        {
            public string SceneName, SavedMapId, IntroCue;
            public bool TitleVisible, FieldVisible, ModalVisible, TutorialVisible, Loading;
            public bool IntroPlaying, IntroCanAdvance, ResultCommitted, EpiloguePresented;
            public float IntroSeconds;
            public MapDefinition EncounterMap;
            public MapNodeDefinition EncounterNode;
        }
        private Scene _scene;
        private WorldMapScreen _map;
        private HomeScreen _home;
        private BattleScreen _battle;
        private OnboardingScreen _title;
        private RealmAdventureHost _homeAdventure;
        private readonly RealmAdventureCatalog _adventure;
        public MusicContextResolver() { _adventure = RealmAdventureCatalog.Load(); }

        public void ObserveScene(Scene scene)
        {
            _scene = scene; _map = null; _home = null; _battle = null; _title = null; _homeAdventure = null;
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (_map == null) _map = root.GetComponentInChildren<WorldMapScreen>(true);
                if (_home == null) _home = root.GetComponentInChildren<HomeScreen>(true);
                if (_battle == null) _battle = root.GetComponentInChildren<BattleScreen>(true);
                if (_title == null) _title = root.GetComponentInChildren<OnboardingScreen>(true);
            }
            if (_home != null) _homeAdventure = _home.GetComponent<RealmAdventureHost>();
        }

        public Snapshot Capture()
        {
            var intro = JourneyIntroductionView.MusicPresentation;
            var encounter = _battle != null ? _battle.MusicEncounter : null;
            return new Snapshot
            {
                SceneName = _scene.name,
                TitleVisible = _title != null && _title.isActiveAndEnabled,
                FieldVisible = _map != null && _map.IsPlatformerOpen && !_map.IsWorldSelectionOpen,
                SavedMapId = _map != null ? _map.MusicSession?.Progress?.CurrentMapId : null,
                ModalVisible = (_map != null && _map.IsModalOpen) || (_home != null && _home.IsCollectionOpen),
                TutorialVisible = _map != null && _map.MusicTutorialVisible,
                Loading = GildedLoadingScreen.IsVisible || (_map != null && _map.IsLoading),
                IntroPlaying = intro != null && intro.isActiveAndEnabled && intro.IsPlaying,
                IntroCanAdvance = intro != null && intro.CanAdvancePresentation,
                IntroSeconds = intro != null ? intro.PlaybackSeconds : 0f,
                IntroCue = intro?.MusicCue,
                EncounterMap = encounter?.Map, EncounterNode = encounter?.Node,
                ResultCommitted = _battle != null && _battle.MusicResultCommitted,
                EpiloguePresented = _homeAdventure != null && _homeAdventure.MusicEpiloguePresented
            };
        }

        public Context Resolve(Snapshot state) => Resolve(state, _adventure);

        public static Context Resolve(Snapshot state, RealmAdventureCatalog adventure)
        {
            if (state.IntroPlaying)
                return new Context(string.IsNullOrEmpty(state.IntroCue) ? FirstJourney : state.IntroCue,
                    1f, !state.IntroCanAdvance || state.Loading, state.IntroSeconds);
            string cue;
            switch (state.SceneName)
            {
                case "Character Creation": cue = "bgm_character_oath"; break;
                case "Starter Selection": cue = "bgm_starter_first_bond"; break;
                case "Onboarding": cue = state.TitleVisible ? "bgm_title_lanterns_at_dawn" : ""; break;
                case "Home": cue = state.EpiloguePresented ? "bgm_epilogue_concord_homecoming" : "bgm_home_lanternrest"; break;
                case "World Map": cue = state.FieldVisible ? WorldCue(state.SavedMapId) : "bgm_atlas_ten_seals"; break;
                case "Battle": cue = state.ResultCommitted ? "" : BattleCue(state.EncounterMap, state.EncounterNode, adventure); break;
                default: cue = ""; break;
            }
            // Battle music sits under the skill, hit and capture sounds so they stay clear.
            float bed = state.SceneName == "Battle" ? BattleMusicLevel : 1f;
            return new Context(cue, state.Loading ? .35f : state.ModalVisible || state.TutorialVisible ? Mathf.Min(bed, .48f) : bed);
        }

        /// <summary>Music level during battle, before the player's music volume (about -6.4 dB).</summary>
        public const float BattleMusicLevel = .48f;

        public static string WorldCue(string mapId)
        {
            switch (mapId)
            {
                case "verdant-reach": return "bgm_world_verdant_reach";
                case "tideglass-coast": return "bgm_world_tideglass_coast";
                case "emberfall-peaks": return "bgm_world_emberfall_peaks";
                case "zephyr-heights": return "bgm_world_zephyr_heights";
                case "stormforge-reach": return "bgm_world_stormforge_reach";
                case "frostveil-expanse": return "bgm_world_frostveil_expanse";
                case "dawnspire-sanctuary": return "bgm_world_dawnspire_sanctuary";
                case "umbral-hollow": return "bgm_world_umbral_hollow";
                case "venomfen-marsh": return "bgm_world_venomfen_marsh";
                case "astral-reverie": return "bgm_world_astral_reverie";
                // shortcut: reuse calm recordings until these worlds have reviewed original loops.
                case "terra-crown-badlands": return "bgm_world_emberfall_peaks";
                case "dragonspire-aerie": return "bgm_world_stormforge_reach";
                case "mythveil-gardens": return "bgm_world_dawnspire_sanctuary";
                case "steelcrest-citadel": return "bgm_world_stormforge_reach";
                case "sapphire-spires": return "bgm_world_frostveil_expanse";
                case "cedarheart-grove": return "bgm_world_verdant_reach";
                case "clearpane-terraces": return "bgm_world_tideglass_coast";
                case "neonvault-sanctum": return "bgm_world_astral_reverie";
                case "twinfold-confluence": return "bgm_world_zephyr_heights";
                case "emberfrost-rift": return "bgm_world_emberfall_peaks";
                case "stormroot-wilds": return "bgm_world_venomfen_marsh";
                case "prismtide-lagoon": return "bgm_world_tideglass_coast";
                case "psionic-crystal-nexus": return "bgm_world_astral_reverie";
                case "eclipse-eternum": return "bgm_world_umbral_hollow";
                case "aevareth-origin-realm": return "bgm_world_zephyr_heights";
                default: return "bgm_atlas_ten_seals";
            }
        }

        public static string BattleCue(MapDefinition map, MapNodeDefinition node, RealmAdventureCatalog adventure)
        {
            if (map == null || node == null) return "";
            // Challenge classification uses the authored map+node identity, never title/substrings.
            RealmChallenge matched = null;
            foreach (var challenge in adventure?.Challenges ?? Array.Empty<RealmChallenge>())
                if (challenge != null && challenge.MapId == map.Id && challenge.NodeId == node.Id)
                { matched = challenge; break; }
            if (matched != null && matched.Superboss) return "bgm_battle_unanswered_star";
            if (matched != null && (matched.TowerFloor > 0 || IsAuthoredElite(matched.Id))) return "bgm_battle_concord_tower";
            if (node.RequiresCapture || (matched != null && matched.RequiresCapture)) return "bgm_battle_legendary";
            if (node.Trigger == NodeTrigger.Boss) return "bgm_battle_guardian";
            if (node.Trigger == NodeTrigger.Trainer) return "bgm_battle_trainer";
            return node.Trigger == NodeTrigger.Wild ? "bgm_battle_wild" : "";
        }

        private static bool IsAuthoredElite(string id)
        {
            switch (id)
            {
                case "verdant-reach-elite": case "tideglass-coast-elite": case "emberfall-peaks-elite":
                case "zephyr-heights-elite": case "stormforge-reach-elite": case "frostveil-expanse-elite":
                case "dawnspire-sanctuary-elite": case "umbral-hollow-elite": case "venomfen-marsh-elite":
                case "astral-reverie-elite": return true;
                default: return false;
            }
        }
    }
}
