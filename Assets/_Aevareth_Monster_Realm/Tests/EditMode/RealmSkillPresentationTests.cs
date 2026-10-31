using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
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
        [Test] public void CompactCardShowsDepletionEvenWhenItsNormalStateIsHidden()
        {
            var go=new GameObject("Compact skill",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try
            {
                var panel=SkillCardPanel.Attach(go.GetComponent<Button>());var skill=BattleSkills.All[0];
                var state=go.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill State");
                panel.Show(skill,null,1,string.Empty,false,true);Assert.That(state.gameObject.activeSelf,Is.False);
                panel.Show(skill,null,0,string.Empty,false,true);Assert.That(state.gameObject.activeSelf,Is.True);
                Assert.That(state.text,Does.Contain("Depleted").And.Contain("Rest"));
                panel.Show(skill,null,1,string.Empty,false,true);Assert.That(state.gameObject.activeSelf,Is.False);
            }
            finally {Object.DestroyImmediate(go);}
        }
        [Test] public void RefreshPreservesAuthoredTextColorsAndUsesConfiguredStateColors()
        {
            var go=new GameObject("Styled skill",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try
            {
                var panel=SkillCardPanel.Attach(go.GetComponent<Button>());var skill=BattleSkills.All[0];
                var labels=go.GetComponentsInChildren<Text>(true);
                var content=labels.Where(t=>t.name=="Skill Title"||t.name=="Skill Role"||t.name=="Skill Effect"||t.name=="Skill Uses").ToArray();
                var state=labels.Single(t=>t.name=="Skill State");
                var authored=new Color(.27f,.36f,.46f);var available=new Color(.12f,.28f,.37f);var depleted=new Color(.54f,.22f,.15f);
                foreach(var label in content)label.color=authored;
                var serialized=new SerializedObject(panel);
                serialized.FindProperty("_availableStateColor").colorValue=available;
                serialized.FindProperty("_depletedStateColor").colorValue=depleted;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                panel.Show(skill,null,1,"Ready",false,true);
                Assert.That(content.All(label=>label.color==authored),Is.True);
                Assert.That(state.color,Is.EqualTo(available));
                panel.LayoutArchive(480,true,true);
                panel.Show(skill,null,0,"Ready",false,true);
                Assert.That(content.All(label=>label.color==authored),Is.True);
                Assert.That(state.color,Is.EqualTo(depleted));
                Assert.That(state.text,Does.Contain("Depleted"));
            }
            finally {Object.DestroyImmediate(go);}
        }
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
