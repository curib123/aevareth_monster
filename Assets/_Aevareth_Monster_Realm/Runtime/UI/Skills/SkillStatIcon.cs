using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>The same stat and direction art is used on skills and active hit counters.</summary>
    public sealed class SkillStatIcon : MonoBehaviour
    {
        [SerializeField] private Image _stat, _arrow;
        [SerializeField] private Text _value;
        [SerializeField] private Sprite[] _stats;
        [SerializeField] private Color _increase = new Color(.48f, .96f, .50f);
        [SerializeField] private Color _decrease = new Color(1f, .43f, .46f);

        internal readonly struct Effect
        {
            // Icon order matches the authored HP, Offence, Defence and Critical art.
            internal readonly int Stat, Delta;
            internal readonly string Unit;
            internal readonly bool Beneficial;

            internal Effect(int stat, int delta, string unit = "%", bool beneficial = false)
            {
                Stat = stat; Delta = delta; Unit = unit; Beneficial = beneficial || delta > 0;
            }

            internal string Magnitude => Delta == 0 ? string.Empty : Delta.ToString("+0;-0") + Unit;
        }

        internal static Effect For(BattleSkill skill, StatusKind status, ElementalCondition condition = ElementalCondition.None)
        {
            if (condition != ElementalCondition.None)
            {
                switch (condition)
                {
                    case ElementalCondition.Burn: return new Effect(0, -5);
                    case ElementalCondition.Shock: return new Effect(3, -15, " pp");
                    case ElementalCondition.Rooted: return new Effect(2, -30);
                    case ElementalCondition.Curse: return new Effect(0, -50);
                    case ElementalCondition.Mark: return new Effect(3, 0);
                    default: return new Effect(2, 0);
                }
            }
            if (skill != null && skill.HasSupportModifiers && skill.Status == status)
            {
                if (skill.SupportDefencePercent != 0) return new Effect(2, skill.SupportDefencePercent);
                if (skill.SupportOffencePercent != 0) return new Effect(1, skill.SupportOffencePercent);
                return new Effect(3, skill.SupportCriticalPoints, " pp");
            }
            switch (status)
            {
                case StatusKind.Empower: return new Effect(1, 30);
                case StatusKind.Guard: return new Effect(2, 50);
                case StatusKind.Focus: return new Effect(3, 15, " pp");
                case StatusKind.Weaken: return new Effect(1, -25);
                case StatusKind.Sunder: return new Effect(2, -25);
                case StatusKind.Poison: return new Effect(0, -5);
                default: return default;
            }
        }

        internal Sprite StatSprite(Effect effect) => _stats[effect.Stat];

        internal void Bind(Effect effect, string value)
        {
            _stat.sprite = StatSprite(effect);
            _arrow.color = effect.Beneficial ? _increase : _decrease;
            // The existing state arrow points right.
            _arrow.rectTransform.localEulerAngles = new Vector3(0, 0, effect.Beneficial ? 90 : -90);
            if (_value.text != value) _value.text = value;
        }

        public const string ResourcePath = "Aevareth/UI/SkillStatEffect";
        private static SkillStatIcon _template;

        internal static SkillStatIcon BindSkill(SkillStatIcon view, Transform parent, BattleSkill skill, bool conditionOnly = false)
        {
            bool hasEffect = skill?.HasAttackStatus == true &&
                (!conditionOnly || skill.Status != StatusKind.None && skill.Effects?.Applies > ElementalCondition.None);
            if (view == null && hasEffect)
            {
                _template ??= Resources.Load<SkillStatIcon>(ResourcePath);
                if (_template != null) view = Instantiate(_template, parent, false);
            }
            if (view != null) view.ShowSkill(skill, conditionOnly);
            return view;
        }

        internal bool ShowSkill(BattleSkill skill, bool conditionOnly = false)
        {
            bool hasStatus = skill?.HasAttackStatus == true &&
                (conditionOnly ? skill.Status != StatusKind.None && skill.Effects?.Applies > ElementalCondition.None : true);
            if (hasStatus)
            {
                bool condition = conditionOnly || skill.Status == StatusKind.None;
                var effect = For(skill, skill.Status, condition ? skill.Effects.Applies : ElementalCondition.None);
                int remaining = condition ? skill.Effects.ConditionHits : skill.DurationHits;
                string measure = skill.Status == StatusKind.Empower || skill.Status == StatusKind.Focus || skill.Status == StatusKind.Weaken
                    ? " casts" : " hits";
                string duration = remaining > 0 ? remaining + measure : (condition ? skill.Effects.ConditionTurns : skill.DurationTurns) + " rounds";
                int chance = condition && skill.AppliesBuff ? 100 : skill.ApplicationChancePercent;
                string magnitude = effect.Magnitude;
                Bind(effect, (magnitude.Length > 0 ? magnitude + "  ·  " : string.Empty) + chance + "%  ·  " + duration);
            }
            gameObject.SetActive(hasStatus);
            return hasStatus;
        }
    }
}
