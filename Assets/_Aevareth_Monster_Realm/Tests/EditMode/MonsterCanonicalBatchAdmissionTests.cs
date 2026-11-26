using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterCanonicalBatchAdmissionTests
    {
        private static MonsterCanonicalSpriteAuthoring.Manifest Complete()
        {
            var families = Enumerable.Range(0, 80).Select(index => new MonsterCanonicalSpriteAuthoring.Family
            {
                id = "family-" + index.ToString("00"), stageCount = 3,
                stages = Enumerable.Range(1, 3).Select(stage => new MonsterCanonicalSpriteAuthoring.Stage
                {
                    stage = stage, spriteName = "Family" + index.ToString("00") + "_Stage" + stage.ToString("00"),
                    front = new MonsterCanonicalSpriteAuthoring.Source(), back = new MonsterCanonicalSpriteAuthoring.Source()
                }).ToArray()
            }).ToArray();
            return new MonsterCanonicalSpriteAuthoring.Manifest
            {
                schemaVersion = 3, families = families,
                batches = Enumerable.Range(0, 4).Select(index => new MonsterCanonicalSpriteAuthoring.Batch
                {
                    id = "batch-" + (index + 1).ToString("000"), status = "accepted", defaultFacing = "Left", masterOrigin = "direct",
                    generatedSheetPath = "tools/artwork/monster-batches/masters/master-" + (index + 1).ToString("00") + ".png",
                    generatedSheetSha256 = new string('a', 64), verifiedMasterSha256 = new string('a', 64),
                    spriteCount = families.Skip(index * 20).Take(20).Sum(family => family.stageCount),
                    familyIds = families.Skip(index * 20).Take(20).Select(family => family.id).ToArray(),
                    review = Reviewed(), layout = MasterGrid(),
                    cells = families.Skip(index * 20).Take(20).SelectMany((family, position) => family.stages.Select(stage => new MonsterCanonicalSpriteAuthoring.Cell
                    {
                        familyId = family.id, stage = stage.stage, spriteName = stage.spriteName,
                        masterColumn = position % 2 * 5 + stage.stage - 1, masterRow = position / 2,
                        masterRect = new MonsterCanonicalSpriteAuthoring.PixelRect
                        { x = (position % 2 * 5 + stage.stage - 1) * 768, y = position / 2 * 1024, width = 768, height = 1024 }
                    })).ToArray()
                }).ToArray()
            };
        }

        private static MonsterCanonicalSpriteAuthoring.Review Reviewed() => new MonsterCanonicalSpriteAuthoring.Review
        {
            approved = true, reviewer = "fixture", notes = "Fixture review of identity, facing and mapping.",
            identityReviewed = true, facingReviewed = true, mappingReviewed = true
        };

        private static MonsterCanonicalSpriteAuthoring.GridLayout MasterGrid() => new MonsterCanonicalSpriteAuthoring.GridLayout
        { columns = 10, rows = 10, cellWidth = 768, cellHeight = 1024, width = 7680, height = 10240, coordinateOrigin = "top-left" };

        [Test] public void FourMastersPreserveAllEightyFamiliesAtThreeStages()
        {
            var manifest = Complete();
            Assert.DoesNotThrow(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
            Assert.That(manifest.families.Take(3).Select(family => family.stageCount), Is.EqualTo(new[] { 3, 3, 3 }));
            Assert.That(manifest.batches, Has.Length.EqualTo(4));
            Assert.That(manifest.batches.All(batch => batch.familyIds.Length == 20), Is.True);
            Assert.That(manifest.batches.Sum(batch => batch.cells.Length), Is.EqualTo(240));
        }

        [Test] public void AThreeStageFamilyCannotAcquireAPlaceholderFourthStage()
        {
            var manifest = Complete();
            manifest.batches[0].cells[2].stage = 4;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void DuplicatedCellsCannotConcealAnUnmigratedStage()
        {
            var manifest = Complete();
            manifest.batches[0].cells[2] = manifest.batches[0].cells[1];
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void CorrectCountsDoNotAcceptWrongFamilySpriteNames()
        {
            var manifest = Complete();
            manifest.batches[0].cells[0].spriteName = manifest.batches[0].cells[3].spriteName;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [TestCase("pending")]
        [TestCase("rejected")]
        [TestCase("awaiting-visual-review")]
        public void UnacceptedGenerationCannotEnterUnity(string status)
        {
            var manifest = Complete(); manifest.batches[0].status = status;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void AutomatedPixelChecksCannotSubstituteForFacingReview()
        {
            var manifest = Complete(); manifest.batches[0].review.facingReviewed = false;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void UnreviewedIdentityCannotBeAdmittedByApprovalFlagAlone()
        {
            var manifest = Complete(); manifest.batches[0].review.identityReviewed = false;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void MissingEntireFamilyFailsCompleteCoverage()
        {
            var manifest = Complete();
            manifest.batches[0].cells = manifest.batches[0].cells.Where(cell => cell.familyId != "family-02").ToArray();
            manifest.batches[0].spriteCount = manifest.batches[0].cells.Length;
            manifest.batches[0].familyIds = manifest.batches[0].familyIds.Where(id => id != "family-02").ToArray();
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [TestCase(79)] [TestCase(81)]
        public void APartialOrExpandedCatalogCannotMasqueradeAsTheEightyFamilyMigration(int count)
        {
            var manifest = Complete(); Array.Resize(ref manifest.families, count);
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [TestCase(3)] [TestCase(5)]
        public void FinalMasterCountMustBeExactlyFour(int count)
        {
            var manifest = Complete(); Array.Resize(ref manifest.batches, count);
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void FamiliesCannotMoveAcrossTheFourConsecutiveCatalogGroups()
        {
            var manifest = Complete();
            string first = manifest.batches[0].familyIds[0];
            manifest.batches[0].familyIds[0] = manifest.batches[1].familyIds[0];
            manifest.batches[1].familyIds[0] = first;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void FourBatchesCannotReuseOneMasterFile()
        {
            var manifest = Complete(); manifest.batches[1].generatedSheetPath = manifest.batches[0].generatedSheetPath;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void MissingMasterFingerprintCannotEnterAdmission()
        {
            var manifest = Complete(); manifest.batches[0].generatedSheetSha256 = null;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void AResizedOrShiftedMasterCellCannotBeAssignedToAValidStage()
        {
            var manifest = Complete(); manifest.batches[0].cells[0].masterRect.x++;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void IncorrectMasterResolutionCannotHideBehindCorrectSpriteCounts()
        {
            var manifest = Complete(); manifest.batches[0].layout.width = 3840;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        private static void UseTiles(MonsterCanonicalSpriteAuthoring.Batch batch)
        {
            batch.masterOrigin = "lossless-tiles";
            batch.sheets = new[] { new MonsterCanonicalSpriteAuthoring.Sheet
            { id = "tile-001", status = "accepted", layout = MasterGrid(), review = Reviewed() } };
            foreach (var cell in batch.cells)
            {
                cell.sheetId = "tile-001"; cell.column = cell.masterColumn; cell.row = cell.masterRow;
                cell.rect = new MonsterCanonicalSpriteAuthoring.PixelRect
                { x = cell.masterRect.x, y = cell.masterRect.y, width = cell.masterRect.width, height = cell.masterRect.height };
            }
        }

        [Test] public void LosslessAssemblyRequiresReviewedSourceTilesAndExactNativeCellMapping()
        {
            var manifest = Complete(); var batch = manifest.batches[0]; UseTiles(batch);
            Assert.DoesNotThrow(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
            batch.cells[0].rect.width /= 2;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void TileApprovalCannotReplaceTheIdentityAndFacingReview()
        {
            var manifest = Complete(); UseTiles(manifest.batches[0]); manifest.batches[0].sheets[0].review.identityReviewed = false;
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [Test] public void DirectMastersDoNotRequireUnusedTileGeneration()
        {
            var manifest = Complete(); manifest.batches[0].sheets = new[] { new MonsterCanonicalSpriteAuthoring.Sheet { id = "unused-tile", status = "pending" } };
            Assert.DoesNotThrow(() => MonsterCanonicalSpriteAuthoring.ValidateManifest(manifest));
        }

        [TestCase("valid")] [TestCase("hash")] [TestCase("dimensions")] [TestCase("assembly")]
        public void PreparedMasterAdmissionRechecksFileHashResolutionAndVerifiedAssembly(string change)
        {
            string folder = "tools/artwork/monster-batches/admission-fixtures/" + Guid.NewGuid().ToString("N");
            string path = folder + "/master.png";
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            try
            {
                Directory.CreateDirectory(folder); File.WriteAllBytes(path, texture.EncodeToPNG());
                string hash;
                using (var input = File.OpenRead(path)) using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                var batch = new MonsterCanonicalSpriteAuthoring.Batch
                {
                    id = "fixture", generatedSheetPath = path, generatedSheetSha256 = hash, verifiedMasterSha256 = hash,
                    layout = new MonsterCanonicalSpriteAuthoring.GridLayout { width = 8, height = 8 }
                };
                if (change == "hash") batch.generatedSheetSha256 = new string('0', 64);
                if (change == "dimensions") batch.layout.width++;
                if (change == "assembly") batch.verifiedMasterSha256 = null;
                if (change == "valid") Assert.DoesNotThrow(() => MonsterCanonicalSpriteAuthoring.ValidateProductionMaster(batch));
                else Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ValidateProductionMaster(batch));
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        [TestCase("Assets/_Aevareth_Monster_Realm/Art/Monsters/generated.png")]
        [TestCase("tools/artwork/monster-batches/../../../Assets/generated.png")]
        [TestCase("tools/artwork/monster-batches-other/generated.png")]
        public void ProductionInputsCannotEscapeTheNonruntimeStagingFolder(string path)
        {
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.RequireProductionPath(path));
        }

        [Test] public void ApprovedProductionSubdirectoriesRemainUsable()
        {
            Assert.DoesNotThrow(() => MonsterCanonicalSpriteAuthoring.RequireProductionPath("tools/artwork/monster-batches/accepted/batch-001/Family_Stage01.png"));
        }

        [Test] public void RemappingRequiresBothTheOriginalGuidAndLocalSpriteIdentity()
        {
            const string oldGuid = "11111111111111111111111111111111", newGuid = "22222222222222222222222222222222";
            string original = "Back: {fileID: -17, guid: " + oldGuid + ", type: 3}\nOther: {fileID: 18, guid: " + oldGuid + ", type: 3}\nId: keep-me\n";
            var mapping = new Dictionary<string, MonsterCanonicalSpriteAuthoring.Source>
            { [oldGuid + ":-17"] = new MonsterCanonicalSpriteAuthoring.Source { guid = newGuid, fileId = 91 } };
            string result = MonsterCanonicalSpriteAuthoring.RemapReferences(original, mapping);
            Assert.That(result, Does.Contain("Back: {fileID: 91, guid: " + newGuid + ", type: 3}"));
            Assert.That(result, Does.Contain("Other: {fileID: 18, guid: " + oldGuid + ", type: 3}"));
            Assert.That(result, Does.EndWith("Id: keep-me\n"));
        }

        [Test] public void RepeatedArchiveKeepsOriginalAfterReferenceRemapping()
        {
            string folder = "tools/artwork/monster-batches/admission-fixtures/" + Guid.NewGuid().ToString("N");
            string path = folder + "/theme.asset", archive = folder + "/archive";
            var archivedHashes = new Dictionary<string, string>(StringComparer.Ordinal);
            const string original = "Sprite: original-back-reference\nBounds: original\n";
            const string remapped = "Sprite: canonical-front-reference\nBounds: original\n";
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(path, original);
                ArchiveFixture(path, archive, archivedHashes);
                File.WriteAllText(path, remapped);

                Assert.DoesNotThrow(() => ArchiveFixture(path, archive, archivedHashes),
                    "Bounds authoring must retain the snapshot captured before intentional reference remapping.");
                Assert.That(File.ReadAllText(Path.Combine(archive, "before", path)), Is.EqualTo(original));
                Assert.That(File.ReadAllText(path), Is.EqualTo(remapped));
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        [Test] public void RepeatedArchiveRejectsChangedRollbackBytes()
        {
            string folder = "tools/artwork/monster-batches/admission-fixtures/" + Guid.NewGuid().ToString("N");
            string path = folder + "/theme.asset", archive = folder + "/archive";
            var archivedHashes = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(path, "Original before import");
                ArchiveFixture(path, archive, archivedHashes);
                File.WriteAllText(Path.Combine(archive, "before", path), "Corrupted rollback copy");

                var failure = Assert.Throws<System.Reflection.TargetInvocationException>(() => ArchiveFixture(path, archive, archivedHashes));
                Assert.That(failure.InnerException, Is.TypeOf<IOException>());
                Assert.That(File.ReadAllText(path), Is.EqualTo("Original before import"));
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        private static void ArchiveFixture(string path, string archive, IDictionary<string, string> archivedHashes) => typeof(MonsterCanonicalSpriteAuthoring)
            .GetMethod("Archive", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
            .Invoke(null, new object[] { path, archive, archivedHashes });

        [TestCase("valid")]
        [TestCase("missing-png")]
        [TestCase("changed-png")]
        [TestCase("missing-meta")]
        [TestCase("changed-meta")]
        public void BackArtworkCleanupChecksEveryRetainedOriginalBeforeDeleting(string change)
        {
            string id = Guid.NewGuid().ToString("N");
            string folder = "Assets/CanonicalBackCleanupFixture-" + id;
            string archive = "tools/artwork/monster-batches/admission-fixtures/" + id;
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            var modified = new HashSet<string>(StringComparer.Ordinal);
            var snapshots = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                Directory.CreateDirectory(folder);
                var sources = Enumerable.Range(1, 2).Select(index =>
                {
                    string path = folder + "/back-" + index + ".png";
                    File.WriteAllBytes(path, texture.EncodeToPNG());
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    ArchiveFixture(path, archive, snapshots);
                    ArchiveFixture(path + ".meta", archive, snapshots);
                    return new MonsterCanonicalSpriteAuthoring.Source
                    { path = path, sha256 = snapshots[Path.Combine(archive, "before", path)], metaSha256 = snapshots[Path.Combine(archive, "before", path + ".meta")] };
                }).ToArray();
                string retained = Path.Combine(archive, "before", sources[1].path + (change.EndsWith("meta", StringComparison.Ordinal) ? ".meta" : ""));
                if (change.StartsWith("missing", StringComparison.Ordinal)) File.Delete(retained);
                else if (change.StartsWith("changed", StringComparison.Ordinal)) File.WriteAllText(retained, "Changed retained original");
                var cleanup = typeof(MonsterCanonicalSpriteAuthoring).GetMethod("RemoveBackArtwork",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                Assert.That(cleanup, Is.Not.Null, "Canonical admission must remove verified, unreferenced back duplicates after validation.");

                if (change == "valid")
                {
                    Assert.DoesNotThrow(() => cleanup.Invoke(null, new object[] { sources, archive, modified }));
                    Assert.That(modified.Count, Is.EqualTo(4));
                    foreach (var source in sources)
                    {
                        Assert.That(File.Exists(source.path) || File.Exists(source.path + ".meta"), Is.False);
                        Assert.That(File.Exists(Path.Combine(archive, "before", source.path)), Is.True);
                        Assert.That(File.Exists(Path.Combine(archive, "before", source.path + ".meta")), Is.True);
                    }
                }
                else
                {
                    var failure = Assert.Throws<System.Reflection.TargetInvocationException>(() => cleanup.Invoke(null, new object[] { sources, archive, modified }));
                    Assert.That(failure.InnerException, Is.TypeOf<InvalidOperationException>());
                    Assert.That(modified, Is.Empty, "All retained originals must pass before the first deletion.");
                    foreach (var source in sources)
                        Assert.That(File.Exists(source.path) && File.Exists(source.path + ".meta"), Is.True, source.path);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
                if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
                else if (Directory.Exists(folder)) Directory.Delete(folder, true);
                if (Directory.Exists(archive)) Directory.Delete(archive, true);
            }
        }

        [TestCase(SpriteImportMode.Single, -1f)]
        [TestCase(SpriteImportMode.Multiple, -1f)]
        [TestCase(SpriteImportMode.Single, .06f)]
        [TestCase(SpriteImportMode.Multiple, .06f)]
        public void NativeSpriteReplacementPreservesOriginalImportModeAndReferencedIdentity(SpriteImportMode mode, float pivotY)
        {
            string id = Guid.NewGuid().ToString("N");
            string folder = "Assets/CanonicalSpriteImportFixture-" + id;
            string production = "tools/artwork/monster-batches/admission-fixtures/" + id;
            string path = folder + "/original.png", accepted = production + "/canonical.png";
            var originalTexture = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            var canonicalTexture = new Texture2D(768, 1024, TextureFormat.RGBA32, false);
            try
            {
                Directory.CreateDirectory(folder);
                Directory.CreateDirectory(production);
                originalTexture.SetPixels32(Enumerable.Repeat(new Color32(100, 180, 220, 255), 128 * 128).ToArray());
                originalTexture.Apply();
                File.WriteAllBytes(path, originalTexture.EncodeToPNG());
                var pixels = new Color32[768 * 1024];
                for (int y = 64; y < 960; y++) for (int x = 64; x < 704; x++) pixels[y * 768 + x] = new Color32(220, 100, 180, 255);
                canonicalTexture.SetPixels32(pixels); canonicalTexture.Apply();
                File.WriteAllBytes(accepted, canonicalTexture.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
                var factories = new SpriteDataProviderFactories(); factories.Init();
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                var rects = new[]
                {
                    new SpriteRect { name = "RetainedFamily", spriteID = GUID.Generate(), rect = new Rect(0, 0, 96, 128), alignment = SpriteAlignment.Center, pivot = Vector2.one * .5f },
                    new SpriteRect { name = "UnreferencedHistoricalDetail", spriteID = GUID.Generate(), rect = new Rect(96, 0, 32, 128), alignment = SpriteAlignment.Center, pivot = Vector2.one * .5f }
                };
                provider.SetSpriteRects(rects);
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)).ToArray());
                provider.Apply(); importer.SaveAndReimport();
                Assert.That(AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Count(), Is.EqualTo(2));
                if (mode == SpriteImportMode.Single)
                {
                    // Reproduce production Single assets that retain unused historical multiple-slice metadata.
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.SaveAndReimport();
                }
                Sprite prior = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .Single(sprite => mode == SpriteImportMode.Single || sprite.name == "RetainedFamily");
                string name = prior.name;
                Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prior, out string guid, out long localId), Is.True);
                if (mode == SpriteImportMode.Single) Assert.That(localId, Is.EqualTo(21300000));
                var source = new MonsterCanonicalSpriteAuthoring.Source { path = path, guid = guid, fileId = localId };
                var replace = typeof(MonsterCanonicalSpriteAuthoring).GetMethod("ImportSprite",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);

                float[] pivot = pivotY < 0f ? null : new[] { .5f, pivotY };
                Assert.DoesNotThrow(() => replace.Invoke(null, new object[] { source, accepted, pivot }),
                    "Replacement must preserve the original Single/Multiple sprite identity.");
                var imported = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                Assert.That(imported, Has.Length.EqualTo(1), "Only the referenced sprite survives an admitted replacement.");
                Sprite spriteAfter = imported.Single();
                Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(spriteAfter, out string afterGuid, out long afterId), Is.True);
                Assert.That(afterGuid, Is.EqualTo(guid));
                Assert.That(afterId, Is.EqualTo(localId));
                Assert.That(spriteAfter.name, Is.EqualTo(name));
                Assert.That(spriteAfter.rect, Is.EqualTo(new Rect(0, 0, 768, 1024)));
                Assert.That(spriteAfter.pivot.x, Is.EqualTo(384).Within(.001f));
                Assert.That(spriteAfter.pivot.y, Is.EqualTo(Mathf.Max(0f, pivotY) * 1024).Within(.001f));
                Assert.That(spriteAfter.pixelsPerUnit, Is.EqualTo(100));
                Assert.That(spriteAfter.vertices, Has.Length.EqualTo(4));
                Assert.That(spriteAfter.triangles, Has.Length.EqualTo(6));
                importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                Assert.That(importer.spriteImportMode, Is.EqualTo(mode));
                Assert.That(settings.spriteMeshType, Is.EqualTo(SpriteMeshType.FullRect));
                Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None));
                Assert.That(importer.alphaIsTransparency, Is.True);
                Assert.That(importer.mipmapEnabled, Is.False);
                if (mode == SpriteImportMode.Multiple)
                {
                    provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                    provider.InitSpriteEditorDataProvider();
                    Assert.That(provider.GetSpriteRects(), Has.Length.EqualTo(1));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(originalTexture);
                UnityEngine.Object.DestroyImmediate(canonicalTexture);
                if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
                else if (Directory.Exists(folder)) Directory.Delete(folder, true);
                if (Directory.Exists(production)) Directory.Delete(production, true);
            }
        }

        [Test] public void BoundsAuthoringRetainsDesignerFieldsAndOriginalDocumentOrder()
        {
            const string first = "--- !u!114 &17\nMonoBehaviour:\n  FontSize: 24\n  _sprites: []\n  _visibleRects: []\n";
            const string second = "--- !u!1 &19\nGameObject:\n  m_Name: Retained Name\n";
            string before = "%YAML 1.1\n" + first + second;
            string authored = "%YAML 1.1\n" + second.Replace("Retained Name", "Unrelated Change") +
                first.Replace("FontSize: 24", "FontSize: 99").Replace("_visibleRects: []", "_visibleRects:\n  - {x: 0.1, y: 0.2, width: 0.7, height: 0.6}");
            string merged = MonsterCanonicalSpriteAuthoring.MergeAuthoredFields(before, authored, "_sprites", "_visibleRects");
            Assert.That(merged, Does.Contain("FontSize: 24"));
            Assert.That(merged, Does.Contain("m_Name: Retained Name"));
            Assert.That(merged, Does.Contain("width: 0.7"));
            Assert.That(merged.IndexOf("&17", StringComparison.Ordinal), Is.LessThan(merged.IndexOf("&19", StringComparison.Ordinal)));
        }

        [Test] public void UnexpectedSceneStructureCannotBeHiddenByPresentationFieldMerging()
        {
            const string before = "--- !u!1 &19\nGameObject:\n  m_Name: Retained Name\n";
            Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.MergeAuthoredFields(before,
                before + "--- !u!1 &20\nGameObject:\n  m_Name: Unexpected\n", "_visibleRects"));
        }
    }
}
