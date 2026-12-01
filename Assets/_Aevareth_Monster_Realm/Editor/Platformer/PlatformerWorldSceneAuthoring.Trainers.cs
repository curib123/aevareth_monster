using System;
using System.IO;
using System.Linq;
using System.Text;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        public static Sprite TrainerCharacterSprite(MapDefinition map, MapNodeDefinition node, string speaker)
        {
            if (map == null || node == null || node.Trigger != NodeTrigger.Trainer) throw new ArgumentException("Select a trainer location.");
            if (node.Portrait != null && node.Portrait.name.Contains("Portrait"))
            {
                string name = node.Portrait.name.Replace("Portrait", "Chibi");
                var body = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(node.Portrait)).OfType<Sprite>().SingleOrDefault(sprite => sprite.name == name);
                if (body != null) return body;
            }
            if (string.IsNullOrWhiteSpace(speaker))
            {
                var catalog = RealmAdventureCatalog.Load();
                var activity = !string.IsNullOrEmpty(node.AdventureId) ? catalog?.FindActivity(node.AdventureId) : catalog?.FindAt(map.Id, node.Id);
                speaker = activity?.Speaker ?? node.Speaker ?? string.Empty;
            }
            string role = PlatformerWorldEncounterAuthoring.CharacterRole(map, speaker, node.Id);
            string spriteName = role == "secondary-trainer" ? "SupportChibi4" : role == "sentinel" ? "SupportChibi3" :
                role == "scholar" ? "SupportChibi1" : role == "witness" ? "SupportChibi2" : role == "guide" ? "NpcChibi" : "TrainerChibi";
            string path = CampaignRoot + "Art/Worlds/Platformer/" + map.DisplayName + "/" + map.Id;
            var characters = new[] { path + "-kit.png", path + "-cast.png" }.SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<Sprite>();
            return characters.SingleOrDefault(sprite => sprite.name == spriteName) ?? CampaignNpcSprite(speaker ?? string.Empty);
        }

        [MenuItem("Tools/Aevareth/Platformer/Refresh Saved Trainer Characters")]
        public static void RefreshSavedTrainerCharacters()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            int trainers = 0, changed = 0;
            var sizing = MonsterStageSizing.Load();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (var registered in ReadPopulationCourses(PlatformerCourseAudit.WorldIds))
                {
                    string world = Path.GetFileNameWithoutExtension(registered.MapPath);
                    string path = registered.ScenePath;
                    string before = File.ReadAllText(path);
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(registered.MapPath);
                    sizing = MonsterStageSizing.Load();
                    var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerStoryPresentation>(true)).Single().gameObject;
                    try
                    {
                        var presenter = course.GetComponent<PlatformerStoryPresentation>();
                        if (map == null || presenter == null) throw new InvalidOperationException("Keep the saved world and actor bindings: " + world);
                        var actors = new SerializedObject(presenter).FindProperty("_actors");
                        bool dirty = false;
                        for (int i = 0; i < actors.arraySize; i++)
                        {
                            var actor = actors.GetArrayElementAtIndex(i);
                            if (actor.FindPropertyRelative("WorldId").stringValue != world) continue;
                            string location = actor.FindPropertyRelative("LocationId").stringValue;
                            var node = map.Nodes.SingleOrDefault(value => value.Id == location);
                            if (node == null || node.Trigger != NodeTrigger.Trainer) continue;
                            var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                            var body = TrainerBody(visual);
                            var sprite = TrainerCharacterSprite(map, node, node.Speaker ?? string.Empty);
                            if (body == null || sprite == null || sizing != null && sizing.TryGetForm(sprite, out _))
                                throw new InvalidOperationException("A trainer needs an authored character socket and human sprite: " + world + "/" + location);
                            trainers++;
                            var label = visual.transform.Find("Location Label");
                            var shadow = visual.transform.Find("Location Label Shadow");
                            Vector3 captionOffset = new Vector3(.018f, -.018f, .01f);
                            bool artworkChanged = body.sprite != sprite;
                            bool captionChanged = label != null && shadow != null &&
                                (shadow.localPosition - label.localPosition - captionOffset).sqrMagnitude > .000001f;
                            if (!artworkChanged && !captionChanged) continue;
                            if (body.GetComponent<Collider2D>() != null) throw new InvalidOperationException("Preserve the trainer's collision owner: " + location);
                            bool socket = body.transform.parent != null && body.transform.parent.name == "Artwork";
                            Vector3 ground = socket ? visual.transform.position : sizing != null && sizing.TryGetForm(body.sprite, out _)
                                ? sizing.WorldGroundPoint(body) : new Vector3(body.bounds.center.x, body.bounds.min.y, body.transform.position.z);
                            if (artworkChanged)
                            {
                                body.sprite = sprite; body.color = Color.white; body.flipX = false;
                                if (socket)
                                {
                                    body.transform.localPosition = Vector3.zero; body.transform.localScale = Vector3.one;
                                    body.transform.localRotation = Quaternion.identity;
                                    FitPresentationArtwork(body.transform.parent, sprite, ground.x, ground.y, 0f, 1.9f, true);
                                }
                                else FitPresentationArtwork(body.transform, sprite, ground.x, ground.y, 0f, 1.9f, true);
                                if (label != null) label.position = new Vector3(label.position.x, ground.y + 2.05f, label.position.z);
                            }
                            if (label != null && shadow != null) shadow.localPosition = label.localPosition + captionOffset;
                            dirty = true; changed++;
                        }
                        if (!dirty) continue;
                        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
                        string authored = MonsterCanonicalSpriteAuthoring.MergeAuthoredFields(before, File.ReadAllText(path),
                            "m_Sprite", "m_LocalPosition", "m_LocalScale", "m_LocalRotation", "m_FlipX", "m_Color", "m_Modification");
                        File.WriteAllText(path, authored, new UTF8Encoding(false));
                    }
                    catch { File.WriteAllText(path, before, new UTF8Encoding(false)); throw; }
                    finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                }
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
            if (trainers == 0) throw new InvalidOperationException("No saved trainer actors were inspected.");
            Debug.Log("TRAINER_CHARACTERS_AUTHORED worlds=" + PlatformerCourseAudit.WorldIds.Length + "; trainers=" + trainers + "; updated=" + changed);
        }

        public static SpriteRenderer TrainerBody(GameObject visual)
        {
            if (visual == null) return null;
            var body = visual.transform.Find("Artwork/Sprite")?.GetComponent<SpriteRenderer>() ?? visual.GetComponent<SpriteRenderer>();
            if (body != null) return body;
            var candidates = visual.GetComponentsInChildren<SpriteRenderer>(true).Where(renderer =>
                renderer.sprite != null && renderer.name.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) < 0).ToArray();
            return candidates.Length == 1 ? candidates[0] : null;
        }
    }
}
