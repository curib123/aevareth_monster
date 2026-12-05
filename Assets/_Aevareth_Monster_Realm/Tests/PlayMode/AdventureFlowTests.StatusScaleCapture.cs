#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        /// <summary>
        /// Opt-in evidence: records the three independent status groups during the live portrait battle.
        /// Set AEVARETH_SKILL_RUNTIME_CAPTURE_DIR (outside Assets) and run with graphics.
        /// </summary>
        [UnityTest]
        public IEnumerator PersistentStatusEffectsStayProportionateAndSingleSlot()
        {
            string directory = Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(directory) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Set AEVARETH_SKILL_RUNTIME_CAPTURE_DIR and run with graphics.");
            yield return ObserveAttackPassiveIndicators(Path.Combine(directory, "status"));
        }
    }
}
#endif
