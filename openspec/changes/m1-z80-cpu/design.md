# Design

## Context

See `proposal.md` for motivation and scope, and `openspec/specs/cpu/spec.md` and `openspec/specs/bus-timing/spec.md` for behavioral requirements. Existing scaffolding in `ZXmachina.Core`:

- `src/ZXmachina.Core/Z80/Flags.cs` — bit masks (`C`, `N`, `PV`, `X`, `H`, `Y`, `Z`, `S`).
- `src/ZXmachina.Core/Z80/Regs.cs` — `Regs` struct (`AF`, `BC`, `DE`, `HL`, shadow pairs, `IX`, `IY`, `SP`, `PC`, `I`, `R`, `WZ`, `Iff1`, `Iff2`, `IM`, `Halted`, `Q`, `EiPending`).
- `src/ZXmachina.Core/IBus.cs` — `Read`, `Write`, `PortIn`, `PortOut`, `Tick`, and default no-op `Contend`.
- `src/ZXmachina.Core/FlatBus.cs` — 64K flat memory bus (`TStates` incremented by `Tick`).
- `BannedSymbols.txt` + `BannedApiAnalyzers` enforce determinism and no I/O in `ZXmachina.Core`; `Directory.Build.props` enforces `AllowUnsafeBlocks=false` and `TreatWarningsAsErrors=true`.

## Goals / Non-Goals

**Goals:**
- Cycle-accurate-enough Z80 emulation passing `SingleStepTests` (`v1/*.json`), `zexdoc`, `zexall`, and `Fuse` (`tests.in`/`tests.expected`).
- Zero heap allocations in the `Cpu<TBus>.Step()` hot path (no LINQ, no boxing, no string formatting).
- Shared bit-field decode tables (`x`/`y`/`z`/`p`/`q`) powering both instruction execution and disassembly.
- Complete M-cycle `IBus` sequencing (`Contend`, `Read`/`Write`/`PortIn`/`PortOut`, `Tick`) ready for M14 memory contention.

**Non-Goals:**
- Implementing 48K ULA memory contention delays or floating bus (M14; `Contend` remains a no-op hook in M1).
- Running `z80test` `.tap` files (requires machine/ULA/tape in M2–M7).
- Hand-writing 256-case `switch` statements per prefix (prohibited by `AGENTS.md` rule 5).

## Decisions

### 1. Generic `Cpu<TBus>` over `struct, IBus`
- **Decision:** Implement `public sealed class Cpu<TBus> where TBus : struct, IBus` holding `private TBus _bus;` and `public Regs Regs;` (plus `Reset()`, `Step()`, `RequestInterrupt(bool active)` / `Nmi()`, etc.).
- **Rationale:** Matches `IBus.cs` XML docs and `docs/CSHARP_NOTES.md`; allows the JIT to devirtualize and inline every bus call in Release builds, while enabling specialized test buses (`SingleStepTestBus`, `FuseTestBus`, `CpmBus`) with zero interface-dispatch overhead.
- **Alternative considered:** Non-generic `Cpu` holding `IBus`. Rejected to avoid virtual dispatch on every memory/port/tick call in the 3.5 MHz hot loop.

### 2. Shared bit-field decode tables (`Decode.cs`)
- **Decision:** Centralize `x`/`y`/`z`/`p`/`q` bit-field extraction and lookup tables (`r`, `rp`, `rp2`, `cc`, `alu`, `rot`, `im`, instruction descriptor/formatting tables) in `src/ZXmachina.Core/Z80/Decode.cs`, consumed by both `Cpu<TBus>` and `Disassembler`.
- **Rationale:** Enforces `AGENTS.md` rule 5 and `cpu/spec.md` ("sharing the decode tables with the CPU"), preventing drift between execution and disassembly for undocumented opcodes (`IXH`/`IXL`/`IYH`/`IYL`, `SLL`, `DDCB`/`FDCB` copy-to-register, `ED` duplicates/NOPs).

### 3. M-cycle bus sequencing (`Contend` / `Tick` / `Read` / `Write` / `PortIn` / `PortOut`)
- **Decision:** Model each M-cycle explicitly:
  - **M1 opcode fetch:** `Contend(pc, 4)` → `Read(pc)` → `Tick(4)` (incrementing `R` bits 0–6, preserving bit 7); extra internal ticks (e.g., `+1` or `+2` on `INC rp`, `EX (SP),HL`, `LD SP,HL`, etc.) call `Contend(addr, t)` + `Tick(t)` at the exact cycle `SingleStepTests` / Z80 hardware places them.
  - **Memory read/write:** `Contend(addr, 3)` → `Read(addr)`/`Write(addr, val)` → `Tick(3)`.
  - **Port I/O:** `Contend(port, 4)` → `PortIn(port)`/`PortOut(port, val)` → `Tick(4)`.
  - **DD/FD + CB (`DDCB`/`FDCB`):** Fetch prefix (`M1`), fetch `CB` (`M1`), fetch displacement `d` (`3` T-states), fetch final opcode (`3` T-states + `2` internal T-states before operand read/write, matching Z80 hardware and `SingleStepTests` without incrementing `R` on data fetches).
- **Rationale:** Keeps `IBus` minimal (no `ReadOpcode` vs `Read` split needed in `IBus`) while allowing `SingleStepTestBus` and `FuseTestBus` to record exact cycle lists and T-state timestamps. If `SingleStepTests` cycle matching reveals a need to distinguish M1 refresh cycles (`IR`) in the test harness, `Cpu<TBus>` can either expose an optional internal/test hook or `SingleStepTestBus` can reconstruct M1 refresh from instruction boundaries.

### 4. Flags, `Alu.cs`, `WZ`, and `Q` / `P`
- **Decision:** Implement pure byte-level ALU helpers (`Alu.cs`) using precomputed `Parity` / `SZXY` lookup tables (`ReadOnlySpan<byte>`) for speed and exact `X`/`Y` flag bits. Track `Q` (`Regs.Q`) as `F` after any instruction that modifies `F`, else `0` (and verify against `SingleStepTests` whether an extra `P` flag is needed when `F == 0`—note `(0 ^ F) & 0x28 == F & 0x28`, so `Q = 0` is algebraically equivalent for `SCF`/`CCF`, while `SingleStepTests` `final.p` comparison may map from `Q` or a `bool P` field if asserted directly).
- **Rationale:** Grounded in `docs/reference/z80.md` and `testdata/singlesteptests/README.MD`. Any edge cases flagged "verify" in `docs/reference/z80.md` (e.g., `SCF`/`CCF`, block instruction `X`/`Y` and `WZ`, `LD A,I`/`LD A,R` + interrupt `P/V`) will be verified against `SingleStepTests` and documented back in `docs/reference/z80.md`.

### 5. Disassembler (`Disassembler.cs`)
- **Decision:** Provide a non-allocating or minimal-allocation `Disassembler.Disassemble(ReadOnlySpan<byte> bytes, ushort address, ...)` (plus a helper returning formatted string, byte length, and operand metadata) using `Decode.cs` tables, formatting in z88dk/SkoolKit style (uppercase mnemonics, `(IX+d)`/`(IX-d)` signed hex/decimal displacement matching `cpu/spec.md` `RLC (IX+5)`).
- **Rationale:** Never touches `IBus` or T-states (safe for debugger `Peek` in M5).

### 6. Oracle test harnesses (`[Trait("Category", "Oracle")]`)
- **Decision:**
  - `SingleStepTestsRunner`: streams `testdata/singlesteptests/v1/*.json` using `System.Text.Json`, initializes `Cpu<SingleStepTestBus>`, runs one `Step()`, asserts final registers (`A`, `F`, `BC`, `DE`, `HL`, `AF'`, `BC'`, `DE'`, `HL'`, `IX`, `IY`, `SP`, `PC`, `I`, `R`, `WZ`, `IFF1`, `IFF2`, `IM`, `EI`, `Q`), final sparse RAM, and `cycles` bus sequence (respecting documented exclusions in `docs/TESTING.md`).
  - `ZexTests`: loads `testdata/zex/zexdoc.com` and `zexall.com` at `0x0100` in `FlatBus`, traps `PC == 0x0005` (BDOS `C=2` char in `E`, `C=9` `$`-terminated string at `DE`, then `RET`), stops at `PC == 0x0000`, asserts all test lines report `OK` and zero `ERROR`.
  - `FuseTests`: parses `testdata/fuse/tests.in` and `tests.expected`, executes via `FuseTestBus` recording `MC`/`MR`/`MW`/`PR`/`PW` events with T-state timestamps, and asserts registers, memory, events, and total T-states.
- **Rationale:** Missing oracle files fail with a clear message pointing to `scripts/fetch-testdata` (per `docs/TESTING.md`). Fast unit tests remain separate so `dotnet test --filter "Category!=Oracle"` stays sub-second.

## Risks / Trade-offs

- **Undocumented edge cases & "verify" items in `docs/reference/z80.md`** → `SingleStepTests` `v1/*.json` has 1,000 randomized cases per opcode/prefix; running it early per step catches flag, `WZ`, `Q`, and cycle-order bugs immediately. Update `docs/reference/z80.md` whenever a "verify" note is confirmed or corrected.
- **Long runtime for `zexall` / `SingleStepTests` in Debug** → Marked `[Trait("Category", "Oracle")]` and run in Release (`dotnet test -c Release --filter "Category=Oracle"`) per `AGENTS.md` and `docs/TESTING.md`.
- **SingleStepTests cycle-level `IR` refresh address & `null` data format** → If `SingleStepTests` cycle assertions require distinguishing M1 refresh T3–T4 (`IR`) from internal `Tick` cycles, keep `IBus` clean and handle M1 refresh tracking via a lightweight bus-event callback or test-bus wrapper without adding overhead to the normal `FlatBus` path.
