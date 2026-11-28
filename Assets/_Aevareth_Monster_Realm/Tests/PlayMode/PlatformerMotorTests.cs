using System.Collections;
using Aevareth.UI;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerMotorTests
    {
        private GameObject _floor, _player, _blocker;
        private Rigidbody2D _body;
        private PlatformerMotor _motor;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _floor = new GameObject("Test Floor");
            var ground = _floor.AddComponent<BoxCollider2D>();
            ground.size = new Vector2(20f, 1f);
            _floor.transform.position = new Vector2(0f, -0.5f);
            _player = new GameObject("Test Player");
            _player.transform.position = new Vector2(0f, 0.5f);
            _player.AddComponent<BoxCollider2D>().size = new Vector2(0.8f, 1f);
            _body = _player.AddComponent<Rigidbody2D>();
            _body.freezeRotation = true;
            _motor = _player.AddComponent<PlatformerMotor>();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_player);
            Object.Destroy(_floor);
            Object.Destroy(_blocker);
            yield return null;
        }

        [UnityTest]
        public IEnumerator MovesBothDirectionsAndStopsWhenInputIsDisabled()
        {
            _motor.SetMove(1f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.x, Is.GreaterThan(0f));
            _motor.SetMove(-1f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.x, Is.LessThan(0f));
            _motor.SetInputEnabled(false);
            yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.x, Is.EqualTo(0f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator AcceleratesAndBrakesWithinASmallLandingArea()
        {
            _motor.SetMove(1f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.x, Is.InRange(.1f, _motor.MoveSpeed - .1f), "Input should accelerate instead of snapping to full speed.");
            for (int i = 0; i < 15; i++) yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.x, Is.InRange(_motor.MoveSpeed * .95f, _motor.MoveSpeed),
                "The physics step may subtract floor friction from the configured walking speed.");
            float release = _body.position.x;
            _motor.SetMove(0f);
            for (int i = 0; i < 8; i++) yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.x, Is.EqualTo(0f).Within(.01f));
            Assert.That(_body.position.x - release, Is.LessThan(.25f), "Braking must fit on a narrow authored ledge.");
        }

        [UnityTest]
        public IEnumerator JumpPressedBeforeLandingIsBuffered()
        {
            _body.position = new Vector2(0f, .72f);
            _body.linearVelocity = new Vector2(0f, -4f);
            Physics2D.SyncTransforms();
            _motor.RequestJump();
            bool launched = false;
            for (int i = 0; i < 8; i++)
            {
                yield return new WaitForFixedUpdate();
                launched |= _body.linearVelocity.y > 2f;
            }
            Assert.That(launched, Is.True, "A touch just before landing should jump on contact.");
        }

        [UnityTest]
        public IEnumerator GroundedWaitsForPhysicalSupport()
        {
            _body.position = new Vector2(0f, .55f);
            _body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            Assert.That(_body.position.y, Is.GreaterThan(.52f), "The falling body is still above the floor.");
            Assert.That(_motor.Grounded, Is.False, "Grounded animation and dust require a supporting contact.");

            for (int i = 0; i < 12 && !_motor.Grounded; i++) yield return new WaitForFixedUpdate();
            Assert.That(_motor.Grounded, Is.True, "The motor must recognize the floor after landing.");
            Assert.That(_body.position.y, Is.EqualTo(.5f).Within(.02f));
        }

        [UnityTest]
        public IEnumerator JumpJustAfterLeavingALedgeIsForgivenButCannotRepeat()
        {
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            _floor.SetActive(false);
            yield return new WaitForFixedUpdate();
            _motor.RequestJump();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.y, Is.GreaterThan(2f));
            float launched = _body.linearVelocity.y;
            _motor.RequestJump();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.y, Is.LessThan(launched), "Ledge forgiveness is consumed by the first jump.");
        }

        [UnityTest]
        public IEnumerator DisablingInputCancelsBufferedJump()
        {
            _body.position = new Vector2(0f, .72f);
            _body.linearVelocity = new Vector2(0f, -4f);
            Physics2D.SyncTransforms();
            _motor.RequestJump();
            _motor.SetInputEnabled(false);
            _motor.SetInputEnabled(true);
            for (int i = 0; i < 10; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.That(_body.linearVelocity.y, Is.LessThanOrEqualTo(.1f));
            }
            Assert.That(_motor.Grounded, Is.True);
        }

        [UnityTest]
        public IEnumerator GroundedJumpCannotBeRepeatedInMidair()
        {
            _motor.RequestJump();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.y, Is.GreaterThan(0f));
            float before = _body.linearVelocity.y;
            _motor.RequestJump();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.y, Is.LessThan(before));
        }

        [UnityTest]
        public IEnumerator MovingRightAutomaticallyJumpsOverALowBlocker()
        {
            _blocker = new GameObject("Low Blocker");
            _blocker.transform.position = new Vector2(1.1f, .35f);
            _blocker.AddComponent<BoxCollider2D>().size = new Vector2(.5f, .7f);
            _motor.SetMove(1f);

            bool launched = false;
            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForFixedUpdate();
                launched |= _body.linearVelocity.y > 2f;
                if (launched) break;
            }

            Assert.That(launched, Is.True, "Moving right into a low authored blocker should auto-jump.");
            yield return new WaitForFixedUpdate();
            var movements = typeof(PlatformerMotor).GetProperty("PerformedMovement", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(movements.GetValue(_motor).ToString(), Does.Not.Contain("Jump"), "Automatic obstacle clearance is not a player jump.");
        }
    }
}
