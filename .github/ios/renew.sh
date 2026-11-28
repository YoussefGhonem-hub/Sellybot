#!/usr/bin/env bash
# Renews the iPhone app's signing for .github/workflows/ios-testflight.yml and puts it in the GitHub secrets.
#   bash .github/ios/renew.sh <new folder outside the repo>          a new Apple Distribution certificate + App Store profile
#   bash .github/ios/renew.sh <folder of the current files> profile  only a new profile for the current certificate
# Needs: node, openssl, gh (signed in, in this repo), and the App Store Connect API key:
#   ASC_KEY_ID, ASC_ISSUER_ID, ASC_KEY_PATH (the .p8 file). See .github/IOS-TESTFLIGHT.md.
set -euo pipefail
set +x
DIR="${1:?give a folder outside the repo, for example C:/Users/<you>/Downloads/secrets/sellybot-ios-2027}"
WHAT="${2:-all}"
: "${ASC_KEY_ID:?set ASC_KEY_ID}" "${ASC_ISSUER_ID:?set ASC_ISSUER_ID}" "${ASC_KEY_PATH:?set ASC_KEY_PATH to the .p8 file}"
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(git -C "$HERE" rev-parse --show-toplevel)"
mkdir -p "$DIR"
case "$(cd "$DIR" && pwd)" in "$ROOT"*) echo "the folder must be outside the repo ($ROOT)"; exit 1;; esac
b64() { base64 < "$1" | tr -d '\r\n'; }

if [ "$WHAT" = "profile" ]; then
  node "$HERE/asc.mjs" profile "$DIR"
else
  node "$HERE/asc.mjs" signing "$DIR"
  b64 "$DIR/dist.p12" | gh secret set IOS_DIST_P12_BASE64
  gh secret set IOS_DIST_P12_PASSWORD < "$DIR/p12-password.txt"
fi
b64 "$DIR/profile.mobileprovision" | gh secret set IOS_PROFILE_BASE64
echo "The secrets are updated. Run the workflow once by hand (Actions > iPhone app to TestFlight > Run workflow) to check."
