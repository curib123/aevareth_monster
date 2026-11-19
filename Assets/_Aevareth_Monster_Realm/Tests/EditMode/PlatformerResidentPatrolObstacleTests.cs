using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerResidentPatrolObstacleTests
    {
        [Test]
        public void PatrolCanPassAlongOneWayShelvesAndRespectsSolidOrDirectionalWalls()
        {
            var root = new GameObject("Patrol obstruction");
            try
            {
                var collider = root.AddComponent<BoxCollider2D>();
                var method = typeof(PlatformerResidentPatrol).GetMethod("BlocksTravel",BindingFlags.NonPublic|BindingFlags.Static);
                bool Blocks(Vector2 heading) => (bool)method.Invoke(null,new object[]{collider,heading,0});
                Assert.That(Blocks(Vector2.right),Is.True,"An ordinary wall stops the resident.");

                var shelf = root.AddComponent<PlatformEffector2D>();
                collider.usedByEffector = true;
                shelf.useOneWay = true;
                shelf.surfaceArc = 160;
                Assert.That(Blocks(Vector2.left) || Blocks(Vector2.right),Is.False,"Horizontal passage under a shelf.");
                Assert.That(Blocks(Vector2.down),Is.True,"A one-way support keeps its solid face.");

                shelf.rotationalOffset = 90;
                Assert.That(Blocks(Vector2.right),Is.True,"A left-facing wall blocks a rightward approach.");
                Assert.That(Blocks(Vector2.left),Is.False);
                shelf.enabled = false;
                Assert.That(Blocks(Vector2.left),Is.True,"Disabling one-way behavior restores the solid.");
                shelf.enabled = true;
                shelf.useColliderMask = true;
                shelf.colliderMask = 1 << 8;
                Assert.That(Blocks(Vector2.left),Is.True,"The effector excludes this player's layer.");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
