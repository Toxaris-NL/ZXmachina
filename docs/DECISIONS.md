# Decisions and open questions

## Decided
- C# on .NET 10; solution `ZXmachina.slnx` with projects `src/ZXmachina.*`; core has no I/O (AGENTS.md).
- GUI: Avalonia, native only. Audio and gamepads behind interfaces (`IAudioOutput`, `IGamepadSource`) with SDL or OpenAL backends to be chosen at M8/M11.
- Coding assistants: Google Antigravity (free tier; Gemini Code Assist is no longer available) and GitHub Copilot. `AGENTS.md` is the single rule file: Antigravity loads it natively, and `.github/copilot-instructions.md` points Copilot to it.
- Spec-driven development with OpenSpec-style specs (`openspec/`).
- Test data lives in `testdata/` (data), downloaded tools in `tools/`, scripts in `scripts/`. zexdoc/zexall go in `testdata/zex/`.
- Default tape mode is `accelerated`, which keeps the loading screen visible.
- 48K first; 128K at M14.
- Test framework: xUnit, with slow oracle tests tagged `Category=Oracle`.

## Open (decide before the milestone)
| Question | Needed by | Notes |
|---|---|---|
| Generic `Cpu<TBus>` (struct bus) vs plain `IBus` field | M1 | Start generic; benchmark both once zexall runs, see docs/CSHARP_NOTES.md |
| Audio/gamepad backend: SDL (Silk.NET or SDL3 bindings) vs OpenAL | M8 | Check maintenance and Raspberry Pi ARM64 support |
| Image library for PNG/JPG/GIF: ImageSharp (licence terms) vs SkiaSharp (no GIF) vs small custom GIF encoder | M13 | A custom GIF encoder is small and avoids licence questions |
| OCR backend: Tesseract wrapper vs a pure .NET option | M13 | Isolated in `ZXmachina.Ocr` either way |
| JSON-RPC: StreamJsonRpc vs hand-rolled `System.Text.Json` | M12 | Hand-rolled is ~200 lines and has no dependency |
| Contention model granularity (per-access vs per-cycle) | M14 | The `IBus` API supports either |
| Palette defaults / CRT-style filters | M4 | Keep the palette configurable |
| Whether to ship the OpenSE ROM in the repo | M2 | Check licence; see docs/ROMS.md |
| Auto-start (`LOAD ""`) behaviour on tape open | M7 | Config flag `tape.autostart` |
| Debugger expression syntax for conditions | M5 | Small grammar: registers, memory `[addr]`, comparison, `&&`, `||` |
| Symbol file format for the disassembler | M5 | Probably z88dk `.map` and a simple `name = addr` list |
