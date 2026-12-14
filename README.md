# GnuPG.Net

A modern, cross-platform .NET wrapper around the **GnuPG (`gpg`) command line**. Use it to encrypt, decrypt, sign, verify and manage keys with the user's real GnuPG keyring, gpg-agent and smartcards.

GnuPG.Net is a maintained fork of [GpgApi](https://www.nuget.org/packages/GpgAPI) by Jimmy Gilles (last released in 2013 for .NET Framework). It keeps GpgApi's API and adds the changes a modern codebase needs.

| | |
|---|---|
| **Targets** | `netstandard2.0` (.NET Framework 4.6.2+, Mono, Unity) and `net8.0` (.NET 8, 9, 10) |
| **Platforms** | Windows, macOS, Linux |
| **Requires** | GnuPG **2.2 or later** installed on the machine (1.4 is still supported for legacy calls) |
| **Licence** | GPL-3.0-only (see [Licence](#licence)) |

## Why this library?

.NET has several OpenPGP options. They do different jobs:

| You need… | Use |
|---|---|
| OpenPGP with **no gpg install**: pure managed code, your own key storage | [PgpCore](https://github.com/mattosaurus/PgpCore) or BouncyCastle (MIT) |
| The **user's GnuPG keyring, gpg-agent, smartcards or YubiKeys**, and behaviour that matches `gpg` exactly | **GnuPG.Net** |
| Direct native bindings to GpgME | [gpgme-sharp](https://github.com/wget/gpgme-sharp) (needs libgpgme) |

GnuPG.Net only needs the `gpg` executable. It doesn't need native libraries or P/Invoke.

## Install

```sh
dotnet add package GnuPG.Net
```

Then install GnuPG:

| OS | Command |
|---|---|
| Windows | `winget install GnuPG.Gpg4win` or `choco install gnupg` |
| macOS | `brew install gnupg` |
| Debian/Ubuntu | `sudo apt install gnupg` |

GnuPG.Net finds `gpg` automatically. It checks the `GPG_PATH` environment variable first, then your `PATH`, then the standard install locations. You can also set the path yourself with `GpgOptions.ExePath`.

## Quick start

```csharp
using GpgApi;

var gpg = new GpgClient(new GpgOptions
{
    HomeDir = null,                     // null = the user's normal keyring
    Timeout = TimeSpan.FromMinutes(1),
});

// Encrypt for a recipient
IList<Key> keys = await gpg.ListPublicKeysAsync();
Key alice = keys.First(k => k.UserInfos.Any(u => u.Email == new Email("alice@example.com")));
await gpg.EncryptFileAsync("report.pdf", "report.pdf.gpg", new[] { alice.Id });

// Decrypt
GpgDecrypt result = await gpg.DecryptFileAsync("report.pdf.gpg", "report.pdf", passphrase: "my key passphrase");

// Password-only (symmetric) encryption
await gpg.EncryptFileSymmetricAsync("notes.txt", "notes.txt.gpg", "a strong passphrase");

// Sign and verify
await gpg.SignFileAsync(alice.Id, "release.zip", "release.zip.gpg", "my key passphrase");
GpgVerifySignature check = await gpg.VerifyFileAsync("release.zip.gpg");
Console.WriteLine(check.IsGoodSignature);
```

Every `GpgClient` method takes a `CancellationToken`. Cancelling it stops the gpg process. If an operation fails, the method throws `GpgOperationException`. Its `Result` holds gpg's status, and `GpgMessage` gives the reason (for example `BadPassphrase`, `FileNotFound` or `Timeout`).

You can share one `GpgClient` instance across threads. Each call runs its own gpg process.

### Lower-level API

The original GpgApi classes are all still available (`GpgEncrypt`, `GpgDecrypt`, `GpgSign`, `GpgVerifySignature`, `GpgGenerateKey`, `GpgImportKey`, `GpgExportKey`, `GpgListPublicKeys`, `GpgListSecretKeys`, `GpgChangeExpiration`, `GpgChangeOwnerTrust`, `GpgAddUserInfo`, `GpgAddPhoto`, `GpgLoadPhoto`, `GpgDeleteKeys` and others). They now also have:

```csharp
var op = new GpgListPublicKeys
{
    Options = new GpgOptions { HomeDir = "/srv/keys" },
    PassphraseProvider = info => GetPassphraseFor(info),
};
GpgInterfaceResult r = await op.RunAsync(cancellationToken);
```

To run one of these classes with a client's options and get exceptions on failure, use `GpgClient.RunAsync(operation)`.

## Passphrases

On GnuPG 2.1 and later, GnuPG.Net turns on `--pinentry-mode loopback`. Passphrases then come from your code through `PassphraseProvider` (a `string`) or `AskPassphrase` (a `SecureString`), and no pinentry dialog appears. Loopback mode is allowed by default from GnuPG 2.2. On 2.1, add `allow-loopback-pinentry` to `gpg-agent.conf`.

gpg-agent caches passphrases. To make every call ask again, add `--no-symkey-cache` or configure the agent's cache TTL. You can pass extra flags like these with `GpgOptions.ExtraArguments`.

## .NET Framework

The `netstandard2.0` build runs on .NET Framework 4.6.2 and later, and is tested on .NET Framework 4.8 in CI. The async API uses `Task`, so it works there too.

## Upgrading from GpgApi 1.x

The namespace is still `GpgApi`, so most code compiles unchanged. The differences are:

- **`GpgLoadPhoto.Image` is now `GpgLoadPhoto.Photo` (`byte[]`).** The `System.Drawing` dependency is gone because it only works on Windows on modern .NET. Load the JPEG bytes with the imaging library you prefer.
- **`ExecuteAsync(...)` is obsolete.** Use `RunAsync(CancellationToken)` instead.
- **The static `GpgInterface.ExePath`, `HomeDir` and `SynchronizationContext` are obsolete.** `ExePath` and `HomeDir` still work as process-wide defaults, but set `GpgOptions` on each instance (or pass it to `GpgClient`) instead. Rather than `SynchronizationContext`, use `RunAsync` and `await` it: marshalling with `SynchronizationContext.Send` can deadlock a UI app that blocks on the result.
- **When `ExePath` isn't set, gpg is located automatically** instead of throwing.
- **`GpgConvert.ToDays(DateTime.MinValue)` now returns `0`** ("never expires").

See [CHANGELOG.md](CHANGELOG.md) for the full list, including bugs that were fixed for GnuPG 2.x.

## Building and testing

```sh
dotnet build
dotnet test                                     # unit + integration tests
dotnet test --filter TestCategory!=Integration  # unit tests only (no gpg needed)
```

The integration tests run the real `gpg` against a temporary keyring that is deleted afterwards. They never touch your own keyring. If gpg isn't installed, they're reported as inconclusive.

### Testing against other Linux distros and GnuPG versions

With Docker installed, you can run the tests and the QuickStart sample against each distro's own GnuPG package. They run as a non-root user.

```sh
./docker/run-tests.sh                 # all distros
./docker/run-tests.sh noble alpine    # just these ones
./docker/run-tests.sh -- --filter TestCategory=Integration   # anything after -- goes to dotnet test
```

| Name | Distro | GnuPG |
|---|---|---|
| `jammy` | Ubuntu 22.04 | 2.2.27 |
| `bookworm` | Debian 12 | 2.2.40 |
| `noble` | Ubuntu 24.04 | 2.4.4 |
| `alpine` | Alpine 3.24 (musl) | 2.4.9 |

The test results (`.trx`) are written to `TestResults/docker/<name>/`.

## Licence

GnuPG.Net is licensed under the **GNU General Public License v3.0 only** ([LICENSE](LICENSE)), the same licence as the GpgApi code it's based on.

**What this means for you:** if you distribute software that links to GnuPG.Net, that software must also be released under a GPLv3-compatible licence. Internal tools and server-side software you don't distribute aren't affected by this requirement. This is a summary, not legal advice. If you need a permissive licence, look at PgpCore or BouncyCastle.

## Credits

- Original GpgApi: © 2011 Jimmy Gilles.
- GnuPG.Net modifications: © 2026 GnuPG.Net contributors. See [NOTICE](NOTICE).
