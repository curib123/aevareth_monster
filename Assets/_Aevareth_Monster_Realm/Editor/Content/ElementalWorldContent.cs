using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit content authoring for the eight sigil realms and the preserved production catalog.</summary>
    public static class ElementalWorldContent
    {
        private const string Root = AdventureUiBuilder.Root;
        public static readonly string[] WorldIds = { "verdant-reach", "tideglass-coast", "emberfall-peaks",
            "zephyr-heights", "stormforge-reach", "frostveil-expanse", "dawnspire-sanctuary",
            "umbral-hollow", "venomfen-marsh", "astral-reverie" };

        private static readonly string[] ManifestElements = { "land", "water", "fire", "air", "electric",
            "ice", "light", "dark", "poison", "psychic" };
        private static readonly string[][] PreservedSpeciesOrder =
        {
            new[] { "leafkit", "barkskip", "bramblekin", "mosshellet", "tuskroot" },
            new[] { "aquafin", "mantarill", "rillkit", "ringcoil", "tideclaw" },
            new[] { "flampio", "broncalf", "emberlyn", "glovik", "pyrekit" }
        };
        private static readonly string[] MainTrail = { "arrival", "keeper", "path-brook", "wild-meadow",
            "path-bridge", "wild-canopy", "lorekeeper", "wild-ruins", "path-rise", "sentinel", "shrine", "guardian" };
        private static readonly float[] MainRoadProgress = { 0f, .07f, .15f, .25f, .32f, .42f, .51f, .62f, .70f, .80f, .90f, 1f };

        [Serializable] public sealed class ProductionManifest { public ProductionMonster[] monsters; }
        [Serializable] public sealed class ProductionMonster
        {
            public string id;
            public string name;
            public string element;
            public string worldId;
            public string guardianWorldId;
            // Older manifest entries omit type and remain Common.
            public string type;
            public int finalStage;
            public bool ready;
        }

        public static ProductionMonster[] ReadProductionMonsters()
        {
            string path = Root + "/Art/Monsters/manifest.json";
            ProductionManifest manifest = JsonUtility.FromJson<ProductionManifest>(File.ReadAllText(path));
            ProductionMonster[] monsters = manifest?.monsters;
            ValidateProductionMonsters(monsters);
            return monsters;
        }

        public static MonsterType ProductionType(ProductionMonster monster)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            string type = (monster.type ?? string.Empty).Trim().Replace("/", string.Empty).Replace("-", string.Empty).Replace("_", string.Empty).Replace(" ", string.Empty);
            if (type.Length == 0 || string.Equals(type, "common", StringComparison.OrdinalIgnoreCase)) return MonsterType.Common;
            if (string.Equals(type, "rare", StringComparison.OrdinalIgnoreCase)) return MonsterType.Rare;
            if (string.Equals(type, "legendary", StringComparison.OrdinalIgnoreCase)) return MonsterType.Legendary;
            if (string.Equals(type, "ancient", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(type, "guardian", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(type, "ancientguardian", StringComparison.OrdinalIgnoreCase)) return MonsterType.AncientGuardian;
            throw new InvalidOperationException("Unknown monster classification in production manifest: " + monster.type);
        }

        public static void ValidateProductionMonsters(ProductionMonster[] monsters)
        {
            if (monsters == null || monsters.Any(item => item == null || !item.ready ||
                string.IsNullOrWhiteSpace(item.id) || item.finalStage < 1 || item.finalStage > MonsterGrowth.MaxEvolutionStage ||
                (ProductionType(item) == MonsterType.AncientGuardian && item.finalStage != MonsterGrowth.MaxEvolutionStage)) ||
                monsters.Select(item => item.id).Distinct(StringComparer.Ordinal).Count() != monsters.Length)
                throw new InvalidOperationException("The canonical production manifest must contain unique, ready families with valid stages.");
            foreach (var monster in monsters)
                ProductionElement(monster);
            var originals = monsters.Where(item => string.IsNullOrEmpty(item.worldId)).ToArray();
            foreach (string element in ManifestElements)
            {
                if (originals.Count(item => item.element == element && ProductionType(item) == MonsterType.Common) != 5)
                    throw new InvalidOperationException("The production manifest must contain five Common " + element + " families.");
                foreach (var type in new[] { MonsterType.Rare, MonsterType.Legendary, MonsterType.AncientGuardian })
                    if (originals.Count(item => item.element == element && ProductionType(item) == type) > 1)
                        throw new InvalidOperationException("Only one " + type + " " + element + " family may be configured.");
            }
            var guardians = monsters.Where(item => !string.IsNullOrEmpty(item.guardianWorldId)).ToArray();
            if (guardians.Any(item => ProductionType(item) != MonsterType.AncientGuardian) ||
                guardians.Select(item => item.guardianWorldId).Distinct(StringComparer.Ordinal).Count() != guardians.Length)
                throw new InvalidOperationException("Each Guardian world requires one distinct Ancient Guardian family.");
            foreach (var group in originals.GroupBy(ProductionElement))
                foreach (var type in new[] { MonsterType.Rare, MonsterType.Legendary, MonsterType.AncientGuardian })
                    if (group.Count(item => ProductionType(item) == type &&
                        (group.Key != MapElement.Hybrid || string.IsNullOrEmpty(item.guardianWorldId))) > 1)
                        throw new InvalidOperationException("Only one " + type + " " + group.Key + " family may be configured.");
            foreach (var group in monsters.Where(item => !string.IsNullOrEmpty(item.worldId) || !string.IsNullOrEmpty(item.guardianWorldId))
                .GroupBy(item => (world: string.IsNullOrEmpty(item.guardianWorldId) ? item.worldId : item.guardianWorldId, type: ProductionType(item))))
                if (group.Count() > (group.Key.type == MonsterType.Common ? 5 : 1))
                    throw new InvalidOperationException("Too many " + group.Key.type + " families for " + group.Key.world);
        }

        public static MapElement ProductionElement(ProductionMonster monster)
        {
            int legacy = Array.IndexOf(ManifestElements, monster.element);
            if (legacy >= 0) return (MapElement)legacy;
            if (monster.element == "terra") return MapElement.Land;
            if (Enum.TryParse(monster.element, true, out MapElement element) && Enum.IsDefined(typeof(MapElement), element)) return element;
            throw new InvalidOperationException("Unknown monster element: " + monster.element);
        }

        public static string[][] SpeciesByElement() => SpeciesByElement(ReadProductionMonsters());

        public static string[][] SpeciesByElement(ProductionMonster[] monsters)
        {
            ValidateProductionMonsters(monsters);
            return ManifestElements.Select((element, index) =>
            {
                string[] ids = monsters.Where(item => string.IsNullOrEmpty(item.worldId) && item.element == element && ProductionType(item) == MonsterType.Common).Select(item => item.id)
                    .OrderBy(id => id, StringComparer.Ordinal).ToArray();
                if (index >= PreservedSpeciesOrder.Length) return ids;
                string[] retained = PreservedSpeciesOrder[index];
                if (!new HashSet<string>(ids, StringComparer.Ordinal).SetEquals(retained))
                    throw new InvalidOperationException("The existing companion identities must remain in the production manifest.");
                return (string[])retained.Clone();
            }).ToArray();
        }

        public static string ExplorationArtPath(string id)
        {
            int index = Array.IndexOf(WorldIds, id);
            if (index < 0) throw new ArgumentException("Unknown authored world: " + id, nameof(id));
            return Root + "/Art/Worlds/" + (index < 2 ? "V2/" : "V3/") + id + "-exploration.png";
        }

        public static string BattleArtPath(string id)
        {
            int index = Array.IndexOf(WorldIds, id);
            if (index < 0) throw new ArgumentException("Unknown authored world: " + id, nameof(id));
            return index < 2 ? Root + "/Art/Battle/" + (index == 0 ? "grass" : "water") + "-battle.png"
                : Root + "/Art/Battle/V3/" + id + "-battle.png";
        }

        public sealed class Realm
        {
            public readonly string Id, Name, Subtitle, Description, Keeper, Welcome, Oath, GuardianSpeech;
            public readonly string[] Landmarks, QuietNames;
            public readonly Vector2[] Landings;
            public readonly Color Accent;
            public readonly int ElementIndex, StartLevel;
            private readonly ElementalPaintedRoads.Road _road;

            internal Realm(int element, string name, string subtitle, Color accent, string description, string keeper,
                string welcome, string oath, string guardianSpeech, string[] landmarks, string[] quietNames)
            {
                ElementIndex = element; Id = WorldIds[element]; Name = name; Subtitle = subtitle; Accent = accent;
                Description = description; Keeper = keeper; Welcome = welcome; Oath = oath; GuardianSpeech = guardianSpeech;
                Landmarks = landmarks; QuietNames = quietNames;
                StartLevel = new[] { 2, 5, 10, 17, 25, 34, 45, 57, 70, 84 }[element];
                _road = ElementalPaintedRoads.ForElement(element);
                Landings = MainRoadProgress.Select(_road.Position).ToArray();
            }
            public Vector2 PositionAt(float progress) => _road.Position(progress);
            public Vector2[] Trace(float from, float to) => _road.Trace(from, to);
        }

        public static readonly Realm[] SigilRealms =
        {
            new Realm(2, "Emberfall Peaks", "WORLD III  /  THE HEARTH THAT ENDURES", new Color(1f,.43f,.20f),
                "Wind through basalt switchbacks, cross the caldera's stone bridges and rekindle the mountain's shared hearth.",
                "Kael, Hearth Keeper", "Root and tide are singing again, but our caldera hearth has gone cold. The Ember Sigil warms every refuge on this mountain. Carry a coal from the old kiln, hear the firekeepers' vow and earn the crown guardian's trust.",
                "Fire is a shelter before it is a weapon. Our hearthkeepers once shared its warmth freely. Carry that promise through the basalt gate; the Ember Sigil must belong to every creature who needs a home.",
                "Let your strength shelter the small. Show the caldera that its living flame can travel with a patient heart.",
                new[] { "Basalt Landing", "Kael's Cold Hearth", "Cinder Switchback", "Sparksong Caldera", "Obsidian Bridge", "Ashflower Terrace", "The Hearthkeepers' Vow", "Kiln of First Flame", "Lavafall Stair", "Flameward Sentinel", "The Ember Altar", "Caldera Crown Guardian" },
                new[] { "Basalt Steps", "Warmstone Trail", "Cinder Walk", "Kilnside Turn" }),
            new Realm(3, "Zephyr Heights", "WORLD IV  /  A PROMISE ON THE WIND", new Color(.54f,.93f,.86f),
                "Follow windborne terraces and rope bridges between soaring monasteries to return a lost song to the sky bells.",
                "Sora, Bell Keeper", "The sky bells have fallen silent. Without their call, the floating terraces drift apart. Follow the pilgrim bridges, listen at the wind organ and ask the guardian to lend the Gale Sigil's voice to our concord.",
                "A bridge holds because each rope carries another. So it is with our companions. The wind organ remembers that vow; take its song to the guardian above the cloud sea.",
                "A free wind may still keep a promise. Let your companion's courage ring across the heights.",
                new[] { "Cloudstep Dock", "Sora's Silent Bells", "Ribbonwind Bridge", "Kitegrass Terrace", "Pilgrim Span", "Swallowwind Orchard", "The Wind Organ", "Monastery of Open Skies", "Soaring Stair", "Aerie Sentinel", "The Gale Belfry", "Cloudcrown Guardian" },
                new[] { "Ribbon Bridge", "Cloudstone Walk", "Bellrope Steps", "Windward Terrace" }),
            new Realm(4, "Stormforge Reach", "WORLD V  /  THE LIGHTNING WE SHARE", new Color(1f,.86f,.25f),
                "Climb copper causeways and storm conductor towers where a broken circuit has left the forge city in darkness.",
                "Iona, Circuit Keeper", "Our storm towers once shared their power with every home. One broken relay now traps the lightning above the forge. Follow the copper channels, restore the old circuit's promise and seek the Storm Sigil.",
                "Power that is hoarded becomes a storm. The first smiths built this circuit to give light away. Carry their charge through the conductor gate and let the guardian judge your bond.",
                "Hold your course through thunder. Show that the storm's strength can become a light for others.",
                new[] { "Coppergate Station", "Iona's Darkened Relay", "Brass Channel", "Sparkwire Commons", "Conductor Bridge", "Thundercoil Works", "The First Smiths' Circuit", "Broken Relay Gardens", "Copper Spiral", "Stormgate Sentinel", "The Thunder Dynamo", "Stormspire Guardian" },
                new[] { "Copper Walk", "Relay Steps", "Brass Causeway", "Conductor Turn" }),
            new Realm(5, "Frostveil Expanse", "WORLD VI  /  MEMORY BENEATH THE ICE", new Color(.61f,.87f,1f),
                "Travel glacial fjords, timber shelters and blue ice caverns to awaken the memory held by the winter aurora.",
                "Eira, Aurora Keeper", "Our aurora used to guide lost companions through the white nights. Its reflection is fading beneath the fjord. Follow the old shelter route, listen to the glacier's memory and win the Frost Sigil's quiet light.",
                "A winter shelter is never full while someone waits outside. Our ancestors carved that promise into the glacier. Take its memory beyond the ice gate and let the guardian see whom you protect.",
                "Endure without closing your heart. The longest night ends when one lantern answers another.",
                new[] { "Fjordhaven Landing", "Eira's Aurora Shelter", "Timber Icewalk", "Snowbell Valley", "Blueglass Bridge", "Rimewood Crossing", "The Glacier's Memory", "Cavern of Returning Light", "Frostbound Stair", "Wintergate Sentinel", "The Aurora Shrine", "Glaciercrown Guardian" },
                new[] { "Shelter Trail", "Blue Icewalk", "Rime Steps", "Fjordside Path" }),
            new Realm(6, "Dawnspire Sanctuary", "WORLD VII  /  THE OPEN GARDEN", new Color(1f,.91f,.58f),
                "Wander sunlit marble gardens, aqueduct cloisters and mirror pools to open a sanctuary whose doors have stood closed.",
                "Avel, Garden Keeper", "The dawn mirrors still shine, but their garden gates no longer open. The Lumen Sigil was meant to welcome every traveler. Walk the aqueduct cloisters, remember the sanctuary's first vow and bring the guardian a reason to open its doors.",
                "Light reaches farther when no wall claims it. These gardens were planted as a refuge, never a prize. Carry that invitation through the marble gate and let your companion answer for its kindness.",
                "Let the dawn find every creature. Show that your bond can welcome those who arrive in shadow.",
                new[] { "Sunpetal Gate", "Avel's Closed Garden", "Marble Aqueduct", "Golden Orchard", "Mirrorpool Bridge", "Radiant Cloister", "The Sanctuary's First Vow", "Garden of Open Doors", "Dawnlit Stair", "Ivorygate Sentinel", "The Lumen Fountain", "Dawnspire Guardian" },
                new[] { "Marble Walk", "Sunpetal Steps", "Cloister Path", "Mirrorpool Terrace" }),
            new Realm(7, "Umbral Hollow", "WORLD VIII  /  A LANTERN IN THE DEEP", new Color(.67f,.52f,.91f),
                "Descend moonless cathedral terraces and lantern catacombs to return a name to the patient watch beneath the mountain.",
                "Nyra, Vigil Keeper", "The hollow has kept watch over forgotten creatures for centuries. Now our lanterns lose their names, and the deep grows fearful. Follow the catacomb causeways, hear the vigil's oldest promise and ask the Dusk Sigil to remember us.",
                "Darkness need never mean abandonment. The first watch kept a place for those the daylight passed by. Carry their names through the obsidian gate; the guardian remembers every one.",
                "Stand beside what others fear. A faithful bond can keep a lantern burning in the deepest hollow.",
                new[] { "Lantern Crypt Gate", "Nyra's Nameless Vigil", "Catacomb Causeway", "Vesper Court", "Obsidian Span", "Moonless Cloister", "The Forgotten Names", "Cathedral of the Patient Watch", "Deepwatch Stair", "Nightgate Sentinel", "The Dusk Reliquary", "Hollowcrown Guardian" },
                new[] { "Lantern Walk", "Cryptstone Steps", "Vigil Causeway", "Deepwatch Path" }),
            new Realm(8, "Venomfen Marsh", "WORLD IX  /  THE LIVING BALANCE", new Color(.71f,.86f,.30f),
                "Thread fungal wetlands, stilt villages and reed boardwalks to heal a marsh where medicine and venom have fallen out of balance.",
                "Tavi, Fen Apothecary", "Our marsh gives both medicine and venom, but its healing pools have fallen silent. Follow the stilt paths, learn the sporekeepers' balance and seek the Mire Sigil. The fen needs care, not conquest.",
                "Every bitter leaf can shelter another life when it is understood. The sporekeepers tended this balance together. Carry their remedy past the reed gate and show the guardian a bond built on care.",
                "Know the life you protect. Let your companion show that patience can turn venom toward healing.",
                new[] { "Reedhaven Dock", "Tavi's Quiet Apothecary", "Stiltwood Boardwalk", "Glowcap Wetlands", "Reedlace Bridge", "Sporekeeper Pools", "The Apothecaries' Balance", "Mushroomheart Village", "Mangrove Rise", "Fenward Sentinel", "The Mire Spring", "Sporecrown Guardian" },
                new[] { "Reed Boardwalk", "Glowcap Steps", "Mangrove Path", "Stiltwood Turn" }),
            new Realm(9, "Astral Reverie", "WORLD X  /  THE DREAM OF CONCORD", new Color(.88f,.61f,1f),
                "Cross dreamlike observatories, impossible star bridges and floating libraries to bring the ten realms' promises home.",
                "Selene, Dream Keeper", "Nine roads have carried you here. Our observatories once dreamed of a concord where every realm could answer another. Follow the star bridges, gather the dream's missing memory and ask the Astral Sigil to complete that promise.",
                "A dream becomes real through the lives it changes. Root, tide, hearth, wind, storm, frost, dawn, dusk and mire now answer one another. Carry their promises to the final guardian, then bring your companions home.",
                "You have carried every realm's hope. Let this last bond complete the concord, and let every road lead home.",
                new[] { "Starlit Arrival", "Selene's Dream Observatory", "Cometglass Bridge", "Lunar Library", "Astral Span", "Garden of Lost Constellations", "The Concord's Missing Memory", "Observatory of Many Dawns", "Dreamspiral Stair", "Starward Sentinel", "The Astral Orrery", "Reveriecrown Guardian" },
                new[] { "Starbridge Walk", "Cometglass Steps", "Orrery Path", "Dreamstone Terrace" })
        };

        /// <summary>Adds a new exit without changing any of the existing coast quest locations or IDs.</summary>
        public static void AttachSigilPassage(MapDefinition coast)
        {
            if (coast == null || coast.Id != WorldIds[1])
                throw new ArgumentException("The sigil road begins at Tideglass Coast.", nameof(coast));
            if (coast.Nodes.Any(node => node.Id == "sigil-passage"))
                throw new InvalidOperationException("Attach the sigil road to freshly authored coast content.");
            MapNodeDefinition guardian = coast.Nodes.Single(node => node.Id == "guardian");
            MapNodeDefinition passage = MakeNode(coast, "sigil-passage", "The Road to Emberfall",
                guardian.FieldPosition + new Vector2(-.12f, -.025f), NodeTrigger.Portal);
            passage.PrerequisiteNodeIds = new[] { "guardian" };
            passage.TargetWorldId = WorldIds[2]; passage.TargetNodeId = "arrival";
            passage.QuestId = "concord-of-ten";
            passage.Dialogue = "Beyond the tidekeeper's crown, a distant hearth answers the lantern road. Emberfall Peaks awaits. Lira and Mira's lanterns will always guide you home.";
            passage.NeighborNodeIds = new[] { guardian.Id };
            guardian.NeighborNodeIds = guardian.NeighborNodeIds.Concat(new[] { passage.Id }).ToArray();
            coast.Nodes = coast.Nodes.Concat(new[] { passage }).ToArray();
            var route = new MapRouteDefinition { FromNodeId = guardian.Id, ToNodeId = passage.Id,
                Waypoints = new[] { guardian.FieldPosition, passage.FieldPosition } };
            coast.FieldRoutes = coast.FieldRoutes.Concat(new[] { route }).ToArray();
            coast.Routes = coast.Routes.Concat(new[] { new MapRouteDefinition { FromNodeId = guardian.Id,
                ToNodeId = passage.Id, Waypoints = (Vector2[])route.Waypoints.Clone() } }).ToArray();
        }

        public static void ConfigureSigilRealm(MapDefinition map, Realm realm, MonsterDefinition[] pool)
        {
            if (map == null || realm == null) throw new ArgumentNullException(map == null ? nameof(map) : nameof(realm));
            if (pool == null || pool.Length != 5 || pool.Any(monster => monster == null || monster.Type != MonsterType.Common || (int)monster.Element != realm.ElementIndex))
                throw new ArgumentException("A sigil realm needs all five native Common companions.", nameof(pool));
            map.Id = realm.Id; map.DisplayName = realm.Name; map.Subtitle = realm.Subtitle;
            map.Description = realm.Description; map.Element = (MapElement)realm.ElementIndex; map.Accent = realm.Accent;
            map.RequiredWorldId = WorldIds[realm.ElementIndex - 1]; map.RequiredWorldNodeId = "guardian";
            map.EncounterPool = pool;
            float fieldWidth = Mathf.Max(3200f, 5600f * map.ExplorationArt.rect.width / map.ExplorationArt.rect.height);
            map.FieldSize = new Vector2(fieldWidth, fieldWidth * map.ExplorationArt.rect.height / map.ExplorationArt.rect.width);
            map.MapSize = map.FieldSize;
            var nodes = new List<MapNodeDefinition>();
            for (int i = 0; i < MainTrail.Length; i++)
            {
                string id = MainTrail[i];
                NodeTrigger trigger = id == "keeper" || id == "lorekeeper" ? NodeTrigger.Npc :
                    id.StartsWith("wild-", StringComparison.Ordinal) ? NodeTrigger.Wild : id == "sentinel" ? NodeTrigger.Trainer :
                    id == "guardian" ? NodeTrigger.Boss : NodeTrigger.None;
                var node = MakeNode(map, id, realm.Landmarks[i], realm.Landings[i], trigger);
                node.IsStory = true;
                node.PrerequisiteNodeIds = i > 0 ? new[] { MainTrail[i - 1] } : Array.Empty<string>();
                node.Level = realm.StartLevel + (id == "guardian" ? 8 : id == "sentinel" ? 6 : id == "wild-ruins" ? 4 :
                    id == "wild-canopy" ? 2 : 0);
                nodes.Add(node);
            }
            MapNodeDefinition keeper = nodes.Single(node => node.Id == "keeper");
            keeper.Speaker = realm.Keeper; keeper.Dialogue = realm.Welcome;
            keeper.GrantedStoryFlag = map.Id + "-welcomed";
            MapNodeDefinition oath = nodes.Single(node => node.Id == "lorekeeper");
            oath.Speaker = realm.Keeper; oath.Dialogue = realm.Oath;
            oath.GrantedStoryFlag = map.Id + "-oath";
            MapNodeDefinition sentinel = nodes.Single(node => node.Id == "sentinel");
            sentinel.Speaker = realm.Landmarks[9]; sentinel.Dialogue = "Carry our promise with courage. Show me your bond, and the sigil shrine will open.";
            sentinel.RequiredStoryFlag = map.Id + "-oath"; sentinel.GrantedStoryFlag = map.Id + "-sentinel";
            sentinel.TrainerMonster = pool[3];
            MapNodeDefinition shrine = nodes.Single(node => node.Id == "shrine");
            shrine.RequiredStoryFlag = map.Id + "-sentinel"; shrine.GrantedStoryFlag = map.Id + "-shrine";
            MapNodeDefinition guardian = nodes.Single(node => node.Id == "guardian");
            guardian.RequiredStoryFlag = map.Id + "-shrine"; guardian.GrantedStoryFlag = map.Id + "-sigil";
            guardian.Speaker = realm.Landmarks[11]; guardian.Dialogue = realm.GuardianSpeech; guardian.TrainerMonster = pool[4];
            nodes.Single(node => node.Id == "wild-meadow").WildPool = new[] { pool[0], pool[1] };
            nodes.Single(node => node.Id == "wild-canopy").WildPool = new[] { pool[2], pool[3] };
            nodes.Single(node => node.Id == "wild-ruins").WildPool = new[] { pool[4], pool[3] };

            var routes = new List<MapRouteDefinition>();
            // Four quiet landings between major encounters, including any named quiet landmarks already on that leg.
            var quietCounts = new Dictionary<int, int>();
            int previousMajor = 1;
            for (int i = 2; i < MainTrail.Length; i++)
            {
                if (nodes[i].Trigger == NodeTrigger.None) continue;
                int edges = i - previousMajor, additional = 4 - (edges - 1);
                for (int edge = 0; edge < edges; edge++)
                    quietCounts[previousMajor + edge] = additional / edges + (edge < additional % edges ? 1 : 0);
                previousMajor = i;
            }
            for (int i = 1; i < MainTrail.Length; i++)
                AddPacedTrail(map, realm, nodes, routes, nodes[i - 1], nodes[i], quietCounts.TryGetValue(i - 1, out int count) ? count : 0,
                    realm.Trace(MainRoadProgress[i - 1], MainRoadProgress[i]));

            AddSideLocation(map, realm, nodes, routes, "traveler", "A Traveler's Lantern", "wild-meadow", NodeTrigger.Npc,
                realm.PositionAt(.2037f), "A Wayfarer of " + realm.Name,
                "The roads are safer when we travel together. Weaken a wild companion before offering an orb; the guardians and trainers already have partners.",
                paintedTrace: realm.Trace(.25f, .2037f));
            AddSideLocation(map, realm, nodes, routes, "treasure-cache", "The Keeper's Hidden Cache", "wild-canopy", NodeTrigger.Treasure,
                realm.PositionAt(.4637f), paintedTrace: realm.Trace(.42f, .4637f));
            AddSideLocation(map, realm, nodes, routes, "sparring", "The Pilgrim's Challenge", "lorekeeper", NodeTrigger.Trainer,
                realm.PositionAt(.5629f), "A Fellow Sigil Seeker",
                "Our companions grow stronger through patient practice. Shall we test what this road has taught us?", pool[1], realm.Trace(.51f, .5629f));
            // Optional pilgrim loops reconnect with the main road; the hidden cache stays a rewarding dead end.
            AddPacedTrail(map, realm, nodes, routes, nodes.Single(node => node.Id == "traveler"),
                nodes.Single(node => node.Id == "path-brook"), 4, realm.Trace(.2037f, .15f));
            AddPacedTrail(map, realm, nodes, routes, nodes.Single(node => node.Id == "sparring"),
                nodes.Single(node => node.Id == "wild-ruins"), 4, realm.Trace(.5629f, .62f));
            MapNodeDefinition returnPortal = MakeNode(map, "return-passage", "Lantern Road Back", realm.PositionAt(.0237f), NodeTrigger.Portal);
            returnPortal.TargetWorldId = WorldIds[realm.ElementIndex - 1]; returnPortal.TargetNodeId = "arrival";
            returnPortal.Dialogue = "Return along the lantern road to the previous realm.";
            nodes.Add(returnPortal); AddPacedTrail(map, realm, nodes, routes, keeper, returnPortal, 0, realm.Trace(.07f, .0237f));
            MapNodeDefinition passage = MakeNode(map, "world-passage", realm.ElementIndex < 9 ? "The Next Sigil Road" : "The Concord Homecoming",
                realm.PositionAt(.9853f), NodeTrigger.Portal);
            passage.PrerequisiteNodeIds = new[] { "guardian" };
            passage.TargetWorldId = realm.ElementIndex < 9 ? WorldIds[realm.ElementIndex + 1] : WorldIds[0];
            passage.TargetNodeId = "arrival";
            if (realm.ElementIndex == 9) passage.GrantedStoryFlag = "concord-homecoming";
            passage.Dialogue = realm.ElementIndex < 9 ? "The sigil answers your bond. Follow its light toward the next realm."
                : "Every realm answers the concord. Return to Verdant Reach, then bring your companions home to Lanternroot Farm.";
            nodes.Add(passage); AddPacedTrail(map, realm, nodes, routes, guardian, passage, 0, realm.Trace(1f, .9853f));
            foreach (MapNodeDefinition node in nodes)
                node.NeighborNodeIds = routes.Where(route => route.FromNodeId == node.Id || route.ToNodeId == node.Id)
                    .Select(route => route.FromNodeId == node.Id ? route.ToNodeId : route.FromNodeId).ToArray();
            map.Nodes = nodes.ToArray(); map.FieldRoutes = routes.ToArray();
            map.Routes = routes.Select(route => new MapRouteDefinition { FromNodeId = route.FromNodeId, ToNodeId = route.ToNodeId,
                Waypoints = (Vector2[])route.Waypoints.Clone() }).ToArray();
        }

        private static MapNodeDefinition MakeNode(MapDefinition map, string id, string title, Vector2 point, NodeTrigger trigger) =>
            new MapNodeDefinition { Id = id, Title = title, FieldPosition = point, Position = point, Trigger = trigger,
                EventId = map.Id + "/" + id, QuestId = map.Id + "-sigil", Level = 1,
                AllowReplay = trigger == NodeTrigger.Wild || trigger == NodeTrigger.Portal,
                RewardCoins = trigger == NodeTrigger.Boss ? 250 : trigger == NodeTrigger.Wild ? 40 : trigger == NodeTrigger.Trainer ? 75 :
                    trigger == NodeTrigger.Treasure ? 120 : trigger == NodeTrigger.Npc ? 20 : 0 };

        private static void AddSideLocation(MapDefinition map, Realm realm, List<MapNodeDefinition> nodes, List<MapRouteDefinition> routes,
            string id, string title, string sourceId, NodeTrigger trigger, Vector2 point, string speaker = null, string dialogue = null,
            MonsterDefinition trainer = null, Vector2[] paintedTrace = null)
        {
            MapNodeDefinition source = nodes.Single(node => node.Id == sourceId);
            MapNodeDefinition node = MakeNode(map, id, title, point, trigger);
            node.PrerequisiteNodeIds = new[] { sourceId }; node.Speaker = speaker; node.Dialogue = dialogue;
            node.AllowReplay = trigger == NodeTrigger.Npc;
            node.TrainerMonster = trainer; node.Level = realm.StartLevel + 3;
            nodes.Add(node);
            AddPacedTrail(map, realm, nodes, routes, source, node, 4, paintedTrace);
        }

        private static void AddPacedTrail(MapDefinition map, Realm realm, List<MapNodeDefinition> nodes,
            List<MapRouteDefinition> routes, MapNodeDefinition from, MapNodeDefinition to, int quietCount, Vector2[] paintedTrace = null)
        {
            // Preserve every bend in the painted stairs and bridges while subdividing by walking distance.
            Vector2 a = from.FieldPosition, b = to.FieldPosition;
            Vector2[] trace = paintedTrace ?? new[] { a, new Vector2(Mathf.Lerp(a.x, b.x, .38f), Mathf.Lerp(a.y, b.y, .22f)),
                new Vector2(Mathf.Lerp(a.x, b.x, .78f), Mathf.Lerp(a.y, b.y, .62f)), b };
            Vector2[] pixels = trace.Select(point => Vector2.Scale(point, map.FieldSize)).ToArray();
            MapNodeDefinition previous = from;
            for (int i = 0; i <= quietCount; i++)
            {
                float start = i / (float)(quietCount + 1), end = (i + 1f) / (quietCount + 1f);
                MapNodeDefinition next = to;
                if (i < quietCount)
                {
                    Vector2 pixel = MapRoutePath.Evaluate(pixels, end);
                    next = MakeNode(map, "trail-" + from.Id + "-" + to.Id + "-" + (i + 1), realm.QuietNames[i % realm.QuietNames.Length],
                        new Vector2(pixel.x / map.FieldSize.x, pixel.y / map.FieldSize.y), NodeTrigger.None);
                    nodes.Add(next);
                }
                Vector2[] points = ElementalPaintedRoads.Slice(pixels, map.FieldSize, start, end);
                points[0] = previous.FieldPosition; points[points.Length - 1] = next.FieldPosition;
                routes.Add(new MapRouteDefinition { FromNodeId = previous.Id, ToNodeId = next.Id, Waypoints = points });
                previous = next;
            }
        }
    }
}
