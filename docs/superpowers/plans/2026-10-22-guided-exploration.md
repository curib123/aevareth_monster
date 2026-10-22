# Guided exploration implementation

Spec: docs/superpowers/specs/2026-10-22-guided-exploration-design.md

1. Snapshot current project and sync the existing isolated validation project. Add meaningful failing camera/input and interaction tests; run red tests.
2. Replace manual exploration camera input with safe pair framing, bounded zoom, dead-zone follow and modal pause. Integrate guidance highlights, reachable-only taps, and travel destination framing. Keep domain mechanics unchanged.
3. Update obsolete manual exploration browsing checks, author the explicit World Map builder in isolation, inspect portrait captures and run targeted plus full EditMode/native Windows tests.
4. Obtain one independent final review, fix material findings, guard promotion against the baseline, verify preserved inputs, and produce an updated Windows preview package with evidence.

Ruling: proceed from the user's detailed approved brief without another design approval. Implementation stays isolated until verified. No commits, merges or publishing are requested. The existing validation project supplies isolation; preserve evidence instead of deleting it.
