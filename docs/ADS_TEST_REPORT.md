# Development advertising validation

Date: 2026-11-16. Unity 6000.5.6f1, current checkout, closed batch Editor.
Every native run used a fresh explicit `AEVARETH_TEST_SESSION`; real player
documents and preference keys were not used. Configuration remains blank with
network tests off. No advertisement was requested from an ad network.

## Audit and implementation

The repository had no existing monetization service or network adapter before
this work. Ads Mediation 9.6.0 was installed in package commit `79f5b845`.
The installed LevelPlay APIs and official Unity bidding, privacy, test-mode and
integration-suite instructions were checked. The native Android mediation and
Unity Ads adapter versions are pinned in the single Gradle library described in
[UNITY_ADS_SETUP.md](UNITY_ADS_SETUP.md).

The existing persistent AppRoot now owns advertising, while WorldSession still
owns reward grants, recovery and saving. Home has an authored optional testing
sheet in the existing commerce style. No runtime UI hierarchy construction,
artwork generation, combat balance changes or save schema changes were added.
Three incidental Home text serialization normalizations were reversed: all
original scene objects retain their previous values except the Home presenter
reference and root child list needed to attach the added testing tree.

The Editor mock needs no credentials or internet and cannot ship in players.
Android test requests require an isolated development identity, build define,
configured credentials, acknowledged dashboard forced-test settings, connectivity
and explicit eligible-adult/device-access choices. Release players use the
disabled provider, and build scene processing strips the testing tree. There is
no startup initialization, automatic interstitial or production monetization.

Completion callbacks are correlated to their original impression, including
late rewards after close or after a subsequent show. Durable receipt replay is
idempotent; failed world saves roll back and retry. Recovery offers include a
random journey-specific suffix as well as a separate daily claim, so same-day
new/imported journeys cannot receive an old reward.

## Native EditMode evidence

| Run | Result | Local receipt |
| --- | --- | --- |
| Initial integration checks | 26 passed | `Logs/Ads/editmode2.xml` |
| Updated regression selection | 278 passed, 7 failed; all 29 advertising cases passed | `Logs/Ads/finish-editmode.xml` |
| Control run of those seven tests on pre-integration commit `79f5b845` | Same 7 failures, identical messages | `Logs/Ads/baseline-failures.xml` |

The baseline control temporarily preserved all integration work in a Git stash,
ran the existing tests in the current checkout, then restored the work and
removed the temporary stash. No project copy or separate worktree was used.

The seven confirmed pre-existing failures are left unchanged because this task
requires preserving unrelated gameplay and presentation:

| Existing test | Failing expectation |
| --- | --- |
| `BattleExperienceDistributionTests.ShieldSupportAndItsAbsorbedDamageCanEarnExperienceWithoutDealingDamage` | Old skill-slot fixture expects a support contribution |
| `BattleExperienceTests.AuthoredCardsHaveRealRunesReadableReasonsAndRefreshWithoutTakingATurn` | Expects player energy 0; current value is 60 |
| `BattleExperienceTests.AuthoredEffectivenessIconsTrackEveryMatchupAndBattleReconfiguration` | Old saved icon placement assertion |
| `BattleExperienceTests.SelfSupportCardsExplainTheirAmountsWithoutClaimingAnAttackAdvantage` | Old positional skill fixtures expect defence/shield wording |
| `BattleExperienceTests.UsedMoveStaysReadyWhileItHasUsesLeft` | Fixture supplies a retired/unknown move to equipment validation |
| `CommerceContractTests.PurchasesAndItemUseAreOwnedByTheExistingSession` | Reflection expects an older five-parameter battle-item signature; current method has an optional sixth parameter |
| `CommerceTests.UnsupportedFutureSaveCannotBeOverwritten` | Calls current supported save version 15 a future version |

Advertising coverage includes missing credentials/privacy, offline mock startup,
initialization/load failure and bounded retry, timeout, late/duplicate callbacks,
failed and incomplete views, unsafe/paused and duplicate shows, manual
interstitial cooldown/session limits, disabled production calls and unsafe-build
rejection. Persistence cases cover ordinary chest offers, daily recovery,
same-day replacement journeys, exactly-once claims, multiple pending receipts,
interrupted receipt rename, old-journey isolation and recovery after a failed
atomic save/restart. Native saved-asset checks resolve the configuration,
AppRoot service and all testing-panel references.

## PlayMode and packaging

The initial six isolated provider/lifecycle cases passed in
`Logs/Ads/playmode.xml`. They cover all four mock outcomes, scene-independent
service lifetime, cleanup and pause/resume.

An exploratory Home run (`Logs/Ads/finish-playmode.xml`) passed these six cases
but found two additional failures. The new panel test initially opened Home
without the authored persistent AppRoot; its fixture was corrected to instantiate
the actual prefab used by Bootstrap. The existing
`HomeHubShowsTheSavedActiveEvolutionAndCollectionPreservesProgress` test also
expects the Crystal wallet to be absent, contrary to the current shared header.
That unrelated assertion and the header are unchanged; this PlayMode case was
not separately baseline-tested.

Final UI/release-strip, runtime Home and Android build receipts are recorded
below after validation.

## Device and release limits

No real LevelPlay App Key/ad-unit IDs or dashboard access were supplied. Forced
Unity test-ad settings therefore remain unverified externally, and the saved
configuration cannot make network requests. There is no genuine test-ad delivery,
integration-suite device run, physical Android verification or production
compliance certification in these results. A local acknowledgement cannot inspect
or lock a remote dashboard; retain the documented external test-mode requirement.

Before a device ad test, follow [UNITY_ADS_SETUP.md](UNITY_ADS_SETUP.md), configure
only Unity Ads bidding and force test ads for all devices, build an isolated test
APK, and test offline/online transitions, close/skip/failure, duplicate/late
callbacks, process restart, persistence, background/resume, frequency caps and
both suite-only and normal test sessions. Live monetization requires separate
authorization and implementation, privacy/consent work, Google Play declarations
and release validation. No live-ad switch is provided here.

## Lifecycle audit corrections, 2026-11-29

The controller now owns initialization coalescing, timeout and bounded retry;
the SDK provider no longer blocks a timed-out retry behind its own stale
initializing flag. SDK readiness is rechecked before refusing a load, so a
formerly ready ad can be reloaded after expiration or resume.

Display, close and failure events use the auction that originally started the
request. Unknown or missing auction IDs cannot cancel a newer show. The same
rule applies to interstitial events and their impression cap. Verified rewards
still work before or after close and during a subsequent show, exactly once.

The controller retains at most 32 pending reward callbacks. Closed impressions
have a five-minute late-reward window; at capacity further rewarded shows wait
for settlement or expiry. Request settlement, failure, timeout, expiry and
disposal release provider correlation records too. This bounds skipped-ad
history without evicting an earlier pending callback to admit a newer show.
These limits apply only to the existing development integration.

The LevelPlay initialization listeners are global and expose no attempt ID.
Late success establishes the single initialized SDK instance; failure after
success is ignored. A failure from an older attempt before initialization
succeeds cannot be distinguished from the current attempt by this API. No SDK
cancel/reset API is invented or assumed. Official API references:
[initialization](https://docs.unity.com/en-us/grow/levelplay/sdk/unity/package-integration)
and [asynchronous reward/close callbacks](https://docs.unity.com/en-us/grow/levelplay/sdk/unity/migrate-rewarded-ad-unit-api).

The dependency-free
[advertising domain harness](../tools/tests/advertising-domain/README.md)
compiles the production controller/provider with a fake SDK event source.
Before these corrections it reproduced ten failing scenarios, including all
three audited defects. After correction, all eleven scenarios passed with
472 assertions. Native controller regression cases were also added, but the
Unity Editor and actual Android SDK execution were unavailable for this change.
The native results earlier in this document are historical evidence, not a new
Unity test run. Release ads, credentials, privacy gates and saved configuration
remain unchanged.
