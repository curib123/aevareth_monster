using System.Collections;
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
