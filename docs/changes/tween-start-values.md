# Tween start values

## Why

Three gaps in how a tween's two ends resolve. All three come from start work done at creation:
- **A waiting animation reads its start too early.** With `ImmediateRender` false, a root animation leaves the property alone until the property is reached (CORE-ANIMATION-067), and only then joins its sibling lists (CORE-COMPOSITION-046). But an implicit from value is still read when the animation is created (the CORE-ANIMATION edge case pinned by `ImmediateRenderTests.AnImplicitFromIsReadAtCreationSoAChangeDuringTheDelayJumpsBack`). So a move queued behind one still running, the case 046 was built for, jumps back at the takeover, to where the earlier move stood at creation. A value the app sets during the delay is lost the same way. Backlog: [CORE-ANIMATION] lazy implicit from values.
- **A layered effect has to know what is beneath it.** An `Additive` tween's `To` is where the group ends, because it becomes the base (CORE-COMPOSITION-021). So a hop, a shake or a nudge on something another additive animation moves can only be written as absolute values, which means knowing that animation's target. A retarget composed during the hop also drops it. Backlog: [CORE-COMPOSITION] a relative/delta `To`.
- **Two CORE-COMPOSITION open items ask when a takeover happens.**
  - A delayed `Replace` animation truncates its sibling when it is created under `ImmediateRender` true (CORE-COMPOSITION-047).
  - A waiting timeline child cancels an outside animation when it is added.

  Both ask the first gap's question: which start work waits for the start. They are settled here as decisions, with no behavior change.

anime.js 4.5.0 reads every from value at creation and has no `immediateRender`, so the lazy read is Presto's own, as `ImmediateRender` is. Upstream's additive mode (`blend`) only blends toward a value. The nearest counterpart of the delta is WAAPI's `composite: 'add'`.

## What

**A waiting root animation resolves a property's ends when the property is reached.**
- **What waits.** While `ImmediateRender` is false, every part of a root animation's tween that reads the target or its siblings moves to the moment the playhead reaches the property (CORE-ANIMATION-067), all its keyframes at once:
  - an implicit from value, read from the target;
  - a relative from value (`From = "+=10"`), applied to the previous replace sibling's end as it stands then, or to the target's value;
  - a unitless from value's unit, taken from that sibling or from the target;
  - a relative to value, applied to the new from value, with each later keyframe of the property chained again off the one before it;
  - the original value `Revert` restores (CORE-ANIMATION-051).
- **When.** In the render that first reaches the property, before the property composes (CORE-COMPOSITION-046) and writes. An earlier animation that already rendered this frame is read where it stands, so the takeover is seamless.
- **Once.** The values read at the first reach are kept. `Reset`, `Restart`, loops and seeks replay them, as an animation with `ImmediateRender` true replays the values it read at creation.
- **What does not wait:**
  - Explicit, absolute from and to values, which read nothing.
  - Function values, evaluated at creation as today. A relative string that one returns still applies at the start.
  - An `Inertia` or `Projectile` tween, whose duration depends on where it starts.
  - Timeline children, which resolve against their siblings while the timeline is built (CORE-TIMELINE-018).
  - An animation moved to another target before its start (the compositor's thread move), which goes on from the values it resolved.
- **Before the start.** `GetFrom`, `GetTo` and `Duration` report what creation resolved. The ticks of a waiting or running animation still allocate nothing.

**`Composition.Offset`: values that are amounts.**
- **The mode.** `Composition.Offset` (new, value 3) is a fourth mode beside `Replace`, `Overlap` and `Additive`, set wherever a composition is set (animation, property, keyframe, defaults, builder). Its tweens join the property's additive group and the additive pass sums them, as it sums `Additive` ones. But their values are amounts added to the property, and they never set the group's base.
- **Reading the values:**
  - **`To`.** How far to move the property: `.Y(-14).Composition(Composition.Offset)` lifts it 14 DIPs from wherever it is.
  - **The implicit from.** The amount 0 (zero channels for colors and complex values), never the target's value.
  - **Keyframes.** Amounts measured from where the tween started: `[-24, 0]` hops and lands, `[8, -8, 0]` shakes.
  - **Relative values.** They apply to the previous amount, as they apply to a previous value (CORE-VALUES-029).
  - **Value kinds.** Units, colors, complex values and the bridge's typed values (a `Point`, a `Thickness`) add channel by channel, as `Additive` values do.
- **Layered on the group.** The property shows the base plus every live tween's current delta or amount. An `Additive` tween composed while an offset plays blends the base toward its own `To`, and the offset's amount stays on top, so a retarget during a hop still ends hopped.
- **When it ends.** An offset can end away from 0. When its tween leaves the group, because it completed, was canceled or was removed, its current amount is added to the base, so the property stays where it stands. `Revert` leaves no amount behind. Seeking a completed offset back takes its amount out of the base again.
- **Alone on a property.** An offset that finds no additive group creates one, with the property's current value as the base. For a waiting root animation, that is the value read when the property is reached.
- **Where it is refused.** A discrete property and an `Animatable` property throw `ArgumentException`. The compositor rejects it as it rejects any `Composition` (BRIDGE-THREAD-005), so `PreferCompositor` plays it on the UI thread.

**Two takeover questions, settled as they stand:**
- **A delayed `Replace` under `ImmediateRender` true takes over when it is created** (CORE-COMPOSITION-047). Its from value is read then, so the earlier animation stops there and the property holds that value through the delay, and the start is continuous. `ImmediateRender` false is the opt-out. After this change it moves both the takeover and the read to the start.
- **A waiting timeline child takes over when it is added.** A timeline resolves its children's windows and from values against each other while it is built, so it composes them then too.

**What does not change:**
- Anything with `ImmediateRender` true, the default. Every ported upstream suite keeps its frames.
- `Replace`, `Overlap` and `Additive`. The additive pass keeps its order and allocates nothing per frame.
- The compositor's from values. Its mirror resolves them at creation, and the compositor holds them through its delay (BRIDGE-THREAD Edge cases), so its tracks compile as before.
- The builder. `Composition(…)` and the `composition:` argument already take any mode.

## Decisions

**A waiting root animation resolves its ends when its property is reached.**
- Reason: 046 already moved the takeover to the start, and the from value read at creation was the last start work left behind. The queued move jumped back at exactly the moment it took over. GSAP reads start values lazily under `immediateRender: false` for the same reason.
- Everything that reads the target or its siblings moves together, relative values and units included. A relative to value, or a unit taken from a from value read at creation, would be as stale as that from value.
- Rejected:
  - Moving only the implicit from: `"+=50"` would apply to a from the tween no longer starts at.
  - Resolving nothing at creation: `Duration`, `GetFrom` and `GetTo` would read nothing until the start, and a physics tween's duration needs its start.

**The start is read once.**
- Reason: re-reading on a `Restart` of a finished `to` animation would read its own end, so it would stand still. Keeping the first reach's values matches `ImmediateRender` true, which replays the values it read at creation.
- Rejected: re-reading at every reach.

**Timeline children, physics tweens and retargeted animations resolve at creation, and timeline children compose when added.**
- Timeline children. Reason: a timeline chains each child's implicit from off the sibling before it while it is built (CORE-ANIMATION-028, CORE-TIMELINE-018), and a seek must land on the same values whatever played before ("A forward jump does not depend on the path"). A child resolved at its first reach would make the values depend on the path. For the same reason a waiting child composes, and cancels a fully overlapped outside animation, when it is added. This settles the second CORE-COMPOSITION open item.
- Physics tweens. Reason: an `Inertia` or `Projectile` duration is solved from its start, and the animation's duration is fixed when it is created.
- Retargeted animations. Reason: `Retarget` promises to go on from the values the animation resolved (CORE-ANIMATION-070, BRIDGE-THREAD-081), and the compositor has already drawn from them.
- Rejected: reading a timeline child lazily when it is the first of its property, which would make that one child behave unlike the rest.

**The compositor keeps reading at compile.**
- Reason: its tracks are compiled from a paused mirror before they play, and the render thread cannot read the UI thread's value when a delay ends. It holds what it takes over from creation (BRIDGE-THREAD Edge cases), so the only change it misses during a delay is a write the app makes to the control.
- Rejected: recompiling at the delay's end on the UI thread. A blocked UI thread would hold that up, and surviving a blocked UI thread is what the compositor is for.

**A delta is a composition mode, `Offset`, not a spelling of `To`.**
- Reason: `Composition` already decides how a tween meets the property's other tweens, and what an additive value means is part of that. A mode covers every value kind, keyframes, and the bridge's typed builder methods, which take numbers and structs, not strings.
- Rejected:
  - `"+="` under `Additive` as the delta. It covers numbers and units only and no typed values, `*=` means nothing as a delta, and keyframes would have to chain amounts with operators (`"+=8"`, `"-=16"`, `"+=8"`).
  - `TweenParams.By`. Under `Replace` it repeats `"+="`, and under `Additive` one parameter would have two meanings.
  - Reading an `Additive` tween's `To` relative to the base, which changes every existing additive animation.
- The name `Offset` says that the values are offsets from wherever the property is. Rejected: `Delta` (jargon in an enum users read), `Layer` (says nothing about the values), and WAAPI's `Add`, which would sit beside `Additive`.

**An offset's amount joins the base when its tween leaves.**
- Reason: the engine releases a completed animation and its tweens leave the group (CORE-COMPOSITION-015). An amount kept only in the tween would vanish then, and the property would jump back. Adding it to the base keeps the property where it stands. A cancel does the same, as a canceled `Replace` tween stays where it stands.
- After that, the amount is part of the base: a later `Additive` tween blends from it to its own `To`. An offset still playing when an `Additive` tween composes stays on top of it.
- A revived offset takes its amount back out of the base, so a scrub does not count it twice. The reason is the same as for "A revived additive tween recomposes from its own values".
- Rejected:
  - A separate offset sum that `Additive` tweens never overwrite. It would last only while the group lives, and the group drops with its last tween, so whether an amount survived a later retarget would depend on whether some unrelated tween was still live.
  - Requiring offsets to end at 0, which rules out a nudge or a held lift.

**Offsets layer on the additive group, not on a `Replace` tween beneath.**
- An offset overrides the replace siblings at or after its start, as `Additive` does (CORE-COMPOSITION-028).
- Reason: the additive pass writes the property itself (CORE-COMPOSITION-024) and knows only its group's base, not what a `Replace` tween wrote that frame. Reading the target back would feed the pass's own last write into the sum.
- To layer on a moving property, move that property additively.
- Rejected: following a `Replace` tween beneath.

**A delayed `Replace` under `ImmediateRender` true takes over when it is created.**
- Reason: under true the from value is read at creation. If the earlier animation played on, the new one would jump back to that value when its delay ended. Truncating at creation holds the property at the value it starts from. One flag now decides when an animation takes the property and when it reads it. Upstream composes at creation too, and `ImmediateRenderTests.ByDefaultAnEarlierAnimationIsCanceledWhenTheDelayedOneIsCreated` pins it. This settles the first CORE-COMPOSITION open item.
- Rejected: truncating at the delay's end under true as well, which would bring back the jump that `ImmediateRender` false now avoids.

## Spec changes

**CORE-ANIMATION:**
- **Added requirements:**
  - While `ImmediateRender` is false, a root animation shall resolve a property's implicit from value, relative from value, a unitless from value's unit and its relative to values when the property is reached (CORE-ANIMATION-067). It shall resolve them against the target and the property's replace siblings as they stand then, chain the property's later keyframes again, and then compose the property (CORE-COMPOSITION-046).
  - The values resolved at a property's first reach shall be kept through `Reset`, `Restart`, loops and seeks.
  - An `Inertia` or `Projectile` tween, a timeline child, and an animation moved to another target before a property is reached shall resolve their ends at creation, whatever `ImmediateRender` says.
  - A function value shall be evaluated at creation; a relative value it returns shall apply when the tween resolves its ends.
  - Until a property is reached, `GetFrom` and `GetTo` shall report the ends resolved at creation.
- **Changed:**
  - 024: the previous sibling's to value, or else the target's original value, "as they stand when the tween resolves its ends".
  - 030: "When a discrete property is given `Composition.Additive` or `Composition.Offset`, …".
  - 051: the original value is captured "when the animation resolves the property: at creation, or when a waiting root animation's property is reached".
- **Edge cases:**
  - The implicit-from line now reads: created at 0 and changed to 60 while waiting, it starts from 60.
  - New: a `ChainedFunctionValue` on a later keyframe saw the previous keyframe's end as resolved at creation.
  - New: a `Refresh` before the start is overtaken by the start's read.
- **Decisions:** "Implicit from values are still read at creation" gives way to the first three decisions above.
- **Allocation:** resolving a property at its start allocates what reading the target costs, plus channel arrays only when a complex value's channel count changed. Waiting and running ticks stay at 0 bytes.
- **Provenance:** resolving at the start has no upstream counterpart.

**CORE-COMPOSITION:**
- **Added requirements (an "Offset" section):**
  - An `Offset` tween shall join its property's additive group as an `Additive` tween does, with 020, 022, 024, 026, 027, 040 and 042 to 044 applying to it. It shall add its current amount to the sum and leave the base unchanged.
  - An `Offset` tween's implicit from shall be the amount 0, with zero channels for color and complex values. Its later keyframes shall start from the previous keyframe's amount, and a relative from value shall apply to that amount, or to 0.
  - An `Offset` tween that creates its property's group shall set the base to the property's value when it composes.
  - When an `Additive` tween composes while an `Offset` tween is live, the offset's current amount shall stay in the sum.
  - When an `Offset` tween leaves its group other than by `Revert`, its current amount shall first be added to the group's base, so the property stays where it stands; the group then goes as 026 describes.
  - When an `Offset` tween composes again (016), it shall first subtract the amount it left from the base of the group it left it in, while that group still exists.
  - An `Offset` tween shall override the replace siblings registered at or after its start, as 028 describes.
- **Changed:**
  - 023, 025 and 048: "An `Additive` or `Offset` tween".
  - 029: "`Additive` or `Offset`".
  - 044: "`Additive` and `Offset` number, color and complex tweens".
- **Struck:** both Open items, settled by the decisions above. Open items becomes "None."
- **Decisions:**
  - Added: the `Offset`, amount-joins-the-base, layer-on-the-group and delayed-`Replace` decisions above.
  - "A waiting root animation composes when it starts" gains: "and resolves its ends then (CORE-ANIMATION)". Its timeline sentence points to CORE-ANIMATION's timeline-children decision.
- **Edge cases:**
  - `Presto.Set` with `Offset` adds the amount at once and leaves it in the value.
  - A revived offset whose group has gone finds its amount already part of the property's value.
  - A canceled `Additive` tween drops its delta, but a canceled `Offset` keeps its amount.
- **Purpose:** names `Offset` beside the three modes.

**CORE-VALUES:** 028's "the target's current value" gains "when the tween resolves its ends (CORE-ANIMATION)".

**CORE-ANIMATABLE:** added requirement and decision: a property given `Composition.Offset` shall throw `ArgumentException`. Reason: an animatable property is retargeted to where it should be, and an amount says nothing about where that is.

**CORE-TIMELINE:** an edge case: a child with `ImmediateRender` false resolves its from values when it is added, unlike a root animation (CORE-ANIMATION).

**BRIDGE-THREAD:**
- **Added requirement:** a compositor animation's mirror shall resolve its ends when it is compiled, whatever `ImmediateRender` says, and an animation moved between threads (081) shall keep them.
- **Edge cases:**
  - A UI-thread animation with `ImmediateRender` false reads its start when its delay ends, and a compositor one when it is created. They differ only when the app writes the property during the delay.
  - `Composition.Offset` is rejected with the `Composition` reason (005).

**ARCHITECTURE:** the provenance appendix notes that `Offset` has no upstream counterpart, beside `blend` → `Additive`.

## Tasks

1. **Resolution at the start.**
   - Factor the per-property end resolution out of the `Animation` constructor, so it runs at creation and again from `Composer.StartProperty`, before the property composes.
   - A waiting root tween keeps its raw ends for that. They are set at construction, and only on such tweens. A flag keeps the first reach's values through `Reset`.
   - `Retarget` keeps the values resolved, and an internal switch lets the bridge's mirror resolve at creation.
   - Tests in `ImmediateRenderTests`:
     - `AnImplicitFromIsReadAtCreationSoAChangeDuringTheDelayJumpsBack` becomes `AnImplicitFromIsReadWhenThePropertyIsReached` (changed to 60 during the delay, it starts from 60).
     - New: `AQueuedMoveTakesOverFromWhereTheEarlierOneStands`, `ARelativeToAppliesToTheValueReadAtTheStart`, `ARelativeFromAppliesToTheSiblingLiveAtTheStart`, `LaterKeyframesChainOffTheStartValue`, `AUnitlessFromTakesTheUnitReadAtTheStart`, `RestartReplaysTheValuesReadAtTheFirstStart`, `RevertRestoresTheValueReadAtTheStart`, `AnInertiaReadsItsStartAtCreation`, `ATimelineChildResolvesWhenItIsAdded`, `RetargetingBeforeTheStartKeepsTheResolvedValues`, `AnAdditiveTweenThatCreatesItsGroupAtTheStartTakesTheValueThen`, `GetFromReportsTheCreationValueUntilTheStart`.
     - Stay green: every other case, `WaitingAndRunningTicksDoNotAllocate` and `RetargetingBeforeTheStartWritesNothing` included, plus `ScopeTests.ReplacedAnimationsDoNotAccumulateAndRevertStillRestoresTheOriginal`.
2. **Bridge.**
   - Set the mirror switch in `CompositorCompiler`.
   - Tests: `CompositorAnimationTests`, `CompositorCompileTests`, `ThreadMoveTests` and `AnimationThreadTests.AWaitingAnimationDrawsAsOnTheUIThread` stay green unchanged.
   - New: `AnimationThreadTests.AWriteDuringTheDelayIsReadOnTheUIThreadAndNotOnTheCompositor`.
3. **`Composition.Offset`.**
   - Add the enum member, and handle it in:
     - `Composer`: compose without touching the base, take the base from the property's value when the offset creates the group, add the amount to the base on leaving, and take it back on composing again;
     - the additive pass;
     - `Additive.Park` and `Unpark`;
     - the renderer's straight-alpha and direct-write checks;
     - the discrete and `Animatable` throws.
   - New tests:
     - `CompositionTests`: `AnOffsetAddsItsAmountWithoutMovingTheBase`, `AnOffsetKeyframeHopLandsWhereItStarted`, `ARetargetDuringAnOffsetEndsWithTheAmountOnTop`, `AnOffsetAloneTakesThePropertysValueAsItsBase`, `ACompletedOffsetLeavesItsAmountInTheBase`, `ACanceledOffsetStaysWhereItStands`, `SeekingACompletedOffsetBackDoesNotCountItTwice`, `RevertingAnOffsetLeavesNoAmount`, `OffsetColorAndComplexAmountsAddChannelByChannel`, `AnOffsetOverridesTheReplaceSiblingsAtOrAfterItsStart`, `ParkingAPausedOffsetAnimationTakesItsTargetOutOfTheRenderedLookups`.
     - `ImmediateRenderTests.AWaitingOffsetTakesItsBaseWhenItStarts`.
     - `TweenListIntegrityTests.CancelingAnOffsetAnimationTwiceKeepsTheListsIntact`.
     - `AllocationTests.OffsetNumberColorAndComplexTweensTickWithoutAllocating`.
     - `PremultipliedColorTests.OffsetColorTweensKeepTheStraightBlend`.
     - `DiscreteValuesTests.OffsetThrows`.
     - `AnimatablesTests.AnOffsetPropertyThrows`.
4. **Specs.** Update CORE-ANIMATION, CORE-COMPOSITION (Open items struck), CORE-VALUES, CORE-ANIMATABLE, CORE-TIMELINE and BRIDGE-THREAD, with their `Tests:` lines. `SpecTests` and `SpecCoverageTests` stay green.
5. **Docs.**
   - A `PublicAPI.Unshipped.txt` entry for `Composition.Offset`, and its doc comment beside `Additive`'s.
   - GUIDE.md:
     - the `ImmediateRender` paragraph under Playback control, which today says a start value you do not give is read at creation;
     - an `Offset` example where the guide shows composition modes;
     - the anime.js mapping table's `composition` row.
   - A CHANGELOG entry, the `llms.txt` line if it lists the modes, and the ARCHITECTURE appendix.
6. **Ported suites.** Run all four suites. The ported upstream suites stay green with no change: `TweensTests`, `AnimationsTests`, `ValuesTests`, `KeyframesTests`, `UnitsTests`, `ControlsTests`, `FunctionBasedValuesTests`, `TimelinesTests`, `TimingsTests`, `ParametersTests` and `CallbacksTests`, plus `CompositionTests` and `TimelineCompositionTests` as they stand.
7. **Visual check.**
   - On the Interruption showcase page, the Additive pane's puck hops on each tap, with an `Offset` `Y` keyframe pair layered on its move.
   - Check on Desktop that the hop rides a retarget and the puck lands on its ring.

## Open questions

None.
