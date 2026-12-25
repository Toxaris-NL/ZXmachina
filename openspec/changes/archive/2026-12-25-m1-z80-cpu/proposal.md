# Proposal

## Why

Milestone M1 (`docs/BUILD_ORDER.md`) implements the Z80 CPU core and disassembler, which are required before building the 48K machine, memory map, and ULA in M2. With M0 scaffolding complete and all CPU oracle suites (`SingleStepTests`, `zexdoc`, `zexall`, `Fuse`) in place, we can now build and validate the CPU against them.

## What Changes

- Implement `Cpu<TBus> where TBus : struct, IBus` in `ZXmachina.Core.Z80` using bit-field decoding (`x`/`y`/`z`/`p`/`q`) and shared decode tables (no 256-case switch per prefix).
- Implement all documented and undocumented Z80 instructions: unprefixed, `CB`, `ED`, `DD`/`FD` (`IX`/`IY`, `IXH`/`IXL`/`IYH`/`IYL`), and `DDCB`/`FDCB` (including `SLL`, `IN F,(C)`, `OUT (C),0`, `DDCB`/`FDCB` register copies, and `ED` duplicates/NOPs).
- Implement interrupts (`IM 0`/`1`/`2`, `NMI`, `EI` one-instruction delay), `HALT`, `R` register increments (preserving bit 7), `WZ`/`MEMPTR`, and `Q` factor for `SCF`/`CCF` `X`/`Y` flags.
- Model every memory read/write, port I/O, internal `Tick`, and `Contend` hook through `IBus` in exact M-cycle order.
- Implement a Z80 disassembler in `ZXmachina.Core.Z80` sharing the decode tables with the CPU, producing z88dk/SkoolKit-style mnemonics, operands, and instruction byte lengths.
- Add unit tests and `[Trait("Category", "Oracle")]` test harnesses for `SingleStepTests` (`v1/*.json`, including registers, RAM, and per-cycle bus activity), `zexdoc`/`zexall` (CP/M BDOS functions 2 and 9 trap at `0x0005`), and `Fuse` (`tests.in`/`tests.expected`).
- Tick M1 in `docs/BUILD_ORDER.md` once all acceptance tests pass (`z80test` `z80full` remains deferred to M2/M7 as noted in `BUILD_ORDER.md`).

## Capabilities

### New Capabilities

None. Both `cpu` and `bus-timing` capabilities are already defined in `openspec/specs/`.

### Modified Capabilities

None. All requirements in `openspec/specs/cpu/spec.md` and `openspec/specs/bus-timing/spec.md` remain unchanged (`skip_specs: true` is set in `.openspec.yaml`).

## Impact

- `src/ZXmachina.Core/Z80/` — adds `Cpu.cs`, `Decode.cs`, `Alu.cs`, `Disassembler.cs` (and updates `Regs.cs` only if needed for `P` / NMOS `IFF2` edge cases).
- `src/ZXmachina.Core/IBus.cs` — remains the sole interface for CPU memory, ports, `Tick`, and `Contend` (no breaking changes planned; see `design.md` for cycle-observation in tests).
- `tests/ZXmachina.Tests/` — adds fast unit tests (decode, flags, disassembler, interrupts) and `[Trait("Category", "Oracle")]` runners for SingleStepTests, zexdoc/zexall, and Fuse.
- `docs/BUILD_ORDER.md` — tick M1 upon completion (and update `docs/reference/z80.md` if any "verify" item is clarified against SingleStepTests).
