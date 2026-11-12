using System;
using System.Collections;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        /// <summary>
        /// Opt-in evidence: casts the Buff, Shield and Debuff in one live battle and captures the persistent effects, singly and together.
        /// Set AEVARETH_SKILL_RUNTIME_CAPTURE_DIR (outside Assets) and run with graphics.
        /// </summary>
        [UnityTest]
        public IEnumerator PersistentStatusEffectsStayProportionateAndSingleSlot()
        {
            string directory = Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(directory) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Set AEVARETH_SKILL_RUNTIME_CAPTURE_DIR and run with graphics.");
            yield return OpenAuthoredSkillBattle("leafkit", "grass-grove-focus", 100, 0, false, new[] { "grass-root-aegis", "grass-thornbind" });
            var screen = CurrentBattleScreen(); var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            foreach (string id in new[] { "grass-grove-focus", "grass-root-aegis", "grass-thornbind" })
            {
                int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == id);
                yield return Click(FindButton("BattleMoveButton" + slot));
                yield return WaitForBattleAction();
                yield return new WaitForSecondsRealtime(.9f);
                CaptureSkillFrame(cinematic, directory, "status", id);
            }
            Assert.That(statuses.Find(false, StatusKind.Empower), Is.Not.Null, "The buff remains beside the shield and the debuff.");
            Assert.That(statuses.Find(false, StatusKind.None), Is.Not.Null);
            Assert.That(statuses.Find(true, StatusKind.Weaken), Is.Not.Null);
            Assert.That(statuses.ActiveCount, Is.EqualTo(3), "One buff, one shield and one debuff.");
            CaptureSkillFrame(cinematic, directory, "status", "all-three");
        }
    }
}
