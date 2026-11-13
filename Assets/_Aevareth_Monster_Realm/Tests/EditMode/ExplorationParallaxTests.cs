using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// The scenery of every course covers the view across the whole course, not only at arrival: the camera is walked to the far east,
    /// the far west and back on the real parallax component, at the standard, tall and tallest phone shapes and at the lowest, arrival
    /// and highest camera heights. A depth that ends short of an edge, a gap between tiles, or a far painting that stops above the
    /// bottom or below the top of the view is a visible cutoff.
    /// </summary>
    public sealed class ExplorationParallaxTests
    {
        private static readonly string[] Worlds = RealmAdventureContent.WorldIds;

        [TestCaseSource(nameof(Worlds))]
        public void SceneryCoversTheViewAcrossTheWholeCourseOnEveryPhoneShape(string worldId)
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open(worldId))
            {
                var findings = ExplorationParallaxAudit.Check(worldId, course.Root);
                Assert.That(findings, Is.Empty, string.Join("\n", findings.Select(finding => finding.ToString())));
            }
        }
    }
}
