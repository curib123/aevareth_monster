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
        private static readonly Color Ivory = new Color(0.97f, 0.95f, 0.89f);
        private static readonly Color Quiet = new Color(0.78f, 0.81f, 0.80f);
        private static readonly Color Gold = new Color(0.91f, 0.79f, 0.53f);
        private static readonly Color Advantage = new Color(0.64f, 0.91f, 0.72f);
        private static readonly Color Resisted = new Color(0.96f, 0.73f, 0.58f);

        [SerializeField] private Image _rune;
        [SerializeField] private Sprite[] _elementFrames = Array.Empty<Sprite>();
        [SerializeField] private Image _elementAccent;
        [SerializeField] private Text _name;
        [SerializeField] private Text _cost;
        [SerializeField] private Text _metadata;
        [SerializeField] private Text _effect;
        [SerializeField] private Text _affinity;
        [SerializeField] private Text _availability;

        public void Refresh(BattleState battle, int slot, BattleSkillPresentationCatalog catalog, bool selecting)
        {
            bool exists = battle != null && slot >= 0 && slot < battle.Skills.Count;
            if (!exists)
            {
                Set(_name, "Empty slot", Ivory);
                Set(_cost, string.Empty, Gold);
                Set(_metadata, "EQUIP FROM COMPANIONS", Quiet);
                Set(_effect, "Train and equip a known move.", Quiet);
                Set(_affinity, string.Empty, Quiet);
                Set(_availability, "Unavailable", Quiet);
                if (_rune != null) _rune.enabled = false;
                return;
            }
            BattleSkill skill = battle.Skills[slot];
            var face=GetComponent<Image>();
            Sprite themedFrame = AevarethUiRuntime.Theme != null
                ? AevarethUiRuntime.Theme.FindSprite(AevarethUiSkin.ElementFrameId(skill.Element.ToString())) : null;
            if (face != null && themedFrame != null)
            { face.color = Color.white; face.sprite = themedFrame; face.type = Image.Type.Sliced; face.pixelsPerUnitMultiplier = 1f; }
            else if(face!=null && (int)skill.Element<_elementFrames.Length)
            { face.color=Color.white; face.sprite=_elementFrames[(int)skill.Element]; face.type=Image.Type.Sliced; face.pixelsPerUnitMultiplier=3f; }
            bool available = battle.CanUseSkill(slot) && !selecting;
            Color element = BattleSkillGraphic.ElementColor(skill.Element);
            if (_elementAccent != null) _elementAccent.color = new Color(element.r, element.g, element.b, available ? 0.85f : 0.45f);
            if (_rune != null)
            {
                BattleSkillPresentation presentation = catalog != null ? catalog.Find(skill.Id) : null;
                _rune.sprite = presentation != null ? presentation.Artwork : null;
                _rune.enabled = _rune.sprite != null;
                _rune.color = Color.white;
            }
            Set(_name, skill.DisplayName, Ivory);
            Set(_cost, battle.GetSkillUses(slot) + "/" + skill.MaxUses, Gold);
            Set(_metadata, Elements.DisplayName(skill.Element).ToUpperInvariant() + " · " + skill.Role.ToString().ToUpperInvariant(), Quiet);
            Set(_effect, EffectHint(skill, battle.PreviewSkillDamage(slot), battle.PlayerMaxHp), Ivory);
            string affinity = AffinityHint(skill, battle.EnemyElement);
            int effectiveness = Elements.EffectivenessPercent(skill.Element, battle.EnemyElement);
            bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            Set(_affinity, affinity, self ? Gold : effectiveness > 100 ? Advantage : effectiveness < 100 ? Resisted : Quiet);
            // Availability stays opaque. Button tint changes the frame only, so disabled reasons remain readable.
            Set(_availability, AvailabilityHint(battle, slot, selecting), available ? Quiet : Ivory);
        }

        public static string EffectHint(BattleSkill skill, int normalHitDamage, int maximumHp)
        {
            if (skill == null) return "Unavailable";
            string turns = skill.DurationTurns + (skill.DurationTurns == 1 ? " turn" : " turns");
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
            string status = skill.Status == StatusKind.Poison ? "Poison: 5% HP/turn" :
                skill.Status == StatusKind.Sunder ? "Sunder: −25% defence" : "Weaken: −25% offence";
            return damage + "\n" + status + " · " + turns;
        }

        public static string AffinityHint(BattleSkill skill, MapElement defender)
        {
            if (skill == null) return string.Empty;
            if (skill.Kind == SkillKind.Buff) return "SELF SUPPORT";
            if (skill.Kind == SkillKind.Shield) return "SELF SHIELD";
            int effectiveness = Elements.EffectivenessPercent(skill.Element, defender);
            return effectiveness > 100 ? "ADVANTAGE +25%" : effectiveness < 100 ? "RESISTED −25%" : "NEUTRAL";
        }

        public static string AvailabilityHint(BattleState battle, int slot, bool selecting = false)
        {
            if (battle == null || slot < 0 || slot >= battle.Skills.Count) return "Unavailable";
            if (battle.IsOver) return "Encounter complete";
            if (selecting) return "Resolving move…";
            int cooldown = battle.GetSkillCooldown(slot);
            if(battle.GetSkillUses(slot)<=0) return "Empty / refill free at farm";
            string reason = cooldown > 0 ? "Cooldown " + cooldown + (cooldown == 1 ? " turn" : " turns") : string.Empty;
            return reason.Length == 0 ? "Ready" : reason;
        }

        private static void Set(Text target, string text, Color color)
        {
            if (target == null) return;
            target.text = text;
            target.color = color;
        }
    }
}
