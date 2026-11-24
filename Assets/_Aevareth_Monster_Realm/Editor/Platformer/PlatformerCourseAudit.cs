using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using System.Text;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Read-only audit of the saved platformer courses. It opens each course prefab in memory, writes a
    /// JSON report outside Assets and never saves an asset, scene or player document.
    /// </summary>
    public static class PlatformerCourseAudit
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Prefabs/";

        public static readonly string[] WorldIds = PostgameRules.WorldIds.Concat(PlatformerWorldSceneAuthoring.AdditionalWorldIds)
            .Concat(PlatformerWorldSceneAuthoring.ConvergenceWorldIds).ToArray();

        public static readonly string[] CoursePrefabs =
        {
            "VerdantCourse.prefab", "TideglassPlaceholder.prefab", "EmberfallPeaksCourse.prefab", "ZephyrHeightsCourse.prefab",
            "StormforgeReachCourse.prefab", "FrostveilExpanseCourse.prefab", "DawnspireSanctuaryCourse.prefab",
            "UmbralHollowCourse.prefab", "VenomfenMarshCourse.prefab", "AstralReverieCourse.prefab",
            "TerraCrownBadlandsCourse.prefab", "DragonspireAerieCourse.prefab", "MythveilGardensCourse.prefab",
            "EmberfrostRiftCourse.prefab", "SteelcrestCitadelCourse.prefab", "SapphireSpiresCourse.prefab", "PrismtideLagoonCourse.prefab",
            "CedarheartGroveCourse.prefab", "StormrootWildsCourse.prefab", "ClearpaneTerracesCourse.prefab", "NeonvaultSanctumCourse.prefab",
            "TwinfoldConfluenceCourse.prefab", "PsionicCrystalNexusCourse.prefab", "EclipseEternumCourse.prefab",
            "AevarethOriginRealmCourse.prefab"
        };

        [MenuItem("Tools/Aevareth/Platformer/Audit Story Courses (Read Only)")]
        public static void Run()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_AUDIT_DIR");
            if (string.IsNullOrEmpty(output) ||
                Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Set AEVARETH_AUDIT_DIR to a folder outside Assets.");
            Directory.CreateDirectory(output);
            foreach (string file in CoursePrefabs)
            {
                var course = PrefabUtility.LoadPrefabContents(Root + file);
                try { File.WriteAllText(Path.Combine(output, Path.GetFileNameWithoutExtension(file) + ".json"), Describe(course), new UTF8Encoding(false)); }
                finally { PrefabUtility.UnloadPrefabContents(course); }
            }
            Debug.Log("COURSE_AUDIT_WRITTEN " + output);
        }

        private static string Describe(GameObject course)
        {
            var sb = new StringBuilder();
            sb.Append("{\"course\":\"").Append(course.name).Append("\"");
            var motor = course.GetComponentInChildren<PlatformerMotor>(true);
            var body = motor != null ? motor.GetComponent<Rigidbody2D>() : null;
            sb.Append(",\"player\":").Append(body != null ? Vec(body.transform.position) : "null");

            sb.Append(",\"points\":[");
            bool first = true;
            foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>(true))
            {
                var fields = new SerializedObject(point);
                var checkpoint = fields.FindProperty("_checkpoint").objectReferenceValue as Transform;
                var chest = fields.FindProperty("_chest").objectReferenceValue as PlatformerTreasureChest;
                var box = point.GetComponent<BoxCollider2D>();
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(point.name))
                  .Append(",\"world\":").Append(Str(fields.FindProperty("_worldId").stringValue))
                  .Append(",\"loc\":").Append(Str(fields.FindProperty("_locationId").stringValue))
                  .Append(",\"alt\":").Append(Str(fields.FindProperty("_alternativeLocationId").stringValue))
                  .Append(",\"only\":").Append(fields.FindProperty("_onlyWhenAvailable").boolValue ? "true" : "false")
                  .Append(",\"active\":").Append(point.gameObject.activeInHierarchy ? "true" : "false")
                  .Append(",\"pos\":").Append(Vec(point.transform.position))
                  .Append(",\"check\":").Append(checkpoint != null ? Vec(checkpoint.position) : "null")
                  .Append(",\"trigger\":").Append(box != null ? Box(box) : "null")
                  .Append(",\"chest\":").Append(chest != null ? Str(chest.name) : "null").Append('}');
            }
            sb.Append("]");

            sb.Append(",\"chests\":[");
            first = true;
            foreach (var chest in course.GetComponentsInChildren<PlatformerTreasureChest>(true))
            {
                var animator = new SerializedObject(chest).FindProperty("_animator").objectReferenceValue as Animator;
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(chest.name)).Append(",\"pos\":").Append(Vec(chest.transform.position))
                  .Append(",\"animator\":").Append(animator != null ? "true" : "false")
                  .Append(",\"controller\":").Append(Str(animator != null && animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : ""))
                  .Append(",\"active\":").Append(chest.gameObject.activeInHierarchy ? "true" : "false").Append('}');
            }
            sb.Append("]");

            sb.Append(",\"chestArt\":[");
            first = true;
            foreach (var renderer in course.GetComponentsInChildren<SpriteRenderer>(true))
            {
                string spriteName = renderer.sprite != null ? renderer.sprite.name : "";
                if (renderer.name.IndexOf("chest", StringComparison.OrdinalIgnoreCase) < 0 &&
                    spriteName.IndexOf("chest", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(HierarchyPath(renderer.transform, course.transform)))
                  .Append(",\"sprite\":").Append(Str(spriteName))
                  .Append(",\"pos\":").Append(Vec(renderer.transform.position))
                  .Append(",\"active\":").Append(renderer.gameObject.activeInHierarchy ? "true" : "false").Append('}');
            }
            sb.Append("]");

            sb.Append(",\"solids\":[");
            first = true;
            foreach (var box in course.GetComponentsInChildren<BoxCollider2D>(true))
            {
                if (box.isTrigger || box.GetComponentInParent<PlatformerMotor>() != null) continue;
                var renderer = box.GetComponent<SpriteRenderer>();
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(HierarchyPath(box.transform, course.transform)))
                  .Append(",\"layer\":").Append(box.gameObject.layer)
                  .Append(",\"active\":").Append(box.gameObject.activeInHierarchy && box.enabled ? "true" : "false")
                  .Append(",\"effector\":").Append(box.usedByEffector ? "true" : "false")
                  .Append(",\"visual\":").Append(renderer != null && renderer.enabled ? Str(renderer.sprite != null ? renderer.sprite.name : "(none)") : "null")
                  .Append(",\"box\":").Append(Box(box)).Append('}');
            }
            sb.Append("]");

            sb.Append(",\"ladders\":[");
            first = true;
            foreach (var ladder in course.GetComponentsInChildren<PlatformerLadder>(true))
            {
                var box = ladder.GetComponent<BoxCollider2D>();
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(ladder.name)).Append(",\"box\":").Append(box != null ? Box(box) : "null").Append('}');
            }
            sb.Append("]");

            sb.Append(",\"actors\":[");
            first = true;
            var presentation = course.GetComponent<PlatformerStoryPresentation>();
            if (presentation != null)
            {
                var actors = new SerializedObject(presentation).FindProperty("_actors");
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                    var renderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
                    if (!first) sb.Append(','); first = false;
                    sb.Append("{\"visual\":").Append(Str(visual != null ? visual.name : ""))
                      .Append(",\"sprite\":").Append(Str(renderer != null && renderer.sprite != null ? renderer.sprite.name : ""))
                      .Append(",\"identity\":").Append(Str(actor.FindPropertyRelative("Identity").stringValue))
                      .Append(",\"loc\":").Append(Str(actor.FindPropertyRelative("LocationId").stringValue))
                      .Append(",\"alt\":").Append(Str(actor.FindPropertyRelative("AlternativeLocationId").stringValue))
                      .Append(",\"pos\":").Append(visual != null ? Vec(visual.transform.position) : "null")
                      .Append(",\"hasTrigger\":").Append(actor.FindPropertyRelative("Trigger").objectReferenceValue != null ? "true" : "false").Append('}');
                }
            }
            sb.Append("]");

            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            int routes = 0;
            if (guide != null)
            {
                var array = new SerializedObject(guide).FindProperty("_routes");
                routes = array.arraySize;
            }
            sb.Append(",\"guide\":").Append(guide != null ? "true" : "false").Append(",\"routes\":").Append(routes);
            sb.Append('}');
            return sb.ToString();
        }

        private static string Vec(Vector3 value) => "[" + F(value.x) + "," + F(value.y) + "]";
        private static string F(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        private static string Box(BoxCollider2D box)
        {
            Vector3 center = box.transform.TransformPoint(box.offset);
            Vector3 scale = box.transform.lossyScale;
            return "{\"c\":" + Vec(center) + ",\"s\":[" + F(box.size.x * Mathf.Abs(scale.x)) + "," + F(box.size.y * Mathf.Abs(scale.y)) +
                "],\"rot\":" + F(box.transform.eulerAngles.z) + "}";
        }

        private static string HierarchyPath(Transform transform, Transform stop)
        {
            var names = new List<string>();
            for (var cursor = transform; cursor != null && cursor != stop; cursor = cursor.parent) names.Add(cursor.name);
            names.Reverse();
            return string.Join("/", names);
        }

        private static string Str(string value) =>
            "\"" + (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
