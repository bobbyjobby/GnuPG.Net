#!/bin/sh
# Container entry point: report the environment, run the tests, then run the sample end to end.
set -eu

RESULTS_DIR="${RESULTS_DIR:-/results}"
mkdir -p "$RESULTS_DIR" 2>/dev/null || RESULTS_DIR=/tmp/results

echo "== Environment =="
if [ -r /etc/os-release ]; then . /etc/os-release; echo "OS:     ${PRETTY_NAME:-unknown}"; fi
echo "gpg:    $(gpg --version | head -n 1) ($(command -v gpg))"
echo ".NET:   $(dotnet --version)"
echo "User:   $(id -un) (uid $(id -u))"
echo

echo "== Tests =="
dotnet test /src/tests/GnuPG.Net.Tests --no-build -c Release \
    --logger "trx;LogFileName=results.trx" \
    --logger "console;verbosity=normal" \
    --results-directory "$RESULTS_DIR" \
    "$@"
echo

echo "== QuickStart sample =="
dotnet run --project /src/samples/QuickStart --no-build -c Release
