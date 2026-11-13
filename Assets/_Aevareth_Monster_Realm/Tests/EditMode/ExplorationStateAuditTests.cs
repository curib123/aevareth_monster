using System.Linq;
using Aevareth.Editor;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// The whole guided campaign is replayed in memory (supplied battle victories, a real save reloaded after each stop). At every
    /// committed state each saved course is bound to the real session and checked for what the player would meet: no character or creature
    /// is drawn that cannot be opened, nothing can be opened without being drawn, finished characters and defeated creatures are gone,
    /// the question mark and the arrow lead to the active step, and a reload looks exactly the same. At the start and end of every world
    /// each optional place (duel, wild creature, chest, conversation) is also exercised on a scratch copy of the save.
    /// </summary>
    public sealed class ExplorationStateAuditTests
    {
        [Test, Timeout(1800000)]
        public void EveryCourseBehavesAtEveryStoryStateAndEveryOptionalPlaceWorksOnce()
        {
            var result = ExplorationStateAudit.Audit();
            Assert.That(result.Counts["states"], Is.GreaterThanOrEqualTo(90), "The campaign replay must reach every world.");
            Assert.That(result.Counts["reloads"], Is.GreaterThanOrEqualTo(80), "Every committed step is reloaded from disk and compared.");
            foreach (string sweep in new[] { "sweep-chest", "sweep-wild", "sweep-trainer", "sweep-npc" })
                Assert.That(result.Counts.TryGetValue(sweep, out int count) ? count : 0, Is.GreaterThan(20), sweep + " must really run.");
            Assert.That(result.Findings, Is.Empty, string.Join("\n", result.Findings.Select(finding => finding.ToString())));
        }
    }
}
