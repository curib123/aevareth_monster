using System.Collections;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private static T CurrentVisibleUi<T>(string name) where T:Component
        {
            var control=Resources.FindObjectsOfTypeAll<T>().SingleOrDefault(c=>c.gameObject.scene==SceneManager.GetActiveScene()&&c.gameObject.activeInHierarchy&&c.name==name);
            Assert.That(control,Is.Not.Null,"Current visible surface must expose "+name);return control;
        }
        private static MonsterRestCard CurrentHomeCard(string id)=>Object.FindObjectsByType<MonsterRestCard>().Single(c=>c.Monster!=null&&c.Monster.Id==id);
        private static IEnumerator RevealCurrentHomeCard(string id)
        {
            EventSystem.current.SetSelectedGameObject(CurrentHomeCard(id).gameObject);yield return null;yield return null;Canvas.ForceUpdateCanvases();
        }
        private IEnumerator SelectCurrentHomeCardWithPointer(string id)
        {
            var card=CurrentHomeCard(id);var rect=(RectTransform)card.transform;Canvas.ForceUpdateCanvases();
            // The left sigil belongs to Select; the portrait is the separate Growth/Skills action.
            Vector2 position=RectTransformUtility.WorldToScreenPoint(card.GetComponentInParent<Canvas>().worldCamera,rect.TransformPoint(new Vector3(rect.rect.xMin+rect.rect.width*.12f,rect.rect.yMin+rect.rect.height*.75f,0)));
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=position},hits);
            Assert.That(hits.Count,Is.GreaterThan(0));Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),Is.SameAs(card.gameObject),"The inline selection click must target Select rather than the separate portrait detail action.");
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=position});yield return null;
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=position}.WithButton(MouseButton.Left));yield return null;
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=position});yield return null;
        }
        private static void AssertRetiredUiUnavailable(params string[] names)
        {
            foreach(string name in names)Assert.That(Resources.FindObjectsOfTypeAll<Selectable>().Any(c=>c.gameObject.scene==SceneManager.GetActiveScene()&&c.name==name&&c.gameObject.activeInHierarchy&&c.IsInteractable()),Is.False,name+" is retired from the supported navigation.");
        }
    }
}
