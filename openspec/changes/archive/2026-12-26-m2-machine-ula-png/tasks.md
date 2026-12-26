# Tasks

## 1. 48K Memory Map (`Memory48K`)

- [x] 1.1 Implement `src/ZXmachina.Core/Memory/Memory48K.cs` with banking-ready 4 × 16K page slots, ROM write protection (`0x0000-0x3FFF`), 16,384-byte ROM validation naming the file on error, and `Peek`/`Poke` (`rom_writable` support); verify with unit tests in `tests/ZXmachina.Tests/Memory48KTests.cs`

## 2. ULA, Palette, and Progressive Renderer

- [x] 2.1 Implement `src/ZXmachina.Core/Video/Palette.cs` with configurable normal (`0xD7`) and bright (`0xFF`) intensities (black stays `(0,0,0)`) and verify with unit tests
- [x] 2.2 Implement `src/ZXmachina.Core/Video/Ula.cs` and `src/ZXmachina.Core/Video/Renderer.cs` for 224 × 312 (69,888 T-state) frame timing, 32 T-state frame-start `INT`, port `0xFE` decoding (border bits 0–2, MIC bit 3, speaker bit 4, bits 5 & 7 high on read), 16-frame flash toggle, configurable border size (default 352 × 296), and progressive mid-frame beam rendering; verify with unit tests for border stripes, flash phase, and palette

## 3. Machine Integration and Frame Loop

- [x] 3.1 Implement `src/ZXmachina.Core/MachineConfig.cs` and `src/ZXmachina.Core/Machine.cs` wiring `Cpu<MachineBus>`, `Memory48K`, `Ula`, and `Renderer` with `Reset()`, `RunFrame()` (69,888 T-states with overshoot carry), `Framebuffer`, `Peek`/`Poke`, and absolute/per-frame T-state counters; verify with unit tests for frame length, overshoot, unclaimed port `0xFF`, and a hand-built RAM test program

## 4. PNG Export, Config Loading, and CLI (`Control` & `Cli`)

- [x] 4.1 Implement `PngEncoder` in `src/ZXmachina.Control/` using `ZLibStream` and verify round-trip PNG header/dimensions/pixel output with unit tests
- [x] 4.2 Add pinned `Tomlyn` to `ZXmachina.Control` and implement `RomConfigLoader` reading `zxmachina.toml` (`[rom].rom48` and `[video]`, with `roms/` fallback if missing); verify with unit tests
- [x] 4.3 Implement `zxmachina run --rom <file> --frames <n> --screenshot <out.png>` in `src/ZXmachina.Cli/Program.cs` (using `System.CommandLine` if stable or clean CLI arg parsing); verify CLI execution produces a valid PNG for `roms/spec48.rom`

## 5. Golden Boot Screen & M2 Acceptance Verification

- [x] 5.1 Add golden boot-screen test in `tests/ZXmachina.Tests/MachineTests.cs` booting `roms/spec48.rom` for 200 frames, verifying "(c) 1982 Sinclair Research Ltd" is rendered on screen and generating/comparing pixel-exact `tests/ZXmachina.Tests/Golden/boot48k.png`
- [x] 5.2 Run `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, and `dotnet test --filter "Category!=Oracle"`, verify all pass, and tick M2 `[x]` in `docs/BUILD_ORDER.md`

## Workflow follow-up

- Visually inspect `tests/ZXmachina.Tests/Golden/boot48k.png` once generated before archiving.
- Archive the change once review and checks are complete.
