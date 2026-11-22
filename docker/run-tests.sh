#!/usr/bin/env bash
# Builds and runs the GnuPG.Net tests in one container per distro, then prints a summary.
#
#   ./docker/run-tests.sh                 # every distro
#   ./docker/run-tests.sh noble alpine    # just these
#   ./docker/run-tests.sh -- --filter TestCategory=Integration   # extra args go to `dotnet test`
#
# Test results (.trx) are written to TestResults/docker/<distro>/.
# Works with the bash 3.2 that ships with macOS.
set -uo pipefail

cd "$(dirname "$0")/.."

ALL="jammy bookworm noble alpine"

sdk_tag() {
  case "$1" in
    jammy)    echo 8.0-jammy ;;          # Ubuntu 22.04, GnuPG 2.2
    bookworm) echo 8.0-bookworm-slim ;;  # Debian 12,    GnuPG 2.2
    noble)    echo 8.0-noble ;;          # Ubuntu 24.04, GnuPG 2.4
    alpine)   echo 8.0-alpine ;;         # Alpine/musl,  GnuPG 2.4
    *)        return 1 ;;
  esac
}

targets=""
while [ $# -gt 0 ] && [ "$1" != "--" ]; do targets="$targets $1"; shift; done
[ "${1:-}" = "--" ] && shift
[ -z "$targets" ] && targets="$ALL"

for name in $targets; do
  if ! sdk_tag "$name" >/dev/null; then
    echo "Unknown distro '$name'. Choose from: $ALL" >&2
    exit 2
  fi
done

summary=""
failed=0
for name in $targets; do
  tag="$(sdk_tag "$name")"
  image="gnupgnet-test:$name"
  results="$PWD/TestResults/docker/$name"
  mkdir -p "$results"
  chmod 777 "$results"   # the container runs as a non-root user

  echo "######## $name ($tag) ########"
  if docker build -f docker/Dockerfile --build-arg "SDK_TAG=$tag" -t "$image" . \
     && docker run --rm -v "$results:/results" "$image" "$@"; then
    result=PASS
  else
    result=FAIL
    failed=1
  fi
  summary="$summary$(printf '  %-10s %s' "$name" "$result")"$'\n'
  echo
done

echo "######## Summary ########"
printf '%s' "$summary"
exit $failed
