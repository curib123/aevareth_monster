using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>Opt-in camera previews of the Journal Story tab (set AEVARETH_JOURNAL_CAPTURE_DIR). Camera evidence, not device evidence.</summary>
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator HomeJournalShowsTheCurrentClearpaneMilestoneAndItsKitReward()
        {
            System.IO.File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"currentMapId\":\"clearpane-terraces\",\"storyFlags\":[\"campaign-legacy-access:clearpane-terraces\"]}");
            yield return LoadScene(HomePath);
            string saved = System.IO.File.ReadAllText(WorldPath);
            yield return Click(FindButton("Realm Journal Button"));
            var journal = SceneComponent<AdventureJournalView>();
            Assert.That(journal.IsOpen, Is.True);
            yield return Click(ActiveCommerceButton("Journal Side Quest Tab"));
            var row = FindObject("CampaignObjective_clearpane-sparring-bond");
            Assert.That(row.activeInHierarchy, Is.True);
            var labels = row.GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
            Assert.That(labels, Does.Contain("Bond a Glissel and win the sparring match."));
            Assert.That(labels, Does.Contain("Earn Field Recovery Kit"));
            Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator HomeJournalShowsOriginMasteryProgressAndRecoveryKits()
        {
            var worlds = RealmAdventureCatalog.Load().Worlds;
            var origin = worlds.Single(world => world.IsEndless);
            string completions = string.Join(",", worlds.Where(world => !world.IsEndless)
                .Select(world => "\"" + world.Id + "/" + world.CampaignCompletionNodeId + "\""));
            File.WriteAllText(WorldPath, "{\"version\":22,\"currentMapId\":\"eclipse-eternum\"," +
                "\"scenarios\":{\"achievements\":[\"origin-champion/Assault\",\"origin-champion/Bulwark\"]}," +
                "\"completedNodes\":[" + completions + "]}");
            yield return LoadScene(HomePath);
            var worldSession = Aevareth.Core.AppRoot.Instance.World;
            Assert.That(worldSession.TryEnterWorld(origin), Is.True, worldSession.LastError);
            Assert.That(worldSession.IsPostgameAdventureActive, Is.True);
            Assert.That(worldSession.OriginChampionConditionsMastered, Is.EqualTo(2));
            string saved = File.ReadAllText(WorldPath);
            yield return Click(FindButton("Realm Journal Button"));
            yield return Click(ActiveCommerceButton("Journal Challenge Tab"));
            var row = FindObject("Origin Champion Mastery");
            Assert.That(row.activeInHierarchy, Is.True);
            var labels = row.GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
            Assert.That(labels, Does.Contain("Win under every Champion condition · 2/6"));
            Assert.That(labels, Does.Contain("Earn Field Recovery Kit ×2"));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
        }

        // Pointer input uses window coordinates, so the preview target is attached only while rendering.
        private static IEnumerator CaptureJournalCamera(Camera camera, Vector2Int size, string directory, string name)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D image = null;
            var previousActive = RenderTexture.active;
            try
            {
                Assert.That(target.Create(), Is.True);
                camera.targetTexture = target;
                yield return null; yield return null; yield return null;
                Canvas.ForceUpdateCanvases();
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                else RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                image = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                camera.targetTexture = null;
                if (image != null) Object.Destroy(image);
                target.Release(); Object.Destroy(target);
            }
            // Let every presenter re-fit to the window before the next pointer interaction.
            yield return null; yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private static string JournalWorldJson(IEnumerable<string> flags, IEnumerable<string> completed)
        {
            string Strings(IEnumerable<string> values) => string.Join(",", values.Select(value => "\"" + value + "\""));
            return "{\"version\":13,\"currentMapId\":\"verdant-reach\",\"completedNodes\":[" + Strings(completed) + "],\"storyFlags\":[" + Strings(flags) + "]}";
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator JournalStoryTabCameraPreviewsAreRecordedWhenRequested()
        {
            string directory = System.Environment.GetEnvironmentVariable("AEVARETH_JOURNAL_CAPTURE_DIR");
            if (string.IsNullOrEmpty(directory)) Assert.Ignore("Set AEVARETH_JOURNAL_CAPTURE_DIR to record the Journal camera previews.");
            Directory.CreateDirectory(directory);
            var size = new Vector2Int(1080, 1920);
            var catalog = RealmAdventureCatalog.Load();
            var quest = catalog.Quests.First(q => q.MapId == "verdant-reach" && !q.Optional && q.ActivityIds.Length > 1);
            var startedTale = new[] { AdventureFlags.Done(quest.ActivityIds[0]), AdventureFlags.Done(quest.ActivityIds[1]) };
            var lantern = new[] { "lanterns-heart-failing", "lanterns-sea-beacon", "lanterns-echo-pearl", "lanterns-hidden-root-open",
                "lanterns-root-spark", "lanterns-beacon-restored", "lanterns-homecoming", "sanctuary-epilogue" };
            var worlds = new[] { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights", "stormforge-reach",
                "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };
            var seeds = new[]
            {
                new { file = "01-journal-new-tale", flags = new string[0], completed = new string[0], scroll = new[] { 1f } },
                new { file = "02-journal-early-tale", flags = lantern.Take(4).Concat(startedTale).ToArray(), completed = new[] { "verdant-reach/guardian" }, scroll = new[] { 1f } },
                new { file = "03-journal-long-tale", flags = lantern.Concat(startedTale).Concat(new[] { "concord-homecoming", AdventureFlags.EpilogueDone }).ToArray(),
                    completed = worlds.Select(id => id + "/guardian").Concat(worlds.Skip(2).SelectMany(id => new[] { id + "/keeper", id + "/lorekeeper", id + "/sentinel", id + "/shrine" })).ToArray(),
                    scroll = new[] { 1f, .55f, 0f } }
            };
            foreach (var seed in seeds)
            {
                yield return DestroyAppRoots();
                File.WriteAllText(WorldPath, JournalWorldJson(seed.flags, seed.completed));
                yield return LoadScene(HomePath);
                yield return Click(ActiveCommerceButton("Realm Journal Button"));
                var view = SceneComponent<AdventureJournalView>();
                yield return WaitFor(() => view.IsOpen, "The Journal opens.");
                yield return new WaitForSecondsRealtime(.5f);
                var entries = view.GetComponentsInChildren<ScrollRect>().Single(s => s.name == "Journal Entries");
                for (int shot = 0; shot < seed.scroll.Length; shot++)
                {
                    entries.verticalNormalizedPosition = seed.scroll[shot];
                    yield return new WaitForSecondsRealtime(.25f);
                    yield return CaptureJournalCamera(Camera.main, size, directory, seed.file + "-" + (shot + 1));
                }
            }

            // A started tale opens its saved record, and the Side quests tab lists only what was started.
            yield return DestroyAppRoots();
            File.WriteAllText(WorldPath, JournalWorldJson(lantern.Take(4).Concat(startedTale), new[] { "verdant-reach/guardian" }));
            yield return LoadScene(HomePath);
            yield return Click(ActiveCommerceButton("Realm Journal Button"));
            var journal = SceneComponent<AdventureJournalView>();
            yield return WaitFor(() => journal.IsOpen, "The Journal opens.");
            // The tale list sits below the story pages, so the button is invoked directly instead of clicked on screen.
            journal.GetComponentsInChildren<Button>().Single(b => b.name == "JournalEvidence_" + quest.Id).onClick.Invoke();
            yield return new WaitForSecondsRealtime(.4f);
            yield return CaptureJournalCamera(Camera.main, size, directory, "04-journal-tale-details");
            journal.GetComponentsInChildren<Button>().Single(b => b.name == "Journal Evidence Back").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.3f);
            yield return Click(ActiveCommerceButton("Journal Side Quest Tab"));
            yield return new WaitForSecondsRealtime(.4f);
            yield return CaptureJournalCamera(Camera.main, size, directory, "05-journal-side-quests");
        }
    }
}
