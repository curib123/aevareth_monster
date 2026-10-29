using System;
using System.Collections;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.UI
{
    public sealed partial class BattleScreen
    {
        [SerializeField] private Button _itemButton;
        private bool _itemMenuOpen;
        [SerializeField] private Image _itemPulse;
        [SerializeField,Min(.01f)] private float _itemEffectSeconds=.55f;
        [SerializeField,Min(1f)] private float _itemEffectSize=170f;
        [SerializeField,Min(0f)] private float _itemEffectScale=.15f;
        public bool CanOpenItems => CanAct() && _world != null && _encounter != null;
        public float PrismCaptureChance(ItemDefinition item) => _world!=null?(float)_world.PrismCaptureChance(_battle,item):0f;
        public string ItemUseError(ItemDefinition item) => _world == null ? "This battle is unavailable." : _world.BattleItemUseError(_battle,item);
        public void SetItemMenuOpen(bool open)
        {
            _itemMenuOpen=open;
            SetControls(isActiveAndEnabled&&!_busy&&!_loading&&_battle!=null&&!_battle.IsOver);
        }
        public bool TryUseItem(ItemDefinition item)
        {
            if(!CanOpenItems||!string.IsNullOrEmpty(ItemUseError(item)))return false;
            _busy=true;
            if(!_world.TryUseBattleItem(_battle,item,Guid.NewGuid().ToString("N")))
            {RejectItemOrAction();return false;}
            if(_message!=null)_message.gameObject.SetActive(true);
            StartCoroutine(PresentResolvedAction(BattleAction.Item,-1,item));return true;
        }
        private void RejectItemOrAction()
        {
            _busy=false;Refresh();SetText(_message,_world!=null?_world.LastError:"This action is unavailable.");
            if(_message!=null)_message.gameObject.SetActive(true);FocusActions();
        }
        private IEnumerator AnimateItem(ItemDefinition item)
        {
            if(item==null)yield break;
            Image target=item.Effect==ItemEffect.Weaken?_enemyArt:_playerArt;
            if(target==null)yield break;
            if(_itemPulse==null){Debug.LogError("Battle item presentation needs its authored effect image.",this);yield break;}
            _itemPulse.sprite=item.Icon;_itemPulse.rectTransform.sizeDelta=Vector2.one*_itemEffectSize;
            _itemPulse.rectTransform.anchoredPosition=VisualCenter(target,target==_enemyArt?_enemyOrigin:_playerOrigin);
            _itemPulse.gameObject.SetActive(true);float elapsed=0;
            try
            {
                while(elapsed<_itemEffectSeconds)
                {
                    float t=Mathf.Clamp01(elapsed/Mathf.Max(.01f,_itemEffectSeconds));_itemPulse.color=new Color(1,1,1,Mathf.Sin(t*Mathf.PI));
                    _itemPulse.rectTransform.localScale=Vector3.one*(ReducedMotion?1f:1f+_itemEffectScale*Mathf.Sin(t*Mathf.PI));
                    elapsed+=Time.unscaledDeltaTime;yield return null;
                }
            }
            finally{if(_itemPulse!=null)_itemPulse.gameObject.SetActive(false);}
        }
    }
}
