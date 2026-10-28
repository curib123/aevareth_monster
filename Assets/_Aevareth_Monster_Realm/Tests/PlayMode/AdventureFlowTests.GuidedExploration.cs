using System.Collections;
using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator HighlightedStopsStayVisibleThroughAnAutomaticWalkingJourneyWithoutManualFocus()
        {
            yield return OpenMap();
            WorldMapScreen screen = CurrentMapScreen();
            WorldSession session = AppRoot.Instance.World;
            MapDefinition map = screen.CurrentMap;
            AdventureFieldView field = SceneComponent<AdventureFieldView>();
            yield return new WaitForSecondsRealtime(.7f);
            MapNodeDefinition arrival = session.GetCurrentNode(map);
            AssertGuidedSubjectsVisible(field, field.GetNodePosition(arrival.Id));
            yield return Click(field.GetStopButton(arrival.Id));
            yield return null;
            MapNodeDefinition next = ExplorationGuidance.NextStep(session, map);
            Assert.That(next, Is.Not.Null);
            yield return new WaitForSecondsRealtime(.8f);
            AssertGuidedSubjectsVisible(field, field.GetNodePosition(next.Id));
            Transform landing = field.GetStopButton(next.Id).transform.parent;
            Text caption = landing.Find("Field Location Type").GetComponent<Text>();
            Assert.That(caption.gameObject.activeInHierarchy, Is.True);
            Assert.That(caption.text, Does.StartWith("NEXT"));
            Image halo = landing.Find("Current Location Halo").GetComponent<Image>();
            Assert.That(halo.enabled, Is.True);
            string captures = Environment.GetEnvironmentVariable("AEVARETH_GUIDED_CAPTURE_DIR");
            if (!string.IsNullOrEmpty(captures))
            {
                Directory.CreateDirectory(captures);
                if(Application.isBatchMode)yield return null;else yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(captures, "guided-next-native.png"));
                yield return null;
            }
            float before = halo.rectTransform.localScale.x;
            yield return new WaitForSecondsRealtime(.2f);
            if (PlayerPrefs.GetInt("Aevareth.Presentation.ReducedMotion", 0) == 0)
                Assert.That(Mathf.Abs(halo.rectTransform.localScale.x - before), Is.GreaterThan(.001f));
            // The persistent Continue action must work even when the landing is outside
            // the close-up camera frame.
            var guideField = typeof(AdventureFieldView).GetField("_guideButton",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Button guideButton = guideField.GetValue(field) as Button;
            Assert.That(guideButton, Is.Not.Null);
            yield return Click(guideButton);
            yield return WaitFor(() => screen.IsTravelling, "Continue must start saved walking.");
            Vector2 destination = field.GetNodePosition(next.Id);
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (screen.IsTravelling && Time.realtimeSinceStartup < deadline)
            {
                AssertGuidedSubjectsVisible(field, destination);
                yield return null;
            }
            Assert.That(screen.IsTravelling, Is.False);
            Assert.That(session.GetCurrentNode(map), Is.SameAs(next));
            Assert.That(screen.IsModalOpen, Is.True, "The existing keeper event still opens after arrival.");
        }

        private static void AssertGuidedSubjectsVisible(AdventureFieldView field, Vector2 destination)
        {
            // Distant stops can be offscreen in guided mode. Keep the hero readable
            // while the always-accessible Continue control advances the saved route.
            Vector2 position = field.Scroll.content.anchoredPosition +
                field.HeroMapPosition * field.Scroll.content.localScale.x;
            Assert.That(position.x, Is.InRange(40f, field.Scroll.viewport.rect.width - 40f));
            Assert.That(position.y, Is.InRange(285f, field.Scroll.viewport.rect.height - 275f));
            Assert.That(field.Scroll.content.localScale.x, Is.GreaterThanOrEqualTo(0.84f));
        }

        [UnityTest]
        public IEnumerator OptionalJournalVisitAndReturnRemainReachableWithoutManualCameraFocus()
        {
            yield return OpenMap();
            WorldMapScreen screen = CurrentMapScreen();
            WorldSession session = AppRoot.Instance.World;
            MapDefinition map = screen.CurrentMap;
            AdventureFieldView field = SceneComponent<AdventureFieldView>();
            yield return Click(field.GetStopButton(session.GetCurrentNode(map).Id));
            yield return new WaitForSecondsRealtime(.8f);
            yield return Click(field.GetStopButton("keeper"));
            yield return WaitForTravel();
            yield return Click(FindButton("MapDialogueContinueButton"));
            yield return WaitFor(() => !screen.IsModalOpen, "Keeper dialogue must release the field.");
            yield return new WaitForSecondsRealtime(1f);
            MapNodeDefinition traveler = map.Nodes.Single(node => node.Id == "traveler");
            Assert.That(session.CanTravelTo(map, traveler, out _), Is.True);
            AssertGuidedSubjectsVisible(field, field.GetNodePosition(traveler.Id));
            MapNodeDefinition guide = ExplorationGuidance.NextStep(session, map);
            RectTransform landing = field.GetStopButton(guide.Id).transform.parent as RectTransform;
            RectTransform plate = landing.Find("Field Location Nameplate") as RectTransform;
            Vector2 center = landing.anchoredPosition + plate.anchoredPosition;
            Rect caption = new Rect(center - plate.rect.size * .5f, plate.rect.size);
            Assert.That(caption.Overlaps(new Rect(field.HeroMapPosition + new Vector2(-64, 0), new Vector2(128, 128))), Is.False,
                "Guide captions must leave the avatar visible.");
            string captures = Environment.GetEnvironmentVariable("AEVARETH_GUIDED_CAPTURE_DIR");
            if (!string.IsNullOrEmpty(captures))
            {
                Directory.CreateDirectory(captures);
                if(Application.isBatchMode)yield return null;else yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(captures, "guided-optional-branch-native.png"));
                yield return null;
            }
            string saved=File.ReadAllText(WorldPath);
            yield return Click(FindButton("FieldJournalButton"));
            yield return Click(ActiveCommerceButton("Journal Side Quest Tab"));
            Assert.That(screen.IsModalOpen,Is.True);
            Vector2 pausedPosition=field.Scroll.content.anchoredPosition;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(field.Scroll.content.anchoredPosition,Is.EqualTo(pausedPosition));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            yield return UiAuditRecorder.Capture("realm-journal-optional-visit");
            var journal=SceneComponent<AdventureJournalView>();
            var entries=journal.GetComponentsInChildren<ScrollRect>().Single(view=>view.name=="Journal Entries");
            var visit=ActiveCommerceButton("Visit_traveler");
            CommerceUi.Reveal(entries,visit.gameObject);yield return null;yield return Click(visit);
            Assert.That(screen.IsModalOpen,Is.False);
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            yield return Click(FindButton("FieldGuideButton"));
            yield return WaitForTravel();
            Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("traveler"));
            Assert.That(screen.IsModalOpen,Is.False,"Arrival waits for the optional Talk action.");
            Assert.That(FindButton("FieldGuideButton").GetComponentInChildren<Text>().text,Is.EqualTo("Talk"));
            yield return Click(FindButton("FieldGuideButton"));
            yield return Click(FindButton("MapDialogueContinueButton"));
            yield return new WaitForSecondsRealtime(1f);
            AssertGuidedSubjectsVisible(field, field.GetNodePosition("keeper"));
            yield return Click(FindButton("FieldGuideButton"));
            yield return WaitForTravel();
            Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("keeper"));
        }
    }
}
