#!/bin/sh
# Fetches osslsigncode, which puts a signature for Windows on a program, into .tools, which git ignores. Nothing is installed.
# It is only a tool for us (GPL 3), and no part of what customers get.
set -e
cd "$(dirname "$0")/.."
version=2.16
target=.tools/signer
[ "$(cat "$target/version" 2>/dev/null)" = "$version" ] && exit 0
[ "$(uname -s)-$(uname -m)" = Darwin-arm64 ] || { echo "Name another program for signing with SIGN_COMMAND."; exit 1; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
fetch() { # name, address, checksum
  curl -fsSL --max-time 100 -H "Authorization: Bearer QQ==" -o "$work/$1.tar.gz" "https://ghcr.io/v2/homebrew/core/$2/blobs/sha256:$3"
  echo "$3  $work/$1.tar.gz" | shasum -a 256 -c - >/dev/null || { echo "The download does not match its checksum."; exit 1; }
  mkdir "$work/$1"; tar -xzf "$work/$1.tar.gz" -C "$work/$1" --strip-components 2
}
fetch signer osslsigncode 2d9d1bcd279a494195c38dce1c3c2585cb8239f5da38a49cb2aa2fc35569e788
fetch openssl openssl/4 a7fa87b8faa4ae940da7f0f02121d5f6fbfe9927902ee34b74b89b370ac06d33

# It looks for its libraries where Homebrew would have installed them. Here they are beside it.
mkdir "$work/new"
cp "$work/signer/bin/osslsigncode" "$work/openssl/lib/libssl.4.dylib" "$work/openssl/lib/libcrypto.4.dylib" "$work/new"
chmod u+w "$work"/new/*
for file in "$work/new/osslsigncode" "$work/new/libssl.4.dylib"; do
  otool -L "$file" | awk '/@@HOMEBREW/ {print $1}' | while read -r library; do
    install_name_tool -change "$library" "@loader_path/$(basename "$library")" "$file" 2>/dev/null
  done
done
codesign --force --sign - "$work"/new/* 2>/dev/null
rm -rf "$target"; mkdir -p .tools; mv "$work/new" "$target"
echo "$version" > "$target/version"
echo "osslsigncode $version is ready in $target"
