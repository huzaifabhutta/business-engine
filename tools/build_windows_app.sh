#!/bin/sh
# Builds the Windows app with everything it needs, for ordinary computers and for ARM. It also works on a Mac.
# Its files stay apart from those of the usual build, so a program that runs from there is not disturbed.
set -e
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
for kind in x64 arm64; do
  "$dotnet" publish src/App.Windows -c Release -r "win-$kind" --self-contained --artifacts-path "artifacts/windows-$kind" -v quiet -clp:NoSummary
  python3 tools/check_windows_app.py "artifacts/windows-$kind/publish/App.Windows/release_win-$kind" "$kind"
done
