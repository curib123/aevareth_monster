#if UNITY_EDITOR || AEVARETH_ADVENTURE_PROFILE
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Aevareth.Adventure;
using Unity.Profiling;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Aevareth.Core
{
    // Included only in explicitly profiled Android playtests. A labeled launch opts one session in.
    internal static class AdventurePlaytestProfile
    {
        private struct Frame
        {
            public double Time, Cpu, Gpu;
            public float Delta;
            public long Allocated, Draws;
        }

        private struct Mark
        {
            public double Time, Duration;
            public string Event, World, Location;
            public long Coins, Experience, UnityAllocatedBytes;
        }

        private static Frame[] frames;
        private static Mark[] marks;
        private static readonly FrameTiming[] timing = new FrameTiming[1];
        private static ProfilerRecorder allocated, draws;
        private static int frameCount, markCount, lostFrames, lostMarks;
        private static long origin;
        private static ulong lastFrame;
        private static string destination;
        public static double Now => frames == null ? 0 : (Stopwatch.GetTimestamp() - origin) * (1000d / Stopwatch.Frequency);

        internal static void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR && AEVARETH_ADVENTURE_PROFILE
            if (frames != null || Application.identifier != "com.aevareth.monster.adventure.test") return;
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            var tag = intent.Call<string>("getStringExtra", "aevarethProfile");
            if (string.IsNullOrEmpty(tag) || tag.Length > 48) return;
            foreach (char c in tag)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_')) return;
            destination = Path.Combine(Application.persistentDataPath, "adventure-profile-" + tag + ".tsv");
            if (File.Exists(destination) || File.Exists(destination + ".tmp")) return;
            frames = new Frame[108000];
            marks = new Mark[4096];
            origin = Stopwatch.GetTimestamp();
            frameCount = markCount = lostFrames = lostMarks = 0;
            lastFrame = 0;
            allocated = OpenCounter(ProfilerCategory.Memory, "GC Allocated In Frame");
            draws = OpenCounter(ProfilerCategory.Render, "Draw Calls Count");
#endif
        }

        private static ProfilerRecorder OpenCounter(ProfilerCategory category, string name)
        {
            try { return ProfilerRecorder.StartNew(category, name); }
            catch (ArgumentException) { return default; }
            catch (InvalidOperationException) { return default; }
        }

        internal static void FrameTick()
        {
            if (frames == null) return;
            if (frameCount == 2) GC.KeepAlive(new byte[65536]); // Calibrate the GC counter once before the measured steady route.
            FrameTimingManager.CaptureFrameTimings();
            if (frameCount == frames.Length) { lostFrames++; return; }
            double cpu = -1, gpu = -1;
            if (FrameTimingManager.GetLatestTimings(1, timing) == 1 && timing[0].frameStartTimestamp != lastFrame)
            {
                lastFrame = timing[0].frameStartTimestamp;
                if (timing[0].cpuFrameTime > 0) cpu = timing[0].cpuFrameTime;
                if (timing[0].gpuFrameTime > 0) gpu = timing[0].gpuFrameTime;
            }
            frames[frameCount++] = new Frame
            {
                Time = Now, Cpu = cpu, Gpu = gpu, Delta = Time.unscaledDeltaTime * 1000f,
                Allocated = allocated.Valid && allocated.Count > 0 ? allocated.LastValue : -1,
                Draws = draws.Valid && draws.Count > 0 ? draws.LastValue : -1
            };
        }

        internal static void Record(string kind, string location, double since, WorldProgress progress = null)
        {
            if (marks == null) return;
            if (markCount == marks.Length) { lostMarks++; return; }
            double time = Now;
            long xp = -1;
            if (progress != null)
            {
                xp = 0;
                foreach (var entry in progress.MonsterExperience) xp += entry.Value;
            }
            marks[markCount++] = new Mark
            {
                Event = kind, World = progress?.CurrentMapId, Location = location, Time = time,
                Duration = since > 0 ? time - since : -1, Coins = progress?.Coins ?? -1, Experience = xp,
                UnityAllocatedBytes = kind == "course" || kind == "course-before-lira" ? UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() : -1
            };
        }

        internal static void Finish()
        {
            if (frames == null) return;
            var recordedFrames = frames; frames = null;
            var recordedMarks = marks; marks = null;
            if (allocated.Valid) allocated.Dispose();
            if (draws.Valid) draws.Dispose();
            string metadata = FormattableString.Invariant($"meta\t{Application.version}\t{Screen.width}\t{Screen.height}\t{QualitySettings.GetQualityLevel()}\t{SystemInfo.graphicsDeviceType}\t{lostFrames}\t{lostMarks}\t{Application.targetFrameRate}\t{Screen.currentResolution.refreshRateRatio.value:F2}");
            int sampledFrames = frameCount, sampledMarks = markCount;
            string path = destination;
            _ = Task.Run(() => WriteCapture(path, metadata, recordedFrames, sampledFrames, recordedMarks, sampledMarks));
        }

        private static void WriteCapture(string path, string metadata, Frame[] recordedFrames, int sampledFrames, Mark[] recordedMarks, int sampledMarks)
        {
            try
            {
                // Write only once, after active gameplay has paused. Readers see only a complete renamed file.
                using (var file = new StreamWriter(new FileStream(path + ".tmp", FileMode.CreateNew, FileAccess.Write, FileShare.None), new UTF8Encoding(false)))
                {
                    file.WriteLine(metadata);
                    for (int i = 0; i < sampledFrames; i++)
                    {
                        var f = recordedFrames[i];
                        file.WriteLine(FormattableString.Invariant($"frame\t{f.Time:F3}\t{f.Delta:F3}\t{f.Cpu:F3}\t{f.Gpu:F3}\t{f.Allocated}\t{f.Draws}"));
                    }
                    for (int i = 0; i < sampledMarks; i++)
                    {
                        var m = recordedMarks[i];
                        file.WriteLine(FormattableString.Invariant($"mark\t{m.Time:F3}\t{m.Event}\t{m.World}\t{m.Location}\t{m.Duration:F3}\t{m.Coins}\t{m.Experience}\t{m.UnityAllocatedBytes}"));
                    }
                }
                File.Move(path + ".tmp", path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not finish the adventure playtest profile: " + e.Message);
            }
        }
    }
}
#endif
