using System.Collections;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class StartupFlowTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator FirstTutorialDialogueKeepsTheChibiStandingThenWalkingAndJumping()
        {
            SaveFixture(JourneyOnboardingStage.Tutorial); yield return Launch(); yield return WaitTutorial();
            var owner = Object.FindAnyObjectByType<WorldMapScreen>();
            var motor = Object.FindAnyObjectByType<PlatformerMotor>();
            var animator = motor.GetComponentInChildren<Animator>();
            var avatar = motor.GetComponent<PlatformerAvatar>();
            var body = motor.GetComponent<Rigidbody2D>();
            string Describe() => "state=" + AdventureFlowTests.ChibiState(animator) + "; grounded=" + motor.Grounded +
                "; animatorGrounded=" + animator.GetBool("Grounded") + "; velocity=" + body.linearVelocity + "; position=" + body.position +
                "; awake=" + body.IsAwake() + "; simulated=" + body.simulated + "; avatar=" + avatar.isActiveAndEnabled +
                "; animator=" + animator.isActiveAndEnabled + "; modal=" + owner.IsModalOpen + "; scale=" + Time.timeScale;

            float until = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < until)
            {
                TestContext.WriteLine("CHIBI tutorial f=" + Time.frameCount + " dt=" + Time.deltaTime.ToString("0.000") + " " + Describe());
                yield return null;
            }
            Assert.That(owner.IsModalOpen, Is.True, "The first tutorial dialogue is still open.");
            Assert.That(motor.Grounded && AdventureFlowTests.ChibiState(animator) == "Idle", Is.True,
                "The chibi must stand in Idle behind the first dialogue. " + Describe());

            while (Object.FindAnyObjectByType<FirstWorldTutorialView>() != null) yield return FinishTutorialPage();
            yield return WaitFor(() => !owner.IsModalOpen, "The finished tutorial must release the course.", 5);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.RightArrow)); yield return null;
            yield return WaitFor(() => AdventureFlowTests.ChibiState(animator) == "Walk", "Walking must play Walk. " + Describe(), 5);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.RightArrow, Key.Space)); yield return null;
            yield return WaitFor(() => AdventureFlowTests.ChibiState(animator) is "Jump" or "Fall", "Jumping must leave the ground. " + Describe(), 5);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null;
            yield return WaitFor(() => motor.Grounded && AdventureFlowTests.ChibiState(animator) == "Idle", "Landing must return to Idle. " + Describe(), 5);
        }
    }
}
