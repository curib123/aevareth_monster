# Save-picker bridge source checks

Run from the repository root with .NET SDK 8:

```sh
dotnet run --project tools/tests/save-picker-domain/SavePickerDomain.csproj --no-launch-profile
```

This dependency-free executable compiles the actual `SaveFilePicker.cs` with
`UNITY_ANDROID` and small Unity/JNI adapters. It records the production native
launch arguments and executes the real result parser, pending-callback state,
ownership checks and cleanup against temporary files. No external NuGet feed is
used; no real player documents are read or written.

Six scenarios currently pass 80 assertions. They cover an old success/failure/
cancel arriving after a new request, duplicate success while the original
preview remains owned, malformed and unexpected paths, the exact cache root
shared with Java, eight retained import previews without eviction, overlapping
operations, preview release, destruction cancellation, cold-start orphan
cleanup, and retry after a native launch failure. Outside-cache files and
unrelated files in the cache remain untouched.

For a source comparison, supply `-p:PickerSource=/absolute/path/SaveFilePicker.cs`.
The production bridge is always the code under test; adapters supply only the
Unity object lifecycle and JNI call boundary.

This is not a Unity EditMode/PlayMode run or Android device validation. It does
not prove native activity registration, Java compilation against Android APIs,
IL2CPP/JNI delivery or the visual file dialog. The companion
[Java activity checks](../android-save-picker/README.md) execute the real worker,
copy and lifecycle paths on a JVM with Android host adapters.
