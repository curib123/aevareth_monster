using System.Collections;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private static readonly string[] ChibiStates = { "Idle", "Walk", "Jump", "Fall", "Landing", "BumpWall", "BumpCeiling", "Interact" };

        [UnityTest, Timeout(300000)]
        public IEnumerator VerdantChibiAnimatesIdleWalkAndJumpOnFirstAndLaterVisits()
        {
            ValidationSession.RequireSafeStorage();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return OpenMap(); // No world save: this is the first Verdant visit.
            string worldId = CurrentMapScreen().CurrentMap.Id;
            for (int visit = 1; visit <= 2; visit++)
            {
                var course = ActiveCampaignCourse();
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var animator = motor.GetComponentInChildren<Animator>();
                var body = CampaignPlayerBody(motor);
                string Describe() => "visit " + visit + ": state=" + ChibiState(animator) + "; grounded=" + motor.Grounded +
                    "; animatorGrounded=" + animator.GetBool("Grounded") + "; velocity=" + body.linearVelocity +
                    "; position=" + body.position + "; modal=" + CurrentMapScreen().IsModalOpen + "; scale=" + Time.timeScale;

                float until = Time.realtimeSinceStartup + 3f;
                while (Time.realtimeSinceStartup < until)
                {
                    TestContext.WriteLine("CHIBI " + Describe());
                    yield return new WaitForSecondsRealtime(.25f);
                }
                yield return WaitFor(() => motor.Grounded && ChibiState(animator) == "Idle", "The chibi must settle into Idle. " + Describe(), 5f);

                while (!CurrentMapScreen().CanProcessPlatformerStory) yield return FinishStorySection();
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.RightArrow)); yield return null;
                yield return WaitFor(() => ChibiState(animator) == "Walk", "Walking must play Walk. " + Describe(), 5f);
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.RightArrow, Key.Space)); yield return null;
                yield return WaitFor(() => ChibiState(animator) is "Jump" or "Fall", "Jumping must leave the ground. " + Describe(), 5f);
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null;
                yield return WaitFor(() => motor.Grounded && ChibiState(animator) == "Idle", "Landing must return to Idle. " + Describe(), 5f);

                if (visit == 1)
                {
                    yield return ChooseCampaignDestination(course, "Adventure");
                    yield return EnterWorld(worldId);
                }
            }
        }

        internal static string ChibiState(Animator animator)
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            return ChibiStates.FirstOrDefault(name => state.IsName(name)) ?? "unknown";
        }
    }
}
