#!/bin/sh
# Puts our signature for Windows on programs, with the time of a trusted service. So they stay valid after the certificate has ended.
# SIGN_COMMAND names the program that belongs to the certificate that we bought. It gets one file, and signs it with SHA-256.
# SIGN_TIME_SERVICE names another service for the time than the one below.
# Without SIGN_COMMAND, a certificate and a clock for tests are made here. Windows does not trust them, and warns people when they open a downloaded
# Setup.exe. build_setup.sh refuses to make one for customers with them.
set -e
root=$(cd "$(dirname "$0")/.." && pwd)
"$root/tools/get_signer.sh"
signer=$root/.tools/signer/osslsigncode
test=$root/.tools/test-certificate

make() { # name, words behind "TEST", purpose
  [ -f "$test/$1.pem" ] && [ -f "$test/$1.key" ] && return
  mkdir -p "$test"
  openssl req -x509 -newkey rsa:3072 -sha256 -days 3650 -nodes -keyout "$test/$1.key" -out "$test/$1.pem" \
    -subj "/CN=Business Engine TEST$2" -addext "extendedKeyUsage=$3" -addext "keyUsage=digitalSignature" 2>/dev/null
}

add_time() { # file
  for pause in 2 5 0; do
    rm -f "$1.signed"
    if "$signer" add -ts "${SIGN_TIME_SERVICE:-http://time.certum.pl}" -h sha256 -in "$1" -out "$1.signed" >/dev/null 2>&1; then
      mv "$1.signed" "$1"
      return
    fi
    sleep "$pause"
  done
  rm -f "$1.signed"
  echo "$(basename "$1") got no time from ${SIGN_TIME_SERVICE:-http://time.certum.pl}. Without it, the signature would end with the certificate. Check the internet and build again." >&2
  exit 1
}

for file in "$@"; do
  if [ -n "$SIGN_COMMAND" ]; then
    "$SIGN_COMMAND" "$file" || { echo "$SIGN_COMMAND did not sign $(basename "$file")." >&2; exit 1; }
    add_time "$file"
    continue
  fi
  make code "" codeSigning
  make time " time" critical,timeStamping
  rm -f "$file.signed"
  "$signer" sign -certs "$test/code.pem" -key "$test/code.key" -TSA-certs "$test/time.pem" -TSA-key "$test/time.key" -h sha256 -n "${EDITION_PRODUCT:-Business Engine}" \
    -in "$file" -out "$file.signed" >/dev/null
  mv "$file.signed" "$file"
done
