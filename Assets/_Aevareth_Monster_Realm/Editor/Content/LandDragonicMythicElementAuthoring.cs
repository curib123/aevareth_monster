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
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit, byte-preserving additions to the saved element owners. Never a screen rebuild.</summary>
    public static class LandDragonicMythicElementAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        // One reviewed plan per additive element batch; both use the same byte-preserving procedure.
        private sealed class Batch { public string PlanPath; public int Artifacts, FirstElement, LastElement; }
        private static readonly Batch Ldm = new Batch { PlanPath = "tools/artwork/land-dragonic-mythic/element-authoring-plan.json", Artifacts = 30, FirstElement = 10, LastElement = 12 };
        private static readonly Batch Six = new Batch { PlanPath = "tools/artwork/metal-crystal-wood-glass-hybrid-tech/element-authoring-plan.json", Artifacts = 60, FirstElement = 13, LastElement = 18 };
        private static Batch _batch = Ldm;
        private static readonly Regex Documents = new Regex(@"^--- !u!\d+ &(-?\d+)[^\n]*\n", RegexOptions.Multiline);

        [Serializable] private sealed class Plan { public int version; public Artifact[] artifacts; public Target[] targets; }
        [Serializable] private sealed class Artifact
        {
            public string path, guid, sha256, kind;
            public int width, height;
        }
        [Serializable] private sealed class Target
        {
            public string path, guid, appendDocuments;
            public Patch[] patches;
        }
        [Serializable] private sealed class Patch { public string documentId, scriptGuid, field, before, after; }

        [MenuItem("Tools/Aevareth/Content/Apply Land Dragonic Mythic Elements")]
        public static void ApplyBatch() => Apply(Ldm);

        [MenuItem("Tools/Aevareth/Content/Apply Metal Crystal Wood Glass Hybrid Tech Elements")]
        public static void ApplySixBatch() => Apply(Six);

        private static void Apply(Batch batch)
        {
            _batch = batch;
            Guard();
            Plan plan = ReadPlan();
            var originals = new Dictionary<string, byte[]>();
            var outputs = new Dictionary<string, byte[]>();
            var changes = new List<string>();
            // Every field, document, asset hash and old reference is checked before importing or writing.
            foreach (var artifact in plan.artifacts) Preflight(artifact);
            foreach (var target in plan.targets)
            {
                CheckPath(target.path);
                Require(File.Exists(target.path), "Missing saved owner: " + target.path);
                Require(GuidAt(target.path) == target.guid, "Saved owner GUID changed: " + target.path);
                var loaded = AssetDatabase.LoadMainAssetAtPath(target.path);
                Require(loaded == null || !EditorUtility.IsDirty(loaded), "Preserve dirty asset: " + target.path);
                byte[] bytes = File.ReadAllBytes(target.path);
                originals.Add(target.path, bytes);
                string source = Encoding.UTF8.GetString(bytes);
                string newline = source.Contains("\r\n") ? "\r\n" : "\n";
                source = source.Replace("\r\n", "\n");
                string result = PrepareTarget(source, target, changes);
                if (result != source) outputs.Add(target.path, Encoding.UTF8.GetBytes(result.Replace("\n", newline)));
            }
            foreach (var artifact in plan.artifacts)
            {
                AssetDatabase.ImportAsset(artifact.path, ImportAssetOptions.ForceSynchronousImport);
                ValidateImported(artifact);
            }
            if (outputs.Count == 0) { Debug.Log("LDM elements: OK"); return; }

            var setup = EditorSceneManager.GetSceneManagerSetup();
            string backup = "Logs/Ldm/authoring-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff");
            Directory.CreateDirectory(backup);
            foreach (var pair in outputs)
            {
                string path = Path.Combine(backup, pair.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, originals[pair.Key]);
            }
            try
            {
                // Release clean loaded owners so an in-memory scene can never overwrite the exact patches.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                foreach (var pair in outputs) File.WriteAllBytes(pair.Key, pair.Value);
                foreach (var pair in outputs) AssetDatabase.ImportAsset(pair.Key, ImportAssetOptions.ForceSynchronousImport);
                foreach (string change in changes) Debug.Log("LDM elements: " + change);
                ValidatePlan(plan);
                Debug.Log("LDM elements: OK");
            }
            catch (Exception error)
            {
                foreach (var pair in outputs) File.WriteAllBytes(pair.Key, originals[pair.Key]);
                foreach (var pair in outputs) AssetDatabase.ImportAsset(pair.Key, ImportAssetOptions.ForceSynchronousImport);
                throw new InvalidOperationException("LDM elements: failed; restored all saved owners. " + error.Message, error);
            }
            finally { if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup); }
        }

        /// <summary>Read-only batch receipt; also proves that a second ApplyBatch would make zero changes.</summary>
        public static void ValidateSixBatch() { _batch = Six; ValidateBatch(); _batch = Ldm; }

        public static void ValidateBatch()
        {
            Guard();
            ValidatePlan(ReadPlan());
            Debug.Log("LDM elements: saved bindings OK");
        }

        /// <summary>Graphics batch only. Samples saved screens with a temporary retained-art fixture, never a new family.</summary>
        public static void CaptureBatch()
        {
            Guard();
            ValidatePlan(ReadPlan());
            string directory = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            Require(!string.IsNullOrWhiteSpace(directory), "Set AEVARETH_PREVIEW_DIR outside Assets.");
            directory = Path.GetFullPath(directory);
            Require(!(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar)
                .StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), "Preview output must be outside Assets.");
            Require(!Directory.Exists(directory) || !Directory.EnumerateFileSystemEntries(directory).Any(), "Use an empty preview output directory.");
            Directory.CreateDirectory(directory);
            var original = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
            var partner = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/flampio.asset");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            Require(original != null && partner != null && map != null, "Missing retained preview fixtures.");
            foreach (var element in new[] { MapElement.Land, MapElement.Dragonic, MapElement.Mythic })
            {
                var fixture = UnityEngine.Object.Instantiate(original);
                fixture.Id = "ldm-preview-" + Elements.AssetKey(element);
                fixture.Element = element;
                fixture.SkillProgression = Array.Empty<string>();
                try
                {
                    var home = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Home/Home.unity");
                    try
                    {
                        var canvas = home.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).Single(c => c.GetComponent<HomeHubScreen>() != null);
                        var hub = canvas.GetComponent<HomeHubScreen>();
                        typeof(HomeHubScreen).GetMethod("RefreshElementTerrace", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                            .Invoke(hub, new object[] { fixture });
                        var hubFields = new SerializedObject(hub);
                        var health = hubFields.FindProperty("_monsterHealthPanel").objectReferenceValue as MonsterHealthPanel;
                        if (health != null) health.SetIdentity(fixture, 1);
                        var glyph = (Image)hubFields.FindProperty("_gildedElement").objectReferenceValue;
                        glyph.sprite = (Sprite)hubFields.FindProperty("_gildedElements").GetArrayElementAtIndex((int)element).objectReferenceValue;
                        glyph.color = MapElementGraphic.ElementColor(element);
                        Capture(canvas, "home", hub.ApplyLayout);

                        var codex = canvas.GetComponentInChildren<MonsterCodexView>(true);
                        var data = new SerializedObject(codex);
                        var catalog = data.FindProperty("_catalog");
                        int index = catalog.arraySize; catalog.arraySize++;
                        catalog.GetArrayElementAtIndex(index).objectReferenceValue = fixture;
                        data.ApplyModifiedPropertiesWithoutUndo();
                        var session = new WorldSession(Path.Combine(JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION")), "ldm-preview.json"));
                        Require(codex.OpenDetail(session, fixture.Id, fixture.Id, null), "Could not open the element preview fixture in Codex.");
                        Capture(canvas, "codex", codex.ApplyLayout);
                    }
                    finally { EditorSceneManager.ClosePreviewScene(home); }

                    var battle = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
                    try
                    {
                        var canvas = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).Single(c => c.GetComponent<BattleScreen>() != null);
                        var screen = canvas.GetComponent<BattleScreen>();
                        var controller = canvas.GetComponentInChildren<ProgressionSequenceController>(true);
                        var layout = canvas.GetComponent<BattleStageLayout>();
                        screen.PreviewBattle(map, original, partner, false);
                        var deployment = canvas.GetComponentsInChildren<BattlePrismDeployment>(true).First();
                        Capture(canvas, "battle-prism", () => { layout.RefreshItemDrawerLayout(); deployment.Preview(element, .5f); });
                        deployment.Cancel();
                        Capture(canvas, "battle-capture", () => { layout.RefreshItemDrawerLayout(); screen.PreviewCaptureResult(fixture, 1, CommerceCatalog.Load().PrismFor(element)); });
                        var receipt = MonsterProgressionRecord.Preview(fixture, MonsterGrowth.ExperienceForLevel(9), MonsterGrowth.ExperienceForLevel(10));
                        Capture(canvas, "progression", () =>
                        {
                            canvas.GetComponent<PortraitFrame>().ApplyLayout();
                            screen.PreviewBattle(map, original, partner, false);
                            screen.PreviewResultModal(fixture, 9, true);
                            controller.Preview(receipt, ProgressionPhase.Evolution, .55f);
                            screen.PreviewResultProgression(new[] { receipt }, 0, .2f);
                        });
                    }
                    finally { EditorSceneManager.ClosePreviewScene(battle); }
                }
                finally { UnityEngine.Object.DestroyImmediate(fixture); }

                void Capture(Canvas canvas, string screen, Action layout)
                {
                    Require(canvas.worldCamera != null, "Missing saved preview camera.");
                    foreach (var size in new[] { new Vector2Int(540, 960), new Vector2Int(540, 1200) })
                        StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, size.x, size.y,
                            Path.Combine(directory, Elements.AssetKey(element) + "-" + screen + "-" + size.x + "x" + size.y + ".png"), layout);
                }
            }
            Debug.Log("LDM element previews: 30 saved-screen captures at " + directory);
        }

        private static void Guard()
        {
            Require(Application.isBatchMode && JourneySavePaths.IsTestSession,
                "Use a closed batch Editor with a fresh AEVARETH_TEST_SESSION token.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Require(PrefabStageUtility.GetCurrentPrefabStage() == null, "Close Prefab Mode before LDM authoring.");
        }

        private static Plan ReadPlan()
        {
            Require(File.Exists(_batch.PlanPath), "Missing additive authoring plan: " + _batch.PlanPath);
            var plan = JsonUtility.FromJson<Plan>(File.ReadAllText(_batch.PlanPath));
            Require(plan != null && plan.version == 1 && plan.artifacts != null && plan.artifacts.Length == _batch.Artifacts &&
                plan.targets != null && plan.targets.Length == 16, "Invalid LDM authoring plan header.");
            Require(plan.targets.Select(t => t.path).Distinct().Count() == plan.targets.Length, "Duplicate LDM saved owner.");
            Require(plan.artifacts.Select(a => a.path).Distinct().Count() == plan.artifacts.Length, "Duplicate LDM artifact.");
            return plan;
        }

        private static string PrepareTarget(string source, Target target, List<string> changes)
        {
            Require(target.patches != null, "Missing patches: " + target.path);
            var oldIds = DocumentIds(source);
            foreach (var patch in target.patches)
            {
                Require(!string.IsNullOrEmpty(patch.field) && !string.IsNullOrEmpty(patch.before) && !string.IsNullOrEmpty(patch.after),
                    "Empty patch: " + target.path);
                var match = Documents.Matches(source).Cast<Match>().SingleOrDefault(m => m.Groups[1].Value == patch.documentId);
                Require(match != null, "Missing/ambiguous saved owner " + target.path + " &" + patch.documentId);
                int next = source.IndexOf("\n--- ", match.Index + match.Length, StringComparison.Ordinal);
                int end = next < 0 ? source.Length : next + 1;
                string document = source.Substring(match.Index, end - match.Index);
                if (!string.IsNullOrEmpty(patch.scriptGuid))
                    Require(document.Contains("m_Script: {fileID: 11500000, guid: " + patch.scriptGuid + ", type: 3}"),
                        "Unexpected component owner: " + target.path + " &" + patch.documentId);
                string field = ReadField(document, patch.field);
                // Applied append patches stay applied when later pipelines (skill runes) append after them.
                if (field == patch.after || field.StartsWith(patch.after, StringComparison.Ordinal)) continue;
                if (SupersededByLaterBatch(target.path, patch, field)) continue;
                Require(field == patch.before, "Unexpected field; no writes performed: " + target.path + " &" + patch.documentId + " " + patch.field);
                int at = document.IndexOf(patch.before, StringComparison.Ordinal);
                Require(at >= 0, "Missing patch field: " + patch.field);
                document = document.Remove(at, patch.before.Length).Insert(at, patch.after);
                source = source.Remove(match.Index, end - match.Index).Insert(match.Index, document);
                changes.Add(target.path + " &" + patch.documentId + " " + patch.field + " appended");
            }
            if (!string.IsNullOrEmpty(target.appendDocuments))
            {
                var newIds = DocumentIds(target.appendDocuments);
                var present = DocumentIds(source);
                int found = newIds.Count(id => present.Contains(id));
                Require(found == 0 || found == newIds.Count, "Partially authored template objects: " + target.path);
                if (found == 0)
                {
                    source = source.TrimEnd('\n') + "\n" + target.appendDocuments;
                    changes.Add(target.path + " authored the batch Prism rows from the saved template");
                }
                // Unity re-sorts documents when it saves the scene; each authored document must survive verbatim, in any order.
                else Require(Regex.Split(target.appendDocuments, @"(?m)^(?=--- !u!)").Where(document => document.Length > 0).All(source.Contains),
                    "Authored template objects changed: " + target.path);
            }
            Require(oldIds.IsSubsetOf(DocumentIds(source)), "Existing saved object IDs were removed: " + target.path);
            return source;
        }

        // A later batch may replace a value this batch set (the Camp row panel height); that later value counts as applied.
        private static bool SupersededByLaterBatch(string path, Patch patch, string field)
        {
            if (_batch != Ldm || !File.Exists(Six.PlanPath)) return false;
            var later = JsonUtility.FromJson<Plan>(File.ReadAllText(Six.PlanPath));
            return later?.targets != null && later.targets.Where(t => t.path == path && t.patches != null).SelectMany(t => t.patches)
                .Any(next => next.documentId == patch.documentId && next.field == patch.field && next.before == patch.after &&
                    (field == next.after || field.StartsWith(next.after, StringComparison.Ordinal)));
        }

        private static string ReadField(string document, string field)
        {
            var match = Regex.Match(document, @"^  " + Regex.Escape(field) + @":[^\n]*\n(?:(?:    |  -)[^\n]*\n)*", RegexOptions.Multiline);
            Require(match.Success, "Missing saved field " + field);
            return match.Value;
        }

        private static HashSet<string> DocumentIds(string text)
        {
            var ids = Documents.Matches(text).Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            Require(ids.Distinct().Count() == ids.Length, "Duplicate serialized object ID in LDM owner.");
            return new HashSet<string>(ids);
        }

        private static void Preflight(Artifact artifact)
        {
            CheckPath(artifact.path);
            Require(File.Exists(artifact.path), "Missing supporting asset: " + artifact.path);
            Require(GuidAt(artifact.path) == artifact.guid, "Supporting asset GUID changed: " + artifact.path);
            using (var hash = SHA256.Create())
            {
                string actual = BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(artifact.path))).Replace("-", "").ToLowerInvariant();
                Require(actual == artifact.sha256, "Supporting asset changed; review provenance before authoring: " + artifact.path);
            }
        }

        private static void ValidateImported(Artifact artifact)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(artifact.path);
            Require(asset != null, "Could not import " + artifact.path);
            if (artifact.kind == "sprite")
            {
                var texture = asset as Texture2D;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(artifact.path);
                Require(texture != null && sprite != null, "Missing sprite import: " + artifact.path);
                Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id) && guid == artifact.guid && id == 21300000,
                    "Expected a single authored sprite with local ID 21300000: " + artifact.path);
                var importer = AssetImporter.GetAtPath(artifact.path) as TextureImporter;
                Require(importer != null && importer.spriteImportMode == SpriteImportMode.Single, "Expected single-sprite importer: " + artifact.path);
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                Require(width == artifact.width && height == artifact.height, "Source image size changed: " + artifact.path);
            }
            else if (artifact.kind == "audio") Require(asset is AudioClip clip && clip.length > 0, "Missing audio: " + artifact.path);
            else if (artifact.kind == "preset")
            {
                var preset = asset as ElementalVfxPreset;
                Require(preset != null && (int)preset.Element >= _batch.FirstElement && (int)preset.Element <= _batch.LastElement && preset.ParticleMaterial != null &&
                    preset.ChargeMask != null && preset.DeliveryMask != null && preset.ImpactMask != null && preset.AftermathMask != null,
                    "Incomplete new elemental preset: " + artifact.path);
            }
            else Require(artifact.kind == "material" && asset is Material material && material.shader != null,
                "Missing elemental material/shader: " + artifact.path);
        }

        private static void ValidatePlan(Plan plan)
        {
            foreach (var artifact in plan.artifacts) { Preflight(artifact); ValidateImported(artifact); }
            foreach (var target in plan.targets)
            {
                Require(GuidAt(target.path) == target.guid, "Saved owner GUID changed: " + target.path);
                string source = File.ReadAllText(target.path).Replace("\r\n", "\n");
                var changes = new List<string>();
                Require(PrepareTarget(source, target, changes) == source && changes.Count == 0,
                    "Saved additions are not applied: " + target.path);
            }
        }

        private static string GuidAt(string path)
        {
            Require(File.Exists(path + ".meta"), "Missing metadata: " + path);
            var match = Regex.Match(File.ReadAllText(path + ".meta"), @"^guid: ([0-9a-f]{32})\s*$", RegexOptions.Multiline);
            Require(match.Success, "Malformed metadata: " + path);
            return match.Groups[1].Value;
        }

        private static void CheckPath(string path)
        {
            Require(!string.IsNullOrEmpty(path) && path.StartsWith(Root, StringComparison.Ordinal) && !path.Contains("..") && !path.Contains('\\'),
                "Invalid LDM asset path: " + path);
        }
        private static void Require(bool valid, string message)
        { if (!valid) throw new InvalidOperationException("LDM elements: " + message); }
    }
}
