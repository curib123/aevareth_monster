using UnityEngine;
using UnityEngine.EventSystems;
namespace Aevareth.UI
{
    /// <summary>Selection is committed to the unsaved draft during native focus dispatch, before same-frame Submit.</summary>
    public sealed class StarterCarouselCard:MonoBehaviour,ISelectHandler
    {
        [SerializeField] private ChoiceSelectionScreen _owner;
        [SerializeField] private int _index;
        public void OnSelect(BaseEventData data){if(_owner!=null&&!_owner.IsLoading)_owner.SelectChoice(_index);}
    }
}
