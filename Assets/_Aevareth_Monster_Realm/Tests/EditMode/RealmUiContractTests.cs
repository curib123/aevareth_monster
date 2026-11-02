using System;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmUiContractTests
    {
        [TestCase("Aevareth.UI.SkillArtworkView")]
        [TestCase("Aevareth.UI.PrismIconGraphic")]
        [TestCase("Aevareth.UI.AdventureActivityView")]
        [TestCase("Aevareth.UI.AdventureJournalView")]
        public void RequiredReusableNativePresentersExist(string name)
        { Assert.That(typeof(BattleScreen).Assembly.GetType(name), Is.Not.Null, name); }

        [Test] public void CaptureMenuHasAnExplicitPrismSelectionRoute()
        { Assert.That(typeof(BattleItemView).GetMethod("OpenPrisms", Type.EmptyTypes), Is.Not.Null); }

        [Test] public void InlineBattleCardsFormTwoRowsAndTwoColumns()
        {
            var root=new GameObject("Controls",typeof(RectTransform));
            try
            {
                var rect=root.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(1080,1920);
                var panel=new GameObject("Battle Skill Panel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);
                for(int i=0;i<4;i++)new GameObject("BattleMoveButton"+i,typeof(RectTransform)).transform.SetParent(panel.transform,false);
                var layout=root.AddComponent<BattleStageLayout>();
                typeof(BattleStageLayout).GetMethod("LayoutControls",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(layout,new object[]{rect,new Vector2(1080,1920)});
                var cards=Enumerable.Range(0,4).Select(i=>(RectTransform)panel.transform.Find("BattleMoveButton"+i)).ToArray();
                Assert.That(cards[0].anchoredPosition.y,Is.GreaterThan(cards[2].anchoredPosition.y));
                Assert.That(cards[0].anchoredPosition.y,Is.EqualTo(cards[1].anchoredPosition.y));
                Assert.That(cards[0].anchoredPosition.x,Is.EqualTo(cards[2].anchoredPosition.x));
                Assert.That(cards[1].anchoredPosition.x,Is.GreaterThan(cards[0].anchoredPosition.x));
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public void NativePrismGraphicCreatesItsRequiredCanvasRenderer()
        {var go=new UnityEngine.GameObject("prism renderer contract",typeof(UnityEngine.RectTransform));try{go.AddComponent<PrismIconGraphic>();Assert.That(go.GetComponent<UnityEngine.CanvasRenderer>(),Is.Not.Null);}finally{UnityEngine.Object.DestroyImmediate(go);}}
    }
}
