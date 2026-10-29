using System;
using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class EditorFirstMiscTests
    {
        [Test] public void AvatarAuthorStoresOneReusableMeshAndIsIdempotent()
        {
            var owner=new GameObject("Authored avatar",typeof(RectTransform),typeof(Image));
            try
            {
                var avatar=owner.AddComponent<ExplorationAvatarView>();
                avatar.ConfigureAssets(owner.GetComponent<Image>(),null,Array.Empty<ExplorationAvatarFrame>(),250,null,Array.Empty<ExplorationAvatarFrame>(),250,null,null,180);
                Assert.That(EditorFirstMiscAuthoring.AuthorRoot(owner),Is.True);
                var mesh=owner.GetComponent<ExplorationAvatarMesh>();Assert.That(mesh,Is.Not.Null);
                Assert.That(EditorFirstMiscAuthoring.AuthorRoot(owner),Is.False);
                Assert.That(owner.GetComponents<ExplorationAvatarMesh>().Single(),Is.SameAs(mesh));
            }
            finally{Object.DestroyImmediate(owner);}
        }
        [Test] public void CloseMedallionBindingKeepsAuthoredObjectsAndListeners()
        {
            var owner=new GameObject("Authored close",typeof(RectTransform),typeof(Image),typeof(Button));
            try
            {
                var button=owner.GetComponent<Button>();int clicks=0;button.onClick.AddListener(()=>clicks++);
                GameCloseButtonGraphic.Author(button);var mark=owner.GetComponentInChildren<GameCloseButtonGraphic>();
                GameCloseButtonGraphic.Apply(button);GameCloseButtonGraphic.Apply(button);button.onClick.Invoke();
                Assert.That(owner.GetComponentsInChildren<GameCloseButtonGraphic>().Single(),Is.SameAs(mark));
                Assert.That(button.targetGraphic,Is.SameAs(mark));Assert.That(clicks,Is.EqualTo(1));
            }
            finally{Object.DestroyImmediate(owner);}
        }
    }
}
