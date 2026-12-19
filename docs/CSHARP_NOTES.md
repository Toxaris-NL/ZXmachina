# C# notes: performance, determinism, Avalonia

## Hot-loop performance

The Z80 at 3.5 MHz is easy for .NET if you avoid the usual traps.

- **Devirtualise the bus.** Make the CPU generic: `sealed class Cpu<TBus> where TBus : struct, IBus` holding a `TBus` field (a struct implementing `IBus`
  that wraps a reference to the machine's memory/ULA). The JIT then specialises and inlines. If you use a plain `IBus` field, expect virtual calls on every access;
  measure before deciding it matters. Mark small helpers `[MethodImpl(MethodImplOptions.AggressiveInlining)]`.
- **No allocations in the loop**: no LINQ, `foreach` over interfaces, lambdas capturing locals, string formatting, boxing, `params`. Preallocate buffers, reuse them.
- **Tables**: static `readonly byte[]` or `ReadOnlySpan<byte>` over `u8` literals (e.g. `static ReadOnlySpan<byte> Parity => [ ... ]`) for parity, flags, timing.
- **Arrays**: index with values already known to be in range (`byte`/`ushort` to a 256/65536-entry array) so bounds checks are removed or cheap.
- **Registers**: keep 8-bit and 16-bit views consistent through properties or explicit pair fields; avoid `Unsafe` tricks (no unsafe rule). Profile first.
- **Build config**: Release for oracle tests (`dotnet test -c Release`). `TieredPGO` is on. For startup-sensitive CLI runs, consider `TieredCompilation` settings only if measured.
- **GC**: server GC and concurrent GC are off in `Directory.Build.props`. A gen2 GC during an audio callback produces glitches, so keep per-frame allocation at zero.

## Determinism

- No `DateTime`, `Stopwatch`, `Random`, `Guid.NewGuid`, `GC` queries, `Environment` in Core (BannedSymbols.txt).
- No `float`/`double` in emulation state (the beeper and renderer use integers; resampling happens in the App). Floating point is deterministic on the same platform but
  not worth the risk across x64/ARM64.
- Iteration order: do not rely on `Dictionary`/`HashSet` ordering in anything that affects emulation. Use arrays or sorted structures.
- Seeds for anything "random" in hardware (floating bus noise, uninitialised RAM pattern) are explicit machine config values.

## Arithmetic and types

- C# promotes `byte`/`ushort` operations to `int`; cast results back explicitly (`(byte)(a + b)`). Unchecked is the default; do not enable `checked`.
- Use `BinaryPrimitives.ReadUInt16LittleEndian` etc. for multi-byte reads.
- Sign extension for relative jumps: `(sbyte)displacement`.
- Flags as `byte` with the masks in `Flags`. Precompute flag tables for ALU operations if profiling asks for it.

## State and snapshots

- Machine state is plain data (structs, arrays). `SaveState()` copies arrays (`Array.Copy`/`AsSpan().CopyTo`); it must not share arrays with the live machine.
- Make `MachineState` a `record` with value semantics for tests where cheap, or compare field by field in test helpers.

## Avalonia (milestone 4 onwards)

- Use a current stable Avalonia 11.x (or newer stable at that time) with `Avalonia.Desktop` and the Fluent theme; `CommunityToolkit.Mvvm` for view-models.
- **Screen**: a custom `Control` that draws a `WriteableBitmap` (`using var fb = bitmap.Lock();` then copy the frame into `fb.Address`; format `Bgra8888`).
  Set `RenderOptions.BitmapInterpolationMode` to `None` for nearest-neighbour scaling. Keep integer-scale and aspect options as view settings.
- **Threads**: only touch controls on the UI thread (`Dispatcher.UIThread.Post`). The session thread hands the UI the latest completed frame (double buffer, atomic swap),
  and the UI invalidates on its own timer (e.g. 60 Hz) or on a posted "new frame" message.
- **Keyboard**: Avalonia `KeyDown`/`KeyUp` give `Key` (logical) and `PhysicalKey` (positional); use `PhysicalKey` for positional mode and the text/logical key for symbolic mode.
  Ignore OS key repeat (track pressed keys).
- **File dialogs and drag-drop**: `StorageProvider` and `DragDrop` in Avalonia; no extra package.
- **Audio and gamepads**: not part of Avalonia. Put them behind small interfaces (`IAudioOutput`, `IGamepadSource`) in `ZXmachina.App` (or `ZXmachina.Audio`) so the CLI and tests can use
  null implementations. Candidate backends: SDL (audio + gamepad) or OpenAL; verify maintenance and Raspberry Pi ARM64 support before committing.
- **Debugger UI**: Avalonia `DataGrid` (separate package) or `ItemsControl` with virtualisation for disassembly and hex views; do not bind 64K rows naively.
- **Packaging**: `dotnet publish -r win-x64|linux-x64|linux-arm64|osx-arm64 --self-contained` (single file optional). Test the Raspberry Pi build on real hardware.

## Cross-platform gotchas

- File names: Linux is case-sensitive. Use consistent case for ROM and test file names.
- Line endings: `.editorconfig` sets LF. Golden text files must not be rewritten by git autocrlf (add `.gitattributes` with `* text=auto eol=lf`, and `*.png binary`).
- Paths come from `Path.Combine` and the config file, never string concatenation with `\`.
