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
        [SerializeField] private Image _effectivenessIcon;
        [SerializeField] private Sprite _advantageIcon;
        [SerializeField] private Sprite _neutralIcon;
        [SerializeField] private Sprite _disadvantageIcon;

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
                ClearEffectivenessIndicator();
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
            UpdateEffectiveness(skill,battle.EnemyElement);
        }

        /// <summary>
        /// The selected damaging move's element, not the attacker's native element,
        /// determines matchup. Nondamaging moves display no matchup badge.
        /// </summary>
        public static bool ShouldShowEffectiveness(BattleSkill skill) => skill != null && skill.DealsDamage;

        public static int EffectivenessFor(BattleSkill skill, MapElement defender)
        {
            return ShouldShowEffectiveness(skill) ? Elements.EffectivenessPercent(skill.Element, defender) : 100;
        }

        public void UpdateEffectiveness(BattleSkill skill, MapElement defender)
        {
            if (!ShouldShowEffectiveness(skill)) { ClearEffectivenessIndicator(); return; }
            SetEffectivenessIndicator(EffectivenessFor(skill, defender));
        }

        public void UpdateEffectiveness(MapElement attacker,MapElement defender)
        {
            SetEffectivenessIndicator(Elements.EffectivenessPercent(attacker,defender));
        }

        private void ClearEffectivenessIndicator()
        {
            if (_effectivenessIcon == null) return;
            _effectivenessIcon.sprite = null;
            _effectivenessIcon.enabled = false;
        }

        private void SetEffectivenessIndicator(int percent)
        {
            if(_effectivenessIcon==null)return;
            _effectivenessIcon.sprite=percent>100?_advantageIcon:percent<100?_disadvantageIcon:_neutralIcon;
            _effectivenessIcon.enabled=_effectivenessIcon.sprite!=null;
        }

        public static string EffectHint(BattleSkill skill, int normalHitDamage, int maximumHp)
        {
            if (skill == null) return "Unavailable";
            string turns = skill.DurationHits > 0 ? skill.DurationHits + (skill.Kind == SkillKind.Shield ? " absorbed hits" : " qualifying hits") :
                skill.DurationTurns + (skill.DurationTurns == 1 ? " turn" : " turns");
            if (skill.Kind == SkillKind.Shield)
            {
                bool cleansing = skill.Behavior == SkillBehavior.Cleanse;
                int percent = cleansing ? 20 : 30;
                int shield = (int)Math.Max(1L, (long)Math.Max(1, maximumHp) * percent / 100L);
                return "Shield " + shield + " HP (" + percent + "%) · " + turns +
                    (cleansing ? "\nCleanse negative effects" : string.Empty);
            }
            if (skill.Kind == SkillKind.Buff)
            {
                string buff = skill.Status == StatusKind.Empower ? "+30% offence" :
                    skill.Status == StatusKind.Guard ? "+50% defence" :
                    skill.Status == StatusKind.Focus ? "+15 points critical chance" : skill.Status.ToString();
                return (skill.Status != StatusKind.None ? skill.Status + ": " : string.Empty) + buff + " · " + turns;
            }
            string damage = Math.Max(0, normalHitDamage) + " damage · normal hit";
            if (skill.Kind != SkillKind.Debuff)
            {
                string trait = skill.Behavior == SkillBehavior.Piercing ? "Pierce: half defence" :
                    skill.Behavior == SkillBehavior.Drain ? "Drain: 20% damage as HP" :
                    skill.Behavior == SkillBehavior.Shatter ? "Shatter: breaks shields" : string.Empty;
                return trait.Length == 0 ? damage : damage + "\n" + trait;
            }
            string status = skill.Status == StatusKind.Poison ? "Poison: 5% HP/later incoming hit" :
                skill.Status == StatusKind.Sunder ? "Sunder: −25% defence" : "Weaken: −25% offence";
            return damage + "\n" + status + " · " + turns;
        }

        public static string AffinityHint(BattleSkill skill, MapElement defender)
        {
            if (skill == null) return string.Empty;
            if (skill.Kind == SkillKind.Buff) return "SELF SUPPORT";
            if (skill.Kind == SkillKind.Shield) return "SELF SHIELD";
            if (!ShouldShowEffectiveness(skill)) return "STATUS ONLY";
            int effectiveness = EffectivenessFor(skill, defender);
            return effectiveness > 100 ? "ADVANTAGE +" + (effectiveness-100) + "%" :
                effectiveness < 100 ? "RESISTED −" + (100-effectiveness) + "%" : "NEUTRAL";
        }

        public static string AvailabilityHint(BattleState battle, int slot, bool selecting = false)
        {
            if (battle == null || slot < 0 || slot >= battle.Skills.Count) return "Unavailable";
            if (battle.IsOver) return "Encounter complete";
            if (selecting) return "Resolving move…";
            return battle.GetSkillUses(slot) <= 0 ? "Depleted / Rest to refill free" : "Ready";
        }

    }
}
