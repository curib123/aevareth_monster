using System;
using System.IO;
using Aevareth.Adventure;
using Aevareth.Core.Advertising;
using UnityEngine;

internal static class Program
{
    private const string World = "{\"version\":15,\"coins\":10,\"commerceTransactions\":[{\"id\":\"ads-offer:unit\",\"operation\":\"0:15:\"}]}";
    private const string ValidReceipt = "{\"receipts\":[{\"offerId\":\"ads-offer:unit\",\"impressionId\":\"verified-impression\"}]}";
    private static int _assertions, _failed;

    private sealed class Fixture : IDisposable
    {
        internal readonly string DirectoryPath = Path.Combine(Path.GetTempPath(), "aevareth-ad-receipts-" + Guid.NewGuid().ToString("N"));
        internal string WorldPath => Path.Combine(DirectoryPath, "world-progress.json");
        internal string ReceiptPath => Path.Combine(DirectoryPath, "development-ad-reward.json");
        internal readonly AdRewardJournal Journal;
        internal Fixture()
        {
            Directory.CreateDirectory(DirectoryPath);
            File.WriteAllText(WorldPath, World);
            Journal = new AdRewardJournal(DirectoryPath);
        }
        public void Dispose() => Directory.Delete(DirectoryPath, true);
    }

    private static int Main(string[] args)
    {
        Resources.Root = Path.Combine(args.Length > 0 ? args[0] : Directory.GetCurrentDirectory(), "Assets/_Aevareth_Monster_Realm/Resources");
        Run("blocked journey preserves its verified receipt until recovery", BlockedJourney);
        Run("invalid world preserves receipt until a successful reload", InvalidWorld);
        Run("pending and obsolete session authority cannot discard receipts", SessionAuthority);
        Run("successfully loaded replacement and fresh journeys archive stale receipts", ValidReplacement);
        Run("malformed queues stay queryable and recover after repair", MalformedQueues);
        Run("duplicate receipts settle once and invalid new receipts are refused", DuplicateAndInvalid);
        Console.WriteLine($"Advertising receipts: {_assertions} assertions; {_failed} failed scenarios.");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action action)
    {
        try { action(); Console.WriteLine("PASS " + name); }
        catch (Exception exception) { _failed++; Console.Error.WriteLine("FAIL " + name + ": " + exception.Message); }
    }
    private static void Check(bool condition, string message)
    { _assertions++; if (!condition) throw new InvalidOperationException(message); }
    private static void Record(Fixture f) => Check(f.Journal.Record("ads-offer:unit", "verified-impression"), "Could not record a verified receipt.");
    private static void Preserved(Fixture f, string original)
    {
        Check(f.Journal.HasPending, "Pending receipt was cleared.");
        Check(File.ReadAllText(f.ReceiptPath) == original, "Unresolved recovery changed the receipt.");
        Check(Directory.GetFiles(f.DirectoryPath, "*.stale-*").Length == 0, "Receipt was incorrectly classified as stale.");
    }
    private static void Settle(Fixture f)
    {
        var loaded = new WorldSession(f.WorldPath);
        Check(loaded.CanReadPersistedProgress, "The fixture must reload a usable journey.");
        Check(f.Journal.Recover(loaded), "A valid recovered journey could not settle its reward.");
        Check(loaded.Progress.Coins == 25, "The verified reward was lost or duplicated.");
        Check(!f.Journal.HasPending, "A settled receipt remains pending.");
        Check(f.Journal.Recover(loaded) && loaded.Progress.Coins == 25, "Repeated recovery duplicated the reward.");
    }

    private static void BlockedJourney()
    {
        using (var f = new Fixture())
        {
            Record(f); string original = File.ReadAllText(f.ReceiptPath);
            var blocked = new WorldSession(f.WorldPath, () => DateTime.UtcNow, "Recovery pending", null);
            Check(!blocked.CanReadPersistedProgress && blocked.LoadedSaveVersion == 0, "Blocked world exposed saved progress.");
            Check(!f.Journal.Recover(blocked), "A blocked world must not settle or archive receipts.");
            Preserved(f, original); Settle(f);
        }
    }
    private static void InvalidWorld()
    {
        using (var f = new Fixture())
        {
            Record(f); string original = File.ReadAllText(f.ReceiptPath);
            File.WriteAllText(f.WorldPath, "{\"version\":0}");
            var failed = new WorldSession(f.WorldPath);
            Check(!failed.CanReadPersistedProgress && failed.LastError.Length > 0, "Invalid world unexpectedly loaded.");
            Check(!f.Journal.Recover(failed), "Failed loads cannot establish a replacement journey.");
            Preserved(f, original);
            File.WriteAllText(f.WorldPath, World); Settle(f);
        }
    }
    private static void SessionAuthority()
    {
        using (var f = new Fixture())
        {
            Record(f); string original = File.ReadAllText(f.ReceiptPath);
            bool pending = true;
            var session = new WorldSession(f.WorldPath, () => DateTime.UtcNow, null, () => pending ? "Recovery pending" : string.Empty);
            Check(!f.Journal.Recover(session), "A prepared journal must hold verified rewards.");
            Preserved(f, original);
            var obsolete = new WorldSession(Path.Combine(f.DirectoryPath, "absent-world.json"), () => DateTime.UtcNow, null, () => "Journey changed");
            Check(!f.Journal.Recover(obsolete), "An obsolete session must not archive the current journey's receipt.");
            Preserved(f, original);
            pending = false;
            Check(session.CanReadPersistedProgress && f.Journal.Recover(session), "A resolved current session stayed blocked.");
            Check(session.Progress.Coins == 25 && !f.Journal.HasPending, "The resolved reward did not settle exactly once.");
        }
    }
    private static void ValidReplacement()
    {
        foreach (bool fresh in new[] { false, true })
        using (var f = new Fixture())
        {
            Record(f);
            if (fresh) File.Delete(f.WorldPath); else File.WriteAllText(f.WorldPath, "{\"version\":27,\"coins\":7}");
            var replacement = new WorldSession(f.WorldPath);
            Check(replacement.CanReadPersistedProgress, "A valid fresh or replacement journey lacks read authority.");
            Check(f.Journal.Recover(replacement) && !f.Journal.HasPending, "A genuinely stale receipt did not leave the pending queue.");
            Check(replacement.Progress.Coins == (fresh ? 0 : 7), "A replacement journey received someone else's reward.");
            Check(Directory.GetFiles(f.DirectoryPath, "*.stale-*").Length == 1, "Stale receipt evidence was not retained.");
        }
    }
    private static void MalformedQueues()
    {
        foreach (string malformed in new[] { "null", "{\"receipts\":null}", "{\"receipts\":[null]}", "{\"receipts\":[{\"offerId\":\"\",\"impressionId\":\"proof\"}]}" })
        using (var f = new Fixture())
        {
            File.WriteAllText(f.ReceiptPath, malformed);
            Check(f.Journal.HasPending, "An invalid persisted queue must remain discoverable.");
            Check(!f.Journal.Record("ads-offer:unit", "new-proof"), "Record accepted a malformed existing queue.");
            Check(f.Journal.HasPending, "A malformed queue broke the pending query.");
            Check(!f.Journal.Recover(new WorldSession(f.WorldPath)), "Recovery accepted a malformed queue.");
            Check(File.ReadAllText(f.ReceiptPath) == malformed, "Validation overwrote the invalid receipt evidence.");
            File.WriteAllText(f.ReceiptPath, ValidReceipt);
            Settle(f);
        }
    }
    private static void DuplicateAndInvalid()
    {
        using (var f = new Fixture())
        {
            Check(!f.Journal.Record(null, "proof") && !f.Journal.Record("ads-offer:unit", ""), "Invalid receipts entered the queue.");
            Check(!f.Journal.HasPending, "Rejected input created pending state.");
            Record(f); Record(f); Settle(f);
        }
    }
}
