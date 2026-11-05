using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldEncounterAuthoring
    {
        private static readonly string[] GuideNames = { "Lira, Grove Keeper", "Mira, Tide Keeper", "Kael, Hearth Keeper", "Sora, Bell Keeper",
            "Iona, Circuit Keeper", "Eira, Aurora Keeper", "Avel, Garden Keeper", "Nyra, Vigil Keeper", "Tavi, Fen Apothecary", "Selene, Dream Keeper" };
        private static readonly string[] TrainerNames = { "", "Captain Neris", "Rhea, Cinder Duelist", "Taren, Sky Racer", "Voss, Relay Striker",
            "Bjorn, Snow Ranger", "Ciela, Dawn Duelist", "Corvin, Night Duelist", "Vela, Mire Tracker", "Lyren, Star Duelist" };
        private static readonly string[] ScholarNames = { "", "Oren, Tide Archivist", "Doran, Caldera Surveyor", "Ilyan, Cloud Cartographer",
            "Petra, Relay Historian", "Ulric, Ice Archivist", "Elian, Solar Scribe", "Veyra, Hollow Chronicler", "Moss, Fen Naturalist", "Oris, Dream Astronomer" };
        private static readonly string[] WitnessNames = { "", "Neri, Harbor Neighbor", "Anya, Hearth Neighbor", "Pella, Sky Gardener",
            "Tessa, Tram Neighbor", "Nessa, Fjord Neighbor", "Oriel, Garden Neighbor", "Lumi, Vigil Neighbor", "Fern, Clinic Neighbor", "Aster, Memory Witness" };
        private static readonly string[] SentinelNames = { "", "Selen, Reef Sentinel", "Ignis, Flameward Sentinel", "Aren, Aerie Sentinel",
            "Rook, Stormgate Sentinel", "Kiri, Wintergate Sentinel", "Sol, Ivorygate Sentinel", "Shade, Nightgate Sentinel", "Briar, Fenward Sentinel", "Vega, Starward Sentinel" };
        private static readonly string[] SecondTrainerNames = { "", "Finn, Surf Trainer", "Kova, Forge Trainer", "Nim, Wind Trainer",
            "Jett, Circuit Trainer", "Runa, Glacier Trainer", "Lux, Radiant Trainer", "Sable, Dusk Trainer", "Reed, Spore Trainer", "Nova, Reverie Trainer" };

        public static string CharacterName(MapDefinition map, string role)
        {
            int index = map != null ? Array.IndexOf(WorldIds, map.Id) : -1;
            if (index <= 0) throw new InvalidOperationException("Character authoring preserves Verdant Reach and selects one successor world.");
            switch (role)
            {
                case "guide": return GuideNames[index];
                case "trainer": return TrainerNames[index];
                case "scholar": return ScholarNames[index];
                case "witness": return WitnessNames[index];
                case "sentinel": return SentinelNames[index];
                case "secondary-trainer": return SecondTrainerNames[index];
                default: return null;
            }
        }

        public static string CharacterRole(MapDefinition map, string speaker, string locationId)
        {
            int index = map != null ? Array.IndexOf(WorldIds, map.Id) : -1;
            if (index <= 0 || string.IsNullOrWhiteSpace(speaker) || speaker == "Lira" || speaker == "Lira, Grove Keeper") return null;
            foreach (string role in new[] { "guide", "trainer", "scholar", "witness", "sentinel", "secondary-trainer" })
                if (speaker == CharacterName(map, role)) return role;
            switch (locationId)
            {
                case "keeper": case "lorekeeper": return "guide";
                case "traveler": return "scholar";
                case "villager": return "witness";
                case "sparring": return "trainer";
                case "rival": return "secondary-trainer";
                case "sentinel": return "sentinel";
                case "adv-champion": return "secondary-trainer";
                case "adv-elite": return "sentinel";
                case "guardian": return null;
            }
            string firstName = GuideNames[index].Split(',')[0];
            if (speaker == firstName || speaker.StartsWith(firstName + ",", StringComparison.Ordinal)) return "guide";
            if (speaker == "The Practical Keeper" || speaker == "A Fellow Sigil Seeker" || speaker == "Ari, Wandering Trainer") return "trainer";
            if (speaker == "The Neighbor's Witness" || speaker == "Neri, Local Villager") return "witness";
            if (speaker == "The Shrine Sentinel" || speaker.EndsWith(" Sentinel", StringComparison.Ordinal)) return "sentinel";
            if (speaker == "The Realm Champion" || speaker == "Finn, Trail Trainer") return "secondary-trainer";
            if (speaker == "A Lantern Road Tender" || speaker == "Rowan, Traveling Scholar" || speaker == "A Wayfarer of " + map.DisplayName) return "scholar";
            return null;
        }

        public static bool ConfigureDialogue(MapDefinition map, Sprite guidePortrait, Sprite trainerPortrait, Sprite[] supportPortraits = null)
        {
            var story = map != null ? AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Root + "Data/Adventure/WorldStories/" + map.Id + ".asset") : null;
            var catalog = Resources.Load<StoryDialogueCatalog>(StoryDialogueCatalog.ResourcePath);
            return ConfigureDialogue(map, story, catalog, guidePortrait, trainerPortrait, supportPortraits);
        }

        // Overload keeps the selected-world operation testable without touching persistent project assets.
        public static bool ConfigureDialogue(MapDefinition map, RealmWorldStory story, StoryDialogueCatalog catalog,
            Sprite guidePortrait, Sprite trainerPortrait, Sprite[] supportPortraits = null)
        {
            int index = map != null ? Array.IndexOf(WorldIds, map.Id) : -1;
            if (index <= 0 || map.Element != (MapElement)index || map.Nodes == null || map.Nodes.Any(node => node == null) ||
                story == null || story.WorldId != map.Id || catalog == null || guidePortrait == null || trainerPortrait == null ||
                (supportPortraits != null && (supportPortraits.Length != 4 || supportPortraits.Any(sprite => sprite == null))) ||
                (story.Activities ?? Array.Empty<AdventureActivity>()).Any(activity => activity == null || activity.MapId != map.Id))
                throw new InvalidOperationException("A selected successor map, its own story, portrait pair and optional four support portraits are required.");
            string[] roles = { "guide", "trainer", "scholar", "witness", "sentinel", "secondary-trainer" };
            var portraits = new Dictionary<string, Sprite>(StringComparer.Ordinal)
            { ["guide"] = guidePortrait, ["trainer"] = trainerPortrait };
            if (supportPortraits != null)
                for (int i = 0; i < 4; i++) portraits[roles[i + 2]] = supportPortraits[i];
            foreach (var role in portraits.Keys)
            {
                string name = CharacterName(map, role);
                if ((catalog.Characters ?? Array.Empty<DialogueCharacter>()).Count(character => character != null && character.Name == name) > 1)
                    throw new InvalidOperationException("The dialogue catalog has duplicate character identities: " + name);
            }
            bool mapChanged = false, storyChanged = false, catalogChanged = false;
            foreach (var node in map.Nodes)
            {
                mapChanged |= UpdateRegionalNames(map, ref node.Dialogue);
                foreach (var phase in node.StoryPhases ?? Array.Empty<NodeStoryPhase>())
                    if (phase != null) mapChanged |= UpdateRegionalNames(map, ref phase.Dialogue);
                string role = CharacterRole(map, node.Speaker, node.Id);
                if (role == null) continue;
                string name = CharacterName(map, role);
                if (node.Speaker != name) { node.Speaker = name; mapChanged = true; }
                if (portraits.TryGetValue(role, out var portrait) && node.Portrait != portrait)
                { node.Portrait = portrait; mapChanged = true; }
            }
            foreach (var activity in story.Activities ?? Array.Empty<AdventureActivity>())
            {
                storyChanged |= UpdateRegionalNames(map, ref activity.Prompt);
                foreach (var choice in activity.Choices ?? Array.Empty<AdventureChoice>())
                    if (choice != null)
                    {
                        storyChanged |= UpdateRegionalNames(map, ref choice.Caption);
                        storyChanged |= UpdateRegionalNames(map, ref choice.Response);
                    }
                string role = CharacterRole(map, activity.Speaker, activity.NodeId);
                if (role == null) continue;
                string name = CharacterName(map, role);
                if (activity.Speaker != name) { activity.Speaker = name; storyChanged = true; }
            }
            foreach (var conversation in catalog.Conversations ?? Array.Empty<StoryConversation>())
            {
                if (conversation == null || string.IsNullOrEmpty(conversation.Key)) continue;
                string nodeId = null;
                if (conversation.Key.StartsWith("node/" + map.Id + "/", StringComparison.Ordinal))
                {
                    var parts = conversation.Key.Split('/'); if (parts.Length > 2) nodeId = parts[2];
                }
                else if (conversation.Key.StartsWith("activity/" + map.Id + "-", StringComparison.Ordinal))
                {
                    var parts = conversation.Key.Split('/');
                    var activity = (story.Activities ?? Array.Empty<AdventureActivity>()).SingleOrDefault(item => item.Id == parts[1]);
                    if (activity == null) continue;
                    nodeId = activity.NodeId;
                }
                else continue;
                foreach (var line in conversation.Lines ?? Array.Empty<DialogueLine>())
                {
                    if (line == null) continue;
                    catalogChanged |= UpdateRegionalNames(map, ref line.Text);
                    string role = CharacterRole(map, line.Speaker, nodeId);
                    if (role == null) continue;
                    string name = CharacterName(map, role);
                    if (line.Speaker != name) { line.Speaker = name; catalogChanged = true; }
                    if (portraits.TryGetValue(role, out var portrait) && line.Portrait != portrait)
                    { line.Portrait = portrait; catalogChanged = true; }
                }
            }
            var characters = (catalog.Characters ?? Array.Empty<DialogueCharacter>()).ToList();
            foreach (var entry in portraits)
            {
                string name = CharacterName(map, entry.Key);
                var matches = characters.Where(character => character != null && character.Name == name).ToArray();
                if (matches.Length == 0)
                { characters.Add(new DialogueCharacter { Name = name, Portrait = entry.Value }); catalogChanged = true; }
                else if (matches[0].Portrait != entry.Value) { matches[0].Portrait = entry.Value; catalogChanged = true; }
            }
            if (mapChanged) EditorUtility.SetDirty(map);
            if (storyChanged) EditorUtility.SetDirty(story);
            if (catalogChanged) { catalog.Characters = characters.ToArray(); EditorUtility.SetDirty(catalog); }
            return mapChanged || storyChanged || catalogChanged;
        }

        private static bool UpdateRegionalNames(MapDefinition map, ref string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string[] aliases = { "Ari, Wandering Trainer", "Rowan, Traveling Scholar", "Neri, Local Villager", "Finn, Trail Trainer",
                "The Practical Keeper", "The Neighbor's Witness", "A Fellow Sigil Seeker", "The Shrine Sentinel", "The Realm Champion",
                "A Lantern Road Tender", "A Wayfarer of " + map.DisplayName };
            string[] roles = { "trainer", "scholar", "witness", "secondary-trainer", "trainer", "witness", "trainer", "sentinel",
                "secondary-trainer", "scholar", "scholar" };
            string previous = text;
            for (int i = 0; i < aliases.Length; i++) text = text.Replace(aliases[i], CharacterName(map, roles[i]));
            return text != previous;
        }
    }
}
