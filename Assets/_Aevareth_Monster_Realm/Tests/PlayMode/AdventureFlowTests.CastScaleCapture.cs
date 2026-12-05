using System.Collections;
using Aevareth.Adventure;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        // Opt-in evidence (AEVARETH_SKILL_RUNTIME_CAPTURE_DIR + graphics): the cast of every non-Grass production skill.
        [UnityTest] public IEnumerator CastScaleGrassSeven() => CaptureLiveSkillCasts(new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-thornspire-barrage", "grass-root-aegis", "grass-thornbind", "grass-seed-lance", "water-pressure-needle" }, true, bothSides: true, captureSide: 0, stillTolerance: 10f);
        [UnityTest] public IEnumerator CastScaleDarkMoonclawRend() => CaptureLiveSkillCasts(new[] { "dark-moonclaw-rend" }, false, MapElement.Dark, true, stillTolerance: 10f);
        [UnityTest] public IEnumerator CastScaleAirSkyfangBlitz() => CaptureLiveSkillCasts(new[] { "air-skyfang-blitz" }, false, MapElement.Air, true, stillTolerance: 10f);
        [UnityTest] public IEnumerator CastScaleElectricLightningStrike() => CaptureLiveSkillCasts(new[] { "electric-lightning-strike" }, false, MapElement.Electric, true, stillTolerance: 10f);
        [UnityTest] public IEnumerator CastScalePsychicOrbitfallBreaker() => CaptureLiveSkillCasts(new[] { "psychic-orbitfall-breaker" }, false, MapElement.Psychic, true, stillTolerance: 10f);
        [UnityTest] public IEnumerator CastScaleDarkNightravenVolley() => CaptureLiveSkillCasts(new[] { "dark-nightraven-volley" }, false, MapElement.Dark, true, stillTolerance: 10f);
    }
}
