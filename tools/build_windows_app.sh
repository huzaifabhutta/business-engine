#!/bin/sh
# Builds the Windows app of one edition with everything it needs, for ordinary computers and for ARM. It also works on a Mac.
# build_windows_app.sh KIND, such as Restaurant (src/Businesses). Its files stay apart from those of other editions and of the usual build, so a
# program that runs from there is not disturbed.
set -e
cd "$(dirname "$0")/.."
names=$(python3 tools/editions.py "$1"); eval "$names"
# Windows shows it when it asks whether a file may change the computer.
export EDITION_PRODUCT
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
for kind in x64 arm64; do
  folder=artifacts/editions/$EDITION_KIND/windows-$kind/publish/App.Windows/release_win-$kind
  # What an earlier build left would be packed too.
  rm -rf "$folder"
  "$dotnet" publish src/Apps/App.Windows -c Release -r "win-$kind" --self-contained --artifacts-path "artifacts/editions/$EDITION_KIND/windows-$kind" \
    -p:Edition="$EDITION_KIND" -p:PathMap="$PWD=/src" -p:PublishDocumentationFiles=false -p:PublishReferencesDocumentationFiles=false \
    -p:LicenceKeyFile="$LICENCE_KEYS" -p:OnlineService="$ONLINE_SERVICE" -v quiet -clp:NoSummary
  python3 tools/check_edition.py "$folder" "$EDITION_KIND"
  python3 tools/check_signatures.py --list "$folder" | tr "\n" "\0" | xargs -0 tools/sign.sh
  python3 tools/check_windows_app.py "$folder" "$kind" "$EDITION_KIND"
done
