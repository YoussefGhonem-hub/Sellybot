# Android app → Google Play (internal testing)

`.github/workflows/android-play.yml` builds the Sellybot Android app (`mobile-app/app`), signs it with the upload key, and makes it the release of Google Play's **internal testing** track. Internal testing has no review: testers on the list get it in Google Play within minutes. It is the Android twin of `ios-testflight.yml`.

**Production** is never changed by a push. A build goes to everyone only when someone asks for it (see below). Google then reviews it, and it goes live by itself, because managed publishing is off.

| | |
|---|---|
| Play app | "Sellybot \| سيللي بوت", package `online.sellybot.app`, Play App Signing on (Google holds the app signing key) |
| Runner | `ubuntu-24.04`, JDK 21 (JDK 17 if 21 is missing), Flutter 3.50.1 |
| Service account | `sellybot-play-upload@sellybot-play.iam.gserviceaccount.com` (Google Cloud project `sellybot-play`, no billing; Play Android Developer API on) |

## What starts a build

- **Never a push** (since 2026-12-16): the repo is private, so every build uses up the account's free minutes. Only by hand.
- **By hand:** GitHub → **Actions** → **Android app to Google Play** → **Run workflow**, with **production** left empty. From a terminal: `gh workflow run android-play.yml --ref uat`.

Only one run goes at a time. A second one waits, and a running upload is never cancelled. There is no pull-request trigger, so forks never reach the secrets. Every action is pinned to a full commit SHA.

## Numbers

- **Version name:** from `pubspec.yaml` (`version: 1.1.3+6` → `1.1.3`). Bump it on `main` when a release should show a new number.
- **versionCode:** Google Play's highest so far + 1, read from the API (`play.mjs next-code`). A re-run adds its attempt number, so a code is never sent twice. The `+6` in pubspec is ignored here.
- The bundle must be signed by the upload key: the run checks the certificate's SHA-1 (`UPLOAD_SHA1`) and stops before uploading anything else.

## Sending a build to everyone (production)

GitHub → Actions → **Android app to Google Play** → **Run workflow** → **production** = a versionCode, or `latest` (the newest on internal testing), and optionally **notes** = the Arabic «What's new» text. From a terminal: `gh workflow run android-play.yml --ref uat -f production=latest -f notes="..."`.

The build is NOT rebuilt: the same bundle the testers used goes to production. `play.mjs` refuses a versionCode that isn't newer than production's.

Once Google approves it and it is live, set the Android version in admin «📱 تحديث الأبلكيشن» (or `dbo.AppSettings` `AppLatest_android` = `1.1.3+<versionCode>`), so older phones get the update window. This step is by hand on purpose: the API can't tell when Google's review has finished.

## Testers

Play Console → Sellybot → **Test and release** → **Testing** → **Internal testing** → **Testers**: make an email list, tick it, save. Each tester opens the **Join on the web** link once with that Google account, then installs or updates Sellybot from Google Play. Up to 100 testers.

## The secrets

Repo → Settings → Secrets and variables → Actions. Only the names are listed here.

| Secret | What it is |
|---|---|
| `PLAY_SERVICE_ACCOUNT_JSON` | the service account's JSON key (Google Cloud → IAM & Admin → Service Accounts → Keys) |
| `ANDROID_KEYSTORE_B64` | the upload keystore (`.jks`), base64 |
| `ANDROID_KEYSTORE_PASSWORD` | its store password |
| `ANDROID_KEY_ALIAS` | the key's alias |
| `ANDROID_KEY_PASSWORD` | the key's password |

The service account has app permissions on Sellybot only: release to testing tracks, release to production, manage testing tracks, view app information. It is NOT an admin and sees no financial data.

**If the app moves to another Play developer account**, the service account must be invited again in that account (Users and permissions). Permissions belong to the account, not to the app.

**If a key leaks:**
- The JSON key: delete it in Google Cloud → Service Accounts → Keys, make a new one, and update `PLAY_SERVICE_ACCOUNT_JSON`.
- The upload key: Play Console → **Test and release** → **App integrity** → **Request upload key reset**. Google holds the app signing key, so the app itself is safe.

## Checking by hand

`PLAY_KEY_PATH=<key.json> node .github/android/play.mjs tracks` lists every track and its releases and changes nothing.
