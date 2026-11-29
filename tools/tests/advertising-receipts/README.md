# Development reward receipt recovery checks

Run from the repository root with .NET 8:

```sh
dotnet run --project tools/tests/advertising-receipts/AdvertisingReceipts.csproj --no-launch-profile
```

The harness compiles the production reward journal, gameplay session and save
rules. It uses isolated temporary files and the development-only advertising
policy to verify that a verified reward survives blocked recovery, a failed world
load, a prepared transaction and an obsolete session. Reloading the valid journey
must grant the reward exactly once. A genuinely different or fresh journey must
archive the old receipt without receiving its reward.

Malformed queues must remain discoverable without throwing, retain their original
bytes, and recover after repair. Duplicate callbacks must not duplicate rewards;
invalid new receipts must not create pending state.

Unity data and Android clock adapters make these source checks runnable without
an Editor or device. They do not validate Unity's native JSON serializer, Android
JNI, SDK callbacks, or the advertising UI. The EditMode counterparts remain in
`AdvertisingTests.cs`; the separate `advertising-domain` harness covers provider
and callback lifecycles.
