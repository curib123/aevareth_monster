using System;
using System.IO;
using System.Linq;
using System.Text;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit additive encounter authoring for one successor world at a time.</summary>
    public static partial class PlatformerWorldEncounterAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] WorldIds = { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights",
            "stormforge-reach", "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };
        private static readonly string[] BossMonsters = { "tuskroot", "tideclaw", "pyrekit", "zephmoth", "voltalet",
            "snowlet", "prismwyr", "vesperbat", "venslug", "somni" };
        [MenuItem("Tools/Aevareth/Platformer/Refresh Saved Boss Visuals")]
        public static void RefreshSavedBossVisuals()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            var worlds = RealmAdventureCatalog.Load().Worlds;
            for (int index = 0; index < PlatformerCourseAudit.WorldIds.Length; index++)
            {
                string worldId = PlatformerCourseAudit.WorldIds[index];
                var map = worlds.Single(value => value.Id == worldId);
                if (map.IsEndless) continue;
                var node = map.Nodes.Single(value => value.Id == map.GuardianChallengeNodeId);
                if (node.Trigger != NodeTrigger.Boss || !node.TryGetTrainerTeam(out var team, out _))
                    throw new InvalidOperationException("The saved boss is unavailable: " + worldId);
                string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[index];
                string before = File.ReadAllText(path);
                var encoding = new UTF8Encoding(false);
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var presenter = course.GetComponent<PlatformerStoryPresentation>();
                    if (presenter == null) throw new InvalidOperationException("The saved course presenter is missing: " + worldId);
                    var visual = FindMonsterVisual(presenter, worldId, node.Id);
                    if (visual == null) throw new InvalidOperationException("The saved boss actor is missing: " + worldId);
                    var renderer = visual.GetComponentInChildren<SpriteRenderer>(true);
                    Sprite desired = team[0].Monster.GetFrontForLevel(team[0].Level);
                    bool changed = renderer == null || renderer.sprite != desired;
                    if (changed) SetMonsterVisual(presenter, worldId, node.Id, team[0].Monster, team[0].Level);
                    if (string.IsNullOrEmpty(map.CampaignGuardianNodeId))
                    {
                        foreach (var caption in visual.GetComponentsInChildren<TextMesh>(true))
                        {
                            if (caption.text == node.Title) continue;
                            caption.text = node.Title;
                            changed = true;
                        }
                    }
                    if (!changed) continue;
                    if (PrefabUtility.SaveAsPrefabAsset(course, path) == null)
                        throw new InvalidOperationException("Could not save the existing boss visual: " + path);
                    string authored = MonsterCanonicalSpriteAuthoring.MergeAuthoredFields(before, File.ReadAllText(path),
                        "m_Sprite", "m_LocalPosition", "m_LocalScale", "m_Text");
                    File.WriteAllText(path, authored, encoding);
                }
                catch { File.WriteAllText(path, before, encoding); throw; }
                finally { PrefabUtility.UnloadPrefabContents(course); }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        // The explicit presentation pass can restore a compatible historical boss binding.
        public static bool ConfigureMap(MapDefinition map)
        {
            var node = ValidateMap(map, out var boss);
            if (node.TrainerMonster == boss) return false;
            node.TrainerMonster = boss;
            EditorUtility.SetDirty(map);
            return true;
        }

        public static void ConfigureCourse(GameObject course, MapDefinition map)
        {
            var node = ValidateMap(map, out var boss);
            if (node.TrainerMonster != boss || course == null || course.transform.Find("Authored Campaign Course") == null)
                throw new InvalidOperationException("Configure the selected authored campaign course and its boss first.");
            var presenter = course.GetComponent<PlatformerStoryPresentation>();
            if (presenter == null || !course.GetComponentsInChildren<PlatformerStoryPoint>(true).Any(point => point.Matches(map.Id, node.Id)))
                throw new InvalidOperationException("Preserve the course's saved boss actor and checkpoint.");
            SetMonsterVisual(presenter, map.Id, node.Id, boss, node.Level);
        }

        internal static SpriteRenderer SetMonsterVisual(PlatformerStoryPresentation presenter, string worldId, string locationId, MonsterDefinition monster, int level)
        {
            Sprite sprite = monster.GetFrontForLevel(level);
            var visual = FindMonsterVisual(presenter, worldId, locationId);
            var renderer = visual != null ? visual.GetComponentInChildren<SpriteRenderer>(true) : null;
            if (renderer == null || sprite == null) throw new InvalidOperationException("The canonical encounter needs exactly one authored actor visual: " + locationId);
            renderer.sprite = sprite;
            renderer.transform.localScale = Vector3.one;
            renderer.transform.localPosition = Vector3.zero;
            var art = renderer.transform.parent;
            var theme = CommerceUiTheme.Load();
            Rect visible = theme != null ? theme.VisibleBounds(sprite) : new Rect(0, 0, 1, 1);
            var sizing = MonsterStageSizing.Load();
            if (sizing != null) visible = sizing.VisibleBounds(sprite, visible);
            Vector2 contact = sizing != null ? sizing.GroundContact(sprite, visible) : new Vector2(visible.center.x, visible.yMin);
            Bounds bounds = sprite.bounds; float scale = 2.1f / Mathf.Max(.01f, bounds.size.y * visible.height);
            art.localScale = Vector3.one * scale;
            art.localPosition = new Vector3(-(bounds.min.x + bounds.size.x * contact.x) * scale,
                -(bounds.min.y + bounds.size.y * contact.y) * scale, 0f);
            if (sizing != null) MonsterStageSizingAuthoring.FitWorld(renderer, sizing);
            return renderer;
        }

        private static GameObject FindMonsterVisual(PlatformerStoryPresentation presenter, string worldId, string locationId)
        {
            var actors = new SerializedObject(presenter).FindProperty("_actors");
            var matches = Enumerable.Range(0, actors.arraySize).Select(i => actors.GetArrayElementAtIndex(i))
                .Where(actor => actor.FindPropertyRelative("WorldId").stringValue == worldId &&
                    actor.FindPropertyRelative("LocationId").stringValue == locationId).ToArray();
            return matches.Length == 1 ? matches[0].FindPropertyRelative("Visual").objectReferenceValue as GameObject : null;
        }

        private static MapNodeDefinition ValidateMap(MapDefinition map, out MonsterDefinition boss)
        {
            int index = map != null ? Array.IndexOf(WorldIds, map.Id) : -1;
            if (index <= 0 || map.Element != (MapElement)index || map.Nodes == null || map.Nodes.Any(node => node == null) ||
                map.Nodes.Select(node => node.Id).Distinct(StringComparer.Ordinal).Count() != map.Nodes.Length)
                throw new InvalidOperationException("Select one canonical successor world; Verdant Reach is preserved unchanged.");
            boss = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + BossMonsters[index] + ".asset");
            if (boss == null || boss.Id != BossMonsters[index] || boss.Element != map.Element || boss.IsRemovedFromRoster ||
                boss.Front == null || boss.LockedEvolutionStage != 0 || boss.ResolveEncounterLevel(7) != 7)
                throw new InvalidOperationException("Preserve the authored world boss and encounter levels.");
            var node = map.Nodes.Single(item => item.Id == "guardian");
            if (node.Trigger != NodeTrigger.Boss || !node.IsStory || node.Level <= 1 || node.Level > MonsterGrowth.MaxLevel ||
                node.RequiresCapture || (node.TrainerTeam != null && node.TrainerTeam.Length != 0) ||
                string.IsNullOrWhiteSpace(node.RequiredStoryFlag) || node.PrerequisiteNodeIds == null || node.PrerequisiteNodeIds.Length == 0 ||
                node.TrainerMonster == null || node.TrainerMonster != boss &&
                    (!node.TrainerMonster.IsRemovedFromRoster || node.TrainerMonster.Element != map.Element))
                throw new InvalidOperationException("Preserve the final boss's authored level, story gates and single-monster encounter.");
            return node;
        }
    }
}
