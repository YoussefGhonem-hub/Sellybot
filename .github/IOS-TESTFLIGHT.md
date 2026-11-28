# iPhone app → TestFlight

`.github/workflows/ios-testflight.yml` builds the Sellybot iPhone app (`mobile-app/app`), signs it, uploads it to App Store Connect, waits for Apple to process it, and checks that it is in the internal TestFlight group **Team**. On the iPhone: open **TestFlight** → **Sellybot** → **Install** (or **Update**).

| | |
|---|---|
| App Store Connect app | "Sellybot \| سيللي بوت", Apple ID 6840321578, bundle id `online.sellybot.app` |
| Runner | `macos-26`, Xcode 26.6 (pinned by path in `XCODE_APP`), Flutter 3.50.1 |
| Time from push to "ready in TestFlight" | about 11 minutes. The first real run (2026-11-28, build 1062) took 10.5: 2 to build the IPA, 1.5 to upload, 2.5 for Apple's processing, and the rest for the machine, Flutter and pods. |

## What starts a build

- **A push to `uat`** that changes anything under `mobile-app/app/`, or the workflow file itself. A push that only changes the website builds nothing; that's the `paths` filter. Deploy UAT still publishes the website as before.
- **By hand:** GitHub → **Actions** → **iPhone app to TestFlight** → **Run workflow** → choose the branch → **Run workflow**. From a terminal: `gh workflow run ios-testflight.yml --ref uat`.

Only one build runs at a time. A second one waits; a running upload is never cancelled.

There is no pull-request trigger, so forks never reach the secrets. Every third-party action is pinned to a full commit SHA.

This is the only workflow that uploads the iPhone app. The other one, `mobile-ios.yml`, only checks on pushes to `main` that the iOS side compiles without signing (since 6859966). Its old `APPSTORE_*` / `APPLE_TEAM_ID` secrets are no longer used.

## Where to see it

- **The run:** Actions → **iPhone app to TestFlight**. The run's summary page shows the version, the build number, and how long the build, the upload and Apple's processing took.
- **The build:** App Store Connect → Apps → Sellybot → TestFlight, and the TestFlight app on the iPhone. The group **Team** gets every build by itself (it has access to all builds); the workflow checks this and adds the build through the API if that ever changes.

## The secrets

Repo → Settings → Secrets and variables → Actions. Only the names are listed here. A note of what each one is, without values, is kept next to the files on the owner's PC: `Downloads\secrets\sellybot-ios\README.txt`.

| Secret | What it is |
|---|---|
| `ASC_KEY_ID` | App Store Connect API key ID |
| `ASC_ISSUER_ID` | that key's issuer ID |
| `ASC_KEY_P8_BASE64` | the key's `.p8` file, base64 |
| `IOS_DIST_P12_BASE64` | the Apple Distribution certificate and its private key (`.p12`), base64 |
| `IOS_DIST_P12_PASSWORD` | the `.p12`'s password |
| `IOS_PROFILE_BASE64` | the App Store provisioning profile "Sellybot App Store CI", base64 |
| `KEYCHAIN_PASSWORD` | a random password for the build machine's temporary keychain |

The profile is kept in a secret rather than fetched in each run, so a build never depends on creating anything at Apple.

The workflow handles these values on the build machine as follows:
- It never prints them, and it turns off shell tracing where keys are handled.
- It masks the team id.
- An `always` step deletes the temporary keychain and every key, certificate and profile file.

## How the build is made

1. Flutter `pub get`, then `flutter build ios --config-only` (writes the Podfile, which isn't in the repo), then `pod install`.
2. Two changes on the build machine only, never committed:
   - `ITSAppUsesNonExemptEncryption = NO` goes into `ios/Runner/Info.plist`. The app uses only the encryption iOS provides (HTTPS), so TestFlight doesn't stop at the export-compliance question. To keep it in the repo instead, add this to `mobile-app/app/ios/Runner/Info.plist`: `<key>ITSAppUsesNonExemptEncryption</key><false/>`.
   - Manual signing settings are appended to `ios/Flutter/Release.xcconfig`. That file belongs to the app target only, so the Pods targets never see a provisioning profile.
3. `flutter build ipa` with an `ExportOptions.plist` made in the run (method `app-store-connect`, manual signing). The run then checks the IPA's build number and encryption key.
4. `xcrun altool --upload-app` with the API key.
5. `.github/ios/asc.mjs wait` polls the API until the build is `VALID` (up to 50 minutes).
6. `.github/ios/asc.mjs testers` checks the group, and waits until the build is ready for internal testing.

## Build numbers

- **Version name:** from `pubspec.yaml`. `version: 1.0.0+1` → `1.0.0`. The `+1` there is ignored.
- **Build number:** the highest build number App Store Connect has for the app, plus 1. It is read through the API in each run.
- **Re-runs:** a re-run of the same run adds its attempt number instead of 1. So a re-run never sends a number Apple has already seen, even if the first attempt's upload isn't listed yet. A gap of one number is harmless.

## A new version for the App Store

- Change `version:` in `mobile-app/app/pubspec.yaml`, for example `1.0.0+1` → `1.1.0+1`, and push to `uat`.
- The build number keeps counting up across versions, which Apple accepts.
- Sending a build to App Store review is done by hand in App Store Connect. This pipeline only feeds TestFlight.

## Renewing the certificate and profile

| | Id | Expires |
|---|---|---|
| Apple Distribution certificate (made for this pipeline on 2026-11-28) | 4SQ65YXKK7 | 2027-11-28 |
| App Store profile "Sellybot App Store CI" | 3HCDXMMKTH | 2027-11-28 |

A few weeks before 2027-11-28, on a PC with node, openssl and gh signed in to this repo:

```bash
export ASC_KEY_ID=...  ASC_ISSUER_ID=...  ASC_KEY_PATH=/path/to/AuthKey_XXXX.p8
bash .github/ios/renew.sh "C:/Users/<you>/Downloads/secrets/sellybot-ios-2027"
```

That makes a new certificate and profile into that folder (never inside the repo) and updates the three secrets. Then run the workflow once by hand.

- **Certificate limit:** Apple allows at most 3 distribution certificates per team, and this team uses them for other apps too. If Apple refuses ("You already have a current Distribution certificate"), nothing is revoked. The owner chooses which certificate to revoke, then runs the script again. `node .github/ios/asc.mjs info` lists the certificates, profiles, groups and latest builds, read only.
- **Profile only:** if only the profile became invalid (for example after the app gained a new capability), run `bash .github/ios/renew.sh <folder of the current files> profile`.
- **Apple's SDK rule:** since 2026-04-28, uploads must be built with Xcode 26 and the iOS 26 SDK. From April 2027 the iOS 27 SDK is required. Then change `XCODE_APP` to the runner's Xcode 27 path (and `runs-on` if a newer macOS image is needed).

## Common failures

| Where | What it says | Fix |
|---|---|---|
| Keys and signing | `A secret is missing (…)` | Set that secret (table above). |
| Keys and signing | `security: SecKeychainItemImport: MAC verification failed` | `IOS_DIST_P12_PASSWORD` doesn't match the `.p12`. Set both again from the same folder. |
| Version and build number | `401 NOT_AUTHORIZED` | The API key was revoked, or the issuer/key id secrets don't match. Make a new key (App Store Connect → Users and Access → Integrations → App Store Connect API) and set the three `ASC_*` secrets. |
| Build the IPA | `No profile for team … matching 'Sellybot App Store CI'` or `doesn't include signing certificate` | The profile expired or was remade. Run `renew.sh … profile`. |
| Build the IPA | `Provisioning profile … doesn't include the … entitlement` | The app gained a capability. Turn it on for `online.sellybot.app` in the Apple Developer site, then `renew.sh … profile`. |
| Build the IPA | Swift/SDK errors from a plugin | A plugin needs a newer SDK. Move `XCODE_APP` / `runs-on` to the newest Xcode. |
| Upload | `The bundle version must be higher than the previously uploaded version` | Another tool uploaded a higher number. Re-run: the next run reads the highest number again. |
| Upload | `Invalid Swift Support` / `ITMS-90xxx` | Read the message in the log; Apple also emails the account holder. |
| Wait for Apple's processing | `INVALID` or a timeout | Apple emails the reason. A timeout usually means Apple is slow: re-run later. |
| Internal testers | `MISSING_EXPORT_COMPLIANCE` | The encryption key didn't reach the build. Check the "Export compliance" step. |
