# GEMINI.md

Read and follow `AGENTS.md` in full before making any change. It is the single source of truth for rules, project layout and workflow.

Quick reminders (details in AGENTS.md):
- `ZXmachina.Core` is deterministic and has no I/O, threads, clocks or randomness; all CPU access goes through `IBus`.
- Specs in `openspec/specs/`, milestones in `docs/BUILD_ORDER.md`, hardware and format facts in `docs/reference/`.
- Tests first. Never weaken or delete a test to get a green build. SingleStepTests, zexdoc and zexall are the CPU oracles.
- One milestone at a time, small changes, report what passes and what does not.
