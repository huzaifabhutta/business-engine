#!/bin/sh
# Runs every check. Use --full to include the slow tests and the coverage limit.
set -e
cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")

python3 plans/plan.py check
python3 -m unittest discover -s plans -q 2>&1 | tail -1
tools/get_postgres.sh
"$dotnet" build -v quiet -clp:NoSummary

# These do not depend on each other, so they run side by side.
logs=$(mktemp -d)
trap 'rm -rf "$logs"' EXIT
names=""
run() {
  name=$1; shift
  names="$names $name"
  ( if "$@" > "$logs/$name" 2>&1; then echo 0; else echo 1; fi > "$logs/$name.exit" ) &
}
coverage() {
  "$dotnet" test --project tests/Engine.Core.Tests --no-build --timeout 10m --coverlet \
    --coverlet-output-format cobertura --coverlet-include '[Engine.Core]*' --results-directory "$logs/coverage-report" &&
    python3 tools/check_coverage.py "$logs/coverage-report"
}

# This uses every core. Beside it, tests would reach their time limit only because they had to wait.
run format "$dotnet" format --verify-no-changes --no-restore
wait
run tools python3 -m unittest discover -s tools -q
[ "$1" = "--full" ] && run packages python3 tools/check_packages.py --online
wait
# The time limits are requirement QLT-5. With all programs at once, each one mostly waits for the others.
if [ "$1" = "--full" ]; then
  run tests "$dotnet" test --no-build --max-parallel-test-modules 4 --timeout 10m --filter-not-trait Speed=Measured
  wait
  # These measure how long people wait. Beside other tests, they would measure those too. Exit code 8 means that a program has none of them.
  run speed "$dotnet" test --no-build --max-parallel-test-modules 1 --timeout 10m --filter-trait Speed=Measured --ignore-exit-code 8
  wait
  # Coverage changes the compiled engine while it measures. Packing uses the whole computer, and some tests measure how long people wait.
  run coverage coverage
  COMPRESSION=zlib run setup tools/build_setup.sh test
  wait
  # Each kind of business has a program of its own, with nothing of another one inside.
  run editions tools/check_editions.sh
else
  run tests "$dotnet" test --no-build --max-parallel-test-modules 2 --timeout 30s --filter-not-trait Speed=Slow
fi
wait

failed=0
for name in $names; do
  if [ "$(cat "$logs/$name.exit")" = 0 ]; then
    echo "ok: $name $(grep -hE '^  total:|branches tested' "$logs/$name" | sed 's/^ *//' | paste -sd, -)"
  else
    failed=1; echo "FAILED: $name"; cat "$logs/$name"
  fi
done
exit $failed
