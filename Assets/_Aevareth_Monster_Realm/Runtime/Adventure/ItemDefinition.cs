using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    public enum ItemEffect { Heal, Capture, Empower, Weaken }

    public static class ItemIds
    {
        public const string VitalDraught = "vital-draught";
        public const string CaptureSigil = "capture-sigil";
        public const string EmpowerTonic = "empower-tonic";
        public const string WeakeningVial = "weakening-vial";
    }

    [Serializable]
    public sealed class ItemDefinition
    {
        public string Id, DisplayName;
        [TextArea] public string Description;
        public int Price;
        public ItemEffect Effect;
        public int Percent, DurationTurns;
        public Sprite Icon;

        public bool IsValid => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(DisplayName) && Price > 0 &&
            Percent > 0 && Percent <= 100 && Enum.IsDefined(typeof(ItemEffect), Effect) &&
            (Effect != ItemEffect.Empower || Percent == 30) && (Effect != ItemEffect.Weaken || Percent == 25) &&
            ((Effect != ItemEffect.Empower && Effect != ItemEffect.Weaken) || DurationTurns > 0 && DurationTurns <= 5);
    }
}
