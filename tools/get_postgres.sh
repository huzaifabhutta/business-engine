#!/bin/sh
# Fetches a portable PostgreSQL for the storage tests into .tools, which git ignores. Nothing is installed.
set -e
cd "$(dirname "$0")/.."
version=17.12.0
target=.tools/postgres
[ "$(cat "$target/version" 2>/dev/null)" = "$version" ] && exit 0

case "$(uname -s)-$(uname -m)" in
  Darwin-arm64) platform=darwin-arm64v8; checksum=31fcf0b329fa909e050c1bc615bdb0fd6180add1043c2612f5acd5a086449c0b ;;
  *) echo "Set ENGINE_POSTGRES_BIN to the bin folder of PostgreSQL 17 or later on this computer."; exit 1 ;;
esac

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
name=embedded-postgres-binaries-$platform
curl -fsS --max-time 100 -o "$work/postgres.jar" "https://repo1.maven.org/maven2/io/zonky/test/postgres/$name/$version/$name-$version.jar"
echo "$checksum  $work/postgres.jar" | shasum -a 256 -c - >/dev/null || { echo "The download does not match its checksum."; exit 1; }
unzip -q "$work/postgres.jar" -d "$work/jar"
rm -rf "$target"; mkdir -p "$target"
tar -xJf "$work"/jar/*.txz -C "$target"
echo "$version" > "$target/version"
echo "PostgreSQL $version is ready in $target"
