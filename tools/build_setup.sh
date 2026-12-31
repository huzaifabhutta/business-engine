#!/bin/sh
# Builds the one file that a customer opens: BusinessEngine-Setup-VERSION-x64.exe for ordinary computers, and the same for ARM.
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
tools/build_windows_app.sh
mkdir -p "$target"
target=$(cd "$target" && pwd)

build() {
  kind=$1
  "$dotnet" publish src/Apps/App.Launcher -c Release -r "win-$kind" --self-contained --artifacts-path "artifacts/launcher-$kind" \
    -p:UpdateKeyFile="$key" -p:DebugType=none -v quiet -clp:NoSummary
  stage=artifacts/setup-$kind
  rm -rf "$stage"; mkdir -p "$stage/versions"
  cp "artifacts/launcher-$kind/publish/App.Launcher/release_win-$kind/Business Engine.exe" "$stage"
  cp -R "artifacts/windows-$kind/publish/App.Windows/release_win-$kind" "$stage/versions/$version"
  tools/sign.sh "$stage/Business Engine.exe"
  file=$target/BusinessEngine-Setup-$version-$kind.exe
  nsis=$root/.tools/nsis
  [ -x "$nsis/bin/makensis" ] && export NSISDIR="$nsis/share/nsis" || nsis=$(dirname "$(dirname "$(command -v makensis)")")
  "$nsis/bin/makensis" -V4 -DKIND="$kind" -DVERSION="$version" -DSTAGE="$root/$stage" -DTARGET="$file" -DSIGN="$root/tools/sign.sh" \
    -DCOMPRESSION="${COMPRESSION:-lzma}" tools/setup/setup.nsi > "$stage.log" || { tail -20 "$stage.log"; exit 1; }
  python3 tools/check_setup.py "$file" "$stage" "$stage.log" "$version" "$kind" ${key:+--customers}
}
# Both at the same time. Each has folders of its own.
build x64 & first=$!
build arm64 & second=$!
result=0
wait $first || result=1
wait $second || result=1
exit $result
