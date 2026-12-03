using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Shows one equipped move's artwork, normal-hit preview and availability without resolving a turn.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleSkillCardView : MonoBehaviour
    {
        [SerializeField] private Image _rune;
        [SerializeField] private Sprite[] _elementFrames = Array.Empty<Sprite>();
        [SerializeField] private Image _elementAccent;
        [SerializeField] private Text _name;
        [SerializeField] private Text _cost;
        [SerializeField] private Text _metadata;
        [SerializeField] private Text _effect;
        [SerializeField] private Text _affinity;
        [SerializeField] private Text _availability;

        public void Refresh(BattleState battle,int slot,BattleSkillPresentationCatalog catalog,bool selecting)
        {
            bool exists=battle!=null&&slot>=0&&slot<battle.Skills.Count;
            var shared=SkillCardPanel.Attach(GetComponent<Button>());
            if(!exists)
            {
                shared.Show(null,null,0,"Unavailable",true,true,true);
                shared.LayoutBattle();
                if(_rune!=null)_rune.enabled=false;
                if(_elementAccent!=null)_elementAccent.enabled=false;
                return;
            }
            BattleSkill skill=battle.Skills[slot];int uses=battle.GetSkillUses(slot);
            string state=battle.IsOver?"Encounter complete":selecting?"Resolving turn…":"Ready";
            shared.Show(skill,SkillArtworkView.Resolve(skill),uses,state,false,true,true);
            shared.LayoutBattle();
            // Retain serialized legacy references for tooling, but use the same rune identity everywhere.
            if(_rune!=null){_rune.sprite=SkillArtworkView.Resolve(skill);_rune.enabled=false;}
            if(_name!=null)_name.text=skill.DisplayName;
            if(_cost!=null)_cost.text=uses+"/"+skill.MaxUses;
            if (_elementAccent != null && _elementAccent.gameObject.activeSelf)
            {
                var tint = MapElementGraphic.ElementColor(skill.Element);
                tint.a = uses > 0 ? .8f : .35f;
                _elementAccent.color = tint;
                _elementAccent.enabled = true;
            }
        }

        public static string EffectHint(BattleSkill skill, int normalHitDamage, int maximumHp)
        {
            if (skill == null) return "Unavailable";
            string turns = skill.DurationHits > 0 ? skill.DurationHits + (skill.Kind == SkillKind.Shield ? " absorbed hits" : " qualifying hits") :
                skill.DurationTurns + (skill.DurationTurns == 1 ? " turn" : " turns");
            if (skill.Kind == SkillKind.Shield)
            {
                int percent = skill.ShieldHpPercent;
                int shield = (int)Math.Max(1L, (long)Math.Max(1, maximumHp) * percent / 100L);
                string hint = "Shield " + shield + " HP (" + percent + "%) · " + turns;
                if (skill.Behavior == SkillBehavior.Cleanse) hint += "\nCleanse negative effects";
                return AppendEffect(hint, skill.Effects?.Describe());
            }
            if (!skill.DealsDamage) return skill.Description;
            string damage = Math.Max(0, normalHitDamage) + " damage · normal hit";
            if (skill.Kind == SkillKind.Debuff) return damage + "\n" + skill.Description;
            string trait = skill.Behavior == SkillBehavior.Piercing ? "Pierce: half defence" :
                skill.Behavior == SkillBehavior.Drain ? "Drain: 20% damage as HP" :
                skill.Behavior == SkillBehavior.Shatter ? "Shatter: breaks shields" : string.Empty;
            return AppendEffect(AppendEffect(damage, trait), skill.Effects?.Describe());
        }

        private static string AppendEffect(string hint, string effect) => string.IsNullOrEmpty(effect) ? hint : hint + "\n" + effect;

        public static string AvailabilityHint(BattleState battle, int slot, bool selecting = false)
        {
            if (battle == null || slot < 0 || slot >= battle.Skills.Count) return "Unavailable";
            if (battle.IsOver) return "Encounter complete";
            if (selecting) return "Resolving move…";
            return battle.GetSkillUses(slot) <= 0 ? "Depleted / Rest to refill free" : "Ready";
        }

    }
}
