# Reduced motion in XAML, and marquees that keep scrolling

## Why

An app can *set* the reduced-motion preference from XAML (`Motion.Preference`), but cannot *read* it there. The only signal is the `Engine.ReducedMotionChanged` event, so a view that should show something else under reduced motion, rather than the same thing animated differently, needs code-behind that subscribes, unsubscribes on detach and reads the flag once at the start. The gallery's train window does exactly that.

`Marquee` is the control that needs it most. Under reduced motion it stands still and clips what overflows (BRIDGE-MARQUEE-027), so a long track title or a ticker cannot be read at all. The people who asked for less motion get less content. The backlog already settles the direction: a marquee should scroll regardless, and an app that wants a still form swaps one in, which needs the bindable signal.

The third problem is on the same control. A marquee scrolled out of view goes on ticking, so the engine never idles, on a page where nothing moves. The train window works around this too, setting `IsPaused` from `EffectiveViewportChanged`, and so gives up `IsPaused` as the user's own setting.

## What

**A bindable signal.** `{presto:ReducedMotion}` is a one-way `bool` binding that is true while the main engine asks for reduced motion and follows every change. `Invert` flips it. It works on a control, in templates and in style setters:

```xml
<presto:Marquee IsVisible="{presto:ReducedMotion Invert=True}" Content="{Binding TrackTitle}" />
<ScrollViewer IsVisible="{presto:ReducedMotion}" HorizontalScrollBarVisibility="Auto">
    <TextBlock Text="{Binding TrackTitle}" />
</ScrollViewer>
```

From code, `PrestoAvalonia.ReducedMotionBinding(invert)` returns the same binding.

**A marquee scrolls under reduced motion.** It ignores the flag. Pausing stays as it is: hover, keyboard focus and `IsPaused` ease it to a stop.

**A marquee out of view stops.** While it is outside the viewport of a scroller above it, or not effectively visible, it runs no timer. Back in view, it goes on from the phase it had, at speed. `IsPaused` is not touched.

What does not change: every other control and recipe keeps its reduced form, and an app that never sets the flag sees no difference except the idle engine.

## Decisions

- **A marquee ignores reduced motion.** This reverses "Reduced motion is static, not slower" and BRIDGE-MARQUEE-027. Reason: a marquee's motion is how its content is read, so removing the motion removes the content. A slow, steady scroll that can be paused also meets WCAG 2.2.2. Only the app knows whether its marquee is a decoration, which should stop, or a label, which should be readable another way. Rejected: keeping the static form for `Mode="Always"` only, since a ticker of data content is also `Always`; an ellipsis form, which still hides the rest; a `WhenReduced` property on the marquee, which the binding makes unnecessary.
- **A markup extension that returns a binding.** Reason: it reads as what it means at the place it is used, and needs no name in the visual tree. Rejected: a pseudo-class on the `TopLevel`, since it covers styles only and Presto does not own the window; an inherited attached property, which every control would carry for a value that is app-wide; an `x:Static` observable, which exposes a type nobody else needs.
- **It is true under `ReduceAll` as well.** Reason: an app that turns off all motion wants the still form too. `ReducedMotionChanged` already reports both flags.
- **It follows `Presto.Engine`.** Reason: `Motion.Preference` governs that engine ("The preference governs `Presto.Engine`, not `Engine.Current`"), and the two should agree wherever the XAML is loaded.
- **The bridge keeps one subscription, and views are held weakly.** Reason: the engine outlives every view, the concern behind "The bridge holds one subscription per engine". Many bindings share one source, which is only subscribed while something is bound.
- **The marquee uses `Parallax`' test for "in view".** Reason: BRIDGE-PARALLAX-026 already defines it, including a box that is drawn away from its slot, and two definitions would disagree on the same page. Rejected: `EffectiveViewportChanged`, which the sample uses and which ignores render transforms.
- **It resumes at speed.** Reason: easing up is for a pause the viewer sees ending. A marquee coming into view should already be moving, as on its first attach (BRIDGE-MARQUEE-032).
- **Core enums keep needing no `presto:` prefix, and the guide says how.** The backlog notes that `MotionPreference` does not resolve under `presto:`. Avalonia maps a prefix only to namespaces of the assembly that declares the mapping, and the core must not reference Avalonia, so the core cannot declare one. A plain attribute value (`presto:Motion.Preference="System"`) works today; only `x:Static` needs `xmlns:core="using:MonacoLabs.Presto"`. Rejected: moving the enum to the bridge, a breaking change to save one line of XAML.

## Spec changes

**BRIDGE-REDUCED**
- Added: `{presto:ReducedMotion}` and `PrestoAvalonia.ReducedMotionBinding` shall give a one-way binding whose value is whether `ReducedMotion` or `ReduceAll` is set on `Presto.Engine`'s own defaults, negated with `Invert`, at once and after each `ReducedMotionChanged`.
- Added: a bound element shall not be kept alive by the engine, and the bridge shall hold no subscription for the binding while nothing is bound.
- -028: `Marquee` leaves the examples, and an exception is stated for a control whose motion is what makes its content readable, naming BRIDGE-MARQUEE.
- Decision "Every feature states its reduced form" is kept: the marquee's is "not affected", with its reason.
- New type owned: `ReducedMotionExtension`. The spec's `types` is no longer empty.

**BRIDGE-MARQUEE**
- ~~-027~~ struck: reversed, see the Decision above.
- Added: the marquee shall scroll the same whether or not `ReducedMotion` or `ReduceAll` is set.
- Added: while it is out of view (BRIDGE-PARALLAX-026) or not effectively visible, the marquee shall run no timer and no speed animation; when it is back, it shall go on from the phase it had at the speed it should show, and never write `IsPaused`.
- Purpose, Edge cases and Reduced motion sections lose the static form. -016, -024 and -025 are unchanged.
- `depends` gains BRIDGE-PARALLAX in place of CORE-REDUCED.

## Tasks

1. **The binding.** Tests: the first value and each change, for both flags; `Invert`; on a control, in a data template and in a style setter shared by two controls; from compiled XAML; a collected view is not kept alive; the subscription goes when the last binding does; a scope's own defaults do not change it.
2. **The marquee ignores the flag.** Remove `CheckReducedMotion`. Tests: it scrolls with copies under each flag; flipping a flag mid-scroll changes neither phase nor speed; `UnderReducedMotionTheMarqueeRestsAtZeroWithNoCopies` and its page test are replaced.
3. **Out of view.** Tests: scrolled out, the engine stops requesting frames; back, the phase continues without a jump and at speed; a marquee hidden by an ancestor does the same; one drawn into view by a render transform keeps scrolling; `IsPaused` set by the app survives leaving and returning; a speed change made out of view shows on return without an ease.
4. **AOT probe.** Add `{presto:ReducedMotion}` in compiled XAML.
5. **Samples.** The Marquee page shows the swap, with the still form in a `ScrollViewer`. The train window loses its `EffectiveViewportChanged` handler and its event subscription. It is a picture, not text, so it still stands under reduced motion, through a binding on `IsPaused`. Visual check on Desktop with `--page marquee` and `--page parallax`, with `--motion full` and `reduced`, flipping the setting while the pages are open.
6. **Docs.** GUIDE: *Reduced motion* gains the binding and the `x:Static` note; *Marquee* replaces its reduced sentence with the swap; the Framer Motion row for `useReducedMotion()` names the binding. `PublicAPI.Unshipped.txt`, `llms.txt`. CHANGELOG under Changed, with the swap, since a marquee that used to stand still now moves.

Resolves both [BRIDGE-MARQUEE] candidate features and the [BRIDGE-REDUCED] `MotionPreference` prefix item in the backlog.

## Open questions

None.
