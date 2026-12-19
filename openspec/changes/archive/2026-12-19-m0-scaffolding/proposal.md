# Proposal

## Why

Milestone M0 (`docs/BUILD_ORDER.md`) must be completed before starting M1 (Z80 CPU and disassembler). The solution skeleton, specs, docs, CI workflow, ROMs, and test oracles are already present, leaving build-time hygiene and local configuration steps unfinished.

## What Changes

- Restore `tests/ZXmachina.Tests/ZXmachina.Tests.csproj` and pin the currently floating package versions (`Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio`) from `*` to exact resolved stable versions.
- Add `Microsoft.CodeAnalysis.BannedApiAnalyzers` (latest stable, pinned exact version) to `src/ZXmachina.Core/ZXmachina.Core.csproj` with `PrivateAssets="all"`, and register `BannedSymbols.txt` as `<AdditionalFiles Include="BannedSymbols.txt" />`.
- Probe the banned-API analyzer with a temporary banned call (e.g. `DateTime.Now`), confirm the build fails under `-warnaserror`, and remove the probe.
- Create `zxmachina.toml` from `zxmachina.example.toml` pointing `[rom].rom48` at an existing ROM image in `roms/` (default assumption: `roms/spec48.rom`, matching the original 48K trap defaults).
- Verify `dotnet build -warnaserror`, `dotnet format --verify-no-changes`, and `dotnet test --filter "Category!=Oracle"` pass on Windows, confirm `scripts/fetch-testdata.ps1` reports the oracles and zex files in place, and tick M0 in `docs/BUILD_ORDER.md` (with Windows verification scope noted; see Impact).

## Capabilities

### New Capabilities

None. This change is build/tooling scaffolding and local configuration with no new runtime capability.

### Modified Capabilities

None. No requirement in `openspec/specs/` changes (`skip_specs: true` is set in `.openspec.yaml`). Existing `config` spec requirements already cover `zxmachina.toml` and ROM discovery.

## Impact

- `tests/ZXmachina.Tests/ZXmachina.Tests.csproj` — floating `*` versions replaced with exact pinned versions.
- `src/ZXmachina.Core/ZXmachina.Core.csproj` — adds build-time analyzer package `Microsoft.CodeAnalysis.BannedApiAnalyzers` (`PrivateAssets="all"`) and `AdditionalFiles` entry for `BannedSymbols.txt` (allowed by `docs/ARCHITECTURE.md`).
- `src/ZXmachina.Core/BannedSymbols.txt` — consumed by the analyzer (may need adjustment only if analyzer rejects comment syntax during verification).
- `zxmachina.toml` — new local configuration file at repository root. Note: `.gitignore` does not currently ignore `zxmachina.toml`; decide during review whether to keep it local/untracked or add it to `.gitignore`.
- `docs/BUILD_ORDER.md` — tick M0 once acceptance checks pass.
- No runtime APIs or emulation behavior change. Linux verification is listed in `docs/BUILD_ORDER.md` and `.github/workflows/ci.yml` but is out of scope for this Windows-focused request.
