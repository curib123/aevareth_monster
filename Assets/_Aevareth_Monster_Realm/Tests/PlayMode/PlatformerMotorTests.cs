using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerMotorTests
    {
        private GameObject _floor, _player;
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
    }
}
