#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
UNITY_PATH="${UNITY_PATH:-/Applications/Unity/Hub/Editor/6000.3.18f1/Unity.app/Contents/MacOS/Unity}"
RESULTS_DIR="$PROJECT_ROOT/TestResults"
RESULTS_FILE="$RESULTS_DIR/playmode-results.xml"
LOG_FILE="$(mktemp "${TMPDIR:-/tmp}/paddle-coop-playmode.XXXXXX")"

cleanup() {
    rm -f "$LOG_FILE"
}
trap cleanup EXIT

if [[ ! -x "$UNITY_PATH" ]]; then
    echo "ERROR: Unity editor binary not found or not executable: $UNITY_PATH" >&2
    exit 1
fi

if [[ -e "$PROJECT_ROOT/Temp/UnityLockfile" ]]; then
    echo "ERROR: Unity 에디터를 종료하고 다시 실행하라: $PROJECT_ROOT/Temp/UnityLockfile" >&2
    exit 1
fi

mkdir -p "$RESULTS_DIR"
rm -f "$RESULTS_FILE"

set +e
"$UNITY_PATH" -runTests -batchmode -projectPath "$PROJECT_ROOT" \
    -testPlatform PlayMode \
    -testResults "$RESULTS_FILE" \
    -logFile - 2>&1 | tee "$LOG_FILE"
unity_exit_code=${PIPESTATUS[0]}
set -e

echo "Collected metric lines:"
grep '\[METRIC\]' "$LOG_FILE" || true

case "$unity_exit_code" in
    0)
        echo "PlayMode tests passed (Unity exit code 0)."
        ;;
    2)
        echo "PlayMode tests failed (Unity exit code 2)."
        ;;
    3)
        echo "PlayMode test execution failed (Unity exit code 3)."
        ;;
    *)
        echo "PlayMode test runner exited unexpectedly (Unity exit code $unity_exit_code)."
        ;;
esac

exit "$unity_exit_code"
