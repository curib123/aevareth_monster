using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;

namespace Aevareth.Editor
{
    /// <summary>Two connected realms and the shared Lanterns Beneath the Tide quest.</summary>
    internal static class LanternQuestContent
    {
        internal const string HeartFailing = "lanterns-heart-failing";
        internal const string SeaBeacon = "lanterns-sea-beacon";
        internal const string EchoPearl = "lanterns-echo-pearl";
        internal const string HiddenRoot = "lanterns-hidden-root-open";
        internal const string RootSpark = "lanterns-root-spark";
        internal const string Restored = "lanterns-beacon-restored";

        internal static void Configure(MapDefinition map)
        {
            bool forest = map.Element == MapElement.Grass;
            var nodes = map.Nodes.ToList();
            MapNodeDefinition keeper = nodes.Single(node => node.Id == "keeper");
            keeper.Title = forest ? "Lira's Fading Lantern" : "Mira's Silent Beacon";
            keeper.StoryPhases = forest ? new[]
            {
                Phase("failing-heart", HeartFailing, "These lanterns used to answer every wave at Tideglass. Now the forest heart is fading, and frightened companions are leaving their homes. The shrine guardian still guards our oldest promise: strength must shelter life. Follow the forest trail, earn its trust, and open the lantern road. Find Mira at the sea beacon. Keep Lanternroot Farm as a refuge for every companion you befriend."),
                Phase("open-the-root", HiddenRoot, "The echo pearl remembers our lost song! It was never a light we could take; it was a promise to carry together. Beneath the Hollow Heart lies a sealed root. I will open the way, but its warden must know that you will protect what it gives. Face the Root Warden, then bring the living root-spark back to Mira.", EchoPearl),
                Phase("lanterns-home", "lanterns-homecoming", "Listen: the lanterns are singing again. From the deepest root to the farthest wave, every light answers another. You did more than win our guardians' trust; you gave frightened creatures somewhere to belong. Go home to Lanternroot Farm. Let a companion rest beneath your lantern, and carry this new dawn into all the journeys still ahead.", Restored)
            } : new[]
            {
                Phase("silent-beacon", SeaBeacon, "Lira sent you? When the last storm broke the old tide stairs, the echo pearl slipped into the wreck beyond the Sunken Ruins. Without its song, our beacon cannot answer the forest. Follow the shore through the wild coves, recover the pearl from the shipwreck, and carry its memory back to Lira. The roots may still remember how to kindle it.", HeartFailing),
                Phase("restore-the-beacon", Restored, "A living root-spark! Set it beside the pearl's song... The waves fall quiet. Then one blue lantern opens, another answers beneath the water, and a thousand forest lights wake across the horizon. Root and tide remember their promise. You have restored our beacon. Tell Lira that the sea is singing, and know that every road home will carry our gratitude.", RootSpark)
            };
            nodes.Add(Node("crossroads", forest ? "Foxglove Crossroads" : "Shellwind Junction", NodeTrigger.None));
            nodes.Add(Node(forest ? "treasure-hollow" : "treasure-cove", forest ? "Foxfire Cache" : "Smuggler's Sea Chest", NodeTrigger.Treasure, coins: 90));
            if (forest)
            {
                nodes.Add(Node("heart-tree", "The Hollow Heart", NodeTrigger.None));
                MapNodeDefinition warden = Node("root-warden", "Warden of the Hidden Root", NodeTrigger.Trainer, "heart-tree", 100);
                warden.RequiredStoryFlag = HiddenRoot;
                warden.HideUntilUnlocked = true;
                warden.TrainerMonster = map.EncounterPool[3];
                warden.Speaker = "The Root Warden";
                warden.Dialogue = "The heart opens only to those who will carry its light beyond the forest. Show me that your bond can endure.";
                warden.IsStory = true;
                nodes.Add(warden);
                MapNodeDefinition root = Node("hidden-root", "Lanternroot Sanctuary", NodeTrigger.Treasure, "root-warden", 120);
                root.RequiredStoryFlag = HiddenRoot;
                root.HideUntilUnlocked = true;
                root.GrantedStoryFlag = RootSpark;
                root.Dialogue = "A living root-spark rises from the ancient roots. Mira can use its light to rekindle the sea beacon.";
                root.IsStory = true;
                nodes.Add(root);
            }
            else
            {
                MapNodeDefinition beacon = Node("beacon", "The Unlit Sea Beacon", NodeTrigger.None, "keeper");
                beacon.RequiredStoryFlag = SeaBeacon;
                nodes.Add(beacon);
                MapNodeDefinition pearl = Node("echo-pearl", "The Pearl Beneath the Tide", NodeTrigger.Treasure, "wild-ruins", 150);
                pearl.RequiredStoryFlag = SeaBeacon;
                pearl.GrantedStoryFlag = EchoPearl;
                pearl.Dialogue = "The echo pearl carries a faint forest song. Return it to Lira at the forest lantern.";
                pearl.IsStory = true;
                nodes.Add(pearl);
                MapNodeDefinition vault = Node("beacon-vault", "The Keeper's Gratitude", NodeTrigger.Treasure, "beacon", 220);
                vault.RequiredStoryFlag = Restored;
                vault.Dialogue = "The restored beacon reveals an old tidekeeper's gift, left for the one who would unite root and wave.";
                nodes.Add(vault);
            }
            MapNodeDefinition passage = Node("world-passage", forest ? "Passage to Tideglass" : "Passage to Verdant", NodeTrigger.Portal, forest ? "guardian" : "keeper");
            passage.TargetWorldId = forest ? "tideglass-coast" : "verdant-reach";
            passage.AllowReplay = true;
            passage.Dialogue = forest ? "Follow the lantern road to Tideglass Coast." : "Return along the lantern road to Verdant Reach.";
            nodes.Add(passage);
            map.Nodes = nodes.ToArray();
            foreach (MapNodeDefinition node in nodes)
            {
                node.EventId = map.Id + "/" + node.Id;
                if (string.IsNullOrEmpty(node.QuestId) && (node.IsStory || node.Id == "keeper"))
                    node.QuestId = "lanterns-beneath-the-tide";
                if (node.Trigger == NodeTrigger.Trainer || (node.Trigger == NodeTrigger.Npc && node.IsStory)) node.AllowReplay = false;
                if (node.Trigger == NodeTrigger.Treasure) node.AllowReplay = false;
            }
            // Unlock requirements and physical connectivity are authored independently. Optional
            // loops reconnect with the main trail; treasure and the root sanctuary reward dead ends.
            var edges = new List<(string, string)>();
            string[] main = { "arrival", "keeper", "path-brook", "wild-meadow", "path-bridge", "wild-canopy", "lorekeeper", "wild-ruins", "path-rise", "sentinel", "shrine", "guardian" };
            for (int i = 1; i < main.Length; i++) edges.Add((main[i - 1], main[i]));
            edges.AddRange(new[] { ("keeper", "traveler"), ("traveler", "crossroads"), ("crossroads", "path-brook"),
                ("crossroads", forest ? "treasure-hollow" : "treasure-cove"), ("wild-meadow", "sparring"),
                ("sparring", "path-bridge"), ("lorekeeper", "villager"), ("villager", "wild-ruins"),
                ("sentinel", "rival"), ("rival", "shrine") });
            if (forest) edges.AddRange(new[] { ("wild-ruins", "heart-tree"), ("heart-tree", "root-warden"),
                ("root-warden", "hidden-root"), ("guardian", "world-passage") });
            else edges.AddRange(new[] { ("keeper", "beacon"), ("beacon", "echo-pearl"), ("echo-pearl", "wild-ruins"),
                ("beacon", "beacon-vault"), ("crossroads", "world-passage") });
            foreach (MapNodeDefinition node in nodes)
                node.NeighborNodeIds = edges.Where(edge => edge.Item1 == node.Id || edge.Item2 == node.Id)
                    .Select(edge => edge.Item1 == node.Id ? edge.Item2 : edge.Item1).ToArray();
        }

        private static NodeStoryPhase Phase(string id, string granted, string dialogue, params string[] required) =>
            new NodeStoryPhase { Id = id, GrantedStoryFlag = granted, Dialogue = dialogue, RequiredStoryFlags = required };

        private static MapNodeDefinition Node(string id, string title, NodeTrigger trigger, string prerequisite = null, int coins = 10) =>
            new MapNodeDefinition { Id = id, Title = title, Trigger = trigger, RewardCoins = coins,
                AllowReplay = false, PrerequisiteNodeIds = prerequisite == null ? Array.Empty<string>() : new[] { prerequisite }, Level = 5 };
    }
}
