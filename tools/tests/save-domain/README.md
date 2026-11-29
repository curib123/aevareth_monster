# Save storage source checks

Run from the repository root with the .NET 8 SDK:

```sh
dotnet run --project tools/tests/save-domain/SaveDomain.csproj --no-launch-profile
```

This project has no NuGet package dependencies. It compiles the production
`PortableJourneySaves`, `JourneyProfileStore`, `JourneyFileReplacement`, `AppRoot`
and adventure sources. The shared
`Assets/_Aevareth_Monster_Realm/Tests/EditMode/SaveStorageRegressionTests.cs`
fixture also runs under native Unity NUnit. Its internal fault-injection constructor
is accessed by reflection, so no public save API or assembly friendship is added.

The checks exercise actual file reads, flushed writes, atomic replacements and
backup rotation in disposable OS temporary directories. They cover failed backup
preparation, partial pair replacement, incomplete or damaged backups, rollback and
reload failures, empty-installation recovery, prepared versus committed journals,
unreadable journal paths, legacy recovery, three-slot retention, retained migration
and corruption evidence, and rejected rotation writes. Snapshots compare original
bytes. AppRoot checks also exercise cached-session invalidation and recovery retry.
Export regressions reject unresolved, invalid and unreadable recovery before any
destination write, preserve exact source and backup bytes, and allow normal export,
committed cleanup and export after successful recovery. Persisted-progress authority
checks distinguish fresh and valid loaded journeys from failed loads, prepared
transactions and obsolete sessions without treating rejected gameplay actions as
storage failures.

`HostAdapters.cs` supplies minimal Unity lifecycle types and an explicitly scoped
default save location. Unscoped default paths throw; the harness cannot select real
player storage. The only default path used in an AppRoot fixture is that fixture's
private temporary directory, cleared when it finishes. The field-based JSON adapter
is shared with the gameplay-domain checks.

These results are source-level .NET checks, not Unity EditMode or PlayMode results.
Unity's native `JsonUtility`, scene behavior, Windows sharing violations, Android
storage and device lifecycle still require their native validation. The tests inject
storage failures at defined transaction boundaries; they do not simulate every
filesystem or power-loss behavior. The transaction and retention policy is documented
in [save-system.md](../../../docs/save-system.md).
