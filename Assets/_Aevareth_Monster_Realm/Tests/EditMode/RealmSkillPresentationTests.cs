using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmSkillPresentationTests
    {
        [Test] public void SavedSkillCardsBindRoleIconsInBothMonsterViewsAndBattle()
        {
            const string root="Assets/_Aevareth_Monster_Realm/";
            var scenes=new[]{"Scenes/Home/Home.unity","Scenes/World Map/World Map.unity","Scenes/Battle/Battle.unity"};
            foreach(string path in scenes)
            {
                var scene=EditorSceneManager.OpenPreviewScene(root+path);
                try
                {
                    var cards=scene.GetRootGameObjects().SelectMany(item=>item.GetComponentsInChildren<SkillCardPanel>(true)).ToArray();
                    if(path.Contains("Battle/"))Assert.That(cards.Length,Is.EqualTo(4),path);
                    else Assert.That(cards.Length,Is.GreaterThan(0),path);
                    foreach(var card in cards)AssertAuthoredRoleIcon(card,path);
                }
                finally{EditorSceneManager.ClosePreviewScene(scene);}
            }
            string prefabPath=root+"Prefabs/UI/Components/AevarethCelestialSkillCard.prefab";
            var prefab=PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var cards=prefab.GetComponentsInChildren<SkillCardPanel>(true);
                Assert.That(cards.Length,Is.EqualTo(1),prefabPath);
                AssertAuthoredRoleIcon(cards[0],prefabPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
        }

        private static void AssertAuthoredRoleIcon(SkillCardPanel card,string location)
        {
            var binding=new SerializedObject(card).FindProperty("_roleIcon");
            Assert.That(binding,Is.Not.Null,location+" / "+card.name);
            var icon=binding.objectReferenceValue as SkillRoleIcon;
            Assert.That(icon,Is.Not.Null,location+" / "+card.name);
            Assert.That(icon.transform.IsChildOf(card.transform),Is.True,location+" / "+card.name);
            Assert.That(icon.raycastTarget,Is.False,location+" / "+card.name);
        }

        [Test] public void SkillRoleIconTracksEveryRoleAndClearsForEmptyCards()
        {
            var go=new GameObject("Role skill",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try
            {
                var panel=SkillCardPanel.Attach(go.GetComponent<Button>());
                var icon=go.GetComponentInChildren<SkillRoleIcon>(true);
                Assert.That(icon,Is.Not.Null);
                foreach(SkillRole role in System.Enum.GetValues(typeof(SkillRole)))
                {
                    var skill=BattleSkills.All.First(s=>s.Role==role);
                    panel.Show(skill,null,1,"Ready",false,true);
                    Assert.That(icon.gameObject.activeSelf,Is.True,role.ToString());
                    Assert.That(icon.Role,Is.EqualTo(role));
                    Assert.That(go.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Role").text,Does.Not.Contain(role.ToString()));
                    panel.LayoutArchive(480,true,false);
                    Assert.That(icon.gameObject.activeSelf,Is.True,role.ToString());
                }
                panel.Show(null,null,0,"",true,true);
                Assert.That(icon.gameObject.activeSelf,Is.False);
            }
            finally{Object.DestroyImmediate(go);}
        }
        [Test] public void SkillRoleIconUsesTheAuthoredArtworkForEveryRole()
        {
            var go=new GameObject("Role icon",typeof(RectTransform),typeof(CanvasRenderer),typeof(SkillRoleIcon));
            try
            {
                var icon=go.GetComponent<SkillRoleIcon>();
                foreach(SkillRole role in System.Enum.GetValues(typeof(SkillRole)))
                {
                    var sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Skills/role_"+role.ToString().ToLowerInvariant()+".png");
                    Assert.That(sprite,Is.Not.Null,role.ToString());
                    icon.SetRole(role);
                    Assert.That(icon.mainTexture,Is.SameAs(sprite.texture),role.ToString());
                    icon.color=new Color(.1f,.2f,.3f,.5f);
                    using(var mesh=new VertexHelper())
                    {
                        typeof(SkillRoleIcon).GetMethod("OnPopulateMesh",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,
                            null,new[]{typeof(VertexHelper)},null)
                            .Invoke(icon,new object[]{mesh});
                        Assert.That(mesh.currentVertCount,Is.EqualTo(4),role.ToString());
                        var vertex=new UIVertex();mesh.PopulateUIVertex(ref vertex,0);
                        var uv=UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
                        Assert.That(vertex.uv0.x,Is.EqualTo(uv.x).Within(.0001f),role.ToString());
                        Assert.That(vertex.uv0.y,Is.EqualTo(uv.y).Within(.0001f),role.ToString());
                        Assert.That(vertex.color.r,Is.EqualTo(255),role.ToString());
                        Assert.That(vertex.color.g,Is.EqualTo(255),role.ToString());
                        Assert.That(vertex.color.b,Is.EqualTo(255),role.ToString());
                        Assert.That(vertex.color.a,Is.InRange(127,128),role.ToString());
                        mesh.PopulateUIVertex(ref vertex,2);
                        Assert.That(vertex.uv0.x,Is.EqualTo(uv.z).Within(.0001f),role.ToString());
                        Assert.That(vertex.uv0.y,Is.EqualTo(uv.w).Within(.0001f),role.ToString());
                    }
                }
            }
            finally{Object.DestroyImmediate(go);}
        }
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
        [Test] public void CompactBattleTextStaysInsideTheCardFrame()
        {
            var go=new GameObject("Compact skill",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try
            {
                var panel=SkillCardPanel.Attach(go.GetComponent<Button>());
                panel.Show(BattleSkills.All[0],null,1,"Ready",false,true);
                var labels=go.GetComponentsInChildren<Text>(true);
                var title=labels.Single(t=>t.name=="Skill Title").rectTransform;
                var state=labels.Single(t=>t.name=="Skill State").rectTransform;
                Assert.That(title.anchorMax.y,Is.LessThan(1f));
                Assert.That(state.anchorMin.y,Is.GreaterThan(0f));
            }
            finally {Object.DestroyImmediate(go);}
        }
        [Test] public void EquippedCardShowsElementSlotAndBothRoleSymbolsWithinItsFrame()
        {
            var go=new GameObject("Equipped skill",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try
            {
                var panel=SkillCardPanel.Attach(go.GetComponent<Button>());var skill=BattleSkills.All[0];
                var corner=new GameObject("Corner role",typeof(RectTransform),typeof(CanvasRenderer),typeof(SkillRoleIcon)).GetComponent<SkillRoleIcon>();
                corner.transform.SetParent(go.transform,false);
                var binding=new SerializedObject(panel);binding.FindProperty("_cornerRoleIcon").objectReferenceValue=corner;binding.ApplyModifiedPropertiesWithoutUndo();
                panel.SetCornerRoleVisible(true);panel.Show(skill,null,1,"Slot 1",false,true);
                float height=panel.LayoutArchive(480,true);
                var role=go.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Role");
                var icon=go.GetComponentsInChildren<SkillRoleIcon>(true).Single(item=>item!=corner);
                var state=go.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill State");
                var title=go.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Title");
                var artwork=(RectTransform)go.GetComponentInChildren<SkillArtworkView>(true).transform;
                Assert.That(role.gameObject.activeSelf,Is.True);
                Assert.That(role.text,Is.EqualTo(Elements.DisplayName(skill.Element)));
                Assert.That(state.gameObject.activeSelf,Is.True);
                Assert.That(state.text,Is.EqualTo("Slot 1"));
                Assert.That(icon.gameObject.activeSelf,Is.True);
                Assert.That(corner.gameObject.activeSelf,Is.True);
                Assert.That(corner.Role,Is.EqualTo(skill.Role));
                foreach(float width in new[]{320f,480f,720f})
                {
                    height=panel.LayoutArchive(width,true);
                    Assert.That(artwork.sizeDelta.x,Is.GreaterThan(width*.25f));
                    Assert.That(-artwork.anchoredPosition.y+artwork.sizeDelta.y*.5f,Is.EqualTo(height*.5f).Within(.01f));
                    Assert.That(artwork.anchoredPosition.x+artwork.sizeDelta.x,Is.LessThan(title.rectTransform.anchoredPosition.x));
                    Assert.That(title.rectTransform.anchoredPosition.x+title.rectTransform.sizeDelta.x,Is.LessThanOrEqualTo(width-59.99f));
                    Assert.That(title.rectTransform.anchoredPosition.y,Is.LessThanOrEqualTo(-30));
                    Assert.That(artwork.anchoredPosition.y,Is.LessThanOrEqualTo(-30));
                    Assert.That(-state.rectTransform.anchoredPosition.y+state.rectTransform.sizeDelta.y,Is.LessThanOrEqualTo(height-24));
                }
                height=panel.LayoutArchive(960,true,true);
                Assert.That(title.rectTransform.anchoredPosition.y,Is.LessThanOrEqualTo(-30));
                Assert.That(artwork.anchoredPosition.y,Is.LessThanOrEqualTo(-30));
                Assert.That(-state.rectTransform.anchoredPosition.y+state.rectTransform.sizeDelta.y,Is.LessThanOrEqualTo(height-24));
                panel.Show(skill,null,0,"Slot 1",false,true);
                Assert.That(state.gameObject.activeSelf,Is.True);
                Assert.That(state.text,Does.Contain("Depleted"));
                panel.SetCornerRoleVisible(false);panel.Show(skill,null,1,"Learned",false,true);
                Assert.That(corner.gameObject.activeSelf,Is.False);
            }
            finally {Object.DestroyImmediate(go);}
        }
        [Test] public void LibraryLockShowsOnlyForLockedSkillsAndReservesTextSpace()
        {
            var go=new GameObject("Library skill",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try
            {
                var panel=SkillCardPanel.Attach(go.GetComponent<Button>());var skill=BattleSkills.All[0];
                var lockIcon=new GameObject("Library lock",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
                lockIcon.transform.SetParent(go.transform,false);
                var binding=new SerializedObject(panel);binding.FindProperty("_libraryLockIcon").objectReferenceValue=lockIcon;binding.ApplyModifiedPropertiesWithoutUndo();
                panel.SetLibraryLockVisible(true);panel.Show(skill,null,-1,"Locked",true,true);panel.LayoutArchive(960,true,true);
                var title=go.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Title").rectTransform;
                Assert.That(lockIcon.gameObject.activeSelf,Is.True);
                Assert.That(title.anchoredPosition.x+title.sizeDelta.x,Is.LessThanOrEqualTo(900.01f));
                panel.Show(skill,null,-1,"Available to learn",false,true);
                Assert.That(lockIcon.gameObject.activeSelf,Is.False);
                panel.Show(null,null,0,null,true,true);
                Assert.That(lockIcon.gameObject.activeSelf,Is.False);
            }
            finally {Object.DestroyImmediate(go);}
        }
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
