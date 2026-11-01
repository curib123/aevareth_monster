using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        [SerializeField] private RectTransform _skillFilterRoot;
        [SerializeField] private InputField _skillFilterSearch;
        [SerializeField] private Button _skillFilterClear, _skillFilterElement, _skillFilterKnown, _skillFilterReset;
        [SerializeField] private Text _skillFilterElementLabel, _skillFilterKnownLabel, _skillFilterEmpty;
        [SerializeField, Min(100f)] private float _skillFilterHeight=176f;
        private int _skillFilterElementIndex=-1;
        private bool _skillFilterKnownOnly;

        private void BindSkillFilters()
        {
            Listen(_skillFilterClear,ClearSkillSearch);
            Listen(_skillFilterElement,CycleSkillElement);
            Listen(_skillFilterKnown,ToggleKnownSkills);
            Listen(_skillFilterReset,()=>ResetSkillFilters(true));
            if(_skillFilterSearch!=null)
            {
                _skillFilterSearch.onValueChanged.AddListener(SkillSearchChanged);
                _skillFilterSearch.onEndEdit.AddListener(SkillSearchEnded);
            }
        }

        private void UnbindSkillFilters()
        {
            if(_skillFilterSearch==null)return;
            _skillFilterSearch.onValueChanged.RemoveListener(SkillSearchChanged);
            _skillFilterSearch.onEndEdit.RemoveListener(SkillSearchEnded);
        }

        private void SkillSearchChanged(string _) => ApplySkillFilters(true);
        private void SkillSearchEnded(string _)
        {
            var input=EventSystem.current?.currentInputModule as InputSystemUIInputModule;
            if(input?.cancel?.action!=null&&input.cancel.action.WasPerformedThisFrame())
            { _cancelFrame=Time.frameCount; Select(_skillFilterSearch); }
        }
        private void CycleSkillElement()
        {
            _skillFilterElementIndex++;
            if(_skillFilterElementIndex>=Elements.All.Count)_skillFilterElementIndex=-1;
            ApplySkillFilters(true);
        }
        private void ToggleKnownSkills(){_skillFilterKnownOnly=!_skillFilterKnownOnly;ApplySkillFilters(true);}
        private void ClearSkillSearch()
        {
            if(_skillFilterSearch!=null)_skillFilterSearch.SetTextWithoutNotify(string.Empty);
            ApplySkillFilters(true);FocusSkillSearch();
        }
        private void ResetSkillFilters(bool focus)
        {
            _skillFilterElementIndex=-1;_skillFilterKnownOnly=false;
            if(_skillFilterSearch!=null)_skillFilterSearch.SetTextWithoutNotify(string.Empty);
            ApplySkillFilters(focus);
            if(focus)FocusSkillSearch();
        }
        private void FocusSkillSearch()
        {
            if(_skillFilterSearch==null||!_skillFilterSearch.isActiveAndEnabled)return;
            Select(_skillFilterSearch);_skillFilterSearch.ActivateInputField();
        }
        private void PlaceSkillFilters(float width,ref float top)
        {
            if(_skillFilterRoot==null||!_skillFilterRoot.gameObject.activeSelf)return;
            PlaceTop(_skillFilterRoot,width*.5f,top,width,_skillFilterHeight);top+=_skillFilterHeight+12f;
        }
        private void ApplySkillFilters(bool relayout)
        {
            if(_skillFilterElementLabel!=null)_skillFilterElementLabel.text=_skillFilterElementIndex<0?"ELEMENT: ALL  ›":
                "ELEMENT: "+Elements.DisplayName(Elements.All[_skillFilterElementIndex]).ToUpperInvariant()+"  ›";
            if(_skillFilterKnownLabel!=null)_skillFilterKnownLabel.text=_skillFilterKnownOnly?"SHOW: LEARNED  ›":"SHOW: ALL MOVES  ›";
            if(_entry==null||!_entry.Discovered||_monsterTab!=1)return;
            var known=new HashSet<string>(StringComparer.Ordinal);
            foreach(var skill in _entry.KnownSkills)if(skill!=null)known.Add(skill.Id);
            string query=_skillFilterSearch!=null?_skillFilterSearch.text.Trim():string.Empty;
            int count=0;
            foreach(var panel in _skillPanels)
            {
                if(panel==null)continue;
                var skill=panel.Skill;
                bool visible=skill!=null&&(_skillFilterElementIndex<0||skill.Element==Elements.All[_skillFilterElementIndex])&&
                    (!_skillFilterKnownOnly||known.Contains(skill.Id))&&
                    (query.Length==0||skill.DisplayName.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0);
                panel.gameObject.SetActive(visible);if(visible)count++;
            }
            if(_skillLibraryLabel!=null)_skillLibraryLabel.text="Skill library · "+count+" / "+SkillLearning.Progression(_entry.Monster).Count;
            if(_skillFilterClear!=null)_skillFilterClear.interactable=_skillFilterSearch!=null&&_skillFilterSearch.text.Length>0;
            if(_skillFilterEmpty!=null)_skillFilterEmpty.gameObject.SetActive(count==0);
            if(!relayout)return;
            float offset=_detailScroll!=null&&_detailScroll.content!=null?_detailScroll.content.anchoredPosition.y:0f;
            if(_frame!=null)LayoutDetails(_frame.rect.size);
            if(_detailScroll!=null&&_detailScroll.content!=null&&_detailScroll.viewport!=null)
            {
                _detailScroll.StopMovement();
                var position=_detailScroll.content.anchoredPosition;
                position.y=Mathf.Clamp(offset,0f,Mathf.Max(0f,_detailScroll.content.rect.height-_detailScroll.viewport.rect.height));
                _detailScroll.content.anchoredPosition=position;
            }
            ConfigureNavigation();
            var focused=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            if(focused!=null&&!focused.activeInHierarchy)FocusSkillSearch();
            else if(focused!=null&&_skillFilterRoot!=null&&focused.transform.IsChildOf(_skillFilterRoot))CommerceUi.Reveal(_detailScroll,focused);
        }
    }
}
