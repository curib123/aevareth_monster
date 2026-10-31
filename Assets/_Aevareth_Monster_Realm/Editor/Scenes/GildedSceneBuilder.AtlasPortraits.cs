using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class GildedSceneBuilder
    {
        private static void StyleAtlasPortraits(WorldSelectionView view)
        {
            var portraits = ReadArray<Image>(view, "_portraits");
            if (portraits.Length != 5 || portraits.Any(p => p == null || p.transform.parent == null))
                throw new InvalidOperationException("The five authored atlas portrait wells are required.");
            foreach (var portrait in portraits)
            {
                var well = portrait.transform.parent.GetComponent<Image>();
                if (well == null) throw new InvalidOperationException("An atlas portrait well has no image.");
                var ornament = well.transform.Find("Gilded Ornament");
                if (ornament != null) Object.DestroyImmediate(ornament.gameObject);
                foreach (var outline in well.GetComponents<Outline>()) Object.DestroyImmediate(outline);
                well.sprite = AdventureUiBuilder.Circle;
                well.type = Image.Type.Simple;
                well.color = GildedArtBuilder.Gold;
                well.raycastTarget = false;
                var interior = well.transform.Find("Portrait Circle Interior");
                var face = interior != null ? interior.GetComponent<Image>() : CreateImage("Portrait Circle Interior", well.transform, AdventureUiBuilder.Circle);
                face.sprite = AdventureUiBuilder.Circle;
                face.type = Image.Type.Simple;
                face.color = GildedArtBuilder.Ink;
                face.raycastTarget = false;
                Stretch(face.rectTransform);
                face.rectTransform.offsetMin = Vector2.one * 4f;
                face.rectTransform.offsetMax = Vector2.one * -4f;
                face.transform.SetAsFirstSibling();
            }
        }

        [MenuItem("Tools/Aevareth/Project/Style Atlas Portrait Circles")]
        public static void AuthorAtlasPortraits()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string path = Root + "/Scenes/World Map/World Map.unity";
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                StyleAtlasPortraits(view);
                view.ApplyLayout();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save atlas portrait circles.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
