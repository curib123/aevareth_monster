using System;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit additive prefab authoring. Call after the native layer builder in a disposable project.</summary>
    public static class SkillCinematicAuthoring
    {
        public static void UpgradeExistingPrefabs()
        {
            NativeSkillVfxSceneBuilder.RequireIsolation();
            int count = 0;
            foreach (BattleSkill skill in BattleSkills.All)
            {
                string path = ElementalSkillAssetBuilder.PrefabRoot + "/" + skill.Id + ".prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var presentation = root.GetComponent<BattleSkillPresentation>();
                    if (presentation == null) throw new InvalidOperationException("Missing skill owner: " + path);
                    ConfigurePrefab(presentation, skill);
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Cannot author cinematic: " + path);
                    count++;
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Authored " + count + " independent skill cinematic profiles and bounded artwork cut-ins; existing timing and cue references retained.");
        }

        public static void ConfigurePrefab(BattleSkillPresentation presentation, BattleSkill skill)
        {
            if (presentation == null || skill == null) throw new ArgumentNullException(nameof(presentation));
            var cutIn = presentation.CinematicCutIn;
            bool newRoot = false;
            if (cutIn == null)
            {
                Transform existing = presentation.transform.Find("Cinematic Cut In");
                newRoot = existing == null;
                var rect = existing != null ? existing as RectTransform : Rect("Cinematic Cut In", presentation.transform);
                cutIn = rect.GetComponent<SkillCinematicCutIn>();
                if (cutIn == null) cutIn = rect.gameObject.AddComponent<SkillCinematicCutIn>();
            }
            RectTransform root = cutIn.rectTransform;
            if (newRoot)
            {
                root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
                root.offsetMin = root.offsetMax = Vector2.zero;
                root.localScale = Vector3.one; root.localRotation = Quaternion.identity;
            }
            Image caster = Image("Current caster", root, out bool newCaster);
            Image art = Image("Skill artwork", root, out bool newArt);
            Transform existingTitle = root.Find("Skill name");
            bool newTitle = existingTitle == null || existingTitle.GetComponent<Text>() == null;
            Text title = existingTitle != null ? existingTitle.GetComponent<Text>() : null;
            if (title == null) title = (existingTitle != null ? existingTitle.gameObject : Rect("Skill name", root).gameObject).AddComponent<Text>();
            if (newTitle)
            {
                title.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Aevareth_Monster_Realm/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                title.fontSize = 42; title.fontStyle = FontStyle.Bold; title.alignment = TextAnchor.MiddleCenter;
                title.resizeTextForBestFit = true; title.resizeTextMinSize = 28; title.resizeTextMaxSize = 42;
                title.horizontalOverflow = HorizontalWrapMode.Wrap; title.verticalOverflow = VerticalWrapMode.Truncate;
                title.raycastTarget = false;
                title.text = cutIn.Profile == null ? skill.DisplayName : cutIn.Profile.Title;
            }
            caster.sprite = null; // A casting monster is never serialized into a shared skill.
            if (newArt) art.sprite = presentation.Artwork;
            if (cutIn.Profile == null)
            {
                cutIn.Configure(SkillCinematicProfiles.For(skill), caster, art, title, presentation.Artwork);
                cutIn.Sample(0f, false, false);
                cutIn.ResetEffect();
            }
            else if (newCaster || newArt || newTitle)
            {
                // Repair bindings additively, without sampling/resetting artist transforms, typography or art.
                var serialized = new SerializedObject(cutIn);
                serialized.FindProperty("_casterPortrait").objectReferenceValue = caster;
                serialized.FindProperty("_skillArtwork").objectReferenceValue = art;
                serialized.FindProperty("_title").objectReferenceValue = title;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            presentation.ConfigureCinematic(cutIn);
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform)); child.layer = 5;
            var rect = (RectTransform)child.transform; rect.SetParent(parent, false);
            rect.pivot = Vector2.one * .5f; return rect;
        }
        private static Image Image(string name, Transform parent, out bool created)
        {
            Transform child = parent.Find(name);
            Image image = child != null ? child.GetComponent<Image>() : null;
            created = image == null;
            if (created)
            {
                image = (child != null ? child.gameObject : Rect(name, parent).gameObject).AddComponent<Image>();
                image.raycastTarget = false; image.preserveAspect = true;
            }
            return image;
        }
    }
}
