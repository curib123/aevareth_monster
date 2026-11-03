using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Authors only the two platformer presentations and their existing player prefab.</summary>
    public static class PlatformerAnimationAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Output = Root + "Animations/PlatformerCharacters";
        private const string PrefabPath = Root + "Prefabs/PlatformerPlayer.prefab";
        private const string Art = Root + "Art/UI/Adventure/V2/";
        private static readonly string[] FrameNames =
            { "Idle", "Blink", "StepA", "StepPassing", "StepB", "Reach", "Anticipation", "Rise", "Fall", "Landing", "BumpWall", "BumpCeiling" };

        // Source bounds and sole centers are measured from the six supplied transparent poses.
        private static readonly Pose[] Wanderer = {
            new Pose(76,99,480,506,285.5f), new Pose(556,19,948,506,741f),
            new Pose(1068,44,1447,486,1373.5f), new Pose(54,564,498,978,337f),
            new Pose(569,530,1004,988,903.5f), new Pose(1086,526,1471,955,1346.5f) };
        private static readonly Pose[] Wayfarer = {
            new Pose(90,52,474,469,290f), new Pose(543,10,977,473,740f),
            new Pose(1042,13,1456,485,1344.5f), new Pose(69,520,472,962,290.5f),
            new Pose(544,513,965,975,790.5f), new Pose(1052,505,1442,995,1327.5f) };

        private readonly struct Pose
        {
            internal readonly int Left, Top, Right, Bottom;
            internal readonly float SoleX;
            internal Pose(int left, int top, int right, int bottom, float soleX)
            { Left = left; Top = top; Right = right; Bottom = bottom; SoleX = soleX; }
        }

        [MenuItem("Tools/Aevareth/Author Platformer Character Animations")]
        public static void Author()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the player animations.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scene changes before authoring.");
            if (Directory.Exists(Output))
                throw new InvalidOperationException("Platformer character assets already exist; edit them in the Inspector.");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
                throw new InvalidOperationException("The existing platformer player prefab is missing.");

            var player = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var avatar = player.GetComponent<PlatformerAvatar>();
                var motor = player.GetComponent<PlatformerMotor>();
                var body = player.GetComponent<Rigidbody2D>();
                var oldArtwork = player.transform.Find("Adventurer Artwork");
                var view = player.GetComponentInChildren<ExplorationAvatarView>(true);
                if (avatar == null || motor == null || body == null || oldArtwork == null || view == null)
                    throw new InvalidOperationException("The existing player presentation is incomplete.");
                if (player.transform.Find("Character Animation") != null)
                    throw new InvalidOperationException("The player already has an authored animation presentation.");
                var viewFields = new SerializedObject(view);
                AssetDatabase.CreateFolder(Root + "Animations", "PlatformerCharacters");
                var wanderer = CreateCharacter("wanderer", viewFields, 3, Wanderer);
                var wayfarer = CreateCharacter("wayfarer", viewFields, 2, Wayfarer);

                var artwork = new GameObject("Character Animation", typeof(SpriteRenderer), typeof(Animator));
                artwork.transform.SetParent(player.transform, false);
                var renderer = artwork.GetComponent<SpriteRenderer>();
                renderer.sortingOrder = 5;
                renderer.sprite = AssetDatabase.LoadAllAssetsAtPath(Art + "wanderer-directions-atlas.png")
                    .OfType<Sprite>().First(sprite => sprite.name == "Platformer_Idle");
                var animator = artwork.GetComponent<Animator>();
                animator.runtimeAnimatorController = wanderer;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                oldArtwork.gameObject.SetActive(false);

                var fields = new SerializedObject(avatar);
                fields.FindProperty("_motor").objectReferenceValue = motor;
                fields.FindProperty("_animator").objectReferenceValue = animator;
                fields.FindProperty("_renderer").objectReferenceValue = renderer;
                fields.FindProperty("_wandererController").objectReferenceValue = wanderer;
                fields.FindProperty("_wayfarerController").objectReferenceValue = wayfarer;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(player, PrefabPath) == null)
                    throw new InvalidOperationException("The player prefab could not be saved.");
                AssetDatabase.SaveAssets();
                Debug.Log("Authored both platformer character animation sets and " + PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
        }

        private static RuntimeAnimatorController CreateCharacter(string id, SerializedObject view, int sideRow, Pose[] poses)
        {
            string folder = Output + "/" + id;
            AssetDatabase.CreateFolder(Output, id);
            var atlas = view.FindProperty("_" + id + "Atlas").objectReferenceValue as Texture2D;
            var frames = view.FindProperty("_" + id + "Frames");
            float sourceHeight = view.FindProperty("_" + id + "SourceHeight").floatValue;
            if (atlas == null || frames.arraySize != 24 || sourceHeight <= 0f)
                throw new InvalidOperationException("Missing existing directional poses for " + id);
            var sprites = ImportSprites(id, frames, sideRow, sourceHeight, poses);

            var clips = new AnimationClip[8];
            clips[0] = Clip(folder, "Idle", true, new[] { sprites[0], sprites[1], sprites[0], sprites[0] },
                new[] { 0f, 2.7f, 2.84f, 3.2f }, new[] { 1f, 1.012f, 1f });
            clips[1] = Clip(folder, "Walk", true, new[] { sprites[2], sprites[3], sprites[4], sprites[3], sprites[2] },
                new[] { 0f, .12f, .24f, .36f, .48f }, new[] { 1f, 1.025f, 1f });
            clips[2] = Clip(folder, "Jump", false, new[] { sprites[6], sprites[7], sprites[7] },
                new[] { 0f, .06f, .3f }, new[] { .98f, 1.02f, 1f });
            clips[3] = Clip(folder, "Fall", true, new[] { sprites[8], sprites[8] },
                new[] { 0f, .2f }, new[] { 1f, 1f, 1f });
            clips[4] = Clip(folder, "Landing", false, new[] { sprites[9], sprites[9], sprites[0] },
                new[] { 0f, .15f, .25f }, new[] { .93f, .98f, 1f });
            clips[5] = Clip(folder, "BumpWall", false, new[] { sprites[10], sprites[10], sprites[0] },
                new[] { 0f, .16f, .25f }, new[] { .98f, 1f, 1f });
            clips[6] = Clip(folder, "BumpCeiling", false, new[] { sprites[11], sprites[11], sprites[0] },
                new[] { 0f, .16f, .25f }, new[] { .97f, 1f, 1f });
            clips[7] = Clip(folder, "Interact", false, new[] { sprites[0], sprites[5], sprites[5], sprites[0] },
                new[] { 0f, .08f, .55f, .72f }, new[] { 1f, 1.015f, 1f });
            return Controller(folder, id, clips);
        }

        private sealed class Frame
        {
            internal string Name;
            internal Rect Rect;
            internal Vector2 Pivot;
            internal Vector2[] Outline;
        }

        private static Sprite[] ImportSprites(string id, SerializedProperty frames, int sideRow, float sourceHeight, Pose[] poses)
        {
            var existing = new Frame[6];
            var reactions = new Frame[6];
            for (int i = 0; i < 6; i++)
            {
                var frame = frames.GetArrayElementAtIndex(sideRow * 6 + i);
                var rect = frame.FindPropertyRelative("Pixels").rectValue;
                var outlineProperty = frame.FindPropertyRelative("Outline");
                var outline = new Vector2[outlineProperty.arraySize];
                for (int j = 0; j < outline.Length; j++)
                    outline[j] = outlineProperty.GetArrayElementAtIndex(j).vector2Value - rect.size * .5f;
                existing[i] = new Frame { Name = FrameNames[i], Rect = rect,
                    Pivot = frame.FindPropertyRelative("Pivot").vector2Value, Outline = outline };
                Pose pose = poses[i];
                rect = new Rect(pose.Left - 2, 1024 - pose.Bottom - 2,
                    pose.Right - pose.Left + 4, pose.Bottom - pose.Top + 4);
                reactions[i] = new Frame { Name = FrameNames[i + 6], Rect = rect,
                    Pivot = new Vector2((pose.SoleX - rect.x) / rect.width, 2f / rect.height) };
            }
            return ImportSheet(Art + id + "-directions-atlas.png", sourceHeight / 1.8f, existing, false)
                .Concat(ImportSheet(Art + id + "-platformer-reactions.png", 260f, reactions, true)).ToArray();
        }

        [MenuItem("Tools/Aevareth/Project/Apply Chibi Walk Poses")]
        public static void ApplyChibiWalkPoses()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            foreach (var item in new[] { ("wanderer", 496f, 139f), ("wayfarer", 552f, 106f) })
            {
                string path = Art + item.Item1 + "-walk-cycle.png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var frames = Enumerable.Range(0, 4).Select(i => new Frame
                {
                    Name = "WalkCycle" + i,
                    Rect = new Rect(i * 543, 0, 543, 724),
                    Pivot = new Vector2(.5f, item.Item3 / 724f)
                }).ToArray();
                var sprites = ImportSheet(path, item.Item2 / 1.8f, frames, false, 4096);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Output + "/" + item.Item1 + "/Walk.anim");
                if (clip == null) throw new InvalidOperationException("Missing walk clip for " + item.Item1);
                var keys = new ObjectReferenceKeyframe[5];
                for (int i = 0; i < keys.Length; i++)
                    keys[i] = new ObjectReferenceKeyframe { time = i * .12f, value = sprites[i % 4] };
                AnimationUtility.SetObjectReferenceCurve(clip,
                    EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
                EditorUtility.SetDirty(clip);
            }
            AssetDatabase.SaveAssets();
        }

        private static Sprite[] ImportSheet(string path, float pixelsPerUnit, Frame[] frames, bool compressed, int maxSize = 2048)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing character artwork: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = maxSize;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = compressed ? TextureImporterCompression.Compressed : TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.Tight;
            importer.SetTextureSettings(settings);
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var regions = provider.GetSpriteRects().ToList();
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            var nameIds = names.GetNameFileIdPairs().ToList();
            if (compressed)
            {
                string prefix = Path.GetFileNameWithoutExtension(path) + "_";
                regions.RemoveAll(region => AutomaticSlice(region.name, prefix));
                nameIds.RemoveAll(pair => AutomaticSlice(pair.name, prefix));
            }
            var existing = regions.ToDictionary(region => region.name);
            var newRegions = new SpriteRect[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                string name = "Platformer_" + frames[i].Name;
                if (!existing.TryGetValue(name, out var region))
                {
                    var previous = nameIds.FirstOrDefault(pair => pair.name == name);
                    region = new SpriteRect { name = name, spriteID = previous != null ? previous.GetFileGUID() : GUID.Generate() };
                    regions.Add(region);
                }
                region.rect = frames[i].Rect;
                region.pivot = frames[i].Pivot;
                region.alignment = SpriteAlignment.Custom;
                newRegions[i] = region;
                if (!nameIds.Any(pair => pair.name == name)) nameIds.Add(new SpriteNameFileIdPair(name, region.spriteID));
            }
            provider.SetSpriteRects(regions.ToArray());
            names.SetNameFileIdPairs(nameIds);
            var outlines = provider.GetDataProvider<ISpriteOutlineDataProvider>();
            for (int i = 0; i < frames.Length; i++)
                if (frames[i].Outline != null && frames[i].Outline.Length >= 3)
                    outlines.SetOutlines(newRegions[i].spriteID, new List<Vector2[]> { frames[i].Outline });
            provider.Apply();
            importer.SaveAndReimport();
            var imported = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(sprite => sprite.name);
            return frames.Select(frame => imported["Platformer_" + frame.Name]).ToArray();
        }

        private static bool AutomaticSlice(string name, string prefix) =>
            name.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(name.Substring(prefix.Length), out _);

        private static AnimationClip Clip(string folder, string name, bool loop, Sprite[] sprites, float[] times, float[] scale)
        {
            var clip = new AnimationClip { name = name, frameRate = 24f };
            var keys = new ObjectReferenceKeyframe[sprites.Length];
            for (int i = 0; i < keys.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = times[i], value = sprites[i] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
            float end = times[times.Length - 1];
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.y"),
                new AnimationCurve(new Keyframe(0f, scale[0]), new Keyframe(end * .5f, scale[1]), new Keyframe(end, scale[2])));
            BalanceScale(clip);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, folder + "/" + name + ".anim");
            return clip;
        }

        private static void BalanceScale(AnimationClip clip)
        {
            var vertical = AnimationUtility.GetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.y"));
            if (vertical == null) throw new InvalidOperationException("Missing vertical scale curve: " + clip.name);
            var horizontal = vertical.keys.Select(key => new Keyframe(key.time, 1f + (1f - key.value) * .35f)).ToArray();
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.x"),
                new AnimationCurve(horizontal));
        }

        private static RuntimeAnimatorController Controller(string folder, string id, AnimationClip[] clips)
        {
            var controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/" + id + ".controller");
            foreach (string parameter in new[] { "Speed", "VerticalSpeed", "WalkRate" })
                controller.AddParameter(parameter, AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            foreach (string parameter in new[] { "Landing", "BumpWall", "BumpCeiling", "Interact" })
                controller.AddParameter(parameter, AnimatorControllerParameterType.Trigger);
            var machine = controller.layers[0].stateMachine;
            var states = new AnimatorState[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                states[i] = machine.AddState(clips[i].name);
                states[i].motion = clips[i];
            }
            machine.defaultState = states[0];
            states[1].speedParameter = "WalkRate";
            states[1].speedParameterActive = true;
            Transition(states[0], states[1], false, Cond(AnimatorConditionMode.Greater, .05f, "Speed"));
            Transition(states[1], states[0], false, Cond(AnimatorConditionMode.Less, .05f, "Speed"));
            foreach (int i in new[] { 0, 1 })
            {
                Transition(states[i], states[2], false, Cond(AnimatorConditionMode.IfNot, 0f, "Grounded"), Cond(AnimatorConditionMode.Greater, .05f, "VerticalSpeed"));
                Transition(states[i], states[3], false, Cond(AnimatorConditionMode.IfNot, 0f, "Grounded"), Cond(AnimatorConditionMode.Less, .05f, "VerticalSpeed"));
            }
            Transition(states[2], states[3], false, Cond(AnimatorConditionMode.IfNot, 0f, "Grounded"), Cond(AnimatorConditionMode.Less, .05f, "VerticalSpeed"));
            foreach (int i in new[] { 2, 3, 4, 5, 6, 7 })
            {
                bool exit = i >= 4;
                Transition(states[i], states[0], exit, Cond(AnimatorConditionMode.If, 0f, "Grounded"), Cond(AnimatorConditionMode.Less, .05f, "Speed"));
                Transition(states[i], states[1], exit, Cond(AnimatorConditionMode.If, 0f, "Grounded"), Cond(AnimatorConditionMode.Greater, .05f, "Speed"));
                if (!exit) continue;
                Transition(states[i], states[2], true, Cond(AnimatorConditionMode.IfNot, 0f, "Grounded"), Cond(AnimatorConditionMode.Greater, .05f, "VerticalSpeed"));
                Transition(states[i], states[3], true, Cond(AnimatorConditionMode.IfNot, 0f, "Grounded"), Cond(AnimatorConditionMode.Less, .05f, "VerticalSpeed"));
            }
            for (int i = 4; i < states.Length; i++)
            {
                var transition = machine.AddAnyStateTransition(states[i]);
                transition.hasExitTime = false;
                transition.hasFixedDuration = true;
                transition.duration = .025f;
                transition.canTransitionToSelf = false;
                transition.AddCondition(AnimatorConditionMode.If, 0f, clips[i].name);
            }
            return controller;
        }

        private static AnimatorCondition Cond(AnimatorConditionMode mode, float threshold, string parameter) =>
            new AnimatorCondition { mode = mode, threshold = threshold, parameter = parameter };

        private static void Transition(AnimatorState from, AnimatorState to, bool exit, params AnimatorCondition[] conditions)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = exit;
            transition.exitTime = .65f;
            transition.hasFixedDuration = true;
            transition.duration = .035f;
            foreach (var condition in conditions) transition.AddCondition(condition.mode, condition.threshold, condition.parameter);
        }
    }
}
