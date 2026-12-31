#!/bin/sh
# Builds the one file that a customer opens: PROGRAM-Setup-VERSION-x64.exe for ordinary computers, and the same for ARM.
# It makes them for every edition (src/Businesses), or for the one that EDITION names, such as EDITION=Restaurant.
# build_setup.sh PUBLIC-KEY-FILE [TARGET-FOLDER]
# The key belongs to the one that signs updates (docs/RELEASING.md). With "test" instead, the program works but never accepts an update.
# For customers, tools/release_settings.sh names what else has to be set.
set -e
. "$(dirname "$0")/release_settings.sh"
case "$1" in
  test) key= ;;
  *) [ -f "$1" ] || { echo "Name the file with the public key for updates, or \"test\"."; exit 2; }
     grep -q "BEGIN PUBLIC KEY" "$1" || { echo "$1 is not a public key."; exit 2; }
     require_release_settings
     LICENCE_KEYS=$(cd "$(dirname "$LICENCE_KEYS")" && pwd)/$(basename "$LICENCE_KEYS")
     key=$(cd "$(dirname "$1")" && pwd)/$(basename "$1") ;;
esac
cd "$(dirname "$0")/.."
root=$PWD
target=${2:-artifacts/setup}
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 LICENCE_KEYS ONLINE_SERVICE
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
if [ -n "$key" ]; then python3 tools/check_packages.py --release; fi
tools/get_nsis.sh
mkdir -p "$target"
target=$(cd "$target" && pwd)

build() {
  kind=$1
  parts=artifacts/editions/$EDITION_KIND
  "$dotnet" publish src/Apps/App.Launcher -c Release -r "win-$kind" --self-contained --artifacts-path "$parts/launcher-$kind" \
    -p:Edition="$EDITION_KIND" -p:UpdateKeyFile="$key" -p:DebugType=none -v quiet -clp:NoSummary
  stage=$parts/setup-$kind
  rm -rf "$stage"; mkdir -p "$stage/versions"
  cp "$parts/launcher-$kind/publish/App.Launcher/release_win-$kind/$EDITION_PRODUCT.exe" "$stage"
  cp -R "$parts/windows-$kind/publish/App.Windows/release_win-$kind" "$stage/versions/$version"
  tools/sign.sh "$stage/$EDITION_PRODUCT.exe"
  file=$target/$EDITION_PROGRAM-Setup-$version-$kind.exe
  nsis=$root/.tools/nsis
  [ -x "$nsis/bin/makensis" ] && export NSISDIR="$nsis/share/nsis" || nsis=$(dirname "$(dirname "$(command -v makensis)")")
  "$nsis/bin/makensis" -V4 -DKIND="$kind" -DVERSION="$version" -DSTAGE="$root/$stage" -DTARGET="$file" -DSIGN="$root/tools/sign.sh" \
    -DPRODUCT="$EDITION_PRODUCT" -DNAME="$EDITION_PROGRAM" -DPORTS="$EDITION_PORTS" -DDEMO_PORT="$((EDITION_PORT + 10))" -DICON="$EDITION_ICON" \
    -DCOMPRESSION="${COMPRESSION:-lzma}" tools/setup/setup.nsi > "$stage.log" || { tail -20 "$stage.log"; exit 1; }
  python3 tools/check_setup.py "$file" "$stage" "$stage.log" "$version" "$kind" "$EDITION_KIND" ${key:+--customers}
}
for edition in ${EDITION:-$(python3 tools/editions.py)}; do
  names=$(python3 tools/editions.py "$edition"); eval "$names"; export EDITION_PRODUCT
  tools/build_windows_app.sh "$edition"
  # Both at the same time. Each has folders of its own.
  build x64 & first=$!
  build arm64 & second=$!
  result=0
  wait $first || result=1
  wait $second || result=1
  [ $result = 0 ] || exit $result
done
