# AGENTS.md: rules for coding agents working on ZXmachina

ZXmachina is a ZX Spectrum emulator in C# (.NET 10) with an Avalonia desktop GUI. It is **headless-first**: the emulation core has no
window, audio device, file dialogs or threads. The GUI, the CLI and the remote-control API are clients of the same core.

This file is read by Google Antigravity (it loads `AGENTS.md` from the workspace root), GitHub Copilot (via `.github/copilot-instructions.md`, which points here) and any other agent. Read it fully before every
task. Then read the relevant spec in `openspec/specs/` and the milestone in `docs/BUILD_ORDER.md`.

## Source-of-truth documents

| Need | Read |
|---|---|
| What to build next, acceptance tests | `docs/BUILD_ORDER.md` |
| Project layout, threading, data flow, allowed packages | `docs/ARCHITECTURE.md` |
| Behaviour requirements per capability | `openspec/specs/<capability>/spec.md` |
| Z80, 48K hardware, ROM routines, file formats | `docs/reference/*.md` |
| How tests are run and what the oracles are | `docs/TESTING.md` |
| C# performance and determinism rules | `docs/CSHARP_NOTES.md` |
| ROM files and licensing | `docs/ROMS.md` and `roms/README.md` |
| Spec-driven workflow and prompts | `docs/WORKFLOW.md` |

If the reference docs and your memory disagree, the reference docs win. If a reference doc is wrong (it was written from memory and flagged
"verify" in places), fix the doc in the same change and say so.

## Hard rules

1. **No I/O in `ZXmachina.Core`.** No files, sockets, threads, tasks, timers, console, `DateTime.Now`, `Stopwatch`, `Random`. The core is deterministic:
   the same inputs give the same frames, byte for byte. `src/ZXmachina.Core/BannedSymbols.txt` enforces this once the analyzer is added (M0).
2. **No `unsafe` code** (`AllowUnsafeBlocks` is off). Use `Span<T>`, `ReadOnlySpan<T>`, `stackalloc` where needed.
3. **All CPU memory and port access goes through `IBus`**, including internal cycles (`Tick`) and the contention hook (`Contend`), even while contention is not
   implemented. The CPU never touches memory arrays directly.
4. **Debugger access uses `Peek`/`Poke`**, which never advance T-states, trigger contention, fire watchpoints or call port handlers. `IBus.Read`/`Write` are for the CPU only.
5. **Decode the Z80 by bit fields** (x/y/z/p/q, see `docs/reference/z80.md`). Do not hand-write 256-case `switch` blocks per prefix. Share decode tables with the disassembler.
6. **Parsers are defensive.** Formats (`TAP`, `TZX`, `SNA`, `Z80`, `SCR`) are untrusted input: no unchecked indexing, no allocation sized by an unvalidated length field.
   Throw only `ZxFormatException` for bad input, never `IndexOutOfRangeException` or similar. Use `ByteReader`.
7. **Tests first, and never weaken a test to get green.** A milestone is done only when its acceptance tests in `docs/BUILD_ORDER.md` pass. If a test seems wrong,
   say so and ask.
8. **Small changes.** One capability per change, one milestone at a time. Do not start the next milestone unprompted. Do not refactor unrelated code.
9. **No new package without a reason.** `Core` and `Formats` have no NuGet packages (apart from analyzers). Allowed packages per project are listed in
   `docs/ARCHITECTURE.md`. Add the latest stable version with `dotnet add package`, then pin the exact version. Do not add a package to save ten lines.
10. **No allocations per frame in the core's hot path** (no LINQ, no `new` in the CPU loop, no boxing, no string formatting). Reuse buffers. GC pauses become audio glitches.
11. **Do not commit** the original Sinclair ROM, test suites, or downloaded tools.

## Conventions

- C# latest, nullable enabled, warnings are errors, file-scoped namespaces, `.editorconfig` is authoritative. `dotnet format` must be clean.
- Namespaces match projects: `ZXmachina.Core`, `ZXmachina.Core.Z80`, `ZXmachina.Formats`, ...
- Public types in Core and Formats are documented with `///` summaries.
- State types that must be snapshotted are structs or implement an explicit `Clone`/copy; never share mutable arrays between a snapshot and the live machine.
- Time is measured in **T-states** (`long` absolute counter, `int` within a frame).
- Endianness: Z80 and Spectrum data are little-endian. Use `BinaryPrimitives` or `ByteReader`; do not scatter manual shifts that hide byte order.
- Use `byte`/`ushort` for registers and addresses, with explicit casts. Arithmetic is unchecked (the default). Do not enable `checked` in the core.
- Binary names: `zxmachina` (CLI), `zxmachina-gui` (Avalonia). Config file `zxmachina.toml`.
- Windows is the primary dev machine; Linux and Raspberry Pi (ARM64) must keep working. Use `Path.Combine`; never hard-code separators or assume case-insensitive file names.

## Commands

```
dotnet build -warnaserror
dotnet test --filter "Category!=Oracle"       # fast tests only
dotnet test --filter "Category=Oracle"        # slow oracle tests (zexall, SingleStepTests, ...)
dotnet format
scripts/fetch-testdata.ps1   |   scripts/fetch-testdata.sh      # download oracles/tools
```

Slow oracle tests carry `[Trait("Category", "Oracle")]` and are documented in `docs/TESTING.md`. Run them before declaring a CPU-related milestone done and paste the
summary in your final message. Run tests in Release when timing matters (`dotnet test -c Release`).

## Definition of done (every change)

- [ ] Spec requirements for this change are implemented and have tests
- [ ] Acceptance tests of the milestone pass (list which you ran)
- [ ] Build (warnings as errors), format and fast tests are clean
- [ ] Docs updated (`BUILD_ORDER.md` checkbox, reference doc fixes, spec updates if behaviour changed)
- [ ] Summary states what was done, what was NOT done, and anything uncertain

## When uncertain

Prefer asking over guessing for: timing numbers, undocumented-instruction behaviour, file format fields flagged "verify". For Z80 behaviour the SingleStepTests data is the
oracle. For hardware timing use `docs/reference/spectrum48k.md` and cross-check with the Fuse tests. For ROM addresses, verify against the real ROM disassembly (the ROM is in `roms/`).
