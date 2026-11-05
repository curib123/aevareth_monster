using System.Collections;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class StoryDialogueFlowTests
    {
        private StoryDialogueView _view;
        private GameObject _events;
        private bool _motion;
        [UnitySetUp] public IEnumerator SetUp()
        {
            _motion = AevarethUiPreferences.ReducedMotion; AevarethUiPreferences.ReducedMotion = false;
            if (EventSystem.current == null) _events = new GameObject("Dialogue test events", typeof(EventSystem));
            _view = Object.Instantiate(Resources.Load<GameObject>("Aevareth/UI/StoryDialogue")).GetComponent<StoryDialogueView>();
            typeof(StoryDialogueView).GetField("_charactersPerSecond", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_view, 1f);
            yield return null;
        }
        [UnityTearDown] public IEnumerator TearDown()
        {
            Object.Destroy(_view.gameObject); if (_events != null) Object.Destroy(_events);
            AevarethUiPreferences.ReducedMotion = _motion; yield return null;
        }
        private static DialogueLine Line(string speaker, string text) => new DialogueLine { Speaker = speaker, Text = text };
        private static IEnumerator Ready() { yield return new WaitForSecondsRealtime(.14f); }

        [UnityTest] public IEnumerator CompactRewardsShowAuthoredIconsAndCloseWithOneAcknowledgement()
        {
            var icon = Aevareth.Adventure.CommerceCatalog.Load().FindItem(Aevareth.Adventure.ItemIds.VitalDraught).Icon;
            _view.OpenRewards("Hidden Cache", string.Join(" ", Enumerable.Repeat("Long receipt summary.", 90)), new[] { icon }, new[] { "×1\nVital Draught" });
            yield return Ready();
            Assert.That(_view.IsOpen, Is.True); Assert.That(_view.IsTyping, Is.False);
            var field = typeof(StoryDialogueView).GetField("_rewardRoot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var root = field.GetValue(_view) as GameObject;
            Assert.That(root.activeInHierarchy, Is.True);
            Assert.That(root.GetComponentsInChildren<Image>().Single().sprite, Is.SameAs(icon));
            Assert.That(root.GetComponentsInChildren<Text>().Single().text, Is.EqualTo("×1\nVital Draught"));
            _view.Advance(); Assert.That(_view.IsOpen, Is.False);
            _view.Open(new[] { Line("Lira", "The journey continues.") }, null);
            Assert.That(root.activeSelf, Is.False);
            Assert.That(_view.CurrentText, Is.EqualTo("The journey continues."));
        }

        [UnityTest] public IEnumerator ChangingSpeakersShowsEachCharactersOwnNameAndPortrait()
        {
            var catalog = Resources.Load<StoryDialogueCatalog>(StoryDialogueCatalog.ResourcePath);
            var lira = catalog.Characters.Single(c => c.Name == "Lira").Portrait;
            var tenderLine = catalog.Conversations.Single(c => c.Key == "activity/verdant-reach-act-ranger-network-trial-a-camp/prompt").Lines[0];
            var tender = catalog.PortraitFor(tenderLine);
            Assert.That(lira, Is.Not.Null); Assert.That(tender, Is.Not.Null); Assert.That(tender, Is.Not.SameAs(lira));
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var portrait = (Image)typeof(StoryDialogueView).GetField("_portrait", flags).GetValue(_view);
            var speaker = (Text)typeof(StoryDialogueView).GetField("_speaker", flags).GetValue(_view);
            _view.Open(new[] {
                new DialogueLine { Speaker = "Lira", Portrait = lira, Text = "Hello." },
                new DialogueLine { Speaker = tenderLine.Speaker, Portrait = tender, Text = "Welcome." }
            }, null);
            Assert.That(speaker.text, Is.EqualTo("Lira"));
            Assert.That(portrait.sprite, Is.SameAs(lira));
            yield return null; yield return Ready(); _view.Advance(); yield return Ready(); _view.Advance();
            Assert.That(speaker.text, Is.EqualTo("A Lantern Road Tender"));
            Assert.That(portrait.sprite, Is.SameAs(tender));
        }

        [UnityTest] public IEnumerator ClosingDialogueClearsItsSelectionWhenTheReturnTargetIsUnavailable()
        {
            for (int state = 0; state < 3; state++)
            {
                GameObject target = state == 0 ? null : new GameObject("Dialogue return target");
                EventSystem.current.SetSelectedGameObject(target);
                _view.Open(new[] { Line("Lira", "The conversation has ended.") }, null);
                if (state == 1) target.SetActive(false);
                if (state == 2) { Object.Destroy(target); yield return null; }
                _view.Close();
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.Null,
                    "An inactive dialogue must not retain keyboard/controller selection after its return target disappears.");
                if (target != null) Object.Destroy(target);
                yield return null;
            }
        }

        [UnityTest] public IEnumerator ClosingDialogueKeepsFocusAlreadyTransferredToAnotherActiveView()
        {
            EventSystem.current.SetSelectedGameObject(null);
            _view.Open(new[] { Line("Lira", "The next view is ready.") }, null);
            var next = new GameObject("Next view selection");
            try
            {
                EventSystem.current.SetSelectedGameObject(next); _view.Close();
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(next));
            }
            finally { Object.Destroy(next); }
            yield return null;
        }

        [UnityTest] public IEnumerator ClosingDialogueReleasesItsBackdropCapture()
        {
            var canvas = _view.GetComponent<Canvas>();
            var backdrop = _view.transform.Find("Dialogue Backdrop Blur");
            var capture = backdrop.GetComponent<RawImage>();
            _view.Open(new[] { Line("Lira", "The road stays soft behind this conversation.") }, null);
            _view.Close();
            Assert.That(canvas.enabled, Is.True);
            Assert.That(backdrop.gameObject.activeSelf, Is.False);
            Assert.That(capture.texture, Is.Null);
            yield return null;
        }

        [UnityTest] public IEnumerator CapturedBackdropKeepsTheRenderedScreenOrientation()
        {
            if (Application.isEditor && Application.isBatchMode)
                Assert.Ignore("Dialogue screen capture is disabled in batch-mode Editor; run this in a graphical player.");

            var background = new GameObject("Dialogue orientation background", typeof(RectTransform), typeof(Canvas));
            Texture2D before = null, after = null;
            try
            {
                var canvas = background.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 31499;
                var colors = new[] { Color.red, Color.green, Color.blue, Color.yellow };
                for (int i = 0; i < colors.Length; i++)
                {
                    var tile = new GameObject("Orientation " + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    tile.transform.SetParent(background.transform, false);
                    var rect = (RectTransform)tile.transform;
                    float x = i % 2 * .5f, y = i / 2 * .5f;
                    rect.anchorMin = new Vector2(x, y); rect.anchorMax = new Vector2(x + .5f, y + .5f);
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    tile.GetComponent<Image>().color = colors[i];
                }
                AevarethUiPreferences.ReducedMotion = true;
                yield return null;
                yield return new WaitForEndOfFrame();
                before = ScreenCapture.CaptureScreenshotAsTexture();
                Assert.That(before, Is.Not.Null);

                _view.Open(new[] { Line("Lira", "The road keeps its orientation.") }, null);
                var backdrop = _view.transform.Find("Dialogue Backdrop Blur");
                var capture = backdrop.GetComponent<RawImage>();
                float deadline = Time.realtimeSinceStartup + 10;
                while ((!backdrop.gameObject.activeSelf || capture.texture == null) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(backdrop.gameObject.activeSelf, Is.True, "The real dialogue capture must become visible.");
                Assert.That(capture.texture, Is.Not.Null);
                Assert.That(backdrop.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1).Within(.01f));

                var portrait = (Image)typeof(StoryDialogueView).GetField("_portrait", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(_view);
                var body = (TextMeshProUGUI)typeof(StoryDialogueView).GetField("_body", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(_view);
                Assert.That(portrait.enabled, Is.True);
                Assert.That(portrait.transform.IsChildOf(backdrop), Is.False, "The portrait must remain outside the blurred layer.");
                Assert.That(body.transform.IsChildOf(backdrop), Is.False, "Dialogue text must remain outside the blurred layer.");

                var firstCapture = capture.texture;
                _view.SendMessage("OnApplicationPause", true);
                Assert.That(capture.texture, Is.Null, "Pausing must release the old capture.");
                _view.SendMessage("OnApplicationPause", false);
                deadline = Time.realtimeSinceStartup + 10;
                while ((!backdrop.gameObject.activeSelf || capture.texture == null) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(capture.texture, Is.Not.Null, "Resuming must capture the scene again.");
                Assert.That(capture.texture, Is.Not.SameAs(firstCapture));

                // Leave only the captured backdrop visible so foreground art cannot mask its orientation.
                _view.transform.Find("Dialogue Safe Area").gameObject.SetActive(false);
                backdrop.Find("Dialogue Backdrop Shade").gameObject.SetActive(false);
                background.SetActive(false);
                yield return null;
                yield return new WaitForEndOfFrame();
                after = ScreenCapture.CaptureScreenshotAsTexture();
                Assert.That(after, Is.Not.Null);
                Assert.That(after.width, Is.EqualTo(before.width));
                Assert.That(after.height, Is.EqualTo(before.height));
                TestContext.WriteLine("Graphics API: " + SystemInfo.graphicsDeviceType + "; UV starts at top: " + SystemInfo.graphicsUVStartsAtTop);
                var samples = new Color[4];
                for (int i = 0; i < samples.Length; i++)
                    samples[i] = before.GetPixel((int)(before.width * (i % 2 == 0 ? .25f : .75f)),
                        (int)(before.height * (i < 2 ? .25f : .75f)));
                for (int i = 0; i < samples.Length; i++)
                {
                    Color actual = after.GetPixel((int)(after.width * (i % 2 == 0 ? .25f : .75f)),
                        (int)(after.height * (i < 2 ? .25f : .75f)));
                    TestContext.WriteLine("quadrant " + i + " actual=" + actual + " expected=" + samples[i]);
                    float same = ColorDistance(actual, samples[i]);
                    for (int other = 0; other < samples.Length; other++)
                        if (other != i)
                        {
                            Assert.That(ColorDistance(samples[i], samples[other]), Is.GreaterThan(.25f), "The baseline quadrants must be distinguishable.");
                            Assert.That(same, Is.LessThan(ColorDistance(actual, samples[other])), "Backdrop quadrant " + i + " must retain its screen position.");
                        }
                    Assert.That(same, Is.LessThan(.25f), "Backdrop quadrant " + i + " must match the captured scene.");
                }
                _view.Close();
                Assert.That(capture.texture, Is.Null);
            }
            finally
            {
                if (before != null) Object.Destroy(before);
                if (after != null) Object.Destroy(after);
                Object.Destroy(background);
            }
        }

        private static float ColorDistance(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        [UnityTest] public IEnumerator OneTapRevealsAndASecondTapChangesSpeakerWithoutDuplicateCompletion()
        {
            int completed = 0;
            _view.Open(new[] { Line("Lira", "Welcome along the long lantern road, {player}."), Line("Mira", "The tide remembers your promise.") }, () => { completed++; return true; }, "Aelia");
            yield return Ready(); Assert.That(_view.IsTyping, Is.True);
            _view.Advance(); _view.Advance();
            Assert.That(_view.IsTyping, Is.False); Assert.That(_view.LineIndex, Is.Zero); Assert.That(completed, Is.Zero);
            yield return Ready(); _view.Advance(); _view.Advance(); Assert.That(_view.LineIndex, Is.EqualTo(1));
            Assert.That(_view.GetComponentsInChildren<UnityEngine.UI.Text>().Single(t => t.name == "Speaker Name").text, Is.EqualTo("Mira"));
            yield return Ready(); _view.Advance(); yield return Ready(); _view.Advance(); _view.Advance();
            Assert.That(completed, Is.EqualTo(1)); Assert.That(_view.IsOpen, Is.False);
        }

        [UnityTest] public IEnumerator LongRichTextPagesNeverCommitUntilEveryPageHasBeenAcknowledged()
        {
            int completed = 0; string text = "<b>The keeper's account</b> " + string.Concat(Enumerable.Repeat("A lantern waits beside the bridge, and every promise has a name. ", 35));
            _view.Open(new[] { Line("Lira", text) }, () => { completed++; return true; });
            Assert.That(_view.PageCount, Is.GreaterThan(1)); int pages = _view.PageCount;
            for (int i = 0; i < pages; i++)
            {
                Assert.That(_view.PageIndex, Is.EqualTo(i)); Assert.That(completed, Is.Zero);
                yield return Ready(); _view.Advance(); Assert.That(_view.PageIndex, Is.EqualTo(i));
                yield return Ready(); _view.Advance();
            }
            Assert.That(completed, Is.EqualTo(1)); Assert.That(_view.CurrentText, Is.EqualTo(text));
        }

        [UnityTest] public IEnumerator FailedCompletionRetriesAndDisableNeverAcknowledgesTheConversation()
        {
            int attempts = 0; bool writable = false;
            var lines = new[] { Line("Mira", "Carry this light.") };
            bool Complete() { attempts++; if (!writable) _view.ShowError("Save failed; retry."); return writable; }
            _view.Open(lines, Complete);
            _view.gameObject.SetActive(false); yield return null; Assert.That(attempts, Is.Zero);
            Assert.That(_view.CoversInput, Is.False); _view.gameObject.SetActive(true); _view.Open(lines, Complete);
            yield return Ready(); _view.Advance(); yield return Ready(); _view.Advance();
            Assert.That(attempts, Is.EqualTo(1)); Assert.That(_view.IsOpen, Is.True);
            writable = true; yield return Ready(); _view.Advance(); _view.Advance();
            Assert.That(attempts, Is.EqualTo(2)); Assert.That(_view.IsOpen, Is.False);
        }

        [UnityTest] public IEnumerator DisablingThePresenterReleasesItsGameplayGateWithoutCommitting()
        {
            int completed = 0;
            _view.Open(new[] { Line("Lira", "An unfinished promise.") }, () => { completed++; return true; });
            _view.enabled = false; yield return null;
            Assert.That(_view.IsOpen, Is.False); Assert.That(_view.CoversInput, Is.False); Assert.That(completed, Is.Zero);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Not.EqualTo(_view.gameObject));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width * .5f, Screen.height * .5f) }, hits);
            Assert.That(hits.Any(h => h.gameObject.GetComponentInParent<StoryDialogueView>() == _view), Is.False);
        }

        [UnityTest] public IEnumerator MultitouchAndSubmitInOneFrameCannotSkipALine()
        {
            _view.Open(new[] { Line("Lira", "One promise."), Line("Mira", "A second promise.") }, null);
            yield return Ready();
            var primary = new PointerEventData(EventSystem.current) { pointerId = 1, button = PointerEventData.InputButton.Left };
            var secondary = new PointerEventData(EventSystem.current) { pointerId = 2, button = PointerEventData.InputButton.Left };
            _view.OnPointerDown(primary); _view.OnPointerDown(secondary); _view.OnPointerClick(secondary);
            Assert.That(_view.IsTyping, Is.True);
            _view.OnPointerClick(primary); _view.OnSubmit(new BaseEventData(EventSystem.current));
            Assert.That(_view.LineIndex, Is.Zero); Assert.That(_view.IsTyping, Is.False);
        }

        [UnityTest] public IEnumerator EveryScreenRegionRoutesToTheSameDialogueGestureTarget()
        {
            _view.Open(new[] { Line("Lira", "The whole screen can advance our conversation.") }, null);
            Assert.That(_view.GetComponent<Canvas>().renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            yield return null; Canvas.ForceUpdateCanvases();
            foreach (var point in new[] { new Vector2(.05f, .05f), new Vector2(.95f, .05f), new Vector2(.05f, .95f), new Vector2(.95f, .95f), new Vector2(.5f, .5f) })
            {
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = new Vector2(point.x * Screen.width, point.y * Screen.height) }, hits);
                Assert.That(hits, Is.Not.Empty);
                Assert.That(hits[0].gameObject.GetComponentInParent<StoryDialogueView>(), Is.SameAs(_view));
            }
        }

        [UnityTest] public IEnumerator ExplicitCancelPreservesUnacknowledgedStoryAndTutorialCannotBeCancelled()
        {
            int completed = 0, cancelled = 0;
            var lines = new[] { Line("Lira", "This promise can wait until you return.") };
            _view.Open(lines, () => { completed++; return true; }, cancelled: () => cancelled++);
            _view.OnCancel(new BaseEventData(EventSystem.current));
            Assert.That(_view.IsOpen, Is.False); Assert.That(completed, Is.Zero); Assert.That(cancelled, Is.EqualTo(1));
            _view.Open(lines, () => { completed++; return true; });
            _view.OnCancel(new BaseEventData(EventSystem.current)); yield return null;
            Assert.That(_view.IsOpen, Is.True); Assert.That(completed, Is.Zero);
        }

        [UnityTest] public IEnumerator PausedAndUnfocusedViewsDoNotAcceptInputAndReducedMotionRevealsImmediately()
        {
            _view.Open(new[] { Line("Lira", "The road will wait while you are away.") }, null);
            var captureFade = _view.GetComponent<CanvasGroup>();
            _view.SendMessage("OnApplicationPause", true); Assert.That(captureFade.alpha, Is.EqualTo(1)); yield return Ready(); _view.Advance(); Assert.That(_view.IsTyping, Is.True);
            _view.SendMessage("OnApplicationPause", false); _view.SendMessage("OnApplicationFocus", false);
            Assert.That(captureFade.alpha, Is.EqualTo(1)); yield return Ready(); _view.Advance(); Assert.That(_view.IsTyping, Is.True);
            _view.SendMessage("OnApplicationFocus", true); AevarethUiPreferences.ReducedMotion = true; yield return null;
            Assert.That(_view.IsTyping, Is.False);
        }
    }
}
