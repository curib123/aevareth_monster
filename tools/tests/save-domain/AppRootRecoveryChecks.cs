using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;

// Actual AppRoot/WorldSession/portable-save source, hosted with Unity lifecycle adapters.
// Every default-location access is redirected to a fresh temporary fixture before Awake runs.
internal static class AppRootRecoveryChecks
{
    private const string OriginalProfile = "{\"version\":3,\"characterId\":\"wayfarer\",\"starterId\":\"leafkit\",\"characterName\":\"Keeper\",\"characterAge\":21,\"onboardingStage\":4,\"tutorialPage\":4}";
    private const string OriginalWorld = "{\"version\":27,\"currentMapId\":\"verdant-reach\",\"coins\":73}";
    private const string IncomingWorld = "{\"version\":27,\"currentMapId\":\"tideglass-coast\",\"coins\":19}";

    [Serializable] private sealed class Package
    {
        public int format = 1;
        public bool testSession;
        public string profile, world, digest;
    }

    private sealed class Fixture : IDisposable
    {
        internal readonly string DirectoryPath = Path.Combine(Path.GetTempPath(), "aevareth-app-root-" + Guid.NewGuid().ToString("N"));
        internal readonly string PackagePath;
        internal AppRoot Root;

        internal Fixture(bool startRoot = true)
        {
            Require(AppRoot.Instance == null, "A previous AppRoot fixture leaked its singleton.");
            Directory.CreateDirectory(DirectoryPath);
            JourneySavePaths.TestDirectory = DirectoryPath;
            File.WriteAllText(JourneySavePaths.ProfilePath, OriginalProfile);
            File.WriteAllText(JourneySavePaths.WorldPath, OriginalWorld);
            byte[] profile = Encoding.UTF8.GetBytes(OriginalProfile.Replace("Keeper", "Visitor"));
            byte[] world = Encoding.UTF8.GetBytes(IncomingWorld);
            PackagePath = Path.Combine(DirectoryPath, "incoming.aevsave");
            File.WriteAllText(PackagePath, JsonUtility.ToJson(new Package
            {
                profile = Convert.ToBase64String(profile), world = Convert.ToBase64String(world),
                digest = PortableJourneySaves.Digest(profile, world)
            }));
            if (startRoot) StartRoot();
        }

        internal SaveLocation Location(Action<string> fault = null, Func<string> reload = null) =>
            new SaveLocation(DirectoryPath, false, reload ?? SaveLocation.Default.Reload, fault);

        internal void StartRoot()
        {
            Require(Root == null && AppRoot.Instance == null, "AppRoot must be started once per fixture.");
            Root = new AppRoot();
            InvokeLifecycle(Root, "Awake");
        }

        public void Dispose()
        {
            try { if (Root != null) InvokeLifecycle(Root, "OnDestroy"); }
            finally
            {
                JourneySavePaths.TestDirectory = null;
                Directory.Delete(DirectoryPath, true);
            }
        }
    }

    internal static void Run()
    {
        CachedSessionsCannotWriteAfterRollbackFailureOrLaterRecovery();
        StartupDoesNotReadAnUnrecoverableMixedPair();
        CommittedCleanupFailureAllowsCurrentGameplay();
        TransactionReloadCanValidateItsPreparedPair();
        JournalDirectoryObstructionBlocksStartup();
        Console.WriteLine("AppRoot lifecycle scenarios: 5 passed (actual source; Unity lifecycle adapters).");
    }

    private static void CachedSessionsCannotWriteAfterRollbackFailureOrLaterRecovery()
    {
        using (var fixture = new Fixture())
        {
            WorldSession originalSession = fixture.Root.World;
            Require(originalSession.CanReadPersistedProgress, "The valid current session must expose readable persisted progress.");
            WorldSession importedSession = null;
            var where = fixture.Location(step =>
            {
                if (step == "commit-journal" || step == "rollback-profile") throw new IOException("Injected " + step);
            }, () =>
            {
                string error = SaveLocation.Default.Reload();
                importedSession = fixture.Root.World;
                return error;
            });
            var result = PortableJourneySaves.Import(where, fixture.PackagePath);
            Require(result.RollbackFailed && importedSession != null && File.Exists(where.JournalPath),
                "The fixture must stop after a successful imported-pair reload and failed rollback.");
            string[] interrupted = Snapshot(where);
            WorldSession blockedSession = fixture.Root.World;
            Require(fixture.Root.ProfileLoadError.Length > 0 && blockedSession.LoadedSaveVersion == 0,
                "A failed rollback must leave the running root blocked without reading the partial pair.");
            Require(!blockedSession.Save() && !fixture.Root.SaveProfile(), "The blocked root still permits a save.");
            Require(!originalSession.Save() && !importedSession.Save(), "An obsolete cached session wrote across pending recovery.");
            Require(!blockedSession.CanReadPersistedProgress && !originalSession.CanReadPersistedProgress &&
                !importedSession.CanReadPersistedProgress, "Recovery or an obsolete session exposed authoritative progress.");
            Same(interrupted, where, "A blocked or obsolete session changed the interrupted files.");

            fixture.Root.ReloadJourneyFromDisk();
            Require(!File.Exists(where.JournalPath) && fixture.Root.ProfileLoadError.Length == 0,
                "A public reload did not complete recovery.");
            Require(fixture.Root.SavedProfile.CharacterName == "Keeper" && fixture.Root.World.Progress.Coins == 73,
                "Recovery did not restore both original documents.");
            Require(fixture.Root.World.Save(), "The recovered current session remained blocked.");
            Require(fixture.Root.World.CanReadPersistedProgress, "Successful recovery did not restore authoritative progress reads.");
            string[] recovered = Snapshot(where);
            Require(!originalSession.Save() && !importedSession.Save() && !blockedSession.Save(),
                "An obsolete session became writable after the recovery journal was removed.");
            Require(!originalSession.CanReadPersistedProgress && !importedSession.CanReadPersistedProgress &&
                !blockedSession.CanReadPersistedProgress, "Recovery made stale session data authoritative again.");
            Same(recovered, where, "An obsolete session changed recovered progress.");
        }
    }

    private static void StartupDoesNotReadAnUnrecoverableMixedPair()
    {
        using (var fixture = new Fixture(startRoot: false))
        {
            var where = fixture.Location(step =>
            {
                if (step == "rollback-world") throw new IOException("Injected rollback-world");
            }, () => "Injected reload failure");
            Require(PortableJourneySaves.Import(where, fixture.PackagePath).RollbackFailed,
                "The fixture must leave an unresolved partial rollback.");
            string backup = Path.Combine(where.BackupRoot, PortableJourneySaves.ListBackups(where).Single());
            File.Delete(Path.Combine(backup, "backup.complete"));
            string[] interrupted = Snapshot(where);
            fixture.StartRoot();
            Require(fixture.Root.ProfileLoadError.Length > 0 && !fixture.Root.SavedProfile.HasCharacter,
                "Startup exposed a profile from an unresolved pair.");
            Require(fixture.Root.World.LoadedSaveVersion == 0 && fixture.Root.World.Progress.Coins == 0,
                "Startup read world progress despite unresolved recovery.");
            Require(!fixture.Root.World.Save() && !fixture.Root.SaveProfile(), "Blocked startup permitted autosave.");
            Require(!fixture.Root.World.CanReadPersistedProgress, "Blocked startup exposed its empty fallback as authoritative progress.");
            Same(interrupted, where, "Startup changed an unverified pair or incomplete backup.");
        }
    }

    private static void CommittedCleanupFailureAllowsCurrentGameplay()
    {
        using (var fixture = new Fixture())
        {
            WorldSession originalSession = fixture.Root.World;
            var where = fixture.Location(step =>
            {
                if (step == "commit-journal-delete") throw new IOException("Injected commit cleanup failure");
            });
            Require(PortableJourneySaves.Import(where, fixture.PackagePath).Success && File.Exists(where.JournalPath),
                "A cleanup failure must retain a committed marker without undoing success.");
            Require(fixture.Root.SavedProfile.CharacterName == "Visitor" && fixture.Root.World.Progress.Coins == 19,
                "The successful transaction did not reload the incoming journey.");
            Require(fixture.Root.World.Save(), "A committed cleanup marker stranded current gameplay.");
            Require(fixture.Root.World.CanReadPersistedProgress, "Committed cleanup blocked current progress reads.");
            byte[] importedProfile = File.ReadAllBytes(where.ProfilePath);
            fixture.Root.SetCharacterDetails("Visitor", 21);
            Require(fixture.Root.SaveProfile() && !importedProfile.SequenceEqual(File.ReadAllBytes(where.ProfilePath)),
                "A committed cleanup marker blocked the profile's normal schema-upgrading write.");
            Require(!originalSession.Save(), "A stale pre-import session overwrote committed progress.");
            string[] committed = Snapshot(where);
            fixture.Root.ReloadJourneyFromDisk();
            Require(!File.Exists(where.JournalPath) && fixture.Root.ProfileLoadError.Length == 0,
                "A public reload failed to clean the committed journal.");
            Same(committed, where, "Committed-journal recovery rolled back a later autosave.");
            Require(fixture.Root.World.Progress.Coins == 19 && fixture.Root.World.Save(),
                "The committed journey could not resume after cleanup.");
        }
    }

    private static void TransactionReloadCanValidateItsPreparedPair()
    {
        using (var fixture = new Fixture())
        {
            int reloads = 0;
            WorldSession originalSession = fixture.Root.World;
            var where = fixture.Location(reload: () =>
            {
                reloads++;
                Require(File.Exists(SaveLocation.Default.JournalPath), "The transaction reload must run before journal cleanup.");
                string error = SaveLocation.Default.Reload();
                Require(fixture.Root.SavedProfile.CharacterName == "Visitor" && fixture.Root.World.Progress.Coins == 19,
                    "The transaction-owned reload was blocked by its own prepared journal.");
                Require(!fixture.Root.World.Save(), "A prepared transaction exposed a writable world before its commit.");
                Require(!fixture.Root.World.CanReadPersistedProgress, "A prepared transaction exposed authoritative progress before its commit.");
                byte[] importedProfile = File.ReadAllBytes(SaveLocation.Default.ProfilePath);
                fixture.Root.SetCharacterDetails("Visitor", 21);
                Require(!fixture.Root.SaveProfile(), "A prepared transaction exposed a writable profile before its commit.");
                Require(importedProfile.SequenceEqual(File.ReadAllBytes(SaveLocation.Default.ProfilePath)) && fixture.Root.ProfileLoadError.Length == 0,
                    "The temporary profile guard changed bytes or permanently poisoned the transaction-owned reload.");
                return error;
            });
            Require(PortableJourneySaves.Import(where, fixture.PackagePath).Success && reloads == 1,
                "A successful transaction reload incorrectly rolled back or repeated.");
            Require(!File.Exists(where.JournalPath) && fixture.Root.World.Save(),
                "The validated new session did not become writable after commit.");
            Require(fixture.Root.World.CanReadPersistedProgress, "A committed transaction did not make its loaded progress authoritative.");
            Require(fixture.Root.SaveProfile() && fixture.Root.ProfileLoadError.Length == 0,
                "The prepared profile guard did not clear after the successful commit.");
            Require(!originalSession.Save(), "A successful transaction re-enabled its obsolete session.");
        }
    }

    private static void JournalDirectoryObstructionBlocksStartup()
    {
        using (var fixture = new Fixture(startRoot: false))
        {
            var where = fixture.Location();
            Directory.CreateDirectory(where.JournalPath);
            string[] original = Snapshot(where);
            fixture.StartRoot();
            Require(fixture.Root.ProfileLoadError.Length > 0 && !fixture.Root.SavedProfile.HasCharacter &&
                fixture.Root.World.LoadedSaveVersion == 0, "A journal-path directory was treated as an absent journal.");
            Require(!fixture.Root.World.Save() && !fixture.Root.SaveProfile(), "An unreadable journal permitted a save.");
            Require(!fixture.Root.World.CanReadPersistedProgress, "An unreadable journal permitted authoritative progress reads.");
            Same(original, where, "Startup changed progress while the journal path was unreadable.");
        }
    }

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }

    private static string[] Snapshot(SaveLocation where) => new[]
    { File.ReadAllText(where.ProfilePath), File.ReadAllText(where.WorldPath) };

    private static void Same(string[] expected, SaveLocation where, string message) =>
        Require(expected.SequenceEqual(Snapshot(where)), message);

    private static void InvokeLifecycle(AppRoot root, string name) =>
        typeof(AppRoot).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(root, null);
}
