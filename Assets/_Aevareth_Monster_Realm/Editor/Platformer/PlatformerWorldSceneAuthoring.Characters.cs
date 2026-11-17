using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        private static readonly string[] NewStoryNames = { "Elowen, Trail Courier", "Torren, Traveling Trainer", "Sivren, Star Researcher" };
        private static readonly string[] WorldAdvice = {
            "Lira knows these woods. Help her clear the spring; I'll carry the good news home.",
            "The coast has gone quiet. Mira's pearl should be glowing. I can deliver her message once the tide settles.",
            "The forge is losing its warmth. Kael's flame will tell us whether the fragment is still hurting this place.",
            "The wind stopped in the middle of my victory speech. Sora needs those bells ringing again. Want a friendly practice duel first?",
            "I followed the broken relay lights here. Iona can restore the station; my letters can wait until everyone is safe.",
            "I mark safe paths in my notebook. Eira is looking for a traveler; watch for the ice that moves against the wind.",
            "Training feels better in sunlight. Help Avel restore the sanctuary. We can practice here whenever you're ready.",
            "I've been delivering lanterns to the neighbors. Nyra knows which lights went missing. Even a small light helps.",
            "The spring changed after the star fell. Tavi knows the water; I know the fragment. We should listen to each other.",
            "I used to race ahead to prove I was brave. This time, I'll wait while you help Selene. One last friendly duel?" };

        public static void AuthorStoryCharacters()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var sprites = AdventureArtworkImport.Characters.Select(id => AssetDatabase.LoadAllAssetsAtPath(AdventureArtworkImport.Folder + id + ".png")
                .OfType<Sprite>().ToDictionary(s => s.name)).ToArray();
            if (sprites.Any(s => s.Count != 12)) throw new InvalidOperationException("Import all three character sheets first.");
            var controllers = Enumerable.Range(0, 3).Select(i => AuthorStoryCharacterController(i, sprites[i])).ToArray();
            var dialogue = Resources.Load<StoryDialogueCatalog>(StoryDialogueCatalog.ResourcePath);
            for (int c = 0; c < 3; c++)
            {
                if (dialogue.Characters.Any(character => character.Name == NewStoryNames[c])) continue;
                dialogue.Characters = dialogue.Characters.Concat(new[] { new DialogueCharacter {
                    Name = NewStoryNames[c], Portrait = sprites[c]["Portrait"], Expressions = new[] {
                        new DialogueExpression { Name = "speaking", Portrait = sprites[c]["Speaking"] },
                        new DialogueExpression { Name = "concerned", Portrait = sprites[c]["Concerned"] },
                        new DialogueExpression { Name = "happy", Portrait = sprites[c]["Happy"] } } } }).ToArray();
            }
            EditorUtility.SetDirty(dialogue); AssetDatabase.SaveAssets();
            for (int index = 0; index < RealmAdventureContent.WorldIds.Length; index++)
            {
                string world = RealmAdventureContent.WorldIds[index];
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + world + ".asset");
                string path = CampaignRoot + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[index];
                GameObject course;
                UnityEngine.SceneManagement.Scene scene = default;
                if (index == 0)
                {
                    scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Single);
                    course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
                }
                else course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    // Opening a scene may unload assets held only by the managed authoring stack.
                    map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + world + ".asset");
                    dialogue = Resources.Load<StoryDialogueCatalog>(StoryDialogueCatalog.ResourcePath);
                    foreach (int character in index == 0 ? new[] { 0, 1, 2 } : new[] { index % 3 == 0 ? 1 : index % 3 == 1 ? 0 : 2 })
                    {
                        string identity = AdventureArtworkImport.Characters[character];
                        var frames = AssetDatabase.LoadAllAssetsAtPath(AdventureArtworkImport.Folder + identity + ".png").OfType<Sprite>().ToDictionary(s => s.name);
                        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CampaignRoot + "Animations/PlatformerNpcs/" + identity + "/Character.controller");
                        AddStoryCharacter(course, map, index, character, frames, controller, dialogue);
                    }
                    PlatformerDiscoveryAuthoring.Bind(course);
                    if (index == 0) { EditorSceneManager.MarkSceneDirty(scene); if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(world); }
                    else if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException(path);
                    EditorUtility.SetDirty(map);
                    EditorUtility.SetDirty(dialogue); AssetDatabase.SaveAssets();
                }
                finally { if (index != 0) PrefabUtility.UnloadPrefabContents(course); }
            }
            EditorUtility.SetDirty(dialogue); AssetDatabase.SaveAssets();
        }

        private static void AddStoryCharacter(GameObject course, MapDefinition map, int index, int character,
            Dictionary<string, Sprite> sprites, RuntimeAnimatorController controller, StoryDialogueCatalog dialogue)
        {
            string id = "wayfarer-" + AdventureArtworkImport.Characters[character];
            if (map.Nodes.Any(n => n.Id == id)) return;
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            float preferred = index == 0 ? new[] { 23f, 80f, 190f }[character] : 26f + index * 3;
            float x = ClearExplorationX(points, preferred);
            var nearest = points.OrderBy(p => Mathf.Abs(p.transform.position.x - x)).First();
            string anchorId = new SerializedObject(nearest).FindProperty("_locationId").stringValue;
            var anchor = map.Nodes.Single(n => n.Id == anchorId);
            int step = index == 0 ? new[] { 1, 2, 4 }[character] : 1;
            string words = index != 0 ? WorldAdvice[index] : character == 0 ? WorldAdvice[0] : character == 1 ?
                "I'm Torren. I came to train, but the dark light upset my companions. A friendly duel helps us settle down. Ready when you are!" :
                "I'm Sivren. I followed the falling star through these woods. Each fragment troubles a different world. Help Lira first; I'll compare our notes.";
            var node = new MapNodeDefinition { Id = id, Title = NewStoryNames[character].Split(',')[0], Speaker = NewStoryNames[character],
                Portrait = sprites["Portrait"], Dialogue = words, Trigger = character == 1 ? NodeTrigger.Trainer : NodeTrigger.Npc,
                AllowReplay = false, IsStory = false, HideUntilUnlocked = false, Position = anchor.Position, FieldPosition = anchor.FieldPosition,
                AdventureRequiredFlags = new[] { "adventure-complete-" + map.Id + "-star-" + step }, NeighborNodeIds = new[] { anchor.Id } };
            if (character == 1)
            {
                int level = Mathf.Clamp(4 + index * 8, 1, 80);
                node.Level = level; node.RewardCoins = 20 + index * 8;
                node.TrainerTeam = map.EncounterPool.Where(m => m != null).Take(Mathf.Min(4, 1 + index / 3))
                    .Select(m => new TrainerTeamMember { Monster = m, Level = level }).ToArray();
                node.TrainerMonster = node.TrainerTeam.First().Monster;
                if (!node.TryGetTrainerTeam(out _, out string error)) throw new InvalidOperationException(error);
            }
            map.Nodes = map.Nodes.Concat(new[] { node }).ToArray();
            anchor.NeighborNodeIds = (anchor.NeighborNodeIds ?? Array.Empty<string>()).Concat(new[] { id }).Distinct().ToArray();
            float ground = index == 0 ? VerdantLinearCourseAuthoring.GroundVisualY : 0;
            var route = course.transform.Find(ElevationRouteName);
            if (route != null)
            {
                var support = route.GetComponentsInChildren<BoxCollider2D>().First(b => !b.isTrigger &&
                    x >= b.transform.position.x - b.size.x * .5f && x <= b.transform.position.x + b.size.x * .5f);
                ground = support.transform.position.y + support.size.y * .5f;
            }
            var point = AppendCourseLocations(course, map, new[] { node }, x, 8, ground).Single();
            var pointFields = new SerializedObject(point); pointFields.FindProperty("_deliberateInteraction").boolValue = true;
            var checkpoint = (Transform)pointFields.FindProperty("_checkpoint").objectReferenceValue;
            checkpoint.position = new Vector3(x, ground + .03f, 0);
            pointFields.ApplyModifiedPropertiesWithoutUndo();
            AppendActorBindings(course.GetComponent<PlatformerAdventureView>(), map);
            var visual = course.transform.Find("Course Visual - " + id);
            var art = visual.Find("Artwork"); var renderer = art.GetComponentInChildren<SpriteRenderer>(true);
            art.localPosition = Vector3.zero; art.localScale = Vector3.one;
            renderer.transform.localPosition = Vector3.zero;
            renderer.transform.localScale = Vector3.one * (1.9f / sprites["Idle"].bounds.size.y);
            renderer.sprite = sprites["Idle"];
            var animator = renderer.GetComponent<Animator>() ?? renderer.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.CullCompletely;
            var presentation = art.gameObject.AddComponent<PlatformerNpcPresentation>();
            var fields = new SerializedObject(presentation);
            fields.FindProperty("_animator").objectReferenceValue = animator; fields.FindProperty("_sprite").objectReferenceValue = renderer;
            fields.FindProperty("_player").objectReferenceValue = CampaignPlayerBody(course).transform;
            fields.FindProperty("_patrolDistance").floatValue = character == 0 ? .35f : 0;
            fields.ApplyModifiedPropertiesWithoutUndo();
            var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>());
            var entries = actors.FindProperty("_actors");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("LocationId").stringValue != id) continue;
                entry.FindPropertyRelative("Identity").stringValue = NewStoryNames[character];
                entry.FindPropertyRelative("StaysAfterStepId").stringValue = map.Id + "-star-" + step;
            }
            actors.ApplyModifiedPropertiesWithoutUndo();
            dialogue.Conversations = dialogue.Conversations.Concat(new[] { new StoryConversation { Key = "node/" + map.Id + "/" + id + "/base",
                Lines = new[] { new DialogueLine { Speaker = NewStoryNames[character], Expression = "speaking", Text = words },
                    new DialogueLine { Speaker = NewStoryNames[character], Expression = "happy", Text = character == 0 ?
                        "If you spot a chest, walk close and tap it. I'll keep the letters dry!" : character == 1 ?
                        "Winning is nice. Getting stronger together is better." : "A strange movement can be a clue. Look closely before you touch anything." } } } }).ToArray();
        }

        private static RuntimeAnimatorController AuthorStoryCharacterController(int character, Dictionary<string, Sprite> sprites)
        {
            string folder = CampaignRoot + "Animations/PlatformerNpcs/" + AdventureArtworkImport.Characters[character];
            Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            string path = folder + "/Character.controller";
            var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path); if (existing != null) return existing;
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Walking", AnimatorControllerParameterType.Bool); controller.AddParameter("Talking", AnimatorControllerParameterType.Bool);
            AnimationClip Clip(string name, string[] frames, float[] times, float end)
            {
                var clip = new AnimationClip { name = name, frameRate = 12 };
                var keys = frames.Select((frame, i) => new ObjectReferenceKeyframe { time = times[i], value = sprites[frame] }).ToList();
                keys.Add(new ObjectReferenceKeyframe { time = end, value = sprites[frames[0]] });
                AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys.ToArray());
                var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.CreateAsset(clip, folder + "/" + name + ".anim"); return clip;
            }
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle"); idle.motion = Clip("Idle", new[] { "Idle", "Blink", "Idle" }, new[] { 0f, 2.3f, 2.44f }, 3);
            var walk = machine.AddState("Walk"); walk.motion = Clip("Walk", new[] { "Walk0", "Walk1", "Walk2", "Walk3" }, new[] { 0f, .16f, .32f, .48f }, .64f);
            var talk = machine.AddState("Talk"); talk.motion = Clip("Talk", new[] { "Talk", "Idle", "React", "Talk" }, new[] { 0f, .7f, 1.4f, 1.9f }, 2.6f);
            machine.defaultState = idle;
            void Transition(AnimatorState from, AnimatorState to, string parameter, bool expected)
            { var t = from.AddTransition(to); t.hasExitTime = false; t.duration = 0; t.AddCondition(expected ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, parameter); }
            Transition(idle, walk, "Walking", true); Transition(walk, idle, "Walking", false);
            Transition(idle, talk, "Talking", true); Transition(talk, idle, "Talking", false);
            EditorUtility.SetDirty(controller); return controller;
        }
    }
}
