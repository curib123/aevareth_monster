using System;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    public sealed class FirstWorldTutorialView : MonoBehaviour,ICancelHandler
    {
        [SerializeField] private Text _body,_step,_error,_continueLabel;
        [SerializeField] private Image _guide;
        [SerializeField] private Button _continue;
        private Action<int> _advance;
        private int _page,_lastSubmitFrame=-1;
        public int Page=>_page;
        public void Present(int page,string player,string starter,Sprite guide,Action<int> advance)
        {
            _page=page;_advance=advance;gameObject.SetActive(true);_error.text=string.Empty;
            _guide.sprite=guide;_guide.enabled=guide!=null;_step.text=(page+1)+" / "+JourneyProfile.TutorialPageCount;
            string[] pages={player+", welcome to Verdant Reach. Your bond with "+starter+" is the first light of a new journey.",
                "Press Continue to walk to the next story stop. Talk opens a conversation and Open claims a hidden chest. Your progress saves after each completed interaction.",
                "Open the quest panel to read your Journal. Choose Side quests, then Visit for camps, habitats and optional discoveries. Continue walks the connected route to your chosen place.",
                "Your companions recover automatically at Home. The Journal keeps saved clues, and the Codex records discoveries. Your next encounter will explain battle controls when you need them."};
            _body.text=pages[Mathf.Clamp(page,0,pages.Length-1)];_continueLabel.text=page==JourneyProfile.TutorialPageCount-1?"Begin adventure":"Continue";
            _continue.interactable=true;if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(_continue.gameObject);
        }
        public void ShowSaveError(string message){_error.text=message;_continue.interactable=true;}
        private void OnEnable(){_continue?.onClick.AddListener(Advance);}
        private void OnDisable(){_continue?.onClick.RemoveListener(Advance);}
        private void Advance(){if(_lastSubmitFrame==Time.frameCount)return;_lastSubmitFrame=Time.frameCount;_advance?.Invoke(_page);}
        public void OnCancel(BaseEventData data){data.Use();}
    }
}
