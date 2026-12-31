#!/bin/sh
# Builds the Windows app and makes signed updates of it, for ordinary computers and for ARM. The version stands in Directory.Build.props.
# build_update.sh PRIVATE-KEY-FILE [TARGET-FOLDER]
# It makes them for every edition (src/Businesses), or for the one that EDITION names, such as EDITION=Restaurant.
# tools/release_settings.sh names what else has to be set.
set -e
. "$(dirname "$0")/release_settings.sh"
[ -f "$1" ] || { echo "Name the file with the private key. docs/RELEASING.md says how to make one."; exit 2; }
require_release_settings
LICENCE_KEYS=$(cd "$(dirname "$LICENCE_KEYS")" && pwd)/$(basename "$LICENCE_KEYS")
key=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
cd "$(dirname "$0")/.."
target=${2:-artifacts/updates}
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 LICENCE_KEYS ONLINE_SERVICE
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
python3 tools/check_packages.py --release
for edition in ${EDITION:-$(python3 tools/editions.py)}; do
  names=$(python3 tools/editions.py "$edition"); eval "$names"
  tools/build_windows_app.sh "$edition"
  for kind in x64 arm64; do
    folder=artifacts/editions/$edition/windows-$kind/publish/App.Windows/release_win-$kind
    python3 tools/check_signatures.py --customers "$folder"
    "$dotnet" run --project src/Apps/App.Release -- --pack "$folder" "$version" "$kind" "$key" "$target" "$EDITION_PROGRAM"
  done
done
