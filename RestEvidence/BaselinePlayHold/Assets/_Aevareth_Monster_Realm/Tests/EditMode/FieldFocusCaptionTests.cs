using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class FieldFocusCaptionTests
    {
        [Test] public void KeyboardFocusRevealsACaptionAndPointerExitCannotHideTheFocusedStop()
        {
            var root=new GameObject("Field",typeof(RectTransform));
            try
            {
                var field=root.AddComponent<AdventureFieldView>();
                var stop=new GameObject("Stop",typeof(RectTransform)); stop.transform.SetParent(root.transform);
                var caption=new GameObject("Caption",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text)); caption.transform.SetParent(stop.transform);
                var node=stop.AddComponent<FieldNodeView>(); node.Configure(field,"hidden-stop");
                Set(field,"_displayedNodes",new[]{new MapNodeDefinition {Id="hidden-stop"}});
                Set(field,"_stopRoots",new[]{(RectTransform)stop.transform});
                Set(field,"_stopLabels",new[]{caption.GetComponent<Text>()});
                caption.SetActive(false);
                ExecuteEvents.Execute(stop,new BaseEventData(null),ExecuteEvents.selectHandler);
                Assert.That(caption.activeSelf,Is.True,"Focused stops must expose their location caption.");
                node.OnPointerExit(new PointerEventData(null));
                Assert.That(caption.activeSelf,Is.True,"Pointer exit must preserve keyboard focus.");
                ExecuteEvents.Execute(stop,new BaseEventData(null),ExecuteEvents.deselectHandler);
                Assert.That(caption.activeSelf,Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }
        private static void Set(object target,string name,object value) => target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
    }
}
