#!/bin/sh
# Starts an invented restaurant to try out, and opens it in the browser. Stop it with Ctrl+C.
# For tablets in the same network: ./demo.sh --address http://0.0.0.0:5080
set -e
cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
if [ ! -x "$dotnet" ]; then
  echo "The .NET 10 SDK is missing. Get it from https://dotnet.microsoft.com/download" >&2
  exit 1
fi

echo "Building..."
"$dotnet" build src/Apps/App.Site -c Release -v quiet -clp:NoSummary

# The browser opens as soon as the program answers.
( i=0; until curl -fs http://127.0.0.1:5080/ > /dev/null 2>&1 || [ $i -ge 240 ]; do i=$((i + 1)); sleep 0.5; done
  if [ $i -lt 240 ] && command -v open > /dev/null; then open http://127.0.0.1:5080; fi ) &
exec "$dotnet" artifacts/bin/App.Site/release/App.Site.dll --demo "$@"
