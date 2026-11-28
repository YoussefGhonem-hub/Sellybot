# How the admin app's screens are built

Read this before writing a screen. The plan per phase is `../ADMIN-PHASES.md`.

## The rule

**The app does what admin.html does, with the same server calls and the same words.**

For every screen:

1. **Read the web's code first.** Find the section in `deploy/site/admin.html` and its JS functions (they're further down in the same file). For SellyStore, read `deploy/site/shop-admin/super.js` plus `domain-admin.js`, `ship-admin.js` and `brands-admin.js`.
2. **Read the server handler.** It's in `deploy/src/RiwaqChat/*.cs`.
3. **Use only what those give you.** Use the exact field names and actions, and never invent an endpoint.
4. **Report what's missing instead of working around it.** If something needs a server change, write it in your report.

## Files

**Don't change these:**
- `lib/core/*`
- `lib/ui/*`
- `lib/router.dart`
- `lib/main.dart`
- `pubspec.yaml`
- `android/`, `ios/`
- anything outside `mobile-app/app/lib/features/`

**What you may change:** only the files of your feature folder that you were given. They already exist as placeholders, with the class names and constructor parameters the router uses. Keep those exactly.

**Need a widget that isn't in the kit?** Put it in your own feature folder, e.g. `lib/features/stores/widgets.dart`.

**Don't** run `git`, `flutter pub add`, the emulator, or `D:\sellystore-work\mobile-harness\setup.ps1`.

## Imports

```dart
import 'package:go_router/go_router.dart';      // context.push('/stores/12'), context.pop()
import 'package:material_ui/material_ui.dart';  // NOT package:flutter/material.dart (deprecated in this Flutter)
import '../../ui/kit.dart';                     // Api, ApiError, Json helpers, fmt helpers, Sb colours, all widgets below
```

Other imports you may need:
- `../../core/live.dart`: `Badges.I.refresh()` after an action that changes a count.
- `../../core/lock.dart`: `AppLock.secure(true/false)` on money screens.
- `../../ui/web_screen.dart`: `openWeb(context, 'dashboard.html', 'title')`.
- `../../ui/charts.dart`: `MonthBars`.

## The server

```dart
final o = await Api.I.sa('stores');                                    // GET  superadmin.ashx?action=stores
final d = await Api.I.sa('store', q: {'id': '12'});                    // GET  superadmin.ashx?action=store&id=12
await Api.I.sa('request-approve', body: {'id': 5, 'paidEgp': 1200});   // POST superadmin.ashx?action=request-approve
final s = asJson(await Api.I.get('shop-admin.ashx', q: {'id': '7'}));  // GET  api/shop-admin.ashx?id=7
await Api.I.post('shop-admin.ashx', {'a': 'approve', 'id': 7});        // POST api/shop-admin.ashx
await Api.I.post('wa-admin.ashx', {...}, q: {'action': 'assign'});     // POST api/wa-admin.ashx?action=assign
```

- **Failures** throw `ApiError`, whose `.message` is the server's Arabic text. Show it as it is.
- **`BusyButton`** shows the error toast by itself. In your own `try/catch`, use `toast(context, errText(e), error: true)`.
- **401 / sign-in** is handled for you. The app renews the sign-in or goes back to the login.

**Reading JSON safely:**
- `m.s('name')`, `m.i('id')`, `m.n('price')` (double), `m.b('ok')`
- `m.m('plan')` (Map) and `m.mOrNull('plan')`
- `m.ls('items')` (List of Map), `m.l('x')`, `m.ss('tags')` (List of String)
- `asJson(x)` turns anything into a Map.

## Words and numbers

**Words:** Egyptian Arabic, the same words as the web page. Copy its labels, its empty-state lines and its toast texts.

**Numbers and dates:**

| Helper | Gives |
|---|---|
| `fmt(n, [digits])` | `١٬٢٣٤` |
| `money(n)` | `١٬٢٠٠ ج.م` |
| `usd(n)` | `١٫٢٥$` |
| `pct(n)` | `٤٠٪` |
| `date(iso)` | `٢٨ نوفمبر ٢٠٢٦` |
| `dateTime(iso)` | date with time |
| `clock(iso)` | time only |
| `ago(iso)` | `من ٥ دقيقة` |
| `daysLeft(iso)` | days left |
| `monthsAr(m)` | `٣ شهور` |
| `minutesAr(min)` | minutes in words |
| `weekdayTime(iso)` | weekday with time |
| `pctOf(used, limit)` | percent of a limit |
| `readNumber(text)` | reads Arabic or English digits typed into a field |

**Direction:** the app is right to left already. Use `EdgeInsetsDirectional` / `AlignmentDirectional`, and `Icons.chevron_left_rounded` for "open".

**Typed numbers:** a number field should accept Arabic digits too. Read it with `readNumber(controller.text)`, and use `keyboard: TextInputType.number`.

## Layout: phone first

- **Tables become cards.** A wide web table is a list of `CardBox`es. Show the 2–3 things that matter on the card, and the rest in a detail screen or a bottom sheet.
- **Long cards become parts.** Split them into `Expand` sections that open and close.
- **KPIs** go in `KpiGrid([Kpi(...), ...])`: two per row on a phone.
- **Filters** go in `Chips(values, selected, label, count, onSelect)` above the list.
- **Search** goes in `SearchBox(onChanged:)`, which waits 300 ms.
- **A screen** is `SbPage(title:, actions:, body:)`. The body is usually `LoadView<Json>(load:, builder: (context, data, reload) => Items([...]))`. That gives loading, the error with «جرّب تاني», and pull to refresh.
- **Reloading after an action:** keep a `GlobalKey<LoadViewState<Json>>` and call `key.currentState?.reload()`.

## The kit (`lib/ui/kit.dart`)

**Messages:**
- `toast(context, msg, {error})`.
- `confirm(context, title:, body:, ok:, danger:)`, which returns `Future<bool>`.
- `prompt(context, title:, label:, initial:, hint:, multiline:, required:, keyboard:)`, which returns `Future<String?>` (null = cancelled).
- `pickFrom(context, title:, items:, label:, sub:, selected:)`, a bottom sheet of choices.
- Never use the phone's own grey dialogs (the same rule as the web's sb-dialog). `confirm`/`prompt` are the app's sbConfirm/sbPrompt. A danger action is red, with a clear button text («احذف», «اقفل المتجر»), never just «تمام».

**Widgets:**

| Widget | What it is |
|---|---|
| `LoadView` | loading, error with «جرّب تاني», pull to refresh around one request |
| `ErrorState`, `EmptyState(text, icon:, action:)` | error and empty states |
| `SbPage`, `Items(children)` | a screen; the padded list most screens are |
| `CardBox(child, onTap:, color:, border:)` | a card |
| `Section(title:, sub:, trailing:, children:)` | a titled group of rows or cards |
| `Expand(title:, sub:, child:, open:)` | a card that opens and closes |
| `InfoRow(label, value: / child:)` | "label …… value" |
| `Kpi(label:, value:, sub:, icon:, color:, onTap:)`, `KpiGrid` | KPI tiles |
| `Pill(text, color:, solid:)` | a small rounded label |
| `CountDot(n)` | a red count; nothing when 0 |
| `Chips<T>` | one choice of a few, in a scrolling row |
| `SearchBox` | waits until typing stops |
| `UsageBar(pct)` | red from 85, like the web |
| `Note(text, color:, icon:, action:)` | the web's coloured notes and warning bars |
| `Avatar(name)` | |
| `BusyButton(label, onPressed: () async {...}, done: 'اتحفظ ✅', danger:, ghost:, icon:, expand:)` | spinner while it runs, the error toast if it fails |
| `Field(controller, label, hint:, helper:, keyboard:, multiline:, obscure:, suffix:, dir:)` | a form field |
| `SwitchRow(title:, sub:, value:, onChanged:)` | a switch with a line under it |

**Links:**
- `openUrl(context, url)`: the phone's browser.
- `openWhatsApp(context, phone, [text])`: wa.me.
- `copyText(context, text)`.

**Colours:** `final s = Sb.of(context);`, then `s.brand`, `s.ok`, `s.err`, `s.warn`, `s.info`, `s.muted`, `s.line`, `s.card`, `s.soft`, `s.ink`.

## Routes (already in `lib/router.dart`)

| Route | Screen |
|---|---|
| `/home` | home |
| `/inbox?tab=requests\|tickets` | requests and tickets |
| `/stores` | stores |
| `/more` | the rest of the menu |
| `/requests/:id` | a plan request |
| `/tickets/:id` | a ticket |
| `/stores/new` | a new store |
| `/stores/:id?tab=plan\|usage\|history\|data\|tickets` | a store |
| `/shops` | rented stores |
| `/shops/setup` | «تشغيل المتاجر» |
| `/shops/:id` (the store id) | a rented store |
| `/wa` | the WhatsApp server |
| `/money` | «المكسب والتكلفة» |
| `/subs?store=<name or slug>` | subscriptions |
| `/plans`, `/plans/:id` (0 = new) | plans; one plan |
| `/locks` | features per plan |
| `/meta`, `/tg` | Messenger/Instagram, Telegram |
| `/sellychat`, `/council` | «محادثاتي», «فكّر معانا» |
| `/settings` | settings |
| `/settings/notify`, `/settings/devices`, `/settings/apns`, `/settings/jobs`, `/settings/password` | settings pages |
| `/web?url=&title=` (use `openWeb`) | a web page inside the app |

## Checking your work

- **The analyzer:** run `flutter analyze lib/features/<yours>` from `mobile-app/app`. Your files must have no errors and no warnings.
- **The local test site** runs this branch's server: `http://localhost:5960`, admin `admin` with the local password from `D:\sellystore-work\mobile-harness\admin-pass.ps1` (outside the repo). Use it to see the real JSON before you write a screen. Keep the cookie file in your scratchpad:

  ```bash
  CK="<your scratchpad>/ck.txt"
  curl -s -c "$CK" -b "$CK" -H 'X-Requested-With: fetch' -H 'Content-Type: application/json' -d '{"username":"admin","password":"<local password>"}' 'http://localhost:5960/api/superadmin.ashx?action=login'
  curl -s -b "$CK" -H 'X-Requested-With: fetch' 'http://localhost:5960/api/superadmin.ashx?action=stores'
  ```

- **Test data:** you may create it through the same API (e.g. `store-create`). It's a throwaway local database, and other agents use it too, so don't delete what you didn't create.
- **Screenshots** on the emulator are taken by the main session after you report.

## Report back

- **Files:** the files you wrote.
- **What works:** every web action you covered, and how.
- **What doesn't:** anything you couldn't do or weren't sure of, with the reason.
- **Server problems:** anything wrong you found in the server or the web page (don't fix them).
