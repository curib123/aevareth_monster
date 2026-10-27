using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Small metadata catalog. Audio is requested separately, only when a cue is needed.</summary>
    public sealed class GameMusicCatalog : IDisposable
    {
        public const string ResourcePath = "Aevareth/Audio/MusicCatalog";
        [Serializable] public sealed class Cue
        {
            public string id;
            public string resource;
            public bool loop;
            public float gain = 1f;
            public float durationSeconds;
            // BPM is MIDI quarter-note tempo; beatUnit is the meter denominator, including compound meters.
            public float bpm;
            public int beatsPerBar = 4;
            public int beatUnit = 4;
            public float transitionSeconds;
        }
        [Serializable] private sealed class Document { public Cue[] cues; }
        private readonly Dictionary<string, Cue> _cues = new Dictionary<string, Cue>(StringComparer.Ordinal);
        private readonly Dictionary<string, ResourceRequest> _requests = new Dictionary<string, ResourceRequest>(StringComparer.Ordinal);
        private readonly List<string> _release = new List<string>();
        public int Count => _cues.Count;
        public IEnumerable<Cue> Cues => _cues.Values;

        public static GameMusicCatalog Load()
        {
            var json = Resources.Load<TextAsset>(ResourcePath);
            return Parse(json != null ? json.text : null);
        }

        public static GameMusicCatalog Parse(string json)
        {
            var result = new GameMusicCatalog();
            if (string.IsNullOrWhiteSpace(json)) return result;
            Document document;
            try { document = JsonUtility.FromJson<Document>(json); }
            catch (ArgumentException) { return result; }
            foreach (var cue in document?.cues ?? Array.Empty<Cue>())
            {
                if (cue == null || string.IsNullOrWhiteSpace(cue.id) || string.IsNullOrWhiteSpace(cue.resource) ||
                    !cue.resource.StartsWith("Aevareth/Audio/Music/", StringComparison.Ordinal) ||
                    result._cues.ContainsKey(cue.id)) continue;
                cue.gain = float.IsNaN(cue.gain) || float.IsInfinity(cue.gain) ? 1f : Mathf.Clamp01(cue.gain);
                cue.bpm = float.IsNaN(cue.bpm) || float.IsInfinity(cue.bpm) || cue.bpm <= 0f ? 0f : Mathf.Clamp(cue.bpm, 20f, 300f);
                cue.beatsPerBar = Mathf.Clamp(cue.beatsPerBar <= 0 ? 4 : cue.beatsPerBar, 1, 12);
                if (cue.beatUnit != 2 && cue.beatUnit != 4 && cue.beatUnit != 8 && cue.beatUnit != 16) cue.beatUnit = 4;
                cue.transitionSeconds = float.IsNaN(cue.transitionSeconds) || float.IsInfinity(cue.transitionSeconds) || cue.transitionSeconds <= 0f
                    ? 0f : Mathf.Clamp(cue.transitionSeconds, .3f, 2f);
                result._cues.Add(cue.id, cue);
            }
            return result;
        }

        public Cue Find(string id) => id != null && _cues.TryGetValue(id, out var cue) ? cue : null;

        public ResourceRequest LoadAsync(string id)
        {
            var cue = Find(id);
            if (cue == null) return null;
            if (!_requests.TryGetValue(id, out var request))
            {
                request = Resources.LoadAsync<AudioClip>(cue.resource);
                _requests.Add(id, request);
            }
            return request;
        }

        /// <summary>Keep only the two current voices and the latest request; never retain the full soundtrack.</summary>
        public void ReleaseUnused(AudioClip first, AudioClip second, string pendingId = null)
        {
            _release.Clear();
            foreach (var item in _requests)
            {
                if (!item.Value.isDone || item.Key == pendingId) continue;
                var clip = item.Value.asset as AudioClip;
                if (clip != null && (clip == first || clip == second)) continue;
                if (clip != null) Resources.UnloadAsset(clip);
                _release.Add(item.Key);
            }
            foreach (string id in _release) _requests.Remove(id);
        }

        public void Dispose()
        {
            ReleaseAll();
        }

        /// <summary>Disabled owners release in-flight assets when they finish, unless reacquired after enable.</summary>
        public void ReleaseAll()
        {
            foreach (var item in _requests)
            {
                var request = item.Value;
                if (request.isDone)
                { if (request.asset != null) Resources.UnloadAsset(request.asset); }
                else
                {
                    var abandoned = request;
                    string id = item.Key;
                    abandoned.completed += _ =>
                    {
                        if (!_requests.ContainsKey(id) && abandoned.asset != null)
                            Resources.UnloadAsset(abandoned.asset);
                    };
                }
            }
            _requests.Clear();
        }
    }
}
