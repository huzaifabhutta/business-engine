#!/bin/sh
# Builds the Windows app and makes signed updates of it, for ordinary computers and for ARM. The version stands in Directory.Build.props.
# build_update.sh PRIVATE-KEY-FILE [TARGET-FOLDER]
set -e
[ -f "$1" ] || { echo "Name the file with the private key. docs/RELEASING.md says how to make one."; exit 2; }
key=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
cd "$(dirname "$0")/.."
target=${2:-artifacts/updates}
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
python3 tools/check_packages.py --release
tools/build_windows_app.sh
for kind in x64 arm64; do
  "$dotnet" run --project src/Apps/App.Release -- --pack "artifacts/windows-$kind/publish/App.Windows/release_win-$kind" "$version" "$kind" "$key" "$target"
done
