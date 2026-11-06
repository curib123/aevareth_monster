using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit admission of a completely reviewed multi-family production manifest.</summary>
    public static partial class MonsterCanonicalSpriteAuthoring
    {
        public const string ManifestPath = "tools/artwork/monster-batches/manifest.json";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string ArtRoot = Root + "Art/Monsters/";
        private const string SourceManifestPath = ArtRoot + "manifest.json";
        private const string AtlasRoot = Root + "Art/Atlases/Monsters/";
        private const string AtlasOwner = "aevareth-canonical-monster-batches-v1";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        [Serializable] public sealed class Manifest
        {
            public int schemaVersion;
            public Family[] families;
            public Batch[] batches;
            public string canonicalManifestPath, canonicalManifestSha256;
            public string preparedCanonicalManifestPath, preparedCanonicalManifestSha256;
            public ProtectedFile[] gameplayProtection;
        }
        [Serializable] public sealed class ProtectedFile { public string path, sha256; }
        [Serializable] public sealed class Family
        {
            public string id, name, definitionPath, definitionGuid, definitionSha256, gameplaySha256;
            public int stageCount;
            public Stage[] stages;
        }
        [Serializable] public sealed class Stage
        {
            public int stage;
            public string name, title, spriteName;
            public Source front, back;
        }
        [Serializable] public sealed class Source
        {
            public string path, guid, sha256, metaSha256;
            public long fileId;
            public int width, height;
        }
        [Serializable] public sealed class Batch
        {
            public string id, status, defaultFacing, generatedSheetPath, generatedSheetSha256, verifiedMasterSha256, masterOrigin;
            public string[] familyIds;
            public int spriteCount;
            public GridLayout layout;
            public Cell[] cells;
            public Review review;
            public Sheet[] sheets;
        }
        [Serializable] public sealed class Sheet
        {
            public string id, status, generatedSheetPath, generatedSheetSha256;
            public GridLayout layout;
            public Review review;
        }
        [Serializable] public sealed class GridLayout
        {
            public int columns, rows, cellWidth, cellHeight, width, height;
            public string coordinateOrigin;
        }
        [Serializable] public sealed class PixelRect { public int x, y, width, height; }
        [Serializable] public sealed class Review
        {
            public bool approved;
            public bool identityReviewed, facingReviewed, mappingReviewed;
            public string reviewer, notes;
        }
        [Serializable] public sealed class Cell
        {
            public string familyId, spriteName, sheetId, acceptedSpritePath, acceptedSpriteSha256;
            public int stage, column, row, masterColumn, masterRow;
            public PixelRect rect, masterRect;
        }
        [Serializable] private sealed class ImportReceipt
        {
            public string status, manifestSha256, archivePath;
            public int families, stages;
            public string[] changedAssets;
            public string[] atlases;
        }
        private sealed class Admission
        {
            public Manifest Manifest;
            public readonly Dictionary<string, Cell> Cells = new Dictionary<string, Cell>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> RemappedFiles = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> Gameplay = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<string, Source> Sources = new Dictionary<string, Source>(StringComparer.Ordinal);
        }

        [MenuItem("Tools/Aevareth/Monsters/Validate Accepted Canonical Batches")]
        public static void ValidateAcceptedCatalog()
        {
            var plan = Preflight();
            Debug.Log("CANONICAL_BATCHES_READY families=" + plan.Manifest.families.Length + " stages=" + plan.Cells.Count);
        }

        [MenuItem("Tools/Aevareth/Monsters/Import Accepted Canonical Batches")]
        public static void ImportAcceptedCatalog()
        {
            RequireClosedBatch();
            var plan = Preflight(); // No asset mutation occurs until every family and accepted cell passes.
            string archive = "tools/artwork/monster-batches/archive/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff");
            var archivedHashes = new Dictionary<string, string>(StringComparer.Ordinal);
            var originalFiles = plan.Sources.Keys.SelectMany(path => new[] { path, path + ".meta" })
                .Concat(plan.RemappedFiles.Keys).Concat(plan.Manifest.families.Select(family => family.definitionPath))
                .Concat(new[] { SourceManifestPath, Root + "Resources/Aevareth/UI/MonsterStageSizing.asset" })
                .Distinct(StringComparer.Ordinal).ToArray();
            foreach (string path in originalFiles) Archive(path, archive, archivedHashes);
            Archive(ManifestPath, archive, archivedHashes);
            var modified = new HashSet<string>(StringComparer.Ordinal);
            var created = new List<string>();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                foreach (var family in plan.Manifest.families)
                    foreach (var stage in family.stages)
                    {
                        Cell cell = plan.Cells[Key(family.id, stage.stage)];
                        ImportSprite(stage.front, cell.acceptedSpritePath);
                        modified.Add(stage.front.path);
                        modified.Add(stage.front.path + ".meta");
                    }
                foreach (var pair in plan.RemappedFiles)
                {
                    File.WriteAllText(pair.Key, pair.Value, Utf8);
                    AssetDatabase.ImportAsset(pair.Key, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    modified.Add(pair.Key);
                }
                AuthorPresentation(plan);
                foreach (var family in plan.Manifest.families) modified.Add(family.definitionPath);
                RefreshBoundsAndSizing(plan, archive, archivedHashes, modified);
                File.Copy(plan.Manifest.preparedCanonicalManifestPath, SourceManifestPath, true);
                AssetDatabase.ImportAsset(SourceManifestPath, ImportAssetOptions.ForceSynchronousImport);
                modified.Add(SourceManifestPath);
                string[] atlases = AuthorAtlases(plan, created);
                foreach (string atlas in atlases) modified.Add(atlas);
                ValidateImported(plan);
                RemoveBackArtwork(plan.Manifest.families.SelectMany(family => family.stages).Select(stage => stage.back).ToArray(), archive, modified);
                File.WriteAllText(Path.Combine(archive, "import-receipt.json"), JsonUtility.ToJson(new ImportReceipt
                {
                    status = "imported-awaiting-native-validation", manifestSha256 = Hash(ManifestPath), archivePath = archive,
                    families = plan.Manifest.families.Length, stages = plan.Cells.Count,
                    changedAssets = modified.OrderBy(path => path, StringComparer.Ordinal).ToArray(), atlases = atlases
                }, true), Utf8);
                Debug.Log("CANONICAL_CATALOG_IMPORTED stages=" + plan.Cells.Count + " archive=" + archive +
                    "; originals retained; native scene, animation, VFX and build validation still required.");
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                foreach (string path in created.AsEnumerable().Reverse()) AssetDatabase.DeleteAsset(path);
                foreach (string saved in Directory.GetFiles(Path.Combine(archive, "before", "Assets"), "*", SearchOption.AllDirectories))
                {
                    string destination = saved.Substring(Path.Combine(archive, "before").Length + 1);
                    File.Copy(saved, destination, true);
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                throw;
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
        }

        private static void RequireClosedBatch()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var scene = EditorSceneManager.GetSceneAt(i);
                if (scene.isDirty) throw new InvalidOperationException("Save scene edits before canonical sprite admission.");
            }
        }

        private static Admission Preflight()
        {
            if (!File.Exists(ManifestPath)) throw new InvalidOperationException("Build the offline monster batch inventory first.");
            var plan = new Admission { Manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath)) };
            ValidateManifest(plan.Manifest);
            var definitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            if (!definitions.Select(monster => monster.Id).OrderBy(id => id, StringComparer.Ordinal)
                .SequenceEqual(plan.Manifest.families.Select(family => family.id).OrderBy(id => id, StringComparer.Ordinal)))
                throw new InvalidOperationException("The admission manifest must cover the complete current monster catalog exactly.");
            foreach (var batch in plan.Manifest.batches)
            {
                ValidateProductionMaster(batch);
                if (batch.masterOrigin == "lossless-tiles")
                {
                    foreach (var sheet in batch.sheets)
                    {
                        RequireProductionPath(sheet.generatedSheetPath);
                        RequireHash(sheet.generatedSheetPath, sheet.generatedSheetSha256);
                        RequirePngDimensions(sheet.generatedSheetPath, sheet.layout.width, sheet.layout.height);
                    }
                }
                foreach (var cell in batch.cells)
                {
                    RequireProductionPath(cell.acceptedSpritePath);
                    RequireHash(cell.acceptedSpritePath, cell.acceptedSpriteSha256);
                    RequirePngDimensions(cell.acceptedSpritePath, cell.masterRect.width, cell.masterRect.height);
                    ValidatePixels(cell.acceptedSpritePath);
                    plan.Cells.Add(Key(cell.familyId, cell.stage), cell);
                }
            }
            if (plan.Manifest.canonicalManifestPath != SourceManifestPath)
                throw new InvalidOperationException("The catalog audit must use the existing authoritative monster manifest.");
            RequireHash(plan.Manifest.canonicalManifestPath, plan.Manifest.canonicalManifestSha256);
            RequireProductionPath(plan.Manifest.preparedCanonicalManifestPath);
            RequireHash(plan.Manifest.preparedCanonicalManifestPath, plan.Manifest.preparedCanonicalManifestSha256);
            if (plan.Manifest.gameplayProtection == null || plan.Manifest.gameplayProtection.Length == 0)
                throw new InvalidOperationException("The audit must fingerprint progression and combat authorities.");
            foreach (var file in plan.Manifest.gameplayProtection) RequireHash(file.path, file.sha256);
            foreach (var family in plan.Manifest.families)
            {
                if (family.definitionPath != Root + "Data/Adventure/Monsters/" + family.id + ".asset")
                    throw new InvalidOperationException("Unexpected definition path: " + family.id);
                RequireHash(family.definitionPath, family.definitionSha256);
                if (AssetDatabase.AssetPathToGUID(family.definitionPath) != family.definitionGuid)
                    throw new InvalidOperationException("Definition GUID changed: " + family.id);
                var monster = definitions.Single(item => item.Id == family.id);
                if (EditorUtility.IsDirty(monster) || monster.EvolutionFront.Length != family.stageCount || monster.EvolutionBack.Length != family.stageCount)
                    throw new InvalidOperationException("Save definition edits and preserve actual stage counts: " + family.id);
                plan.Gameplay.Add(family.id, GameplayJson(monster));
                foreach (var stage in family.stages)
                {
                    ValidateSource(stage.front, monster.EvolutionFront[stage.stage - 1], family.id, stage.stage, "front");
                    ValidateSource(stage.back, monster.EvolutionBack[stage.stage - 1], family.id, stage.stage, "back");
                    plan.Sources.Add(stage.front.path, stage.front);
                    plan.Sources.Add(stage.back.path, stage.back);
                }
            }
            var mappings = plan.Manifest.families.SelectMany(family => family.stages).ToDictionary(stage => ReferenceKey(stage.back), stage => stage.front);
            var monsterGuids = new HashSet<string>(plan.Sources.Values.Select(source => source.guid), StringComparer.Ordinal);
            foreach (string path in SerializedFiles())
            {
                string before = File.ReadAllText(path);
                foreach (Match reference in ReferencePattern.Matches(before))
                {
                    string guid = reference.Groups[2].Value, key = guid + ":" + reference.Groups[1].Value;
                    if (monsterGuids.Contains(guid) && !plan.Sources.Values.Any(source => ReferenceKey(source) == key))
                        throw new InvalidOperationException("An additional monster sprite slice remains referenced by " + path + ": " + key);
                }
                string after = RemapReferences(before, mappings);
                if (before != after) plan.RemappedFiles.Add(path, after);
            }
            foreach (string atlas in plan.Manifest.batches.Select(batch => AtlasRoot + batch.id + ".spriteatlas"))
                if (File.Exists(atlas)) throw new InvalidOperationException("Canonical admission is single-use; an atlas already exists: " + atlas);
            var sizing = AssetDatabase.LoadAssetAtPath<Aevareth.UI.MonsterStageSizing>(MonsterStageSizingAuthoring.PolicyPath);
            if (sizing == null || EditorUtility.IsDirty(sizing) || sizing.SpriteAdjustments == null || sizing.SpriteAdjustments.Length != 0)
                throw new InvalidOperationException("Save the stage sizing policy and explicitly reconcile any artist bounds/ground overrides before replacement.");
            return plan;
        }

        public static void ValidateManifest(Manifest manifest)
        {
            if (manifest == null || manifest.schemaVersion != 3 || manifest.families == null || manifest.families.Length != 80 ||
                manifest.batches == null || manifest.batches.Length != 4)
                throw new InvalidOperationException("Canonical admission requires schema 3, exactly 80 existing families and four final master sheets.");
            var expected = new Dictionary<string, string>(StringComparer.Ordinal);
            var familyIds = new HashSet<string>(StringComparer.Ordinal);
            var spriteNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var family in manifest.families)
            {
                if (family == null || !ValidId(family.id) || !familyIds.Add(family.id) || family.stageCount < 3 || family.stageCount > 5 ||
                    family.stages == null || family.stages.Length != family.stageCount)
                    throw new InvalidOperationException("Each unique family must retain exactly its authoritative three, four or five stages.");
                for (int i = 0; i < family.stages.Length; i++)
                {
                    var stage = family.stages[i];
                    if (stage == null || stage.stage != i + 1 || string.IsNullOrWhiteSpace(stage.spriteName) || !spriteNames.Add(stage.spriteName) || stage.front == null || stage.back == null)
                        throw new InvalidOperationException("Stage order, names and both original source identities are required: " + family.id);
                    expected.Add(Key(family.id, stage.stage), stage.spriteName);
                }
            }
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var batchIds = new HashSet<string>(StringComparer.Ordinal);
            var masterPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int batchIndex = 0; batchIndex < manifest.batches.Length; batchIndex++)
            {
                var batch = manifest.batches[batchIndex];
                if (batch == null || !ValidId(batch.id) || !batchIds.Add(batch.id) || batch.status != "accepted" || batch.defaultFacing != "Left" ||
                    batch.cells == null || batch.cells.Length != batch.spriteCount || batch.familyIds == null || batch.familyIds.Length != 20 ||
                    !CompleteReview(batch.review) || (batch.masterOrigin != "direct" && batch.masterOrigin != "lossless-tiles"))
                    throw new InvalidOperationException("Every final master requires exactly 20 complete families, accepted pixels and an identity/facing/mapping review.");
                string[] group = manifest.families.Skip(batchIndex * 20).Take(20).Select(family => family.id).ToArray();
                if (!batch.familyIds.SequenceEqual(group))
                    throw new InvalidOperationException("Keep the four consecutive authoritative 20-family groups in order.");
                RequireProductionPath(batch.generatedSheetPath);
                if (!batch.generatedSheetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                    !masterPaths.Add(Path.GetFullPath(batch.generatedSheetPath)) || !Sha256Value(batch.generatedSheetSha256))
                    throw new InvalidOperationException("Each final master requires its own PNG path and SHA-256 fingerprint.");
                ValidateGrid(batch.layout);
                if (batch.layout.columns != 10 || batch.layout.rows != 10 || batch.layout.width < 3840 || batch.layout.height < 3840)
                    throw new InvalidOperationException("Each UHD master reserves five stage cells per family in the authoritative 10 by 10 grid.");
                var sourceSheets = new Dictionary<string, Sheet>(StringComparer.Ordinal);
                foreach (var sheet in batch.sheets ?? Array.Empty<Sheet>())
                {
                    if (sheet == null || !ValidId(sheet.id) || sourceSheets.ContainsKey(sheet.id))
                        throw new InvalidOperationException("Source tile identities must be unique within the master.");
                    sourceSheets.Add(sheet.id, sheet);
                    if (batch.masterOrigin != "lossless-tiles") continue;
                    ValidateGrid(sheet.layout);
                    if (sheet.status != "accepted" || !CompleteReview(sheet.review))
                        throw new InvalidOperationException("Every assembled source tile needs accepted pixels and its own complete review.");
                }
                var sourceCells = new HashSet<string>(StringComparer.Ordinal);
                foreach (var cell in batch.cells)
                {
                    string key = cell == null ? "" : Key(cell.familyId, cell.stage);
                    if (cell == null || !expected.TryGetValue(key, out string name) || name != cell.spriteName || !visited.Add(key) || !batch.familyIds.Contains(cell.familyId))
                        throw new InvalidOperationException("Missing, duplicated or mismatched batch cell: " + key);
                    int familyIndex = Array.IndexOf(batch.familyIds, cell.familyId);
                    int column = familyIndex % 2 * 5 + cell.stage - 1, row = familyIndex / 2;
                    if (cell.masterColumn != column || cell.masterRow != row || !MatchesCell(cell.masterRect, batch.layout, column, row))
                        throw new InvalidOperationException("A master cell does not match its authoritative family and stage: " + key);
                    if (batch.masterOrigin != "lossless-tiles") continue;
                    if (!sourceSheets.TryGetValue(cell.sheetId ?? "", out Sheet sheet) ||
                        !MatchesCell(cell.rect, sheet.layout, cell.column, cell.row) ||
                        cell.rect.width != cell.masterRect.width || cell.rect.height != cell.masterRect.height ||
                        !sourceCells.Add(cell.sheetId + ":" + cell.column + ":" + cell.row))
                        throw new InvalidOperationException("Lossless source-tile and master-cell mappings disagree: " + key);
                }
                if (!batch.familyIds.OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(batch.cells.Select(cell => cell.familyId).Distinct().OrderBy(id => id, StringComparer.Ordinal)))
                    throw new InvalidOperationException("Batch family membership does not match its cells.");
                if (batch.masterOrigin == "lossless-tiles" && (sourceSheets.Count == 0 ||
                    sourceSheets.Keys.Any(id => !batch.cells.Any(cell => cell.sheetId == id))))
                    throw new InvalidOperationException("Every assembled source tile must contribute valid existing stages.");
            }
            if (visited.Count != expected.Count) throw new InvalidOperationException("The accepted batches do not cover every existing stage.");
        }

        private static bool CompleteReview(Review review) => review != null && review.approved && review.identityReviewed &&
            review.facingReviewed && review.mappingReviewed && !string.IsNullOrWhiteSpace(review.reviewer) && !string.IsNullOrWhiteSpace(review.notes);

        private static void ValidateGrid(GridLayout layout)
        {
            if (layout == null || layout.coordinateOrigin != "top-left" || layout.columns <= 0 || layout.rows <= 0 ||
                layout.cellWidth < 768 || layout.cellHeight < 768 || layout.cellWidth % 16 != 0 || layout.cellHeight % 16 != 0 ||
                layout.width != (long)layout.columns * layout.cellWidth || layout.height != (long)layout.rows * layout.cellHeight)
                throw new InvalidOperationException("Canonical grids require exact native dimensions, top-left coordinates and cells of at least 768 pixels per axis.");
        }

        private static bool MatchesCell(PixelRect rect, GridLayout layout, int column, int row) => rect != null &&
            column >= 0 && column < layout.columns && row >= 0 && row < layout.rows &&
            rect.x == (long)column * layout.cellWidth && rect.y == (long)row * layout.cellHeight &&
            rect.width == layout.cellWidth && rect.height == layout.cellHeight;

        private static bool Sha256Value(string value) => value != null && Regex.IsMatch(value, "^[a-fA-F0-9]{64}$");

        public static void ValidateProductionMaster(Batch batch)
        {
            RequireProductionPath(batch.generatedSheetPath);
            RequireHash(batch.generatedSheetPath, batch.generatedSheetSha256);
            if (!string.Equals(batch.verifiedMasterSha256, batch.generatedSheetSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Prepare the import after lossless master assembly and sprite-extraction verification: " + batch.id);
            RequirePngDimensions(batch.generatedSheetPath, batch.layout.width, batch.layout.height);
        }

        private static void RequirePngDimensions(string path, int width, int height)
        {
            // Masters exceed GPU texture limits. Read the PNG header without allocating or importing a production master.
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                byte[] header = reader.ReadBytes(33);
                byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82 };
                if (header.Length != 33 || !header.Take(16).SequenceEqual(signature) ||
                    BigEndian(header, 16) != width || BigEndian(header, 20) != height || header[24] != 8 || header[25] != 6)
                    throw new InvalidOperationException("Production PNG dimensions or RGBA format disagree with its manifest: " + path);
            }
        }

        private static long BigEndian(byte[] data, int start) => ((long)data[start] << 24) | ((long)data[start + 1] << 16) |
            ((long)data[start + 2] << 8) | data[start + 3];

        private static readonly Regex ReferencePattern = new Regex(@"\{fileID:\s*(-?\d+),\s*guid:\s*([a-f0-9]{32}),\s*type:\s*3\}", RegexOptions.Compiled);
        public static string RemapReferences(string text, IReadOnlyDictionary<string, Source> mappings) => ReferencePattern.Replace(text, match =>
            mappings.TryGetValue(match.Groups[2].Value + ":" + match.Groups[1].Value, out Source target)
                ? "{fileID: " + target.fileId + ", guid: " + target.guid + ", type: 3}" : match.Value);
        private static string ReferenceKey(Source source) => source.guid + ":" + source.fileId;
        private static string Key(string family, int stage) => family + ":" + stage;
        private static bool ValidId(string value) => value != null && Regex.IsMatch(value, @"^[a-z0-9]+(?:-[a-z0-9]+)*$");

        private static void ValidateSource(Source source, Sprite sprite, string family, int stage, string view)
        {
            string expected = ArtRoot + family + "/stage_" + stage + "/" + view + ".png";
            if (source.path != expected || sprite == null || AssetDatabase.GetAssetPath(sprite) != expected ||
                !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long fileId) || guid != source.guid || fileId != source.fileId)
                throw new InvalidOperationException("The original sprite identity changed: " + expected);
            RequireHash(expected, source.sha256); RequireHash(expected + ".meta", source.metaSha256);
        }

        public static void RequireProductionPath(string path)
        {
            string production = Path.GetFullPath("tools/artwork/monster-batches") + Path.DirectorySeparatorChar;
            if (string.IsNullOrWhiteSpace(path) || !Path.GetFullPath(path).StartsWith(production, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Production inputs must stay under tools/artwork/monster-batches, outside runtime Assets.");
        }
        private static void RequireHash(string path, string expected)
        {
            if (string.IsNullOrEmpty(expected) || !File.Exists(path) || !Hash(path).Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Missing or changed production input: " + path);
        }
        private static string Hash(string path)
        {
            using (var input = File.OpenRead(path)) using (var algorithm = SHA256.Create())
                return BitConverter.ToString(algorithm.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
        private static void Archive(string path, string archive, IDictionary<string, string> archivedHashes)
        {
            string target = Path.Combine(archive, "before", path);
            if (archivedHashes.TryGetValue(target, out string originalHash))
            {
                // Reference remapping may already have changed the source. Verify the immutable rollback copy instead.
                if (!File.Exists(target) || Hash(target) != originalHash) throw new IOException("Archive verification failed: " + path);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            if (!File.Exists(target)) File.Copy(path, target);
            string sourceHash = Hash(path);
            if (sourceHash != Hash(target)) throw new IOException("Archive verification failed: " + path);
            archivedHashes.Add(target, sourceHash);
        }
        private static IEnumerable<string> SerializedFiles() => Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
            .Where(path => new[] { ".asset", ".prefab", ".unity", ".controller", ".overrideController", ".anim", ".mat" }.Contains(Path.GetExtension(path)))
            .Where(path => { using (var reader = new StreamReader(path)) return reader.ReadLine()?.StartsWith("%YAML", StringComparison.Ordinal) == true; })
            .Select(path => path.Replace('\\', '/'));

        private static string GameplayJson(MonsterDefinition monster)
        {
            // Snapshot only declared gameplay fields rather than relying on an evolving JSON field exclusion list.
            var copy = UnityEngine.Object.Instantiate(monster);
            try
            {
                copy.name = monster.name; copy.Front = null; copy.Back = null;
                copy.EvolutionFront = Array.Empty<Sprite>(); copy.EvolutionBack = Array.Empty<Sprite>();
                copy.BattlePresentation = Array.Empty<MonsterBattlePresentation>();
                return EditorJsonUtility.ToJson(copy);
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }
    }
}
