# Pitfalls

What fails silently, the fix, and the evidence. `L` = likely to bite, `P` = possible, `U` = unusual.
Ids are append-only (see CLAUDE.md). Entries marked *(docs)* are taken from the Avalonia documentation and
not yet measured in this app; entries marked *(W4)* are not yet measured in a phone browser, which W4 does.

**L1 — Theme colours read with `StaticResource` freeze.** A palette swap only reaches `DynamicResource`
references. Colour tokens are always `DynamicResource`; neutral tokens may be `StaticResource`. *(docs)*

**L2 — A `Brush` inside a `ResourceDictionary` cannot point at another key with `DynamicResource`.** Declare each
palette's brushes in the same palette file, built from that file's colours. *(docs)*

**L3 — Single-key shortcuts and text boxes.** A window-level key handler for `j`, `k`, `space`… also fires while
typing in the filter box or a panel field unless it checks the focused element first. Handle `KeyDown` on the
window in the tunnel phase and skip when `FocusManager` reports a `TextBox`.

**P4 — `{Binding}` compiles by default in Avalonia 12.** A missing `x:DataType` is a build error, not a runtime
miss — set it on every view, `DataTemplate` and `ControlTheme`. *(docs)*

**P5 — `TableView` virtualizes rows, not columns.** Every column is always realized; keep tables narrow. *(docs)*

**P6 — `ItemsRepeater` is unsupported from Avalonia 12, and plain `ItemsControl` does not virtualize.** Use
`ListBox`, or `ItemsControl` with a `VirtualizingStackPanel` panel inside a `ScrollViewer`. *(docs)*

**L4 — A `ControlTheme` style may hold one `/template/` hop and no child or descendant selector.** Both throw
`InvalidOperationException` when the theme is first applied — at runtime, not at build. Measured with the gallery
test. Styles that reach into a templated child's own template (`Button.x:pointerover /template/ ContentPresenter`)
go into `Styles/*.axaml` as plain style classes.

**L5 — Controls placed directly in an `ItemsControl` are their own containers.** Selectors aimed at
`ContentPresenter` containers never match them. Target the controls through the logical tree instead, e.g.
`c|Group > c|Row:nth-child(n+2)` for rows written straight into a group. Measured with the gallery test, on a
grouped-row control that has since been removed.

**P7 — `Panel.Render` is sealed.** A panel subclass cannot draw decorations; draw them on the children
(borders) or in a separate control.

**P8 — Feed XML is often not well-formed XML.** HTML entities (`&nbsp;`, `&eacute;`) make `XDocument` throw; the
parser rewrites them as numeric references and retries (A10). Measured with `Html_entities_in_xml_are_recovered`.

**P9 — `media:content` has the local name `content`.** Matching by local name alone would make a video or image
enclosure the article body; the parser excludes the Media RSS namespace. Measured with
`Media_thumbnail_is_an_image_not_the_body`.

**P10 — `Environment.SpecialFolder.ApplicationData` is `~/.config` on macOS.** The server's data folder belongs in
`~/Library/Application Support` there; `AppFolders` builds that path itself (A4).

**U1 — A refresh test that calls `RefreshAllAsync` to wait can start a second pass.** If the timer's pass has
already finished, the call begins a new one. Tests wait on observable state (request count, `IsRefreshing`)
instead. Measured with `The_timer_follows_the_interval_setting`.

**L6 — `ColumnDefinition.Width` takes a `GridLength`; a `x:Double` resource builds but throws `InvalidCastException`
when the view loads.** Width tokens for grid columns are declared as `GridLength` (`GridLength.Column.*`). Measured
with `Shell_renders_with_an_article_open`.

**P11 — An `x:Name` that matches a property on the code-behind class does not compile** (the name generator
declares a field of that name). Name controls after what they are (`Rows`, `Search`, `Scroller`).

**L7 — `HttpClient` does not decompress by default.** Some feed servers send gzip or brotli even when the request
did not ask for it; the body then fails to parse and the feed reports "no longer returns a feed". The feed client
uses `FeedFinder.CreateHandler()` with `AutomaticDecompression = All`. Seen with swift.org's Atom feed.


**L8 — A rooted path such as `/a.png` parses as an absolute `file://` URI on Unix.** `Uri.TryCreate(value,
UriKind.Absolute, …)` succeeds on macOS and Linux, so a relative image never gets resolved against the article.
Web addresses are accepted by scheme only and everything else goes through `Uri.TryCreate(base, value, …)`
(`ArticleSanitizer.Resolve`). Measured with `Lazy_images_get_their_real_source`.

**L9 — The article's iframe takes the keyboard.** Once clicked, the iframe has focus and Avalonia sees no key
events, so `j`, `k`, `space`… stop working. The article page forwards its shortcut keys with `parent.postMessage`, and
`ArticleHost` raises them as `ShortcutEvent` for the window's handler; seen in the in-app browser, where `j` inside the
page moves to the next article (N1). The iframe is a DOM element above the canvas: anything that overlaps the article
column (popups, overlays) must hide it through `ArticleHost.IsObscured`.

**L10 — HtmlRenderer reads the alpha in `rgba()` as 0–255; browsers read 0–1.** `rgba(27, 27, 27, 1)` is near
invisible in the fallback. The article stylesheet gets opaque hex colours, translucent tokens composited over the
article background first. Measured with `Shell_renders_with_an_article_open`.

**L11 — A control that only strokes a geometry is hit only on its strokes.** Avalonia hit-tests what a control
draws, so a 12 px chevron drawn with 2 px lines is nearly impossible to click. Put such an icon inside a `Border`
with `Background="Transparent"` sized to the target you want (the folder disclosure covers the 32 px indent left
of the title).

**L12 — `ClipToBounds` on a `Border` clips its own `BoxShadow`.** The shadow is drawn outside the border's bounds,
so a card that both casts a shadow and clips its content to the rounded corners renders with no shadow. A card is two
borders: the outer one carries margin, background and `BoxShadows.Card`, the inner one (`Border.cardClip`) the
corner radius and `ClipToBounds` (D20). Measured with `A_clipping_border_clips_its_own_shadow`.

**L14 — A `UserControl` clips to its own bounds.** A card that sits flush with its view's edge draws its ring or
shadow outside those bounds, and it was cut off: the list and article cards had no left edge in the ring palettes. The
two card views set `ClipToBounds="False"`. Measured with `The_card_ring_shows_on_every_edge`.

**L15 — A plain `[Fact]` that creates an Avalonia object can take the UI thread from the headless tests.** When a
test on an xUnit worker thread builds a control (here `MenuItem`s) before the headless session has started, the session
then fails to start: `AvaloniaHeadlessPlatform.Initialize` throws `InvalidOperationException` ("The calling thread
cannot access this object because a different thread owns it") from `DefaultRenderLoop.Add`, and whichever
`[AvaloniaFact]` starts it fails in about 1 ms as a "Test Case Cleanup Failure". Which test the runner starts first
varies, so it showed mostly in the first full `dotnet test` after `dotnet clean`. Every test that creates an Avalonia
object is an `[AvaloniaFact]`. Measured with `SidebarMenuTests.Feed_rows_have_a_menu_and_other_rows_none`: as a plain
`[Fact]`, 2 of 4 first runs after `clean` failed; as an `[AvaloniaFact]`, 10 of 10 passed.

**P14 — A phone page's `Background` stops at the safe-area insets.** *(W4)* Under a `NavigationPage`, a `ContentPage`
is laid out inside the status-bar and home-indicator insets, and its background goes with it: the strips above and
below show the `NavigationPage`'s own background, white by default (Avalonia 12.1.4). `MobileShell` sets `Bg.Sidebar`, the root page's background, so the strips match it (A16). A pushed page with another
background will meet the same strip; not yet measured.

**P15 — The phone shell's `NavigationPage` gets no safe-area insets of its own.** *(W4)* As the view's root nobody
sets its `SafeAreaPadding`, so its top bar is drawn under the status bar, while the pages below it are inset on their
own and the root page looks right. `MobileShell` copies `TopLevel.InsetsManager.SafeAreaPadding` into its
`SafeAreaPadding` and follows `SafeAreaChanged`; the bar then sits below the status bar and the shell hands its pages
only the bottom inset. With it go a local `Padding` of zero on the shell and `AutomaticallyApplySafeAreaPadding="False"`
on the pushed pages, which leaves no gap under the bar (Avalonia 12.1.4). A `ContentPage` pads only its content, never
its `BottomCommandBar`, so the phone pages turn the automatic padding off, put the top inset on their content and the
bottom inset under their bar (`PhoneConverters.TopInset`, `BottomInset`).

**P18 — The system back never reaches a `NavigationPage` that is the view's root.** *(W4)* Avalonia forwards
`TopLevel.BackRequested` to a page only through `PageNavigationHost`; without one, the back goes unhandled and leaves
the app from any page. `MobileShell` subscribes to its top level's `BackRequested` and raises
`Page.PageNavigationSystemBackButtonPressedEvent` on itself, which pops the top page and leaves the root's back
unhandled, so the back still leaves the app there (Avalonia 12.1.4). `ReadingFlowTests` raises `BackRequested` on the
window: the list pops to the Feeds root, and a back there stays unhandled. Read from the 12.1.4 source, not tried: `PageNavigationHost`
also hands its page the safe-area insets (P15).

**P20 — A list on a page that slides in realises no rows.** `PageSlide` starts the incoming page exactly one width
to the right, and the page's first layout happens there. The effective viewport follows the render transform, so it
only touches the page's edge; `Rect.Intersect` treats an edge as empty, and the `VirtualizingStackPanel` realises
nothing. The slide itself runs no layout, so the rows appear only with the next layout pass, sometimes well after the
page has settled: the article list slides in with its title and first day heading only (Avalonia 12.1.4). The headless clock lands a fraction off (401.99 of 402) and hides it;
`ReadingFlowTests` parks the page at exactly one width and counts 0 rows, 8 when the page is laid out in place first.
`MobileShell` replaces the theme's `PageSlide` with `LaidOutPageSlide`, which runs a layout pass before the slide
starts.

**P21 — A page's `TopCommandBar` does not inherit the page's data context.** `NavigationPage` hosts the bar's content
in its own template, outside the page, so `{Binding SaveCommand}` on a bar button resolves against nothing and the
button stays inert. Headless: the Save button of Edit Feed had a null `DataContext` and a null `Command`
(Avalonia 12.1.4). `PhonePage.BarButton` binds the button's `DataContext` to the page's.

**P22 — Values the `NavigationPage` template sets beat a plain style.** The template sets the header's
`Grid.Column` and margin, the back button's foreground and the modal layer's background, and a template value
outranks a style setter, so a style selecting `/template/ ContentPresenter#PART_Header` changed nothing. A selector
with a pseudo-class (`:not(:disabled)`) is a style trigger, which outranks the template; `MobileShell.axaml` uses that
for the header, the back button and the modal layer. Measured headless (Avalonia 12.1.4): the header stayed in
column 1 with the plain style and spanned the bar with the trigger. A negative margin on that header shrank its
text to the presenter's own desired width (88 of 100 for "Appearance", trimmed): `ContentPresenter` sizes a
non-stretched child from its own `DesiredSize`, margin included.

**P23 — `ToggleSwitch` moves its knob by `PART_SwitchKnob`'s width.** *(W4)* A custom template must name a `Panel`
`PART_MovingKnobs` inside `PART_SwitchKnob`; on a device the control sets the knob's `Canvas.Left` itself, using
the width of `PART_SwitchKnob` as the travel, whatever a style says. With a 22 wide canvas the knob overshoots the
44 pt track by 4 pt, while the headless render looks right. The phone switch makes the canvas 18 wide, the travel.

**P24 — `NavigationPage` ignores a push or pop while a transition runs.** Avalonia documents it for
`PushModalAsync`; pops behave the same. Removing a feed popped Edit Feed from the sheet's confirm handler, and the
sheet's own pop, a moment later, was dropped: the sheet stayed over Manage Feeds.
`MobileShell.ConfirmAsync` awaits the sheet's pop before it runs the follow-up. `SettingsFlowTests` holds the
transitions open to show it. The same dropped an article picked while its list still slid in: the row was selected
and read, the article never came. `MobileShell` awaits the list's push
before it pushes the article; `ReadingFlowTests` holds the slide open to show it.

**P25 — Rebuilding the article list moves its scroll position.** `ArticleListViewModel.Reload` replaces every row;
with the title and list in one `ScrollViewer` (D25) the offset stays as a number while the rows under it change, so
new articles above push the reader's place down, and a rebuild while an article covers the list lands elsewhere.
`ArticleListPage` anchors the top row around `Rebuilding`/`Rebuilt` and on return, and turns off
`AutoScrollToSelectedItem`, which put the last-read row at the top. The page is detached while an article covers it:
`NavigatedFrom` fires after detaching and `NavigatedTo` before layout, so the anchor is taken in
`OnDetachedFromVisualTree`, when the rows still hold their layout relative to each other. Measured headless with 200
rows and 30 new ones (`ReadingFlowTests`): the top row moved from id 35 to 4 while shown and to 27 behind an article.

**P26 — A decoded bitmap is not always BGRA.** Some platforms decode as RGBA, and a filter that handles one order
and returns anything else unchanged does nothing there. `Favicon.Grayscale` converts both orders; `FaviconTests`
checks both.

**P27 — On a phone, Fluent controls can take the platform's accent, not the palette's.** *(W4)* The palette sets
`SystemAccentColor`, and the headless renders show it, but on a device the Aa sheet's `Slider` was system blue. Every
Fluent control a phone page uses is styled from the palette's brushes instead: the slider's
`PART_DecreaseButton`, `PART_IncreaseButton` and `Thumb` as style triggers (P22), the switch and the menu by their
own templates and styles.

**P28 — A page that hides its navigation bar still gets no top inset.** The shell takes the top inset for its bar
(P15) and keeps it when a page sets `NavigationPage.HasNavigationBar` to false at run time, so the article lies under
the status bar with its bars hidden. *(W4)* `ArticlePage` pads itself by `MobileShell.SafeAreaPadding.Top`
while its bars are hidden. Hiding the bars also resizes the article, which moves the offset near the end of a short
one; read as a scroll up, that brought the bars straight back, so the page ignores scrolling for 300 ms after a change.

**P29 — The article's web view takes its page's place when it attaches, and does not follow a slide.** *(W4)* An
article pushed with the page slide leaves the web view where the page was when it attached, partway through or at the
start of the slide, off screen; a layout pass after the slide does not move it. `MobileShell` pushes an article
without a transition when `ArticleHost` shows the iframe. Like an overlay panel on the desktop columns (L9), a sheet
over the article must keep clear of the iframe: the text sheet ends the article above itself by a bottom margin on
`ArticleHost` (D31); on a phone that margin is not yet seen to move the iframe (N21).

**L16 — A horizontal `StackPanel` measures its children with unlimited width, so `TextTrimming` never trims.** The
sidebar's status text ("Today at 12:37 PM · 64 feeds") sat in one beside the status dot and ran on under Aa once Aa
joined the gear (D31), with no ellipsis. Text that must stop short of its neighbours goes in a `Grid` with a `*`
column. Measured with `Aa_opens_the_text_size_popover_and_the_list_grows_as_its_slider_moves`.

**L17 — An SDK without its own `wasm-tools` workload builds a browser app that never starts.** Avalonia sets
`WasmBuildNative`, which relinks `dotnet.native.wasm` with Skia and HarfBuzz. A workload installed for one SDK band
does not serve another. SDK 11.0.100 with no wasm workload skipped the relink with only a warning ("native references
won't be linked in"), shipped the stock 3 MB `dotnet.native.wasm`, and the page stayed on the splash: the console
showed a `TypeInitialization` error for `SkiaSharp.SKImageInfo`. With the workload the relinked file is about 7 MB.
`global.json` pins the SDK; after changing it run `sudo dotnet workload install wasm-tools`, confirm the build has no
`NativeFileReference` warning, and check the `dotnet.native.*.wasm` size in `artifacts/web`.

**L18 — The article's iframe takes the browser's default border.** `NativeWebView` in a browser is an `<iframe>` in
`div.avalonia-native-host`, and nothing in the adapter clears the user-agent style: the iframe drew `2px inset` in the
page's ink colour, a dark frame on the article's top and left edges. It looks like a focus ring but is there without
focus (measured: `document.activeElement` was not the iframe). `app.css` sets `border: 0` on
`.avalonia-native-host iframe`; measured in the in-app browser, the computed `borderWidth` went from `2px` to `0px`
and the frame went with it.

**L19 — The wasm pack loses the head's pdb when the path's case differs from the disk's.** macOS paths are
case-insensitive, so a shell can sit in `code/appmotes/rssmote` while the folder is `Code/AppMotes/RSSmote`. From
there SDK 11's wasm pack failed every build and publish of `RSSmote.Browser`, even from an empty `obj`: "Source file
`…/_framework/RSSmote.Browser.<hash>.pdb` does not exist for framework asset materialization". From the true-case path
it built. `RSSmote.Browser.csproj` sets `DebugType` to `none`; measured from the lowercase path, a Debug build and two
publishes in a row then passed, and `dotnet.native.wasm` stayed relinked at 7.8 MB (L17).

**L20 — The article's module is left out of the publish unless `ShouldIncludeAvaloniaStaticAssets` is set.**
Avalonia.Controls.WebView adds `_framework/av-webview.mjs`, which `NativeWebView` imports in the browser, only when
that property is `True`. Avalonia.Browser 12.1 set it; 12.2 does not. Without it the build passes, and the article
pane shows `TypeError: Importing a module script failed.` `RSSmote.Browser.csproj` sets it; measured after a publish,
`_framework/av-webview.mjs` is served as `text/javascript` and the article renders in its iframe.

**P30 — An automated browser's typing never reaches a `TextBox`.** Avalonia in a browser reads text from the
`beforeinput` and `input` events of its hidden `<input class="avalonia-input-element">`. A test driver that sends key
events (CDP `Input.dispatchKeyEvent`, or inserting text into that input) changes the input's value and fires
`keydown`/`keyup` only: shortcuts work, the text box stays empty. Measured in the in-app browser: an event log on the
input showed `keydown:a`, `keyup:a` and nothing else. In a test, dispatch `new InputEvent('beforeinput', {data,
inputType: 'insertText', bubbles: true, cancelable: true})` on the focused input, or sign in with `fetch('api/login')`
and reload. A person typing fires both events.

**P31 — A browser does not tell Avalonia the keyboard is Apple's.** `PlatformSettings.HotkeyConfiguration.CommandModifiers`
answers Ctrl in a browser on a Mac (measured: the empty state showed "Ctrl+N" with `navigator.platform` `MacIntel`),
while ⌘ arrives as `KeyModifiers.Meta`. The browser head reads the platform in `interop.js` (`isApple`) and sets
`App.AppleKeyboard`; every command shortcut and hint takes `App.CommandModifier` (A5).

**P32 — A script run in the browser's web view must answer a string.** The iframe adapter's `InvokeScript` binds the
result as `Task<string>` (decompiled `WebViewInterop.Eval`). With a script that answered a boolean
(`rssmote.scrollPage(false)`) the scroll happened on space, then the app took no more clicks until the page was
reloaded, as seen by the user. The cause is inferred, not measured: the boolean meets a string marshaller inside the
runtime's promise handling, where nothing catches it. *(to confirm with the fix in a browser)* `ArticleTemplate.ScrollPageScript`
wraps the call in `String(…)`.

**P33 — A style animation of `RenderTransform` throws as soon as the style is attached.** Avalonia 12 has no animator
for the property as a whole, and it reads the key frames when the style first meets a control, not when the selector
matches: `InvalidOperationException: No animator registered for the property RenderTransform`. That happened before
the refresh button was ever refreshing, and a base value of `rotate(0deg)` did not help. Animate
`RotateTransform.Angle` over a `RotateTransform` base. The animator then swaps the transform for a `TransformGroup`
that holds the rotation, so a test reads the angle from the group. Measured with
`Refresh_sits_in_the_middle_and_its_arrow_turns_only_while_a_refresh_runs`.
