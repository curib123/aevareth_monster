# Headless development advertising checks

Run from the repository root with the .NET 8 SDK:

```sh
dotnet run --project tools/tests/advertising-domain/AdvertisingDomain.csproj --no-launch-profile
```

This dependency-free project compiles the actual `AdController`,
`LevelPlayTestAdProvider`, `IAdProvider` and `AdsConfiguration` sources. The Unity
attributes and LevelPlay event source are local test stubs; no network, real
credentials, installed ad SDK or Unity Editor is used. Build output stays in
ignored `bin/` and `obj/` folders.

Scenarios cover silent initialization and bounded SDK retry calls; stale
readiness/reload for both formats; old, unknown and malformed callbacks; reward
before/after close across another show; interstitial cooldown and impression
caps; failed/timed-out request cleanup; bounded pending rewards and expiry;
repeated settlement without map growth; and disabled/privacy-blocked calls.

The controller keeps at most 32 pending reward callbacks. A closed impression
has a five-minute late-reward window; it never reserves an unlimited callback
history. At capacity new rewarded shows are refused until a pending callback
settles or expires. Active presentation timeouts retain their existing
five-minute limit. Only verified reward callbacks grant anything. Expiry is a
development test policy, not a claim about a network's maximum callback delay.

`LevelPlay.Init` uses global callbacks without request IDs. The controller owns
coalescing and retry timing. A successful callback initializes the single SDK
instance even if it arrives after a timeout; failures after success and events
after disposal are ignored. The integration cannot distinguish which older
initialization attempt produced a failure before success. Display/reward events
are correlated by their original auction IDs, and never fall back to the newest
request when an auction ID is missing or unknown.

For a historical source comparison, supply `-p:GameSourceRoot=/absolute/path`
pointing to the four advertising source files from that revision. The harness
resets SDK test state between scenarios, including historical owner state.

Passing this harness is **not** passing Unity compilation, EditMode/PlayMode,
actual LevelPlay callbacks, device tests or live ads. The complementary native
controller tests are in `Tests/EditMode/AdvertisingTests.cs` and require the
repository's clean batch Editor and `AEVARETH_TEST_SESSION` isolation.
