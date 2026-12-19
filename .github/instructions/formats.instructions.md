---
applyTo: "src/ZXmachina.Formats/**"
---
Rules for file format parsers (see /AGENTS.md): input is untrusted. Use `ByteReader`, validate every length before allocating or slicing,
throw only `ZxFormatException` (Truncated, Invalid, Unsupported), never let IndexOutOfRange or Overflow escape. Format details are in /docs/reference/formats.md.
