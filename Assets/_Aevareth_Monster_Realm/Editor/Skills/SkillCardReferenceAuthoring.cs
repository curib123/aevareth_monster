using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Applies the shared parchment skill-card face to the existing saved cards.</summary>
    public static class SkillCardReferenceAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Artwork = Root + "Art/UI/Skills/ElementalSkillCard.png";
        private const string LockArtwork = Root + "Art/UI/Generated/Icons/States/state_lock.png";
        private const string PrefabFolder = Root + "Prefabs/UI/Skills";
        private const string Prefab = PrefabFolder + "/AevarethElementalSkillCard.prefab";
        private static readonly string[] Paths =
        {
            Root + "Scenes/Home/Home.unity", Root + "Scenes/World Map/World Map.unity"
        };

        [MenuItem("Tools/Aevareth/Project/Author Reference Skill Cards")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var artworkPaths = Elements.All.Select(element => Root + "Art/UI/Skills/ElementalSkillCard_" + (element == MapElement.Grass ? "grass" : Elements.AssetKey(element)) + ".png").ToArray();
            foreach (string path in artworkPaths.Concat(new[] { Artwork }))
                if (!(AssetImporter.GetAtPath(path) is TextureImporter)) throw new InvalidOperationException("The new skill card artwork is missing: " + path);
            var parchment = ConfigureArtwork(Artwork);
            var elements = artworkPaths.Select(ConfigureArtwork).ToArray();
            var scenes = new Scene[Paths.Length];
            var opened = new bool[Paths.Length];
            GameObject prefab = null;
            try
            {
                for (int i = 0; i < Paths.Length; i++)
                {
                    scenes[i] = SceneManager.GetSceneByPath(Paths[i]);
                    opened[i] = !scenes[i].IsValid() || !scenes[i].isLoaded;
                    if (opened[i]) scenes[i] = EditorSceneManager.OpenScene(Paths[i], OpenSceneMode.Additive);
                }
                if (AssetDatabase.LoadAssetAtPath<GameObject>(Prefab) != null) prefab = PrefabUtility.LoadPrefabContents(Prefab);
                var groups = scenes.Select(s => s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SkillCardPanel>(true)).ToArray()).ToArray();
                var template = prefab != null ? prefab.GetComponentsInChildren<SkillCardPanel>(true) : Array.Empty<SkillCardPanel>();
                var equipped = new[] { EquippedCards(scenes[0]), EquippedCards(scenes[1]) };
                if (groups.Any(cards => cards.Length == 0) || (prefab != null && template.Length != 1))
                    throw new InvalidOperationException("The existing Home, World Map or dedicated skill cards are missing.");
                foreach (var card in groups.SelectMany(g => g).Concat(template)) Validate(card);
                foreach (var card in equipped.SelectMany(g => g).Concat(template)) ValidateCorner(card);
                for (int i = 0; i < scenes.Length; i++)
                {
                    foreach (var card in groups[i]) Apply(card, parchment, elements);
                    foreach (var card in equipped[i]) AuthorCorner(card);
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if (!EditorSceneManager.SaveScene(scenes[i])) throw new InvalidOperationException("Could not save " + scenes[i].path);
                }
                if (prefab != null)
                {
                    Apply(template[0], parchment, elements);
                    AuthorCorner(template[0]);
                    if (PrefabUtility.SaveAsPrefabAsset(prefab, Prefab) == null) throw new InvalidOperationException("Could not save the skill card prefab.");
                }
                else
                {
                    if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder(Root + "Prefabs/UI", "Skills");
                    var card = CelestialPanelBuilder.CreateSkill(null, "Aevareth Elemental Skill Card");
                    try
                    {
                        Validate(card); ValidateCorner(card); Apply(card, parchment, elements); AuthorCorner(card);
                        if (PrefabUtility.SaveAsPrefabAsset(card.gameObject, Prefab) == null) throw new InvalidOperationException("Could not create the skill card prefab.");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(card.gameObject); }
                }
            }
            finally
            {
                if (prefab != null) PrefabUtility.UnloadPrefabContents(prefab);
                for (int i = scenes.Length - 1; i >= 0; i--)
                    if (opened[i] && scenes[i].IsValid() && scenes[i].isLoaded) EditorSceneManager.CloseScene(scenes[i], true);
            }
        }

        [MenuItem("Tools/Aevareth/Project/Author Skill Card Indicators")]
        public static void AuthorIndicators()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var lockSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LockArtwork);
            if (lockSprite == null) throw new InvalidOperationException("The skill lock artwork is missing: " + LockArtwork);
            var scenes = new Scene[2];
            var opened = new bool[2];
            GameObject prefab = null;
            try
            {
                for (int i = 0; i < scenes.Length; i++)
                {
                    scenes[i] = SceneManager.GetSceneByPath(Paths[i]);
                    opened[i] = !scenes[i].IsValid() || !scenes[i].isLoaded;
                    if (opened[i]) scenes[i] = EditorSceneManager.OpenScene(Paths[i], OpenSceneMode.Additive);
                }
                if (AssetDatabase.LoadAssetAtPath<GameObject>(Prefab) == null)
                    throw new InvalidOperationException("The dedicated skill card prefab is missing: " + Prefab);
                prefab = PrefabUtility.LoadPrefabContents(Prefab);
                var template = prefab.GetComponentsInChildren<SkillCardPanel>(true);
                if (template.Length != 1) throw new InvalidOperationException("The dedicated skill card prefab is incomplete.");
                var equipped = scenes.Select(EquippedCards).ToArray();
                var library = scenes.Select(scene => CodexCards(scene, "_skillPanels", SkillLearning.MaximumSavedProgressionSkills)).ToArray();
                foreach (var card in equipped.SelectMany(group => group).Concat(template)) ValidateCorner(card);
                foreach (var card in library.SelectMany(group => group).Concat(template)) ValidateLock(card);
                for (int i = 0; i < scenes.Length; i++)
                {
                    bool changed = false;
                    foreach (var card in equipped[i]) changed |= AuthorCorner(card);
                    foreach (var card in library[i]) changed |= AuthorLock(card, lockSprite);
                    if (!changed) continue;
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if (!EditorSceneManager.SaveScene(scenes[i])) throw new InvalidOperationException("Could not save " + scenes[i].path);
                }
                bool prefabChanged = AuthorCorner(template[0]);
                prefabChanged |= AuthorLock(template[0], lockSprite);
                if (prefabChanged && PrefabUtility.SaveAsPrefabAsset(prefab, Prefab) == null)
                    throw new InvalidOperationException("Could not save the dedicated skill card prefab.");
            }
            finally
            {
                if (prefab != null) PrefabUtility.UnloadPrefabContents(prefab);
                for (int i = scenes.Length - 1; i >= 0; i--)
                    if (opened[i] && scenes[i].IsValid() && scenes[i].isLoaded) EditorSceneManager.CloseScene(scenes[i], true);
            }
        }

        [MenuItem("Tools/Aevareth/Project/Enlarge Monster Skill Locks")]
        public static void EnlargeMonsterSkillLocks()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scenes = new Scene[2];
            var opened = new bool[2];
            try
            {
                var icons = new Image[2][];
                for (int i = 0; i < scenes.Length; i++)
                {
                    scenes[i] = SceneManager.GetSceneByPath(Paths[i]);
                    opened[i] = !scenes[i].IsValid() || !scenes[i].isLoaded;
                    if (opened[i]) scenes[i] = EditorSceneManager.OpenScene(Paths[i], OpenSceneMode.Additive);
                    var cards = CodexCards(scenes[i], "_skillPanels", SkillLearning.MaximumSavedProgressionSkills);
                    icons[i] = cards.Select(card => new SerializedObject(card).FindProperty("_libraryLockIcon").objectReferenceValue as Image).ToArray();
                    for (int j = 0; j < cards.Length; j++)
                    {
                        var icon = icons[i][j];
                        if (icon == null || icon.transform.parent != cards[j].transform ||
                            icon.rectTransform.anchorMin != new Vector2(1f, .5f) || icon.rectTransform.anchorMax != new Vector2(1f, .5f) ||
                            icon.rectTransform.pivot != new Vector2(1f, .5f))
                            throw new InvalidOperationException("The library lock hierarchy is invalid on " + cards[j].name);
                    }
                }
                for (int i = 0; i < scenes.Length; i++)
                {
                    foreach (var icon in icons[i])
                    {
                        Undo.RecordObject(icon.rectTransform, "Enlarge Monster Skill Lock");
                        icon.rectTransform.sizeDelta = new Vector2(72f, 72f);
                    }
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if (!EditorSceneManager.SaveScene(scenes[i])) throw new InvalidOperationException("Could not save " + scenes[i].path);
                }
            }
            finally
            {
                for (int i = scenes.Length - 1; i >= 0; i--)
                    if (opened[i] && scenes[i].IsValid() && scenes[i].isLoaded) EditorSceneManager.CloseScene(scenes[i], true);
            }
        }

        private static SkillCardPanel[] EquippedCards(Scene scene)
            => CodexCards(scene, "_equippedPanels", 4);

        private static SkillCardPanel[] CodexCards(Scene scene, string field, int count)
        {
            var views = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).ToArray();
            if (views.Length != 1) throw new InvalidOperationException("The shared monster details view is missing or ambiguous in " + scene.path);
            var slots = new SerializedObject(views[0]).FindProperty(field);
            if (slots == null || slots.arraySize < count || field == "_equippedPanels" && slots.arraySize != count)
                throw new InvalidOperationException("The " + field + " skill cards are missing in " + scene.path);
            var cards = Enumerable.Range(0, slots.arraySize)
                .Select(i => slots.GetArrayElementAtIndex(i).objectReferenceValue as SkillCardPanel).ToArray();
            if (cards.Any(card => card == null) || cards.Distinct().Count() != cards.Length)
                throw new InvalidOperationException("The " + field + " skill card bindings are incomplete in " + scene.path);
            return cards;
        }

        private static void ValidateCorner(SkillCardPanel card)
        {
            var field = new SerializedObject(card).FindProperty("_cornerRoleIcon");
            if (field == null) throw new InvalidOperationException("The corner role binding is missing on " + card.name);
            var existing = card.transform.Find("Skill Corner Role Icon");
            var bound = field.objectReferenceValue as SkillRoleIcon;
            if (existing != null && existing.GetComponent<SkillRoleIcon>() == null ||
                bound != null && (existing == null || bound.transform != existing))
                throw new InvalidOperationException("Unexpected corner role hierarchy on " + card.name);
        }

        private static bool AuthorCorner(SkillCardPanel card)
        {
            var existing = card.transform.Find("Skill Corner Role Icon");
            var icon = existing != null ? existing.GetComponent<SkillRoleIcon>() :
                new GameObject("Skill Corner Role Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkillRoleIcon)).GetComponent<SkillRoleIcon>();
            if (existing == null)
            {
                icon.gameObject.layer = card.gameObject.layer; icon.transform.SetParent(card.transform, false);
                var rect = icon.rectTransform;
                rect.anchorMin = rect.anchorMax = Vector2.one; rect.pivot = Vector2.one;
                rect.anchoredPosition = new Vector2(-26f, -32f); rect.sizeDelta = new Vector2(28f, 28f);
                icon.color = new Color(.10f, .23f, .24f); icon.raycastTarget = false;
                icon.gameObject.SetActive(false);
            }
            var data = new SerializedObject(card);
            var field = data.FindProperty("_cornerRoleIcon");
            bool changed = existing == null || field.objectReferenceValue != icon;
            if (!changed) return false;
            field.objectReferenceValue = icon;
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static void ValidateLock(SkillCardPanel card)
        {
            var field = new SerializedObject(card).FindProperty("_libraryLockIcon");
            if (field == null) throw new InvalidOperationException("The library lock binding is missing on " + card.name);
            var existing = card.transform.Find("Skill Library Lock Icon");
            var bound = field.objectReferenceValue as Image;
            if (existing != null && existing.GetComponent<Image>() == null ||
                bound != null && (existing == null || bound.transform != existing))
                throw new InvalidOperationException("Unexpected library lock hierarchy on " + card.name);
        }

        private static bool AuthorLock(SkillCardPanel card, Sprite sprite)
        {
            var existing = card.transform.Find("Skill Library Lock Icon");
            var icon = existing != null ? existing.GetComponent<Image>() :
                new GameObject("Skill Library Lock Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            if (existing == null)
            {
                icon.gameObject.layer = card.gameObject.layer; icon.transform.SetParent(card.transform, false);
                var rect = icon.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, .5f); rect.pivot = new Vector2(1f, .5f);
                rect.anchoredPosition = new Vector2(-16f, 0f); rect.sizeDelta = new Vector2(72f, 72f);
                icon.sprite = sprite; icon.preserveAspect = true; icon.raycastTarget = false;
                icon.gameObject.SetActive(false);
            }
            var data = new SerializedObject(card);
            var field = data.FindProperty("_libraryLockIcon");
            bool changed = existing == null || field.objectReferenceValue != icon;
            if (!changed) return false;
            field.objectReferenceValue = icon;
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static Sprite ConfigureArtwork(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The new skill card artwork is missing: " + path);
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            if (width < 100 || height < 100) throw new InvalidOperationException("Skill card artwork is too small to slice.");
            float border = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(width, height) * .10f));
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("Could not import the skill card artwork as a sprite: " + path);
            return sprite;
        }

        private static void Validate(SkillCardPanel card)
        {
            var data = new SerializedObject(card);
            if (card.GetComponent<Button>() == null || data.FindProperty("_artwork").objectReferenceValue == null ||
                new[] { "_title", "_role", "_effect", "_uses", "_state" }.Any(name => data.FindProperty(name).objectReferenceValue == null))
                throw new InvalidOperationException("Incomplete existing skill card: " + card.name);
            var existing = card.transform.Find("Skill Parchment Face");
            if (existing != null && existing.GetComponent<Image>() == null)
                throw new InvalidOperationException("Unexpected parchment face on " + card.name);
            if (card.GetComponent<Image>() == null && card.GetComponent<CelestialPanelGraphic>() == null)
                throw new InvalidOperationException("Unknown skill-card face on " + card.name);
        }

        private static void Apply(SkillCardPanel card, Sprite parchment, Sprite[] elements)
        {
            var button = card.GetComponent<Button>();
            var face = card.GetComponent<Image>();
            if (face == null)
            {
                var existing = card.transform.Find("Skill Parchment Face");
                face = existing != null ? existing.GetComponent<Image>() :
                    new GameObject("Skill Parchment Face", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
                if (existing == null) { face.gameObject.layer = card.gameObject.layer; face.transform.SetParent(card.transform, false); }
                face.transform.SetAsFirstSibling();
                var rect = face.rectTransform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var oldShell = card.GetComponent<CelestialPanelGraphic>();
                oldShell.enabled = false;
            }
            face.enabled = true; face.sprite = parchment; face.type = Image.Type.Sliced; face.fillCenter = true;
            face.pixelsPerUnitMultiplier = 3f; face.color = Color.white; face.raycastTarget = true;
            button.targetGraphic = face;
            var data = new SerializedObject(card);
            data.FindProperty("_referenceFace").objectReferenceValue = face;
            data.FindProperty("_referenceFaceBaseColor").colorValue = face.color;
            data.FindProperty("_neutralFace").objectReferenceValue = parchment;
            var faces = data.FindProperty("_elementFaces");
            faces.arraySize = elements.Length;
            for (int i = 0; i < elements.Length; i++) faces.GetArrayElementAtIndex(i).objectReferenceValue = elements[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            var title = (Text)data.FindProperty("_title").objectReferenceValue;
            var role = (Text)data.FindProperty("_role").objectReferenceValue;
            var effect = (Text)data.FindProperty("_effect").objectReferenceValue;
            var uses = (Text)data.FindProperty("_uses").objectReferenceValue;
            title.color = new Color(.035f, .09f, .13f);
            role.color = effect.color = uses.color = new Color(.35f, .40f, .37f);
            EditorUtility.SetDirty(card);
        }
    }
}
