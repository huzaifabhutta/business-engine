#!/bin/sh
# Runs every check. Use --full to include the slow tests.
set -e
cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")

python3 plans/plan.py check
python3 -m unittest discover -s plans -q 2>&1 | tail -1
"$dotnet" build -v quiet -clp:NoSummary
"$dotnet" format --verify-no-changes --no-restore

# The time limits are requirement QLT-5.
if [ "$1" = "--full" ]; then
  "$dotnet" test --no-build --timeout 10m
else
  "$dotnet" test --no-build --timeout 30s --filter-not-trait Speed=Slow
fi
