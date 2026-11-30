using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Aevareth.Core.Advertising
{
    [Serializable] public sealed class AdMetric
    {
        public string Event, Placement, Variant;
        public bool Mock;
        public int Count;
        public double Value;
    }
    [Serializable] public sealed class AdAnalyticsSnapshot
    {
        public int Version = 1, Sessions;
        public double ActiveSeconds;
        public List<AdMetric> Metrics = new List<AdMetric>();
        public List<string> Recent = new List<string>();
        public List<long> ActiveDays = new List<long>();
    }
    /// <summary>Local aggregate counts only: no user/device IDs, ad IDs, network payloads, secrets or revenue guesses.</summary>
    public sealed class AdAnalyticsService
    {
        public AdAnalyticsSnapshot Snapshot { get; }
        private readonly bool _enabled;
        private readonly string _variant;
        public AdAnalyticsService(AdsConfiguration config, AdAnalyticsSnapshot state = null)
        { _enabled = config.LocalAnalytics; _variant = config.ExperimentVariant; Snapshot = state ?? new AdAnalyticsSnapshot(); }
        public void Begin(long day)
        {
            if (!_enabled) return;
            Snapshot.Sessions++;
            if (!Snapshot.ActiveDays.Contains(day)) Snapshot.ActiveDays.Add(day);
            while (Snapshot.ActiveDays.Count > 14) Snapshot.ActiveDays.RemoveAt(0);
        }
        public void Active(double seconds) { if (_enabled && seconds > 0) Snapshot.ActiveSeconds += seconds; }
        public void Record(string name, string placement, bool mock, double value = 1)
        {
            if (!_enabled) return;
            var metric = Snapshot.Metrics.Find(row => row.Event == name && row.Placement == placement && row.Mock == mock && row.Variant == _variant);
            if (metric == null)
            {
                if (Snapshot.Metrics.Count >= 256) return;
                metric = new AdMetric { Event = name, Placement = placement, Variant = _variant, Mock = mock };
                Snapshot.Metrics.Add(metric);
            }
            metric.Count++; metric.Value += value;
            Snapshot.Recent.Add((mock ? "MOCK " : "SDK ") + placement + ": " + name + (value == 1 ? "" : " " + value));
            if (Snapshot.Recent.Count > 32) Snapshot.Recent.RemoveAt(0);
        }
        public string Inspect()
        {
            double impressions = 0;
            foreach (var metric in Snapshot.Metrics) if (metric.Event == "impression") impressions += metric.Count;
            return "Variant: " + _variant + " | sessions " + Snapshot.Sessions + " | ads/session " +
                (Snapshot.Sessions == 0 ? 0 : impressions / Snapshot.Sessions).ToString("0.0") +
                " | mean active minutes " + (Snapshot.Sessions == 0 ? 0 : Snapshot.ActiveSeconds / Snapshot.Sessions / 60).ToString("0.0") +
                "\n" + string.Join("\n", Snapshot.Recent.GetRange(Math.Max(0, Snapshot.Recent.Count - 4), Math.Min(4, Snapshot.Recent.Count)));
        }
    }
    internal static class AdLocalStorage
    {
        public static T Read<T>(string path, out bool healthy) where T : class, new()
        {
            healthy = true;
            try
            {
                string source = File.Exists(path) ? path : path + ".tmp";
                if (!File.Exists(source)) return new T();
                if (new FileInfo(source).Length > 131072) { healthy = false; return new T(); }
                string json = File.ReadAllText(source);
                if (!System.Text.RegularExpressions.Regex.IsMatch(json, "\"Version\"\\s*:\\s*1(?:\\s*[,}])"))
                { healthy = false; return new T(); }
                var value = JsonUtility.FromJson<T>(json);
                if (value != null) return value;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException) { }
            healthy = false; return new T();
        }
        public static bool Write(string path, object value)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    using (var writer = new StreamWriter(stream, System.Text.Encoding.UTF8, 1024, true))
                    { writer.Write(JsonUtility.ToJson(value)); writer.Flush(); }
                    stream.Flush(true);
                }
                if (File.Exists(path)) JourneyFileReplacement.ReplaceExisting(temp, path); else File.Move(temp, path);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException) { return false; }
        }
    }
}
