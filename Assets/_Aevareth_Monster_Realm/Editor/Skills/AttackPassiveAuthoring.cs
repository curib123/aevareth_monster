using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static class AttackPassiveAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Icons = Root + "Art/UI/Generated/Icons/";

        [MenuItem("Tools/Aevareth/Skills/Author Attack Passive Icons and Learnsets")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");

            BattleStatusHudAuthoring.ApplyBatch();
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "Scenes/Battle/Battle.unity", OpenSceneMode.Single);
                bool changed = false;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var row in root.GetComponentsInChildren<BattleStatusIndicatorRow>(true))
                    changed |= AuthorMark(row.Buff) | AuthorMark(row.Debuff);
                if (changed && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + scene.path);
                AuthorGuide(scene);
            }
            finally { StartupSceneBuilder.RestoreScenes(previous); }

            MigrateLearnsets();
            UpdatePresentations();
            AssetDatabase.SaveAssets();
        }

        private static bool AuthorMark(SkillBuffHitIndicators group)
        {
            var fields = new SerializedObject(group);
            var target = fields.FindProperty("_statTemplate");
            if (target.objectReferenceValue is SkillStatIcon authored)
            {
                var iconFields = new SerializedObject(authored);
                var arrow = (Image)iconFields.FindProperty("_arrow").objectReferenceValue;
                var value = (Text)iconFields.FindProperty("_value").objectReferenceValue;
                if (arrow.rectTransform.anchorMax.x == 1f && value.rectTransform.anchorMin.x == 0f &&
                    value.rectTransform.anchorMax.x == 1f) return false;
                LayoutMark(arrow, value);
                return true;
            }
            var unit = (Image)fields.FindProperty("_unit").objectReferenceValue;
            target.objectReferenceValue = AuthorIcon(unit, unit.gameObject.AddComponent<SkillStatIcon>(), null);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static void AuthorGuide(Scene battle)
        {
            string path = Root + "Resources/" + SkillStatIcon.ResourcePath + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<SkillStatIcon>(path) != null) return;
            var caption = battle.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SkillCardPanel>(true))
                .Select(panel => new SerializedObject(panel).FindProperty("_effect").objectReferenceValue as Text)
                .First(value => value != null);
            var root = new GameObject("Skill Stat Effect", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(SkillStatIcon));
            try
            {
                root.layer = caption.gameObject.layer;
                var image = root.GetComponent<Image>();
                image.color = Color.clear;
                image.raycastTarget = false;
                Region(image.rectTransform, .26f, .07f, .98f, .24f);
                AuthorIcon(image, root.GetComponent<SkillStatIcon>(), caption);
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + path);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static SkillStatIcon AuthorIcon(Image unit, SkillStatIcon view, Text caption)
        {
            bool mark = caption == null;
            Image stat = mark ? unit : Child<Image>(unit.transform, "Stat");
            Image arrow = Child<Image>(unit.transform, "Direction");
            Text value = Child<Text>(unit.transform, "Effect Values");
            stat.raycastTarget = arrow.raycastTarget = value.raycastTarget = false;
            stat.preserveAspect = arrow.preserveAspect = true;
            arrow.sprite = Sprite("States/state_arrow.png");
            if (mark)
            {
                LayoutMark(arrow, value);
            }
            else
            {
                Left(stat.rectTransform, 0, 29);
                Left(arrow.rectTransform, 29, 19);
                Region(value.rectTransform, 0, 0, 1, 1);
                value.rectTransform.offsetMin = new Vector2(54, 0);
            }
            value.font = caption != null ? caption.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            value.color = caption != null ? caption.color : Color.white;
            value.fontSize = mark ? 18 : 26;
            value.fontStyle = FontStyle.Bold;
            value.alignment = mark ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            value.horizontalOverflow = HorizontalWrapMode.Overflow;
            value.verticalOverflow = VerticalWrapMode.Overflow;
            if (mark)
            {
                var outline = value.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.02f, .03f, .05f, 1);
                outline.effectDistance = new Vector2(1, -1);
            }

            var fields = new SerializedObject(view);
            fields.FindProperty("_stat").objectReferenceValue = stat;
            fields.FindProperty("_arrow").objectReferenceValue = arrow;
            fields.FindProperty("_value").objectReferenceValue = value;
            var icons = fields.FindProperty("_stats");
            var paths = new[] { "Stats/stat_hp.png", "Stats/stat_attack.png", "Stats/stat_defense.png", "States/state_target.png" };
            icons.arraySize = paths.Length;
            for (int i = 0; i < paths.Length; i++) icons.GetArrayElementAtIndex(i).objectReferenceValue = Sprite(paths[i]);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static void LayoutMark(Image arrow, Text value)
        {
            Region(arrow.rectTransform, .55f, .60f, 1f, 1.08f);
            Region(value.rectTransform, 0f, -.16f, 1f, .26f);
        }

        private static T Child<T>(Transform parent, string name) where T : Graphic
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
            child.layer = parent.gameObject.layer;
            child.transform.SetParent(parent, false);
            return child.GetComponent<T>();
        }

        private static Sprite Sprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(Icons + path)
            ?? throw new InvalidOperationException("Missing stat guide art " + path);

        private static void Region(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Left(RectTransform rect, float left, float width)
        {
            Region(rect, 0, 0, 0, 1);
            rect.offsetMin = new Vector2(left, 0);
            rect.offsetMax = new Vector2(left + width, 0);
        }

        private static void MigrateLearnsets()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data" }))
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                var original = monster.SkillProgression;
                var mapped = original.Select(BattleSkills.MigrateRetiredId).ToArray();
                if (original.SequenceEqual(mapped)) continue;
                var reserved = new HashSet<string>(mapped, StringComparer.Ordinal);
                var ids = new List<string>(original.Length);
                var levels = new List<int>(original.Length);
                for (int i = 0; i < mapped.Length; i++)
                {
                    int level = monster.SkillUnlockLevels.Length == original.Length ? monster.SkillUnlockLevels[i] : i == 0 ? 1 : i * 5;
                    string id = mapped[i];
                    if (!BattleSkills.IsAvailable(id) || ids.Contains(id))
                    {
                        var replacement = BattleSkills.Find(id);
                        var preferredElement = replacement?.Element ?? monster.Element;
                        int preferredPower = replacement?.PowerPercent ?? 85;
                        id = BattleSkills.All
                            .Where(skill => skill.DealsDamage && skill.UnlockLevel <= level && !reserved.Contains(skill.Id))
                            .OrderBy(skill => skill.Element != preferredElement)
                            .ThenBy(skill => skill.Element != monster.Element)
                            .ThenBy(skill => Math.Abs(skill.PowerPercent - preferredPower))
                            .ThenBy(skill => skill.Id, StringComparer.Ordinal).FirstOrDefault()?.Id;
                    }
                    if (string.IsNullOrEmpty(id))
                        throw new InvalidOperationException(monster.Id + " needs an attack for level " + level);
                    ids.Add(id);
                    levels.Add(level);
                    reserved.Add(id);
                }
                ElementalLearnsetAuthoring.Write(monster, ids.ToArray(), levels.ToArray());
                changed++;
            }
            Debug.Log("Migrated attack passives in " + changed + " monster learnsets.");
        }

        private static void UpdatePresentations()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(Root + "Data/Adventure/Skills/ElementalSkillPresentations.asset");
            var field = new SerializedObject(catalog).FindProperty("_prefabs");
            var active = new List<BattleSkillPresentation>();
            int retired = 0;
            for (int i = 0; i < field.arraySize; i++)
            {
                var presentation = field.GetArrayElementAtIndex(i).objectReferenceValue as BattleSkillPresentation;
                if (presentation == null) continue;
                var skill = BattleSkills.Find(presentation.SkillId);
                if (skill == null && BattleSkills.MigrateRetiredId(presentation.SkillId) != presentation.SkillId)
                {
                    retired++;
                    Debug.Log("Retired status presentation " + AssetDatabase.GetAssetPath(presentation));
                    continue;
                }
                active.Add(presentation);
                if (skill == null || !skill.DealsDamage) continue;
                var kind = new SerializedObject(presentation).FindProperty("_kind");
                if (kind.intValue == (int)skill.Kind && presentation.GetComponentInChildren<SkillStatusPresentation>(true) == null) continue;
                string path = AssetDatabase.GetAssetPath(presentation);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var fields = new SerializedObject(root.GetComponent<BattleSkillPresentation>());
                    fields.FindProperty("_kind").intValue = (int)skill.Kind;
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    foreach (var status in root.GetComponentsInChildren<SkillStatusPresentation>(true))
                        Object.DestroyImmediate(status.gameObject);
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            if (retired == 0) return;
            catalog.Configure(active.ToArray());
            EditorUtility.SetDirty(catalog);
        }
    }
}
