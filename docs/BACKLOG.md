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
- [BRIDGE-SHADERS] Time a source effect's pixel copy (the `SourceImage` holder's first copy, on the render thread) for a 2 048 px photo on the gallery's Browser head (WASM AOT Release) and on Android, as BRIDGE-SHADERS' copy decision times Desktop (median 12.8 ms). The `[UnsafeAccessor]` into Avalonia.Skia's bitmap comes back only if the copy costs more than a frame there; record the numbers in that decision either way.
- [PLATFORM] In a WASM AOT Release publish of the gallery in Chrome, step through Shaders, Shader lab, Aurora, Foil cards (Diffraction), Photo viewer (each transition and a delete) and Liquid (heat haze) on WebGL and on the software renderer, noting each program's first-draw hitch (BRIDGE-SHADERS, Open items: the warm-up was not timed there) and whether each card reads as its stated fallback where shaders do not draw. Done when the GUIDE Platforms table gains a Shaders row with what is true.
- [BRIDGE-PARTICLES] Measure the default `ParticleScene.MaxLive` of 1 000, and the Particle type and Liquid type frame rates, on Android and iOS (desktop's 4 000 and Browser's 1 000 are measured).
- [SAMPLE] The Effects, Frames, Lottie and Arena pages, and the showcase pages that read the flag as they build (Glyph lab, Liquid type, Stickers, Type lab, Typography), pick their reduced form once in `OnAttached`, so a flip with the page open leaves the old form playing. Each is a candidate for `ShowcasePage.FollowsReducedMotion`, as the Particles page uses; done when each follows a flip or records why it does not.
- [BRIDGE-PARTICLES] In the gallery's Browser head, check the Particles page's blend section (each `Blend` over the flame and the spark burst) and Arena's laser and flamer, in the light and dark themes, and check both themes on Desktop too; only the blending spike's own drawing code ran in the browser. Done when both heads match or each difference is fixed or recorded in BRIDGE-BACKENDS.
- [BRIDGE-PARTICLES] In the gallery's Browser head, check Arena's missiles, tracer and drag sparks and the Particles page's comet and sparklers: trails are continuous at 60 fps and when frames drop, and stay with their heads through pan and zoom.
- [BRIDGE-PARTICLES] On Desktop (`--page arena`), fire Missiles and Tracer, pan and zoom during a flight, and drag the card: trails are continuous, also when frames drop, and stay with their heads; judge the spark density.
- [BRIDGE-PARTICLES] On Desktop, drag and flick the Particles page's sparkler by hand with `InheritVelocity` at 1: its sparks do not flicker between fast and slow ones where the pointer reports less often than the scene steps (CORE-PARTICLES edge cases; DevTools cannot drag).
- [BRIDGE-CONNECTED] On Desktop (`--page inbox`, 500 DIPs wide), open a message, go back, then drag an avatar, swipe a row and scroll with the wheel by hand: the avatar flies home, no row flies in from scrolling, and the gestures work as before (headless tests cover the drag and swipe; DevTools sends neither drags nor wheel input).
- [BRIDGE-DRAGGABLE] On Desktop, by hand (DevTools cannot drag): on the Inbox page carry an avatar to a folder and to nowhere, swipe and right-click a row from its avatar, and judge the hover and press tints; on the Draggable page carry one item and several selected ones between the lists, and miss (the count badge, the zone highlight, the spring home). On a touch screen, hold to carry and move first to scroll.
- [BRIDGE-PAGES] On Desktop (`--page page-transitions`), by hand (DevTools cannot drag, or send a key with a modifier): open a place and drag its photo strip slowly, releasing at a quarter, a half and three quarters, at 1× and at 0.1×: the page stays under the pointer and settles without a jump (a headless test drags it 120 px). Then press Ctrl+U as a push starts: the push finishes, scrim included.
- [SAMPLE] Measure the Inbox page's fling timings and per-row allocation again (ARCHITECTURE section 5): they predate the single carried draggable and the avatar inside the swiped row.
- [SAMPLE] On Desktop and on a touch screen (`--page live-orders`), by hand (DevTools cannot drag): drag the globe slowly, near its rim and over a pole, throw it, grab it while it coasts, and grab it during a flight to a city. Done when the point under the pointer stays under it, nothing jumps, the slow turn comes back, and a touch drag does not scroll the page.
- [SAMPLE] Measure Live orders on an Android phone and an iPhone, in Release, at 1, 50 and 2,000 orders a second. Done when the frame times are in ARCHITECTURE section 5, `SmallHeadDots` suits them, and it is noted whether the quality step fired.
- [SAMPLE] Watch Live orders in an unlocked session on a 60 Hz and a 180 Hz display, and in a browser window: it was measured with the session locked, so without vertical sync on Desktop, and in a headless browser. Done when 50 orders a second holds 60 frames a second in each and the quality step does not fire.
- [SAMPLE] On Desktop and on a touch screen (`--page canvas`), by hand (DevTools cannot drag, pinch or turn the wheel): drag, throw, pinch, and zoom with a wheel and a touchpad, at rest, during a flight and during the tour, and drag the minimap's rectangle and press beside it. Done when each takes over without a jump and ends the tour, a drag never flies to a card, the rectangle stays under the pointer, a touch drag does not scroll the page, and text does not shimmer visibly in flight.
- [SAMPLE] Watch Canvas flights in an unlocked session on a 60 Hz display, in Release: they were measured with the session locked, so without vertical sync (ARCHITECTURE section 5). Done when a flight from corner to corner holds 60 frames a second, its first one included, or the frames it drops are explained.
- [SAMPLE] On Desktop and on a touch screen (`--page pipeline`), by hand (DevTools cannot drag): drag jobs about at rest, during a run and while the scan is added, past each other and against the edge, wide and at 360 DIPs. Done when the lines and their light stay on the jobs with no visible lag, a job stays where it is let go and on the stage, and a touch drag on a job does not scroll the page while one beside it does.
- [SAMPLE] On Desktop and on a touch screen (`--page island`), by hand: watch the automatic run at 1×, press states in quick succession, tap the pill to open and close the player, and open and close the form with Tab, Enter and Escape alone (DevTools showed single frames and sent single keys). Done when nothing jumps or flickers, the glide of the cover reads as one object, and the focus is visible when it returns to the button.
- [SAMPLE] On Desktop and on a touch screen (`--page glass`), by hand (DevTools cannot drag, and took single frames): drag and throw the lens over the text, watch the player bar over the scrolling wall at full speed, press the toolbar's tabs and round button in quick succession, drag the tuned pane and pull its edges, and scroll the page past each glass, wide and at 360 DIPs. Done when the lens stays under the pointer, no glass flickers, trails or shows a stale backdrop, the drops part without a jump, the edge stays under the pointer, and a touch drag on the lens does not scroll the page while one beside it does.
- [PLATFORM] Run the gallery's and Tempo's iOS heads on a simulator (needs a macOS build host; both only compile for `iossimulator-x64`), and on an iPhone with ProMotion confirm animations run at 120 Hz (`CADisableMinimumFrameDurationOnPhone` is in both `Info.plist` files; nothing in `AvaloniaFrameSource` changed for it).
- [PLATFORM] Recheck on `net11.0-browser` (Avalonia 12.2, SkiaSharp 4) the gallery pages last driven on `net10.0-browser` (the 15 that predate the Compositor page) that were not stepped through on a trimmed WASM AOT Release publish in Chrome, at 60 frames a second (Lottie, Compositor, Animatable, Carousel, Typography, Liquid type, Morph lab, Morph clock, Follow bindings, Parallax, Effects, Card gallery, Particles, Particle type, Image effects and Ripple were).
- [PLATFORM] In the gallery's Browser head, compare Image effects, Ripple, Liquid type (`Distort`), Glyph lab, Kinetic poster and Particle type with a build from before the render backend seam (BRIDGE-BACKENDS), at the same scrub position or resting state. The head compiles, but no page was compared there. On Desktop the pages were compared only at rest or at scrubbed positions; still to compare there, frame by frame, are a Ripple press, Glyph lab's shatter click, an image `SourceTransition` mid-flight, Particle type's flights, `Disintegrate` and `Assemble`. Done when both heads match or each difference is fixed.
- [LOTTIE-PLAYBACK] On Browser, Android and iOS, check that the MIME types and Apple type identifiers of the Lottie page's "Open file…" let a `.lottie` file be picked (the Desktop dialog was checked).
- [PLATFORM] In Tempo's Browser head (the intro, a session, a tag filter, data kept across a reload, the compact layout and its glyphs were checked in Chrome): Clear all data, which needs a held press; hiding the tab pausing the engine while the countdown keeps time (BRIDGE-INIT); and whether hiding raises the lifetime's deactivation, or only `main.js`'s `visibilitychange` flush saves. Browser automation could not hide the tab: neither a new tab nor minimizing fired `visibilitychange`.
- [PLATFORM] Have an agent step through every showcase page on the Android head (`adb` taps, screenshots and `logcat`) and on the Browser head, noting each that crashes, draws wrongly, does not fit or ignores touch, then update the guide Platforms table with what is true.
- [PROJECT] Reserve the `MonacoLabs` package-id prefix on nuget.org (it takes days), if not already requested.
- [BRIDGE-RECIPES] `Recipes.ThemeReveal` has no gallery demo, so a reveal interrupted by a second reveal or by navigating away (full and reduced motion) rests on `PageBloomTests` alone; add a demo and check it by hand on Desktop.
- [BRIDGE-INIT] Check the hidden signal in the Browser head and on iOS: hide the tab or background the app, and confirm `Presto.Engine.Hidden` pauses the engine and showing it again resumes at the same progress (desktop minimize and Android backgrounding are checked); done when each is checked or its gap is recorded in the guide Platforms table.
- [BRIDGE-SCROLL] In a steady smooth-wheel scroll on the 180 Hz monitor (`--frame-pacing on`), about one frame in 500 moves two to five times as far: its callback runs 4 to 27 ms late, so the pacer steps that many intervals (BRIDGE-INIT pacing). It is as frequent with and without the notch rebase (BRIDGE-SCROLL-013), and about one in five follows a notch, close to the share of all frames that do, so handling the wheel is not what delays it; the delay's cause is not found. Done when it is found, and fixed or recorded in the BRIDGE-SCROLL edge cases.

## Before 1.0

What the previews do without: CI breadth and a package icon.

- [PROJECT] A Linux/macOS CI leg; first pin Inter in the test app builders so the headless text metrics no longer depend on the system default font.
- [PROJECT] A scheduled workflow that builds the gallery's and Tempo's Browser and Android heads with their workloads (`wasm-tools`, `android` plus a JDK), which `build-test-pack` skips.
- [PROJECT] Give the packages a real icon before the first non-preview release.
- [PROJECT] Narrow the project-wide `RS0026`/`RS0027` suppressions (core and bridge; `RS0026` in Lottie) to the overloads that need them, so that a new ambiguous overload shows in review once the API is stable.
- [PROJECT] Turn on `AnalysisLevel` `latest-Recommended` for the four libraries, whose warnings are errors. Done when they build clean, with each rule turned off in `.editorconfig` given its reason.

## Windows check findings

Found while running the checks above by hand on the Win32 Desktop heads and an Android phone.

- [BRIDGE-REVEAL] On a fast wheel scroll down the Activity feed, the scrollbar thumb jumps up about 10 px and returns a few frames later, with no item added; likely the panel re-estimating its extent over rows of two heights. Done when the cause is known, and fixed or reported to Avalonia.
- [BRIDGE-PAGES] A navigation reversed mid-flight (a push popped at once, a tab left and returned to within the transition) does not bring the returning page to rest: its host is taken over with the stopped run's values left in place (BRIDGE-PAGES-033), and the entrance's from-only tweens take those as their ends, so the page jumps to the entrance's start, plays to where it stood (a push reversed at 60 ms returns to `X` −24; a staged fade to `Opacity` 0, a blank page) and snaps to rest when the run is released. It happens on both threads and predates the page recipes' mirrored back pairs; the gallery's recipe grid drops a Replay or a loop step that lands inside another so as not to show it (`PageTransitionsPage.PlayTiles`), a guard to remove with the fix. Done when a returning page moves from where it stands to rest, with no snap.

## 0.7.0 review findings

Bugs found while checking a review of 0.7.0 that none of its change proposals covers.

- [BRIDGE-ACCORDION] `Pane` cleans up only in `OnComplete`, on an animation it returns (reproduced). After an expand that is canceled or completed with muted callbacks, the animation still holds the column, so a `GridSplitter` moves nothing; after those or a revert, `MinWidth` stays 0 and the content keeps its negative margin. A caller's own `OnComplete` replaces the cleanup too (by reading). Done when every end hands the column back, and the spec says at which width and `MinWidth` a canceled one stands.
- [BRIDGE-PRESENCE-EXIT] In a right-to-left window an exit shows nothing: its ghost lands off screen (reproduced headless). Avalonia's `TranslatePoint` straight from a mirrored visual to the overlay layer gives the wrong point, which going through the top level avoids, as the text recipes' canvases will. Done when an exit in a right-to-left window plays over its control's place, and `Connected` flights, page snapshots and the particle recipes have been checked for the same.
- [CORE-TIMER] Numbers no app should pass, but that end badly when one does: `Seek(double.NaN)` and a NaN `Delay` leave a timer ticking forever, one `ParticleSystem.Step` of 1e20 ms does not return, and a color with extreme chroma throws `ArithmeticException` from `ColorConversions`. Done when each has a defined result or a clear exception.
- [CORE-PRESTO] `Presto.Remove(target)` misses an animation that has been paused for a frame, since a paused root leaves the engine's list: resumed, it still moves the target (reproduced). CORE-PRESTO-028 says "every animation". Done when a paused animation loses the target too, or 028 says that it does not.

## Candidate features

- [CORE-COLORS] HSL, HWB and CIE Lab/LCH interpolation spaces beside OKLCH, for CSS completeness, once something asks.
- [CORE-TIMELINE] A `Timeline.Set` overload that takes a stagger for its position, as upstream allows; add if a sample needs it.
- [CORE-BUILDER] `AnimationBuilder.Freeze()`, if users report a shared builder being mutated under them.
- [BRIDGE-SWIPE] `Swipe` reads window positions, so under a scaled, rotated or skewed ancestor it moves by window units, as a `Draggable` did before it moved in its parent's units (BRIDGE-DRAGGABLE-125). Done when a row under a scaled ancestor slides with the pointer.
- [BRIDGE-REORDER] `Reorder` reads window positions, so under a scaled, rotated or skewed ancestor it moves by window units, as a `Draggable` did before it moved in its parent's units (BRIDGE-DRAGGABLE-125). Done when a lifted row under a scaled ancestor follows the pointer.
- [BRIDGE-SHEET] `Sheet` reads window positions, so under a scaled, rotated or skewed ancestor it moves by window units, as a `Draggable` did before it moved in its parent's units (BRIDGE-DRAGGABLE-125). Done when a sheet under a scaled ancestor follows the pointer.
- [BRIDGE-PULL] `PullToRefresh` reads window positions, so under a scaled, rotated or skewed ancestor it moves by window units, as a `Draggable` did before it moved in its parent's units (BRIDGE-DRAGGABLE-125). Done when a pull under a scaled ancestor follows the pointer.
- [CORE-SCOPE] Completed animations on targets gone for good are held by the scope until `Revert` (the stated limit); a bridge-side weak hold for completed animations on visuals would lift it.
- [CORE-INERTIA] Inertia-driven `ScrollViewer` flinging in place of `ScrollGestureRecognizer`'s own inertia (`IsScrollInertiaEnabled`) is unbuilt and would be a control-level change; done when built because a sample needs it, or recorded as a CORE-INERTIA non-goal.
- [BRIDGE-MOTION] `Recipes.Recolor` in a state keeps the element on the UI thread, as its single color step counts as a keyframed brush. Done when a one-step recolor from a solid brush plays on the compositor.
- [BRIDGE-THREAD] A composition key frame evaluated in the very tick it started reads 0, as Avalonia divides 0 by 0 for a key at 0, so a `Scale` hides the control, and drops it from hit testing, for that frame. Seen only under the tests' frozen clock; a coarse clock (Browser) could hit it. Done when checked there, or reported upstream.
- [BRIDGE-THREAD] A direct `Draggable.Revert` after another animation of its axes released their shorthands still logs BRIDGE-THREAD-049 beside a layout move, because `Animatable.Revert` renders the live axis animations back to their start (a `Reset` or a scope's revert logs nothing, BRIDGE-DRAGGABLE-107). Done when a direct revert writes nothing to axes already at 0.
- [BRIDGE-RECIPES] A text-shaped mask reveal and `MorphTo` clip-geometry reveals.
- [BRIDGE-TRANSFORMS] A `Z` shorthand that moves a visual toward the viewer before its 3D turn, written to `Rotate3DTransform.CenterZ` (which, like `AngleZ`, has no shorthand; transforms.md Provenance). Visuals stacked in one box would then turn about a shared axis behind them: a ring carousel, a prism flip, a cube-turn page transition. Not prototyped. Done when one of those is built on it, or a spike shows it does not hold.
- [BRIDGE-TRANSFORMS] A shared 3D space for controls, as CSS's `preserve-3d` gives: a panel that composes each child's 3D placement with its own turn and perspective, flattens the result to that child's matrix and paints the children by depth. A visual's `Rotate3DTransform` is projected on its own, so turned controls cannot form a solid seen from any angle, and the gallery's Cube page projects its faces by hand in a scene (ARCHITECTURE §5). 3D turns of a control are also UI-thread only (BRIDGE-THREAD). Deferred until something other than the cube needs it.
- [BRIDGE-PAGES] Direction and choice per navigation for a `TransitioningContentControl`: one host has one transition and no notion of depth or order, so both sample apps carry an `IsBack` view-model property bound to `IsTransitionReversed`, and the gallery shell swaps `PageTransition` in code and starts a push by hand.
- [BRIDGE-PAGES] A back swipe that follows the finger: `NavigationPage`'s edge swipe only calls `PopAsync`, and only a `Carousel` drives `Update`.
- [BRIDGE-RECIPES] An edge shadow on the covering page of `PagePush` and `PageCover`, and flipping `Edge` under a right-to-left `FlowDirection`.
- [BRIDGE-PAGES] A mirrored back for hand-built pairs: `PrestoPageTransition` reverses a pair that sets no back builders, eases included, and only the recipes mirror, so a pair that wants one sets `BackEnter` and `BackExit`.
- [BRIDGE-BACKENDS] Move the Skia backend (`Rendering/Skia/`) into its own package once Avalonia.NSkia ships and its API is known; done when the bridge no longer references `Avalonia.Skia` and the backend registers itself under trimming and NativeAOT.
- [BRIDGE-BACKENDS] Open the render seam to custom backends once a second real backend has proven its shape; done when the interface is public, documented in the guide and selectable by an app.
- [BRIDGE-DISTORT] The first frame of the first effect in a process is slow: 17 to 21 ms on the UI thread, followed by a gap of about 70 ms, against 2.5 ms later (the Kinetic poster's Melt, Release with the JIT). Done when it is measured under NativeAOT and either fits a frame or the spec says how to warm it up.
- [BRIDGE-IMAGE] A pre-baked crossfade mode (a filtered copy faded with `Opacity`, compositor-capable), if UI-thread filtering proves too costly on Browser or Android.
- [BRIDGE-IMAGE] A per-control native filter cache keyed by matrix, if per-frame `SKColorFilter`/`SKPaint` allocation shows up in measurement.
- [BRIDGE-IMAGE] Document colorizing what lies beneath with an overlay `Image` and `RenderOptions.BitmapBlendingMode` (Color, Luminosity, Multiply; bitmaps and one layer only) as a technique in the guide's image-effects section, deliberately not an API; done when documented.
- [SAMPLE] A skeleton-to-content `IsLoading` presenter (Storefront, Activity feed); judged low value.
- [SAMPLE] Chart helpers for the Dashboard and ChartMorph pages; judged niche.
- [RIVE] Rive playback; not planned while Rive has no official .NET runtime outside Unity.
- [CORE-SCOPE] Responsive scopes: animations built for a width or container-query condition and reverted when it stops matching, as GSAP's `matchMedia()` does. The only media match today is the reduced-motion probe.
- [BRIDGE-SCROLL] An intent observer that turns wheel, touch and drag into up, down, left and right with a tolerance, for full-screen section paging (GSAP's Observer); only `Scroll` and `Transformable` read the wheel, and pager.md rules out vertical paging.
- [BRIDGE-SCROLLOBSERVER] A horizontal section scrubbed by vertical scroll (ScrollTrigger's `containerAnimation`); `Axis` only picks which offset is measured (BRIDGE-SCROLLOBSERVER-011). Also debug markers for thresholds, in the observer or the DevTools overlay.
- [CORE-MOTIONVALUE] A time motion value, milliseconds since it started, beside `ScrollValue` and `PointerValue` (Motion's `useTime`).
- [CORE-UTILS] Interpolators beyond numbers: `Lerp` takes only numbers, so there is no `Interpolate` over colors, points or codec values, nor `Normalize`, `Distribute` or `Pipe` (GSAP utils, Motion's `mix` and `transform`).
- [BRIDGE-LAYOUT] Layout state properties: upstream `createLayout` eases `properties` (background, corner radius) between the two states and takes `enterFrom`, `leaveTo` and `swapAt` (layout.js); layout-transitions.md has none of them.
- [BRIDGE-LAYOUT] Corner-radius and shadow correction under a size inversion reaches only direct children (`PositionAndSizeCorrected`, BRIDGE-LAYOUT-026), where Motion corrects them at any depth.
- [BRIDGE-CONNECTED] A crossfade between dissimilar shared elements (Motion's `layoutId`, View Transitions), a non-goal in connected.md and layout-transitions.md; a shader dissolve between the two snapshots (a source effect, BRIDGE-SHADERS) makes it reachable.
- [BRIDGE-PARTICLES] A `ParticleShape` drawn through a shader program, one shader per system per frame with each particle varied by its transform and alpha; deferred until a sample asks (BRIDGE-SHADERS Decisions).
- [BRIDGE-PARTICLES] Look again at drawing `ParticleScene` trails through the stroke behind `CompositorScene.StrokeLines`, now that it is measured (100 lines of 48 points in 0.7 to 0.8 ms, BRIDGE-BACKENDS Decisions). Done when they move onto it, or the spec records why they stay as they are.
- [BRIDGE-SHADERS] `Repeat` and `Mirror` tile modes for source effects beside `Clamp` and `Decal`; add when a sample asks.
- [BRIDGE-IMAGE] Built-in `ImageTransitionKind`s from the Photo viewer's in-sample transitions (`Assets/Shaders/`: burn, swirl, directional warp, ripple from a point, glitch). None has been judged on Browser or Android yet; a kind that reads well on all three is a change proposal of its own.
- [CORE-COLORS] An `oklch()` / `lab()` string syntax and named colors; colors inside gradients and shadows blend as plain numbers rather than in the chosen space.
- [CORE-TARGETS] A source generator (`[PrestoTarget]`) for plain objects animated by name. Under NativeAOT their accessors are interpreted expression trees, slower and possibly allocating per frame, which CORE-TARGETS accepts and answers with a hand-written `ITargetAdapter`. `IMemberTarget`, the table the library's own types use, is internal, so the generator needs a public shape to emit. Done when a generated target animates without allocating in the AOT probe, or the spec records why not.
- [CORE-COMPOSITION]/[BRIDGE-MOTION] Carry a spring's velocity into the animation that replaces it. `Animatable` can (`PreserveVelocity`) and `ContentSizeTransition` does, but a `Replace` between two `control.Animate` springs, or between hover and press states, starts from rest. BRIDGE-MOTION decided this for states with "Reason: not recorded". Done when an interrupted spring keeps its velocity on both threads, or both specs give the reason it does not.
- [BRIDGE-REDUCED] Built-in reduced-motion probes for Android (`Settings.Global` animator duration scale 0) and Linux (the desktop portal's settings over D-Bus). Both read `null` today (BRIDGE-REDUCED-009), so an app passes its own probe. The bridge has no platform TFM, so Android needs JNI by hand or a probe from the app's head. Done when each reads the OS setting, or the spec records why the app supplies it.
- [BRIDGE-ATTACH] An Avalonia `ITransition` that plays through Presto, so a control's or theme's own `Transitions` can use Presto eases and springs without attached properties. Today the bridge only suspends theme transitions that would fight its own (`ThemeTransitions`). Done when a `Transitions` entry eases a property with a spring, or it is recorded as a non-goal.
- [BRIDGE-TOKENS] Motion tokens per subtree: `Recipes.Tokens` is one static for the whole app, so a dense panel or a dialog cannot have a set of its own. An inherited attached property would need every recipe to resolve its tokens per target rather than when the builder is made. Done when a subtree can override them, or the spec records why not.
- [PLATFORM] Accessibility of the shipped controls. Text controls give their text (`AnimatedText` through a peer of its own, `SplitFlap` and split text through the automation name), but no other control has a peer: `Modal` and `Sheet` have no dialog role, `ProgressRing` no value, `Pager` no position, and `ToastHost` announces nothing (a live region). Done when each control has a peer with its role, name and value, a toast is announced, and the result was checked with Narrator.
- [LOTTIE-PLAYBACK] Load compositions off the UI thread and share them. `LottieComposition.Load(Uri)` reads, unzips and parses on the caller's thread, and nothing caches it, so an item template with `Composition="avares://…"` does it once per row. Done when there is an async load and rows naming one URI share a composition, with the cache's lifetime decided.
- [DEVTOOLS-OVERLAY] Show that render-thread work exists. Compositor scenes and render-thread `LottieView` playback, the default, are not listed (a non-goal whose reason was not recorded), so the panel can say that nothing is animating while the screen moves. Done when they are at least counted or listed read-only, or the non-goal gets its reason.

## Sample gallery

- [SAMPLE] `GalleryFlipPage`'s mode toggle could bind `Animate.LayoutMode` once its cards are templated rather than built in code.
- [SAMPLE] ChartMorph's tooltip at an anchor is hand-built (`ShowTip`); move it to `Popover`.
- [SAMPLE] Add a README showcase section with captures of the showcase pages.
- [SAMPLE] Give the Gallery and Tempo Android and iOS heads (and Tempo's web head, which has no favicon) their own launcher icons in place of Avalonia's; done when no head ships an Avalonia icon.
- [SAMPLE] A horizontal chapter in the Scroll story, scrubbed by vertical scroll, once a horizontal section exists (BRIDGE-SCROLLOBSERVER above).
- [SAMPLE] A full-screen section pager on the intent observer (BRIDGE-SCROLL above), each section's arrival a timeline.
- [SAMPLE] A responsive Dashboard whose chart motion is rebuilt per breakpoint, once responsive scopes exist (CORE-SCOPE above).
- [SAMPLE] The DevTools page's description was left out of the concision pass; done when it reads like the others.
- [SAMPLE] The Gestures page trail and resist stages share the panel's background, so their edges are hard to see; done when the stages read as distinct.
- [SAMPLE] The Storefront and Inbox pages can draw their own exit ghosts over their own in-page `Modal`, since the shell's `PageLayers` holds both the page and its modal. Done when the content behind the modal in `StorefrontPage.axaml` and `InboxPage.axaml` sits in a `VisualLayerManager` of its own.

## Tooling and tests

- [SAMPLE] Cover the orchestration sample's `Order`, `From` and Presence mode pickers with a sample test.
- [SAMPLE] Cover the Shapes page's spline (motion path through points) demo with a sample test; only `ShapesTests` covers the API.
- [PROJECT] File an Avalonia issue asking for a `TimeProvider` on `CompositionOptions` / `AvaloniaHeadlessPlatformOptions`, so headless tests can drive the compositor clock without reflection.
- [BRIDGE-LAYOUT] File an Avalonia issue: implicit `Offset` composition animations interpolate under the headless render timer but snap on the Win32 backend (12.1.2).
- [SAMPLE] Most of Tempo's view-model tests never await `FlushAsync`, so a debounced save can still be writing `tempo.json.tmp` when the test ends; `TempoTestBase.Dispose` retries the temp folder's deletion and then leaves it. Done when those tests flush (or the store can be told to stop) and the retry is removed.
- [PROJECT] Run the core and bridge suites in Release too. CI runs all four in Debug only, by decision (ARCHITECTURE section 4), as Debug holds the extra assertions, while the packages ship Release. So allocation budgets are never measured on optimized code, and what only Release does (CORE-THREADING-027, the `#if !DEBUG` case in `MotionValueTests`) never runs. Done when a CI leg runs both and the decision says so.
- [PROJECT] Cache `~/.nuget/packages` in CI's `aot` job, as `build-test-pack` and `samples.yml` do; it downloads every package and the ILC on each run.
- [PROJECT] Have `release.yml` fail unless each of the four `.nupkg` files has its `.snupkg`; it counts only the `.nupkg` files before pushing.
- [PROJECT] Decide whether the core targets `net8.0` as well. ARCHITECTURE section 4 names `OrderedDictionary` as the one blocker; a trial build of the core found three: `OrderedDictionary` (five files), `System.Threading.Lock` (`PrestoDiagnostics`) and `OverloadResolutionPriorityAttribute` (`Presto`, `Timeline`), all of which can be polyfilled. The bridge also needs .NET 10's `[UnsafeAccessorType]` (`Distort`, `SkiaOutlineReader`), so only the core could move. Done when it multi-targets with its suite run on both, or the decision is corrected and kept.
- [PROJECT] Close the windows bridge tests open. `BridgeTestBase.Show` leaves each one open, so the constructor has to clear the reduced-motion followers of earlier tests. Done when a test's windows close with it and that line is gone.
- [PROJECT] A test that resolves every `[UnsafeAccessor]` in the bridge (27 in 15 files) and names the ones that fail. Today an Avalonia upgrade that renames a member shows up as a `MissingMethodException` or `MissingFieldException` in whichever test or app first reaches it.
- [PROJECT] Leak tests (`WeakReference`, as `ConnectorTests` has) for what holds handlers on a window or a static, and has none: `Draggable`, `Transformable`, `Reorder`, `Follow`, `AnimatedText`, `ShaderCanvas`, `Modal`, `MorphSurface`, `LottieView`, `Ripple` and the DevTools panel. Done when each is collected after its control is removed.
- [PROJECT] Property-style tests with seeded random input for the string parsers beyond eases (colors, positions, relative values, codecs), for NaN, infinite and negative times and values, and for playback calls made from inside callbacks. Done when each group runs in the core suite with its seed in the failure message.
- [PROJECT] A stress test in which scenes and shader canvases attach, post, animate and detach from the UI thread while the render thread draws; the headless tests drive both from one thread. Done when it runs for a second in the bridge suite without an exception or a hang.

## Tempo findings

Friction found while building the Tempo sample (`samples/Tempo/Tempo/`): first the calls that have no XAML spelling, then what Semi.Avalonia's templates exposed that Fluent's do not, then the rest.

- [CORE-TIMELINE] A timeline has no XAML spelling, so Tempo's intro (`Motion/TempoIntro.cs`) lays out its `TempoMotion` steps on a `Timeline` in code and `IntroView` starts it from `OnAttachedToVisualTree`.
- [BRIDGE-CONTENTSIZE] A content size host lays its sole child out at the final size and only clips it, so a `Button` whose theme draws its background on the template's presenter (Semi's) shows the new width's fill at once while the host eases; Tempo's start/pause pill moves the accent onto a `Border` host around a transparent button. Nothing says which part of a control eases.
- [BRIDGE-SELECTION] `Selection.Indicator` draws behind the items but leaves the theme's own `:pointerover`/`:selected` item backgrounds, so on Semi (as on Fluent) the app clears them itself (Tempo's `TaskRow`, `Segment` and `Chip` themes).
- [BRIDGE-FOLLOW] A row that transfers to another list (open → Done, `Animate.ItemGroup`) gets a new container there, so a `Follow` on it never shows its change: the new row's first value snaps (BRIDGE-FOLLOW-008). Tempo holds the move for `MainViewModel.DoneMoveDelay` so the strike line draws first.
- [BRIDGE-SPLITFLAP] A `SplitFlap` steps only forward through `Charset` (a non-goal), so a countdown on the default charset wraps each falling digit through the letters (9 to 8 is 36 steps, over 2 s at 60 ms, longer than the second it shows); Tempo's countdown needed `Charset="9876543210"` (which leaves ':' outside the charset to take one step) until it moved to `MorphGlyphs`.
- [BRIDGE-PRESENCE] Content that arrives with a page under a Presto transition classifies as `Initial` (BRIDGE-PRESENCE-009), so the proposal's `Presence.Enter` on the stats bars would never play; Tempo uses `Arrive`. Arrivals batch under their nearest `Panel` (BRIDGE-PRESENCE-020), so a bar's item template must hold no `Panel` of its own or every bar staggers at index 0, and the day labels go in a second `ItemsControl`.
- [BRIDGE-FOLLOW] There is no XAML spelling for a shape slice that eases between two start–end pairs: `Follow.Draw` follows only `0 p`, and `Animate.OnChanged` reverts its `Draw` tween on completion, which restores the full stroke. Tempo's time-by-tag donut stacks full circles, each following its cumulative share from the top under the ones after it.
- [BRIDGE-PAGES] A `Carousel` hides the pages it is not showing instead of detaching them, so nothing inside a page is classified again on return and its `Presence` arrivals never replay; Tempo swaps Focus and Stats in a `TransitioningContentControl` over a view-model `CurrentPage`, which rebuilds each view per swap.
- [BRIDGE-PAGES] A page host builds every page from a template, so a page that must reuse a live control (Tempo's compact Tasks page and the wide column share one `TasksView`, so the list's state is never doubled) needs a code-only `FuncDataTemplate` that adopts the control, and a move back to its column posted after the outgoing page detaches, since the exit still holds it (`ShellView.TasksPage`); nothing hosts an existing element as a page.
- [BRIDGE-SHAPES] `CreateMotionPath(Shape)` reads the shape's rendered geometry, so a builder that rides a path cannot be a `static readonly` value or come from XAML; Tempo's tick dot uses a `TempoMotion.IntroTick(Shape)` method that the intro timeline calls once the view is attached.
- [BRIDGE-SWIPE] Where a touch or pen long press's context request comes from on Windows (Avalonia's holding gesture or the OS press-and-hold) was not pinned down: raising `Holding` alone raises no request in a headless test. Swipe now leaves any context request during or just after a touch alone (BRIDGE-SWIPE), which cured Tempo's rows opening on their actions when held, but the source is still unverified.
- [SAMPLE] Tempo's page host is unclipped so the page scrollbars can sit in the window gutter (`edge-scroll`), which lets the page swap's slide draw a few DIPs past the card edges mid-transition; clipping to the card plus the right gutter would keep the edge scrollbar without it.
- [SAMPLE] In a short compact window the Focus page keeps the summary row's 64 DIP below the controls even when no session has finished, so the dial is smaller than it needs to be; the summary could float over the bottom instead.
- [BRIDGE-PRESENCE-EXIT] Ghosts draw in an overlay layer, above live siblings, so a leaving row overlaps the rows easing into its gap (Tempo's tag-filter swap, eased in the sample by RowExit's early fade).
- [BRIDGE-SHEET]/[BRIDGE-MODAL] A flyout, menu or drop-down opened inside a nested `VisualLayerManager` stays open on a press that a clip above the manager or a sibling drawn after it keeps away (ARCHITECTURE §4): in a `Sheet`, in a `Modal`, and for the context menu of Tempo's add box when the press lands on the title bar or the bottom bar. Accepted for now, as the presses are few and the layers fix motion drawn over every open sheet. Done when such a press closes the popup.

## Inbox findings

Friction found while building the gallery's Inbox page (`--page inbox`).

- [BRIDGE-SWIPE] When a style sets the swipe properties, as one for `ListBoxItem` would, the ghost of a dismissed row stands back in its slot instead of where the swipe left it, as the style is withdrawn before `Presence.Exit` takes its snapshot (BRIDGE-SWIPE-029). The Inbox page sets them in the item template. Done when both leave the same ghost.
- [BRIDGE-DECLLAYOUT] In a scrolled `Animate.ItemLayout` list without `Presence.ScrollAnchor`, a removal near the end clamps the offset, and Avalonia's own anchoring can shift it for a change above the view. The rows then jump by that correction and ease back, though they had not moved on screen, and the rows realized in the same pass go with them. Check it at the end of the Inbox page's list. Done when a compensated offset eases nothing.
- [BRIDGE-DECLLAYOUT] Items that change again after a layout pass, but before the job that ends the first change has run, bring their realized rows in at once instead of easing (read in the source, not reproduced).
- [PROJECT] File an Avalonia issue: a `ContainerQuery` attaches to every element below the one that declares it, matched by its styles or not, and each subscribes to the container's `WidthChanged` and `HeightChanged`, so removing one copies a handler list as long as all of them (numbers in ARCHITECTURE section 5, Inbox). Done when it is filed and GUIDE.md warns against a query above a virtualized list.

## Live orders findings

Friction found while building the gallery's Live orders page (`--page live-orders`).

- [CORE-TARGETS] There is no codec for a `System.Numerics.Quaternion`, so `GlobeScene.FlyTo` animates a number from 0 to 1 and calls `Quaternion.Slerp` in `OnUpdate`. Done when a quaternion property animates the shortest way, or the spec records it as a non-goal.
- [CORE-INERTIA] A `VelocityTracker` keeps the velocity of a pointer that has since come to rest, so `GlobeScene` keeps the time of the last move itself and drops a throw older than 90 ms. Done when the tracker can say what the velocity is at a given time, or its spec tells callers to do this.
- [BRIDGE-SCENES] A batch sent with `CompositorScene`'s `Post` must be an array nobody writes to again, so Live orders copies its stream's buffer every frame that has orders. Done when a scene can be fed from a reused buffer, or the spec records the copy as the way.
- [CORE-TIMER] After a `Restart` or a backward seek a timer's `DeltaTime` is negative for one update (read in the source, not reproduced), so whatever steps by it jumps back. Done when that update reads 0, or CORE-TIMER-078 records it with a test.

## Canvas findings

Friction found while building the gallery's Canvas page (`--page canvas`).

- [BRIDGE-TRANSFORMABLE] `FlyTo` frames `from` with the margin of its destination, so a tour whose stops want different margins jumps at each hold, and Canvas gives all five the same. Done when a flight can name the margin it starts with, or GUIDE.md says that a tour has one.
- [BRIDGE-TRANSFORMABLE] Nothing reports every takeover: `OnGrab` leaves out the wheel and the trackpad, and between two flights of a tour there is no handle to await, so Canvas also listens for the wheel and the magnify gesture. Done when one callback covers whatever the user moves the view with, or the spec records why not.
- [BRIDGE-TRANSFORMABLE] There is no reading of what the container shows, in the target's coordinates, and no pan to a point of the content: Canvas works out the first with `TransformToVisual`, and its minimap turns a point into a translation for `PanTo`. Done when both are public, or the spec leaves them to the app.

## Pipeline findings

Friction found while building the gallery's Pipeline page (`--page pipeline`).

- [BRIDGE-DRAGGABLE] A draggable clamps to its container again when the target or the container changes size (BRIDGE-DRAGGABLE-024), but not when layout gives the target another slot, so a job dragged to the edge can leave the stage as a job is added, and Pipeline calls `Refresh` on each after the layout pass. Done when a new slot clamps as a new size does, or the spec says that the app refreshes.

## Island findings

Friction found while building the gallery's Island page (`--page island`).

- [BRIDGE-MORPH] Nothing picks a template by a state's name: a `ContentTemplate` changed beside `Content` goes to whichever content is shown as it is set, and templates by data type need a type per state, so Island builds its keyed templates itself (`IslandPage.Become`). Done when a surface takes a content with its template in one step, or GUIDE.md shows this way.
- [BRIDGE-MORPH] A content that leaves takes no hits but can still be reached with Tab until it has faded (read in the source, not reproduced), and the focus inside it is lost with it, so Island moves the focus itself. Done when a leaving content is out of the tab order, and GUIDE.md says that the app moves the focus.

## Glass findings

Friction found while building the gallery's Glass page (`--page glass`).

- [BRIDGE-MARQUEE] The mirror of a control content can be drawn too low once the content has partly scrolled out: on Desktop a vertical `Marquee` around a `UniformGrid` of three rows of photos left a gap one row high between the content and its copy, while the layout and the period were right. The cause was not found, and headless at `Speed` 0 the copy is right. Glass gives its wall as data with a template, whose copies are real elements. Done when the gap is reproduced in a test and fixed, or the spec records it.

## Shader samples findings

Friction found while building the gallery's shader pages (Shaders, Shader lab, Aurora) and the shader cards of Foil cards, Photo viewer and Liquid.

- [BRIDGE-SHADERS] A program Skia accepts when it is built can still fail in the GPU backend: Lantern lake's `lake.sksl` named a local `patch`, a reserved word in the GPU shading language, so on Desktop the canvas drew its fallback `Background` with no error anywhere while every headless test (CPU raster) passed. Done when a GPU-side rejection is reported (a log line or an event naming the program and the driver's message), and the warm-up or a debug check surfaces it before the first visible draw.
- [BRIDGE-SHINE] A `Shine` with `Blend="Screen"` whose foil is shaped by an `OpacityMask` rather than `Data` draws as `Normal`: on Foil cards the Lumen Moth's foil was unchanged by the blend (largest pixel difference 3, against 44–167 on the other cards), as the mask's layer holds nothing beneath to blend with (BRIDGE-BACKENDS edge cases). Done when a masked shine blends with the art under it, or BRIDGE-SHINE records the limit and Foil cards shapes that foil by `Data`.
- [BRIDGE-SHADERS] `ShaderProgram` exposes no list of its child shaders (`Children`, `IsSource` and `IsTransition` are internal), so the Shader lab cannot tell a source program from a generator or a transition and draws each on the host its preset names. Done when the children, or the program's role, are public.
- [BRIDGE-SHADERS] A compile error is a `FormatException` whose message is Skia's text, so the Shader lab finds the line it names with a regex over `error: <line>: <message>`. Done when the exception carries each error's line and message, or the spec pins the text's form.
- [BRIDGE-SHADERS] The indexer reads only numbers: reading a `float2` or color uniform takes `Presto.Get(effect, name)` and a cast, and checking that a program declares one takes a `ShaderUniform` built to compare against `Uniforms` (the Shader lab's controls, its value carry-over and Copy as C#; the Photo viewer's `origin`). Done when an effect has typed reads and a lookup by name.
- [BRIDGE-SHADERS] A `ShaderProgram` does not keep the `Uri` it was loaded from, so `ShaderPreset` carries the asset path beside its program, and each source `CodePanel` of Shaders, Aurora, Foil cards and Liquid has its path typed into its `Header` in XAML. Done when a loaded program exposes its source `Uri`.
- [BRIDGE-SHADERS] Only a `ShaderCanvas` supplies `time`, so a source effect on a `FilteredImage` or `Distort` animates it on the UI thread: the Shader lab and Liquid's heat haze loop it from 0 to 60 s, which jumps back at the end of each loop. Done when those hosts supply `time` as the canvas does, or the spec records why not.
- [BRIDGE-IMAGE] A `FilteredImage` that transitions to no image measures to zero at once (BRIDGE-IMAGE-002), so the outgoing image draws nothing, though the spec's edge cases say it fades, wipes or dissolves away over an empty incoming one. The Photo viewer's delete burns into the neighboring photo instead of to transparent. Done when a transition to no image keeps the outgoing image's size until it ends.
- [BRIDGE-IMAGE] An `ImageTransition` has no reduced form of its kind: under `ReducedMotion` a `Shader` transition plays in full, and a `WhenReduced` in its `Builder` can change only the timing, so the Photo viewer swaps in `Crossfade` itself. Done when a transition can name its reduced kind, or the spec decides that a `Shader` transition crossfades under reduced motion.
- [BRIDGE-IMAGE] During a transition a `FilteredImage` sizes itself by the incoming image, so an outgoing image of another aspect is drawn shrunk into that box, with smeared edges under `Clamp`; the Photo viewer's effects use `Decal` so the carousel shows where the old photo does not reach. Done when the outgoing image keeps its own size and placement until the transition ends, or the spec decides the box and names `Decal` as the remedy.
- [BRIDGE-FOLLOW] `PrestoAvalonia.PointerValue` cannot be given a starting value, so Aurora's glow rests at 0,0 until the pointer enters, and since its sources stop on detach and never resume (BRIDGE-FOLLOW-053), `AuroraPage` rebuilds and re-follows them in `OnAttached`. Done when a pointer value takes an initial value and a page can keep one across a reattach without rebuilding it.
- [BRIDGE-PAGES] A `Carousel` or `TransitioningContentControl` takes an `IPageTransition`, which cannot run a shader program, so the Photo viewer plays its transitions on a `FilteredImage` laid over the carousel and clears it afterwards. Done when a page transition can play a transition program, or this is recorded as a non-goal.

## Per-spec open items

Each spec's Open items section lists its untested requirements and other loose ends; these specs have some.

- [BRIDGE-THREAD](specs/avalonia-bridge/animation-thread.md): 0 untested requirements, plus a compositor animation reading as finished before its first start and the manual-only compositor affinity (069).
- [BRIDGE-CONTENTSIZE](specs/avalonia-bridge/content-size.md): 0 untested requirements, plus a height change landing at once when it shares a layout pass with a stretched-axis change.
- [BRIDGE-DISTORT](specs/avalonia-bridge/distort.md): 0 untested requirements, plus a brush changed in place in the child not reaching an active effect's snapshot and `Turbulence` fraying display text.
- [BRIDGE-DRAGGABLE](specs/avalonia-bridge/draggable.md): 0 untested requirements, plus the release's reduced-motion behavior.
- [BRIDGE-GESTURES](specs/avalonia-bridge/gesture-arbitration.md): the by-hand touch and pen checks on Tempo and the Gestures page.
- [BRIDGE-GLYPHS](specs/avalonia-bridge/glyph-outlines.md): 0 untested requirements, plus the missing-glyph case of BRIDGE-GLYPHS-004.
- [BRIDGE-IMAGE](specs/avalonia-bridge/image-effects.md): 0 untested requirements, plus `Seed` 0 and 1 drawing the same dissolve (BRIDGE-IMAGE-027).
- [BRIDGE-INIT](specs/avalonia-bridge/initialization.md): 0 untested requirements, plus `UsePresto` (009) and the lifetime-based `TopLevel` choice (012), which the headless platform cannot reach.
- [BRIDGE-MARKUP](specs/avalonia-bridge/markup-extensions.md): 0 untested requirements, plus no XAML way to set `Lift`'s distance or `Glow`'s color.
- [BRIDGE-MOTION](specs/avalonia-bridge/motion-states.md): 0 untested requirements, plus half of 026 (hover listened for only while a `When` names `:pointerover`).
- [BRIDGE-TOKENS](specs/avalonia-bridge/motion-tokens.md): 0 untested requirements, plus `Reduced`'s page tokens not yet watched on Desktop.
- [BRIDGE-PARALLAX](specs/avalonia-bridge/parallax.md): 0 untested requirements, plus the by-hand touchpad check.
- [BRIDGE-PARTICLES](specs/avalonia-bridge/particles.md): 0 untested requirements, plus the unmeasured 1 000 cap on Android and iOS and single-color formations.
- [BRIDGE-PRESENCE-EXIT](specs/avalonia-bridge/presence-exit.md): 0 untested requirements, plus the no-overlay-layer half of 022 and an exit that does not autoplay, whose ghost the compositor dismisses at once.
- [BRIDGE-REVEAL](specs/avalonia-bridge/presence-reveal.md): 0 untested requirements, plus a touchpad fling of the Activity feed.
- [BRIDGE-PRESENCE](specs/avalonia-bridge/presence.md): 0 untested requirements, plus the initialize-first half of 019.
- [BRIDGE-RIPPLE](specs/avalonia-bridge/press-ripple.md): 0 untested requirements, plus a truly missing accent resource (023).
- [BRIDGE-SUBMIT](specs/avalonia-bridge/progress-and-submit.md): 1 untested requirement (027, which no public path reaches).
- [BRIDGE-TARGETS](specs/avalonia-bridge/property-resolution.md): 1 untested requirement (027, the params constructors initializing the bridge), plus 014's masked write under a completed animation, and the centered edge-gap check at fractional scalings, which `LayoutSizeSnapTests` covers only at 1.
- [BRIDGE-RECIPES](specs/avalonia-bridge/recipes.md): 0 untested requirements, plus `MorphText`'s fixed shard count.
- [BRIDGE-REDUCED](specs/avalonia-bridge/reduced-motion.md): 0 untested requirements, plus the window-activation and browser-change refreshes, checked only by hand.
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
- [CORE-COMPOSITION](specs/core/composition.md): 0 untested requirements.
- [CORE-INERTIA](specs/core/inertia.md): 0 untested requirements, plus the object form `TweenParams { To = new Inertia(…) }`.
- [CORE-MOTIONVALUE](specs/core/motion-values.md): 0 untested requirements, plus no core test for `FollowSpring`/`SpringTarget` or `Set` throwing on `ProgressValue`/`ValueOf`.
- [CORE-PRESTO](specs/core/presto.md): 2 untested requirements (016, `Set` throwing on a bare `TweenParams` value; 047, unobservable in-process).
- [CORE-SCRAMBLE](specs/core/scramble.md): 1 untested requirement (015: an unseeded scramble takes the seed counter, not the shared generator).
- [CORE-SPRING](specs/core/spring.md): 1 untested requirement (014, a clamp the parameter clamps keep out of reach).
- [CORE-STAGGER](specs/core/stagger.md): 0 untested requirements, plus a fractional `Use` index.
- [CORE-TARGETS](specs/core/targets.md): 0 untested requirements, plus no core test for `IReconcilingValueCodec`.
- [CORE-THREADING](specs/core/threading.md): 1 untested requirement (027, Release-only).
- [DEVTOOLS-OVERLAY](specs/devtools/overlay.md): 1 untested requirement (008, `UsePrestoDevTools`).
- [LOTTIE-PLAYBACK](specs/lottie/lottie.md): 1 untested requirement (071, AOT probe only), plus reduced motion for `Play`/`PlaySegment`, a view that is blank in a `VisualBrush` during render-thread playback and DevTools freeze and dilation.
