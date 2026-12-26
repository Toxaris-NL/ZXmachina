# Design

## Context

See `proposal.md` for scope and `openspec/specs/memory-map/spec.md`, `openspec/specs/ula-video/spec.md`, and `openspec/specs/bus-timing/spec.md` for requirements. `ZXmachina.Core` currently has `Cpu<TBus>`, `Timing`, and `IBus`; `ZXmachina.Control` and `ZXmachina.Cli` are scaffolding placeholders.

## Goals / Non-Goals

**Goals:**
- Banking-ready 48K memory map (`Memory48K`) with ROM write protection, 16,384-byte validation, and `Peek`/`Poke` (`rom_writable`).
- Accurate 48K ULA timing (224 × 312 = 69,888 T-states, 32 T-state `INT` at T-state 0, 16-frame flash toggle, progressive beam rendering for mid-frame border stripes).
- Zero-allocation `Machine.RunFrame()` hot path (`Cpu<MachineBus>` devirtualized via `readonly struct MachineBus : IBus`).
- Headless PNG export via `ZXmachina.Control` and `zxmachina run` CLI command.
- Pixel-exact golden boot-screen test (`(c) 1982 Sinclair Research Ltd`) and hand-built RAM test program.

**Non-Goals:**
- Memory contention delays or floating bus (M14; `Contend` remains a no-op hook, unclaimed ports return `0xFF`).
- Keyboard matrix input (M3), tape loading (M7), beeper audio resampling (M8), or Avalonia GUI (M4).
- Full TOML config validation for future milestones' sections (M4/M12).

## Decisions

### 1. Banking-ready `Memory48K`
- **Decision:** Represent the 64K address space as four 16K page slots (`byte[4][16384]` references + `bool[4] writable`), mapping slot 0 to the 16K ROM (`writable = false`) and slots 1–3 to 3 × 16K RAM banks (`writable = true`).
- **Rationale:** Satisfies `memory-map/spec.md` ("Banking-ready") so 128K bank switching in M14 only updates slot references without changing `Cpu<TBus>`. `Peek(addr)` and `Poke(addr, val, romWritable)` index the same slots without advancing T-states or triggering bus hooks.
- **ROM loading:** `Machine` (or `Memory48K.LoadRom(ReadOnlySpan<byte>, string? sourceName)`) validates `data.Length == 16_384`, throwing `ArgumentException` naming the file if not.

### 2. Progressive beam rendering (`Ula` + `Renderer` + `Palette`)
- **Decision:** `Ula` tracks `FrameTState` (`0..69887+`), `AbsoluteTState`, `FrameCount`, `FlashInverted` (`(FrameCount / 16) % 2 == 1`), `BorderColor` (`0..7`), `MicOut`, and `EarOut`. `Renderer` holds a preallocated `uint[]` framebuffer (`352 × 296` by default for 48L/48R/48T/56B border, configurable via `BorderSize`) in `0xAARRGGBB` (`Bgra8888` on little-endian).
- **Beam sync:** `Renderer.RenderUpTo(int targetTState, ...)` advances from the last rendered T-state to `min(targetTState, 69888)` whenever `PortOut(0xFE)` changes border color and at the end of `RunFrame()`. Each T-state in the visible window writes 2 pixels (border color outside lines `64..255` T-states `24..151`, or 8 bitmap+attribute pixels per 4 T-states / 2 pixels per T-state inside the active 256×192 area).
- **Rationale:** Zero per-frame allocations, supports mid-frame border stripes (`ula-video/spec.md`), and directly produces `Bgra8888` pixels ready for both PNG export and Avalonia `WriteableBitmap` in M4.

### 3. `Machine` and `RunFrame()` overshoot rule
- **Decision:** `Machine` owns `Cpu<MachineBus>`, `Memory48K`, `Ula`, `Renderer`, and `MachineConfig`. `RunFrame()` executes `Cpu.Step()` while `Ula.FrameTState < 69_888`:
  - `Ula` asserts `Cpu.SetInterrupt(true)` while `Ula.FrameTState < 32`, and clears it (`false`) once `Ula.FrameTState >= 32`.
  - When `Ula.FrameTState >= 69_888`, `Ula.EndFrame()` subtracts `69_888` (preserving any single-instruction overshoot into the next frame) and increments `FrameCount`.
- **Rationale:** Keeps `AbsoluteTState` exact and monotonic while matching real Z80 frame boundaries.

### 4. PNG encoding and CLI (`Control` and `Cli`)
- **Decision (PNG):** Implement a minimal, deterministic PNG writer in `ZXmachina.Control.PngEncoder` using .NET's built-in `System.IO.Compression.ZLibStream` and `System.IO.Hashing.Crc32` (or standard CRC32) to write 32-bit RGBA PNGs.
- **Alternative considered:** Adding `SixLabors.ImageSharp` now. Deferred until M13 (JPG/GIF) to avoid licensing/dependency overhead when M2 only needs PNG.
- **Decision (Config & CLI):** Use `Tomlyn` (allowed in `Control` per `docs/ARCHITECTURE.md`, pinned exact stable version) to read `[rom].rom48` and `[video]` settings from `zxmachina.toml` (with fallback to `roms/` if absent), and `System.CommandLine` (or clean command-line parsing if `System.CommandLine` has no stable 2.0 release; verify stable NuGet availability during apply) in `ZXmachina.Cli` for `zxmachina run --rom <file> --frames <n> --screenshot <out.png>`.

## Risks / Trade-offs

- **Exact 32 T-state `INT` pulse vs. instruction overshoot** → If an instruction starts at T-state 0 while `INT` is asserted, `Cpu.Step()` accepts the interrupt at the start of that step (since `INT` was asserted at T-state 0). Clearing `INT` once `FrameTState >= 32` prevents double-triggering on `EI` within the same frame if `IM 1` handler takes ≥ 32 T-states (standard 48K ROM `0x0038` takes > 32 T-states before `EI; RET`).
- **Golden boot-screen PNG generation** → On first run with `ZXMACHINA_UPDATE_GOLDEN=1`, inspect the generated `tests/ZXmachina.Tests/Golden/boot48k.png` (and verify `(c) 1982 Sinclair Research Ltd` is readable on screen) before committing it as the pixel-exact golden reference.
