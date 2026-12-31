#!/bin/sh
# Builds the program of every edition, also of the one that exists only for tests, and looks into each. Then it builds one with all kinds: there the
# same check has to find the others. For customers, build_setup.sh looks into the finished Windows app of each edition too.
set -e
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
make() { # project, name of the folder, more settings
  project=$1 folder=artifacts/editions/site/$2; shift 2
  rm -rf "$folder/publish/$project"
  "$dotnet" publish "src/Apps/$project" -c Release --artifacts-path "$folder" -p:MoreBusinesses="$PWD/tests/Kinds/" "$@" -v quiet -clp:NoSummary
}
for kind in Restaurant Kiosk; do
  make App.Site "$kind" -p:Edition="$kind"
  python3 tools/check_edition.py "artifacts/editions/site/$kind/publish/App.Site/release" "$kind"
  make App.Windows "$kind" -p:Edition="$kind" -r win-x64 --no-self-contained
  python3 tools/check_edition.py "artifacts/editions/site/$kind/publish/App.Windows/release_win-x64" "$kind"
done
make App.Site All
for kind in Restaurant Kiosk; do
  if python3 tools/check_edition.py artifacts/editions/site/All/publish/App.Site/release "$kind" >/dev/null; then
    echo "The check does not notice that a program with all kinds is no edition for $kind."; exit 1
  fi
done
# An edition that runs has its own names, and its own business in the demonstration.
for kind in Restaurant Kiosk; do
  python3 tools/try_edition.py "artifacts/editions/site/$kind/publish/App.Site/release" "$kind"
done
