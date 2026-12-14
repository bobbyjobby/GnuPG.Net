# Changelog

## Unreleased

### Changed
- **`PassphraseProvider` (a plain `string`) is now the primary way to supply passphrases** and wins when both callbacks are set. `AskPassphrase` (`SecureString`) is kept only for GpgApi 1.x compatibility. The passphrase is written to gpg's stdin as text anyway, so `SecureString` gave little protection ([#17](https://github.com/bobbyjobby/GnuPG.Net/issues/17)).
- `AskPassphrase` no longer requires the returned `SecureString` to be read-only.
- Removed the internal `SecureStringToCharArrayMarshaler` and its obsolete constrained-execution-region calls, so `SYSLIB0004` is no longer suppressed. The passphrase buffer is cleared after it is written to gpg.

## 2.0.0-preview.1

First release of GnuPG.Net, forked from GpgApi 1.5.0 (Jimmy Gilles, 2013) by way of a netstandard2.0 port.

### Added
- Multi-targeting: `netstandard2.0` (.NET Framework 4.6.2+) and `net8.0` (trimming/AOT friendly).
- `GpgClient`: a task-based facade for common operations (list, generate, import/export, encrypt/decrypt, symmetric encryption, sign/verify, delete, change expiration). It throws `GpgOperationException` when an operation fails.
- `GpgInterface.RunAsync(CancellationToken)`. Cancelling the token stops the gpg process.
- `GpgOptions`: per-operation `ExePath`, `HomeDir`, `Timeout` and `ExtraArguments`, so you don't have to rely on static state.
- `GpgLocator`: finds gpg automatically (`GPG_PATH`, then `PATH`, then known install locations on Windows, macOS and Linux) and caches version detection.
- `PassphraseProvider`: a plain-`string` passphrase callback, as an alternative to `SecureString`.
- `GpgInterfaceMessage.Timeout`.
- Integration test suite that runs against the real gpg in an isolated temporary keyring.

### Fixed
- **Security: argument injection through file names.** Paths were wrapped in quotes without escaping. On Linux/macOS a file name containing `"` could therefore add extra gpg options (for example `--output`). Paths are now escaped so each one always reaches gpg as exactly one argument.
- **GnuPG 2.1+ passphrases:** `--pinentry-mode loopback` is now passed, so passphrases supplied by your code are used instead of a pinentry dialog appearing or the call failing.
- **GnuPG 2.1+ key generation:** now uses `--full-gen-key`, so the chosen algorithm and key size are respected (plain `--gen-key` ignores them on 2.1+).
- **Key listing on GnuPG 2.x:** the primary key's fingerprint was overwritten by the last subkey's fingerprint.
- **`GpgExportKey`:** gpg status lines (`[GNUPG:] ...`) were included in the exported key text. Exporting a secret key now answers the GnuPG 2.1+ passphrase prompt.
- **Cleanup on .NET Core / .NET 5+:** the library called `Thread.Abort()`, which throws `PlatformNotSupportedException` there. It now waits for the reader thread to finish after gpg exits.
- **Non-Windows process kill:** `taskkill.exe` was used on every platform. It's now `Process.Kill(entireProcessTree)`, or a portable fallback.
- **`GpgLoadPhoto` on Linux and macOS:** it used `cmd /C` as the photo viewer.
- `Abort()` threw `NullReferenceException` when called before `Execute()`.
- A passphrase prompt threw `NullReferenceException` when no callback was set. The operation now aborts cleanly.
- `GpgConvert.ToDays(DateTime.MinValue)` produced a very large negative number of days. `MinValue` and `MaxValue` now mean "never expires" (`0`).

### Changed / breaking
- `GpgLoadPhoto.Image` (`System.Drawing.Image`) has been replaced by `GpgLoadPhoto.Photo` (`byte[]`). The `System.Drawing.Common` dependency has been removed.
- `GpgInterface.ExecuteAsync()` / `ExecuteAsync(Action<GpgInterfaceResult>)` are marked `[Obsolete]`. Use `RunAsync`.
- When `GpgInterface.ExePath` isn't set, gpg is now discovered instead of throwing `FileNotFoundException`.
- The package and assembly are now named `GnuPG.Net`. The namespace is still `GpgApi`.
