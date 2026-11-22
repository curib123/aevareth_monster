using System.Collections;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class EditorFirstSkinRuntimeTests
    {
        [UnityTest]
        public IEnumerator NewElementsResolveAuthoredCaptureCuesAndProgressionPalettes()
        {
            var theme = AevarethUiRuntime.ResolveTheme();
            var catalog = CommerceCatalog.Load();
            var root = new GameObject("New element presentation fixture", typeof(RectTransform), typeof(CanvasRenderer));
            var progression = root.AddComponent<ProgressionCelebrationGraphic>();
            try
            {
                foreach (var element in new[] { MapElement.Land, MapElement.Dragonic, MapElement.Mythic })
                {
                    Assert.That(theme.FindSprite(AevarethUiSkin.ElementIconId(element)), Is.Not.Null);
                    Assert.That(theme.FindElementColor(element), Is.Not.EqualTo(theme.FindElementColor(MapElement.Grass)));
                    var item = catalog.PrismFor(element);
                    Assert.That(item.IsValid && item.Icon != null, Is.True);
                    var icon = PrismIconGraphic.Create(root.transform, item, 0, 0, 1, 1);
                    Assert.That(icon.Element, Is.EqualTo(element));
                    Assert.That(Resources.Load<AudioClip>("Aevareth/Audio/Sfx/" + PrismCues.Element(element)), Is.Not.Null);
                    progression.SetFrame(element, .42f, true, false);
                    yield return null;
                    progression.SetFrame(element, 1f, true, false);
                    yield return null;
                    Object.Destroy(icon.gameObject);
                }
            }
            finally { Object.Destroy(root); }
        }

        [UnityTest]
        public IEnumerator CollectionStatePreservesAuthoredCardAndUpdatesItsStateFrame()
        {
            var root=new GameObject("Collection card",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            var interiorObject=new GameObject("Face",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            interiorObject.transform.SetParent(root.transform,false);
            var frameObject=new GameObject("Aevareth State Frame",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            frameObject.transform.SetParent(root.transform,false);
            var button=root.GetComponent<Button>();var image=root.GetComponent<Image>();var interior=interiorObject.GetComponent<Image>();
            var frame=frameObject.GetComponent<Image>();var theme=AevarethUiRuntime.ResolveTheme();
            try
            {
                Assert.That(theme,Is.Not.Null);
                image.sprite=theme.FindSprite("brand_emblem");Assert.That(image.sprite,Is.Not.Null);
                var original=image.sprite;image.color=Color.magenta;image.type=Image.Type.Simple;image.pixelsPerUnitMultiplier=3f;
                interior.color=Color.cyan;interior.enabled=true;button.targetGraphic=image;
                button.navigation=new Navigation{mode=Navigation.Mode.None};int clicks=0;button.onClick.AddListener(()=>clicks++);
                AevarethUiSkin.ApplyCollectionState(button,"Grass",false,false,true,theme);
                Assert.That(frame.sprite,Is.SameAs(theme.FindSprite("frame_common")));
                AevarethUiSkin.ApplyCollectionState(button,"Grass",true,false,false,theme);
                Assert.That(frame.sprite,Is.SameAs(theme.FindSprite("frame_selected")));
                Assert.That(image.sprite,Is.SameAs(original));Assert.That(image.color,Is.EqualTo(Color.magenta));
                Assert.That(image.type,Is.EqualTo(Image.Type.Simple));Assert.That(image.pixelsPerUnitMultiplier,Is.EqualTo(3f));
                Assert.That(interior.enabled,Is.True);Assert.That(interior.color,Is.EqualTo(Color.cyan));
                Assert.That(button.targetGraphic,Is.SameAs(image));Assert.That(button.navigation.mode,Is.EqualTo(Navigation.Mode.None));
                button.onClick.Invoke();Assert.That(clicks,Is.EqualTo(1));
                yield return null;
            }
            finally { Object.Destroy(root); }
        }

        [UnityTest]
        public IEnumerator StaticSkinDoesNotOverwriteRuntimeTuningAndDynamicDecorationOffsetsOnlyOnce()
        {
            var host=new GameObject("Isolated skin runtime boundary",typeof(RectTransform));
            var labelObject=new GameObject("Dynamic State Label",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));
            labelObject.transform.SetParent(host.transform,false);
            var label=labelObject.GetComponent<Text>();
            try
            {
                var theme=AevarethUiRuntime.ResolveTheme();Assert.That(theme,Is.Not.Null);
                Assert.That(AevarethUiSkin.Apply(host.transform,theme),Is.Zero);
                Vector2 before=label.rectTransform.offsetMin;
                AevarethUiSkin.ApplyStatusLabel(label,"state_check",theme);
                Assert.That(label.transform.childCount,Is.EqualTo(1));
                Assert.That(label.rectTransform.offsetMin.x,Is.EqualTo(before.x+36f));
                Vector2 authoredOffset=label.rectTransform.offsetMin;
                AevarethUiSkin.ApplyStatusLabel(label,"state_lock",theme);
                Assert.That(label.transform.childCount,Is.EqualTo(1));
                Assert.That(label.rectTransform.offsetMin,Is.EqualTo(authoredOffset));
                Assert.That(label.GetComponentInChildren<Image>().raycastTarget,Is.False);
                yield return null;
            }
            finally { Object.Destroy(host); }
        }
    }
}
