using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class MonsterCanonicalSpriteAuthoring
    {
        internal static readonly string[] LandRosterIds = { "shalecrest", "siltwhisk", "dunelarva", "relicub", "dawnfen" };
        internal static readonly string[] GlassRosterIds = { "glasswing", "sharddrake", "prismotter", "gleamgecko", "coilglass" };
        internal static readonly string[] WoodRosterIds = { "barkhart", "boughowl", "grovetort", "mossleap", "cedarhare" };
        internal static readonly string[] CrystalRosterIds = { "sapphirlynx", "geodepaw", "facetwing", "quartzdrake", "opalume" };
        internal static readonly string[] TechRosterIds = { "circuitbun", "voltsable", "neonraptor", "pulsefin", "bytebell" };
        internal static readonly string[] DragonicRosterIds = { "garnetdrake", "cloudcoil", "verdantwing", "jadeplate", "veildrake" };
        private const string Definitions = Root + "Data/Adventure/Monsters/";
        private const string ExpansionAtlas = AtlasRoot + "element-expansion-01.spriteatlas";
        private static readonly string[] RosterCatalogPaths = { Root + "Scenes/Home/Home.unity", Root + "Scenes/World Map/World Map.unity", Root + "Scenes/Battle/Battle.unity" };
        private static readonly string[] RosterPresentationPaths = RosterCatalogPaths.Concat(new[] {
            Root + "Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab",
            Root + "Prefabs/UI/Components/AevarethGildedMonsterCard.prefab"
        }).ToArray();

        [MenuItem("Tools/Aevareth/Monsters/Bind Terra Crown Land Roster Presentation")]
        public static void BindLandRosterPresentation()
            => BindWorldRosterPresentation(MapElement.Land, LandRosterIds, "shalecrest",
                new[] { "Dunebloom", "Siltwhisk", "Duskjackal", "Ambercrest", "Sandcoil" });

        [MenuItem("Tools/Aevareth/Monsters/Bind Clearpane Glass Roster Presentation")]
        public static void BindGlassRosterPresentation()
            => BindWorldRosterPresentation(MapElement.Glass, GlassRosterIds, "prismotter",
                new[] { "Glasswing", "Sharddrake", "Prismtail", "Gleamgecko", "Coilglass" });

        [MenuItem("Tools/Aevareth/Monsters/Bind Cedarheart Wood Roster Presentation")]
        public static void BindWoodRosterPresentation()
            => BindWorldRosterPresentation(MapElement.Wood, WoodRosterIds, "cedarhare",
                new[] { "Barkhart", "Boughowl", "Grovetort", "Mossleap", "Cedarfox" },
                AtlasRoot + "element-expansion-02.spriteatlas");

        [MenuItem("Tools/Aevareth/Monsters/Bind Sapphire Crystal Roster Presentation")]
        public static void BindCrystalRosterPresentation()
            => BindWorldRosterPresentation(MapElement.Crystal, CrystalRosterIds, "sapphirlynx",
                new[] { "Sapphirhare", "Geodepaw", "Facetwing", "Quartzdrake", "Opalume" },
                AtlasRoot + "element-expansion-02.spriteatlas");

        [MenuItem("Tools/Aevareth/Monsters/Bind Neonvault Tech Roster Presentation")]
        public static void BindTechRosterPresentation()
            => BindWorldRosterPresentation(MapElement.Tech, TechRosterIds, "voltsable",
                new[] { "Circuitbun", "Voltsable", "Neonraptor", "Pulsefin", "Bytebell" },
                AtlasRoot + "element-expansion-02.spriteatlas");

        [MenuItem("Tools/Aevareth/Monsters/Bind Dragonspire Dragonic Roster Presentation")]
        public static void BindDragonicRosterPresentation()
            => BindWorldRosterPresentation(MapElement.Dragonic, DragonicRosterIds, "garnetdrake",
                new[] { "Emeraldrake", "Cloudcoil", "Verdantwing", "Jadeplate", "Veildrake" },
                AtlasRoot + "element-expansion-02.spriteatlas");

        [MenuItem("Tools/Aevareth/Monsters/Publish Selected World Rosters")]
        public static void PublishSelectedWorldRosters()
        {
            RequireClosedBatch();
            float[] sites = { 63.15f, 88.85f, 139.15f, 193.35f, 224.65f };
            (string Id, MapElement Element, string Guardian, int FirstLevel, string[] Families, float[] Sites)[] rosters =
            {
                ("mythveil-gardens", MapElement.Mythic, "bloomhart", 75,
                    new[] { "petalpixie", "auroracorn", "halogryph", "blossomvixen", "bloomhart" }, sites),
                ("eclipse-eternum", MapElement.Hybrid, "umbrahale", 95,
                    new[] { "eclipsedrake", "umbrahale", "duskphinx", "novarook", "mooncoil" },
                    new[] { 72.65f, 88.85f, 139.15f, 193.35f, 215.15f }),
                ("psionic-crystal-nexus", MapElement.Hybrid, "nexusfennec", 95,
                    new[] { "psionhart", "nexusfennec", "mindstone", "prismcrest", "thoughtcoil" },
                    new[] { 63.15f, 88.85f, 139.15f, 193.35f, 215.15f }),
                ("twinfold-confluence", MapElement.Hybrid, "steamwhisk", 91,
                    new[] { "dualtalon", "equinohart", "steamwhisk", "duodawn", "tidegem" }, sites),
                ("stormroot-wilds", MapElement.Hybrid, "thunderbough", 87,
                    new[] { "thunderbough", "voltgrove", "sparkbloom", "flashplume", "rootshock" },
                    new[] { 63.15f, 79.35f, 139.15f, 193.35f, 224.65f }),
                ("prismtide-lagoon", MapElement.Hybrid, "finflare", 82,
                    new[] { "prismwyrm", "shrineback", "coralaria", "tidepelt", "finflare", "inkspire" },
                    new[] { 63.15f, 88.85f, 120.15f, 164.85f, 196.15f, 224.65f }),
                ("steelcrest-citadel", MapElement.Metal, "rivetsnout", 43,
                    new[] { "cogwyrm", "bronzetalon", "hammerclad", "rivetsnout", "anviljack" }, sites),
                ("emberfrost-rift", MapElement.Hybrid, "rimeflare", 79,
                    new[] { "rimeflare", "frostmane", "torchfrost", "rimecoil", "snowbrand" }, sites),
            };
            string selection = Environment.GetEnvironmentVariable("AEVARETH_ROSTER_WORLDS")?.Trim();
            var ids = selection == "all" ? rosters.Select(roster => roster.Id).ToArray() :
                (selection ?? "").Split(',').Select(id => id.Trim()).ToArray();
            if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Length ||
                ids.Any(id => !rosters.Any(roster => roster.Id == id)))
                throw new InvalidOperationException("Set AEVARETH_ROSTER_WORLDS to all or a comma-separated group of prepared roster map IDs.");
            var selected = rosters.Where(roster => ids.Contains(roster.Id)).ToArray();
            var families = selected.SelectMany(roster => roster.Families.Select(id => ReadRosterFamily(id,
                roster.Element, char.ToUpperInvariant(id[0]) + id.Substring(1),
                id == "prismwyrm" ? 4 : MonsterGrowth.MaxEvolutionStage))).ToArray();
            var coursePaths = selected.SelectMany(roster => new[] {
                PlatformerWorldSceneAuthoring.AdditionalMapPath(roster.Id),
                PlatformerWorldSceneAuthoring.WildHabitatPrefabPath(roster.Id),
            }).ToArray();
            BindRosterPresentation(families, selected.Select(roster => roster.Guardian).ToArray(),
                "worlds=" + string.Join(",", selected.Select(roster => roster.Id)),
                AtlasRoot + "element-expansion-02.spriteatlas", AtlasRoot + "element-expansion-03.spriteatlas",
                coursePaths, () =>
                {
                    foreach (var roster in selected)
                        PlatformerWorldSceneAuthoring.AuthorWildHabitats(roster.Id, roster.Element,
                            roster.Families, roster.Guardian, roster.FirstLevel, roster.Sites, alternateApproach: true);
                });
        }

        private static void BindWorldRosterPresentation(MapElement element, string[] ids, string originalId, string[] names,
            string additionsAtlas = ExpansionAtlas)
        {
            RequireClosedBatch();
            var families = ids.Select((id, index) => ReadRosterFamily(id, element, names[index])).ToArray();
            BindRosterPresentation(families, new[] { originalId }, "element=" + element, additionsAtlas);
        }

        private static Family ReadRosterFamily(string id, MapElement element, string name,
            int stageCount = MonsterGrowth.MaxEvolutionStage)
        {
            string path = Definitions + id + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(path);
            if (definition == null || definition.Id != id || definition.DisplayName != name ||
                definition.IsRetired || definition.Element != element ||
                definition.GetEvolutionStage(MonsterGrowth.MaxLevel) != MonsterGrowth.MaxEvolutionStage)
                throw new InvalidOperationException("Import the prepared " + element + " monster definition: " + id);
            var stages = new Stage[stageCount];
            for (int stage = 1; stage <= stageCount; stage++)
            {
                bool active = stage <= MonsterGrowth.MaxEvolutionStage;
                var sprite = active ? definition.GetFrontForStage(stage) : definition.EvolutionFront.ElementAtOrDefault(stage - 1);
                var back = active ? definition.GetBackForStage(stage) : definition.EvolutionBack.ElementAtOrDefault(stage - 1);
                string art = ArtRoot + id + "/stage_" + stage + "/front.png";
                if (sprite == null || AssetDatabase.GetAssetPath(sprite) != art || sprite.rect.size != new Vector2(768, 1024) ||
                    back != sprite || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long localId))
                    throw new InvalidOperationException("Import the prepared canonical sprite: " + art);
                var source = new Source { path = art, guid = guid, fileId = localId };
                stages[stage - 1] = new Stage { stage = stage, front = source, back = source };
            }
            return new Family { id = id, definitionPath = path, stageCount = stages.Length, stages = stages };
        }

        private static void BindRosterPresentation(Family[] families, string[] originalIds, string selection,
            string additionsAtlas, string overflowAtlas = null, string[] coursePaths = null, Action authorCourses = null)
        {
            string[] catalogPaths = RosterCatalogPaths;
            string[] addedPaths = families.Where(family => !originalIds.Contains(family.id)).Select(family => family.definitionPath).ToArray();
            string[] addedGuids = addedPaths.Select(path => AssetDatabase.AssetPathToGUID(path)).ToArray();
            if (addedGuids.Distinct(StringComparer.Ordinal).Count() != addedGuids.Length ||
                addedGuids.Where((guid, i) => string.IsNullOrEmpty(guid) || guid.Length != 32 ||
                    AssetDatabase.GUIDToAssetPath(guid) != addedPaths[i]).Any())
                throw new InvalidOperationException("The new monster definitions need distinct imported asset GUIDs.");
            if (authorCourses != null)
            {
                var sizing = AssetDatabase.LoadAssetAtPath<MonsterStageSizing>(MonsterStageSizingAuthoring.PolicyPath);
                var bound = sizing.Forms.Select(form => AssetDatabase.GetAssetPath(form.Monster))
                    .ToHashSet(StringComparer.Ordinal);
                addedGuids = addedPaths.Where(path => !bound.Contains(path)).Select(AssetDatabase.AssetPathToGUID).ToArray();
            }
            var prior = new HashSet<string>(AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Definitions.TrimEnd('/') })
                .Except(addedGuids, StringComparer.Ordinal), StringComparer.Ordinal);
            var atlasTargets = RosterAtlasTargets(families, originalIds, additionsAtlas, overflowAtlas);
            var createdAtlases = atlasTargets.Where(target => !File.Exists(target.Path)).Select(target => target.Path).ToArray();
            if (createdAtlases.Any(path => path == ExpansionAtlas || File.Exists(path + ".meta")))
                throw new InvalidOperationException("Preserve the primary atlas and any existing atlas metadata.");
            string archive = Path.Combine(JourneySavePaths.DirectoryPath, "roster-presentation-" + Guid.NewGuid().ToString("N"));
            var archived = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string path in catalogPaths.Concat(new[] { MonsterStageSizingAuthoring.PolicyPath })
                .Concat(atlasTargets.Select(target => target.Path).Except(createdAtlases, StringComparer.Ordinal))
                .Concat(coursePaths ?? Array.Empty<string>()))
                Archive(path, archive, archived);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var modified = new HashSet<string>(StringComparer.Ordinal);
                var admission = new Admission { Manifest = new Manifest { families = families } };
                RefreshBoundsAndSizing(admission, archive, archived, modified, RosterPresentationPaths);
                for (int i = 0; i < catalogPaths.Length; i++)
                    BindWorldRosterCatalog(catalogPaths[i], prior, addedGuids, i == 2 ? 1 : 4);
                foreach (var target in atlasTargets)
                {
                    if (createdAtlases.Contains(target.Path))
                    {
                        var atlas = Object.Instantiate(AssetDatabase.LoadAssetAtPath<SpriteAtlas>(ExpansionAtlas));
                        atlas.Remove(atlas.GetPackables());
                        AssetDatabase.CreateAsset(atlas, target.Path);
                    }
                    BindWorldRosterAtlas(target.Path, target.Sprites, forcePack: target.Path == ExpansionAtlas && additionsAtlas != ExpansionAtlas);
                }
                authorCourses?.Invoke();
                Debug.Log("WORLD_ROSTER_PRESENTATION_BOUND " + selection + "; families=" + families.Length + "; forms=" + families.Sum(family => family.stageCount));
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                foreach (string path in createdAtlases.Where(File.Exists)) AssetDatabase.DeleteAsset(path);
                string before = Path.Combine(archive, "before") + Path.DirectorySeparatorChar;
                foreach (string file in archived.Keys) File.Copy(file, file.Substring(before.Length), true);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                throw;
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
        }

        private static (string Path, Sprite[] Sprites)[] RosterAtlasTargets(Family[] families, string[] originalIds,
            string additionsAtlas, string overflowAtlas)
        {
            Sprite[] Sprites(IEnumerable<Family> values) => values.SelectMany(family => family.stages).Select(stage => Resolve(stage.front)).ToArray();
            if (additionsAtlas == ExpansionAtlas) return new[] { (ExpansionAtlas, Sprites(families)) };

            var original = (ExpansionAtlas, Sprites(families.Where(family => originalIds.Contains(family.id))));
            var additions = Sprites(families.Where(family => !originalIds.Contains(family.id)));
            if (overflowAtlas == null) return new[] { original, (additionsAtlas, additions) };

            const int maxFormsPerExpansion = 100;
            var secondary = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(additionsAtlas);
            if (secondary == null) throw new InvalidOperationException("The second expansion atlas must already exist.");
            var overflow = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(overflowAtlas);
            var secondaryPackables = secondary.GetPackables();
            var overflowPackables = overflow == null ? Array.Empty<Object>() : overflow.GetPackables();
            var packed = new HashSet<Object>(secondaryPackables.Concat(overflowPackables));
            var missing = additions.Where(sprite => !packed.Contains(sprite)).ToArray();
            int available = Math.Max(0, maxFormsPerExpansion - secondaryPackables.Length);
            var targets = new List<(string Path, Sprite[] Sprites)> { original };
            if (available > 0 && missing.Length > 0) targets.Add((additionsAtlas, missing.Take(available).ToArray()));
            if (missing.Length > available) targets.Add((overflowAtlas, missing.Skip(available).ToArray()));
            if (overflowPackables.Length + Math.Max(0, missing.Length - available) > maxFormsPerExpansion)
                throw new InvalidOperationException("The third expansion atlas has no room for all selected forms.");
            return targets.ToArray();
        }

        private static void BindWorldRosterCatalog(string path, HashSet<string> prior, string[] added, int expectedOwners)
        {
            const string arrays = @"(?m)^(?<header>  (_monsterCatalog|_catalog|_monsters):(?<eol>\r?\n))(?<rows>(?:  - [^\r\n]+\r?\n)+)";
            const string row = @"(?m)^  - \{fileID: (?:11400000, guid: (?<guid>[a-f0-9]{32}), type: 2|0)\}\r?\n";
            var complete = new HashSet<string>(prior, StringComparer.Ordinal);
            complete.UnionWith(added);
            int owners = 0;
            string before = File.ReadAllText(path);
            string updated = Regex.Replace(before, arrays, catalog =>
            {
                string content = catalog.Groups["rows"].Value;
                var entries = Regex.Matches(content, row).Cast<Match>().ToArray();
                if (entries.Length == complete.Count && entries.Sum(entry => entry.Length) == content.Length &&
                    complete.SetEquals(entries.Select(entry => entry.Groups["guid"].Value)))
                {
                    owners++;
                    return catalog.Value;
                }
                if (entries.Length < prior.Count || !prior.SetEquals(entries.Take(prior.Count).Select(entry => entry.Groups["guid"].Value)))
                    return catalog.Value;
                if (entries.Sum(entry => entry.Length) != content.Length ||
                    (entries.Length != prior.Count && (entries.Length != prior.Count + added.Length ||
                    entries.Skip(prior.Count).Where((entry, i) => entry.Groups["guid"].Success && entry.Groups["guid"].Value != added[i]).Any())))
                    throw new InvalidOperationException("The shared monster catalog has unexpected additions: " + path);

                owners++;
                var lastOriginal = entries[prior.Count - 1];
                string prefix = content.Substring(0, lastOriginal.Index + lastOriginal.Length);
                string eol = catalog.Groups["eol"].Value;
                return catalog.Groups["header"].Value + prefix +
                    string.Concat(added.Select(guid => "  - {fileID: 11400000, guid: " + guid + ", type: 2}" + eol));
            });
            if (owners != expectedOwners) throw new InvalidOperationException("The expected shared monster catalogs are missing: " + path);
            if (updated == before) return;
            File.WriteAllText(path, updated, Utf8);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }

        private static void BindWorldRosterAtlas(string path, IEnumerable<Sprite> sprites, bool forcePack = false)
        {
            if (forcePack)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
            if (atlas == null) throw new InvalidOperationException("The shared expansion monster atlas is missing.");
            var packables = new HashSet<Object>(atlas.GetPackables());
            var missing = sprites.Where(sprite => !packables.Contains(sprite)).Cast<Object>().ToArray();
            string yaml = File.ReadAllText(path);
            string packableRows = Regex.Match(yaml, @"(?m)^    packables:\r?\n(?:    - [^\r\n]+\r?\n)+").Value;
            string packedRows = Regex.Match(yaml, @"(?m)^  m_PackedSprites:\r?\n(?:  - [^\r\n]+\r?\n)+").Value;
            var authored = ReferencePattern.Matches(packableRows).Cast<Match>().Select(match => match.Value).ToArray();
            var packed = ReferencePattern.Matches(packedRows).Cast<Match>().Select(match => match.Value).ToArray();
            if (!forcePack && missing.Length == 0 && authored.Length == packables.Count && packed.Length == authored.Length &&
                new HashSet<string>(packed, StringComparer.Ordinal).SetEquals(authored)) return;

            if (missing.Length != 0) atlas.Add(missing);
            EditorUtility.SetDirty(atlas);
            AssetDatabase.SaveAssetIfDirty(atlas);
            SpriteAtlasUtility.PackAtlases(new[] { atlas }, EditorUserBuildSettings.activeBuildTarget);
            AssetDatabase.SaveAssetIfDirty(atlas);
        }
    }
}
