using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerLadderTraversalTests
    {
        private GameObject player;
        private GameObject ladder;
        private Rigidbody2D body;
        private PlatformerMotor motor;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            ladder = new GameObject("Climbable Vine");
            var trigger = ladder.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(2f, 9f);
            ladder.AddComponent<PlatformerLadder>();
            player = new GameObject("Platformer Player");
            player.AddComponent<CapsuleCollider2D>();
            body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            body.freezeRotation = true;
            motor = player.AddComponent<PlatformerMotor>();
            Physics2D.SyncTransforms();
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(player);
            Object.Destroy(ladder);
            yield return null;
        }

        [UnityTest]
        public IEnumerator MovesUpAndDownOnVineWithoutGravityThenRestoresGravity()
        {
            Assert.That(motor.NearLadder, Is.True, "Player must detect the authored climb trigger.");
            motor.SetVertical(1f);
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            Assert.That(motor.IsClimbing, Is.True);
            Assert.That(body.gravityScale, Is.EqualTo(0f));
            Assert.That(body.linearVelocity.y, Is.GreaterThan(1f));
            motor.SetVertical(-1f);
            yield return new WaitForFixedUpdate();
            Assert.That(body.linearVelocity.y, Is.LessThan(-1f));
            motor.SetVertical(0f);
            yield return new WaitForFixedUpdate();
            Assert.That(Mathf.Abs(body.linearVelocity.y), Is.LessThan(.01f));

            motor.SetInputEnabled(false);
            yield return new WaitForFixedUpdate();
            Assert.That(motor.IsClimbing, Is.False);
            Assert.That(body.gravityScale, Is.EqualTo(3f));
        }

        [UnityTest]
        public IEnumerator JumpExitsClimbWithUpwardMotion()
        {
            motor.SetVertical(1f);
            yield return new WaitForFixedUpdate();
            Assert.That(motor.IsClimbing, Is.True);
            motor.RequestJump();
            yield return new WaitForFixedUpdate();
            Assert.That(motor.IsClimbing, Is.False);
            Assert.That(body.gravityScale, Is.EqualTo(3f));
            Assert.That(body.linearVelocity.y, Is.GreaterThan(3f));
        }

        [UnityTest]
        public IEnumerator AuthoredAutomaticConnectionStopsReversesAndHonorsJumpAndLocks()
        {
            var lower = new GameObject("Lower Landing").transform;
            var upper = new GameObject("Upper Landing").transform;
            lower.SetParent(ladder.transform); upper.SetParent(ladder.transform);
            lower.position = new Vector2(0, -1); upper.position = new Vector2(0, 3);
            var connection = ladder.GetComponent<PlatformerLadder>();
            void Set(string name, object value) => typeof(PlatformerLadder).GetField(name,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(connection, value);
            Set("_lowerLanding", lower); Set("_upperLanding", upper); Set("_automaticTraversal", true);
            motor.SetMove(1);
            for (int i = 0; i < 8; i++) yield return new WaitForFixedUpdate();
            Assert.That(motor.IsClimbing, Is.True);
            Assert.That(body.linearVelocity.y, Is.GreaterThan(1));
            motor.SetMove(0);
            yield return new WaitForFixedUpdate();
            float stopped = body.position.y;
            for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
            Assert.That(body.position.y, Is.EqualTo(stopped).Within(.01f));
            motor.SetMove(-1);
            yield return new WaitForFixedUpdate();
            Assert.That(body.linearVelocity.y, Is.LessThan(-1));
            motor.RequestJump();
            yield return new WaitForFixedUpdate();
            Assert.That(motor.IsClimbing, Is.False);
            Assert.That(body.linearVelocity.y, Is.GreaterThan(3));
            motor.SetInputEnabled(false);
            motor.SetMove(1);
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Assert.That(motor.IsClimbing, Is.False);
            Assert.That(body.linearVelocity.x, Is.EqualTo(0).Within(.01f));
        }
    }
}
