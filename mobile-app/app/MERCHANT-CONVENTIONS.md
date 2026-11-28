# How the merchant app's screens are built

The plan is [../MERCHANT-PHASES.md](../MERCHANT-PHASES.md). The admin part's rules are [CONVENTIONS.md](CONVENTIONS.md): read it too (the kit, the JSON helpers, the number and date helpers, the layout rules). Everything there holds, except where this file says otherwise.

## The rule

**The app does what the owner's web dashboard does, with the same server calls and the same words.**

For every screen:
1. **Read the web's code first:**
   - The owner's dashboard: `deploy/site/dashboard.html` (its tabs and their JS further down the same file).
   - «محادثاتي»: `deploy/site/inbox.html`.
   - «متجري»: `deploy/site/shop-admin/*.js`. The `app.js` file holds the frame and the tabs. Then:
     - `sell.js`: orders, the packing list, printing, the phone order.
     - `catalog.js` and `cat.js`: products and categories.
     - `ship.js` and `ship2.js`: shipping and the carriers.
     - `look.js`, `domain.js`, `seasons.js`, `rew.js`, `team.js`, `card.js`, `deliver.js`, `invoice.js`, `qr.js` and `brands.js`.
     - The lines are long, so search them with grep for the action names.
2. **Read the server handler.** It's `deploy/site/api/<name>.ashx`, which names its class in `deploy/src/RiwaqChat/*.cs`.
3. **Use only what those give you.** Use the exact field names and actions, and never invent an endpoint.
4. **Report what's missing instead of working around it.** A server change goes in your report, not in the server.

## Files

**Yours:** only your folder `lib/merchant/<yours>/`. Its `routes.dart` already exists, with the names `lib/router.dart` uses. Keep those names exactly:
- the routes list, e.g. `ordersRoutes`
- the tab class, if your folder has one

You may split your folder into as many files as you like.

**Don't change:**
- `lib/core/*`, `lib/ui/*`, `lib/router.dart`, `lib/main.dart`
- `pubspec.yaml`, `android/`, `ios/`
- other folders

If you need something there, put a copy in your folder or say so in your report.

**Don't run:** `git`, `flutter pub add`, the emulator, or `setup.ps1`.

## Routes

Your screens go in your `routes.dart` list, with `mTop` from `../../ui/nav.dart`:

```dart
import '../../ui/nav.dart';
final ordersRoutes = <RouteBase>[
  mTop('/m/orders/new', (s) => const PhoneOrderScreen()),
  mTop('/m/orders/:id', (s) => OrderScreen(id: idOf(s))),
];
```

- **Paths start with `/m/`.**
- **Order matters:** a fixed path like `/m/orders/new` goes before `/m/orders/:id`.
- **A tab screen** (`MOrdersScreen`, `MChatsScreen`, `MCrmScreen`, `MDataScreen`) is in the bottom bar. Give its `SbPage` `leading: const TabBack()` (from `../../ui/shell.dart`).
- **Any other screen** opens on top with `context.push('/m/...')` and gets its back button by itself.

**Routes other screens and the notifications open.** Each folder must provide these paths, with these parameters. Add more as you like.

| Folder | Must provide |
|---|---|
| base (main session) | `/m/home` and `/m/more` (tabs), `/m/account`, `/m/devices`, `/m/password`, `/m/delete`, `/m/news`, `/m/notify`, `/m/brands`, `/signup`, `/forgot` |
| inbox | tab `MChatsScreen`, `/m/chat?chan=<chan>&chat=<chat>` (one conversation, the same chan/chat the web's inbox uses), `/m/inbox-team` |
| orders | tab `MOrdersScreen` (the «متجري» tab opens on the orders), `/m/orders?st=<filter>` (the same list on top), `/m/orders/:id`, `/m/orders/new` (أوردر بالتليفون), `/m/prep`, `/m/returns`, `/m/reviews` |
| catalog | `/m/products?st=<filter>`, `/m/products/:id` (0 = a new product), `/m/categories` |
| shop | `/m/shop-home` (the store's status, link, publish, the setup list, and the way to every «متجري» setting), `/m/shop-domain`, `/m/ship` (shipping: zones, carriers, extras), `/m/pay-settings`, `/m/team`, `/m/rewards`, `/m/reports` |
| money | `/m/plan` (and `/m/plan?kind=renew\|upgrade\|topup\|wa\|shop` opens the request form on that), `/m/support`, `/m/support/:id`, `/m/council` |
| crm | tab `MCrmScreen` (when the plan has no «محادثاتي»), `/m/crm?group=<group>` (the list on top), `/m/crm/:id`, `/m/customer?phone=<digits>` (opens a customer by phone, from a chat or an order), `/m/offers`, `/m/offers/new?group=<group>`, `/m/offers/:id` |
| channels | tab `MDataScreen` (when «متجري» isn't open), `/m/data`, `/m/wa`, `/m/wa-lines`, `/m/growth`, `/m/meta`, `/m/tg`, `/m/shopify`, `/m/easyorders`, `/m/assistant`, `/m/chat-look`, `/m/install` |

**Linking to another folder:** use its path from this table, e.g. `context.push('/m/customer?phone=2010...')`. Never import its screens. If the path isn't there yet, the router shows «الصفحة دي مش موجودة».

## The server, for a store owner

```dart
final me = Me.I.value;                                                  // the dashboard's "me" (lib/core/me.dart)
if (Me.I.can('crm')) ...                                                // false when the plan hides it (me.hide), like data-feat
if (Me.I.hasShop) ...                                                   // «متجري» is open to this store
await Me.I.reload();                                                    // after changing anything "me" shows
final o = asJson(await Api.I.get('shop.ashx', q: {'a': 'orders', 'st': 'todo'}));   // GET  api/shop.ashx?a=orders&st=todo
await Api.I.post('shop.ashx', {'a': 'order-status', 'ids': [12], 'to': 'confirmed'});
final c = asJson(await Api.I.get('inbox.ashx', q: {'action': 'list', 'view': 'waiting'}));
await Api.I.post('inbox.ashx', {'chan': 'wa', 'chat': '...', 'text': 'أهلًا'}, q: {'action': 'send'});
```

- **The cookie** (`rc_auth`) is in the same cookie jar, so `Api.I.get` and `Api.I.post` work for every merchant endpoint.
- **`X-Requested-With: fetch`** is sent by itself.
- **Errors** throw `ApiError`, and `.message` is the server's Arabic text:
  - `403 plan_locked` has a ready message. Show it as it is.
  - **A feature the plan hides** isn't drawn at all, like the web.
- **Files** (`lib/ui/files.dart`):
  - **Pictures:** `pickImage(context)` gives a smaller JPEG with `.base64` / `.dataUrl` / `.width` / `.height`. `.smaller(480)` makes the small copy.
    - Product photos: `pickImages()`.
    - A logo: `pickImage(context, png: true, trim: true, maxSide: ...)` with the web's size (the chat's logo 400 px, «متجري»'s 900 px).
  - **Uploads:**
    - JSON: `{data: img.dataUrl}`. Check which form the web sends: a data URL or bare base64.
    - Multipart: `Api.I.multipart('inbox.ashx', q: {...}, fields: {...}, files: {'file': (bytes: b, name: 'x.jpg', mime: 'image/jpeg')}, onProgress: ...)`.
  - **Documents:** `pickFile(context, exts: ['xlsx'], maxMB: 5)`.
  - **Downloads:**
    - Export or PDF to the share sheet: `shareDownload(context, Api.I.bytes('shop.ashx', q: {'a': 'export', 'what': 'orders'}))`.
    - A picture that needs the cookie: `Api.I.bytes(...)` and then `Image.memory`.
  - **Printing:**
    - A printable page the server returns as HTML: `printHtml(html)` or `sharePdfFromHtml(context, html, 'labels')`.
    - Get the HTML with `utf8.decode((await Api.I.bytes(...)).bytes)`.
  - **Sharing:** text with `shareText(context, text)`, a QR code with `QrBox(url)`.
  - **Copy and open:** `copyText`, `openUrl`, `openWhatsApp` from the kit.
- **A streamed answer (SSE):** `Api.I.lines('council.ashx', q: {'action': 'ask'}, body: {...})` yields each `data:` line, and an `event:` line as `event:<name>`.
- **Polling while a screen is open** (the inbox every 3–6 s, a QR every 4 s): use a `Timer` that the screen cancels in `dispose()`. Stop when the app goes to the background.
- **Numbers the owner types** accept Arabic digits too: `readNumber`.
- **Money screens** (plan, payments): `AppLock.secure(true)` while open, like the admin's money screens.

## Words

- **Egyptian Arabic, the web dashboard's own words.** Copy its labels, its empty-state lines, its toasts, and its emoji.
- **«فكّر معانا»:** say «المستشارين» / «الرأي» / «فكرة», never «المجلس» / «الحكم» / «جلسة».
- **Never the phone's own grey dialogs.** Use the kit's `confirm` / `prompt` / `pickFrom`. A danger action is red and names what it does («احذف المنتج»).
- **A screen that is hard on a phone** (see §4 of the plan) shows a `Note` «الأسهل من الكمبيوتر» with a button that sends the dashboard link to the owner's WhatsApp: `openWhatsApp(context, Me.I.value.s('phone'), 'https://sellybot.online/dashboard.html')`. Check the phone field in `me`. If there's none, share the link with `shareText`.

## Checking your work

- **The analyzer:** from `mobile-app/app`, run `flutter analyze lib/merchant/<yours>`. Fix every error and warning (infos are fine).
- **The local test site:** `http://localhost:5960` runs this branch's server with LocalDB `sb_mobile`.
  - Test owner `mtest@test.local`: «متجري», «محادثاتي» and «فكّر معانا» are open, and it's on the free trial, so every feature but WhatsApp is on.
  - Test owner `mtest2@test.local`: no «متجري».
  - The password for both is in `D:\sellystore-work\mobile-harness\merchant-pass.txt` (outside the repo, local only).
  - Use the site to see the real JSON before you write a screen. Keep your cookie file in your scratchpad:

    ```bash
    CK="<your scratchpad>/ck.txt"
    curl -s -c "$CK" -b "$CK" -H 'X-Requested-With: fetch' -H 'Content-Type: application/json' -d '{"email":"mtest@test.local","password":"<local password>"}' 'http://localhost:5960/api/auth.ashx?action=login'
    curl -s -b "$CK" -H 'X-Requested-With: fetch' 'http://localhost:5960/api/shop.ashx?a=orders'
    ```

    For Arabic in a request body, write the JSON to a UTF-8 file and send it with `--data-binary @file`. `curl -d '...عربي...'` from bash breaks the letters.
  - **Test data:** create what you need through the same API (products, orders, customers). Other agents use the same stores, so never delete or change what you didn't create.
  - **Sign-up** is limited to 5 an hour, so don't make accounts.
  - **WhatsApp, Shopify, Meta and Telegram** aren't really linked locally. Check that your screen shows their «مش مربوط» state right.
- **Screenshots** on the emulator are taken by the main session after you report.

## Report back (short)

- **Files:** the files you wrote.
- **Routes:** every route you added.
- **What works:** each web action you covered.
- **What doesn't:** what you couldn't do or weren't sure of, and why.
- **Server or web problems:** what you found, without fixing it.
