using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class EditorFirstAdventureTests
    {
        [Test] public void RealmPanelReusesAuthoredChromeAndReplacesCloseCallback()
        {
            var owner=new GameObject("Authored realm canvas",typeof(RectTransform),typeof(Canvas));
            try
            {
                ((RectTransform)owner.transform).sizeDelta=new Vector2(1080,1920);
                var panel=owner.AddComponent<RealmPanel>();panel.Author(CommerceUiTheme.Load());
                var authored=owner.GetComponentsInChildren<Transform>(true).Select(t=>t.GetEntityId()).ToArray();
                var content=panel.Body;int closed=0;
                panel.Open("First title",CommerceUiTheme.Load(),()=>closed++);panel.Close();
                panel.Open("Second title",CommerceUiTheme.Load(),()=>closed++);
                Assert.That(panel.Body,Is.SameAs(content));
                Assert.That(owner.GetComponentsInChildren<Transform>(true).Select(t=>t.GetEntityId()),Is.EqualTo(authored));
                Assert.That(owner.GetComponentsInChildren<Text>().Single(t=>t.name=="Realm Panel Title").text,Is.EqualTo("Second title"));
                owner.GetComponentsInChildren<Button>().Single(b=>b.name=="Close Realm Panel").onClick.Invoke();
                Assert.That(closed,Is.EqualTo(2));
            }
            finally{Object.DestroyImmediate(owner);}
        }
        [Test] public void JournalAuthorIsIdempotentAndKeepsItsTemplatesInactive()
        {
            var owner=new GameObject("Authored journal",typeof(RectTransform));
            try
            {
                var view=owner.AddComponent<AdventureJournalView>();view.Author(CommerceUiTheme.Load());
                var authored=owner.GetComponentsInChildren<Transform>(true).Select(t=>t.GetEntityId()).ToArray();
                view.Author(CommerceUiTheme.Load());
                Assert.That(owner.GetComponentsInChildren<Transform>(true).Select(t=>t.GetEntityId()),Is.EqualTo(authored));
                Assert.That(owner.transform.Find("Journal Authored Templates").gameObject.activeSelf,Is.False);
                Assert.That(owner.GetComponentsInChildren<RealmPanel>(true).Single().IsOpen,Is.False);
            }
            finally{Object.DestroyImmediate(owner);}
        }
    }
}
