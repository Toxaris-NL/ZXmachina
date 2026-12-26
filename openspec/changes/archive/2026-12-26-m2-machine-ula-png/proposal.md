# Proposal

## Why

Milestone M2 (`docs/BUILD_ORDER.md`) connects the validated M1 Z80 CPU to a real ZX Spectrum 48K memory map, ULA, and headless framebuffer renderer, enabling the machine to boot the 48K ROM and export PNG screenshots from the CLI.

## What Changes

- Implement `Memory48K` in `ZXmachina.Core.Memory` with a 16K read-only ROM at `0x0000-0x3FFF` (exact 16,384-byte validation), 48K RAM at `0x4000-0xFFFF`, `Peek`/`Poke` (`rom_writable` support), and a banking-ready page table structure for 128K later.
- Implement `Palette`, `Ula`, and `Renderer` in `ZXmachina.Core.Video` for 224 x 312 frames (69,888 T-states), frame-start 32 T-state `INT`, port `0xFE` decoding (border bits 0–2, MIC bit 3, speaker bit 4, keyboard/EAR read stubs), flash toggling every 16 frames, and border + 256x192 bitmap/attribute rendering.
- Implement `Machine` and `MachineConfig` in `ZXmachina.Core` wiring `Cpu<MachineBus>`, `Memory48K`, `Ula`, and `Renderer` with `Reset()`, `RunFrame()`, `Framebuffer`, `Peek`/`Poke`, and absolute + per-frame T-state counters.
- Implement minimal TOML ROM/video config loading (`zxmachina.toml` with `roms/` fallback) and PNG framebuffer encoding in `ZXmachina.Control`.
- Implement `zxmachina run --rom <file> --frames <n> --screenshot <out.png>` in `ZXmachina.Cli`.
- Add unit tests, a hand-built RAM program test, and a golden boot-screen PNG test (`(c) 1982 Sinclair Research Ltd`) in `tests/ZXmachina.Tests/`, and tick M2 in `docs/BUILD_ORDER.md`.

## Capabilities

### New Capabilities

None. `memory-map`, `ula-video`, and `bus-timing` are already defined in `openspec/specs/`.

### Modified Capabilities

None. All requirements in `openspec/specs/memory-map/spec.md`, `openspec/specs/ula-video/spec.md`, and `openspec/specs/bus-timing/spec.md` remain unchanged (`skip_specs: true` is set in `.openspec.yaml`).

## Impact

- `src/ZXmachina.Core/` — adds `Memory/Memory48K.cs`, `Video/Palette.cs`, `Video/Ula.cs`, `Video/Renderer.cs`, `Machine.cs`, `MachineConfig.cs`.
- `src/ZXmachina.Control/` — adds PNG encoder (using `System.IO.Compression.ZLibStream`, zero new external packages) and minimal TOML config/ROM loader (`Tomlyn` if added, or minimal parser; see `design.md`).
- `src/ZXmachina.Cli/` — adds `run` command (`System.CommandLine` or minimal CLI parser; see `design.md`).
- `tests/ZXmachina.Tests/` — adds `Memory48KTests.cs`, `UlaTests.cs`, `MachineTests.cs`, and `Golden/boot48k.png` reference test.
- `docs/BUILD_ORDER.md` — tick M2 once acceptance tests pass.
