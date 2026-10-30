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
        [Test] public void KeyboardFocusUpdatesTheReadoutWithoutRestoringFloatingCaptions()
        {
            var root=new GameObject("Field",typeof(RectTransform));
            var map=ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var field=root.AddComponent<AdventureFieldView>();
                var stop=new GameObject("Stop",typeof(RectTransform)); stop.transform.SetParent(root.transform);
                var caption=new GameObject("Caption",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text)); caption.transform.SetParent(stop.transform);
                var readout=new GameObject("Location readout",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text)); readout.transform.SetParent(root.transform);
                var current=new MapNodeDefinition {Id="current-stop",Title="Current clearing"};
                var inspected=new MapNodeDefinition {Id="hidden-stop",Title="Inspected grove"};
                map.Nodes=new[]{current,inspected};
                var node=stop.AddComponent<FieldNodeView>(); node.Configure(field,"hidden-stop");
                Set(field,"_map",map);Set(field,"_current",current);Set(field,"_locationTitle",readout.GetComponent<Text>());
                Set(field,"_displayedNodes",new[]{inspected});
                Set(field,"_stopRoots",new[]{(RectTransform)stop.transform});
                Set(field,"_stopLabels",new[]{caption.GetComponent<Text>()});
                caption.SetActive(false);
                ExecuteEvents.Execute(stop,new BaseEventData(null),ExecuteEvents.selectHandler);
                Assert.That(readout.GetComponent<Text>().text,Is.EqualTo("View: "+inspected.Title));
                Assert.That(caption.activeSelf,Is.False,"The road presentation keeps floating captions hidden.");
                node.OnPointerEnter(new PointerEventData(null));
                node.OnPointerExit(new PointerEventData(null));
                Assert.That(readout.GetComponent<Text>().text,Is.EqualTo("View: "+inspected.Title),"Pointer exit must preserve the keyboard-focused readout.");
                Assert.That(caption.activeSelf,Is.False);
                ExecuteEvents.Execute(stop,new BaseEventData(null),ExecuteEvents.deselectHandler);
                Assert.That(readout.GetComponent<Text>().text,Is.EqualTo(current.Title));
                Assert.That(caption.activeSelf,Is.False);
            }
            finally { Object.DestroyImmediate(root);Object.DestroyImmediate(map); }
        }
        private static void Set(object target,string name,object value) => target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
    }
}
