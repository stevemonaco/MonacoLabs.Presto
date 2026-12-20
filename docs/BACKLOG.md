# Backlog

The single list of work not done in MonacoLabs.Presto: known bugs, gaps, checks, candidates and undecided questions.
Small items are taken straight from here and fixed with their spec updated; larger ones become a change proposal in `docs/changes/` first (see [docs/changes/README.md](changes/README.md)).
When an item is closed, its line is deleted.

## Manual and platform checks


- [BRIDGE-PARALLAX] Scroll through the Parallax page's The dive with a touchpad, down and back up, with `--motion full` and `--motion reduced`: the picture and its caption do not shake while pinned, and the layers keep step with the scroll (a wheel was checked).
- [BRIDGE-ANIMATEDTEXT] Note both readouts of the gallery's Animated text page (`--page animated-text`) on a slow machine, in Release; its motion was watched on the Win32 Desktop head.
- [BRIDGE-TRANSFORMABLE] Smoke-run `Transformable` with real touch on Browser (Android is checked; iOS only compiles).
- [BRIDGE-TRANSFORMABLE] Verify on macOS hardware that the trackpad rotation sign (`-Delta.X`) is right.
- [BRIDGE-REVEAL] Fling the Activity feed with a touchpad on Desktop to confirm the reveal and scroll-anchor fixes (a wheel and a scrollbar-thumb drag were checked).
- [BRIDGE-GLYPHS] Avalonia 12.2.2's Skia backend draws a variable font's default-instance shapes at the instance's advances, so animating `FontVariations` on a plain `TextBlock` changes its spacing but not its weight, and its outline (read at the instance) no longer matches its ink. Reported upstream as [#23174](https://github.com/AvaloniaUI/Avalonia/issues/23174); once fixed, check a plain `TextBlock` weight wave and an outline-covers-ink test at a `wght` instance.
- [SAMPLE] With a pen in Tempo on Desktop: a pen swipe of a task row needs the touch slop (BRIDGE-GESTURES), and holding a row lifts it (BRIDGE-REORDER). Touch was checked on Android.
- [BRIDGE-PARTICLES] Measure the default `ParticleScene.MaxLive` of 1 000, and the Particle type and Liquid type frame rates, on Android and iOS (desktop's 4 000 and Browser's 1 000 are measured).
- [PLATFORM] Run the gallery's and Tempo's iOS heads on a simulator (needs a macOS build host; both only compile for `iossimulator-x64`), and on an iPhone with ProMotion confirm animations run at 120 Hz (`CADisableMinimumFrameDurationOnPhone` is in both `Info.plist` files; nothing in `AvaloniaFrameSource` changed for it).
- [PLATFORM] Recheck on `net11.0-browser` (Avalonia 12.2, SkiaSharp 4) the gallery pages the guide's Browser row lists from `net10.0-browser` that were not stepped through on a trimmed WASM AOT Release publish in Chrome, at 60 frames a second (Lottie, Compositor, Animatable, Carousel, Typography, Liquid type, Morph lab, Morph clock, Value-driven, Parallax, Effects, Card gallery, Particles, Particle type, Image effects and Ripple were).
- [LOTTIE-PLAYBACK] On Browser, Android and iOS, check that the MIME types and Apple type identifiers of the Lottie page's "Open file…" let a `.lottie` file be picked (the Desktop dialog was checked).
- [PLATFORM] In Tempo's Browser head (the intro, a session, a tag filter, data kept across a reload, the compact layout and its glyphs were checked in Chrome): Clear all data, which needs a held press; hiding the tab pausing the engine while the countdown keeps time (BRIDGE-INIT); and whether hiding raises the lifetime's deactivation, or only `main.js`'s `visibilitychange` flush saves. Browser automation could not hide the tab: neither a new tab nor minimizing fired `visibilitychange`.
- [PLATFORM] Check Tempo's Android head on a device with gesture navigation: the bottom bar stays above the gesture bar (checked with three-button navigation, where the rest of the Android list passed; landscape is below under Windows check findings).
- [PLATFORM] Have an agent step through every showcase page on the Android head (`adb` taps, screenshots and `logcat`) and on the Browser head, noting each that crashes, draws wrongly, does not fit or ignores touch, then update the guide Platforms table with what is true.
- [PLATFORM] Confirm the CI `aot` job goes red on a branch without `CallbacksTarget`'s member table (it is green on `main`), then restore the guide Desktop row's "in CI on every push" wording.
- [PROJECT] Reserve the `MonacoLabs` package-id prefix on nuget.org (it takes days), if not already requested.
- [PROJECT] The bridge depends on Avalonia >= 12.2.2, the version it builds against (`Scroll.Smooth` needs its `PlatformDeltaInfo`), so an app on an older version fails restore with NU1605 until it updates Avalonia; decide whether to build against the lowest version the bridge supports, or state the minimum in the package README.
- [PROJECT] Open each package in NuGet Package Explorer and confirm its README renders with working links.
- [PROJECT] Give the packages a real icon before the first non-preview release.
- [BRIDGE-RECIPES] `Recipes.ThemeReveal` has no gallery demo, so a reveal interrupted by a second reveal or by navigating away (full and reduced motion) rests on `PageBloomTests` alone; add a demo and check it by hand on Desktop.
- [BRIDGE-REDUCED] The core `MotionPreference` enum has no `presto:` XAML prefix (the bridge's `XmlnsDefinition` maps only bridge-assembly namespaces, AVLN2000), so Tempo writes `xmlns:core="using:MonacoLabs.Presto"`; done when core types used from XAML resolve under the `presto:` prefix or the gap is documented in the guide.
- [BRIDGE-PULL] A `PullToRefresh` detached mid-refresh stays registered for the reduced-motion signal until its refresh task ends; unregister on detach.
- [BRIDGE-INIT] Check the hidden signal in the Browser head and on iOS: hide the tab or background the app, and confirm `Presto.Engine.Hidden` pauses the engine and showing it again resumes at the same progress (desktop minimize and Android backgrounding are checked); done when each is checked or its gap is recorded in the guide Platforms table.
- [BRIDGE-SCROLL] In a steady smooth-wheel scroll on the 180 Hz monitor (`--frame-pacing on`), about one frame in 500 moves two to five times as far: its callback runs 4 to 27 ms late, so the pacer steps that many intervals (BRIDGE-INIT pacing). It is as frequent with and without the notch rebase (BRIDGE-SCROLL-013), and about one in five follows a notch, close to the share of all frames that do, so handling the wheel is not what delays it; the delay's cause is not found. Done when it is found, and fixed or recorded in the BRIDGE-SCROLL edge cases.

## Windows check findings

Found while running the checks above by hand on the Win32 Desktop heads and an Android phone.

- [BRIDGE-ACCORDION] [BRIDGE-CONTENTSIZE] Bug, crash: opening Tempo's Done section in a short window throws `InvalidOperationException` "Infinite layout loop detected" from the layout pass and ends the app. Run `Tempo.Desktop -- --skip-intro --size 832x330` and open Done (it is fine at 1100x760); a phone in landscape does the same. The section eases its height through `Accordion` (`Animate.ContentSize`) where the window is too short to give it the height it asks for, the likely cause. Done when it opens and closes there, with a test.
- [BRIDGE-IMAGE] Bug: at 125% display scaling a filtered image whose source is not a bitmap (a `DrawingImage`) draws zoomed in and snaps to its true size in one frame as its effect reaches identity; hover the Storefront's sold-out cards. It is right at 100%. `PrestoImageBase.DrawImage` rasterizes such a source at the render scaling and gives `ImageEffectDrawOperation` the source rect in DIPs, which is likely read as pixels. Done when the picture fills the same rect with and without a filter at any scaling, with a test at 1.25.
- [BRIDGE-REVEAL] Bug: with `RevealOnce` false and the Activity feed scrolled down, each live insert above replays the reveal of every visible row, against BRIDGE-REVEAL-031. Done when an insert above plays no reveal on rows already shown.
- [BRIDGE-REVEAL] On a fast wheel scroll down the Activity feed, the scrollbar thumb jumps up about 10 px and returns a few frames later, with no item added; likely the panel re-estimating its extent over rows of two heights. Done when the cause is known, and fixed or reported to Avalonia.
- [BRIDGE-REORDER] Bug: when a row moves into the last slot, by a drag or Alt+Down, the row that was last jumps to its new slot instead of easing, against BRIDGE-REORDER-025 (the gallery's Reorder page). Done when it eases as the others do.
- [DEVTOOLS-OVERLAY] Dragging past the end of the inspector's track makes the animation jitter, seemingly between its first and last frames. Done when a scrub past either end holds that end.
- [BRIDGE-SHEET] Sheets are too bouncy throughout. Done when their settle motion is reworked and its spec says what it is.
- [BRIDGE-ANIMATEDTEXT] A resize ends a looping effect such as the Animated text page's wave, which should go on over the new layout; ending a one-shot such as a reveal is fine. Done when a loop survives a resize.
- [SAMPLE] With a phone in landscape, Tempo's Focus card is too short to show the countdown. Done when the countdown shows at about 832x330.
- [BRIDGE-DRAGGABLE] A `TouchHold` gives no sign that the hold has lifted the card, so on a phone the Board's cards seem not to respond until they move. Done when a lift shows as the hold completes, by default or through a documented recipe the Board uses.
- [BRIDGE-PAGER] On a phone the Carousel's swipe feels janky, and a page turns only after a drag past about half the width. Done when a short, quick swipe turns the page and the drag follows the finger smoothly.
- [SAMPLE] On a phone the Carousel page's content is too big, and its icon overlaps the text. Done when it fits a 360 DIP wide screen.
- [DEVTOOLS-OVERLAY] On a phone the overlay's frame stats are off screen. Done when the transport bar fits a compact window.
- [SAMPLE] On the Inbox page, an avatar let go over no folder travels back slowly, and looks broken when the row moves meanwhile. Done when it vanishes or snaps back much faster.
- [SAMPLE] On the XAML page, scrolled down to the star, switching to another window and back scrolls the page up to the Replay button; likely the focus returning to it brings it into view. Done when reactivating the window keeps the scroll position.
- [SAMPLE] On the Animatable page, `Revert()` ends the follower's animatable for good, so Set, Fling and the pointer do nothing until the page is reopened, which reads as broken. Done when the demo works again after a revert and says what Revert did.
- [SAMPLE] The Interruption lab does not show what differs between its three lanes, or between retarget and restart. Done when a first-time reader can tell.
- [SAMPLE] Warp studio offers Follow pointer for kinds that do not follow it, such as Bend. Done when it is enabled only where it works.
- [SAMPLE] The walls of the Parallax page's DAWN window could look deeper. Done when the cut-out reads as thick at a glance.
- [SAMPLE] The Popups page's menus close so fast (the rows in about 156 ms) that their stagger barely shows. Done when it reads.

## Candidate features

- [CORE-COLORS] HSL, HWB and CIE Lab/LCH interpolation spaces beside OKLCH, for CSS completeness, once something asks.
- [CORE-COMPOSITION] A relative/delta `To` for additive tweens ("add this much") that does not move the additive group's base, so a layered effect need not know the animation beneath it; done when a spelling is chosen and built.
- [CORE-TIMELINE] A `Timeline.Set` overload that takes a stagger for its position, as upstream allows; add if a sample needs it.
- [CORE-BUILDER] `AnimationBuilder.Freeze()`, if users report a shared builder being mutated under them.
- [CORE-PARTICLES] A spin-rate over-life curve; spin is a constant per-particle rate today.
- [CORE-SCOPE] Completed animations on targets gone for good are held by the scope until `Revert` (the stated limit); a bridge-side weak hold for completed animations on visuals would lift it.
- [CORE-INERTIA] Inertia-driven `ScrollViewer` flinging in place of `ScrollGestureRecognizer`'s own inertia (`IsScrollInertiaEnabled`) is unbuilt and would be a control-level change; done when built because a sample needs it, or recorded as a CORE-INERTIA non-goal.
- [BRIDGE-DRAGGABLE] Let a Draggable join the gesture arena (BRIDGE-GESTURES) and claim after its threshold instead of capturing on press, so a touch on a Draggable inside a ScrollViewer can still scroll; done when a vertical touch drag on a horizontal-only Draggable in a ScrollViewer scrolls it.
- [BRIDGE-MARQUEE] A `Marquee` goes on ticking while it is scrolled out of view, unlike a `Parallax` scene (BRIDGE-PARALLAX-026), so the Parallax page's train sets `IsPaused` itself from `EffectiveViewportChanged`. Done when a marquee out of view stops its timer, lets the engine idle and carries on from its phase when back, without writing `IsPaused`, and the train's workaround is gone.
- [BRIDGE-MARQUEE] A `Marquee` shall scroll under reduced motion too: standing still clips what overflows, which then cannot be read. This reverses the "Reduced motion is static, not slower" decision and BRIDGE-MARQUEE-027. An app that wants a still form swaps it in itself, say a `ScrollViewer` shown by `IsVisible`, which needs the reduced-motion signal to be bindable from XAML (only the `Engine.ReducedMotionChanged` event exists). Done when a marquee ignores the signal, the signal can be bound, GUIDE.md shows the swap, and the Parallax page's train, which listens to the event, still stands under reduced motion.
- [BRIDGE-CONNECTED] `Connected.AnchorAround` also picks parts that are hidden, such as a `TransitioningContentControl`'s spare presenter. A from-only animation that starts on one during the batch then ends at a partial opacity; Tempo's `PageSwap` states its end values to avoid it. Done when a part that is not visible is left out.
- [BRIDGE-CONNECTED] `Connected.DefaultMotion` and `DefaultAnchorMotion` have no reduced form, so under reduced motion a flight and its entrances play in full (seen on the gallery's Connected XAML page). Done when both have one, long enough that `AnchorAround` still fades its parts (BRIDGE-CONNECTED-033).
- [BRIDGE-MOTION] `Recipes.Recolor` in a state keeps the element on the UI thread, as its single color step counts as a keyframed brush. Done when a one-step recolor from a solid brush plays on the compositor.
- [BRIDGE-THREAD] The mixing warning fires when a `Draggable` on a control with `AnimateLayout` reverts, as its final write passes through `X` and `Y` (312 times in the gallery's tests, all from the Board page). Done when a revert that leaves no transform logs nothing.
- [BRIDGE-THREAD] A composition key frame evaluated in the very tick it started reads 0, as Avalonia divides 0 by 0 for a key at 0, so a `Scale` hides the control, and drops it from hit testing, for that frame. Seen only under the tests' frozen clock; a coarse clock (Browser) could hit it. Done when checked there, or reported upstream.
- [CORE-SCOPE] A bridge revertible (`CompositorAnimation`, `TextSplitter` via `Refresh`) restarted after its own `Revert` and a prune escapes its scope's `Revert`, since bridge revertibles do not re-register when revived (core timers do); only `LayoutTransition.Rearm` is handled.
- [BRIDGE-*] `ThenOrCancel` for the bridge handles (`ThreadedAnimation`, `LayoutTransition`, `ContentSizeTransition`, `CompositorAnimation`, `ParticleEffect`).
- [BRIDGE-PRESENCE] Bug: on the UI thread, a held exit played back over a completed arrival loses the arrival's end values. An element whose arrival ended at `X` = 40, hidden by an exit that animates `X` and shown again midway, rests at 0 instead of 40, because reverting a transform shorthand clears it. The compositor rests at 40 (BRIDGE-PRESENCE-068). Done when both threads rest where the arrival ended, one test covers both, and the edge case in the spec that records the difference is gone.
- [BRIDGE-SCROLL] A `Scroll.Progress` convenience for a scroll progress bar.
- [BRIDGE-RECIPES] A one-line `Recipes.ArcFlight` to replace the sample's `Showcase/PhotoFlight.cs`.
- [BRIDGE-RECIPES-MEDIA] `Recipes.Burst` flies about 58 DIP from the anchor's center whatever the anchor's size, so on one wider than about 120 DIP its sparks never leave it; the gallery's grand stickers (`Showcase/Sticker.cs`) tween 14 ellipses instead. Done when `Burst` takes a distance, or starts at the anchor's edge, and the sticker uses it.
- [BRIDGE-RECIPES] A text-shaped mask reveal and `MorphTo` clip-geometry reveals.
- [BRIDGE-RECIPES] `MorphGlyphs` clips its pieces to the block, which is laid out for the new text, so in a block that sizes to its text a wide character morphing into a narrow one is cut off at the right (an `H` into an `I`; the Kinetic poster's numerals escape it because their panel is as wide as the `&`). Turn the block's `ClipToBounds` off while it morphs, as a split block does.
- [BRIDGE-RECIPES] `Shatter` has no duration: it always takes `Tokens.Medium` and its shards have faded after about half of that, so the Kinetic poster's Break shows them longer on the way back than on the way out. Done when `Shatter` takes a `duration`, as `WriteIn` does.
- [BRIDGE-PARTICLES] `Disintegrate` and `Assemble` take no duration, and how long `Assemble` takes to settle is known only by playing it, so the Kinetic poster's `AddEffect` calls reserve measured lengths. Done when both take a `duration`, or the length is documented.
- [CORE-TIMELINE] `Sync` drives a timer only forwards; the Kinetic poster plays its held `Shatter` back by tweening `"CurrentTime"` by name. Done when `Sync` can play it backwards.
- [CORE-TIMELINE] A from value is not drawn before its tween starts, so Kinetic poem and Kinetic poster seek to the end and back to hide later lines before the first frame. Done when a timeline can draw every child's start at once.
- [BRIDGE-DISTORT] The first frame of the first effect in a process is slow: 17 to 21 ms on the UI thread, followed by a gap of about 70 ms, against 2.5 ms later (the Kinetic poster's Melt, Release with the JIT). Done when it is measured under NativeAOT and either fits a frame or the spec says how to warm it up.
- [BRIDGE-HELPERS] Lift `AfterFirstArrange` (`Showcase/ShowcasePage.cs`, used by ChatLog, GalleryFlip and Liquid) into a `PrestoAvalonia` utility.
- [BRIDGE-IMAGE] A pre-baked crossfade mode (a filtered copy faded with `Opacity`, compositor-capable), if UI-thread filtering proves too costly on Browser or Android.
- [BRIDGE-IMAGE] A per-control native filter cache keyed by matrix, if per-frame `SKColorFilter`/`SKPaint` allocation shows up in measurement.
- [BRIDGE-IMAGE] Document colorizing what lies beneath with an overlay `Image` and `RenderOptions.BitmapBlendingMode` (Color, Luminosity, Multiply; bitmaps and one layer only) as a technique in the guide's image-effects section, deliberately not an API; done when documented.
- [SAMPLE] A skeleton-to-content `IsLoading` presenter (Storefront, Activity feed); judged low value.
- [SAMPLE] Chart helpers for the Dashboard and ChartMorph pages; judged niche.
- [RIVE] Rive playback; not planned while Rive has no official .NET runtime outside Unity.

## Sample gallery

- [SAMPLE] The Gestures page's bottom sheet "Up next" list is always empty: `GesturesPage.axaml.cs` takes `Datasets.Albums.Skip(12).Take(5)`, but `Datasets.Albums` has 12 albums; done when the queue shows five albums (reused or added).
- [SAMPLE] `GalleryFlipPage`'s mode toggle could bind `Animate.LayoutMode` once its cards are templated rather than built in code.
- [SAMPLE] ChartMorph's tooltip at an anchor is hand-built (`ShowTip`); move it to `Popover`.
- [SAMPLE] The compact Page bar's About toggle stays open when another page opens; done when About closes on a page change.
- [SAMPLE] Add a README showcase section with captures of the showcase pages.
- [SAMPLE] Give the Gallery and Tempo Android and iOS heads (and Tempo's web head, which has no favicon) their own launcher icons in place of Avalonia's; done when no head ships an Avalonia icon.
- [SAMPLE] At 127 px a Card gallery grid card's `#06 · C. Lindqvist 711` line runs into its right border; done when it fits or trims.
- [SAMPLE] The Gestures page trail and resist stages share the panel's background, so their edges are hard to see; done when the stages read as distinct.
- [SAMPLE] On Kinetic poem under reduced motion, setting the transport bar's Duration slider to 2x leaves earlier phrases on screen over later ones; done when every phrase is gone by the next one's beat at any duration.

## Tooling and tests

- [SAMPLE] Cover the orchestration sample's `Order`, `From` and Presence mode pickers with a sample test.
- [SAMPLE] Cover the Shapes page's spline (motion path through points) demo with a sample test; only `ShapesTests` covers the API.
- [PROJECT] A Linux/macOS CI leg; first pin Inter in the test app builders so the headless text metrics no longer depend on the system default font.
- [PROJECT] A scheduled workflow that builds the gallery's and Tempo's Browser and Android heads with their workloads (`wasm-tools`, `android` plus a JDK), which `build-test-pack` skips.
- [PROJECT] Run the test suites in parallel via per-test engines (`AsyncLocal` or a per-session `Presto.Engine`); touches every static entry point.
- [PROJECT] File an Avalonia issue asking for a `TimeProvider` on `CompositionOptions` / `AvaloniaHeadlessPlatformOptions`, so headless tests can drive the compositor clock without reflection.
- [BRIDGE-LAYOUT] File an Avalonia issue: implicit `Offset` composition animations interpolate under the headless render timer but snap on the Win32 backend (12.1.2).
- [SAMPLE] Most of Tempo's view-model tests never await `FlushAsync`, so a debounced save can still be writing `tempo.json.tmp` when the test ends; `TempoTestBase.Dispose` retries the temp folder's deletion and then leaves it. Done when those tests flush (or the store can be told to stop) and the retry is removed.

## Tempo findings

Friction found while building the Tempo sample (`samples/Tempo/Tempo/`): first the calls that have no XAML spelling, then what Semi.Avalonia's templates exposed that Fluent's do not, then the rest.

- [CORE-TIMELINE] A timeline has no XAML spelling, so Tempo's intro (`Motion/TempoIntro.cs`) lays out its `TempoMotion` steps on a `Timeline` in code and `IntroView` starts it from `OnAttachedToVisualTree`.
- [BRIDGE-CONTENTSIZE] A content size host lays its sole child out at the final size and only clips it, so a `Button` whose theme draws its background on the template's presenter (Semi's) shows the new width's fill at once while the host eases; Tempo's start/pause pill moves the accent onto a `Border` host around a transparent button. Nothing says which part of a control eases.
- [BRIDGE-SELECTION] `Selection.Indicator` draws behind the items but leaves the theme's own `:pointerover`/`:selected` item backgrounds, so on Semi (as on Fluent) the app clears them itself (Tempo's `TaskRow`, `Segment` and `Chip` themes).
- [BRIDGE-ATTACH] A session beyond a task's estimate adds a dot that is already filled, and `Animate.Watch` treats a binding's first value as seen (BRIDGE-ATTACH-015), so Tempo's `DotPop` on the dot's `IsFilled` pops only dots filled in place, not that new one; nothing plays `OnChanged` for an element's first value.
- [BRIDGE-FOLLOW] A row that transfers to another list (open → Done, `Animate.ItemGroup`) gets a new container there, so a `Follow` on it never shows its change: the new row's first value snaps (BRIDGE-FOLLOW-008). Tempo holds the move for `MainViewModel.DoneMoveDelay` so the strike line draws first.
- [BRIDGE-SPLITFLAP] A `SplitFlap` steps only forward through `Charset` (a non-goal), so a countdown on the default charset wraps each falling digit through the letters (9 to 8 is 36 steps, over 2 s at 60 ms, longer than the second it shows); Tempo's countdown needed `Charset="9876543210"` (which leaves ':' outside the charset to take one step) until it moved to `MorphGlyphs`.
- [BRIDGE-RECIPES] `MorphGlyphs`' pieces live in the block's adorner layer, so they draw over in-tree overlays that cover the block: Tempo's compact Settings `Sheet` over a running countdown flashes the changed digits every second. While an ancestor's entrance motion is not yet reflected in adorner coordinates the pieces sit off the block, as a `Stepper` morph does (about 87 DIP) during the `Sheet` slide-in. The idle countdown does it too: changing the focus minutes in that `Sheet` draws its changed digits over the sheet.
- [BRIDGE-PRESENCE] Content that arrives with a page under a Presto transition classifies as `Initial` (BRIDGE-PRESENCE-009), so the proposal's `Presence.Enter` on the stats bars would never play; Tempo uses `Arrive`. Arrivals batch under their nearest `Panel` (BRIDGE-PRESENCE-020), so a bar's item template must hold no `Panel` of its own or every bar staggers at index 0, and the day labels go in a second `ItemsControl`.
- [BRIDGE-FOLLOW] There is no XAML spelling for a shape slice that eases between two start–end pairs: `Follow.Draw` follows only `0 p`, and `Animate.OnChanged` reverts its `Draw` tween on completion, which restores the full stroke. Tempo's time-by-tag donut stacks full circles, each following its cumulative share from the top under the ones after it.
- [BRIDGE-PAGES] A `Carousel` hides the pages it is not showing instead of detaching them, so nothing inside a page is classified again on return and its `Presence` arrivals never replay; Tempo swaps Focus and Stats in a `TransitioningContentControl` over a view-model `CurrentPage`, which rebuilds each view per swap.
- [BRIDGE-PAGES] A page host builds every page from a template, so a page that must reuse a live control (Tempo's compact Tasks page and the wide column share one `TasksView`, so the list's state is never doubled) needs a code-only `FuncDataTemplate` that adopts the control, and a move back to its column posted after the outgoing page detaches, since the exit still holds it (`ShellView.TasksPage`); nothing hosts an existing element as a page.
- [BRIDGE-SHAPES] `CreateMotionPath(Shape)` reads the shape's rendered geometry, so a builder that rides a path cannot be a `static readonly` value or come from XAML; Tempo's tick dot uses a `TempoMotion.IntroTick(Shape)` method that the intro timeline calls once the view is attached.
- [BRIDGE-SWIPE] Where a touch or pen long press's context request comes from on Windows (Avalonia's holding gesture or the OS press-and-hold) was not pinned down: raising `Holding` alone raises no request in a headless test. Swipe now leaves any context request during or just after a touch alone (BRIDGE-SWIPE), which cured Tempo's rows opening on their actions when held, but the source is still unverified.
- [BRIDGE-SWIPE] A side commits when its command can execute *or* `Dismiss` is set, so with `Dismiss` on and a command that cannot execute, the row still slides out and hides while nothing runs. The consumer-api-gaps proposal's reason for the gate argued against exactly that; the rule was implemented as written and the case recorded as an edge case. Decide whether `Dismiss` should also require the command to be able to execute.
- [SAMPLE] Tempo's page host is unclipped so the page scrollbars can sit in the window gutter (`edge-scroll`), which lets the page swap's slide draw a few DIPs past the card edges mid-transition; clipping to the card plus the right gutter would keep the edge scrollbar without it.
- [SAMPLE] In a short compact window the Focus page keeps the summary row's 64 DIP below the controls even when no session has finished, so the dial is smaller than it needs to be; the summary could float over the bottom instead.
- [BRIDGE-PRESENCE-EXIT] An exit batch orders its ghosts by their top-left corners (BRIDGE-PRESENCE-EXIT-040), so Tempo's Stats bars, which share a baseline but differ in height, collapse tallest first rather than left to right; left to right would need a different sort key (the container's bounds or the ghost's bottom edge) and a spec decision.
- [BRIDGE-PRESENCE-EXIT] Ghosts draw in the overlay layer, above live siblings and above a `Modal`'s scrim, so a leaving row overlaps the rows easing into its gap (Tempo's tag-filter swap, eased in the sample by RowExit's early fade) and stays sharp over a modal's blur.

## Inbox findings

Friction found while building the gallery's Inbox page (`--page inbox`).

- [BRIDGE-SWIPE] When a style sets the swipe properties, as one for `ListBoxItem` would, the ghost of a dismissed row stands back in its slot instead of where the swipe left it, as the style is withdrawn before `Presence.Exit` takes its snapshot (BRIDGE-SWIPE-029). The Inbox page sets them in the item template. Done when both leave the same ghost.
- [BRIDGE-PRESENCE] A `Presence.Enter` that a `ContainerQuery` style sets on a newly created element plays nothing, since the query matches only after the attach that classified the arrival; `Presence.Exit` set the same way plays. Done when the arrival plays, or the spec records the limit.
- [BRIDGE-RECIPES] There is no recipe or markup extension for a row folding up in step with `{presto:Reflow}` (`ScaleY` to 0 about the top edge, the same duration and ease); the Inbox page (`InboxMotion.Collapse`) and the Activity feed each build their own in C#. Done when both use one from the library.
- [BRIDGE-DECLLAYOUT] A row realized at the bottom because another left stands in its new slot at once, under the rows still easing up. The Inbox page hides it with `VirtualizingStackPanel.CacheLength`. Done when such a row eases up with the others.
- [BRIDGE-CONNECTED] A row of a `Both` list that scrolls out of sight and back within three seconds flies in from where it left, since a realized row arrives like any other. The Inbox page makes its rows `Source` and turns them to `Both` through a class bound to their width, which is 0 until after the attach. Done when a row realized by scrolling does not fly.
- [BRIDGE-CONNECTED] Nothing flies back to a row that stayed attached under a compact reader, as only an attach is an arrival. The Inbox page takes the list out of the tree, scroll offset kept, by clearing the `Template` of a `ContentControl` around it from a style. Done when a row uncovered in place can be a destination, or GUIDE.md shows the pattern.
- [BRIDGE-CONNECTED] A `ContentControl` gives its next content of the same type the same view, so the keys change without a flight (BRIDGE-CONNECTED-006). The Inbox page's reader sits in a `TransitioningContentControl` with no `PageTransition`, which builds a new view each time. Done when GUIDE.md says so.
- [BRIDGE-MODAL] A `Modal` opens with the focus on its panel, with no way to name the element to focus, so the Inbox page's reply needs a Tab or a click before typing unless code-behind focuses the text box. Done when the content can name it.
- [BRIDGE-DRAGGABLE] A draggable per recycled container is awkward to write. Inside the list the target is clipped, and its release scrolls the list to bring the landing into view (BRIDGE-DRAGGABLE-037), so the Inbox page drags a stand-in over the whole page through `Trigger`, places it by hand, shows and hides it from `OnDrag` and `OnSettle`, and resets it as the container detaches. Done when a draggable can carry a lifted copy of its trigger's content outside the scroller.
- [BRIDGE-SWIPE] A `Swipe` row takes a horizontal drag from a draggable inside it that captured the press, which then releases with a throw (BRIDGE-DRAGGABLE, Open items). The Inbox page's avatar therefore stands outside the swiped row, behind a hole in it. A finger that starts on the avatar then cannot swipe the row, and a right-click on it does not open the row's actions. Done when a swipe leaves a press that an inner draggable captured.
- [BRIDGE-PRESENCE-EXIT] A `StaggerFrom.Target` that is the container around a leaving element throws, as BRIDGE-PRESENCE-EXIT-056 matches only that element and what is inside it. The Inbox page passes the container's `Presenter.Child`. Done when a container counts as where its content's ghost stands.
- [CORE-STAGGER] `StaggerFrom.Target` has no XAML spelling, so the Inbox page's bulk archive runs from a click handler that swaps the `DynamicResource` behind the rows' `Presence.Exit` around the command. Done when an exit can name the clicked row from markup.
- [BRIDGE-PRESENCE] A `Panel` in an item container's template makes the arrival of the container's content `Initial` (BRIDGE-PRESENCE-007), so a row inserted later plays no `Enter`. The Inbox page's template nests borders instead. Done when GUIDE.md says so or the walk passes an item container's template.
- [PROJECT] File an Avalonia issue: a `ContainerQuery` attaches to every element below the one that declares it, matched by its styles or not, and each subscribes to the container's `WidthChanged` and `HeightChanged`, so removing one copies a handler list as long as all of them (numbers in ARCHITECTURE section 5, Inbox). Done when it is filed and GUIDE.md warns against a query above a virtualized list.

## Animated text page findings

Friction found while building the gallery's Animated text page (`--page animated-text`).

- [BRIDGE-ANIMATEDTEXT] [BRIDGE-TEXT] An effect added with `AddEffect` cannot be taken back, so the page, which plays a motion when asked, animates the pieces directly, and a resize ends what is playing. Done when an effect can be removed or replaced.

## Per-spec open items

Each spec's Open items section lists its untested requirements and other loose ends; these specs have some.

- [BRIDGE-THREAD](specs/avalonia-bridge/animation-thread.md): 0 untested requirements, plus a compositor animation reading as finished before its first start and the manual-only compositor affinity (069).
- [BRIDGE-CONTENTSIZE](specs/avalonia-bridge/content-size.md): 0 untested requirements, plus a height change landing at once when it shares a layout pass with a stretched-axis change.
- [BRIDGE-DISTORT](specs/avalonia-bridge/distort.md): 0 untested requirements, plus a brush changed in place in the child not reaching an active effect's snapshot and `Turbulence` fraying display text.
- [BRIDGE-DRAGGABLE](specs/avalonia-bridge/draggable.md): 0 untested requirements, plus the release's reduced-motion behavior and a `Swipe` row taking a touch from a draggable inside it that captured the press.
- [BRIDGE-GESTURES](specs/avalonia-bridge/gesture-arbitration.md): the by-hand touch and pen checks on Tempo and the Gestures page.
- [BRIDGE-GLYPHS](specs/avalonia-bridge/glyph-outlines.md): 0 untested requirements, plus the missing-glyph case of BRIDGE-GLYPHS-004.
- [BRIDGE-IMAGE](specs/avalonia-bridge/image-effects.md): 0 untested requirements, plus `Seed` 0 and 1 drawing the same dissolve (BRIDGE-IMAGE-027).
- [BRIDGE-INIT](specs/avalonia-bridge/initialization.md): 0 untested requirements, plus `UsePresto` (009) and the lifetime-based `TopLevel` choice (012), which the headless platform cannot reach.
- [BRIDGE-MARKUP](specs/avalonia-bridge/markup-extensions.md): 0 untested requirements, plus no XAML way to set `Lift`'s distance or `Glow`'s color.
- [BRIDGE-MOTION](specs/avalonia-bridge/motion-states.md): 0 untested requirements, plus half of 026 (hover listened for only while a `When` names `:pointerover`). Open: entering a brush state over an image, visual or drawing base brush throws from the input handler, on either thread.
- [BRIDGE-PARALLAX](specs/avalonia-bridge/parallax.md): 0 untested requirements, plus the by-hand touchpad check.
- [BRIDGE-PARTICLES](specs/avalonia-bridge/particles.md): 0 untested requirements, plus the unmeasured 1 000 cap on Android and iOS and single-color formations.
- [BRIDGE-PRESENCE-EXIT](specs/avalonia-bridge/presence-exit.md): 0 untested requirements, plus the no-overlay-layer half of 022 and an exit that does not autoplay, whose ghost the compositor dismisses at once.
- [BRIDGE-REVEAL](specs/avalonia-bridge/presence-reveal.md): 0 untested requirements, plus 031 not holding with `RevealOnce` false, and a touchpad fling of the Activity feed.
- [BRIDGE-PRESENCE](specs/avalonia-bridge/presence.md): 0 untested requirements, plus the initialize-first half of 019.
- [BRIDGE-RIPPLE](specs/avalonia-bridge/press-ripple.md): 0 untested requirements, plus a truly missing accent resource (023).
- [BRIDGE-SUBMIT](specs/avalonia-bridge/progress-and-submit.md): 1 untested requirement (027, which no public path reaches).
- [BRIDGE-TARGETS](specs/avalonia-bridge/property-resolution.md): 1 untested requirement (027, the params constructors initializing the bridge), plus 014's masked write under a completed animation, and the centered edge-gap check at fractional scalings, which `LayoutSizeSnapTests` covers only at 1.
- [BRIDGE-RECIPES](specs/avalonia-bridge/recipes.md): 0 untested requirements, plus `MorphText`'s fixed shard count and `PageSharedAxis`'s exit travel without a direct test.
- [BRIDGE-REDUCED](specs/avalonia-bridge/reduced-motion.md): 0 untested requirements, plus the window-activation and browser-change refreshes, checked only by hand.
- [BRIDGE-REORDER](specs/avalonia-bridge/reorder.md): 0 untested requirements, plus 025 not holding for the last slot.
- [BRIDGE-SCROLL](specs/avalonia-bridge/scroll.md): 0 untested requirements, plus the manual XAML previewer checks, and `Scroll.Smooth` with a real wheel and touchpad on macOS, X11, Wayland and Firefox (087).
- [BRIDGE-SELECTION](specs/avalonia-bridge/selection-indicator.md): 0 untested requirements, plus 004's wording on where the indicator sits.
- [BRIDGE-SPLITFLAP](specs/avalonia-bridge/split-flap.md): 0 untested requirements, plus the drawn halves checked only by eye.
- [BRIDGE-SWIPE](specs/avalonia-bridge/swipe-actions.md): 1 untested requirement (003: rebuilding a side throws when the other side is a `Control`), plus 029 not holding when a style sets the swipe properties.
- [BRIDGE-WARP](specs/avalonia-bridge/text-warp.md): 0 untested requirements, plus the per-block field and no per-letter stagger.
- [BRIDGE-TEXT](specs/avalonia-bridge/text.md): 2 untested requirements (014, word and line panels not `Raw`; 016, `Inlines` content splitting into nothing).
- [BRIDGE-TOAST](specs/avalonia-bridge/toast-host.md): 0 untested requirements, plus 010 tested only through focus, since a still pointer is not hovered until a re-hit-test.
- [BRIDGE-TRANSFORMABLE](specs/avalonia-bridge/transformable.md): 1 untested requirement (005, the settle timing reading `Engine.Current`), plus `Trigger`, `Container`, `ModifyTarget`, `PanBounds.Inside`, capture loss and half of 049 without tests, and the macOS, Android and Browser hardware checks.
- [CORE-ANIMATABLE](specs/core/animatable.md): 0 untested requirements, plus no core test for canonical-name lookup.
- [CORE-COLORS](specs/core/colors.md): 0 untested requirements, plus 027 not holding in `Oklch`.
- [CORE-COMPOSITION](specs/core/composition.md): 0 untested requirements, plus a delayed `Replace` animation truncating its sibling when created rather than when its delay ends.
- [CORE-INERTIA](specs/core/inertia.md): 0 untested requirements, plus the object form `TweenParams { To = new Inertia(…) }`.
- [CORE-MOTIONVALUE](specs/core/motion-values.md): 0 untested requirements, plus no core test for `FollowSpring`/`SpringTarget` or `Set` throwing on `ProgressValue`/`ValueOf`.
- [CORE-PRESTO](specs/core/presto.md): 2 untested requirements (016, `Set` throwing on a bare `TweenParams` value; 047, unobservable in-process).
- [CORE-SCRAMBLE](specs/core/scramble.md): 1 untested requirement (015: an unseeded scramble takes the seed counter, not the shared generator).
- [CORE-SPRING](specs/core/spring.md): 1 untested requirement (014, a clamp the parameter clamps keep out of reach).
- [CORE-STAGGER](specs/core/stagger.md): 0 untested requirements, plus a fractional `Use` index.
- [CORE-TARGETS](specs/core/targets.md): 0 untested requirements, plus no core test for `IReconcilingValueCodec`.
- [CORE-THREADING](specs/core/threading.md): 1 untested requirement (027, Release-only).
- [DEVTOOLS-OVERLAY](specs/devtools/overlay.md): 1 untested requirement (008, `UsePrestoDevTools`), plus a scrub past the track's end jittering.
- [LOTTIE-PLAYBACK](specs/lottie/lottie.md): 1 untested requirement (071, AOT probe only), plus reduced motion for `Play`/`PlaySegment`, a view that is blank in a `VisualBrush` during render-thread playback and DevTools freeze and dilation.
