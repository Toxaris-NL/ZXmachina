# Tasks

## 1. Pin Test Project Dependencies

- [x] 1.1 Run `dotnet restore tests/ZXmachina.Tests/ZXmachina.Tests.csproj` and inspect resolved versions via `dotnet list tests/ZXmachina.Tests/ZXmachina.Tests.csproj package` (or `tests/ZXmachina.Tests/obj/project.assets.json`)
- [x] 1.2 Replace each `Version="*"` in `tests/ZXmachina.Tests/ZXmachina.Tests.csproj` (`Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio`) with its exact resolved stable version, remove the floating-version comment if obsolete, and verify `dotnet restore tests/ZXmachina.Tests/ZXmachina.Tests.csproj` succeeds with no `*` versions remaining

## 2. Enable Banned-API Analysis in ZXmachina.Core

- [x] 2.1 Add the latest stable `Microsoft.CodeAnalysis.BannedApiAnalyzers` package to `src/ZXmachina.Core/ZXmachina.Core.csproj` with `PrivateAssets="all"` and exact pinned version, and register `<AdditionalFiles Include="BannedSymbols.txt" />`; verify `dotnet restore src/ZXmachina.Core/ZXmachina.Core.csproj` succeeds
- [x] 2.2 Probe banned-API enforcement by temporarily adding a call to `System.DateTime.Now` inside `ZXmachina.Core` and verifying `dotnet build src/ZXmachina.Core/ZXmachina.Core.csproj -warnaserror` fails with `RS0030` (adjust `#` comment syntax in `src/ZXmachina.Core/BannedSymbols.txt` only if the analyzer rejects it without changing any banned rule)
- [x] 2.3 Remove the temporary `DateTime.Now` probe and verify `dotnet build src/ZXmachina.Core/ZXmachina.Core.csproj -warnaserror` succeeds with zero warnings and zero errors

## 3. Local Configuration

- [x] 3.1 Copy `zxmachina.example.toml` to `zxmachina.toml` and set `rom48 = "roms/spec48.rom"`; verify `zxmachina.toml` exists and points to an existing 16,384-byte ROM file (keep `zxmachina.toml` tracked/committed)

## 4. M0 Verification and Documentation

- [x] 4.1 Run `scripts/fetch-testdata.ps1` and verify output confirms `SingleStepTests`, `z80test`, `fuse`, `zexdoc.com`, and `zexall.com` are in place
- [x] 4.2 Run `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, and `dotnet test --filter "Category!=Oracle"` on Windows and verify all exit with code 0
- [x] 4.3 Update milestone M0 status in `docs/BUILD_ORDER.md` to `[x]` (noting Windows verified; Linux CI pending push/PR if not yet run) and verify the diff reflects only M0 changes

## Workflow follow-up

- Archive the change once review and CI checks are complete.
