using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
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
        private const string ExpansionAtlas = AtlasRoot + "element-expansion-01.spriteatlas";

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

        private static void BindWorldRosterPresentation(MapElement element, string[] ids, string originalId, string[] names,
            string additionsAtlas = ExpansionAtlas)
        {
            RequireClosedBatch();
            const string definitions = Root + "Data/Adventure/Monsters/";
            var families = new List<Family>();
            for (int index = 0; index < ids.Length; index++)
            {
                string id = ids[index], path = definitions + id + ".asset";
                var definition = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(path);
                if (definition == null || definition.Id != id || definition.DisplayName != names[index] ||
                    definition.IsRetired || definition.Element != element ||
                    definition.GetEvolutionStage(MonsterGrowth.MaxLevel) != MonsterGrowth.MaxEvolutionStage)
                    throw new InvalidOperationException("Import the prepared " + element + " monster definition: " + id);
                var stages = new List<Stage>();
                for (int stage = 1; stage <= MonsterGrowth.MaxEvolutionStage; stage++)
                {
                    var sprite = definition.GetFrontForStage(stage);
                    string art = ArtRoot + id + "/stage_" + stage + "/front.png";
                    if (sprite == null || AssetDatabase.GetAssetPath(sprite) != art || sprite.rect.size != new Vector2(768, 1024) ||
                        definition.GetBackForStage(stage) != sprite ||
                        !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long localId))
                        throw new InvalidOperationException("Import the prepared canonical sprite: " + art);
                    var source = new Source { path = art, guid = guid, fileId = localId };
                    stages.Add(new Stage { stage = stage, front = source, back = source });
                }
                families.Add(new Family { id = id, definitionPath = path, stageCount = stages.Count, stages = stages.ToArray() });
            }

            string[] catalogPaths = { Root + "Scenes/Home/Home.unity", Root + "Scenes/World Map/World Map.unity", Root + "Scenes/Battle/Battle.unity" };
            var presentations = catalogPaths.Concat(new[] {
                Root + "Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab",
                Root + "Prefabs/UI/Components/AevarethGildedMonsterCard.prefab"
            }).ToArray();
            string[] addedPaths = families.Where(family => family.id != originalId).Select(family => family.definitionPath).ToArray();
            string[] addedGuids = addedPaths.Select(path => AssetDatabase.AssetPathToGUID(path)).ToArray();
            if (addedGuids.Distinct(StringComparer.Ordinal).Count() != addedGuids.Length ||
                addedGuids.Where((guid, i) => string.IsNullOrEmpty(guid) || guid.Length != 32 ||
                    AssetDatabase.GUIDToAssetPath(guid) != addedPaths[i]).Any())
                throw new InvalidOperationException("The new " + element + " definitions need distinct imported asset GUIDs.");
            var prior = new HashSet<string>(AssetDatabase.FindAssets("t:MonsterDefinition", new[] { definitions.TrimEnd('/') })
                .Except(addedGuids, StringComparer.Ordinal), StringComparer.Ordinal);
            string archive = Path.Combine(JourneySavePaths.DirectoryPath, element.ToString().ToLowerInvariant() + "-presentation-" + Guid.NewGuid().ToString("N"));
            var archived = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string path in catalogPaths.Concat(new[] { MonsterStageSizingAuthoring.PolicyPath, ExpansionAtlas }))
                Archive(path, archive, archived);
            bool splitAtlas = additionsAtlas != ExpansionAtlas;
            bool createAtlas = splitAtlas && !File.Exists(additionsAtlas);
            if (createAtlas && File.Exists(additionsAtlas + ".meta"))
                throw new InvalidOperationException("Preserve the existing atlas metadata: " + additionsAtlas);
            if (splitAtlas && !createAtlas) Archive(additionsAtlas, archive, archived);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var modified = new HashSet<string>(StringComparer.Ordinal);
                var admission = new Admission { Manifest = new Manifest { families = families.ToArray() } };
                RefreshBoundsAndSizing(admission, archive, archived, modified, presentations);
                for (int i = 0; i < catalogPaths.Length; i++)
                    BindWorldRosterCatalog(catalogPaths[i], prior, addedGuids, i == 2 ? 1 : 4);
                if (splitAtlas)
                {
                    BindWorldRosterAtlas(ExpansionAtlas, families.Where(family => family.id == originalId), forcePack: true);
                    if (createAtlas)
                    {
                        var atlas = Object.Instantiate(AssetDatabase.LoadAssetAtPath<SpriteAtlas>(ExpansionAtlas));
                        atlas.Remove(atlas.GetPackables());
                        AssetDatabase.CreateAsset(atlas, additionsAtlas);
                    }
                    BindWorldRosterAtlas(additionsAtlas, families.Where(family => family.id != originalId));
                }
                else BindWorldRosterAtlas(ExpansionAtlas, families);
                Debug.Log("WORLD_ROSTER_PRESENTATION_BOUND element=" + element + "; families=" + families.Count + "; forms=" + families.Sum(family => family.stageCount));
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (createAtlas && File.Exists(additionsAtlas)) AssetDatabase.DeleteAsset(additionsAtlas);
                string before = Path.Combine(archive, "before") + Path.DirectorySeparatorChar;
                foreach (string file in archived.Keys) File.Copy(file, file.Substring(before.Length), true);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                throw;
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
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

        private static void BindWorldRosterAtlas(string path, IEnumerable<Family> families, bool forcePack = false)
        {
            if (forcePack)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
            if (atlas == null) throw new InvalidOperationException("The shared expansion monster atlas is missing.");
            var packables = new HashSet<Object>(atlas.GetPackables());
            var missing = families.SelectMany(family => family.stages).Select(stage => (Object)Resolve(stage.front))
                .Where(sprite => !packables.Contains(sprite)).ToArray();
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
