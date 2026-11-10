using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class EditorFirstSkillRuntimeTests
    {
        [UnityTest]
        public IEnumerator MissingCardIsNotConstructedAndFallbackClonesAuthoredDesign()
        {
            var host=new GameObject("Isolated runtime skill authoring boundary",typeof(RectTransform),typeof(Image),typeof(Button));
            try
            {
                Assert.That(SkillCardPanel.Attach(host.GetComponent<Button>()),Is.Null);
                Assert.That(host.transform.childCount,Is.Zero);
                Assert.That(host.GetComponent<SkillCardPanel>(),Is.Null);
                var artwork=SkillArtworkView.Create(host.transform);
                Assert.That(artwork,Is.Not.Null);
                Assert.That(artwork.Icon,Is.Not.Null);
                var status=SkillStatusPresentation.Create(host.transform,null,Color.white);
                Assert.That(status,Is.Not.Null);
                Assert.That(status.gameObject.activeSelf,Is.False);
                status.CopyDesign(null,null,Aevareth.Adventure.StatusKind.Poison,false);
                status.SetStatus(2,0,0,1,115);
                Assert.That(status.CounterText,Is.EqualTo("Poison · 2 turns left"));
                yield return null;
                Assert.That(host.GetComponentsInChildren<Text>(true).Length,Is.EqualTo(1));
            }
            finally { Object.Destroy(host); }
        }
    }
}
