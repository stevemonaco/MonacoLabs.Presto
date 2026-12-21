# Compositor skeletons

## Why

A thin client spends much of its time waiting on its API, and the skeleton is what users look at while it waits. Presto's only skeleton is `Loading.Shimmer`, a `MaskSweep` loop, and it is UI-thread only: the compositor cannot animate `OpacityMask` (BRIDGE-THREAD-065, Loading's remarks, the guide's recipe table). So a skeleton stops exactly when it matters most. When the response lands, the UI thread deserializes it, builds view models and lays out the new content, and every bone on screen freezes mid-sweep for that time. On Android and in a debug build that can take hundreds of milliseconds.

There are other problems too:

- **Each bone sweeps on its own.** `Shimmer` is per element and phased by when each one attached. A page of bones flickers out of step instead of showing one light passing over the layout. Storefront and Activity feed both show this.
- **No sample shows the whole load-in.** Storefront fades a grid of identical bones into a catalog in one step. Nothing in the gallery shows the common case: several concurrent requests that finish out of order, each section swapping in as its own data lands, with no layout jump.

## What

**A sheen the compositor can run.** `Loading.Sheen(...)` (and `Recipes.Sheen`, `{presto:Sheen}`) sweeps a soft highlight band across a bone by animating the `StartPoint` and `EndPoint` of a `LinearGradientBrush` on its `Background` (or a shape's `Fill`). The brush has three stops (base, highlight, base) and `Pad` spread, so everything outside the band shows the base color. The compositor already carries a linear gradient's points and stops (BRIDGE-THREAD-062/063), so the recipe passes `CanAnimateOnCompositor` and keeps sweeping through a blocked UI thread wherever the render loop has its own thread. The base color is the bone's own solid brush. The highlight defaults to that color raised in OKLCH lightness, so one recipe works on both light and dark bones. Reduced: the same slow opacity pulse as every `Loading` recipe, which also fits the compositor.

```csharp
bone.Animate(Recipes.Sheen(), AnimationThread.PreferCompositor);
```

**A skeleton span that keeps every bone in phase.** `Skeleton` is a static class of attached properties:

- `Skeleton.IsActive` on a container: while true, the container is a span and sweeps its bones.
- `Skeleton.IsBone` on each bone. A style setter can apply it to a whole class of bones.
- An optional `Skeleton.Highlight` color.

A span runs one sheen over all its bones together. Each bone's gradient points are in absolute units and offset by the bone's position in the span, so one band crosses the whole layout at one speed and at one angle. Bones that arrive later, such as realized items, a section that appears, or a template applied late, join the sweep in phase. So does a span that changes size. Setting `IsActive` to false, or detaching the span, reverts every bone to its own brush.

```xml
<Style Selector="Border.bone">
  <Setter Property="presto:Skeleton.IsBone" Value="True" />
</Style>

<StackPanel presto:Skeleton.IsActive="{Binding Profile.IsLoading}">
  <Border Classes="bone" Width="48" Height="48" CornerRadius="24" />
  <Border Classes="bone" Width="180" Height="14" />
</StackPanel>
```

**A Load-in showcase page.** An account overview served by a simulated API. The page issues five concurrent requests (profile, KPIs, a revenue chart, recent orders, team) through a `FakeApi` with seeded, jittered latency per endpoint. Each section shows a skeleton shaped like its content until its own response lands, then swaps in:

- **Network presets:** Fast (~150 ms), Typical (400–1400 ms) and Slow 3G (2–4 s), plus Flaky, where one request fails once and its section shows an inline retry.
- **A request strip** at the bottom lists each call as `GET /api/orders` with a pending chip that turns into `200 · 912 ms`, so the concurrency is visible.
- **Heavy parse** blocks the UI thread for 400 ms as each response arrives, as JSON deserialization on a slow device would. The sheens on the sections still waiting keep moving. A Freeze 2 s button does the same on demand, like the other compositor pages.
- **Reload** fades the content out and brings the skeletons back.

The pop-in is calm, with no overshoot and no springs that bounce:

- Bones are sized like the content, so nothing jumps. Where the real content differs in height (fewer orders than placeholder rows), the section eases to its new height with `Animate.ContentSize`.
- When a section's data lands, its bones fade out over `Short`. Its content fades in and rises 6 DIP from a scale of 0.98, over about 320 ms with `OutCubic`, staggered top to bottom by `StaggerStep`. All of this runs on the compositor through `Presence.EnterOnShow` and `ExitOnHide` with `PreferCompositor`.
- KPI values count up from zero over `Long` with `OutQuint`. Chart bars grow from the baseline (`ScaleY`, bottom pivot, 25 ms stagger) on the compositor. The avatar fades in from its circular bone.
- Under reduced motion, bones pulse, and each section crossfades in with no rise, no scale and no count.

What does not change: `Shimmer` stays as the UI-thread mask sweep for content that is not a solid bone, such as text or images being revealed. Storefront and Activity feed keep it, except as task 6 says. There is still no skeleton-to-content presenter control; see Decisions.

## Decisions

- **The sweep moves a gradient's points; it does not mask or translate a child.** Reason: a linear gradient's `StartPoint`/`EndPoint` already compile to exact two-key-frame composition tracks (BRIDGE-THREAD-016/063). This needs no extra visual per bone and works on any `Border`, `Panel` or `Shape` with a solid fill. Rejected: a translated highlight child clipped by the bone, which needs a template part per bone and relies on rounded-corner clipping of children. Rejected: an `OpacityMask` on the compositor, which Avalonia does not offer. Rejected: a `CompositorScene` drawing every bone, which separates the bones from layout and allocates a brush per frame.
- **The span owns one sweep, rebuilt at its current phase.** When a bone joins or leaves, or the span's size changes, the span builds a fresh paused animation over its current bones, seeks it to where the old one stood within the period (BRIDGE-THREAD-034) and plays it. Rebuilds are coalesced to one per frame. Reason: phase comes from one mirror, not from attach times, so bones that arrive late cannot drift. Rejected: phasing each bone's own sheen with a per-target delay. A bone one frame late waits a whole period, and resizes go stale.
- **The rest between passes is part of the travel.** The band runs on past the span's far edge by a third of the span's width before the next pass, instead of using `LoopDelay`. Reason: it keeps the animation to one plain tween per point, the shape that compiles exactly. Rejected: `LoopDelay`, which would add a requirement on the compositor path only to make a pause.
- **The highlight is the base color raised in OKLCH lightness** (+0.06, clamped, unless `Skeleton.Highlight` or the recipe's `highlight` is given). Reason: skeleton bones are a step off their background on either theme, and lightening them reads correctly on both. A perceptual space keeps the step even across hues. Rejected: a white overlay at fixed alpha, which one brush cannot express and which washes out light bones.
- **A bone whose fill is not a solid color takes the span's highlight over a neutral base.** Reason: a gradient or image bone is a styling slip, not a reason to throw from an attached property mid-layout. Rejected: throwing, which a style setter turns into a crash at template time.
- **No skeleton-to-content presenter.** The swap is `Presence.ExitOnHide` on the skeleton and `Presence.EnterOnShow` on the content, both bound to one flag, and the sample shows it in XAML. Reason: the backlog already judged an `IsLoading` presenter low value, and a presenter would have to choose a choreography that apps want to own. That backlog line stays open.
- **A color track that never changes compiles to one key frame.** BRIDGE-THREAD-064 samples a brush's color tracks at 100 segments per iteration, so `Sheen`'s three constant stops would cost about 90 sampled tracks for 30 bones on every rebuild. Reason: a constant track has nothing to sample, and the change applies to every brush animation, not only to skeletons. Rejected: accepting the cost for this one use. Rejected: dropping constant stops from the composition brush, which would break the one-stop-per-reconciled-stop rule (BRIDGE-THREAD-066).
- **The recipe is called `Sheen`, despite the `Shine` control.** Reason: `Sweep` reads like `MaskSweep`, which is the other technique and the one `Sheen` replaces for bones. The two names describe different things: `Shine` is a control that draws a glint, and `Sheen` is a loading recipe.
- **`Skeleton` is a new spec, BRIDGE-SKELETON; the recipe stays in BRIDGE-RECIPES.** Reason: the span is lifecycle and phase machinery with its own tests, while `Sheen` is a builder like the other `Loading` recipes.

## Spec changes

**BRIDGE-SKELETON** (new, `docs/specs/avalonia-bridge/skeleton.md`; types `Skeleton`; depends BRIDGE-RECIPES, BRIDGE-THREAD, BRIDGE-REDUCED, CORE-COLORS)
- Added: while a control's `Skeleton.IsActive` is true and it is attached, every attached descendant with `Skeleton.IsBone` true, and no nearer active span, shall sweep under one animation. The animation is the `Sheen` builder with each bone's gradient points offset by the bone's position relative to the span, on `PreferCompositor`.
- Added: a bone shall animate `Fill` when it is a `Shape`, otherwise `Background`. One animation per property kind, all at one phase.
- Added: when a bone joins or leaves a running span, or the span's size changes, the span shall rebuild its animation at most once per frame and continue from the same position within the period.
- Added: when `IsActive` becomes false or the span detaches, every bone shall revert to its own brush (BRIDGE-THREAD-044), and a bone that leaves a span shall revert alone.
- Added: nested spans: a bone belongs to its nearest active span.
- Added: `Skeleton.Highlight`, when set, shall be the highlight color; otherwise the highlight is each bone's base raised by 0.06 in OKLCH lightness, clamped to the gamut.
- Added: a bone whose fill is not a `SolidColorBrush` shall sweep from a neutral base, and the span shall log a warning once per bone in Avalonia's `Animations` area.
- Added: while `ReducedMotion` is set, the span shall play the `Loading` reduced form on all its bones, in phase.
- Added: a span whose sweep runs on the compositor shall keep sweeping while the UI thread is blocked, where the render loop has its own thread (manual check, as BRIDGE-THREAD).

**BRIDGE-RECIPES**
- Added: `Loading.Sheen(highlight, band, angle, duration, delay, ease, stagger)` shall animate the element's `Background` (or a shape's `Fill`) through a three-stop `Pad` linear gradient (base, highlight, base) in absolute units. Its band, `band` DIPs wide (default 2 × `Distance`, which is 160), is tilted by `angle` (default 20°) and travels from fully left of the element to a third of its width past its right edge each iteration.
- -025 unchanged: `Sheen` loops with `InOutSine` over twice `Long`.
- -028 extended: `Sheen` shall pass `CanAnimateOnCompositor`.
- -030 unchanged: it already gives every `Loading` recipe the reduced opacity pulse, `Sheen` included.

**BRIDGE-MARKUP**
- Added: `{presto:Sheen}` shall provide `Sheen` and has no exit form (-006 list extended).

**BRIDGE-THREAD**
- -064 changed: a brush's color tracks (solid `Color` and each stop's `Color`) shall be sampled from the mirror at 100 linear segments per iteration even when they come from a single plain tween, except that a track whose color is the same at its start, at its end and at every keyframe shall compile to a single key frame holding that color.

## Tasks

1. **Constant color tracks (BRIDGE-THREAD-064).** First measure, in `BridgeAllocationTests`, the compile cost of a 30-bone sheen with its constant stops sampled. Then compile a constant track to one key frame and measure again. Tests: a gradient run whose stop colors never change compiles one key frame per stop color and still draws them; a track that changes only at a middle keyframe is still sampled; the existing -064 tests pass unchanged.
2. **`Loading.Sheen` and `Recipes.Sheen`.** Tests: the builder passes `CanAnimateOnCompositor`; on the UI thread and on the compositor, the band is at the left edge at 0, centered at the iteration's midpoint (InOutSine), and past the right edge at the end; base and highlight colors come from the bone's solid brush or `highlight`; a shape animates `Fill`; reduced plays the opacity pulse; revert restores the bone's own brush.
3. **`{presto:Sheen}`.** Tests: provides `Sheen`; the exit form throws (BRIDGE-MARKUP-006).
4. **`Skeleton` span.** Tests: one animation covers every bone in the span and none outside it; gradient offsets follow bone positions under a translated, scaled parent; a bone added mid-sweep joins at the span's phase (same band position in span coordinates as its neighbors); a resize rebuilds once per frame and keeps the phase; two bones joining in one frame cause one rebuild; `IsActive` false and detach revert every bone; a removed bone reverts alone; nested spans; a gradient bone warns once and sweeps from neutral; reduced motion pulses in phase; `Highlight` overrides the derived color.
5. **AOT probe.** Add a `Skeleton` span case to `MonacoLabs.Presto.AotProbe` (attached properties and the compositor sheen, no reflection).
6. **Load-in page** (`Showcase/Pages/LoadInPage`, view model, `FakeApi`, slug `load-in`). `FakeApi` takes an injectable delay function, so tests run with zero latency or a manual gate. Tests (`LoadInPageTests`): every section shows bones and an active span before its gate opens and content after; responses released out of order swap only their own sections; Flaky's failed section shows retry, and retry loads it; Reload brings the skeletons back; reduced motion crossfades only; detaching the page reverts everything and cancels pending requests; the page is listed by `--list-pages`.
7. **Existing pages.** Activity feed's paging skeleton moves to a `Skeleton` span, which exercises late-joining bones under virtualization. Storefront keeps `Shimmer` and gains a note in its description contrasting the two.
8. **Visual checks on Desktop** (`--page load-in`): on Typical, the band crosses all sections as one light, with no step between neighboring bones; Heavy parse and Freeze 2 s leave waiting sections sweeping while the UI thread stalls; the pop-in shows no layout jump and no overshoot; light and dark themes both read; `--motion reduced`. DevTools screenshots are fine. Then a NativeAOT gallery publish with `aot-smoke.ps1`.
9. **Docs.** GUIDE: a "Skeletons" section after Loading (span, bones, the swap with Presence, why the compositor matters here); `Sheen` row in the recipe table (compositor: yes); the compositor section's `OpacityMask` sentence points to `Sheen` for skeletons. `llms.txt`, avalonia-bridge `index.md`, `PublicAPI.Unshipped.txt`, CHANGELOG.

## Open questions

None.
