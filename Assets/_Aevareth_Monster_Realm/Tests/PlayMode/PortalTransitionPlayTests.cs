using System.Collections;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>The passage transition overlay as a player meets it: it covers, waits for the destination, reveals it, and never strands the screen.</summary>
    public sealed class PortalTransitionPlayTests
    {
        private static readonly Vector2 Portal = new Vector2(300f, 900f), Arrival = new Vector2(540f, 1000f);

        [TearDown] public void TearDown()
        {
            foreach (var overlay in Object.FindObjectsByType<PortalTransitionPresenter>(FindObjectsInactive.Include)) overlay.Dismiss();
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, string message, float seconds = 8f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, message);
        }

        [UnityTest] public IEnumerator TheVortexCoversThenWaitsForTheDestinationThenRevealsItAndRemovesItself()
        {
            var portal = PortalTransitionPresenter.Begin(MapElement.Water, Portal);
            Assert.That(portal, Is.Not.Null, "The overlay is authored under Resources.");
            Assert.That(PortalTransitionPresenter.IsShowing, Is.True);
            Assert.That(portal.IsCovered, Is.False, "It has not closed yet.");
            yield return WaitUntil(() => portal.IsCovered, "The vortex closes over the screen.");
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(PortalTransitionPresenter.IsShowing, Is.True, "A covered screen waits for the destination.");
            portal.Open(Arrival);
            yield return WaitUntil(() => !PortalTransitionPresenter.IsShowing, "The unwinding vortex removes itself.");
        }

        [UnityTest] public IEnumerator ACancelledJourneyRecedesQuicklyWhereThePortalWas()
        {
            var portal = PortalTransitionPresenter.Begin(MapElement.Fire, Portal);
            yield return WaitUntil(() => portal.IsCovered, "The vortex closes over the screen.");
            portal.Cancel();
            yield return WaitUntil(() => !PortalTransitionPresenter.IsShowing, "The overlay recedes.", 3f);
        }

        [UnityTest] public IEnumerator AnOverlayNobodyRevealsOpensByItselfInsteadOfStrandingTheScreen()
        {
            var portal = PortalTransitionPresenter.Begin(MapElement.Grass, Portal);
            var fields = new SerializedObject(portal);
            fields.FindProperty("_maxCoveredSeconds").floatValue = 1f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            yield return WaitUntil(() => !PortalTransitionPresenter.IsShowing, "The safety net opens the overlay.", 8f);
        }

        [UnityTest] public IEnumerator StartingASecondTransitionReplacesTheFirst()
        {
            var first = PortalTransitionPresenter.Begin(MapElement.Water, Portal);
            var second = PortalTransitionPresenter.Begin(MapElement.Light, Arrival);
            yield return null;
            Assert.That(first == null, Is.True, "The first overlay is removed.");
            Assert.That(Object.FindObjectsByType<PortalTransitionPresenter>(FindObjectsInactive.Include).Length, Is.EqualTo(1));
            Assert.That(second, Is.Not.Null);
        }

        [UnityTest] public IEnumerator ReducedMotionFadesInsteadOfSwirlingAndStillCoversAndReveals()
        {
            bool previous = AevarethUiPreferences.ReducedMotion;
            try
            {
                AevarethUiPreferences.ReducedMotion = true;
                var portal = PortalTransitionPresenter.Begin(MapElement.Water, Portal);
                var fade = portal.GetComponent<CanvasGroup>();
                Assert.That(fade.alpha, Is.Zero, "The cross-fade starts clear.");
                yield return WaitUntil(() => portal.IsCovered, "The fade covers the screen.");
                Assert.That(fade.alpha, Is.GreaterThan(.95f));
                Assert.That(portal.GetComponentInChildren<PortalVortexGraphic>().Current.Sparkle, Is.Zero, "No sparkles in reduced motion.");
                portal.Open(Arrival);
                yield return WaitUntil(() => !PortalTransitionPresenter.IsShowing, "The fade reveals the destination.");
            }
            finally { AevarethUiPreferences.ReducedMotion = previous; }
        }

        [UnityTest] public IEnumerator TheOpeningOverlayNoLongerBlocksTouches()
        {
            var portal = PortalTransitionPresenter.Begin(MapElement.Air, Portal);
            var vortex = portal.GetComponentInChildren<PortalVortexGraphic>();
            Assert.That(vortex.raycastTarget, Is.True, "The cover swallows touches while it hides the screen.");
            yield return WaitUntil(() => portal.IsCovered, "Covered.");
            portal.Open(Arrival);
            yield return WaitUntil(() => !vortex.raycastTarget || !PortalTransitionPresenter.IsShowing, "Touches reach the world as it is revealed.");
        }
    }
}
