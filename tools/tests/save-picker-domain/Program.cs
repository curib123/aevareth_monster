using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Aevareth.Core;
using UnityEngine;

internal static class Program
{
    private static int _assertions, _failed;
    private sealed class Fixture : IDisposable
    {
        internal readonly string Root = Path.Combine(Path.GetTempPath(), "aevareth-picker-domain-" + Guid.NewGuid().ToString("N"));
        internal string Cache => Path.Combine(Root, "cache");
        internal Fixture()
        {
            Directory.CreateDirectory(Cache); Application.temporaryCachePath = Cache;
            Reset(); AndroidJavaClass.Calls.Clear(); AndroidJavaClass.FailLaunch = false;
        }
        internal string Import(string suffix = "sample")
        {
            string path = Path.Combine(Cache, "aevareth-import-" + suffix + ".aevsave");
            File.WriteAllText(path, "portable bytes"); return path;
        }
        public void Dispose()
        {
            Destroy(SaveFilePicker.Instance); Reset(); Directory.Delete(Root, true);
        }
    }

    private static void Reset() => typeof(SaveFilePicker).GetMethod("ResetStatics", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
    private static void Destroy(SaveFilePicker picker) => typeof(SaveFilePicker).GetMethod("OnDestroy", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(picker, null);
    private static void Check(bool condition, string message)
    { _assertions++; if (!condition) throw new InvalidOperationException(message); }
    private static string Request()
    {
        object[] call = AndroidJavaClass.Calls[AndroidJavaClass.Calls.Count - 1];
        Check(call.Length == 5 && call[3] is string, "Android launch did not include the request identity and owned cache directory.");
        Check((string)call[4] == Path.GetFullPath(Application.temporaryCachePath), "Java and C# did not receive the same owned cache directory.");
        return (string)call[3];
    }
    private static void Run(string name, Action test)
    {
        try { test(); Console.WriteLine("PASS " + name); }
        catch (Exception exception) { _failed++; Console.Error.WriteLine("FAIL " + name + ": " + exception.GetBaseException().Message); }
    }

    private static void OldResultCannotCompleteNewRequest()
    {
        using (var f = new Fixture())
        {
            var picker = SaveFilePicker.Instance;
            var first = new List<PickerResult>(); picker.PickImport(first.Add); string a = Request();
            picker.OnPickerResult(a + "|cancel|");
            Check(first.Count == 1 && first[0].Status == PickerStatus.Canceled && !SaveFilePicker.IsBusy, "Cancellation did not settle A.");
            var second = new List<PickerResult>(); picker.PickImport(second.Add); string b = Request();
            Check(a != b, "Separate requests reused an identity.");
            string obsolete = f.Import("obsolete");
            picker.OnPickerResult(a + "|import|" + obsolete);
            picker.OnPickerResult(a + "|cancel|"); picker.OnPickerResult(a + "|error|failed");
            Check(second.Count == 0 && SaveFilePicker.IsBusy, "A late A callback consumed B.");
            Check(!File.Exists(obsolete), "An abandoned old import was not removed.");
            string current = f.Import("current"); picker.OnPickerResult(b + "|import|" + current);
            Check(second.Count == 1 && second[0].Status == PickerStatus.Completed && second[0].Path == current, "B did not receive its own import.");
            Check(File.Exists(current), "The completed import was deleted before preview release.");
            SaveFilePicker.Discard(current); Check(!File.Exists(current), "Discard did not delete an owned import.");
        }
    }

    private static void DuplicateSuccessKeepsOwnedPreview()
    {
        using (var f = new Fixture())
        {
            var picker = SaveFilePicker.Instance;
            var results = new List<PickerResult>(); picker.PickImport(results.Add); string a = Request();
            string original = f.Import("preview"); picker.OnPickerResult(a + "|import|" + original);
            picker.OnPickerResult(a + "|import|" + original);
            Check(results.Count == 1 && File.Exists(original), "Duplicate success removed the active preview or called back twice.");
            var next = new List<PickerResult>(); picker.PickImport(next.Add); string b = Request();
            picker.OnPickerResult(a + "|import|" + original);
            Check(next.Count == 0 && File.Exists(original), "Duplicate A success damaged B or A's preview.");
            picker.OnPickerResult(b + "|cancel|");
            SaveFilePicker.Discard(original); Check(!File.Exists(original), "Preview ownership was lost.");
        }
    }

    private static void PathsAndMalformedResults()
    {
        using (var f = new Fixture())
        {
            var picker = SaveFilePicker.Instance;
            string outside = Path.Combine(f.Root, "aevareth-import-outside.aevsave"); File.WriteAllText(outside, "keep");
            string unrelated = Path.Combine(f.Cache, "player-world.json"); File.WriteAllText(unrelated, "keep");
            string nested = Path.Combine(f.Cache, "nested", "aevareth-import-hidden.aevsave");
            Directory.CreateDirectory(Path.GetDirectoryName(nested)); File.WriteAllText(nested, "keep");
            foreach (string invalid in new[] { outside, unrelated, nested, "\0bad-path" })
            {
                var results = new List<PickerResult>(); picker.PickImport(results.Add); string request = Request();
                picker.OnPickerResult(null); picker.OnPickerResult("import|" + invalid); picker.OnPickerResult("bad");
                Check(results.Count == 0 && SaveFilePicker.IsBusy, "Malformed uncorrelated data consumed the request.");
                picker.OnPickerResult(request + "|import|" + invalid);
                Check(results.Count == 1 && results[0].Status == PickerStatus.Failed, "An unexpected import path was accepted.");
            }
            picker.OnPickerResult("old|import|" + outside); SaveFilePicker.Discard(outside);
            Check(File.ReadAllText(outside) == "keep" && File.ReadAllText(unrelated) == "keep" && File.ReadAllText(nested) == "keep", "Picker cleanup removed an unrelated file.");
        }
    }

    private static void BoundedOwnershipAndOverlap()
    {
        using (var f = new Fixture())
        {
            var picker = SaveFilePicker.Instance; var paths = new List<string>();
            for (int i = 0; i < 8; i++)
            {
                PickerResult result = default; picker.PickImport(value => result = value); string request = Request();
                string path = f.Import("owned-" + i); paths.Add(path); picker.OnPickerResult(request + "|import|" + path);
                Check(result.Status == PickerStatus.Completed, "An available preview slot was refused.");
            }
            int launches = AndroidJavaClass.Calls.Count;
            var rejected = new List<PickerResult>(); picker.PickImport(rejected.Add);
            Check(rejected.Count == 1 && rejected[0].Status == PickerStatus.Failed && AndroidJavaClass.Calls.Count == launches,
                "Import previews grew without a bound.");
            var export = new List<PickerResult>(); picker.PickExport("source", "save.aevsave", export.Add); string exporting = Request();
            var overlapping = new List<PickerResult>(); picker.PickImport(overlapping.Add);
            Check(overlapping.Count == 1 && overlapping[0].Status == PickerStatus.Failed && SaveFilePicker.IsBusy, "Overlap canceled the active export.");
            picker.OnPickerResult(exporting + "|export|ok");
            Check(export.Count == 1 && export[0].Status == PickerStatus.Completed, "The preview cap unnecessarily blocked export.");
            SaveFilePicker.Discard(paths[0]); picker.PickImport(_ => { }); string afterDiscard = Request();
            Check(SaveFilePicker.IsBusy, "Released preview capacity was not reusable."); picker.OnPickerResult(afterDiscard + "|cancel|");
        }
    }

    private static void DestructionAndColdStartCleanup()
    {
        using (var f = new Fixture())
        {
            string abandoned = f.Import("old-process"), unrelated = Path.Combine(f.Cache, "retained.json"); File.WriteAllText(unrelated, "keep");
            var picker = SaveFilePicker.Instance;
            Check(!File.Exists(abandoned) && File.Exists(unrelated), "Cold start did not restrict cleanup to old picker imports.");
            picker.PickImport(_ => { }); string a = Request(); string owned = f.Import("owned"); picker.OnPickerResult(a + "|import|" + owned);
            var pending = new List<PickerResult>(); picker.PickImport(pending.Add); string b = Request();
            Destroy(picker);
            Check(pending.Count == 1 && pending[0].Status == PickerStatus.Canceled && !File.Exists(owned), "Owner destruction did not cancel pending work and release previews.");
            var current = new List<PickerResult>(); var replacement = SaveFilePicker.Instance; replacement.PickImport(current.Add); string c = Request();
            string obsolete = f.Import("late-after-owner-destroy"); replacement.OnPickerResult(b + "|import|" + obsolete);
            Check(!File.Exists(obsolete) && current.Count == 0 && SaveFilePicker.IsBusy, "Old-owner completion escaped its request identity.");
            replacement.OnPickerResult(c + "|cancel|");
        }
    }

    private static void LaunchFailureAllowsRetry()
    {
        using (var f = new Fixture())
        {
            var picker = SaveFilePicker.Instance; var results = new List<PickerResult>();
            AndroidJavaClass.FailLaunch = true; picker.PickImport(results.Add);
            Check(results.Count == 1 && results[0].Status == PickerStatus.Failed && !SaveFilePicker.IsBusy, "Launch failure stranded the picker.");
            AndroidJavaClass.FailLaunch = false; picker.PickImport(results.Add); string request = Request();
            picker.OnPickerResult(request + "|cancel|");
            Check(results.Count == 2 && results[1].Status == PickerStatus.Canceled, "Launch failure could not be retried.");
        }
    }

    private static int Main()
    {
        Run("stale success/failure/cancel cannot consume the current request", OldResultCannotCompleteNewRequest);
        Run("duplicate success preserves its still-owned preview", DuplicateSuccessKeepsOwnedPreview);
        Run("unexpected paths and malformed messages cannot publish or delete unrelated files", PathsAndMalformedResults);
        Run("preview ownership is bounded without evicting live previews", BoundedOwnershipAndOverlap);
        Run("destruction and cold start clean abandoned imports safely", DestructionAndColdStartCleanup);
        Run("native launch failure releases the request for retry", LaunchFailureAllowsRetry);
        Console.WriteLine($"Save picker domain: {_assertions} assertions; {_failed} failed scenarios.");
        return _failed == 0 ? 0 : 1;
    }
}
