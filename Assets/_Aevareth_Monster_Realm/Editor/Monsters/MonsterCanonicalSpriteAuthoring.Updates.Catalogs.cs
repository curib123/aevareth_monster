using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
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
        private static void ImportNewForm(ReplacementStage stage, List<string> created)
        {
            EnsureFolder(Path.GetDirectoryName(stage.front.path).Replace('\\', '/'), created);
            File.Copy(stage.acceptedPath, stage.front.path);
            created.Add(stage.front.path);
            AssetDatabase.ImportAsset(stage.front.path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(stage.front.path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.isReadable = false;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None; importer.spritePixelsPerUnit = 100f;
            importer.maxTextureSize = Math.Max(2048, Mathf.NextPowerOfTwo(Math.Max(stage.acceptedWidth, stage.acceptedHeight)));
            importer.textureCompression = TextureImporterCompression.CompressedHQ; importer.compressionQuality = 100;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ETC2_RGBA8;
            importer.SetPlatformTextureSettings(android);
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(.5f, 0f); importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(stage.front.path);
            if (sprite == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long localId))
                throw new InvalidOperationException("New sprite import failed: " + stage.front.path);
            stage.front.guid = guid; stage.front.fileId = localId;
        }

        private static List<MonsterDefinition> CreateUpdatedDefinitions(ReplacementPlan plan,
            Dictionary<string, MonsterDefinition> prior, List<string> created)
        {
            var additions = new List<MonsterDefinition>();
            var progressions = new HashSet<string>(prior.Values.Select(monster => string.Join(",", monster.SkillProgression)));
            foreach (var family in plan.families)
            {
                if (family.artOnly) continue;
                if (!family.isNew)
                {
                    string before = File.ReadAllText(family.definitionPath);
                    var existing = prior[family.id];
                    existing.DisplayName = family.name; existing.FamilyDescription = family.description;
                    EditorUtility.SetDirty(existing); AssetDatabase.SaveAssetIfDirty(existing);
                    SaveOnlyFields(family.definitionPath, before, "DisplayName", "FamilyDescription");
                    continue;
                }
                MapElement element = (MapElement)family.element;
                MapElement compatible = string.IsNullOrEmpty(family.worldId)
                    ? CompatibleLearnsetElement(element) : (MapElement)family.learnsetElement;
                var reference = prior.Values.Where(monster => !monster.IsRetired && monster.Kind == MonsterKind.Wild && monster.Element == compatible)
                    .OrderBy(monster => monster.Id, StringComparer.Ordinal).FirstOrDefault() ??
                    prior["stormkid"];
                var monster = Object.Instantiate(reference);
                monster.name = family.id; monster.Id = family.id;
                monster.DisplayName = family.name; monster.FamilyDescription = family.description;
                monster.EvolutionNames = family.stages.Select(stage => stage.name).ToArray();
                monster.Kind = family.kind;
                monster.Element = compatible;
                if (reference.Element != compatible)
                    monster.SkillProgression = BattleSkills.NativeLearnset(compatible).Select(skill => skill.Id).ToArray();
                bool assigned = false;
                for (int attempt = 0; attempt < 100 && !assigned; attempt++)
                {
                    string[] draft = ElementalLearnsets.Randomize(monster, 20261124 + attempt);
                    if (!progressions.Add(string.Join(",", draft))) continue;
                    monster.SkillProgression = draft;
                    monster.SkillUnlockLevels = ElementalLearnsetAuthoring.BuildUnlockLevels(draft.Length);
                    assigned = true;
                }
                if (!assigned) { Object.DestroyImmediate(monster); throw new InvalidOperationException("No distinct compatible learnset: " + family.id); }
                monster.Element = element;
                monster.Front = monster.Back = Resolve(family.stages[0].front);
                monster.EvolutionFront = family.stages.Select(stage => Resolve(stage.front)).ToArray();
                monster.EvolutionBack = (Sprite[])monster.EvolutionFront.Clone();
                monster.BattlePresentation = Enumerable.Repeat(MonsterBattlePresentation.Grounded, family.stages.Length).ToArray();
                monster.LockedEvolutionStage = 0;
                if (monster.Kind == MonsterKind.Divine)
                {
                    monster.AcquisitionMethods = MonsterAcquisitionMethods.Legacy;
                    monster.ShopPriceOverride = 0;
                    monster.EncounterLevelOverride = monster.AcquiredLevelOverride = 0;
                    monster.EncounterLevelRule = EncounterLevelPolicy.Legacy;
                    monster.AcquiredLevelRule = AcquisitionLevelPolicy.Legacy;
                }
                AssetDatabase.CreateAsset(monster, family.definitionPath);
                created.Add(family.definitionPath); additions.Add(monster);
            }
            return additions;
        }

        private static MapDefinition ExpansionMap(ReplacementFamily family)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + family.worldId + ".asset");
            if (map == null || map.Id != family.worldId || (int)map.Element != family.element ||
                !RealmAdventureCatalog.Load().Worlds.Contains(map) || map.EncounterPool?.Length > 0 ||
                !BattleSkills.NativeLearnset((MapElement)family.learnsetElement).Any(skill => skill.Type == SkillType.Attack))
                throw new InvalidOperationException("A canonical world with an empty encounter pool and compatible learnset is required: " + family.worldId);
            return map;
        }

        private static void AssignNewWorldFamilies(ReplacementPlan plan, List<MonsterDefinition> additions, HashSet<string> modified)
        {
            foreach (var family in plan.families.Where(family => !string.IsNullOrEmpty(family.worldId)))
            {
                var map = ExpansionMap(family);
                string path = AssetDatabase.GetAssetPath(map);
                string before = File.ReadAllText(path);
                map.EncounterPool = new[] { additions.Single(monster => monster.Id == family.id) };
                EditorUtility.SetDirty(map);
                AssetDatabase.SaveAssetIfDirty(map);
                SaveOnlyFields(path, before, "EncounterPool");
                modified.Add(path);
            }
        }

        public static void RefreshGuardianSceneBindings()
        {
            RequireClosedBatch();
            var worlds = RealmAdventureCatalog.Load().Worlds.Where(map => !map.IsEndless).ToArray();
            if (worlds.Any(map => string.IsNullOrEmpty(map.GuardianChallengeNodeId)))
                throw new InvalidOperationException("Admit the complete campaign Guardian roster before rebinding saved scenes.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                int changed = worlds.Count(map => PlatformerWorldSceneAuthoring.BindGuardianChallengeScene(map) != null);
                Debug.Log($"GUARDIAN_SCENES_VERIFIED {worlds.Length} worlds, {changed} updated scenes");
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
        }

        // These material elements have no admitted native skills. Reuse supported arsenals without producing new skills.
        public static MapElement CompatibleLearnsetElement(MapElement element)
        {
            switch (element)
            {
                case MapElement.Wood: return MapElement.Grass;
                case MapElement.Metal: return MapElement.Electric;
                case MapElement.Crystal: return MapElement.Ice;
                case MapElement.Glass: return MapElement.Light;
                default: return element;
            }
        }

        private static void AppendUpdatedCatalogs(Dictionary<string, MonsterDefinition> prior,
            List<MonsterDefinition> additions, HashSet<string> modified)
        {
            if (additions.Count == 0) return;
            foreach (string path in SerializedFiles().Where(path => path.StartsWith(Root, StringComparison.Ordinal) &&
                (path.EndsWith(".prefab", StringComparison.Ordinal) || path.EndsWith(".unity", StringComparison.Ordinal))).ToArray())
            {
                string before = File.ReadAllText(path);
                if (!new[] { "  _monsterCatalog:", "  _catalog:", "  _monsters:" }.Any(before.Contains)) continue;
                bool changed = false;
                if (path.EndsWith(".prefab", StringComparison.Ordinal))
                {
                    var root = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        changed = AppendCatalogTree(root);
                        if (changed && PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new IOException("Cannot save " + path);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
                else
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        foreach (var root in scene.GetRootGameObjects()) changed |= AppendCatalogTree(root);
                        if (changed && !EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save " + path);
                    }
                    finally { EditorSceneManager.CloseScene(scene, true); }
                }
                if (!changed) continue;
                SaveOnlyFields(path, before, "_monsterCatalog", "_catalog", "_monsters");
                modified.Add(path);
            }
            bool AppendCatalogTree(GameObject root)
            {
                bool changed = false;
                foreach (var owner in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (owner == null) continue;
                    var data = new SerializedObject(owner);
                    foreach (string field in new[] { "_monsterCatalog", "_catalog", "_monsters" })
                    {
                        var array = data.FindProperty(field);
                        if (array == null || !array.isArray || array.arraySize != prior.Count) continue;
                        var existing = Enumerable.Range(0, array.arraySize)
                            .Select(index => array.GetArrayElementAtIndex(index).objectReferenceValue as MonsterDefinition).ToArray();
                        if (existing.Any(monster => monster == null) || !new HashSet<MonsterDefinition>(existing).SetEquals(prior.Values)) continue;
                        int first = array.arraySize; array.arraySize += additions.Count;
                        for (int index = 0; index < additions.Count; index++) array.GetArrayElementAtIndex(first + index).objectReferenceValue = additions[index];
                        if (!data.ApplyModifiedPropertiesWithoutUndo()) continue;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
                        changed = true;
                    }
                }
                return changed;
            }
        }

        private static void UpdateHabitatNames(ReplacementPlan plan, Dictionary<string, string> oldNames, HashSet<string> modified)
        {
            foreach (string path in Directory.GetFiles(Root + "Data/Adventure/Maps", "*.asset"))
            {
                string before = File.ReadAllText(path), updated = before;
                foreach (var family in plan.families.Where(family => !family.isNew && !family.artOnly))
                    foreach (string name in new[] { oldNames[family.id], char.ToUpperInvariant(family.id[0]) + family.id.Substring(1) }.Distinct())
                        updated = updated.Replace("    Title: " + name + " Habitat", "    Title: " + family.name + " Habitat");
                if (updated == before) continue;
                File.WriteAllText(path, updated, Utf8);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); modified.Add(path);
            }
        }

        private static void AddNewFormAtlases(List<MonsterDefinition> additions, List<string> created)
        {
            var forms = additions.SelectMany(monster => monster.EvolutionFront).ToArray();
            var reference = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasRoot + "batch-001.spriteatlas");
            if (forms.Length > 0 && reference == null) throw new InvalidOperationException("The existing monster atlas policy is missing.");
            for (int first = 0, index = 1; first < forms.Length; first += 100, index++)
            {
                string path = AtlasRoot + "element-expansion-" + index.ToString("D2") + ".spriteatlas";
                while (File.Exists(path) || File.Exists(path + ".meta"))
                    path = AtlasRoot + "element-expansion-" + (++index).ToString("D2") + ".spriteatlas";
                var atlas = Object.Instantiate(reference);
                atlas.Remove(atlas.GetPackables()); atlas.Add(forms.Skip(first).Take(100).Cast<Object>().ToArray());
                AssetDatabase.CreateAsset(atlas, path); created.Add(path);
                AssetDatabase.SaveAssetIfDirty(atlas);
            }
        }

        public static void RefreshCanonicalAtlasPacking()
        {
            RequireClosedBatch();
            PackCanonicalAtlases();
        }

        private static void PackCanonicalAtlases(HashSet<Object> changedSprites = null)
        {
            var paths = AssetDatabase.FindAssets("t:SpriteAtlas", new[] { AtlasRoot.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => changedSprites == null || AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path)
                    .GetPackables().Any(changedSprites.Contains)).ToArray();
            foreach (string path in paths)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var atlases = paths.Select(AssetDatabase.LoadAssetAtPath<SpriteAtlas>).ToArray();
            SpriteAtlasUtility.PackAtlases(atlases, EditorUserBuildSettings.activeBuildTarget);
            Debug.Log("CANONICAL_MONSTER_ATLASES_REPACKED count=" + atlases.Length);
        }
    }
}
