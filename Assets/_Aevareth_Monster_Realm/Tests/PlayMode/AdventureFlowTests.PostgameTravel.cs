using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using Unity.Profiling;
#endif

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator OriginAtlasEntersEndlessVisitsEveryWorldAndReturnsToCampaign()
        {
            var worlds = RealmAdventureCatalog.Load().Worlds;
            Assert.That(worlds, Has.Length.EqualTo(25));
            Assert.That(worlds.Select(world => world.Id), Is.Unique);
            var origin = worlds.Single(world => world.IsEndless);
            var campaignWorld = worlds.Single(world => world.Id == "eclipse-eternum");
            var remoteWorld = worlds.Single(world => world.Id == "verdant-reach");
            const string campaignLanding = "passage-next-landing";
            const string remoteCampaignLanding = "world-passage";
            string completions = string.Join(",", worlds.Where(world => !world.IsEndless)
                .Select(world => "\"" + world.Id + "/" + world.CampaignCompletionNodeId + "\""));
            File.WriteAllText(WorldPath, "{\"version\":22,\"currentMapId\":\"" + campaignWorld.Id +
                "\",\"completedNodes\":[" + completions + "],\"currentNodes\":[{\"mapId\":\"" + campaignWorld.Id +
                "\",\"nodeId\":\"" + campaignLanding + "\"},{\"mapId\":\"" + remoteWorld.Id +
                "\",\"nodeId\":\"" + remoteCampaignLanding + "\"}]}");

#if UNITY_EDITOR
            using var hostProfile = AtlasWarmCourseProfile.Open();
#endif
            yield return OpenMap();
            var screen = CurrentMapScreen();
            var session = AppRoot.Instance.World;
            Assert.That(session.IsPostgameAdventureAvailable, Is.True);
            Assert.That(session.IsPostgameAdventureActive, Is.False);
            AssertPassageLanding(ActiveCampaignCourse(), campaignWorld, campaignLanding);

            screen.ShowWorldMap();
            var atlas = SceneComponent<WorldSelectionView>();
            atlas.FocusRealm(origin);
            atlas.RestoreFocus(origin);
            var originMarker = FindButton("WorldNode_" + origin.Id);
            yield return WaitForAtlasNodePointer(originMarker);
            yield return Click(originMarker);
            Assert.That(atlas.InspectedMap, Is.SameAs(origin));
            Assert.That(screen.IsSelectingWorld || session.IsPostgameAdventureActive, Is.False,
                "Inspecting Origin leaves the campaign active until the player chooses the mode.");
            var action = FindButton("WorldSelectionExploreButton");
            Assert.That(action.GetComponentInChildren<Text>(true).text, Is.EqualTo("Enter Endless Adventure"));
#if UNITY_EDITOR
            double originDeparture = Time.realtimeSinceStartupAsDouble;
#endif
            yield return Click(action);
            yield return WaitFor(() => screen.IsPlatformerOpen && screen.CurrentMap == origin && !screen.IsSelectingWorld,
                "The explicit Atlas action enters Origin's authored course.", 90f);
            Assert.That(session.IsPostgameAdventureActive, Is.True);
            var originCourse = ActiveCampaignCourse();
            yield return SkipAdventureCinematic("first-visit-" + origin.Id);
            yield return AcknowledgeAdventureGuide("endless-welcome", "Origin reconnects");
            AssertPassageLanding(originCourse, origin, "arrival", firstEntry: true);
            yield return WaitFor(() => originCourse.GetComponentInChildren<PlatformerMotor>().Grounded,
                "The Origin entry supports the player.");
#if UNITY_EDITOR
            RecordEndlessAtlasArrival(origin.Id, originDeparture);
            if (hostProfile != null) yield return hostProfile.SampleCourse(origin.Id);
#endif
            int runSeed = session.Progress.Endless.RunSeed;
            int depth = session.Progress.Endless.Depth;

            var visited = new HashSet<PlatformerAdventureView> { originCourse };
            var previous = originCourse;
            foreach (var destination in worlds.Where(world => !world.IsEndless))
            {
#if UNITY_EDITOR
                double departure = Time.realtimeSinceStartupAsDouble;
#endif
                yield return ChooseCampaignDestination(previous, "Adventure");
                if (destination == remoteWorld)
                {
                    yield return AcknowledgeAdventureGuide("endless-atlas", "Adventure Atlas");
                    atlas.FocusRealm(destination);
                    var verdantMarker = FindButton("WorldNode_" + destination.Id);
                    yield return WaitForAtlasNodePointer(verdantMarker);
                    yield return Click(verdantMarker);
                    Assert.That(atlas.InspectedMap, Is.SameAs(remoteWorld),
                        "Tapping the settled Verdant marker must select its preview.");
                    Assert.That(screen.CurrentMap, Is.SameAs(origin));
                    Assert.That(screen.IsSelectingWorld, Is.False);
                    string saved = File.ReadAllText(WorldPath);
                    var filter = FindButton("Atlas Activity Filter");
                    Assert.That(filter.GetComponentInChildren<Text>(true).text, Is.EqualTo("Activities"));
                    Assert.That(FindText("WorldStatus").text, Does.Contain($"Endless {depth + 1}").And.Contain("Lv. "));
                    Assert.That(FindText("World Discovery Count").text, Does.Contain("Families"));
                    yield return Click(filter);
                    Assert.That(atlas.InspectedMap, Is.SameAs(remoteWorld));
                    Assert.That(FindText("World Discovery Count").text, Does.Contain("Wild sites"));
                    yield return Click(filter);
                    Assert.That(FindText("World Discovery Count").text, Does.Contain("Trainers"));
                    yield return Click(filter);
                    Assert.That(FindText("World Discovery Count").text, Does.Contain("unopened"));
                    yield return Click(filter);
                    Assert.That(FindText("World Discovery Count").text, Does.Contain("Families"));
                    Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved), "Preview filters must never alter saved travel or rewards.");
                }
                yield return EnterWorld(destination.Id);
                var course = ActiveCampaignCourse();
                Assert.That(visited.Add(course), Is.True, destination.Id + " opens its own authored course.");
                Assert.That(previous.gameObject.activeInHierarchy, Is.False, destination.Id);
                Assert.That(session.IsPostgameAdventureActive, Is.True, destination.Id);
                Assert.That(session.Progress.Endless.RunSeed, Is.EqualTo(runSeed), destination.Id);
                Assert.That(session.Progress.Endless.Depth, Is.EqualTo(depth), destination.Id);
                // Verdant's saved scene uses the nearby checkpoint for Atlas arrivals.
                // Its boundary entry is reserved for travel through a passage.
                AssertPassageLanding(course, destination, "arrival", firstEntry: destination != remoteWorld);
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                yield return WaitFor(() => motor.Grounded, destination.Id + " supports the player at its arrival.");
#if UNITY_EDITOR
                RecordEndlessAtlasArrival(destination.Id, departure);
                if (hostProfile != null) yield return hostProfile.SampleCourse(destination.Id);
#endif
                previous = course;
            }
            Assert.That(visited.Count, Is.EqualTo(worlds.Length));
            Assert.That(session.Progress.GetCampaignCheckpointId(remoteWorld.Id), Is.EqualTo(remoteCampaignLanding));

            var resumed = new WorldSession(WorldPath);
            Assert.That(resumed.IsPostgameAdventureActive, Is.True, resumed.LastError);
            foreach (var world in worlds)
                Assert.That(resumed.Progress.GetCurrentNodeId(world.Id), Is.EqualTo("arrival"), world.Id + " saves its endless checkpoint.");

            screen.ShowWorldMap();
            yield return EnterWorld(origin.Id);
            var reopenedOrigin = ActiveCampaignCourse();
            Assert.That(originCourse == null, Is.True, "The Origin course should have been released during the Atlas loop.");
            AssertCampaignCourseBindings(reopenedOrigin, origin);
            AssertPassageLanding(reopenedOrigin, origin, "arrival", firstEntry: true);
            Assert.That(session.Progress.Endless.RunSeed, Is.EqualTo(runSeed));
            Assert.That(session.Progress.Endless.Depth, Is.EqualTo(depth));

            screen.ShowWorldMap();
            Assert.That(FindButton("WorldSelectionExploreButton").GetComponentInChildren<Text>(true).text, Is.EqualTo("Resume Origin"));
            var returnAction = FindButton("Atlas Activity Filter");
            Assert.That(returnAction.GetComponentInChildren<Text>(true).text, Is.EqualTo("Return to Campaign"));
            yield return Click(returnAction);
            yield return WaitFor(() => screen.IsPlatformerOpen && screen.CurrentMap == campaignWorld && !screen.IsSelectingWorld,
                "Leaving Endless restores the campaign's saved course.", 90f);
            Assert.That(session.IsPostgameAdventureActive, Is.False);
            AssertPassageLanding(ActiveCampaignCourse(), campaignWorld, campaignLanding);

            var reopened = new WorldSession(WorldPath);
            Assert.That(reopened.IsPostgameAdventureActive, Is.False);
            Assert.That(reopened.CampaignCompleted, Is.True);
            Assert.That(reopened.Progress.GetCurrentNodeId(remoteWorld.Id), Is.EqualTo(remoteCampaignLanding));
            Assert.That(reopened.Progress.Endless.RunSeed, Is.EqualTo(runSeed));
            Assert.That(reopened.Progress.Endless.Depth, Is.EqualTo(depth));
            Assert.That(reopened.Progress.HasStoryFlag("adventure-presentation/endless-welcome"), Is.True);
            Assert.That(reopened.Progress.HasStoryFlag("adventure-presentation/endless-atlas"), Is.True);
#if UNITY_EDITOR
            hostProfile?.Write();
#endif
        }

        private IEnumerator AcknowledgeAdventureGuide(string receipt, string text)
        {
            yield return WaitFor(() => Object.FindAnyObjectByType<StoryDialogueView>()?.HasSkipAction == true,
                "The contextual guide should appear for " + receipt);
            Assert.That(SceneComponent<StoryDialogueView>().CurrentText, Does.Contain(text));
            yield return Click(FindButton("Tutorial Skip"));
            yield return WaitFor(() => AppRoot.Instance.World.Progress.HasStoryFlag("adventure-presentation/" + receipt),
                "Skipping records the presentation without changing the journey.");
            yield return null;
        }

#if UNITY_EDITOR
        private static void RecordEndlessAtlasArrival(string worldId, double departure)
        {
            TestContext.WriteLine($"ENDLESS_ATLAS_ARRIVAL world={worldId} " +
                $"editorSeconds={Time.realtimeSinceStartupAsDouble - departure:F3} " +
                $"unityAllocatedBytes={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()}");
        }

        private sealed class AtlasWarmCourseProfile : System.IDisposable
        {
            private const double SettleSeconds = .5;
            private const double SampleSeconds = 1.0;

            private struct Frame
            {
                public string World;
                public float Milliseconds;
                public long GcBytes, DrawCalls, UnityAllocatedBytes;
            }

            private readonly string _path;
            private readonly Frame[] _frames = new Frame[65_536];
            private ProfilerRecorder _gcBytes, _drawCalls;
            private int _count, _dropped;

            private AtlasWarmCourseProfile(string path)
            {
                _path = path;
                _gcBytes = StartCounter(ProfilerCategory.Memory, "GC Allocated In Frame");
                _drawCalls = StartCounter(ProfilerCategory.Render, "Draw Calls Count");
            }

            public static AtlasWarmCourseProfile Open()
            {
                string directory = System.Environment.GetEnvironmentVariable("AEVARETH_ATLAS_HOST_PROFILE_DIR");
                if (string.IsNullOrWhiteSpace(directory)) return null;
                ValidationSession.RequireSafeStorage();
                Assert.That(JourneySavePaths.IsTestSession, Is.True);
                Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(UnityEngine.Rendering.GraphicsDeviceType.Null));
                directory = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
                Assert.That((directory + Path.DirectorySeparatorChar).StartsWith(assets, System.StringComparison.OrdinalIgnoreCase),
                    Is.False, "Host profiling output must stay outside Assets.");
                string session = System.Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
                Directory.CreateDirectory(directory);
                return new AtlasWarmCourseProfile(Path.Combine(directory, "atlas-warm-" + session + ".tsv"));
            }

            public IEnumerator SampleCourse(string worldId)
            {
                double settlingUntil = Time.realtimeSinceStartupAsDouble + SettleSeconds;
                while (Time.realtimeSinceStartupAsDouble < settlingUntil) yield return null;

                double stop = Time.realtimeSinceStartupAsDouble + SampleSeconds;
                do
                {
                    yield return null;
                    if (_count == _frames.Length)
                    {
                        _dropped++;
                        continue;
                    }
                    _frames[_count++] = new Frame
                    {
                        World = worldId,
                        Milliseconds = Time.unscaledDeltaTime * 1000f,
                        GcBytes = _gcBytes.Valid && _gcBytes.Count > 0 ? _gcBytes.LastValue : -1,
                        DrawCalls = _drawCalls.Valid && _drawCalls.Count > 0 ? _drawCalls.LastValue : -1,
                        UnityAllocatedBytes = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()
                    };
                }
                while (Time.realtimeSinceStartupAsDouble < stop);
            }

            public void Write()
            {
                using var writer = new StreamWriter(new FileStream(_path, FileMode.CreateNew, FileAccess.Write));
                writer.WriteLine(System.FormattableString.Invariant(
                    $"meta\tUnity {Application.unityVersion}\t{SystemInfo.graphicsDeviceType}\t{Screen.width}\t{Screen.height}\tQuality={QualitySettings.GetQualityLevel()}\tVsync={QualitySettings.vSyncCount}\tTargetFps={Application.targetFrameRate}\tSettleSeconds={SettleSeconds:F1}\tSampleSeconds={SampleSeconds:F1}\tDropped={_dropped}"));
                writer.WriteLine("world\tframeMs\tgcBytes\tdrawCalls\tunityAllocatedBytes");
                for (int i = 0; i < _count; i++)
                {
                    var frame = _frames[i];
                    writer.WriteLine(System.FormattableString.Invariant(
                        $"{frame.World}\t{frame.Milliseconds:F3}\t{frame.GcBytes}\t{frame.DrawCalls}\t{frame.UnityAllocatedBytes}"));
                }

                TestContext.WriteLine($"ENDLESS_ATLAS_WARM_PROFILE frames={_count} dropped={_dropped} path={_path}");
            }

            public void Dispose()
            {
                if (_gcBytes.Valid) _gcBytes.Dispose();
                if (_drawCalls.Valid) _drawCalls.Dispose();
            }

            private static ProfilerRecorder StartCounter(ProfilerCategory category, string name)
            {
                try { return ProfilerRecorder.StartNew(category, name); }
                catch (System.ArgumentException) { return default; }
                catch (System.InvalidOperationException) { return default; }
            }
        }
#endif
    }
}
