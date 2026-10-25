using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmSkillPresentationTests
    {
        [Test] public void CircularCardShowsActualFiniteUsesAndReadableDepletionWithoutMutatingRules()
        {
            var go=new GameObject("Skill",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try
            {
                var skill=BattleSkills.All[0];int maximum=skill.MaxUses;var panel=SkillCardPanel.Attach(go.GetComponent<Button>());
                panel.Show(skill,null,1,"Equipped · Slot 1",false,true);
                Assert.That(go.GetComponentsInChildren<SkillArtworkView>().Length,Is.EqualTo(1));
                Assert.That(go.GetComponentsInChildren<Text>().Any(t=>t.text=="1 / "+maximum+" uses"),Is.True);
                Assert.That(panel.Icon.sprite,Is.Not.Null);Assert.That(panel.Icon.preserveAspect,Is.True);
                panel.Show(skill,null,0,"Equipped · Slot 1",false,true);
                Assert.That(go.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("Depleted")&&t.text.Contains("Rest")),Is.True);
                Assert.That(go.GetComponentsInChildren<Text>().Any(t=>t.text=="0 / "+maximum+" uses"),Is.True);
                Assert.That(skill.MaxUses,Is.EqualTo(maximum));
                panel.EnsureVisuals();Assert.That(go.GetComponentsInChildren<SkillArtworkView>().Length,Is.EqualTo(1));
            }
            finally{Object.DestroyImmediate(go);}
        }
        [Test] public void EveryConfiguredMoveResolvesAnExistingLightweightRune()
        {foreach(var skill in BattleSkills.All)Assert.That(SkillArtworkView.Resolve(skill),Is.Not.Null,skill.Id);}
        [Test] public void TenPrismsUseOneNativeIconTypeAndKeepIndependentElementIdentity()
        {
            var go=new GameObject("Prisms",typeof(RectTransform));var catalog=CommerceCatalog.CreateDefaults();
            try
            {
                foreach(var element in Elements.All){var item=catalog.PrismFor(element);var icon=PrismIconGraphic.Create(go.transform,item,0,0,1,1);Assert.That(icon.Element,Is.EqualTo(element));Assert.That(icon.raycastTarget,Is.False);}
                Assert.That(go.GetComponentsInChildren<PrismIconGraphic>().Length,Is.EqualTo(10));
            }
            finally{Object.DestroyImmediate(go);Object.DestroyImmediate(catalog);}
        }
    }
}
