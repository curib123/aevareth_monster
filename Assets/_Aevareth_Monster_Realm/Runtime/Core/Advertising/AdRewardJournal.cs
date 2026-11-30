using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.Core.Advertising
{
    /// <summary>A callback receipt is durably written before the world's atomic grant. Replays are idempotent.</summary>
    public sealed class AdRewardJournal
    {
        [Serializable] private sealed class Receipt { public string offerId, impressionId; }
        [Serializable] private sealed class ReceiptQueue { public List<Receipt> receipts; }
        private readonly string _path;
        private ReceiptQueue _pending;
        public bool HasPending => _pending?.receipts != null && _pending.receipts.Count > 0 || File.Exists(_path) || File.Exists(_path + ".tmp");
        public AdRewardJournal(string directory) { _path = Path.Combine(directory, "development-ad-reward.json"); }
        public bool Record(string offerId, string impressionId)
        {
            if (!AdsSafety.DevelopmentEnvironment || string.IsNullOrEmpty(offerId) || string.IsNullOrEmpty(impressionId)) return false;
            try
            {
                ReadPending();
                foreach (var receipt in _pending.receipts)
                    if (receipt.offerId == offerId && receipt.impressionId == impressionId) return WritePending();
                _pending.receipts.Add(new Receipt { offerId = offerId, impressionId = impressionId });
                return WritePending();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return false; }
        }
        private void ReadPending()
        {
            if (_pending != null) return;
            string source = File.Exists(_path) ? _path : _path + ".tmp";
            string json = File.Exists(source) ? File.ReadAllText(source) : null;
            // JsonUtility treats an explicit null list like an empty list on some Unity versions.
            if (json != null && !System.Text.RegularExpressions.Regex.IsMatch(json, "\"receipts\"\\s*:\\s*\\["))
                throw new ArgumentException("Invalid development reward receipt queue.");
            var pending = json != null ? JsonUtility.FromJson<ReceiptQueue>(json) : new ReceiptQueue { receipts = new List<Receipt>() };
            if (pending == null || pending.receipts == null) throw new ArgumentException("Invalid development reward receipt queue.");
            foreach (var receipt in pending.receipts)
                if (receipt == null || string.IsNullOrEmpty(receipt.offerId) || string.IsNullOrEmpty(receipt.impressionId))
                    throw new ArgumentException("Invalid development reward receipt.");
            // A malformed file remains untouched and retryable; never publish a partly validated queue.
            _pending = pending;
        }
        private bool WritePending()
        {
            if (_pending == null) return false;
            string temp = _path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    using (var writer = new StreamWriter(stream, System.Text.Encoding.UTF8, 1024, true))
                    { writer.Write(JsonUtility.ToJson(_pending)); writer.Flush(); }
                    stream.Flush(true);
                }
                if (File.Exists(_path)) JourneyFileReplacement.ReplaceExisting(temp, _path); else File.Move(temp, _path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }
        public bool Recover(WorldSession world)
        {
            // Missing offers are meaningful only after the current journey has loaded successfully.
            // Recovery-blocked and obsolete sessions expose no authority to discard verified receipts.
            if (!AdsSafety.DevelopmentEnvironment || world == null || !world.CanReadPersistedProgress) return false;
            try
            {
                if (_pending != null && !WritePending()) return false;
                if (!File.Exists(_path) && File.Exists(_path + ".tmp")) File.Move(_path + ".tmp", _path);
                if (!File.Exists(_path)) return true;
                ReadPending();
                bool stale = false;
                foreach (var receipt in _pending.receipts)
                {
                    if (receipt == null || string.IsNullOrEmpty(receipt.offerId) || string.IsNullOrEmpty(receipt.impressionId)) return false;
                    // A new/imported journey cannot receive an old journey's reward.
                    if (!world.HasDevelopmentAdOffer(receipt.offerId)) { stale = true; continue; }
                    if (!world.TryCommitVerifiedDevelopmentAd(receipt.offerId, receipt.impressionId)) return false;
                }
                if (stale) File.Move(_path, _path + ".stale-" + Guid.NewGuid().ToString("N")); else File.Delete(_path);
                _pending = null; return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return false; }
        }
    }
}
