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
        private int _itemTargetIndex;
        [SerializeField] private Image _itemPulse;
        [SerializeField] private MonsterEnergyVfx _playerItemEnergy, _enemyItemEnergy;
        [SerializeField,Min(.01f)] private float _itemEffectSeconds=.55f;
        [SerializeField,Min(1f)] private float _itemEffectSize=170f;
        [SerializeField,Min(0f)] private float _itemEffectScale=.15f;
        public bool CanOpenItems => CanAct() && _world != null && _encounter != null;
        public float PrismCaptureChance(ItemDefinition item) => _world!=null?(float)_world.PrismCaptureChance(_battle,item):0f;
        public string ItemUseError(ItemDefinition item)
        {
            if (_world == null || _battle == null) return "This battle is unavailable.";
            if (item != null && item.TargetsCompanion)
            {
                string error = "No eligible companion can use this item.";
                for (int i = 0; i < _battle.PlayerPartyCount; i++)
                {
                    string candidate = _world.BattleItemUseError(_battle, item, i);
                    if (string.IsNullOrEmpty(candidate)) return string.Empty;
                    // With a whole party the guidance names the party, not the one companion that was checked last.
                    error = candidate == BattleState.NotFaintedError ? "No companion has fainted." :
                        candidate == BattleState.SkillsFullError ? "No companion needs its skills restored." :
                        candidate == BattleState.NoHarmfulEffectError ? "No companion has a harmful effect to remove." : candidate;
                }
                return error;
            }
            return _world.BattleItemUseError(_battle,item);
        }
        public void SetItemMenuOpen(bool open)
        {
            _itemMenuOpen=open;
            SetControls(isActiveAndEnabled&&!_busy&&!_loading&&_battle!=null&&!_battle.IsOver);
        }
        public bool TryUseItem(ItemDefinition item) => TryUseItem(item, _battle != null ? _battle.ActivePlayerIndex : 0);
        public bool TryUseItem(ItemDefinition item, int targetIndex)
        {
            if(!CanOpenItems || !string.IsNullOrEmpty(_world.BattleItemUseError(_battle,item,targetIndex)))return false;
            _busy=true;
            if(!_world.TryUseBattleItem(_battle,item,targetIndex,Guid.NewGuid().ToString("N"),_battle.TurnNumber,true))
            {RejectItemOrAction();return false;}
            _itemTargetIndex = targetIndex;
            _statusPresentation?.RememberItemSource(_battle, item, targetIndex);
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
            // A reserve is not shown in the arena; avoid implying that the active monster received its item.
            if (item.TargetsCompanion &&
                _battle != null && _itemTargetIndex != _battle.ActivePlayerIndex)
            { _statusPresentation?.PresentItemActivation(_battle, item, _itemTargetIndex); yield break; }
            Image target=item.Effect==ItemEffect.Weaken?_enemyArt:_playerArt;
            if(target==null)yield break;
            if(_itemPulse==null){Debug.LogError("Battle item presentation needs its authored effect image.",this);yield break;}
            _itemPulse.sprite=item.Icon;_itemPulse.rectTransform.sizeDelta=Vector2.one*_itemEffectSize;
            _itemPulse.rectTransform.anchoredPosition=VisualCenter(target,target==_enemyArt?_enemyOrigin:_playerOrigin);
            _itemPulse.gameObject.SetActive(true);float elapsed=0;
            var energy = target == _enemyArt ? _enemyItemEnergy : _playerItemEnergy;
            energy?.Bind(target, item.Id, false);
            float duration = energy != null && energy.Duration > 0 ? energy.Duration : _itemEffectSeconds;
            _statusPresentation?.BeginItemReplacementFade(item, _itemTargetIndex, energy != null ? energy.Buildup : duration * .4f, ReducedMotion);
            bool activated = false;
            try
            {
                while(elapsed<duration)
                {
                    float t=Mathf.Clamp01(elapsed/Mathf.Max(.01f,_itemEffectSeconds));_itemPulse.color=new Color(1,1,1,Mathf.Sin(t*Mathf.PI)*(AevarethUiPreferences.ReducedFlash?.45f:1f));
                    _itemPulse.rectTransform.localScale=Vector3.one*(ReducedMotion?1f:1f+_itemEffectScale*Mathf.Sin(t*Mathf.PI));
                    energy?.SampleAge(elapsed, ReducedMotion, AevarethUiPreferences.ReducedFlash);
                    if (!activated && elapsed >= (energy != null ? energy.Buildup : duration * .4f))
                    {
                        _statusPresentation?.PresentItemActivation(_battle, item, _itemTargetIndex);
                        RefreshStatusHud(playerPhase: true); activated = true;
                    }
                    elapsed+=Time.unscaledDeltaTime;yield return null;
                }
            }
            finally{energy?.Stop();if(_itemPulse!=null)_itemPulse.gameObject.SetActive(false);}
        }
    }
}
