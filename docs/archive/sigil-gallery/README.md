# Preserved Sigil Gallery draft

The active game uses the newer Celestial Crest shared cards, header, navigation,
Home, starter selection, and Codex from `5c943c0`, with the UI audit fixes merged
from `77393cd`.

This directory preserves the earlier Sigil Gallery artwork, unique authoring and
navigation code, tests, and its original shared-card API for reference. These C#
files live outside `Assets` and are not compiled into the current game. The draft
uses APIs and scene layouts that were replaced by Celestial Crest.

The complete original worktree source and validation evidence is preserved in
commit `1a771c6` on `feat/sigil-monster-cards`, now included in main's history.
Use `git show 1a771c6:<original-path>` to inspect any original file. Automatic
recovery and the RPG Home hub were already integrated into main before this sync.

The UI audit worktree's temporary CodexValidation application identity, editor
solution selection, and WebGL test-player settings remain in its snapshot commit;
main retains its original production application identity and save location.
Original monster content, Data, and existing asset GUIDs are retained.

Sync verification on 2026-10-24: isolated Unity 6000.5.6f1 EditMode execution
compiled and ran 1,229 tests: 1,218 passed, 11 failed, none skipped. All 11 failed
tests are also in the recorded Celestial baseline of 19 failures; no new failed
test names were found. The failures are reference battle layout checks. This is
not a claim that the complete suite passes. Python tooling ran 45 checks with
43 passing and two failures involving raw source hashes and line endings.
Local raw snapshots and fresh test XML/logs are stored outside Assets at
`C:/Users/studi/AevarethProductionEvidence/Sync/2026-10-24`.
