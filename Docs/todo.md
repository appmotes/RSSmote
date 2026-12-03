# To do

`N` = need to have, `W` = nice to have. Ids are append-only (see CLAUDE.md).

**N1 — Check `ArticleHost` by hand in each browser.** The fallback is covered by tests (A9); the iframe is not
(A23). In Safari on macOS and iOS, Chrome and Firefox: page background before first paint, links to a new tab,
shortcuts forwarded from the page (L9), space scrolling, YouTube embeds, and an article with an http image on an
https server, which the browser blocks or upgrades (A19 covers favicons and thumbnails, not the article's own images).
Seen so far in the in-app browser (Chromium): the page renders in an `<iframe srcdoc>`, `j` inside the page moves to
the next article. In Safari on macOS: `j`, `k` and space inside the page, links to a new tab, the iframe hidden under
Settings (L9), and in a narrow window the bars hiding on scroll (D26) and the article arriving without a slide (P29).

**N25 — Sync with Reeder by hand (A25).** The Reader API is covered by `ReaderTests`, not by a real client. In Reeder
Classic on iOS and macOS, with a FreshRSS account whose host is the server's address (Reeder adds `/api/greader.php`):
sign in, folders with their feeds, unread counts, read and starred both ways (Reeder → browser app at once, browser app
→ Reeder on the next sync), mark all read, a feed removed in the browser app leaving Reeder, and a new key signing
Reeder out. Watch the server for 429s during the first sync of a large library: the Reader bucket is 600, 60 a second,
as `/api`. Done when each is seen. Seen so far, against `http://localhost:5000`: Reeder signs in and loads the
articles.

**N12 — Check Automatic theme switching in each browser.** Switch the OS between light and dark while RSSmote runs,
with Automatic and with non-default palettes in both slots: the page repaints, and the menu button shows the checked
items.

**W3 — Tablet layout.** Below 900 wide `MainView` shows the phone stack (A22), so a tablet in portrait gets the
phone's layout at a larger size, and from 900 the three desktop columns. A tablet needs its own answer between the
two (list and article side by side). Done when it is drawn and recorded as a D entry.

**W4 — Check the phone stack on a phone.** Served with `build/run-local.sh --lan` and opened in Safari on an iPhone:
safe-area insets and the strips under them (P14, P15, P28) and the home-screen icon, the back gesture and the
browser's own back (P18), the switch knob's travel (P23), the slider in the palette's accent (P27), the article
arriving without a slide and ending above the text sheet (P29), the list keeping its top row across a refresh (P25),
the article page's bars hiding on scroll (D26), and the event stream coming back after the phone sleeps (A20). Each
pitfall marked *(W4)* loses the mark once seen. Done when each is seen.

**W7 — Conditional GET on refresh.** `Refresher` downloads every feed in full on each pass. Store `ETag` and
`Last-Modified` per feed (schema version 2, two nullable columns on `feeds`, A8), send `If-None-Match` and
`If-Modified-Since`, and skip parsing on 304. Done when a test server sees both headers on the second refresh and a
304 leaves the feed's items and `last_error` untouched.

**N21 — Check text sizes by hand (D31).** In each browser: rows at 85 % and 175 % are sharp, not blurred by
`Scaled`; on the desktop columns the Aa popover opens above the gear over the list, and ⌘/Ctrl + changes its pane
while the slider has the keyboard; on the phone stack the article's iframe ends at the top of the text sheet instead
of covering it (P29). Done when each is seen.

**N22 — Sign in by hand in each browser.** The sign-in field could not be typed into by the test driver (P30); signing
in was checked through `fetch('api/login')`, and a wrong key through events dispatched by hand. In Safari (macOS,
iOS), Chrome and Firefox: type the key, Enter signs in, a wrong key says so, and the password manager does not offer
to save a site password it cannot use. Done when each is seen.

**N23 — Build and run the Docker image.** The Dockerfile is written but not built: the Docker daemon was not running.
Done when `docker build -t rssmote .` succeeds, `docker run -p 8080:8080 -e RSSMOTE_KEY=… -v rssmote:/data rssmote`
serves the app, and the library survives a container restart.

**N24 — Import and Export in Safari and Firefox.** `StorageFilePicker` uses Avalonia's browser storage provider, which
builds on the File System Access API that only Chromium has. Check that Import opens a file and Export saves one in
Safari and Firefox; if not, Export can link to `GET /api/opml` (A17) and Import take a plain file input. Done when
both work in all three.

**N26 — A new deploy must reach Safari on a reload (A24).** After `build/run-local.sh` published a new app, a Safari
tab on `localhost:5000` kept showing the previous build across reloads, while a private window showed the new one.
The server answered right: `dotnet.js` (and its brotli copy) with `no-cache`, naming the new hashed `RSSmote.App` wasm.
Find which cache held the old build — Safari's HTTP cache, its back-forward cache, or the .NET runtime's Cache Storage
— and whether a reload that the app's canvas swallows (⌘R, ⌘⌥R) ever reaches Safari. Done when a normal reload in
Safari loads a new deploy.

**W8 — Install as an app.** A web manifest and a service worker would let the phone keep RSSmote on its home screen
as a standalone app, with its own icon sizes. Today `index.html` names `icon.png` as the touch icon only.

**W9 — Move the tests to xUnit 4.** Avalonia.Headless.XUnit 12.2.1 is built against xUnit 3.2. Under xunit.v3 4.0.3
every `[AvaloniaFact]` fails in discovery with a `MissingMethodException` on `TestIntrospectionHelper.GetTestCaseDetails`,
so the tests stay on 3.2.2. xUnit 4 also needs `dotnet test` on Microsoft.Testing.Platform (`"test": { "runner":
"Microsoft.Testing.Platform" }` in `global.json`). Done when a headless release targets xUnit 4 and all six test
projects pass on it.
