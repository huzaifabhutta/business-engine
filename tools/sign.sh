#!/bin/sh
# Puts our signature for Windows on programs. SIGN_COMMAND names the program that belongs to the certificate that we bought. It gets one file.
# Until then, a certificate for tests is made here. Windows does not trust it, and warns people when they open a downloaded Setup.exe.
set -e
root=$(cd "$(dirname "$0")/.." && pwd)
for file in "$@"; do
  if [ -n "$SIGN_COMMAND" ]; then "$SIGN_COMMAND" "$file"; continue; fi
  "$root/tools/get_signer.sh"
  test=$root/.tools/test-certificate
  if [ ! -f "$test/key.pem" ]; then
    mkdir -p "$test"
    openssl req -x509 -newkey rsa:3072 -sha256 -days 3650 -nodes -keyout "$test/key.pem" -out "$test/certificate.pem" \
      -subj "/CN=Business Engine TEST" -addext "extendedKeyUsage=codeSigning" -addext "keyUsage=digitalSignature" 2>/dev/null
  fi
  rm -f "$file.signed"
  "$root/.tools/signer/osslsigncode" sign -certs "$test/certificate.pem" -key "$test/key.pem" -h sha256 -n "Business Engine" -in "$file" -out "$file.signed" >/dev/null
  mv "$file.signed" "$file"
done
