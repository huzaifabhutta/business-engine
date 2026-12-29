#!/bin/sh
# Fetches NSIS, which makes Setup.exe, into .tools, which git ignores. Nothing is installed. Zlib licence.
set -e
cd "$(dirname "$0")/.."
version=3.13
target=.tools/nsis
[ "$(cat "$target/version" 2>/dev/null)" = "$version" ] && exit 0

case "$(uname -s)-$(uname -m)" in
  Darwin-arm64) checksum=fb902fdc6f21f2d0dee4f78d6a1350263901624217ed2ae591b94d107e665a38 ;;
  *) echo "Install NSIS $version or later, so that makensis is found."; command -v makensis >/dev/null && exit 0; exit 1 ;;
esac

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
# The builds of Homebrew are public. The word after Bearer is the same for everyone.
curl -fsSL --max-time 100 -H "Authorization: Bearer QQ==" -o "$work/nsis.tar.gz" "https://ghcr.io/v2/homebrew/core/makensis/blobs/sha256:$checksum"
echo "$checksum  $work/nsis.tar.gz" | shasum -a 256 -c - >/dev/null || { echo "The download does not match its checksum."; exit 1; }
mkdir "$work/nsis"
tar -xzf "$work/nsis.tar.gz" -C "$work/nsis" --strip-components 2
rm -rf "$target"; mkdir -p .tools; mv "$work/nsis" "$target"
echo "$version" > "$target/version"
echo "NSIS $version is ready in $target"
