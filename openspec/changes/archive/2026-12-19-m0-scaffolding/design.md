# Design

## Context

See `proposal.md` for motivation and scope. Current repository state observed on disk:

- `Directory.Build.props` targets `net10.0` with `TreatWarningsAsErrors=true`, `AllowUnsafeBlocks=false`, and `Deterministic=true`.
- `tests/ZXmachina.Tests/ZXmachina.Tests.csproj` references `Microsoft.NET.Test.Sdk`, `xunit`, and `xunit.runner.visualstudio` with `Version="*"`.
- `src/ZXmachina.Core/ZXmachina.Core.csproj` has no package references and does not include `BannedSymbols.txt` as `AdditionalFiles`.
- `src/ZXmachina.Core/BannedSymbols.txt` already exists with 12 banned-API rules (`System.IO`, `System.Net`, `System.Threading.Tasks`, `System.Threading.Thread`, `System.Random`, `System.Diagnostics.Stopwatch`, `DateTime.Now`/`UtcNow`, `DateTimeOffset.Now`/`UtcNow`, `System.Console`, `Thread.Sleep`) and `#` header comments.
- `roms/` contains `spec48.rom` (16,384 bytes) and `seBasic321.rom` (16,384 bytes).
- `testdata/` already contains `singlesteptests/v1/`, `z80test/*.tap`, `fuse/tests.in`, `fuse/tests.expected`, `zex/zexdoc.com`, and `zex/zexall.com`.
- `zxmachina.example.toml` sets `rom48 = "roms/48.rom"` with `[rom.traps]` defaults for the original 48K ROM.
- `.gitignore` does not list `zxmachina.toml`.
- `.github/workflows/ci.yml` runs `dotnet restore`, `dotnet format --verify-no-changes --no-restore`, `dotnet build --no-restore -warnaserror`, and `dotnet test --no-build --filter "Category!=Oracle"` on Ubuntu and Windows.

## Goals / Non-Goals

**Goals:**
- Pin exact stable NuGet versions in `tests/ZXmachina.Tests/ZXmachina.Tests.csproj` and `src/ZXmachina.Core/ZXmachina.Core.csproj` for reproducible restores and builds.
- Enforce `AGENTS.md` rule 1 at compile time in `ZXmachina.Core` via `Microsoft.CodeAnalysis.BannedApiAnalyzers` (`RS0030` fails the build under `TreatWarningsAsErrors=true` / `-warnaserror`).
- Provide a ready-to-use `zxmachina.toml` referencing an actual ROM file in `roms/`.
- Confirm all M0 acceptance checks pass on Windows without changing runtime behavior.

**Non-Goals:**
- Starting any M1 work (CPU, disassembler, or oracle test runners).
- Modifying `Directory.Build.props`, `.editorconfig`, CI workflows, or other projects' dependencies.
- Modifying `.gitignore` unless the user decides to ignore `zxmachina.toml`.
- Implementing config parsing (covered in M4) or validating ROM checksums.
- Re-downloading already-present test oracles (running `scripts/fetch-testdata.ps1` only verifies existing presence).

## Decisions

### 1. Pinning test package versions from restore output
- **Decision:** Run `dotnet restore tests/ZXmachina.Tests/ZXmachina.Tests.csproj`, inspect the resolved versions in `tests/ZXmachina.Tests/obj/project.assets.json` (or `dotnet list tests/ZXmachina.Tests/ZXmachina.Tests.csproj package`), and replace each `Version="*"` with its exact resolved stable version.
- **Alternative considered:** Introducing `Directory.Packages.props` (Central Package Management). Rejected because only two projects carry NuGet references in M0 and `AGENTS.md` prefers small, minimal changes.

### 2. Adding `Microsoft.CodeAnalysis.BannedApiAnalyzers` to `ZXmachina.Core`
- **Decision:** Add the latest stable `Microsoft.CodeAnalysis.BannedApiAnalyzers` via `dotnet add src/ZXmachina.Core/ZXmachina.Core.csproj package Microsoft.CodeAnalysis.BannedApiAnalyzers` (ensuring `PrivateAssets="all"` and exact pinned version, plus `IncludeAssets="runtime; build; native; contentfiles; analyzers; buildtransitive"` if emitted by NuGet), and add `<AdditionalFiles Include="BannedSymbols.txt" />` in an `<ItemGroup>`.
- **Why `PrivateAssets="all"`:** Prevents the analyzer from flowing transitively as a package dependency while still keeping `ZXmachina.Core` free of runtime dependencies (per `docs/ARCHITECTURE.md` and `AGENTS.md` rule 9).
- **Probe verification:** Temporarily add a banned call (e.g., `_ = System.DateTime.Now;` in a scratch method or property inside `ZXmachina.Core`), run `dotnet build src/ZXmachina.Core/ZXmachina.Core.csproj -warnaserror`, confirm failure with `RS0030`, then remove the probe and rebuild cleanly.

### 3. Selecting the ROM in `zxmachina.toml`
- **Decision:** Copy `zxmachina.example.toml` to `zxmachina.toml` and update `rom48 = "roms/spec48.rom"`.
- **Rationale:** `roms/spec48.rom` is 16,384 bytes and matches the original 48K ROM trap addresses already configured in `zxmachina.example.toml` (`ld_bytes = 0x0556`, `sa_bytes = 0x04C2`, `print_a = 0x0010`, `key_input = 0x10A8`). `roms/seBasic321.rom` is an OpenSE ROM and would not match those trap addresses without verification.
- **Alternative considered:** Pointing at `roms/seBasic321.rom`. Deferred as a user preference; easy single-line change in `zxmachina.toml` if desired.

### 4. Handling `BannedSymbols.txt` comment lines
- **Decision:** Keep `src/ZXmachina.Core/BannedSymbols.txt` as-is initially and rely on the probe build to confirm the analyzer accepts `#` comment lines cleanly without warnings/errors (such as `RS0031`). Only adjust comments if the analyzer actually rejects them.

## Risks / Trade-offs

- **Network access during `dotnet restore` / `dotnet add package`** → Package resolution requires NuGet access outside restricted environments; if cached versions are missing, run restore/add with network enabled.
- **`BannedSymbols.txt` `#` comment syntax incompatibility** → If `BannedApiAnalyzers` rejects `#` comments, update only the comment prefix in `BannedSymbols.txt` (do not remove banned symbols) and verify `RS0030` still fires on `DateTime.Now`.
- **`zxmachina.toml` tracked status in git** → `.gitignore` does not currently ignore `zxmachina.toml`; per user confirmation, `zxmachina.toml` will be kept tracked/committed.
- **Windows-only verification** → `docs/BUILD_ORDER.md` mentions Windows and Linux; the user request scopes M0 completion check to Windows. Record clearly when ticking M0 that Linux CI verification remains to be confirmed on push/PR.
