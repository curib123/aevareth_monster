using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit, additive authoring for selected six-frame skill impacts.</summary>
    public static class SkillImpactFramesAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string ChildName = "Authored Impact Frames";

        [MenuItem("Tools/Aevareth/Skills/Author Selected Impact Frames")]
        public static void AuthorSelected() => AuthorAvailable(false);

        [MenuItem("Tools/Aevareth/Skills/Author New Impact Frames for Android ASTC")]
        public static void AuthorSelectedAndroidAstc() => AuthorAvailable(true);

        private static void AuthorAvailable(bool androidAstc)
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            // ASTC is an opt-in for projects targeting devices that support it;
            // other Android devices may decompress it into a large RGBA texture.
            if (androidAstc && !TextureImporter.IsPlatformTextureFormatValid(
                TextureImporterType.Sprite, BuildTarget.Android, TextureImporterFormat.ASTC_8x8))
                throw new InvalidOperationException("ASTC 8x8 is unavailable for Android sprites in this Editor.");
            // Only skills with explicitly supplied, individually named source artwork
            // are eligible. The tool never invents or assigns shared images to skills.
            var selectedSkills = BattleSkills.All.Where(skill => File.Exists(SheetPath(skill.Id)))
                .Select(skill => skill.Id).ToArray();
            if (selectedSkills.Length == 0) throw new InvalidOperationException("No individually authored impact sheets were found.");
            // Validate the whole selection before changing any importer or prefab.
            foreach (string id in selectedSkills)
            {
                string sheet = SheetPath(id);
                if (!File.Exists(sheet)) throw new InvalidOperationException("Missing impact sprite sheet: " + sheet);
                var texture = new Texture2D(2, 2);
                try
                {
                    if (!texture.LoadImage(File.ReadAllBytes(sheet)) || texture.width != 1536 || texture.height != 1024)
                        throw new InvalidOperationException("Expected a 1536 x 1024, 3-by-2 impact sheet: " + sheet);
                }
                finally { UnityEngine.Object.DestroyImmediate(texture); }
                var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(PrefabPath(id));
                if (owner == null || owner.SkillId != id) throw new InvalidOperationException("Missing or mismatched skill prefab: " + id);
            }
            foreach (string id in selectedSkills) Author(id, androidAstc);
            AssetDatabase.SaveAssets();
        }

        private static void Author(string id, bool androidAstc)
        {
            // Existing prefabs remain designer-owned. In particular, do not rerun a
            // texture importer merely because an already-bound skill is in the batch.
            var asset = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(PrefabPath(id));
            var assetFields = new SerializedObject(asset);
            var currentImage = assetFields.FindProperty("_impactFrameImage").objectReferenceValue as Image;
            var currentAnimator = assetFields.FindProperty("_impactFrameAnimator").objectReferenceValue as Animator;
            var currentFrames = assetFields.FindProperty("_impactFrames");
            var currentChild = asset.transform.Find(ChildName);
            if (currentImage != null || currentAnimator != null || currentChild != null)
            {
                if (currentImage == null || currentAnimator == null || currentChild == null ||
                    currentImage.transform != currentChild || currentAnimator.transform != currentChild ||
                    currentAnimator.runtimeAnimatorController == null || currentFrames.arraySize != 6 ||
                    Enumerable.Range(0, 6).Any(i => currentFrames.GetArrayElementAtIndex(i).objectReferenceValue == null))
                    throw new InvalidOperationException("Conflicting authored impact in " + id);
                return;
            }
            var frames = ImportFrames(id, androidAstc);
            var clip = ImpactClip(id, frames);
            var controller = ImpactController(id, clip);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath(id));
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                if (owner == null || owner.SkillId != id) throw new InvalidOperationException("Skill prefab changed during authoring: " + id);
                var fields = new SerializedObject(owner);
                var bound = fields.FindProperty("_impactFrameImage").objectReferenceValue as Image;
                var existing = root.transform.Find(ChildName);
                if (bound != null || existing != null)
                {
                    // Never restyle or replace a previously authored impact on a rerun.
                    if (bound == null || existing == null || bound.transform != existing ||
                        fields.FindProperty("_impactFrameAnimator").objectReferenceValue != existing.GetComponent<Animator>())
                        throw new InvalidOperationException("Conflicting authored impact in " + id);
                    return;
                }
                var child = new GameObject(ChildName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Animator));
                child.layer = root.layer; child.transform.SetParent(root.transform, false);
                var rect = (RectTransform)child.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
                var skill = BattleSkills.Find(id);
                bool ultimate = skill != null && skill.Role == SkillRole.Ultimate;
                rect.sizeDelta = ultimate ? new Vector2(560, 560) : new Vector2(420, 420);
                var image = child.GetComponent<Image>(); image.sprite = frames[0]; image.preserveAspect = true;
                image.raycastTarget = false; image.color = Color.clear;
                var animator = child.GetComponent<Animator>(); animator.runtimeAnimatorController = controller;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.speed = 0;
                owner.ConfigureImpactFrames(image, animator, frames);
                // Finisher artwork gets a stronger but still portrait-safe footprint.
                // Persist it on the individual prefab so designers can retune it.
                if (ultimate)
                {
                    var tuning = new SerializedObject(owner);
                    tuning.FindProperty("_impactFrameSize").vector2Value = new Vector2(560, 560);
                    tuning.ApplyModifiedPropertiesWithoutUndo();
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(id)) == null)
                    throw new InvalidOperationException("Could not save authored impact for " + id);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Sprite[] ImportFrames(string id, bool androidAstc)
        {
            string path = SheetPath(id);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Cannot import " + path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 512; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048; importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Compressed;
            var factory = new SpriteDataProviderFactories(); factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects();
            var ids = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            var nameIds = ids.GetNameFileIdPairs().ToList();
            var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(PrefabPath(id));
            var ownerFields = new SerializedObject(owner);
            bool unbound = ownerFields.FindProperty("_impactFrameImage").objectReferenceValue == null &&
                ownerFields.FindProperty("_impactFrameAnimator").objectReferenceValue == null &&
                owner.transform.Find(ChildName) == null &&
                AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationPath(id) + ".anim") == null &&
                AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimationPath(id) + ".controller") == null;
            bool generated = previous.Length > 0 && unbound && previous.All(item => IsAutomaticSlice(item.name, id));
            bool fresh = unbound && (previous.Length == 0 || generated);
            var android = importer.GetPlatformTextureSettings("Android");
            if (ConfigureOptionalAndroidAstc(android, fresh, androidAstc))
                importer.SetPlatformTextureSettings(android);
            var retained = generated ? new System.Collections.Generic.List<SpriteRect>() : previous.ToList();
            if (generated) nameIds.RemoveAll(pair => IsAutomaticSlice(pair.name, id));
            var names = Enumerable.Range(0, 6).Select(index => id + "-impact-" + index.ToString("00")).ToArray();
            var rects = new SpriteRect[6];
            for (int i = 0; i < rects.Length; i++)
            {
                Rect wanted = new Rect((i % 3) * 512, (1 - i / 3) * 512, 512, 512);
                var existing = previous.FirstOrDefault(item => item.name == names[i]);
                if (existing != null && existing.rect != wanted) throw new InvalidOperationException("Existing impact slice has different framing: " + names[i]);
                rects[i] = existing ?? new SpriteRect { name = names[i], spriteID = GUID.Generate(), rect = wanted,
                    alignment = SpriteAlignment.Center, pivot = Vector2.one * .5f };
                if (existing == null) retained.Add(rects[i]);
                var previousName = nameIds.FirstOrDefault(pair => pair.name == names[i]);
                if (previousName != null && !previousName.GetFileGUID().Equals(rects[i].spriteID))
                    throw new InvalidOperationException("Existing impact sprite identity conflicts: " + names[i]);
                if (previousName == null) nameIds.Add(new SpriteNameFileIdPair(names[i], rects[i].spriteID));
            }
            // Only a wholly automatic, still-unbound fresh sheet is replaced. Preserve
            // all other slices and file IDs when rerunning or encountering artist work.
            provider.SetSpriteRects(retained.ToArray());
            ids.SetNameFileIdPairs(nameIds);
            provider.Apply(); importer.SaveAndReimport();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(sprite => sprite.name);
            return names.Select(name => sprites.TryGetValue(name, out var sprite) ? sprite : throw new InvalidOperationException("Missing slice " + name)).ToArray();
        }

        private static AnimationClip ImpactClip(string id, Sprite[] frames)
        {
            string path = AnimationPath(id) + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            var binding = EditorCurveBinding.PPtrCurve("", typeof(Image), "m_Sprite");
            if (clip != null)
            {
                var existing = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                if (existing == null || existing.Length != 7 || Enumerable.Range(0, 6).Any(i => existing[i].value != frames[i]))
                    throw new InvalidOperationException("An existing artist clip differs from the requested frames: " + path);
                return clip;
            }
            clip = new AnimationClip { name = id + " impact", frameRate = 24f };
            var keys = new ObjectReferenceKeyframe[7];
            for (int i = 0; i < 6; i++) keys[i] = new ObjectReferenceKeyframe { time = i / 6f, value = frames[i] };
            keys[6] = new ObjectReferenceKeyframe { time = 1f, value = frames[5] };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static AnimatorController ImpactController(string id, AnimationClip clip)
        {
            string path = AnimationPath(id) + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller != null)
            {
                if (!controller.layers.Any(layer => layer.stateMachine.states.Any(state => state.state.name == "Impact" && state.state.motion == clip)))
                    throw new InvalidOperationException("An existing artist controller does not contain the requested impact: " + path);
                return controller;
            }
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            var state = machine.AddState("Impact"); state.motion = clip; machine.defaultState = state;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static string SheetPath(string id) => Root + "Art/VFX/" + id + "-impact.png";
        private static string PrefabPath(string id) => ElementalSkillAssetBuilder.PrefabRoot + "/" + id + ".prefab";
        private static string AnimationPath(string id) => Root + "Animations/Skills/" + id + "-impact";
        private static bool ConfigureOptionalAndroidAstc(TextureImporterPlatformSettings android, bool unbound, bool enabled)
        {
            // Never replace an existing platform-specific artist choice, even on a
            // new/unbound sheet. Keep the source dimensions and six 512px slices.
            if (!enabled || !unbound || android == null || android.overridden) return false;
            android.name = "Android";
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_8x8; // RGBA, 8x8 texel blocks.
            android.maxTextureSize = 2048;
            android.textureCompression = TextureImporterCompression.Compressed;
            android.crunchedCompression = false;
            return true;
        }
        private static bool IsAutomaticSlice(string name, string id)
        {
            string prefix = id + "-impact_";
            return name != null && name.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(name.Substring(prefix.Length), out int index) && index >= 0;
        }
    }
}
