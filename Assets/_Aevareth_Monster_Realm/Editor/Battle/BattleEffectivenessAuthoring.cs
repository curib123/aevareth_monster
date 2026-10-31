using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Adds the saved, inspector-editable effectiveness sockets to the four battle cards.</summary>
    public static class BattleEffectivenessAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const string Art = "Assets/_Aevareth_Monster_Realm/Art/UI/Battle/effectiveness_";

        [MenuItem("Tools/Aevareth/Project/Author Battle Effectiveness Indicators")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var sprites = new[] { "advantage", "neutral", "disadvantage" }
                .Select(name => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png")).ToArray();
            if (sprites.Any(sprite => sprite == null)) throw new InvalidOperationException("The battle effectiveness sprites are missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cards = screen.GetComponentsInChildren<BattleSkillCardView>(true);
                if (cards.Length != 4) throw new InvalidOperationException("The four authored battle skill cards are required.");
                foreach (var card in cards)
                {
                    var existing = card.transform.Find("Effectiveness Indicator");
                    if (existing != null && existing.GetComponent<Image>() == null)
                        throw new InvalidOperationException("The effectiveness socket is incomplete on " + card.name);
                }
                foreach (var card in cards)
                {
                    var existing = card.transform.Find("Effectiveness Indicator");
                    var icon = existing != null ? existing.GetComponent<Image>() :
                        new GameObject("Effectiveness Indicator", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
                    if (existing == null) { icon.gameObject.layer = card.gameObject.layer; icon.transform.SetParent(card.transform, false); }
                    var rect = icon.rectTransform;
                    rect.anchorMin = new Vector2(.88f, .70f); rect.anchorMax = new Vector2(.96f, .96f);
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    icon.sprite = sprites[1]; icon.enabled = false; icon.color = Color.white;
                    icon.preserveAspect = true; icon.raycastTarget = false;
                    var data = new SerializedObject(card);
                    data.FindProperty("_effectivenessIcon").objectReferenceValue = icon;
                    data.FindProperty("_advantageIcon").objectReferenceValue = sprites[0];
                    data.FindProperty("_neutralIcon").objectReferenceValue = sprites[1];
                    data.FindProperty("_disadvantageIcon").objectReferenceValue = sprites[2];
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
