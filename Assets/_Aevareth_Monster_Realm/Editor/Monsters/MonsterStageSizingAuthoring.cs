using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Narrow, explicit migration of existing monster art sockets; no hierarchy rebuild.</summary>
    public static partial class MonsterStageSizingAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string PolicyPath = Root + "Resources/Aevareth/UI/MonsterStageSizing.asset";

        [MenuItem("Tools/Aevareth/Monsters/Limit Active Stage Presentation")]
        public static void AuthorActiveStagePresentation()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                MonsterCodexBuilder.LimitStageButtons();
                WorldSceneBackdropAuthoring.LimitMonsterStages();
                LimitCourseSpriteOverrides();
            }
            finally
            {
                if (setup.Any(item => item.isActive && item.isLoaded && !string.IsNullOrEmpty(item.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static void LimitCourseSpriteOverrides()
        {
            var sizing = AssetDatabase.LoadAssetAtPath<MonsterStageSizing>(PolicyPath);
            if (sizing == null) throw new InvalidOperationException("Missing saved monster sizing policy.");
            var worldIds = new[] { "Astral Reverie", "Dawnspire Sanctuary", "Frostveil Expanse", "Stormforge Reach", "Umbral Hollow", "Venomfen Marsh" };
            foreach (string world in worldIds)
            {
                string path = Root + "Scenes/Platformer/" + world + ".unity";
                string before = File.ReadAllText(path);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                bool changed = false;
                foreach (var renderer in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SpriteRenderer>(true)))
                {
                    if (!sizing.TryGetForm(renderer.sprite, out MonsterStageSizing.SpriteForm form) ||
                        form.Stage <= MonsterGrowth.MaxEvolutionStage || form.Monster.IsRemovedFromRoster) continue;
                    var replacement = form.Monster.GetFrontForLevel(MonsterGrowth.MaxLevel);
                    changed |= UpdateWorldEncounterSprite(renderer.gameObject, replacement, sizing);
                }
                if (!changed) continue;
                SaveOnlySceneFields(scene, before, "m_Modification");
            }
        }

        internal static void SaveOnlySceneFields(Scene scene, string before, params string[] fields)
        {
            string path = scene.path;
            var encoding = new UTF8Encoding(false);
            try
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + path);
                string authored = MonsterCanonicalSpriteAuthoring.MergeAuthoredFields(before, File.ReadAllText(path), fields);
                File.WriteAllText(path, authored, encoding);
            }
            catch
            {
                File.WriteAllText(path, before, encoding);
                throw;
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        [MenuItem("Tools/Aevareth/Monsters/Author Evolution Stage Sizes")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var policy = AssetDatabase.LoadAssetAtPath<MonsterStageSizing>(PolicyPath);
            if (policy == null)
            {
                policy = ScriptableObject.CreateInstance<MonsterStageSizing>();
                AssetDatabase.CreateAsset(policy, PolicyPath);
            }
            else if (EditorUtility.IsDirty(policy)) throw new InvalidOperationException("Save or discard Inspector edits before authoring the sizing policy.");
            // Upgrade only the known unfinished prototype values; retain subsequent Inspector tuning.
            if (policy.StageScales != null && policy.StageScales.SequenceEqual(new[] { .6f, .75f, .9f, 1.05f, 1.2f }))
                policy.StageScales = new[] { .5f, .67f, .85f, 1.1f, 1.4f };
            if (policy.WorldReferenceSize == new Vector2(2.1f, 2.1f)) policy.WorldReferenceSize = new Vector2(2.5f, 2.5f);
            BakeForms(policy);
            if (!policy.IsValid(out string error)) throw new InvalidOperationException(error);
            EditorUtility.SetDirty(policy); AssetDatabase.SaveAssetIfDirty(policy);
            BindBattle(policy);
            int count = AuthorWorlds(policy);
            AssetDatabase.SaveAssets();
            Debug.Log("EVOLUTION_SIZES_AUTHORED monster sockets=" + count);
        }

        public static void BakeForms(MonsterStageSizing policy)
        {
            var forms = new Dictionary<Sprite, MonsterStageSizing.SpriteForm>();
            foreach (var monster in AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).OrderBy(monster => monster.Id, StringComparer.Ordinal))
            {
                foreach (var frames in new[] { monster.EvolutionFront, monster.EvolutionBack })
                    for (int i = 0; i < (frames?.Length ?? 0); i++) Add(frames[i], monster, i + 1);
                if (monster.Front != null && !forms.ContainsKey(monster.Front)) Add(monster.Front, monster, monster.GetEvolutionStage(1));
                if (monster.Back != null && !forms.ContainsKey(monster.Back)) Add(monster.Back, monster, monster.GetEvolutionStage(1));
            }
            policy.Forms = forms.Values.ToArray(); policy.InvalidateCache();
            void Add(Sprite sprite, MonsterDefinition monster, int stage)
            {
                if (sprite == null) throw new InvalidOperationException("Retain and configure every produced form: " + monster.Id + "/" + stage);
                if (forms.TryGetValue(sprite, out var previous))
                {
                    if (previous.Monster != monster || previous.Stage != stage) throw new InvalidOperationException("Ambiguous monster form metadata: " + sprite.name);
                    return;
                }
                forms.Add(sprite, new MonsterStageSizing.SpriteForm { Sprite = sprite, Monster = monster, Stage = stage });
            }
        }

        public static Dictionary<Sprite, int> SpriteStages()
        {
            var result = new Dictionary<Sprite, int>();
            foreach (string guid in AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" }))
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var frames in new[] { monster.EvolutionFront, monster.EvolutionBack })
                    for (int i = 0; i < frames.Length; i++) if (frames[i] != null) result[frames[i]] = i + 1;
                if (monster.Front != null && !result.ContainsKey(monster.Front)) result[monster.Front] = 1;
                if (monster.Back != null && !result.ContainsKey(monster.Back)) result[monster.Back] = 1;
            }
            return result;
        }

        public static bool FitWorld(SpriteRenderer renderer, Vector2 maximum)
        {
            Rect visible = CommerceUiTheme.Load().VisibleBounds(renderer.sprite);
            Bounds bounds = renderer.sprite.bounds;
            var foot = new Vector3(bounds.min.x + bounds.size.x * visible.center.x, bounds.min.y + bounds.size.y * visible.yMin, 0);
            Vector3 ground = renderer.transform.TransformPoint(foot);
            Vector3 scale = renderer.transform.lossyScale;
            Vector2 size = new Vector2(bounds.size.x * visible.width * Mathf.Abs(scale.x), bounds.size.y * visible.height * Mathf.Abs(scale.y));
            float factor = Mathf.Min(maximum.x / size.x, maximum.y / size.y);
            if (Mathf.Abs(factor - 1f) < .0001f) return false;
            renderer.transform.localScale *= factor;
            renderer.transform.position += ground - renderer.transform.TransformPoint(foot);
            return true;
        }

        private static void BindBattle(MonsterStageSizing policy)
        {
            string path = Root + "Scenes/Battle/Battle.unity";
            string before = File.ReadAllText(path);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var layout = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var fields = new SerializedObject(layout);
                if (fields.FindProperty("_monsterSizing").objectReferenceValue == policy) return;
                fields.FindProperty("_monsterSizing").objectReferenceValue = policy;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save battle stage sizes.");
                string saved = File.ReadAllText(path);
                string reference = Regex.Match(saved, @"(?m)^  _monsterSizing:[^\r\n]*").Value;
                string merged = Regex.Replace(before, BlockPattern, match =>
                {
                    if (!match.Value.Contains("  _elementGroundAnchors:")) return match.Value;
                    if (match.Value.Contains("  _monsterSizing:")) return Regex.Replace(match.Value, @"(?m)^  _monsterSizing:[^\r\n]*", reference);
                    return Regex.Replace(match.Value, @"(?m)^  _elementGroundAnchors:", reference + "\n  _elementGroundAnchors:");
                });
                File.WriteAllText(path, merged, new UTF8Encoding(false));
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        private const string BlockPattern = @"(?ms)^--- !u!\d+ &(-?\d+)\r?\n.*?(?=^--- !u!|\z)";
    }
}
