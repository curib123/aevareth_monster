using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, NUnit.Framework.Timeout(600000)]
        public IEnumerator CaptureCodexPartyMotion()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_CODEX_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(output)) Assert.Ignore("Set AEVARETH_CODEX_CAPTURE_DIR for the Codex camera sequences.");
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null), "Codex motion capture requires a graphics device.");
            File.WriteAllText(WorldPath, "{\"version\":14,\"activeMonsterId\":\"flampio\",\"capturedMonsterIds\":[\"leafkit\",\"aquafin\",\"barkskip\",\"bramblekin\"]," +
                "\"equippedMonsterIds\":[\"flampio\",\"leafkit\",\"aquafin\"]}");
            yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));
            yield return Click(FindButton("Captured Equipped Monsters"));
            var view = SceneComponent<MonsterCodexView>();
            var canvas = view.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.worldCamera;
            var scaler = canvas.GetComponent<CanvasScaler>();
            float scale = canvas.scaleFactor;
            bool scalerEnabled = scaler.enabled;
            int previousRate = Time.captureFramerate;
            var oldTexture = camera.targetTexture;
            float oldAspect = camera.aspect;
            try
            {
                Time.captureFramerate = 30;
                scaler.enabled = false;
                foreach (var size in new[] {new Vector2Int(540, 960), new Vector2Int(660, 880)})
                {
                    var target = new RenderTexture(size.x,size.y,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    try
                    {
                        Assert.That(target.Create(), Is.True);
                        camera.targetTexture = target;
                        camera.aspect = (float)size.x / size.y;
                        canvas.scaleFactor = Mathf.Sqrt(size.x / scaler.referenceResolution.x * size.y / scaler.referenceResolution.y);
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        canvas.GetComponent<PortraitFrame>()?.ApplyLayout();
                        view.ApplyLayout();
                        var dir = Path.Combine(output, "motion", size.x + "x" + size.y);
                        Directory.CreateDirectory(dir);
                        var ghost = FindComponent<Image>("Party Journey 1");
                        var other = FindComponent<Image>("Party Journey 2");
                        Button Reserve(string id) => FindButton("CodexEntry_" + id).GetComponent<MonsterCodexCard>().PartyButton;
                        Button Slot(int slot, string action) => FindButton("Party Slot " + slot).transform.Find(action).GetComponent<Button>();
                        IEnumerator Travel(string name, Button action, bool exchange = false) =>
                            RecordCodexMotion(camera, target, dir, name, action, () => ghost.enabled && (!exchange || other.enabled),
                                () => ghost.rectTransform.localPosition);

                        yield return Travel("equip", Reserve("barkskip"));
                        Assert.That(AppRoot.Instance.World.Progress.EquippedMonsterIds, Does.Contain("barkskip"));
                        yield return Travel("unequip", Slot(4,"Unequip"));
                        Assert.That(AppRoot.Instance.World.Progress.EquippedMonsterIds, Does.Not.Contain("barkskip"));
                        yield return Travel("make-lead", Slot(2,"Make Lead"));
                        Assert.That(AppRoot.Instance.World.Progress.ActiveMonsterId, Is.EqualTo("leafkit"));
                        Reserve("barkskip").onClick.Invoke();
                        yield return WaitFor(() => !ghost.enabled, "The party is full and the previous transfer has settled.");
                        Reserve("bramblekin").onClick.Invoke();
                        FindButton("Replace Party Slot 4").onClick.Invoke();
                        yield return Travel("replace", FindButton("Confirm Party Replacement"), true);
                        Assert.That(AppRoot.Instance.World.Progress.EquippedMonsterIds, Does.Contain("bramblekin").And.Not.Contain("barkskip"));
                        Slot(4,"Unequip").onClick.Invoke();
                        yield return WaitFor(() => !ghost.enabled, "The fourth slot is clear.");
                        Slot(1,"Make Lead").onClick.Invoke();
                        yield return WaitFor(() => !ghost.enabled, "The first slot is the lead again.");

                        FindButton("Divine Monsters").onClick.Invoke();
                        view.LibraryRoot.GetComponentsInChildren<MonsterCodexCard>()[0].Button.onClick.Invoke();
                        FindButton("Monster Evolution Tab").onClick.Invoke();
                        yield return new WaitForSecondsRealtime(.3f);
                        var portrait = FindComponent<Image>("CodexMonsterArt").GetComponent<CanvasGroup>();
                        yield return RecordCodexMotion(camera, target, dir, "evolution", FindButton("CodexForm_2"),
                            () => portrait.alpha < 1f, () => Vector3.one * portrait.alpha);
                        view.BackToLibrary();
                        yield return WaitFor(() => !view.IsDetailOpen, "The evolution preview closes.");
                        FindButton("Captured Equipped Monsters").onClick.Invoke();
                        yield return null;
                    }
                    finally { camera.targetTexture = oldTexture; target.Release(); Object.Destroy(target); }
                }
            }
            finally
            {
                Time.captureFramerate = previousRate; camera.aspect = oldAspect;
                scaler.enabled = scalerEnabled; canvas.scaleFactor = scale;
                view.Close();
            }
        }

        private static IEnumerator RecordCodexMotion(Camera camera, RenderTexture target, string directory, string name,
            Button action, Func<bool> running, Func<Vector3> sample)
        {
            var frames = new List<Texture2D>();
            var samples = new List<Vector3>();
            // The previous recording's PNG writes made a long frame; let it pass so the motion starts on a normal one.
            yield return null;
            try
            {
                void Capture()
                {
                    Canvas.ForceUpdateCanvases();
                    if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                    else RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    var active = RenderTexture.active;
                    try
                    {
                        RenderTexture.active = target;
                        var image = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                        frames.Add(image);
                        image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                        image.Apply();
                    }
                    finally { RenderTexture.active = active; }
                }
                Capture();
                Assert.That(action.isActiveAndEnabled && action.IsInteractable(), Is.True, action.name);
                action.onClick.Invoke();
                Assert.That(running(), Is.True, name + " starts on the production action.");
                while (running() && frames.Count < 60)
                {
                    samples.Add(sample());
                    Capture();
                    yield return null;
                }
                Assert.That(running(), Is.False, name + " settles.");
                Capture();
                for (int i = 0; i < frames.Count; i++)
                    File.WriteAllBytes(Path.Combine(directory, name + "-" + i.ToString("00") + ".png"), frames[i].EncodeToPNG());
                Assert.That(samples.Distinct().Count(), Is.GreaterThan(1), name + " must record visible intermediate positions or opacity.");
            }
            finally { foreach (var frame in frames) Object.Destroy(frame); }
        }
    }
}
