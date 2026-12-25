# Tasks

## 1. Decode Tables, ALU, CPU Skeleton, and Unprefixed Opcodes

- [x] 1.1 Implement `src/ZXmachina.Core/Z80/Decode.cs` with `x`/`y`/`z`/`p`/`q` bit-field helpers and shared lookup tables (`r`, `rp`, `rp2`, `cc`, `alu`, `rot`, `im`) and verify with unit tests for bit-field extraction and register/condition decoding
- [x] 1.2 Implement `src/ZXmachina.Core/Z80/Alu.cs` with pure byte-level ALU operations (`ADD`, `ADC`, `SUB`, `SBC`, `AND`, `XOR`, `OR`, `CP`, `INC`, `DEC`, `DAA`, `CPL`, `NEG`, `RLC`/`RRC`/`RL`/`RR`/`SLA`/`SRA`/`SLL`/`SRL`) and `SZXY`/`Parity` tables, verified by unit tests covering carry, half-carry, overflow, and `X`/`Y` flags
- [x] 1.3 Implement `src/ZXmachina.Core/Z80/Cpu.cs` (`Cpu<TBus> where TBus : struct, IBus`) with `Reset()`, `Step()`, `IBus` M-cycle helpers (`Contend`, `Read`, `Write`, `PortIn`, `PortOut`, `Tick`), `R` register M1 increment (preserving bit 7), `WZ`, `Q`, and all unprefixed (`x=0..3`) opcodes; verify with unit tests on `FlatBus` and `dotnet build -warnaserror`

## 2. Prefixed Opcodes (`CB`, `ED`, `DD`/`FD`, `DDCB`/`FDCB`)

- [x] 2.1 Implement `CB` prefix execution (`rot[y]`, `BIT`, `RES`, `SET`) including `SLL` and `BIT n,(HL)` `X`/`Y` flags from `WZ` high byte; verify with unit tests
- [x] 2.2 Implement `ED` prefix execution (`IN`/`OUT (C)`, `IN F,(C)`, `OUT (C),0`, `ADC`/`SBC HL,rp`, `LD (nn),rp`/`LD rp,(nn)`, `NEG`, `RETN`/`RETI`, `IM`, `LD I,A`/`LD R,A`/`LD A,I`/`LD A,R`, `RRD`/`RLD`, block `LDI`..`OTDR`, and `ED` NOP/duplicate slots) with exact `WZ` and `X`/`Y` behavior; verify with unit tests
- [x] 2.3 Implement `DD`/`FD` (`IX`/`IY`, `IXH`/`IXL`/`IYH`/`IYL`, `LD H/L,(IX+d)` exception, NOP-like fallback on non-HL opcodes) and `DDCB`/`FDCB` (displacement before opcode, copy-to-register for `z != 6` except `BIT`, `BIT n,(IX+d)` `X`/`Y` from high byte of `IX+d`); verify with unit tests

## 3. Interrupts, `HALT`, and Hidden State Accuracy

- [x] 3.1 Implement maskable interrupt handling (`IM 0`/`1`/`2`), `NMI` (`0x0066`, preserving `IFF2`), `EI` one-instruction delay (`EiPending`), `HALT` NOP-cycle stepping and PC advance on interrupt, and `SCF`/`CCF` `Q`-factor `X`/`Y` calculation; verify with unit tests covering `EI` delay, `IM 0`/`1`/`2`, `NMI`/`RETN`, and `HALT`

## 4. Disassembler

- [x] 4.1 Implement `src/ZXmachina.Core/Z80/Disassembler.cs` sharing `Decode.cs` tables, returning formatted z88dk/SkoolKit-style mnemonic/operands and byte length for unprefixed, `CB`, `ED`, `DD`/`FD`, and `DDCB`/`FDCB` instructions without touching `IBus`; verify with unit tests including `DD CB 05 06` → `RLC (IX+5)` (length 4)

## 5. Oracle Test Harnesses and M1 Acceptance Verification

- [x] 5.1 Implement `SingleStepTests` (`testdata/singlesteptests/v1/*.json`) runner (`[Trait("Category", "Oracle")]`) checking final registers, RAM, and per-cycle bus activity (respecting exclusions in `docs/TESTING.md`); run `dotnet test -c Release --filter "Category=Oracle"` (or targeted filter) and verify all `v1/*.json` suites pass
- [x] 5.2 Implement CP/M harness (`FlatBus`, BDOS `C=2`/`C=9` trap at `0x0005`, warm boot at `0x0000`) for `zexdoc.com` and `zexall.com` (`[Trait("Category", "Oracle")]`) and verify both complete with all tests `OK`
- [x] 5.3 Implement `Fuse` (`testdata/fuse/tests.in`, `tests.expected`) runner (`[Trait("Category", "Oracle")]`) checking final registers, memory, events, and T-states, and verify all Fuse tests pass
- [x] 5.4 Run `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `dotnet test --filter "Category!=Oracle"`, and `dotnet test -c Release --filter "Category=Oracle"`, update `docs/reference/z80.md` for any resolved "verify" items, and tick M1 `[x]` in `docs/BUILD_ORDER.md`

## Workflow follow-up

- Commit after each milestone step per `docs/BUILD_ORDER.md` (`1` through `5`).
- Archive the change once M1 acceptance tests pass and review is complete.
