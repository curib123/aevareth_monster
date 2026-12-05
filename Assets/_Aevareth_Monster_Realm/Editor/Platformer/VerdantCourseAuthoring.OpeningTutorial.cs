using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class VerdantCourseAuthoring
    {
        private const string OpeningWorld = "verdant-reach";
        private const string OpeningGuide = "gameplay-guide-001";
        private const string OpeningWild = "gameplay-wild-006";
        private const string OpeningWelcome = "Welcome to Verdant Reach! Move left or right to walk, and jump over low obstacles. Follow the marker and walk into Vinelo for your first battle.";
        internal const string OpeningGateName = "Verdant Welcome Gate";

        private static bool AuthorOpeningTutorial(PlatformerAdventureView course, PlatformerStoryPoint[] points,
            Transform[] visuals)
        {
            bool changed = MoveSite(OpeningGuide, -.9f) | MoveSite(OpeningWild, 3.5f) |
                MoveSite("gameplay-wild-001", 17.5f);
            var guide = points.Single(point => point.Matches(OpeningWorld, OpeningGuide));
            var guideFields = new SerializedObject(guide);
            guideFields.FindProperty("_tapToInteract").boolValue = false;
            changed |= guideFields.ApplyModifiedPropertiesWithoutUndo();
            if (course.transform.Find(OpeningGateName) != null) return changed;

            var art = AssetDatabase.LoadAllAssetsAtPath(Root +
                "Art/Worlds/Platformer/Verdant Reach/fernbrook-waymarker.png").OfType<Sprite>().Single();
            var guideArt = visuals.Single(value => value.name == "Course Visual - " + OpeningGuide)
                .GetComponentInChildren<SpriteRenderer>(true);
            if (guideArt == null) throw new InvalidOperationException("The saved Verdant guide artwork is required.");

            var gate = new GameObject(OpeningGateName, typeof(PlatformerStoryProp));
            gate.transform.SetParent(course.transform, false);
            gate.transform.position = new Vector3(.55f, VerdantLinearCourseAuthoring.GroundCheckpointY, 0f);
            var post = new GameObject("Trail marker", typeof(SpriteRenderer));
            post.transform.SetParent(gate.transform, false);
            float scale = 1.85f / art.bounds.size.y;
            post.transform.localScale = Vector3.one * scale;
            post.transform.localPosition = Vector3.up * (-art.bounds.min.y * scale);
            var renderer = post.GetComponent<SpriteRenderer>();
            renderer.sprite = art;
            renderer.sortingLayerID = guideArt.sortingLayerID;
            renderer.sortingOrder = guideArt.sortingOrder;
            var blocker = gate.AddComponent<BoxCollider2D>();
            blocker.offset = new Vector2(0f, 2.45f);
            blocker.size = new Vector2(.75f, 5f);

            var fields = new SerializedObject(gate.GetComponent<PlatformerStoryProp>());
            fields.FindProperty("_worldId").stringValue = OpeningWorld;
            fields.FindProperty("_completedNode").stringValue = OpeningGuide;
            var stages = fields.FindProperty("_stages");
            stages.arraySize = 2;
            SetStage(0, post, blocker);
            SetStage(1, null, null);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;

            void SetStage(int index, GameObject visual, Collider2D solid)
            {
                var stage = stages.GetArrayElementAtIndex(index);
                var show = stage.FindPropertyRelative("Show");
                var solids = stage.FindPropertyRelative("Solid");
                show.arraySize = visual != null ? 1 : 0;
                solids.arraySize = solid != null ? 1 : 0;
                if (visual != null) show.GetArrayElementAtIndex(0).objectReferenceValue = visual;
                if (solid != null) solids.GetArrayElementAtIndex(0).objectReferenceValue = solid;
            }

            bool MoveSite(string id, float x)
            {
                var point = points.Single(value => value.Matches(OpeningWorld, id));
                var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                var visual = visuals.Single(value => value.name == "Course Visual - " + id);
                if (checkpoint == null || checkpoint.IsChildOf(point.transform) || visual.IsChildOf(point.transform))
                    throw new InvalidOperationException("The existing trigger, checkpoint and actor must have independent positions.");
                var shift = Vector3.right * (x - point.transform.position.x);
                if (shift.sqrMagnitude < .000001f) return false;
                point.transform.position += shift;
                checkpoint.position += shift;
                visual.position += shift;
                return true;
            }
        }

        private static void AuthorOpeningEncounterOrder()
        {
            var map = Required<MapDefinition>("Data/Adventure/Maps/verdant-reach.asset");
            var guide = map.Nodes.Single(node => node?.Id == OpeningGuide);
            bool changed = !guide.IsStory || guide.AllowReplay || guide.Dialogue != OpeningWelcome;
            guide.IsStory = true;
            guide.AllowReplay = false;
            guide.Dialogue = OpeningWelcome;
            foreach (var node in map.Nodes.Where(node => node != null && node.StandaloneGameplay && !node.IsRetired &&
                node.Id != OpeningWild && (node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Trainer)))
            {
                node.GameplayRequirements ??= new ScenarioRequirements();
                var conditions = node.GameplayRequirements.Any ?? Array.Empty<ScenarioCondition>();
                if (conditions.Any(rule => rule.Kind == ScenarioConditionKind.ResolvedEncounter && rule.Key == OpeningWild)) continue;
                if (conditions.Length != 0) throw new InvalidOperationException("Review the existing opening conditions on " + node.Id);
                node.GameplayRequirements.Any = new[]
                {
                    new ScenarioCondition { Kind = ScenarioConditionKind.ResolvedEncounter, Key = OpeningWild },
                    new ScenarioCondition { Kind = ScenarioConditionKind.DefeatedEncounter, Key = map.GuardianChallengeNodeId },
                    new ScenarioCondition { Kind = ScenarioConditionKind.Flag, Key = "realm-expansion-legacy-cohort" }
                };
                changed = true;
            }
            if (!changed) return;
            EditorUtility.SetDirty(map);
            AssetDatabase.SaveAssetIfDirty(map);
        }
    }
}
