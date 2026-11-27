using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Aevareth.Adventure;

namespace Aevareth.Editor
{
    public static partial class MonsterCanonicalSpriteAuthoring
    {
        [Serializable] public sealed class ReplacementPlan
        {
            public int schemaVersion;
            public string canonicalManifestSha256, preparedCanonicalManifestPath, preparedCanonicalManifestSha256;
            public ReplacementFamily[] families;
            public ProtectedFile[] protectedDefinitions;
        }
        [Serializable] public sealed class ReplacementFamily
        {
            public string id, name, description, definitionPath, definitionGuid, definitionSha256, worldId, guardianWorldId;
            public int element, type, learnsetElement;
            public MonsterKind kind;
            public bool isNew, artOnly;
            public ReplacementStage[] stages;
        }
        [Serializable] public sealed class ReplacementStage
        {
            public int stage, acceptedWidth, acceptedHeight;
            public string name, title, acceptedPath, acceptedSha256, reviewPath, reviewSha256;
            public Source front;
        }
        [Serializable] private sealed class ReplacementReview
        {
            public bool approved, identityReviewed, anatomyReviewed, facingReviewed, progressionReviewed;
            public bool lightBackgroundReviewed, darkBackgroundReviewed;
            public int stage, width, height;
            public string reviewer, notes, sha256;
        }

        public static ReplacementPlan ReadReplacementPlan(string path)
        {
            RequireProductionPath(path);
            var plan = JsonUtility.FromJson<ReplacementPlan>(File.ReadAllText(path));
            if (plan == null || plan.schemaVersion != 1 || plan.families == null || plan.families.Length == 0 ||
                plan.families.Any(family => family == null) || plan.families.Select(family => family.id).Distinct().Count() != plan.families.Length)
                throw new InvalidOperationException("A complete reviewed family update is required.");
            RequireHash(SourceManifestPath, plan.canonicalManifestSha256);
            RequireProductionPath(plan.preparedCanonicalManifestPath);
            RequireHash(plan.preparedCanonicalManifestPath, plan.preparedCanonicalManifestSha256);
            var definitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(value => value, StringComparer.Ordinal).ToArray();
            if (plan.protectedDefinitions == null || !definitions.SequenceEqual(plan.protectedDefinitions.Select(file => file.path).OrderBy(value => value, StringComparer.Ordinal)))
                throw new InvalidOperationException("Protect every existing monster definition before admission.");
            foreach (var file in plan.protectedDefinitions) RequireHash(file.path, file.sha256);
            var hashes = new HashSet<string>(StringComparer.Ordinal);
            var worlds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var family in plan.families)
            {
                bool divine = family.kind == MonsterKind.Divine;
                int stageCount = divine ? MonsterGrowth.MaxEvolutionStage : 5;
                if (!ValidId(family.id) || family.definitionPath != Root + "Data/Adventure/Monsters/" + family.id + ".asset" ||
                    string.IsNullOrWhiteSpace(family.name) || string.IsNullOrWhiteSpace(family.description) ||
                    !Enum.IsDefined(typeof(MapElement), family.element) || family.type < 0 || family.type > 1 ||
                    !Enum.IsDefined(typeof(MonsterKind), family.kind) ||
                    (divine && !string.IsNullOrEmpty(family.worldId)) ||
                    (family.isNew && (family.artOnly || family.type != 0)) ||
                    family.stages == null || family.stages.Length == 0 ||
                    family.stages.Any(stage => stage == null || stage.stage < 1 || stage.stage > stageCount) ||
                    !family.stages.Select(stage => stage.stage).SequenceEqual(family.stages.Select(stage => stage.stage).Distinct().OrderBy(stage => stage)) ||
                    (!family.artOnly && family.stages.Length != stageCount))
                    throw new InvalidOperationException("Invalid family identity, classification or reviewed stage mapping.");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(family.definitionPath);
                if (family.isNew)
                {
                    if (monster != null || File.Exists(family.definitionPath) || File.Exists(family.definitionPath + ".meta"))
                        throw new InvalidOperationException("Preserve the existing new-family target: " + family.id);
                }
                else
                {
                    RequireHash(family.definitionPath, family.definitionSha256);
                    if (monster == null || monster.Id != family.id || AssetDatabase.AssetPathToGUID(family.definitionPath) != family.definitionGuid ||
                        (int)monster.Element != family.element || monster.Kind != family.kind ||
                        monster.IsRemovedFromRoster || monster.EvolutionFront.Length != stageCount)
                        throw new InvalidOperationException("The existing family identity or rules changed: " + family.id);
                }
                if (!string.IsNullOrEmpty(family.worldId))
                {
                    if (!family.isNew || family.type != 0 || !ValidId(family.worldId) ||
                        !Enum.IsDefined(typeof(MapElement), family.learnsetElement) || !worlds.Add(family.worldId))
                        throw new InvalidOperationException("Invalid assignment for a new world family: " + family.id);
                    ExpansionMap(family);
                }
                if (!string.IsNullOrEmpty(family.guardianWorldId))
                    throw new InvalidOperationException("Guardian rarity and new Guardian encounters are retired: " + family.id);
                foreach (var stage in family.stages)
                {
                    string target = ArtRoot + family.id + "/stage_" + stage.stage + "/front.png";
                    bool canonicalCanvas = (family.artOnly || divine || !string.IsNullOrEmpty(family.worldId)) &&
                        stage.acceptedWidth == 768 && stage.acceptedHeight == 1024;
                    if (stage.front == null || stage.front.path != target ||
                        (!canonicalCanvas && (stage.acceptedWidth < 1024 || stage.acceptedHeight < 1024)))
                        throw new InvalidOperationException("A mapped native HD sprite is required: " + target);
                    RequireProductionPath(stage.acceptedPath); RequireHash(stage.acceptedPath, stage.acceptedSha256);
                    RequirePngDimensions(stage.acceptedPath, stage.acceptedWidth, stage.acceptedHeight);
                    ValidatePixels(stage.acceptedPath, 9, 32);
                    if (!hashes.Add(stage.acceptedSha256)) throw new InvalidOperationException("Repeated evolution artwork: " + target);
                    RequireProductionPath(stage.reviewPath); RequireHash(stage.reviewPath, stage.reviewSha256);
                    var review = JsonUtility.FromJson<ReplacementReview>(File.ReadAllText(stage.reviewPath));
                    if (review == null || !review.approved || !review.identityReviewed || !review.anatomyReviewed || !review.facingReviewed ||
                        !review.progressionReviewed || !review.lightBackgroundReviewed || !review.darkBackgroundReviewed ||
                        string.IsNullOrWhiteSpace(review.reviewer) || string.IsNullOrWhiteSpace(review.notes) ||
                        review.stage != stage.stage || review.width != stage.acceptedWidth || review.height != stage.acceptedHeight || review.sha256 != stage.acceptedSha256)
                        throw new InvalidOperationException("Exact-pixel anatomy, progression and background review required: " + target);
                    if (!family.isNew) ValidateSource(stage.front, monster.EvolutionFront[stage.stage - 1], family.id, stage.stage, "front");
                    else if (File.Exists(target) || File.Exists(target + ".meta")) throw new InvalidOperationException("New sprite target exists: " + target);
                }
            }
            var prepared = JsonUtility.FromJson<ElementalWorldContent.ProductionManifest>(File.ReadAllText(plan.preparedCanonicalManifestPath));
            ElementalWorldContent.ValidateProductionMonsters(prepared.monsters);
            var expected = definitions.Select(value => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(value))
                .Where(monster => !monster.IsRemovedFromRoster).Select(monster => monster.Id)
                .Concat(plan.families.Where(family => family.isNew).Select(family => family.id)).OrderBy(value => value, StringComparer.Ordinal);
            if (!expected.SequenceEqual(prepared.monsters.Select(family => family.id).OrderBy(value => value, StringComparer.Ordinal)))
                throw new InvalidOperationException("The prepared manifest must retain all production families and exactly the reviewed additions.");
            var preparedById = prepared.monsters.ToDictionary(family => family.id);
            foreach (var family in plan.families.Where(family => family.isNew))
            {
                var entry = preparedById[family.id];
                if (entry.kind != family.kind || entry.finalStage != family.stages.Length)
                    throw new InvalidOperationException("The prepared manifest does not match the reviewed kind and forms: " + family.id);
            }
            return plan;
        }

        [MenuItem("Tools/Aevareth/Monsters/Import Reviewed Family Update")]
        public static void ImportReviewedFamilyUpdate()
        {
            RequireClosedBatch();
            string path = Environment.GetEnvironmentVariable("AEVARETH_MONSTER_UPDATE_PLAN");
            var plan = ReadReplacementPlan(path);
            string archive = Path.GetDirectoryName(path).Replace('\\', '/') + "/originals";
            if (Directory.Exists(archive)) throw new InvalidOperationException("Preserve the prior update archive.");
            var archived = new Dictionary<string, string>(StringComparer.Ordinal);
            var originals = SerializedFiles().Where(file => file.StartsWith(Root, StringComparison.Ordinal)).ToArray();
            foreach (string file in originals) Archive(file, archive, archived);
            foreach (var file in plan.protectedDefinitions) Archive(file.path + ".meta", archive, archived);
            Archive(SourceManifestPath, archive, archived);
            foreach (var stage in plan.families.Where(family => !family.isNew).SelectMany(family => family.stages))
            { Archive(stage.front.path, archive, archived); Archive(stage.front.path + ".meta", archive, archived); }
            File.WriteAllText(Path.GetDirectoryName(path) + "/.gitattributes", "* -text\n*.png filter=lfs diff=lfs merge=lfs -text\n", Utf8);
            var created = new List<string>();
            var modified = new HashSet<string>(StringComparer.Ordinal);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var prior = plan.protectedDefinitions.ToDictionary(file =>
                    AssetDatabase.LoadAssetAtPath<MonsterDefinition>(file.path).Id,
                    file => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(file.path), StringComparer.Ordinal);
                var oldNames = prior.ToDictionary(pair => pair.Key, pair => pair.Value.DisplayName);
                foreach (var family in plan.families)
                    foreach (var stage in family.stages)
                    {
                        if (family.isNew) ImportNewForm(stage, created);
                        else ImportSprite(stage.front, stage.acceptedPath);
                        modified.Add(stage.front.path); modified.Add(stage.front.path + ".meta");
                    }
                var additions = CreateUpdatedDefinitions(plan, prior, created);
                var boundsPlan = new Admission { Manifest = new Manifest { families = plan.families.Select(family => new Family
                {
                    id = family.id, definitionPath = family.definitionPath, stageCount = family.stages.Length,
                    stages = family.stages.Select(stage => new Stage { stage = stage.stage, front = stage.front, back = stage.front }).ToArray()
                }).ToArray() } };
                RefreshBoundsAndSizing(boundsPlan, archive, archived, modified,
                    plan.families.All(family => family.kind == MonsterKind.Divine) ? RosterPresentationPaths : null);
                AppendUpdatedCatalogs(prior, additions, modified);
                AssignNewWorldFamilies(plan, additions, modified);
                UpdateHabitatNames(plan, oldNames, modified);
                AddNewFormAtlases(additions, created);
                PackCanonicalAtlases(boundsPlan.Manifest.families.SelectMany(family => family.stages)
                    .Select(stage => (UnityEngine.Object)Resolve(stage.front)).ToHashSet());
                File.Copy(plan.preparedCanonicalManifestPath, SourceManifestPath, true);
                AssetDatabase.ImportAsset(SourceManifestPath, ImportAssetOptions.ForceSynchronousImport);
                foreach (var family in plan.families.Where(family => !family.isNew && !family.artOnly))
                {
                    string before = File.ReadAllText(Path.Combine(archive, "before", family.definitionPath));
                    string after = File.ReadAllText(family.definitionPath);
                    if (MergeAuthoredFields(before, after, "DisplayName", "FamilyDescription") != after)
                        throw new InvalidOperationException("A replacement changed existing gameplay data: " + family.id);
                }
                foreach (var file in plan.protectedDefinitions.Where(file =>
                    !plan.families.Any(family => !family.artOnly && family.definitionPath == file.path)))
                    RequireHash(file.path, file.sha256);
                foreach (var family in plan.families)
                    foreach (var stage in family.stages)
                    {
                        RequireHash(stage.front.path, stage.acceptedSha256);
                        Resolve(stage.front);
                    }
                File.WriteAllText(Path.GetDirectoryName(path) + "/import-receipt.json", JsonUtility.ToJson(new ImportReceipt
                {
                    status = "imported-awaiting-native-validation", manifestSha256 = Hash(path), archivePath = archive,
                    families = plan.families.Length, stages = plan.families.Sum(family => family.stages.Length),
                    changedAssets = modified.Concat(plan.families.Select(family => family.definitionPath)).Append(SourceManifestPath).OrderBy(value => value).ToArray(),
                    atlases = created.Where(file => file.EndsWith(".spriteatlas", StringComparison.Ordinal)).ToArray()
                }, true), Utf8);
                Debug.Log("REVIEWED_MONSTER_UPDATE_IMPORTED families=" + plan.families.Length + "; originals and IDs preserved; native validation pending.");
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                foreach (string file in created.AsEnumerable().Reverse())
                    if (File.Exists(file) || AssetDatabase.IsValidFolder(file)) AssetDatabase.DeleteAsset(file);
                string beforeRoot = Path.Combine(archive, "before") + Path.DirectorySeparatorChar;
                foreach (string saved in archived.Keys) File.Copy(saved, saved.Substring(beforeRoot.Length), true);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                throw;
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
        }

    }
}
