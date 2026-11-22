# Contributing

Thanks for helping. A few things to know first:

- **Licence:** by contributing, you agree that your contributions are licensed under GPL-3.0-only.
- **Licence headers:** keep the existing headers in every file. If you substantially change a file that came from GpgApi, add a "Modified by …" line to its header (GPLv3 §5(a)).
- **Compatibility:** the library must build for `netstandard2.0`. Don't use APIs that only exist in newer .NET unless you guard them with `#if NET...`.
- **Tests:** add a unit test for parsing changes, and an integration test in `GpgIntegrationTests` for anything that runs gpg. Integration tests must use `TestGpgHome` so they never touch a real keyring.
- **Run before opening a PR:** `dotnet build` and `dotnet test`. CI runs on Windows, macOS and Linux.
