using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring of the sleeping recovery visuals in Home: the shared recovery-reveal material, the
    /// TexCoord1 canvas channel it reads, and for the hero and the rest-card template a <see cref="MonsterRecoveryReveal"/>
    /// plus an authored <see cref="SleepRecoveryFx"/> pool (three Z glyphs, motes, burst, +HP and full-recovery texts).
    /// Reuses the existing tutorial glow sprite and Zzz font: no new textures. Never runs on import, startup or Play Mode;
    /// a repeated run validates and keeps later Inspector tuning.
    /// </summary>
    public static class SleepRecoveryVisualAuthoring
    {
        public const string ShaderPath = HomeTutorialAuthoring.Root + "/Runtime/UI/Shaders/Sleep/MonsterRecoveryReveal.shader";
        public const string MaterialPath = HomeTutorialAuthoring.Root + "/Art/VFX/Sleep/MonsterRecoveryReveal.mat";
        public const string FxName = "Sleep Recovery FX";
        private const int Motes = 8, BurstMotes = 10;

        private struct Tuning
        {
            public Vector2 ZTravel; public float MoteSize; public int GainSize, RecoveredSize;
        }

        [MenuItem("Tools/Aevareth/Home/Author Sleep Recovery Visuals")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var material = EnsureMaterial();
            var glow = AssetDatabase.LoadAssetAtPath<Sprite>(HomeTutorialAuthoring.GlowSpritePath);
            if (glow == null) throw new InvalidOperationException("The shared glow sprite is missing: " + HomeTutorialAuthoring.GlowSpritePath);
            AuthorHome(material, glow);
            AssetDatabase.SaveAssets();
            Debug.Log("Sleep recovery visuals authored.");
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.SleepRecoveryVisualAuthoring.AuthorBatch</summary>
        public static void AuthorBatch() => Author();

        public static Material EnsureMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (existing != null) return existing;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) throw new InvalidOperationException("The recovery reveal shader is missing: " + ShaderPath);
            EnsureFolder(System.IO.Path.GetDirectoryName(MaterialPath).Replace('\\', '/'));
            var material = new Material(shader) { name = "MonsterRecoveryReveal" };
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        private static void AuthorHome(Material material, Sprite glow)
        {
            var scene = SceneManager.GetSceneByPath(HomeTutorialAuthoring.HomeScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(HomeTutorialAuthoring.HomeScenePath, OpenSceneMode.Additive);
            try
            {
                var canvasObject = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Home Canvas");
                var canvas = canvasObject != null ? canvasObject.GetComponent<Canvas>() : null;
                if (canvas == null) throw new InvalidOperationException("The Home scene has no Home Canvas.");
                bool changed = false;
                if ((canvas.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1) == 0)
                {
                    canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
                    EditorUtility.SetDirty(canvas);
                    changed = true;
                }

                var hub = canvasObject.GetComponentInChildren<HomeHubScreen>(true);
                if (hub == null) throw new InvalidOperationException("The Home scene has no HomeHubScreen.");
                var hubFields = new SerializedObject(hub);
                var hero = hubFields.FindProperty("_hero").objectReferenceValue as Image;
                var heroZzz = hubFields.FindProperty("_heroSleepZzz").objectReferenceValue as Text;
                if (hero == null || heroZzz == null) throw new InvalidOperationException("The Home hero portrait and its Zzz must be bound.");
                // The hero's head anchor sits near the right-hand chrome, so its Z's drift up and slightly back over the body.
                changed |= AuthorPortrait(hubFields, "_heroReveal", "_heroFx", hero, heroZzz, material, glow,
                    new Tuning { ZTravel = new Vector2(-26f, 110f), MoteSize = .05f, GainSize = 38, RecoveredSize = 34 });

                var collection = canvasObject.GetComponentInChildren<MonsterRestCollection>(true);
                if (collection == null) throw new InvalidOperationException("The Home scene has no rest card collection.");
                var template = new SerializedObject(collection).FindProperty("_template").objectReferenceValue as MonsterRestCard;
                if (template == null) throw new InvalidOperationException("The rest card template is not bound.");
                var cardFields = new SerializedObject(template);
                var panel = cardFields.FindProperty("_panel").objectReferenceValue as MonsterCardPanel;
                var portrait = panel != null && panel.Portrait != null ? panel.Portrait : cardFields.FindProperty("_portrait").objectReferenceValue as Image;
                var cardZzz = cardFields.FindProperty("_zzz").objectReferenceValue as Text;
                if (portrait == null || cardZzz == null) throw new InvalidOperationException("The rest card portrait and its Zzz must be bound.");
                // Cards keep their selection badge at the top-right corner clear the same way, with compact texts.
                changed |= AuthorPortrait(cardFields, "_reveal", "_fx", portrait, cardZzz, material, glow,
                    new Tuning { ZTravel = new Vector2(-12f, 44f), MoteSize = .1f, GainSize = 18, RecoveredSize = 15 });

                if (!changed) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Home scene could not be saved.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool AuthorPortrait(SerializedObject owner, string revealField, string fxField, Image portrait, Text zzz,
            Material material, Sprite glow, Tuning tuning)
        {
            bool changed = false;
            var reveal = portrait.GetComponent<MonsterRecoveryReveal>();
            if (reveal == null) { reveal = portrait.gameObject.AddComponent<MonsterRecoveryReveal>(); changed = true; }
            var revealFields = new SerializedObject(reveal);
            if (revealFields.FindProperty("_material").objectReferenceValue == null)
            {
                revealFields.FindProperty("_material").objectReferenceValue = material;
                revealFields.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }

            var existing = portrait.transform.Find(FxName);
            SleepRecoveryFx fx = existing != null ? existing.GetComponent<SleepRecoveryFx>() : null;
            if (fx == null)
            {
                fx = BuildFx(portrait, zzz, glow, tuning);
                changed = true;
            }
            if (owner.FindProperty(revealField).objectReferenceValue != reveal || owner.FindProperty(fxField).objectReferenceValue != fx)
            {
                owner.FindProperty(revealField).objectReferenceValue = reveal;
                owner.FindProperty(fxField).objectReferenceValue = fx;
                owner.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }
            return changed;
        }

        private static SleepRecoveryFx BuildFx(Image portrait, Text zzz, Sprite glow, Tuning tuning)
        {
            int layer = portrait.gameObject.layer;
            var area = NewRect(FxName, portrait.transform, layer);
            area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one; area.offsetMin = area.offsetMax = Vector2.zero;
            var fx = area.gameObject.AddComponent<SleepRecoveryFx>();

            var halo = NewImage("Recovery Halo", area, glow, layer);
            halo.rectTransform.anchorMin = new Vector2(-.12f, -.05f); halo.rectTransform.anchorMax = new Vector2(1.12f, 1.1f);
            halo.rectTransform.offsetMin = halo.rectTransform.offsetMax = Vector2.zero;
            var motes = new Image[Motes];
            for (int i = 0; i < Motes; i++) motes[i] = NewMote("Recovery Mote " + (i + 1), area, glow, layer);
            var burst = new Image[BurstMotes];
            for (int i = 0; i < BurstMotes; i++) burst[i] = NewMote("Recovery Burst " + (i + 1), area, glow, layer);
            var gain = NewText("Recovery Gain", area, zzz.font, tuning.GainSize, new Color(.55f, 1f, .66f, 1f), "+0 HP", layer);
            var recovered = NewText("Recovery Complete", area, zzz.font, tuning.RecoveredSize, new Color(.9f, 1f, .86f, 1f), "Fully recovered!", layer);
            recovered.rectTransform.anchoredPosition = new Vector2(0f, area.rect.height * .5f + tuning.RecoveredSize * .9f);

            // Three larger Z glyphs inside the existing Zzz anchor (which follows the visible head), staggered along their drift;
            // the anchor's own single-line glyphs retire.
            var zs = new Text[3];
            float baseSize = Mathf.Max(18, zzz.fontSize), side = Mathf.Sign(tuning.ZTravel.x);
            for (int i = 0; i < 3; i++)
            {
                int size = Mathf.RoundToInt(baseSize * (.8f + .22f * i));
                var z = NewText("Sleep Z " + (i + 1), zzz.rectTransform, zzz.font, size, new Color(1f, .97f, .88f, 1f), i == 0 ? "z" : "Z", zzz.gameObject.layer,
                    new Color(.55f, .75f, 1f, .6f));
                z.rectTransform.anchorMin = z.rectTransform.anchorMax = new Vector2(.5f, .5f);
                z.rectTransform.anchoredPosition = new Vector2(side * i * baseSize * .28f, i * baseSize * .26f);
                zs[i] = z;
            }
            zzz.text = string.Empty;
            EditorUtility.SetDirty(zzz);

            var fields = new SerializedObject(fx);
            fields.FindProperty("_area").objectReferenceValue = area;
            Assign(fields.FindProperty("_zs"), zs);
            Assign(fields.FindProperty("_motes"), motes);
            Assign(fields.FindProperty("_burst"), burst);
            fields.FindProperty("_halo").objectReferenceValue = halo;
            fields.FindProperty("_gain").objectReferenceValue = gain;
            fields.FindProperty("_recovered").objectReferenceValue = recovered;
            fields.FindProperty("_zTravel").vector2Value = tuning.ZTravel;
            fields.FindProperty("_moteSize").floatValue = tuning.MoteSize;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return fx;
        }

        private static void Assign<T>(SerializedProperty array, T[] values) where T : Object
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static RectTransform NewRect(string name, Transform parent, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, int layer)
        {
            var rect = NewRect(name, parent, layer);
            rect.gameObject.AddComponent<CanvasRenderer>();
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.raycastTarget = false; image.preserveAspect = true;
            image.color = new Color(.46f, 1f, .6f, 0f); image.enabled = false;
            return image;
        }

        private static Image NewMote(string name, Transform parent, Sprite sprite, int layer)
        {
            var image = NewImage(name, parent, sprite, layer);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, .5f);
            image.rectTransform.sizeDelta = new Vector2(20f, 20f);
            return image;
        }

        private static Text NewText(string name, Transform parent, Font font, int size, Color color, string text, int layer, Color? glow = null)
        {
            var rect = NewRect(name, parent, layer);
            rect.gameObject.AddComponent<CanvasRenderer>();
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font; label.fontSize = size; label.fontStyle = FontStyle.Bold; label.text = text;
            label.alignment = TextAnchor.MiddleCenter; label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow; label.raycastTarget = false;
            label.color = new Color(color.r, color.g, color.b, 0f); label.enabled = false;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(size * 8f, size * 1.6f);
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = glow ?? new Color(.04f, .22f, .1f, .85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return label;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
