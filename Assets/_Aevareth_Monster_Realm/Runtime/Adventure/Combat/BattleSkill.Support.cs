namespace Aevareth.Adventure
{
    public static partial class BattleSkills
    {
        // These seven missing supports are gameplay-ready. Their own artwork/audio remain explicitly deferred.
        private static BattleSkill[] MissingSupportSkills() => new[]
        {
            new BattleSkill("air-eagle-eye", "Eagle Eye", MapElement.Air, 0, 0,
                SkillKind.Buff, StatusKind.Focus, 3, 10, maxUses:5, supportCriticalPoints:18,
                readiness:SkillReadiness.ReadyForVisualProduction,
                visualProductionSpecification:"Anchored wind gathers into a feathered sight above the caster; three outgoing-hit reactions, then unravels. Icon: feather and iris. SFX: soft inhale, wind focus, clear activation, muted interruption, airy release. No gameplay from VFX."),
            new BattleSkill("electric-static-interference", "Static Interference", MapElement.Electric, 0, 0,
                SkillKind.Debuff, StatusKind.Weaken, 3, 20, maxUses:5, supportCriticalPoints:-25, applicationChancePercent:90,
                readiness:SkillReadiness.ReadyForVisualProduction,
                visualProductionSpecification:"Anchored caster sends broken static arcs to a fractured spark over the target; reacts on three outgoing attacks. Icon: interrupted bolt. SFX: static charge, arc release, low crackle, shield fizz, discharge. Separate failed and successful application."),
            new BattleSkill("fire-kiln-heart", "Kiln Heart", MapElement.Fire, 0, 0,
                SkillKind.Buff, StatusKind.Empower, 4, 15, maxUses:4, supportOffencePercent:20,
                readiness:SkillReadiness.ReadyForVisualProduction,
                visualProductionSpecification:"Caster stays anchored; banked embers gather at its chest, brighten on four outgoing attacks and cool into ash. Icon: banked flame. SFX: ember inhale, ignition, warm pulse, dull interruption, cooling hiss. No body-covering fire sheet."),
            new BattleSkill("ice-permafrost-seal", "Permafrost Seal", MapElement.Ice, 0, 0,
                SkillKind.Debuff, StatusKind.Sunder, 3, 25, maxUses:4, supportDefencePercent:-30, applicationChancePercent:90,
                readiness:SkillReadiness.ReadyForVisualProduction,
                visualProductionSpecification:"Small ice seal crystallizes over the target after a ranged frost thread; three incoming-hit cracks then shards melt. Icon: cracked frost plate. SFX: crystal charge, thread release, brittle seal, shield clink, melt. Keep target anchored and visible."),
            new BattleSkill("water-restoring-current", "Restoring Current", MapElement.Water, 0, 0,
                SkillKind.Buff, StatusKind.Guard, 2, 15, maxUses:3, effects:new SkillEffects(selfHealPercent:20), supportDefencePercent:20,
                readiness:SkillReadiness.ReadyForVisualProduction,
                visualProductionSpecification:"An anchored upward water spiral restores HP once, leaving two incoming-hit ripple reactions. Icon: rising droplet. SFX: welling water, lift, restorative splash, interruption, settling ripple. HP feedback comes from resolver only."),
            new BattleSkill("dark-hollow-curse", "Hollow Curse", MapElement.Dark, 0, 0,
                SkillKind.Debuff, StatusKind.None, 3, 20, maxUses:4,
                effects:new SkillEffects(applies:ElementalCondition.Curse,conditionTurns:3,conditionHits:3), applicationChancePercent:95,
                readiness:SkillReadiness.ReadyForVisualProduction,
                visualProductionSpecification:"A hollow shadow ring manifests above the target; healing motes visibly dim while cursed, ring fractures on three incoming attacks then evaporates. Icon: hollow crescent. SFX: shadow inhale, whisper release, low seal, shield hush, lifting breath. Respect reduced flash."),
            new BattleSkill("psychic-lucid-focus", "Lucid Focus", MapElement.Psychic, 0, 0,
                SkillKind.Buff, StatusKind.Focus, 2, 20, maxUses:3, effects:new SkillEffects(cleanseSelf:true), supportCriticalPoints:25,
                readiness:SkillReadiness.ReadyForVisualProduction,
                visualProductionSpecification:"Anchored caster clears harmful indicators as two clean thought rings align above it; reacts on two outgoing attacks. Icon: concentric iris. SFX: focused hum, ring alignment, clear chime, interruption, soft resolution. Restore all transforms on cancellation.")
        };
    }
}
