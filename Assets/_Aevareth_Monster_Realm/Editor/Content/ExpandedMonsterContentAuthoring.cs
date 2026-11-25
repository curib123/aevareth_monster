using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicit, guarded admission of the separately produced monster sprites.</summary>
    public static class ExpandedMonsterContentAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string ManifestPath = Root + "/Art/Monsters/manifest.json";
        private static readonly string[] ScenePaths = { Root + "/Scenes/Home/Home.unity", Root + "/Scenes/World Map/World Map.unity", Root + "/Scenes/Battle/Battle.unity" };
        private static readonly string[] Rare = { "mosswhisp", "tidepup", "cindrake", "zephyrlynx", "voltusk", "frostling", "aurapaca", "umbracat", "venomink", "somnibun" };
        private static readonly string[] Legendary = { "kodorei", "selendra", "fengyra", "garuvia", "raijun", "skadyr", "simuriel", "sphyris", "naginara", "quetzelle" };
        private static readonly string[] Guardians = { "oakwarden", "abysswarden", "emberwarden", "galewarden", "stormwarden", "glacierwarden", "dawnwarden", "duskwarden", "thornwarden", "mindwarden" };
        private static readonly string[] Elements = { "land", "water", "fire", "air", "electric", "ice", "light", "dark", "poison", "psychic" };
        private static readonly string[] RareSubjects = {
            "a gentle woodland wisp with mossy details", "a cheerful sea-otter pup with turquoise fin ears and pearl shell ornaments",
            "a playful fox-dragon cub with ember mane and ruby hornlets", "a playful cloud-feathered lynx cub with pale teal winglike ears",
            "a cheerful wild boar piglet with golden lightning quills and violet spark markings", "a little arctic hare with crystalline ice ears and soft pale blue fur",
            "a baby alpaca with a warm luminous golden fleece and tiny radiant halo", "a tiny dusky cat with crescent ear tufts and a star-speckled dark violet tail",
            "a curious little marten with amethyst fur, orchid petals and gently glowing purple markings", "a dreamy little rabbit with lilac fur, floating star-shaped crystals and a crescent forehead mark" };
        private static readonly string[] LegendarySubjects = {
            "a tiny woodland spirit deer inspired by Japanese kodama folklore, with bark markings and pale sakura blossoms",
            "a mystical seal pup inspired by Celtic selkie folklore, wearing moonlit silver wave motifs",
            "a young vermilion phoenix inspired by Chinese fenghuang folklore, with an elegant fire-feather crest",
            "a noble golden skybird inspired by South Asian garuda folklore, with flowing white plumage",
            "a young thunder-beast inspired by Japanese raiju folklore, a little wolf with sapphire lightning tufts",
            "a young winter elk inspired by Norse winter folklore, with translucent antlers and silver frost",
            "a young resplendent ivory and gold bird inspired by Persian simurgh folklore, with gentle eyes",
            "a young lion-winged sphinx inspired by ancient Greek folklore, with midnight wings and starlit accents",
            "a young mythical serpent inspired by South Asian naga folklore, with jewel scales and a gentle dragonlike face",
            "a young feathered serpent inspired by Mesoamerican quetzalcoatl folklore, with iridescent turquoise plumage" };
        private static readonly string[] GuardianSubjects = {
            "a noble forest guardian cub with living oakwood armor and a luminous emerald acorn crest",
            "a noble armored sea turtle with a sapphire shell and coral crown", "a proud lion cub with obsidian mane, glowing magma armor and crown",
            "a noble gryphon cub with storm-white feather armor and a turquoise crest", "an armored ram with luminous golden lightning horns and a cobalt mane",
            "a polar bear cub in sapphire ice crystal armor with a snowflake crown", "a white lion cub with ivory and golden sun armor and a radiant mane",
            "a noble dark wolf pup with obsidian-silver armor and luminous violet eyes", "an armored horned lizard with amethyst crystals and an ornate violet thorn crest",
            "a noble owl with crystal-lilac armor, luminous third-eye motif and floating runic feathers" };

        private sealed class Family
        {
            public string Id, Name, Subject, ElementName;
            public MapElement Element;
            public MonsterType Type;
            public Sprite[] Front = new Sprite[5], Back = new Sprite[5];
            public MonsterDefinition Reference;
            public string DefinitionPath => Root + "/Data/Adventure/Monsters/" + Id + ".asset";
            public string SpritePath(int stage, bool front) => Root + "/Art/Monsters/" + Id + "/stage_" + stage + "/" + (front ? "front" : "back") + ".png";
        }
        [Serializable] private sealed class ManifestEntry
        {
            public string id, name, element, type, identitySource;
            public int finalStage;
            public bool ready;
            public ManifestStage[] stages;
        }
        [Serializable] private sealed class ManifestStage
        {
            public int stage, evolvesTo;
            public string name, title;
            public ManifestSprites assets;
            public bool ready, isFinal;
        }
        [Serializable] private sealed class ManifestSprites { public string front, back; }
        private sealed class CatalogBinding { public Component Owner; public string Field; }

        [MenuItem("Tools/Aevareth/Project/Keep Only Titania Lucifer And Poseidon")]
        public static void RestrictMonsterRoster()
        {
            Guard();
            var definitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).ToArray();
            var removed = definitions.Where(monster => monster.Type == MonsterType.AncientGuardian ||
                monster.Type == MonsterType.Legendary && monster.Id != "kodorei" && monster.Id != "sphyris" && monster.Id != "selendra").ToArray();
            if (removed.Length != 17 || definitions.Any(monster => monster == null || EditorUtility.IsDirty(monster)))
                throw new InvalidOperationException("The existing clean monster definitions are required before restricting the roster.");
            var removedGuids = removed.Select(monster => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(monster))).ToArray();
            var active = definitions.Except(removed).ToDictionary(monster => monster.Id, StringComparer.Ordinal);
            string[] maps = ElementalWorldContent.WorldIds.Select(id => Root + "/Data/Adventure/Maps/" + id + ".asset").ToArray();
            var snapshots = ScenePaths.Concat(maps).ToDictionary(path => path, File.ReadAllBytes);
            string backup = BackupDirectory("restricted-roster");
            File.WriteAllLines(Path.Combine(backup, "paths.txt"), snapshots.Keys);
            int index = 0;
            foreach (var snapshot in snapshots) File.WriteAllBytes(Path.Combine(backup, (index++).ToString("D3")), snapshot.Value);
            try
            {
                foreach (string path in ScenePaths)
                {
                    var scene = EditorSceneManager.OpenPreviewScene(path);
                    try
                    {
                        foreach (var owner in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Component>(true)))
                        {
                            if (owner == null) continue;
                            string field = CatalogField(owner);
                            if (field == null) continue;
                            var array = new SerializedObject(owner).FindProperty(field);
                            if (array == null || !array.isArray || array.arraySize == 0) continue;
                            var entries = Enumerable.Range(0, array.arraySize)
                                .Select(i => array.GetArrayElementAtIndex(i).objectReferenceValue as MonsterDefinition).ToArray();
                            if (entries.Any(monster => monster == null || !definitions.Contains(monster)) ||
                                entries.Distinct().Count() != entries.Length ||
                                active.Values.Except(entries).Any(monster => monster.Type != MonsterType.Legendary))
                                throw new InvalidOperationException("Unexpected saved monster catalog: " + path + "/" + field);
                        }
                    }
                    finally { EditorSceneManager.ClosePreviewScene(scene); }
                    string before = File.ReadAllText(path);
                    string after = Regex.Replace(before, @"(?m)^  - \{fileID: 11400000, guid: (?:" +
                        string.Join("|", removedGuids) + @"), type: 2\}\r?\n", string.Empty);
                    after = Regex.Replace(after, @"(?m)^  (_monsterCatalog|_catalog|_monsters):\r?\n(?:  - \{[^\r\n]+\}\r?\n)+", catalog =>
                    {
                        string value = catalog.Value;
                        string newline = value.Contains("\r\n") ? "\r\n" : "\n";
                        foreach (var monster in active.Values)
                        {
                            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(monster));
                            if (!value.Contains(guid)) value += "  - {fileID: 11400000, guid: " + guid + ", type: 2}" + newline;
                        }
                        return value;
                    });
                    if (removedGuids.Any(after.Contains)) throw new InvalidOperationException("An unexpected monster binding remains in " + path);
                    WriteRosterAsset(path, new UTF8Encoding(false).GetBytes(after));
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                }
                foreach (string path in maps)
                {
                    var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(path);
                    if (map == null || EditorUtility.IsDirty(map) || map.EncounterPool.Length != 5 ||
                        map.EncounterPool[4] == null || map.EncounterPool[4].Type != MonsterType.Common)
                        throw new InvalidOperationException("The existing clean world and original Common boss are required: " + path);
                    string replacementGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(map.EncounterPool[4]));
                    var legendary = active.Values.SingleOrDefault(monster => monster.Type == MonsterType.Legendary && monster.Element == map.Element);
                    string before = File.ReadAllText(path);
                    string after = Regex.Replace(before, @"(?ms)^  - Id: ([^\r\n]+)\r?\n.*?(?=^  - Id:|\z)", block =>
                    {
                        string value = block.Value;
                        var node = map.Nodes.Single(item => item.Id == block.Groups[1].Value);
                        if (legendary != null && node.Id == PlatformerWorldEncounterAuthoring.SecretLocationId(map.Id) && node.Trigger == NodeTrigger.None)
                        {
                            if (node.IsStory || node.WildPool.Length != 0 || node.TrainerMonster != null)
                                throw new InvalidOperationException("The preserved Legendary refuge has unexpected replacement content: " + map.Id);
                            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(legendary));
                            return value.Replace("    Trigger: 0", "    Trigger: 3").Replace("    Legendary: 0", "    Legendary: 1")
                                .Replace("    WildPool: []", "    WildPool:" + (value.Contains("\r\n") ? "\r\n" : "\n") +
                                    "    - {fileID: 11400000, guid: " + guid + ", type: 2}");
                        }
                        var references = removedGuids.Where(value.Contains).ToArray();
                        if (references.Length == 0) return value;
                        if (node.Id == "guardian" && references.Length == 1 && removed.Contains(node.TrainerMonster))
                            return value.Replace(references[0], replacementGuid);
                        if (node.Trigger != NodeTrigger.Wild || node.IsStory || !node.Legendary ||
                            node.WildPool.Length != 1 || !removed.Contains(node.WildPool[0]))
                            throw new InvalidOperationException("Unexpected encounter references a removed monster: " + map.Id + "/" + node.Id);
                        value = value.Replace("    Trigger: 3", "    Trigger: 0").Replace("    Legendary: 1", "    Legendary: 0");
                        return Regex.Replace(value, @"(?m)^    WildPool:\r?\n    - [^\r\n]+", "    WildPool: []");
                    });
                    if (removedGuids.Any(after.Contains)) throw new InvalidOperationException("A removed monster remains in " + path);
                    WriteRosterAsset(path, new UTF8Encoding(false).GetBytes(after));
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                }
                Debug.Log("Restricted the active roster to " + active.Count + " families; kept Titania, Lucifer, Poseidon, artwork, definitions and saved IDs. Recovery snapshot: " + backup);
            }
            catch
            {
                foreach (var snapshot in snapshots)
                    if (!File.ReadAllBytes(snapshot.Key).SequenceEqual(snapshot.Value)) WriteRosterAsset(snapshot.Key, snapshot.Value);
                foreach (string path in snapshots.Keys) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                throw;
            }
            void WriteRosterAsset(string path, byte[] bytes)
            {
                string temporary = Path.Combine(backup, Guid.NewGuid().ToString("N"));
                File.WriteAllBytes(temporary, bytes);
                File.Replace(temporary, path, null);
            }
        }

        [MenuItem("Tools/Aevareth/Project/Import Expanded Monster Sprites")]
        public static void ImportExpandedMonsterSprites()
        {
            Guard();
            var families = LoadFamilies();
            ValidateNoExistingDefinitions(families);
            ValidatePngs(families);
            var paths = SpritePaths(families).ToArray();
            var importers = paths.Select(path => AssetImporter.GetAtPath(path) as TextureImporter).ToArray();
            if (importers.Any(item => item == null))
                throw new InvalidOperationException("All 300 PNG files must already be present in Assets and recognized by Unity before sprite authoring.");
            var guids = paths.Select(AssetDatabase.AssetPathToGUID).ToArray();
            if (guids.Any(string.IsNullOrEmpty) || guids.Distinct(StringComparer.Ordinal).Count() != paths.Length ||
                guids.Where((guid, i) => AssetDatabase.GUIDToAssetPath(guid) != paths[i]).Any())
                throw new InvalidOperationException("Every PNG must have its own existing Unity GUID.");
            ValidateImportDependencies(paths.Where((path, i) => RequiresIdentityChange(importers[i].textureType, importers[i].spriteImportMode)).ToArray());
            var metadata = paths.Select(path => File.ReadAllBytes(path + ".meta")).ToArray();
            string backup = BackupDirectory("sprite-import");
            for (int i = 0; i < paths.Length; i++) File.WriteAllBytes(Path.Combine(backup, i.ToString("D3") + ".meta"), metadata[i]);
            File.WriteAllLines(Path.Combine(backup, "paths.txt"), paths);
            try
            {
                for (int i = 0; i < importers.Length; i++)
                {
                    var importer = importers[i];
                    if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                        !importer.alphaIsTransparency || importer.mipmapEnabled || !importer.sRGBTexture || importer.maxTextureSize < 2048 || importer.isReadable ||
                        !Mathf.Approximately(importer.spritePixelsPerUnit, 100) || importer.filterMode != FilterMode.Bilinear || importer.wrapMode != TextureWrapMode.Clamp)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.alphaIsTransparency = true;
                        importer.mipmapEnabled = false;
                        importer.sRGBTexture = true;
                        importer.maxTextureSize = Math.Max(2048, importer.maxTextureSize);
                        importer.isReadable = false;
                        importer.spritePixelsPerUnit = 100;
                        importer.filterMode = FilterMode.Bilinear;
                        importer.wrapMode = TextureWrapMode.Clamp;
                        importer.SaveAndReimport();
                    }
                    if (AssetDatabase.AssetPathToGUID(paths[i]) != guids[i] || AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]) == null)
                        throw new InvalidOperationException("Sprite import changed a GUID or failed: " + paths[i]);
                }
            }
            catch
            {
                for (int i = 0; i < paths.Length; i++) File.WriteAllBytes(paths[i] + ".meta", metadata[i]);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.LogError("Sprite import rolled back. Metadata backup: " + backup);
                throw;
            }
            Debug.Log("Imported 300 new monster sprites without replacing PNGs or GUIDs. Metadata backup: " + backup);
        }

        [MenuItem("Tools/Aevareth/Project/Register Expanded Monster Families")]
        public static void RegisterExpandedMonsterFamilies()
        {
            Guard();
            var families = LoadFamilies();
            ValidateNoExistingDefinitions(families);
            ValidatePngs(families);
            var production = ElementalWorldContent.ReadProductionMonsters();
            if (production.Length != 50 || production.Any(item => ElementalWorldContent.ProductionType(item) != MonsterType.Common))
                throw new InvalidOperationException("Registration requires the untouched fifty-Common production manifest; refuse partial or previous registration.");
            var originals = production.ToDictionary(item => item.id,
                item => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/" + item.id + ".asset"), StringComparer.Ordinal);
            if (originals.Any(item => item.Value == null || item.Value.Type != MonsterType.Common || item.Value.Id != item.Key) ||
                originals.Values.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != 50)
                throw new InvalidOperationException("The existing fifty Common definitions are missing or inconsistent.");
            var species = ElementalWorldContent.SpeciesByElement(production);
            var guids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var family in families)
            {
                family.Reference = originals[species[(int)family.Element][0]];
                if (family.Reference.Element != family.Element || !IsUsableProgression(family.Reference.SkillProgression))
                    throw new InvalidOperationException("The same-element Common tuning reference is incomplete: " + family.Id);
                for (int stage = 1; stage <= 5; stage++)
                {
                    family.Front[stage - 1] = RequireImportedSprite(family.SpritePath(stage, true), guids);
                    family.Back[stage - 1] = RequireImportedSprite(family.SpritePath(stage, false), guids);
                }
            }
            var usedProgressions = CommonProgressions(originals.Values);
            var progressions = families.ToDictionary(family => family.Id,
                family => CreateUniqueProgression(family.Reference.SkillProgression, usedProgressions), StringComparer.Ordinal);
            string manifest = File.ReadAllText(ManifestPath, Encoding.UTF8);
            string updatedManifest = AppendManifest(manifest, families);
            var shop = CommerceCatalog.Load();
            if (shop == null || !shop.IsValid || shop.MonsterPrice <= 0 || shop.MonsterPrice > int.MaxValue / 2)
                throw new InvalidOperationException("The existing monster shop price is invalid.");
            var sceneStates = new List<(Scene scene, bool opened)>();
            var created = new List<(string path, string guid)>();
            byte[] manifestBackup = File.ReadAllBytes(ManifestPath);
            var sceneBackups = ScenePaths.ToDictionary(path => path, File.ReadAllBytes, StringComparer.Ordinal);
            var prefabBackups = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            string backup = null;
            try
            {
                var bindings = new List<CatalogBinding>();
                foreach (string path in ScenePaths)
                {
                    Scene scene = SceneManager.GetSceneByPath(path);
                    bool opened = !scene.IsValid() || !scene.isLoaded;
                    if (!opened) throw new InvalidOperationException("Close the target scene before running this batch registration: " + path);
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    sceneStates.Add((scene, opened));
                    var sceneBindings = FindSceneBindings(scene, originals).ToArray();
                    ValidateSceneOwners(path, sceneBindings);
                    bindings.AddRange(sceneBindings);
                }
                if (bindings.Count < 9) throw new InvalidOperationException("One or more expected scene catalog owners are missing.");
                // Discover and validate only prefab owners with an already-populated catalog.
                var prefabPaths = FindPrefabCatalogs(originals);
                foreach (string path in prefabPaths) prefabBackups.Add(path, File.ReadAllBytes(path));
                backup = BackupDirectory("family-registration");
                File.WriteAllBytes(Path.Combine(backup, "manifest.json"), manifestBackup);
                for (int i = 0; i < ScenePaths.Length; i++) File.WriteAllBytes(Path.Combine(backup, "scene-" + i + ".unity"), sceneBackups[ScenePaths[i]]);
                File.WriteAllLines(Path.Combine(backup, "scene-paths.txt"), ScenePaths);
                for (int i = 0; i < prefabPaths.Length; i++) File.WriteAllBytes(Path.Combine(backup, "prefab-" + i + ".prefab"), prefabBackups[prefabPaths[i]]);
                File.WriteAllLines(Path.Combine(backup, "prefab-paths.txt"), prefabPaths);
                string journal = Path.Combine(backup, "created-assets.txt");
                File.WriteAllText(journal, string.Empty);
                var definitions = new List<MonsterDefinition>();
                foreach (var family in families)
                {
                    var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
                    monster.Id = family.Id; monster.DisplayName = family.Name; monster.Element = family.Element; monster.Type = family.Type;
                    monster.FamilyDescription = FamilyDescription(family);
                    monster.Front = family.Front[0]; monster.Back = family.Back[0];
                    monster.EvolutionFront = family.Front; monster.EvolutionBack = family.Back;
                    monster.MaxHp = family.Reference.MaxHp; monster.Attack = family.Reference.Attack;
                    monster.Defence = family.Reference.Defence; monster.CritPercent = family.Reference.CritPercent;
                    monster.Passive = family.Reference.Passive; monster.SkillProgression = progressions[family.Id];
                    monster.Rarity = family.Type == MonsterType.Rare ? 1 : 2;
                    monster.AcquisitionMethods = family.Type == MonsterType.Rare
                        ? (family.Element == MapElement.Grass ? MonsterAcquisitionMethods.Shop : MonsterAcquisitionMethods.Legacy)
                        : family.Type == MonsterType.Legendary ? MonsterAcquisitionMethods.SecretEncounter : MonsterAcquisitionMethods.GuardianVictory;
                    monster.ShopPriceOverride = family.Type == MonsterType.Rare ? shop.MonsterPrice * 2 : 0;
                    monster.EncounterLevelOverride = family.Type == MonsterType.Legendary ? 1 : 0;
                    monster.AcquiredLevelOverride = 1;
                    monster.LockedEvolutionStage = family.Type == MonsterType.AncientGuardian ? 5 : 0;
                    AssetDatabase.CreateAsset(monster, family.DefinitionPath);
                    string guid = AssetDatabase.AssetPathToGUID(family.DefinitionPath);
                    if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Could not create " + family.DefinitionPath);
                    created.Add((family.DefinitionPath, guid)); definitions.Add(monster);
                    File.AppendAllText(journal, family.DefinitionPath + "|" + guid + Environment.NewLine);
                }
                foreach (string path in prefabPaths) AppendPrefabCatalogs(path, originals, definitions);
                foreach (var binding in bindings) AppendCatalog(binding.Owner, binding.Field, definitions);
                foreach (var state in sceneStates)
                {
                    EditorSceneManager.MarkSceneDirty(state.scene);
                    if (!EditorSceneManager.SaveScene(state.scene)) throw new InvalidOperationException("Could not save " + state.scene.path);
                }
                File.WriteAllText(ManifestPath, updatedManifest, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(ManifestPath, ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.SaveAssets();
            }
            catch
            {
                foreach (var state in sceneStates.AsEnumerable().Reverse())
                    if (state.opened && state.scene.IsValid() && state.scene.isLoaded) EditorSceneManager.CloseScene(state.scene, true);
                sceneStates.Clear();
                if (backup != null)
                {
                    foreach (var pair in sceneBackups) File.WriteAllBytes(pair.Key, pair.Value);
                    foreach (var pair in prefabBackups) File.WriteAllBytes(pair.Key, pair.Value);
                    File.WriteAllBytes(ManifestPath, manifestBackup);
                    foreach (var item in created)
                        if (AssetDatabase.AssetPathToGUID(item.path) == item.guid) AssetDatabase.DeleteAsset(item.path);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    Debug.LogError("Expanded monster registration rolled back; recovery snapshot: " + backup);
                }
                throw;
            }
            finally
            {
                foreach (var state in sceneStates.AsEnumerable().Reverse())
                    if (state.opened && state.scene.IsValid() && state.scene.isLoaded) EditorSceneManager.CloseScene(state.scene, true);
            }
            Debug.Log("Registered 30 new monster families in the existing catalog owners. Recovery snapshot: " + backup);
        }

        [MenuItem("Tools/Aevareth/Project/Assign Expanded Monster Progressions")]
        public static void AssignExpandedMonsterProgressions()
        {
            Guard();
            var families = LoadFamilies();
            var production = ElementalWorldContent.ReadProductionMonsters();
            var common = production.Where(item => ElementalWorldContent.ProductionType(item) == MonsterType.Common).ToArray();
            if (production.Length != 80 || common.Length != 50 || families.Any(family =>
                production.Count(item => item.id == family.Id && ElementalWorldContent.ProductionType(item) == family.Type) != 1))
                throw new InvalidOperationException("The expected expanded manifest is required before assigning progressions.");
            var originals = common.ToDictionary(item => item.id,
                item => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/" + item.id + ".asset"), StringComparer.Ordinal);
            if (originals.Any(pair => pair.Value == null || pair.Value.Id != pair.Key || pair.Value.Type != MonsterType.Common))
                throw new InvalidOperationException("The Common monster definitions are missing or inconsistent.");
            var used = CommonProgressions(originals.Values);
            var species = ElementalWorldContent.SpeciesByElement(common);
            var changes = new List<(MonsterDefinition monster, string path, string guid, string[] progression)>();
            foreach (var family in families)
            {
                var reference = originals[species[(int)family.Element][0]];
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(family.DefinitionPath);
                if (monster == null || monster.Id != family.Id || monster.Element != family.Element || monster.Type != family.Type ||
                    monster.Passive != reference.Passive || monster.SkillProgression == null ||
                    !monster.SkillProgression.OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(reference.SkillProgression.OrderBy(id => id, StringComparer.Ordinal)) ||
                    monster.SkillProgression[0] != reference.SkillProgression[0])
                    throw new InvalidOperationException("The expanded definition no longer matches its inherited skills and passive: " + family.Id);
                RequireCleanProgressionTarget(monster);
                string guid = AssetDatabase.AssetPathToGUID(family.DefinitionPath);
                if (string.IsNullOrEmpty(guid) || AssetDatabase.GUIDToAssetPath(guid) != family.DefinitionPath)
                    throw new InvalidOperationException("The expanded definition has an invalid GUID: " + family.Id);
                changes.Add((monster, family.DefinitionPath, guid, CreateUniqueProgression(reference.SkillProgression, used)));
            }
            string backup = BackupDirectory("expanded-progressions");
            for (int i = 0; i < changes.Count; i++) File.Copy(changes[i].path, Path.Combine(backup, i.ToString("D3") + ".asset"));
            File.WriteAllLines(Path.Combine(backup, "paths.txt"), changes.Select(change => change.path + "|" + change.guid));
            try
            {
                foreach (var change in changes)
                {
                    change.monster.SkillProgression = change.progression;
                    EditorUtility.SetDirty(change.monster);
                }
                foreach (var change in changes) AssetDatabase.SaveAssetIfDirty(change.monster);
                foreach (var change in changes)
                    if (AssetDatabase.AssetPathToGUID(change.path) != change.guid ||
                        !change.monster.SkillProgression.SequenceEqual(change.progression))
                        throw new InvalidOperationException("Could not preserve the expanded definition: " + change.path);
            }
            catch
            {
                for (int i = 0; i < changes.Count; i++) File.Copy(Path.Combine(backup, i.ToString("D3") + ".asset"), changes[i].path, true);
                foreach (var change in changes) EditorUtility.ClearDirty(change.monster);
                foreach (var change in changes) AssetDatabase.ImportAsset(change.path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                throw;
            }
            Debug.Log("Assigned distinct expanded monster progressions. Recovery snapshot: " + backup);
        }

        private static void RequireCleanProgressionTarget(MonsterDefinition monster)
        {
            if (EditorUtility.IsDirty(monster))
                throw new InvalidOperationException("Save or discard changes to the expanded definition before assigning progressions: " + monster.Id);
        }

        private static HashSet<string> CommonProgressions(IEnumerable<MonsterDefinition> monsters)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var monster in monsters)
            {
                if (EditorUtility.IsDirty(monster) || !IsUsableProgression(monster.SkillProgression))
                    throw new InvalidOperationException("The Common monster is dirty or its progression is incomplete: " + monster.Id);
                string key = string.Join(",", monster.SkillProgression);
                // Existing Common families own their authored progression templates until
                // a later explicit authoring pass replaces them with distinct variants.
                if (!used.Add(key) && BattleSkills.All.Count > 8)
                    throw new InvalidOperationException("Duplicate progression for " + monster.Id);
            }
            return used;
        }

        private static string[] CreateUniqueProgression(string[] inherited, HashSet<string> used)
        {
            if (!IsUsableProgression(inherited))
                throw new InvalidOperationException("Cannot derive a progression from incomplete skills.");
            if (inherited.Length < BattleSkills.All.Count)
            {
                // Current families intentionally retain their authored partial learnset. Do not invent
                // future slots just because the production catalog has grown since those assets were authored.
                used.Add(string.Join(",", inherited));
                return (string[])inherited.Clone();
            }
            // Later swaps retain the opening skill.
            for (int first = 8; first < inherited.Length; first++)
            {
                for (int second = first + 1; second < inherited.Length; second++)
                {
                    if (inherited[first] == inherited[second]) continue;
                    var result = (string[])inherited.Clone();
                    result[first] = inherited[second]; result[second] = inherited[first];
                    if (used.Add(string.Join(",", result))) return result;
                }
            }
            throw new InvalidOperationException("Could not create a distinct progression without changing the opening skill.");
        }

        private static bool IsUsableProgression(string[] progression)
        {
            return progression != null && progression.Length > 0 &&
                progression.All(id => BattleSkills.Find(id) != null) &&
                progression.Distinct(StringComparer.Ordinal).Count() == progression.Length;
        }

        private static void Guard()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Close Prefab Mode before authoring monster content.");
        }

        private static Family[] LoadFamilies()
        {
            if (Rare.Length != 10 || Legendary.Length != 10 || Guardians.Length != 10 || RareSubjects.Length != 10 || LegendarySubjects.Length != 10 || GuardianSubjects.Length != 10)
                throw new InvalidOperationException("The staged family definitions are incomplete.");
            var families = new List<Family>();
            for (int element = 0; element < Elements.Length; element++)
            {
                AddFamily(families, Rare[element], RareSubjects[element], (MapElement)element, MonsterType.Rare);
                AddFamily(families, Legendary[element], LegendarySubjects[element], (MapElement)element, MonsterType.Legendary);
                AddFamily(families, Guardians[element], GuardianSubjects[element], (MapElement)element, MonsterType.AncientGuardian);
            }
            if (families.Count != 30 || families.Select(family => family.Id).Distinct(StringComparer.Ordinal).Count() != 30)
                throw new InvalidOperationException("The staged family identities do not match all ten elements and three classifications.");
            return families.ToArray();
        }

        private static void AddFamily(List<Family> families, string id, string subject, MapElement element, MonsterType type)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(subject) || !Regex.IsMatch(id, "^[a-z0-9-]+$"))
                throw new InvalidOperationException("The reviewed identity or description is invalid: " + id);
            families.Add(new Family { Id = id, Name = char.ToUpperInvariant(id[0]) + id.Substring(1), Subject = subject,
                Element = element, ElementName = Elements[(int)element], Type = type });
        }

        private static void ValidateNoExistingDefinitions(IEnumerable<Family> families)
        {
            var ids = new HashSet<string>(families.Select(family => family.Id), StringComparer.Ordinal);
            var existing = AssetDatabase.FindAssets("t:MonsterDefinition").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).Where(monster => monster != null && ids.Contains(monster.Id)).ToArray();
            if (existing.Length != 0 || families.Any(family => File.Exists(family.DefinitionPath) || File.Exists(family.DefinitionPath + ".meta")))
                throw new InvalidOperationException("A new monster ID or definition path already exists; preserve it and resolve the partial state manually.");
            if (ElementalWorldContent.ReadProductionMonsters().Any(monster => ids.Contains(monster.id)))
                throw new InvalidOperationException("The manifest already contains a staged monster ID; refuse to overwrite it.");
        }

        private static IEnumerable<string> SpritePaths(IEnumerable<Family> families) => families.SelectMany(family =>
            Enumerable.Range(1, 5).SelectMany(stage => new[] { family.SpritePath(stage, true), family.SpritePath(stage, false) }));

        private static void ValidatePngs(IEnumerable<Family> families)
        {
            string[] paths = SpritePaths(families).ToArray();
            string missing = paths.FirstOrDefault(path => !File.Exists(path));
            if (missing != null) throw new InvalidOperationException("Missing produced sprite: " + missing);
            var hashes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var family in ElementalWorldContent.ReadProductionMonsters())
                for (int stage = 1; stage <= family.finalStage; stage++)
                    foreach (string view in new[] { "front", "back" })
                    {
                        string existing = Root + "/Art/Monsters/" + family.id + "/stage_" + stage + "/" + view + ".png";
                        if (!File.Exists(existing)) throw new InvalidOperationException("Existing monster artwork is missing: " + existing);
                        using (var hash = SHA256.Create()) using (var stream = File.OpenRead(existing))
                            hashes.Add(Convert.ToBase64String(hash.ComputeHash(stream)));
                    }
            foreach (string path in paths)
            {
                byte[] bytes = File.ReadAllBytes(path);
                byte[] png = { 137, 80, 78, 71, 13, 10, 26, 10 };
                if (bytes.Length < png.Length || !png.SequenceEqual(bytes.Take(png.Length)))
                    throw new InvalidOperationException("The produced sprite is not a valid PNG: " + path);
                using (var hash = SHA256.Create())
                    if (!hashes.Add(Convert.ToBase64String(hash.ComputeHash(bytes))))
                        throw new InvalidOperationException("Two new stage views have identical image files: " + path);
                var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!ImageConversion.LoadImage(image, bytes) || image.width != 1254 || image.height != 1254)
                        throw new InvalidOperationException("Each produced sprite must be a valid 1254x1254 PNG: " + path);
                    var pixels = image.GetPixels32(); bool transparent = false, visible = false;
                    int minX = image.width, minY = image.height, maxX = -1, maxY = -1;
                    for (int y = 0; y < image.height; y++) for (int x = 0; x < image.width; x++)
                    {
                        byte alpha = pixels[y * image.width + x].a;
                        if (alpha < 16) transparent = true;
                        if (alpha < 128) continue;
                        visible = true; minX = Math.Min(minX, x); minY = Math.Min(minY, y); maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y);
                    }
                    if (!transparent || !visible || minX < 4 || minY < 4 || maxX >= image.width - 4 || maxY >= image.height - 4)
                        throw new InvalidOperationException("Sprite must be transparent, visible and uncropped with a clear margin: " + path);
                }
                finally { Object.DestroyImmediate(image); }
            }
        }

        private static bool RequiresIdentityChange(TextureImporterType type, SpriteImportMode mode)
        {
            return type != TextureImporterType.Sprite || mode != SpriteImportMode.Single;
        }

        private static void ValidateImportDependencies(string[] changingTypes, string[] candidateAssets = null)
        {
            if (changingTypes.Length == 0) return;
            var changing = new HashSet<string>(changingTypes, StringComparer.Ordinal);
            foreach (string asset in candidateAssets ?? AssetDatabase.GetAllAssetPaths())
            {
                if ((!asset.StartsWith("Assets/", StringComparison.Ordinal) && !asset.StartsWith("Packages/", StringComparison.Ordinal)) ||
                    AssetDatabase.IsValidFolder(asset)) continue;
                string referenced = AssetDatabase.GetDependencies(asset, false)
                    .FirstOrDefault(dependency => dependency != asset && changing.Contains(dependency));
                if (referenced != null)
                    throw new InvalidOperationException("A staged texture already has serialized dependencies; do not change its import type or sprite mode: " + referenced + " referenced by " + asset);
            }
        }

        private static Sprite RequireImportedSprite(string path, HashSet<string> guids)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (importer == null || importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                !importer.alphaIsTransparency || sprite == null || string.IsNullOrEmpty(guid) ||
                AssetDatabase.GUIDToAssetPath(guid) != path || !guids.Add(guid))
                throw new InvalidOperationException("The produced front/back sprite must already be imported correctly with a unique GUID: " + path);
            return sprite;
        }

        private static IEnumerable<CatalogBinding> FindSceneBindings(Scene scene, Dictionary<string, MonsterDefinition> originals)
        {
            var roots = scene.GetRootGameObjects();
            var bindings = new List<CatalogBinding>();
            foreach (var component in roots.SelectMany(root => root.GetComponentsInChildren<Component>(true)))
            {
                if (component == null) continue;
                string field = CatalogField(component);
                if (field == null) continue;
                ValidateCatalog(component, field, originals);
                bindings.Add(new CatalogBinding { Owner = component, Field = field });
            }
            return bindings;
        }

        private static string[] FindPrefabCatalogs(Dictionary<string, MonsterDefinition> originals)
        {
            var result = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                foreach (var component in prefab.GetComponentsInChildren<Component>(true))
                {
                    if (component == null) continue;
                    string field = CatalogField(component); if (field == null) continue;
                    var property = new SerializedObject(component).FindProperty(field);
                    if (property != null && property.isArray && property.arraySize > 0)
                    { ValidateCatalog(component, field, originals); result.Add(path); }
                }
            }
            return result.Distinct(StringComparer.Ordinal).ToArray();
        }

        private static void ValidateSceneOwners(string path, CatalogBinding[] bindings)
        {
            Type[] expected = path == ScenePaths[0]
                ? new[] { typeof(HomeScreen), typeof(MonsterCodexView), typeof(CommerceHost), typeof(RealmAdventureHost) }
                : path == ScenePaths[1]
                    ? new[] { typeof(WorldMapScreen), typeof(MonsterCodexView), typeof(CommerceHost), typeof(RealmAdventureHost) }
                    : new[] { typeof(BattleScreen) };
            foreach (var type in expected)
                if (bindings.Count(binding => binding.Owner.GetType() == type) != 1)
                    throw new InvalidOperationException("Missing or duplicate " + type.Name + " catalog owner in " + path);
        }

        private static string CatalogField(Component owner)
        {
            if (owner is HomeScreen || owner is WorldMapScreen) return "_monsterCatalog";
            if (owner is MonsterCodexView || owner is SanctuaryScreen) return "_catalog";
            if (owner is BattleScreen || owner is CommerceHost || owner is RealmAdventureHost) return "_monsters";
            return null;
        }

        private static void ValidateCatalog(Component owner, string field, Dictionary<string, MonsterDefinition> originals)
        {
            var array = new SerializedObject(owner).FindProperty(field);
            if (array == null || !array.isArray || array.arraySize != originals.Count)
                throw new InvalidOperationException("The existing catalog is incomplete or already modified: " + owner.name + "/" + field);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < array.arraySize; i++)
            {
                var monster = array.GetArrayElementAtIndex(i).objectReferenceValue as MonsterDefinition;
                if (monster == null || !ids.Add(monster.Id) || !originals.TryGetValue(monster.Id, out var expected) || expected != monster)
                    throw new InvalidOperationException("The existing catalog contains missing or mismatched references: " + owner.name + "/" + field);
            }
        }

        private static void AppendCatalog(Component owner, string field, IReadOnlyList<MonsterDefinition> definitions)
        {
            var data = new SerializedObject(owner); var array = data.FindProperty(field); int first = array.arraySize;
            array.arraySize += definitions.Count;
            for (int i = 0; i < definitions.Count; i++) array.GetArrayElementAtIndex(first + i).objectReferenceValue = definitions[i];
            data.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
        }

        private static void AppendPrefabCatalogs(string path, Dictionary<string, MonsterDefinition> originals, IReadOnlyList<MonsterDefinition> definitions)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int count = 0;
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null) continue;
                    string field = CatalogField(component); if (field == null) continue;
                    var array = new SerializedObject(component).FindProperty(field);
                    if (array == null || !array.isArray || array.arraySize == 0) continue;
                    ValidateCatalog(component, field, originals); AppendCatalog(component, field, definitions); count++;
                }
                if (count == 0 || PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("Could not update the populated monster catalog in prefab " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static string FamilyDescription(Family family)
        {
            string subject = family.Subject.Trim().TrimEnd('.', ' ');
            return char.ToUpperInvariant(subject[0]) + subject.Substring(1) + ", associated with the " + family.ElementName + " realm.";
        }

        private static string AppendManifest(string original, Family[] families)
        {
            int key = original.IndexOf("\"monsters\"", StringComparison.Ordinal);
            int start = key >= 0 ? original.IndexOf('[', key) : -1;
            if (start < 0) throw new InvalidOperationException("Could not locate the canonical manifest monster array.");
            int end = FindMatchingArrayEnd(original, start);
            string prefix = original.Substring(0, start);
            prefix = ReplaceCount(prefix, "familyCount", 50, 80);
            prefix = ReplaceCount(prefix, "targetStageCount", 250, 400);
            prefix = ReplaceCount(prefix, "targetSpriteCount", 500, 800);
            prefix = ReplaceCount(prefix, "readySpriteCount", 500, 800);
            prefix = ReplaceCount(prefix, "readyFamilyCount", 50, 80);
            prefix = ReplaceCount(prefix, "1254x1254", 500, 800);
            // The original 50 comparison sheets remain intact; no new sheets are fabricated.
            prefix = ReplaceBoolean(prefix, "complete", true, false);
            string newline = original.Contains("\r\n") ? "\r\n" : "\n";
            var entries = families.Select(family =>
            {
                var record = new ManifestEntry { id = family.Id, name = family.Name, element = family.ElementName,
                    type = family.Type == MonsterType.AncientGuardian ? "Ancient/Guardian" : family.Type.ToString(),
                    identitySource = Root + "/Art/Monsters/" + family.Id, finalStage = 5, ready = true,
                    stages = Enumerable.Range(1, 5).Select(stage => new ManifestStage
                    { stage = stage, name = family.Name, title = "Stage " + stage, ready = true, isFinal = stage == 5,
                      evolvesTo = stage < 5 ? stage + 1 : 0,
                      assets = new ManifestSprites { front = family.SpritePath(stage, true), back = family.SpritePath(stage, false) } }).ToArray() };
                return string.Join(newline, JsonUtility.ToJson(record, true).Split('\n').Select(line => "    " + line.TrimEnd('\r')));
            });
            return prefix + original.Substring(start, end - start).TrimEnd() + "," + newline + string.Join("," + newline, entries) + newline + "  " + original.Substring(end);
        }

        private static int FindMatchingArrayEnd(string text, int start)
        {
            int depth = 0; bool quoted = false, escape = false;
            for (int i = start; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted) { if (escape) escape = false; else if (c == '\\') escape = true; else if (c == '"') quoted = false; continue; }
                if (c == '"') { quoted = true; continue; }
                if (c == '[') depth++; else if (c == ']' && --depth == 0) return i;
            }
            throw new InvalidOperationException("The canonical manifest array is malformed.");
        }

        private static string ReplaceCount(string text, string key, int expected, int replacement)
        {
            string pattern = "(\\\"" + Regex.Escape(key) + "\\\"\\s*:\\s*)" + expected + "(?![0-9])";
            var matches = Regex.Matches(text, pattern);
            if (matches.Count != 1) throw new InvalidOperationException("Unexpected production count for " + key);
            return Regex.Replace(text, pattern, match => match.Groups[1].Value + replacement);
        }
        private static string ReplaceBoolean(string text, string key, bool expected, bool replacement)
        {
            string pattern = "(\\\"" + Regex.Escape(key) + "\\\"\\s*:\\s*)" + (expected ? "true" : "false") + "\\b";
            var matches = Regex.Matches(text, pattern);
            if (matches.Count != 1) throw new InvalidOperationException("Unexpected production completion state.");
            return Regex.Replace(text, pattern, match => match.Groups[1].Value + (replacement ? "true" : "false"));
        }
        private static string BackupDirectory(string suffix)
        {
            string path = Path.Combine("docs/gpt-plans", "monster-authoring-backups", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + "-" + suffix);
            Directory.CreateDirectory(path); return path;
        }
    }
}
