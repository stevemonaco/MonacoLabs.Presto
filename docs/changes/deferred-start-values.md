# Deferred start values (`ImmediateRender`)

## Why

An animation writes its start values when it is created, even when it has a delay. `Presto.Animate` calls `Init`, which calls `Reset`, which forces a render at time 0 (`Timer.Reset`, ported from upstream `timer.reset()` with `tickModes.FORCE`). So `Opacity(from: 1, to: 0).Delay(150)` shows the element at full opacity for the whole 150 ms. A timeline does the same for every child at creation, rendering them backwards so the earliest start value wins.

That suits a staggered entrance, where elements should start hidden. It is wrong for anything that should stay untouched until its turn: a muzzle flash and an impact flash that start part-way through an effect, or a second move queued behind one that is still running. MakaMek's laser beam ([MakaMek#1869](https://github.com/anton-makarevich/MakaMek/issues/1869), PR #1887) works around it in code:

```csharp
// Presto writes a tween's start value when the animation is created, so a tween-level delay
// would show the flash through the whole wait. Hold it hidden and start the fade when due.
_scope.Execute(_ => Presto.CreateTimer(new TimerParams { Duration = delay, OnComplete = _ => FadeFlash(...) }));
```

The autocannon and missile controls repeat the pattern with a `Schedule` helper. GSAP has the same default and an `immediateRender: false` opt-out. anime.js 4.5.0 has neither, but Presto's specs, not upstream, decide behavior.

## What

`AnimationParams.ImmediateRender`, `TimelineParams.ImmediateRender` and `DefaultsParams.ImmediateRender` (`bool?`, default `true`), with `AnimationBuilder.ImmediateRender(bool)`. When it is `false`:

- creating, resetting or restarting the animation writes nothing to its targets;
- each tween first writes when the playhead reaches its start (its delay, stagger delay included), and from then on renders as today, backward seeks included;
- a timeline with `ImmediateRender = false` passes it to children that do not set their own, and its creation-time renders skip those children.

```csharp
flash.Animate(b => b.Opacity(from: 1, to: 0).Scale(from: .35, to: 1.4)
    .Delay(total * .15).Duration(total * .5).ImmediateRender(false));
```

With the default `true`, nothing changes.

## Decisions

- **The default stays `true`.** Reason: staggered entrances, `from` animations and every recipe rely on start values being written at once. Flipping the default would make each one flash its end state before it starts. Rejected: flipping the default and adding `ImmediateRender = true` to the recipes.
- **The name is GSAP's.** Reason: it says what it does, and users coming from GSAP know it. anime.js has no equivalent to keep a name for. Rejected: `DelayBehavior` with Avalonia composition's `SetInitialValueBeforeDelay`/`AfterDelay` (accurate but long, and it names the delay rather than the write); an inverted `HoldUntilStart`.
- **It governs every forced render at the start, not only creation.** `Reset()` and `Restart()` also skip the render, so a restarted effect holds its targets through the delay again. Reason: one rule is easier to predict, and a restart is the same situation as creation. Rejected: creation only, which would make a restarted flash appear early again.
- **Once a tween has rendered, it behaves as today.** Seeking back before its start writes its start value, as now. Reason: after it has written, the animation owns the property, and a scrub must show what the animation shows. Only the moment of the first write moves.
- **Implicit `from` values are still read at creation.** Reason: today's composition chains a tween's implicit start off its replace siblings when it is built (CORE-COMPOSITION-003), and the replace-mode truncation already keeps an earlier animation running until the new tween starts (CORE-COMPOSITION-005). Reading at first render (GSAP's lazy start values) would be a larger change to tween building. Task 1 checks whether creation-time reading leaves a jump in practice. If it does, lazy reading for implicit `from` values becomes its own proposal.
- **Compositor-thread animations use `AnimationDelayBehavior.SetInitialValueAfterDelay`.** Reason: `CompositorTracks` already sets `SetInitialValueBeforeDelay`, the Avalonia composition equivalent of today's behavior, so the flag maps onto the other value directly.

## Spec changes

**CORE-TIMER**
- Added: while `ImmediateRender` is false, `Init`, `Reset` and `Restart` shall reset the timing state without writing to targets.

**CORE-ANIMATION**
- Added: with `ImmediateRender` false, a tween shall write nothing until the playhead first reaches its start, and shall render as today from then on, backward seeks included.
- Added: `ImmediateRender` null shall take the parent timeline's value, else the owner engine's `Defaults`, as CORE-ANIMATION-009 does for other settings.
- -066 unchanged. Edge case added: under `ReduceAll`, delays are dropped (-064), so `ImmediateRender` has no visible effect.

**CORE-TIMELINE**
- Added: a timeline's creation-time renders (children at their end, then at 0) shall skip children whose `ImmediateRender` is false.
- Added: `Set` children of a timeline with `ImmediateRender` false shall write when the playhead reaches them.

**CORE-COMPOSITION**: an edge case recording what task 1 finds for -008 (an earlier animation canceled at build while the new one waits out its delay).

**CORE-SCOPE**: `DefaultsParams.ImmediateRender` and the `PrestoDefaults` property.

**CORE-BUILDER**: `ImmediateRender(bool)`.

**BRIDGE-THREAD**: added: a compositor animation with `ImmediateRender` false shall leave the visual's value untouched until its delay ends.

## Tasks

1. **Investigation.** Write failing-first tests for each case before changing code, and record the outcome in the spec's edge cases:
   - a delayed `from` with the flag off leaves the target untouched through the delay, then renders normally;
   - replace composition: an earlier animation still running when a delayed one is created keeps playing until the new tween's start (-005); and a fully overlapped earlier animation that -008 cancels at build leaves the property frozen during the delay. If that freeze shows, decide whether -008 should wait for the new tween's start;
   - implicit `from` with another animation changing the value during the delay: measure the jump at the start;
   - keyframes, function-based and staggered delays, loops with `LoopDelay`, alternate, reversed and `PlaybackEase`;
   - a timeline with mixed children, `Set` children, labels and `Sync`;
   - `Revert` and `WhenDetached.Revert` on an animation that never wrote;
   - additive composition during the delay.
2. **Core implementation.** `Timer.Reset`/`Init` skip the forced render when the flag is off; tweens track whether they have rendered; timeline inheritance. Tests from task 1 pass; the ported upstream suites are unchanged.
3. **Defaults and builder.** `DefaultsParams`, `PrestoDefaults`, scope defaults, `AnimationBuilder.ImmediateRender`. Tests for inheritance order.
4. **Compositor thread.** Map the flag to `AnimationDelayBehavior` in `CompositorTracks`. Test with a delayed compositor opacity animation. Visual check on Desktop.
5. **Gallery.** A small section on the Timeline or Keyframes reference page: two delayed flashes, flag on and off, side by side. Arena's laser flashes use the flag instead of timers.
6. **Docs.** Guide: a paragraph under delays and in the anime.js → Presto differences; `PublicAPI.Unshipped.txt`; CHANGELOG.

## Open questions

- None before task 1. Its findings on -008 and on implicit `from` values may add one.
