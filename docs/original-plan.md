# Plan: Open-source GPG.Standard as a modern GPLv3 .NET GnuPG wrapper

## Context
DevMate contains `src/ApplicationCore/GPG.Standard`, a `netstandard2.0` port of Jimmy Gilles' **GpgApi** (GPLv3, last NuGet release GpgAPI 1.5.0 in 2013, .NET Framework only). It wraps the `gpg` CLI (`--status-fd` / `--with-colons` parsing). The .NET ecosystem has no maintained, modern gpg-CLI wrapper (PgpSharp is a stalled alpha, gpgme-sharp/Gpg.NET need native libgpgme, PgpCore/DotNetPG are managed BouncyCastle and can't use the system keyring/agent/smartcards). We'll release a modernised fork to fill that gap.

Decisions made:
- **Licence:** GPLv3, published as a credited fork of GpgApi.
- **Targets:** multi-target `netstandard2.0` (keeps .NET Framework 4.6.2+/Mono/Unity working) + `net8.0`.
- **DevMate is not changed** in this work. The library lives in a new, separate repo.

Prerequisite (user, not code): SE Labs sign-off to publish DevMate's modifications, and a fresh repo (do **not** reuse DevMate's git history, which contains committed secrets in `appsettings*.json`).

## Working name
`GnuPG.Net` (placeholder; confirm availability on NuGet/GitHub before creating). Root namespace stays `GpgApi` in v2.0 for upgrade compatibility; new modern API added alongside.

## Repo layout (new repo)
```
/src/GnuPG.Net/            (copied from DevMate src/ApplicationCore/GPG.Standard)
/tests/GnuPG.Net.Tests/    (copied from DevMate tests/ApplicationCore/GPG.Standard.Tests, retargeted)
/samples/QuickStart/
LICENSE (GPLv3 full text)  NOTICE/README credit: "Based on GpgApi © 2011 Jimmy Gilles"
CHANGELOG.md  CONTRIBUTING.md  SECURITY.md  .editorconfig
Directory.Build.props  (LangVersion latest, Nullable enable, deterministic, SourceLink)
.github/workflows/ci.yml, release.yml
```
Keep every existing GPL licence header; add "Modified by <contributors>, 2026" notes per GPLv3 §5(a).

## Code changes (in priority order)

### 1. Build & packaging
- `GPG.Standard.csproj` → `<TargetFrameworks>netstandard2.0;net8.0</TargetFrameworks>`, PackageId, `PackageLicenseExpression=GPL-3.0-only`, README/icon, SourceLink, symbol packages (`.snupkg`).
- Add `PolySharp` (private assets) for modern C# on netstandard2.0; `Microsoft.Bcl.AsyncInterfaces` only if `IAsyncEnumerable` is used.
- Remove `System.Drawing.Common` dependency (Windows-only on modern .NET).

### 2. Cross-platform fixes (currently broken off Windows / on GnuPG 2.x)
- `Core/Utils.cs` `KillByProcessId` uses `taskkill.exe` → `Process.Kill(entireProcessTree: true)` on net8.0, `Process.Kill()` fallback on netstandard2.0.
- `GPGInterface/GpgInterface.cs` `GetProcess`: add `--batch --pinentry-mode loopback` when supplying passphrases via `--command-fd=0` (required for GnuPG ≥ 2.1); detect gpg version once via `GpgVersion` and gate flags accordingly.
- `GpgLoadPhoto` / `Utils.IsJpegImage`: replace `System.Drawing.Image` with `byte[]`/`Stream` and a JPEG magic-byte check (`FF D8 FF`).
- gpg discovery: new `GpgLocator` — `GPG_PATH` env var → `PATH` lookup (`gpg`/`gpg.exe`) → known locations (`%ProgramFiles%\GnuPG\bin`, `%ProgramFiles(x86)%\GnuPG\bin`, `/usr/bin`, `/usr/local/bin`, `/opt/homebrew/bin`).
- Force invariant/UTF-8 process encoding (`StandardOutputEncoding`, `LC_ALL=C` env) so colon-listing parsing isn't locale dependent.

### 3. API modernisation (additive; keep old API working, mark `[Obsolete]` where replaced)
- `GpgOptions` instance (ExePath, HomeDir, Timeout, extra args) replacing static `GpgInterface.ExePath` / `HomeDir`; statics remain as defaults for back-compat.
- `ExecuteAsync(CancellationToken)` on `GpgInterface` (async stdout/stderr reading, kill process on cancel/timeout); existing `Execute()` wraps it.
- Passphrase callback: add `Func<AskPassphraseInfo, string>` / `ReadOnlySpan<char>`-friendly overload alongside `SecureString` (SecureString is not recommended on modern .NET).
- Optional `GpgClient` facade (`EncryptFileAsync`, `DecryptFileAsync`, `SignAsync`, `VerifyAsync`, `ImportKeyAsync`, `ListPublicKeysAsync`) composing existing `GpgEncrypt`, `GpgDecrypt`, `GpgSign`, `GpgVerifySignature`, `GpgImportKey`, `GpgListPublicKeys` classes — no reimplementation.
- Stream-based encrypt/decrypt overloads (stdin/stdout) in addition to file paths.
- Enable nullable annotations on net8.0; fix warnings.

### 4. Tests
- Retarget test project from `netcoreapp3.0` → `net8.0` (+ `net48` on Windows CI to prove Framework compatibility).
- Keep existing unit tests (KeyId, FingerPrint, Email, Name, GpgConvert, Utils).
- Add **integration tests** against real gpg using a temp `--homedir` per test: generate key, list, export/import, encrypt/decrypt round-trip (key + symmetric), sign/verify, change expiration, delete. Skip with clear message if gpg not found.
- Parser tests from captured `--with-colons` fixture output for GnuPG 2.2 and 2.4.

### 5. CI/CD (GitHub Actions)
- Matrix: ubuntu-latest, macos-latest, windows-latest; install GnuPG (apt / brew / choco `gnupg`); `dotnet build`, `dotnet test`.
- Release workflow on tag `v*`: `dotnet pack` → push to NuGet with API key secret.
- Version 2.0.0 (signals break from GpgAPI 1.5 lineage while remaining API-familiar).

### 6. Docs
- README: why (vs PgpCore/gpgme-sharp), install, requirements (GnuPG 2.2+), quick start, .NET Framework support, licence/GPL implications for consumers, credit to original author.
- Migration notes from GpgAPI 1.5.0.

## Critical files (source → new repo)
- `src/ApplicationCore/GPG.Standard/GPG.Standard.csproj`
- `src/ApplicationCore/GPG.Standard/GPGInterface/GpgInterface.cs` (process launch, statics, kill)
- `src/ApplicationCore/GPG.Standard/Core/Utils.cs` (taskkill, System.Drawing)
- `src/ApplicationCore/GPG.Standard/GPGInterface/GpgLoadPhoto.cs`, `GpgAddPhoto.cs`
- `src/ApplicationCore/GPG.Standard/GPGInterface/GpgVersion.cs` (version gating)
- `tests/ApplicationCore/GPG.Standard.Tests/*`
- Reference usage to shape the facade: `src/ApplicationCore/SELabs.Infrastructure/Encryption/GpgEncryption.cs` (list keys → encrypt tar with recipients or symmetric password).

## Verification
1. `dotnet build` succeeds for both `netstandard2.0` and `net8.0`.
2. `dotnet test` passes locally on macOS with Homebrew `gnupg` (unit + integration).
3. CI green on Linux/macOS/Windows, including `net48` test run on Windows.
4. Sample app: generate key in temp homedir, encrypt file, decrypt, compare bytes; symmetric encrypt with passphrase (proves loopback pinentry fix).
5. `dotnet pack` → inspect `.nupkg` (licence expression, README, both TFMs, no System.Drawing dependency); install into a scratch .NET Framework 4.8 project and a net8 console app.
6. DevMate untouched: `git status` in DevMate clean.
