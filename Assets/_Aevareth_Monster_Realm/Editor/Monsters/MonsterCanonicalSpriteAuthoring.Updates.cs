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
        private const int CreatorReviewPolicyVersion = 2;

        [Serializable] public sealed class ReplacementPlan
        {
            public int schemaVersion, reviewPolicyVersion;
            public string canonicalManifestSha256, preparedCanonicalManifestPath, preparedCanonicalManifestSha256, referencePath, referenceSha256;
            public bool allowReplacement;
            public ReplacementFamily[] families;
            public ProtectedFile[] protectedDefinitions;
        }
        [Serializable] public sealed class ReplacementFamily
        {
            public string id, name, description, definitionPath, definitionGuid, definitionSha256, worldId, guardianWorldId;
            public string archetypeId, lineupReviewPath, lineupReviewSha256, lineupPreviewPath;
            public int element, type, learnsetElement;
            public bool isNew, artOnly, hasLearnsetElement;
            public ReplacementStage[] stages;
        }
        [Serializable] public sealed class ReplacementStage
        {
            public int stage, acceptedWidth, acceptedHeight;
            public string name, title, acceptedPath, acceptedSha256, reviewPath, reviewSha256;
            public float[] pivot;
            public Source front;
        }
        [Serializable] private sealed class ReplacementReview
        {
            public bool approved, identityReviewed, anatomyReviewed, facingReviewed, progressionReviewed;
            public bool lightBackgroundReviewed, darkBackgroundReviewed;
            public bool textureReviewed, styleReviewed, elementReviewed, fullSilhouetteReviewed, noTextReviewed, originalityReviewed;
            public bool passed, archetypeReviewed, aestheticsReviewed, transparencyReviewed, finalFormRefinementReviewed;
            public int stage, width, height, reviewPolicyVersion;
            public float score;
            public string reviewer, visualReviewer, authorization, notes, sha256, referenceSha256, familyReviewSha256, comparisonSha256;
        }
        [Serializable] private sealed class CreatorLineupReview
        {
            public bool passed, archetypeCoherent, elementIntegrated, aestheticallyCoherent;
            public bool naturalDevelopment, purposefulStageChanges, finalFormRefinementReviewed;
            public int reviewPolicyVersion;
            public int[] revisionStages;
            public float score;
            public string referenceSha256, comparisonSha256, archetypeId, reviewer, notes, reviewed;
        }

        private static void ValidateCreatorLineup(ReplacementFamily family, string referenceSha256)
        {
            RequireProductionPath(family.lineupReviewPath);
            RequireHash(family.lineupReviewPath, family.lineupReviewSha256);
            var lineup = JsonUtility.FromJson<CreatorLineupReview>(File.ReadAllText(family.lineupReviewPath));
            if (lineup == null || lineup.reviewPolicyVersion != CreatorReviewPolicyVersion || lineup.referenceSha256 != referenceSha256 ||
                string.IsNullOrWhiteSpace(family.archetypeId) || lineup.archetypeId != family.archetypeId ||
                !(lineup.score >= 9f && lineup.score <= 10f) || !lineup.passed || lineup.revisionStages == null || lineup.revisionStages.Length != 0 ||
                !lineup.archetypeCoherent || !lineup.elementIntegrated || !lineup.aestheticallyCoherent ||
                (family.stages.Length > 1 && (!lineup.naturalDevelopment || !lineup.purposefulStageChanges)) ||
                (family.stages.Length == 3 && !lineup.finalFormRefinementReviewed) ||
                string.IsNullOrWhiteSpace(lineup.reviewer) || string.IsNullOrWhiteSpace(lineup.notes) || string.IsNullOrWhiteSpace(lineup.reviewed))
                throw new InvalidOperationException("Passing whole-family lineup review required: " + family.id);
            RequireProductionPath(family.lineupPreviewPath);
            RequireHash(family.lineupPreviewPath, lineup.comparisonSha256);
        }

        public static ReplacementPlan ReadReplacementPlan(string path)
        {
            RequireProductionPath(path);
            var plan = JsonUtility.FromJson<ReplacementPlan>(File.ReadAllText(path));
            if (plan == null || (plan.schemaVersion != 1 && plan.schemaVersion != 2) || plan.families == null || plan.families.Length == 0 ||
                plan.families.Any(family => family == null) || plan.families.Select(family => family.id).Distinct().Count() != plan.families.Length)
                throw new InvalidOperationException("A complete reviewed family update is required.");
            bool creatorExport = plan.schemaVersion == 2;
            if (creatorExport)
            {
                if (plan.reviewPolicyVersion != CreatorReviewPolicyVersion)
                    throw new InvalidOperationException("Prepare the Monster Creator export under the current visual review policy.");
                RequireProductionPath(plan.referencePath);
                RequireHash(plan.referencePath, plan.referenceSha256);
            }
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
            var catalog = ElementalWorldContent.ReadProductionMonsters();
            foreach (var family in plan.families)
            {
                if (!ValidId(family.id) || family.definitionPath != Root + "Data/Adventure/Monsters/" + family.id + ".asset" ||
                    string.IsNullOrWhiteSpace(family.name) || string.IsNullOrWhiteSpace(family.description) ||
                    !Enum.IsDefined(typeof(MapElement), family.element) || !Enum.IsDefined(typeof(MonsterType), family.type) ||
                    (family.isNew && (family.artOnly || family.type == (int)MonsterType.Rare ||
                        (!creatorExport && family.type == (int)MonsterType.AncientGuardian && string.IsNullOrEmpty(family.guardianWorldId)))) ||
                    family.stages == null || family.stages.Length == 0 ||
                    family.stages.Any(stage => stage == null || stage.stage < 1 || stage.stage > MonsterGrowth.MaxEvolutionStage) ||
                    !family.stages.Select(stage => stage.stage).SequenceEqual(family.stages.Select(stage => stage.stage).Distinct().OrderBy(stage => stage)) ||
                    (!family.artOnly && (!creatorExport || family.type == (int)MonsterType.AncientGuardian) &&
                        family.stages.Length != MonsterGrowth.MaxEvolutionStage) ||
                    (creatorExport && !family.stages.Select(stage => stage.stage).SequenceEqual(Enumerable.Range(1, family.stages.Length))) ||
                    (creatorExport && !family.isNew && !family.artOnly))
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
                        (int)monster.Element != family.element || (int)monster.Type != family.type ||
                        (creatorExport ? family.stages.Length != monster.EvolutionFront.Length :
                            monster.EvolutionFront.Length != MonsterGrowth.MaxEvolutionStage))
                        throw new InvalidOperationException("The existing family identity or rules changed: " + family.id);
                }
                if (creatorExport)
                {
                    ValidateCreatorLineup(family, plan.referenceSha256);
                    var map = CreatorExportMap(family);
                    if (family.isNew && family.type == (int)MonsterType.AncientGuardian && !map.IsEndless)
                        GuardianMap(family, map);
                    if (family.isNew && family.type == (int)MonsterType.Legendary &&
                        (map.Nodes.Any(node => WorldSession.HiddenLegendary(node) != null) ||
                            catalog.Any(item => string.IsNullOrEmpty(item.worldId) &&
                                ElementalWorldContent.ProductionType(item) == MonsterType.Legendary &&
                                ElementalWorldContent.ProductionElement(item) == map.Element)))
                        throw new InvalidOperationException("Preserve the world's existing Legendary family: " + map.Id);
                    if (!family.isNew)
                    {
                        var entry = catalog.Single(item => item.id == family.id);
                        string authoredWorld = string.IsNullOrEmpty(entry.guardianWorldId) ? entry.worldId : entry.guardianWorldId;
                        if (!string.IsNullOrEmpty(authoredWorld) && authoredWorld != map.Id)
                            throw new InvalidOperationException("Preserve the existing world classification: " + family.id);
                    }
                }
                else if (!string.IsNullOrEmpty(family.worldId))
                {
                    if (!family.isNew || family.type != (int)MonsterType.Common || !ValidId(family.worldId) ||
                        !Enum.IsDefined(typeof(MapElement), family.learnsetElement) || !worlds.Add(family.worldId))
                        throw new InvalidOperationException("Invalid assignment for a new world family: " + family.id);
                    ExpansionMap(family);
                }
                if (!creatorExport && !string.IsNullOrEmpty(family.guardianWorldId))
                {
                    if (!string.IsNullOrEmpty(family.worldId) || family.artOnly || family.type != (int)MonsterType.AncientGuardian ||
                        !ValidId(family.guardianWorldId) || !Enum.IsDefined(typeof(MapElement), family.learnsetElement) ||
                        !worlds.Add(family.guardianWorldId))
                        throw new InvalidOperationException("Invalid Guardian assignment: " + family.id);
                    GuardianMap(family);
                }
                foreach (var stage in family.stages)
                {
                    string target = ArtRoot + family.id + "/stage_" + stage.stage + "/front.png";
                    bool canonicalCanvas = (!family.isNew || !string.IsNullOrEmpty(family.worldId) || !string.IsNullOrEmpty(family.guardianWorldId)) &&
                        stage.acceptedWidth == 768 && stage.acceptedHeight == 1024;
                    if (stage.front == null || stage.front.path != target ||
                        (!canonicalCanvas && (stage.acceptedWidth < 1024 || stage.acceptedHeight < 1024)) ||
                        (creatorExport && (stage.pivot == null || stage.pivot.Length != 2 ||
                            stage.pivot.Any(value => !(value >= 0f && value <= 1f)))))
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
                        review.stage != stage.stage || review.width != stage.acceptedWidth || review.height != stage.acceptedHeight || review.sha256 != stage.acceptedSha256 ||
                        (creatorExport && (!review.textureReviewed || !review.styleReviewed || !review.elementReviewed ||
                            !review.fullSilhouetteReviewed || !review.noTextReviewed || !review.originalityReviewed ||
                            !review.passed || !review.archetypeReviewed || !review.aestheticsReviewed || !review.transparencyReviewed ||
                            (stage.stage == 3 && !review.finalFormRefinementReviewed) || review.reviewPolicyVersion != CreatorReviewPolicyVersion ||
                            review.familyReviewSha256 != family.lineupReviewSha256 || review.comparisonSha256?.Length != 64 ||
                            !(review.score >= 9f && review.score <= 10f) || review.referenceSha256 != plan.referenceSha256 ||
                            string.IsNullOrWhiteSpace(review.visualReviewer) || string.IsNullOrWhiteSpace(review.authorization))))
                        throw new InvalidOperationException("Exact-pixel anatomy, progression and background review required: " + target);
                    if (!family.isNew) ValidateSource(stage.front, monster.EvolutionFront[stage.stage - 1], family.id, stage.stage, "front");
                    else if (File.Exists(target) || File.Exists(target + ".meta")) throw new InvalidOperationException("New sprite target exists: " + target);
                }
            }
            var prepared = JsonUtility.FromJson<ElementalWorldContent.ProductionManifest>(File.ReadAllText(plan.preparedCanonicalManifestPath));
            ElementalWorldContent.ValidateProductionMonsters(prepared.monsters);
            var expected = definitions.Select(value => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(value).Id)
                .Concat(plan.families.Where(family => family.isNew).Select(family => family.id)).OrderBy(value => value, StringComparer.Ordinal);
            if (!expected.SequenceEqual(prepared.monsters.Select(family => family.id).OrderBy(value => value, StringComparer.Ordinal)))
                throw new InvalidOperationException("The prepared manifest must retain all originals and exactly the reviewed additions.");
            if (creatorExport)
            {
                var previous = catalog.ToDictionary(family => family.id, StringComparer.Ordinal);
                var additions = plan.families.Where(family => family.isNew).ToDictionary(family => family.id, StringComparer.Ordinal);
                foreach (var entry in prepared.monsters)
                {
                    if (previous.TryGetValue(entry.id, out var original))
                    {
                        if (JsonUtility.ToJson(entry) != JsonUtility.ToJson(original))
                            throw new InvalidOperationException("Preserve the existing world, classification and evolution metadata: " + entry.id);
                    }
                    else
                    {
                        var family = additions[entry.id];
                        if (entry.worldId != family.worldId || !string.IsNullOrEmpty(entry.guardianWorldId) || entry.name != family.name ||
                            entry.finalStage != family.stages.Length || (int)ElementalWorldContent.ProductionType(entry) != family.type ||
                            (int)ElementalWorldContent.ProductionElement(entry) != family.element)
                            throw new InvalidOperationException("Prepared manifest does not match the approved family: " + family.id);
                    }
                }
                foreach (var group in plan.families.Where(family => family.isNew && family.type == (int)MonsterType.Common).GroupBy(family => family.worldId))
                    if ((CreatorExportMap(group.First()).EncounterPool?.Length ?? 0) + group.Count() > 5)
                        throw new InvalidOperationException("Each world can have at most five Common encounter families: " + group.Key);
            }
            return plan;
        }

        [MenuItem("Tools/Aevareth/Monsters/Validate Reviewed Family Update")]
        public static void ValidateReviewedFamilyUpdate()
        {
            RequireClosedBatch();
            var plan = ReadReplacementPlan(Environment.GetEnvironmentVariable("AEVARETH_MONSTER_UPDATE_PLAN"));
            Debug.Log($"REVIEWED_MONSTER_UPDATE_READY families={plan.families.Length} stages={plan.families.Sum(family => family.stages.Length)}");
        }

        [MenuItem("Tools/Aevareth/Monsters/Import Reviewed Family Update")]
        public static void ImportReviewedFamilyUpdate()
        {
            RequireClosedBatch();
            string path = Environment.GetEnvironmentVariable("AEVARETH_MONSTER_UPDATE_PLAN");
            var plan = ReadReplacementPlan(path);
            if (plan.schemaVersion == 2 && !plan.allowReplacement && plan.families.Any(family => !family.isNew))
                throw new InvalidOperationException("Explicit owner authorization is required to replace existing production pixels.");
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
                        else ImportSprite(stage.front, stage.acceptedPath, stage.pivot);
                        modified.Add(stage.front.path); modified.Add(stage.front.path + ".meta");
                    }
                var additions = CreateUpdatedDefinitions(plan, prior, created);
                var boundsPlan = new Admission { Manifest = new Manifest { families = plan.families.Select(family => new Family
                {
                    id = family.id, definitionPath = family.definitionPath, stageCount = MonsterGrowth.MaxEvolutionStage,
                    stages = family.stages.Select(stage => new Stage { stage = stage.stage, front = stage.front, back = stage.front }).ToArray()
                }).ToArray() } };
                var addedSprites = plan.schemaVersion == 2
                    ? new HashSet<Sprite>(additions.SelectMany(monster => monster.EvolutionFront)) : null;
                RefreshBoundsAndSizing(boundsPlan, archive, archived, modified, addedSprites);
                AppendUpdatedCatalogs(prior, additions, modified);
                AssignNewWorldFamilies(plan, additions, modified);
                PublishGuardianChallenges(plan, additions, modified);
                UpdateHabitatNames(plan, oldNames, modified);
                AddNewFormAtlases(additions, created);
                PackCanonicalAtlases();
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
