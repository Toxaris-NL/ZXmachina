---
applyTo: "src/ZXmachina.Core/**"
---
Rules for the emulation core (see /AGENTS.md):
- Deterministic: no I/O, threads, tasks, timers, console, DateTime.Now, Stopwatch or Random.
- The CPU reaches memory, ports and time only through `IBus` (Read, Write, PortIn, PortOut, Tick, Contend). Debugger code uses Peek/Poke, never the bus.
- No allocations in the hot path: no LINQ, no boxing, no string formatting, no `new` per instruction or frame.
- No unsafe code. Little-endian via BinaryPrimitives. Decode Z80 opcodes by bit fields (x/y/z/p/q), not hand-written 256-case switches.
