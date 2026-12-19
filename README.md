# ZXmachina

A ZX Spectrum emulator in C# (.NET 10) with an Avalonia desktop GUI. Headless-first: debugger, scripting, screen/text capture and tape handling are available
from a CLI and a remote-control API as well as from the GUI.

Status: **scaffolding, milestone 0**. See [`docs/BUILD_ORDER.md`](docs/BUILD_ORDER.md).

## Goals

- Z80 with undocumented behaviour, 48K Spectrum first, 128K later
- Debugger: registers, disassembly, breakpoints/watchpoints, read/write memory while running, dumps
- Formats: read `.z80`, `.sna`, `.tap`, `.tzx`; write `.z80`, `.sna`, `.tap`, `.scr`
- Tape loading in real time, accelerated, or instant; the loading screen is shown while loading
- Keyboard (host mapping and virtual), Kempston, Sinclair 1/2 and Cursor joysticks
- Scripted input ("type this") and output capture: text (print hook, font matching, optional OCR), SCR, PNG, JPG, GIF
- Native GUI (Avalonia), Windows / Linux / macOS / Raspberry Pi

## Quick start

```
scripts/fetch-testdata.ps1        # Windows (PowerShell)   |   scripts/fetch-testdata.sh   # Linux/macOS
dotnet build
dotnet test --filter "Category!=Oracle"
dotnet run --project src/ZXmachina.Cli
```

The test project uses floating package versions for the first restore; pin them afterwards (see `AGENTS.md`).
ROMs: see [`roms/README.md`](roms/README.md).

## Repository map

| Path | What |
|---|---|
| `AGENTS.md`, `.github/` | Rules for coding agents (Antigravity, Copilot); `AGENTS.md` is the source of truth |
| `docs/` | Architecture, build order, testing, workflow, C# notes, reference material |
| `openspec/` | Specifications per capability (spec-driven development) |
| `src/` | Projects (see `docs/ARCHITECTURE.md`) |
| `tests/` | xUnit tests, including slow oracle suites |
| `roms/` | ROM images (original ROM not committed) |
| `testdata/` | Test suites and sample files (downloaded, not committed) |
| `tools/` | Downloaded dev tools (z88dk, ...) |
| `scripts/` | Fetch and helper scripts |
