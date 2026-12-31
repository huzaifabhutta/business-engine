# What a version for customers needs, for build_setup.sh and build_update.sh. "." reads it. Each of these is only set by whoever publishes:
# SIGN_COMMAND    the program of the bought certificate for Windows (tools/sign.sh)
# LICENCE_KEYS    the file with the public keys of the licences, one in a line (App.Cloud --new-licence-key)
# ONLINE_SERVICE  the address of the online service, with https://
require_release_settings() {
  missing=
  [ -n "$SIGN_COMMAND" ] || missing="$missing SIGN_COMMAND"
  [ -f "$LICENCE_KEYS" ] || missing="$missing LICENCE_KEYS"
  case "$ONLINE_SERVICE" in https://?*) ;; *) missing="$missing ONLINE_SERVICE" ;; esac
  [ -z "$missing" ] && return
  echo "Not a version for customers. Set these first (docs/RELEASING.md):$missing" >&2
  exit 2
}
