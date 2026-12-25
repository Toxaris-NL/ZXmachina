# Build order

Work strictly in order. Each milestone has acceptance tests. Do not start milestone N+1 until N is done
and its box is ticked. Spec for each capability: `openspec/specs/<capability>/spec.md`.

Legend: **Specs** = spec files to read first. **Done when** = acceptance tests.

## M0. Scaffolding  [x] (Windows verified; Linux CI pending push/PR)

- Solution and projects compile, CI (Windows + Linux), `scripts/fetch-testdata.*`, specs and docs in place (this repository state).
- Remaining M0 tasks for you or the agent:
  1. Restore the test project once, then pin the floating package versions in `tests/ZXmachina.Tests/ZXmachina.Tests.csproj` to the exact resolved versions.
  2. Add the `Microsoft.CodeAnalysis.BannedApiAnalyzers` package (latest stable) to `ZXmachina.Core` with `PrivateAssets="all"`, and register
     `BannedSymbols.txt` as `<AdditionalFiles Include="BannedSymbols.txt" />`. Verify a banned call (e.g. `DateTime.Now`) fails the build, then remove the probe.
  3. Place ROMs in `roms/` and `zexdoc.com`/`zexall.com` in `testdata/zex/`; run `scripts/fetch-testdata`.
  4. Create `zxmachina.toml` from `zxmachina.example.toml` pointing at your ROM.
- **Done when:** `dotnet build -warnaserror` and `dotnet test --filter "Category!=Oracle"` pass on Windows and Linux; the banned-API check works;
  `scripts/fetch-testdata` downloads the oracles; ROMs and zex files are in place.

## M1. Z80 CPU and disassembler  [x]

Specs: `cpu`, `bus-timing`.  Reference: `docs/reference/z80.md`.

Steps (commit after each):
1. Register file, flags, `IBus` use, fetch/decode skeleton (x/y/z/p/q), unprefixed opcodes.
2. CB prefix (rot/shift/BIT/RES/SET), ED prefix, DD/FD (IX/IY, IXH/IXL), DDCB/FDCB.
3. Interrupts (IM 0/1/2, NMI, EI delay), HALT, R register, WZ/MEMPTR, Q for SCF/CCF.
4. Disassembler sharing the decode tables. Output format matches z88dk/SkoolKit style (documented in spec).
5. Test harnesses: SingleStepTests runner, CP/M harness for zexdoc/zexall (BDOS function 2 and 9 trap at 0x0005).

Done when:
- SingleStepTests `v1/*.json` all pass for registers, memory, **and** per-cycle bus activity (ignore the ones the spec lists).
- `zexdoc` passes completely; `zexall` passes completely.
- Fuse `tests.in/expected` pass (registers, memory, events).
- `z80test` `z80full` passes when run in the machine at M2 (ticked at M2 if the machine is not yet there).

Note: build the `Contend` and `Tick` calls into the CPU now even though contention arrives later.

## M2. Machine, memory, ROM, ULA, headless PNG  [ ]

Specs: `memory-map`, `ula-video`, `bus-timing`.  Reference: `docs/reference/spectrum48k.md`.

- 48K memory map, ROM loading from config, write protection of ROM.
- ULA: 224 x 312 frame, 69,888 T-states, interrupt at frame start, port 0xFE border/speaker/MIC, video rendering
  with border, attributes, bright, flash (toggle every 16 frames).
- CLI: `zxmachina run --rom <file> --frames 200 --screenshot out.png`.

Done when:
- Boot screen renders: the text "(c) 1982 Sinclair Research Ltd" is visible, and the screenshot equals a stored reference PNG (pixel exact).
- `z80test` `z80full.tap`/`z80doc.tap` can be started later via M7; for now a hand-built test program in RAM passes.
- Frame length test: `RunFrame` consumes exactly 69,888 T-states (within one instruction overshoot rule defined in spec).

## M3. Keyboard matrix, typing queue, scripted run  [ ]

Specs: `keyboard`, `text-io` (input part).

- 8x5 matrix, port 0xFE half-row reads, `Key` enum.
- Frame-based typing queue with text-to-keys (handles shifts, symbols, ENTER, keyword entry by key combos).
- CLI: `zxmachina run --type '10 PRINT "HI"\nRUN\n' --frames 300 --screenshot out.png`.

Done when: running that command yields a screenshot showing `HI` printed (reference PNG), reproducibly.

## M4. GUI window  [ ]

Specs: `gui`, `config`.

- Avalonia app (MVVM, see docs/CSHARP_NOTES.md); session thread; screen texture (scaled, nearest, aspect option, border option); 50 Hz pacing; host keyboard mapping
  (positional and symbolic, TOML); file open dialog (Avalonia `StorageProvider`) and drag-and-drop.
- Windows and Linux builds.

Done when: BASIC can be used interactively; resizing and full screen work; keys map correctly incl. combos (Backspace, arrows, punctuation).

## M5. Debugger core and panels  [ ]

Specs: `debugger`.

- Core: `Peek`/`Poke`, regs get/set, `Step`, `StepOver`, `RunUntil`, PC breakpoints, memory read/write watchpoints,
  port in/out breakpoints, conditional breakpoints (simple expression), trace ring buffer, disassembly around PC.
- GUI panels: registers/flags, disassembly, memory hex view with live edit, breakpoint list, trace.
- Memory dump: raw range to file, hex dump.

Done when: break at a PC, step, edit memory while running (visible effect), resume; all operable through `Command`s as well as the GUI.

## M6. SNA and Z80 snapshots  [ ]

Specs: `fmt-sna`, `fmt-z80`.

- Read: SNA (48K), Z80 v1/v2/v3 (48K, incl. compression). Write: Z80 v3, SNA.
- Memory/state dump as snapshot from the debugger.

Done when: round-trip tests (`state -> file -> state`) are exact; a known game snapshot loads and runs; the written file loads in another emulator (manual check).

## M7. Tape: TAP load with on-screen loading  [ ]

Specs: `tape-deck`, `fmt-tap`.  Reference: `docs/reference/formats.md` (TAP), `docs/reference/spectrum48k.md` (loader).

- TAP parser, tape model (blocks, position), pulse generator for standard blocks, EAR input on port 0xFE bit 6.
- Load modes `realtime`, `accelerated`, `instant` (LD-BYTES trap at the entry point).
- GUI tape panel: block list with current block/progress, play/stop/rewind.
- Loading screen and border stripes visible in `realtime`/`accelerated`.

Done when: a sample TAP (`LOAD ""`) loads in all three modes; border stripes and the loading screen are visible during the first two; `z80test` tapes
run and pass `z80doc`.

## M8. Beeper audio  [ ]

Specs: `audio-beeper`.  host audio via an `IAudioOutput` interface (SDL or OpenAL backend, see docs/ARCHITECTURE.md); band-limited synthesis; pacing follows the audio buffer or vsync.

Done when: ROM beep and a game's sound play cleanly; no underruns at normal load; mute and volume work.

## M9. TZX read  [ ]

Specs: `fmt-tzx`.  Reference: `docs/reference/formats.md` (TZX).

- Parse all blocks (skip unknown by length). Pulse engine for 0x10-0x15, 0x20, groups, loops, call/return, set-level, stop-if-48K.
- Tape panel shows TZX block names/info.

Done when: a turbo-loader TZX loads in real time; a TZX with loops/groups plays correctly; fuzzed/garbage input never panics.

## M10. TAP save  [ ]

Specs: `fmt-tap`, `tape-deck`.

- SA-BYTES trap appends blocks to an in-memory TAP; "save tape to file" in GUI and CLI.

Done when: `SAVE "x"` then load the written TAP back works byte-exact.

## M11. Joysticks  [ ]

Specs: `joystick`.

- Kempston (port 0x1F, partial decode configurable), Sinclair 1 and 2, Cursor (keyboard matrix injection), gamepads via an `IGamepadSource` interface (SDL backend), keyboard-to-joystick mapping.

Done when: a test program (own, z88dk-built) reads each joystick type correctly; mapping is configurable.

## M12. Control API  [ ]

Specs: `control-api`, `text-io`.  Reference: `docs/reference/control-api.md`.

- Command/Reply, JSON-RPC over stdio and localhost TCP, event notifications.
- `wait_key_request`, print hook capture, snapshots in memory (`state.save`/`state.restore`), headless uncapped mode.

Done when: an integration test script starts a text adventure, types commands, waits for input, reads output text, and saves/restores state - without a GUI.

## M13. Text and image output  [ ]

Specs: `text-io` (output part).

- Glyph-matching screen-to-text (standard 32x24 grid, ROM font or CHARS), custom font input.
- SCR, PNG, JPG, GIF (frame recorder, every Nth frame) export; border optional.
- OCR in an optional project (`ZXmachina.Ocr`, e.g. Tesseract wrapper) as fallback for non-grid text.

Done when: glyph matching returns exact text on known screens (boot screen, BASIC listing); GIF recording works; OCR works when the optional OCR project is referenced.

## M14. Hardening and 128K  [ ]

- Memory contention and floating bus; virtual on-screen keyboard polish; rewind; port decoding accuracy; 128K model (bank switching 0x7FFD, AY-3-8912, 70,908 T-state frames).

Done when: contention test programs (from z80test/other suites) pass; 128K game snapshots run.

## Suggested agent kickoff per milestone

> Implement milestone M<N> from `docs/BUILD_ORDER.md`. Read AGENTS.md, the listed specs and reference docs first. Propose a short plan,
> write tests first, implement in small commits, run the acceptance tests, and report what passes and what does not.
