using System;
using System.Linq;
using System.IO;
using System.Text;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicitly replaces only Verdant's existing final guardian's monster.</summary>
    public static class VerdantGuardianAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string MapPath = Root + "Data/Adventure/Maps/verdant-reach.asset";
        private const string GuardianPath = Root + "Data/Adventure/Monsters/oakwarden.asset";
        private const string FrontPath = Root + "Art/Monsters/oakwarden/stage_5/front.png";
        private const string BackPath = Root + "Art/Monsters/oakwarden/stage_5/back.png";
        private const string CoursePath = Root + "Prefabs/VerdantCourse.prefab";
        private const string OldSpriteGuid = "673be07dcf7860245967cc49aafac7d5";
        private const long OldSpriteId = 9207541054723020084L;

        [MenuItem("Tools/Aevareth/Project/Author Verdant Guardian Course Visual")]
        public static void AuthorCourseVisual()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            var guardian = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(GuardianPath);
            if (guardian != null && guardian.Type == MonsterType.AncientGuardian)
                throw new InvalidOperationException("Ancient Guardians were removed from the active roster. Use Keep Only Titania Lucifer And Poseidon instead.");
            if (map == null || guardian == null || EditorUtility.IsDirty(map) || EditorUtility.IsDirty(guardian))
                throw new InvalidOperationException("The saved Verdant map and guardian must be clean.");
            var node = Validate(map, guardian);
            if (node.TrainerMonster != guardian || AssetDatabase.GetAssetPath(guardian.EvolutionFront[4]) != FrontPath ||
                AssetDatabase.GetAssetPath(guardian.EvolutionBack[4]) != BackPath)
                throw new InvalidOperationException("The saved boss and both Oakwarden stage-five sprites must already be authored.");
            var desired = guardian.GetFrontForLevel(node.Level);
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(desired, out string desiredGuid, out long desiredId))
                throw new InvalidOperationException("The guardian sprite identity is unavailable.");
            var original = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(OldSpriteGuid)).OfType<Sprite>()
                .SingleOrDefault(sprite => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id) && guid == OldSpriteGuid && id == OldSpriteId);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoursePath);
            if (original == null || prefab == null || EditorUtility.IsDirty(prefab))
                throw new InvalidOperationException("The original sprite and clean course prefab are required.");
            var assetRenderer = FindGuardianRenderer(prefab);
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(assetRenderer, out string courseGuid, out long rendererId) ||
                rendererId != 2535586645031612564L || courseGuid != AssetDatabase.AssetPathToGUID(CoursePath))
                throw new InvalidOperationException("The existing guardian renderer identity changed.");
            if (assetRenderer.sprite == desired) return;
            if (assetRenderer.sprite != original) throw new InvalidOperationException("The existing guardian visual is not the expected original sprite.");
            byte[] snapshot = File.ReadAllBytes(CoursePath);
            byte[] expected = ExpectedCourseVisual(snapshot, desiredGuid, desiredId);
            string backup = Path.Combine("docs/gpt-plans/monster-authoring-backups", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + "-guardian-course.prefab");
            Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.WriteAllBytes(backup, snapshot);
            try
            {
                var course = PrefabUtility.LoadPrefabContents(CoursePath);
                try
                {
                    var renderer = FindGuardianRenderer(course);
                    if (!AssignGuardianVisual(renderer, original, desired) || PrefabUtility.SaveAsPrefabAsset(course, CoursePath) == null)
                        throw new InvalidOperationException("Could not author the existing guardian visual.");
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
                var authored = AssetDatabase.LoadAssetAtPath<GameObject>(CoursePath);
                if (authored == null || FindGuardianRenderer(authored).sprite != desired || AssetDatabase.AssetPathToGUID(CoursePath) != courseGuid)
                    throw new InvalidOperationException("Unity did not save the expected guardian sprite or preserved prefab identity.");
                // Unity may normalize unrelated prefab fields; retain only its verified sprite assignment.
                File.WriteAllBytes(CoursePath, expected);
                AssetDatabase.ImportAsset(CoursePath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(CoursePath);
                var sprite = saved != null ? FindGuardianRenderer(saved).sprite : null;
                if (AssetDatabase.AssetPathToGUID(CoursePath) != courseGuid || !File.ReadAllBytes(CoursePath).SequenceEqual(expected) ||
                    sprite != desired || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string savedGuid, out long savedId) ||
                    savedGuid != desiredGuid || savedId != desiredId)
                    throw new InvalidOperationException("The preserved course does not retain the expected guardian sprite and identity.");
            }
            catch
            {
                File.WriteAllBytes(CoursePath, snapshot);
                AssetDatabase.ImportAsset(CoursePath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                throw;
            }
            Debug.Log("Authored Verdant guardian course visual. Recovery snapshot: " + backup);
        }

        private static SpriteRenderer FindGuardianRenderer(GameObject course)
        {
            var visuals = course.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Verdant Guardian Companion").ToArray();
            if (visuals.Length != 1) throw new InvalidOperationException("The course must contain exactly one guardian visual.");
            var renderers = visuals[0].GetComponents<SpriteRenderer>();
            if (renderers.Length != 1) throw new InvalidOperationException("The guardian visual must have exactly one sprite renderer.");
            return renderers[0];
        }

        private static bool AssignGuardianVisual(SpriteRenderer renderer, Sprite original, Sprite desired)
        {
            if (renderer == null || original == null || desired == null) throw new InvalidOperationException("The guardian sprites and renderer are required.");
            if (renderer.sprite == desired) return false;
            if (renderer.sprite != original) throw new InvalidOperationException("The guardian visual does not use the expected original sprite.");
            renderer.sprite = desired; return true;
        }

        private static byte[] ExpectedCourseVisual(byte[] snapshot, string desiredGuid, long desiredId)
        {
            var utf8 = new UTF8Encoding(false, true); string source = utf8.GetString(snapshot);
            const string header = "--- !u!212 &2535586645031612564";
            int start = source.IndexOf(header, StringComparison.Ordinal);
            if (start < 0 || source.IndexOf(header, start + header.Length, StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException("The saved guardian renderer document is missing or duplicated.");
            int end = source.IndexOf("\n--- !u!", start, StringComparison.Ordinal); if (end < 0) end = source.Length;
            string document = source.Substring(start, end - start);
            string oldLine = "  m_Sprite: {fileID: " + OldSpriteId + ", guid: " + OldSpriteGuid + ", type: 3}";
            int line = document.IndexOf(oldLine, StringComparison.Ordinal);
            if (line < 0 || document.IndexOf(oldLine, line + oldLine.Length, StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException("The saved guardian sprite line is missing or duplicated.");
            string replacement = "  m_Sprite: {fileID: " + desiredId + ", guid: " + desiredGuid + ", type: 3}";
            int offset = start + line;
            return utf8.GetBytes(source.Remove(offset, oldLine.Length).Insert(offset, replacement));
        }

        [MenuItem("Tools/Aevareth/Project/Assign Verdant Ancient Guardian")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Close Prefab Mode before authoring the Verdant guardian.");

            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            var guardian = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(GuardianPath);
            if (guardian != null && guardian.Type == MonsterType.AncientGuardian)
                throw new InvalidOperationException("Ancient Guardians were removed from the active roster. Use Keep Only Titania Lucifer And Poseidon instead.");
            if (map == null || guardian == null)
                throw new InvalidOperationException("The existing Verdant map and authored oakwarden definition are required.");
            if (EditorUtility.IsDirty(map) || EditorUtility.IsDirty(guardian))
                throw new InvalidOperationException("Save or preserve outstanding map and guardian asset edits before authoring.");
            var node = Validate(map, guardian);
            if (AssetDatabase.GetAssetPath(guardian.EvolutionFront[4]) != FrontPath ||
                AssetDatabase.GetAssetPath(guardian.EvolutionBack[4]) != BackPath)
                throw new InvalidOperationException("Oakwarden's imported Stage 5 front and back must use its own authored PNG sprites.");
            if (Assign(map, node, guardian)) AssetDatabase.SaveAssetIfDirty(map);
        }

        // Set only the existing trainer reference. Level, route, story gates and rewards remain authored on the node.
        private static bool Assign(MapDefinition map, MapNodeDefinition node, MonsterDefinition guardian)
        {
            if (node.TrainerMonster == guardian) return false;
            var data = new SerializedObject(map);
            var nodes = data.FindProperty("Nodes");
            int index = Array.IndexOf(map.Nodes, node);
            var trainer = index >= 0 && nodes != null && index < nodes.arraySize
                ? nodes.GetArrayElementAtIndex(index).FindPropertyRelative("TrainerMonster") : null;
            if (trainer == null) throw new InvalidOperationException("The existing guardian trainer binding is missing.");
            trainer.objectReferenceValue = guardian;
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        // Separated from the asset write so every precondition is checked before modifying the map.
        private static MapNodeDefinition Validate(MapDefinition map, MonsterDefinition guardian)
        {
            if (map == null || map.Id != "verdant-reach" || map.Element != MapElement.Grass || map.Nodes == null)
                throw new InvalidOperationException("The target must be the existing Verdant Reach map.");
            if (guardian == null || guardian.Id != "oakwarden" || guardian.Element != map.Element ||
                guardian.Type != MonsterType.AncientGuardian || guardian.AcquisitionMethods != MonsterAcquisitionMethods.GuardianVictory ||
                guardian.LockedEvolutionStage != 5 || guardian.EncounterLevelOverride != 0 || guardian.AcquiredLevelOverride != 1 ||
                guardian.MaxHp <= 0 || guardian.Attack <= 0 || guardian.Defence < 0 || guardian.CritPercent < 0 || guardian.CritPercent > 100)
                throw new InvalidOperationException("Oakwarden must be a valid, reward-only Ancient Guardian with a permanent Stage 5 form and Level 1 acquisition.");
            if (guardian.EvolutionFront == null || guardian.EvolutionBack == null || guardian.EvolutionFront.Length != 5 ||
                guardian.EvolutionBack.Length != 5 || guardian.EvolutionFront.Any(sprite => sprite == null) ||
                guardian.EvolutionBack.Any(sprite => sprite == null) || guardian.Front == null || guardian.Back == null ||
                guardian.GetFrontForLevel(1) != guardian.EvolutionFront[4] || guardian.GetBackForLevel(1) != guardian.EvolutionBack[4])
                throw new InvalidOperationException("Oakwarden requires all five front and back sprites, including both Stage 5 views.");
            var nodes = map.Nodes.Where(candidate => candidate != null && candidate.Id == "guardian").ToArray();
            if (nodes.Length != 1) throw new InvalidOperationException("Verdant must have exactly one existing guardian node.");
            var node = nodes[0];
            if (node.Trigger != NodeTrigger.Boss || !node.IsStory || node.Level <= 1 || node.Level > MonsterGrowth.MaxLevel ||
                node.TrainerMonster == null || (node.TrainerMonster != guardian && node.TrainerMonster.Type != MonsterType.Common) ||
                (node.TrainerTeam != null && node.TrainerTeam.Length != 0) || node.Legendary ||
                node.PrerequisiteNodeIds == null || node.PrerequisiteNodeIds.Length == 0 ||
                string.IsNullOrEmpty(node.RequiredStoryFlag)) // its main-story gates were cleared with the deleted story
                throw new InvalidOperationException("The existing balanced guardian, story gates and single-monster encounter must remain configured.");
            if ((map.EncounterPool != null && map.EncounterPool.Contains(guardian)) || map.Nodes.Any(candidate =>
                    candidate != null && candidate.Trigger == NodeTrigger.Wild && candidate.WildPool != null && candidate.WildPool.Contains(guardian)))
                throw new InvalidOperationException("The reward-only guardian must not be configured in an ordinary wild pool.");
            return node;
        }
    }
}
