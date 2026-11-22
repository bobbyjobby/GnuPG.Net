# Runs the GnuPG.Net test suite and the QuickStart sample against a distro's packaged GnuPG.
#
# The base image picks the distro, and so the GnuPG version under test:
#   8.0-jammy          Ubuntu 22.04   GnuPG 2.2.x
#   8.0-bookworm-slim  Debian 12      GnuPG 2.2.x
#   8.0-noble          Ubuntu 24.04   GnuPG 2.4.x
#   8.0-alpine         Alpine (musl)  GnuPG 2.4.x
#
# Build from the repo root:  docker build -f docker/Dockerfile --build-arg SDK_TAG=8.0-noble -t gnupgnet-test:noble .
# Or run the whole matrix:   ./docker/run-tests.sh

ARG SDK_TAG=8.0-bookworm-slim
FROM mcr.microsoft.com/dotnet/sdk:${SDK_TAG}

# Install GnuPG from the distro's own packages: that's the "real environment" being tested.
RUN if command -v apk >/dev/null 2>&1; then \
        apk add --no-cache gnupg; \
    else \
        apt-get update \
        && apt-get install -y --no-install-recommends gnupg gpg-agent \
        && rm -rf /var/lib/apt/lists/*; \
    fi \
    && gpg --version | head -n 1

ENV DOTNET_NOLOGO=true \
    DOTNET_CLI_TELEMETRY_OPTOUT=true \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=true

# Run as the non-root user the .NET images provide, like a real app would.
USER app
WORKDIR /src

# Restore first so the package layer is cached between source changes.
COPY --chown=app:app Directory.Build.props GnuPG.Net.sln ./
COPY --chown=app:app src/GnuPG.Net/GnuPG.Net.csproj src/GnuPG.Net/
COPY --chown=app:app tests/GnuPG.Net.Tests/GnuPG.Net.Tests.csproj tests/GnuPG.Net.Tests/
COPY --chown=app:app samples/QuickStart/QuickStart.csproj samples/QuickStart/
RUN dotnet restore GnuPG.Net.sln

COPY --chown=app:app . .
RUN dotnet build GnuPG.Net.sln --no-restore -c Release

# Tests run when the container starts (not at build time) so gpg-agent runs in a normal process tree
# and the results can be written to a mounted /results volume.
ENTRYPOINT ["/bin/sh", "/src/docker/entrypoint.sh"]
