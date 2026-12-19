# Architecture

## Principles

1. **Headless-first.** `ZXmachina.Core` has no window, audio, files or threads. Every client (GUI, CLI, remote scripts) uses the same commands.
2. **Deterministic core.** No clocks, no randomness, no allocation-dependent behaviour. Identical inputs give identical frames. This enables tests, replay, rewind
   and search-based tooling.
3. **Single-threaded core, threaded app.** One session thread owns the `Machine`. Everything else talks to it over channels.
4. **Time is T-states.** Frame pacing, audio and tape are driven by T-state timestamps, never wall-clock inside the core.
5. **Debug access is separate from CPU access.** `Peek`/`Poke` versus `IBus.Read`/`Write`.

## Projects

```
src/
  ZXmachina.Formats    (no packages)      bytes <-> models: Tap, Tzx, Sna, Z80 snapshot, Scr; ByteReader; ZxFormatException
  ZXmachina.Core       -> Formats         Z80, bus, memory, ULA, keyboard, joystick, beeper log, tape deck, machine, debugger,
                                          input queue, snapshots
  ZXmachina.Text       -> Core            screen -> text (glyph match); OCR lives in an optional project/package
  ZXmachina.Control    -> Core, Formats,  Command/Reply types, Session thread, JSON-RPC server, image encoding (png/jpg/gif), config
                          Text
  ZXmachina.Cli        -> Control         `zxmachina` headless binary
  ZXmachina.App        -> Control         `zxmachina-gui` Avalonia app
tests/
  ZXmachina.Tests      xUnit: unit, golden and oracle tests
```

Dependency direction only goes down the list. Core never references Control, Cli or App. (Optional later: `ZXmachina.Ocr` for the OCR backend and
`ZXmachina.Audio` for the host audio/gamepad layer, both referenced only by App/Cli.)

### Allowed packages (add only when the milestone needs them; latest stable, then pin)

| Project | Allowed |
|---|---|
| Formats | none |
| Core | none (analyzers such as `Microsoft.CodeAnalysis.BannedApiAnalyzers` are fine) |
| Text | none (OCR backend in its own optional project) |
| Control | `Tomlyn` (config), `StreamJsonRpc` or `System.Text.Json` by hand, an image library for PNG/JPG/GIF (ImageSharp: check its licence terms; SkiaSharp has no GIF encoder) |
| Cli | `System.CommandLine` |
| App | `Avalonia` (+ Desktop, Themes.Fluent, Diagnostics in Debug), `CommunityToolkit.Mvvm`; audio and gamepad via SDL or OpenAL bindings (e.g. Silk.NET; verify current maintenance) |
| Tests | `xunit`, `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio` |

### Core folder layout (target)

```
ZXmachina.Core/
  IBus.cs, FlatBus.cs, Constants.cs
  Z80/        Regs.cs, Flags.cs, Cpu.cs (execute), Decode.cs (x/y/z/p/q), Alu.cs, Disassembler.cs
  Memory/     Memory48K.cs (ROM write-protected; later 128K paging; Peek/Poke)
  Video/      Ula.cs (frame timing, interrupt, port 0xFE), Renderer.cs (framebuffer), Palette.cs
  Input/      KeyboardMatrix.cs, Key.cs, Joystick.cs, InputQueue.cs
  Audio/      BeeperLog.cs (EAR/MIC toggle events with T-state stamps)
  Tape/       TapeDeck.cs (pulse player/recorder), TapeTraps.cs, TapeModel.cs
  Debug/      Debugger.cs (breakpoints, watchpoints, trace ring, step/run-until)
  Machine.cs  owns all of the above; RunFrame(); SaveState()/RestoreState()
```

## Core API (sketch, target shape)

```csharp
public sealed class Machine
{
    public Machine(MachineConfig config, Roms roms);
    public void Reset();
    public FrameResult RunFrame();                    // 69,888 T-states (48K); stops early on a breakpoint
    public StopReason RunUntil(StopCondition stop);
    public StopReason Step();                         // one instruction
    public ReadOnlySpan<uint> Framebuffer { get; }    // incl. border (BGRA/RGBA, see Video/Renderer.cs)
    public ReadOnlySpan<AudioEvent> DrainAudioEvents();   // (frameTState, level)
    public void Key(Key key, bool down);
    public void SetJoystick(JoystickKind kind, JoystickState state);
    // debugger (never advances time)
    public byte Peek(ushort address);
    public void Poke(ushort address, byte value);
    public Regs Registers { get; set; }
    // snapshots
    public MachineState SaveState();                  // in-memory, fast, exact
    public void RestoreState(MachineState state);
    public byte[] ToSnapshot(SnapshotFormat format);
    public void LoadSnapshot(ReadOnlySpan<byte> data);
}
```

The CPU is `Cpu<TBus> where TBus : struct, IBus` (or a sealed `Cpu` over a sealed bus class if profiling shows it does not matter). See `docs/CSHARP_NOTES.md`.

## Application architecture

```
        ZXmachina.App (Avalonia)               zxmachina (CLI)            remote script
   screen | debugger | keyboard | tape UI       headless runner         (TCP/stdio JSON-RPC)
              │                                     │                          │
              └──────────────── Command channel ────┴──────────────────────────┘
                                       │
                              ┌────────▼─────────┐
                              │ Session thread   │  owns Machine; paces frames (50 Hz or uncapped);
                              │ (ZXmachina.      │  applies commands between frames/instructions;
                              │  Control)        │  publishes Events (frame, audio, debug state)
                              └────────┬─────────┘
                                       ▼
                                 ZXmachina.Core
```

- **Commands** are records (`PokeCommand(addr, value)`, `TypeCommand(text, ...)`, ...) with request ids, sent over a `System.Threading.Channels.Channel<T>`.
  The JSON-RPC server maps JSON onto the same records. The GUI sends the same commands.
- **Pacing.** Real-time: sleep to 50.08 Hz (or follow audio buffer fill). Uncapped: run frames back to back, no audio. The core never knows.
- **GUI threading.** The session thread publishes frames/events; the UI marshals with `Dispatcher.UIThread.Post`. The UI never touches the `Machine`.
  Frame handoff: double-buffered framebuffer so the UI copies into a `WriteableBitmap` without locking the emulator.
- **Audio.** The core emits beeper toggle events with T-state stamps. The App resamples (band-limited, blip-buf style) into the host audio ring buffer.
- **Config** (`zxmachina.toml`): ROM paths, load mode, key mapping, joystick bindings, palette, window options.

## Tape architecture

The tape deck is a state machine producing the EAR level as a function of the T-state. Three load modes:

| Mode | Behaviour | Shows loading screen/border? |
|---|---|---|
| `realtime` | pulses at true speed | yes, as on hardware |
| `accelerated` (default) | same pulses, but while the deck is playing the session runs uncapped and mutes audio | yes (the real ROM loader runs) |
| `instant` | trap at the LD-BYTES entry copies the block directly | result appears when the block is loaded |

`instant` falls back to real time if the loader is not the ROM's. TAP saving traps SA-BYTES and appends blocks to an in-memory TAP; EAR/MIC capture for custom
savers comes later.

## Input and output streaming

- **Input:** `TypeText` is a frame-based queue of key events with hold/gap lengths; shifts are generated from a text-to-keys table. A *wait-for-key-request* trigger
  fires when the ROM is polling for input (KEY-INPUT trap or a keyboard-polling heuristic) so scripts do not rely on fixed delays.
- **Output:** (1) print hook on `RST 0x10` captures character codes exactly; (2) screen-to-text by matching 8x8 cells against the active font (CHARS system variable);
  (3) optional OCR; (4) images: SCR, PNG, JPG, GIF (frame recorder).

## Threading summary

Core: none. Session: 1 thread. App: UI thread + session thread + audio callback thread. Remote server: its own task(s), forwarding to the session over a channel.

## Error handling

Format parsers throw `ZxFormatException` only. Machine operations on invalid input return result types or throw argument exceptions at API boundaries. Nothing in
Core or Formats crashes on bad tapes, snapshots or API payloads (they are untrusted).
