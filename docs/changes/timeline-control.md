# Timeline control

## Why

Three CORE-TIMELINE backlog items are the gaps the kinetic pages hit. Each has a workaround in a sample:
- **Starts are not drawn.** "A from value is not drawn before its tween starts". Kinetic poem and Kinetic poster end their timelines with `timeline.Pause().Seek(timeline.Duration).Seek(0).Play()`. `Showcase/Sticker.cs` does the same, with muted seeks.
- **`Sync` plays only forwards.** "`Sync` drives a timer only forwards". The Kinetic poster plays its held `Shatter` back by adding a tween of `"CurrentTime"` by name.
- **No way to play to a label or stop at one.** "Moving to a label and pause points". A timeline can only `Seek` or `Scrub`. GSAP has `tweenTo`, `tweenFromTo` and `addPause`.

The first item is half solved already. Since 0.6.0, `Init()` writes every child's start (CORE-TIMELINE-052), as upstream's manual `.init()` does. Nothing calls it after the chain, though. `Presto.CreateTimeline` initializes before any child exists, and adding a child writes nothing. So an autoplaying timeline shows a later child's from value only when the playhead reaches it. A root animation does better: `ImmediateRender`, true by default, writes its start values at once (CORE-ANIMATION decision "`ImmediateRender` defaults to true"). Its reason holds for timeline children too.

## What

**A timeline draws its children's starts before its first frame.**
- **When.** A timeline gets children before its playhead has moved. Its next render that is not internal is either its first played frame or a seek (`Seek`, `CurrentTime`, `Scrub`, `Complete`). Before that render, it first writes every child's start values.
- **How.** The pass is the one `Init` makes: a muted render at the end, then the rewind to 0. It keeps the timeline's playhead, start time and paused state.
- **Which children.** Those whose `ImmediateRender` is true. `TimelineParams.ImmediateRender = false` leaves every child out, as CORE-TIMELINE-053 already does for the rewinds.
- **Composition holds.** A child does not overwrite an outside animation of its property before its takeover. The forced render already applies the sibling rules.
- **Children added later.** A child added after the playhead has moved waits for the playhead, as today. Writing starts then would rewind a playing timeline.
- **Building inside layout.** A timeline built inside a layout callback (`LayoutUpdated`) can miss the frame that layout belongs to. Its first engine tick may come after that frame is drawn. Such a timeline ends its chain with `.Init()`, which writes the starts at once. The GUIDE says so.

**`Sync` takes a span of the synced timer:**
- **The overload.** `Sync(Timer synced, double from, double to, TimelinePosition position = default, double? duration = null, EaseValue? ease = null)` pauses `synced` and adds a child that drives its `CurrentTime` from `from` to `to`. With `to` below `from`, it plays backwards.
- **Defaults.** `duration` defaults to `|to − from|`, the synced timer's own pace. `ease` defaults to linear.
- **Two spans of one timer.** They hand over at the later span's start, as two tweens of one property do (Replace composition, explicit from values).
- **The existing overload.** `Sync(synced, position)` is the span from 0 to `synced.Duration` and does not change (CORE-TIMELINE-032).
- **The Kinetic poster.** Its back-drive becomes `.Sync(shatter, shatter.Duration, 0, Break + 1500, ease: Eases.OutQuad)`.

**Playing to a time: `TweenTo` and `TweenFromTo` on `Timeline`:**
- **The overloads.** `Animation TweenTo(TimelinePosition time, double? duration = null, EaseValue? ease = null)` and `Animation TweenFromTo(TimelinePosition from, TimelinePosition to, double? duration = null, EaseValue? ease = null)`.
- **What they do.** Each pauses the timeline and returns a playing root animation of its `CurrentTime`, on the timeline's engine. `TweenFromTo` seeks to `from` at once, as an explicit from value does.
- **Positions.** They resolve as child positions do: a label, `label + n`, a number or `TimelinePosition.End`. They land where `Seek` to that time lands. An unknown label throws `ArgumentException` (CORE-TIMELINE-016).
- **Defaults.** The duration defaults to the distance in milliseconds. The ease defaults to linear.
- **Taking over.** A later `TweenTo` replaces a running one from where it is, through Replace composition on `CurrentTime`.
- **What a tween gives.** The animation is awaitable with `Then()` and can be canceled. A scope reverts it. Calls it crosses fire, as on any unmuted seek.
- **Afterwards.** The timeline stays paused at the target.

**Pause points: `AddPause` on `Timeline`:**
- **The overload.** `Timeline AddPause(TimelinePosition position = default, Action<Timeline>? onPause = null)` places a pause point. Without a position, it goes at the timeline's end.
- **Stopping.** A frame the engine plays, which would carry the playhead across a pause point in either direction, renders the timeline exactly at the point. Then the timeline pauses and `onPause` runs.
- **Where a point is.** It is a time on the timeline's iteration, where its children are. So it holds whichever way the timeline plays, and under a `PlaybackEase`.
- **Moving on.** `Resume`, `Play` and `Reverse` move on: the point the playhead rests on does not stop it again.
- **What passes through.** Seeks, scrubs, `TweenTo` and a parent's `Sync` pass through pause points.
- **Duration and `Stretch`.** A point past the end extends the timeline, as a `Call` there would. `Stretch` scales pause points as it scales labels.

**What does not change:**
- `Init`, `Reset` and `Restart` (CORE-TIMELINE-052, -053).
- `ImmediateRender` false (CORE-TIMELINE-054).
- `Seek(TimelineLabel)`, `Call`, `Label`.
- The rendering of a timeline that has started playing.
- Hot paths stay allocation-free:
  - The engine's update gains one field test per running root.
  - The renderer is unchanged.
  - Pause points allocate only when added.

**Ported tests that must stay green.** The timing model is pinned by the ported suites. None of them is rewritten. The suites:
- `TimelinesTests`, `TimelineCallbacksTests`, `TimelineCompositionTests` (timelines.test.js).
- `CallbacksTests`, which includes the three upstream cases with `// .init()` commented out.
- `ControlsTests`, `TimingsTests`, `SecondsTests`, `ParametersTests`, `DirectionsTests`, `PromisesTests`.
- `StaggerTests`, `CompositionTests`, `FunctionBasedValuesTests`, `EngineTests`, `AnimationsTests`.

## Decisions

**A timeline writes its children's starts before its first frame, without being asked.**
- Reason: `ImmediateRender` defaults to true so that from values and staggered entrances never flash the state before them. A timeline child broke that promise unless the caller knew to call `Init()`. Three samples needed the seek-to-the-end-and-back trick.
- Rejected:
  - Upstream's manual `.init()` alone, kept as the synchronous form but not the only one.
  - Writing at each `Add`: quadratic in the children, and a later child's start overwrites an earlier one's until the end.
  - A new `TimelineParams` flag, since `ImmediateRender` already says it.

**The pass waits for the first played frame or seek.**
- It does not run after the playhead has moved.
- Reason: a chain has no end the library can see, so the first render is the earliest point every child is known. Rewinding a timeline that has moved would re-fire its Calls on the next frame.
- Rejected: running it for children added to a playing timeline.

**The pass is `Init`'s, so `ImmediateRender` decides each child.**
- Reason: one rule for every rewind (CORE-TIMELINE-053). `ImmediateRender = false` on a child is exactly upstream's autoplaying timeline without `.init()`: the child is untouched until the playhead reaches it, then renders as usual (CORE-ANIMATION-067).
- A ported test that reads a child the playhead has not reached keeps its upstream assertion by giving that child `ImmediateRender = false`. The Provenance section then cites it. That is the only change a ported test may take.

**A timeline built inside layout ends with `.Init()`.**
- Reason: Avalonia runs animation-frame callbacks before layout. A timeline built in `LayoutUpdated` gets its first engine tick only after the frame that layout belongs to is drawn, which would show its later children for one frame.
- The Kinetic pages build in an after-arrange callback (`PrestoAvalonia.AfterArrange` once `bridge-conveniences.md` lands), so they end with `.Init()`. The sticker builds on a press, so it relies on the pass.
- Rejected: a bridge flush between layout and the commit, which Avalonia exposes no public hook for.

**`Sync` takes a span, not a direction flag.**
- Reason: one overload covers backwards, a section of the synced timer, and a pace of its own, and the existing `Sync` is its 0-to-duration case.
- Rejected:
  - `reversed: true`, which covers only the poster's case.
  - Keeping the tween of `"CurrentTime"` by name, which is a string and does not pause the timer.

**Spans and `TweenTo` default to the distance as their duration, without `Speed`.**
- Reason: upstream's `sync` gives the child the synced timer's duration whatever its playback rate. One rule for every drive of a playhead.
- Rejected: dividing by the driven timer's `Speed`, which would change `Sync`'s default.

**`TweenTo` returns an animation of `CurrentTime` (GSAP's `tweenTo`), rather than playing the timeline to a one-shot stop.**
- Reason: an ease and a duration of its own, `Then()`, cancel and scope revert come for free. Replace composition makes a second click take over smoothly.
- Rejected: `PlayTo(label)`, which plays only at the timeline's own pace and would be a second spelling of a linear `TweenTo`.

**`TweenTo` takes a `TimelinePosition` and lands where `Seek` does.**
- Reason: one resolution rule with children and labels (CORE-TIMELINE-016, -044), and `End` comes free. It lands where `Seek(label)` does, which is the raw time.
- Rejected: label-only overloads.

**Pause points stop played frames exactly, at the iteration time of their children.**
- Reason: a step-through must hold on the frame a seek there shows, whichever way it plays. GSAP's `addPause` renders at the pause too.
- How the stop is found:
  - Without a `PlaybackEase`, its frame time is closed-form per iteration, with reversal and alternation flipping it.
  - With one, it is found by bisection inside the frame, allocation-free.
- Rejected:
  - `Call(t => t.Pause())`, which overshoots by up to a frame, so children just past the point begin.
  - Raw-time points like labels, which stop at the mirror image when played reversed.

**Seeks pass through pause points.**
- Reason: a scrub, a `TweenTo` or a parent's sync would stick at every point. GSAP's pauses stop playback, not time set by hand.
- Rejected: pausing on any crossing.

**The point the playhead rests on does not stop it.**
- Reason: `Resume` and `Reverse` from a pause must move.
- Rejected: a skip flag that the next frame clears.

**Pause points are not children.**
- Reason: a child is crossed by seeks and has callbacks of its own. A point needs neither, only its time and `onPause`.
- Rejected: a zero-duration child marked as a pause, GSAP's representation.

## Spec changes

**CORE-TIMELINE.** `tests` gains `TimelinePlayheadTests` (new). Added requirements:
- **The start pass.** When children were added before the timeline's playhead moved since it was created or last rewound by `Init`, `Reset` or `Restart`, its first render that is not internal (a played frame, or a seek of any kind) shall first write every child's start values as `Init` does (CORE-TIMELINE-052, -053), muted. It shall keep its playhead, start time and paused state.
- **Children added later.** A child added after the playhead has moved shall write nothing until the playhead reaches it.
- **The pass fires nothing.** The pass shall fire no callback. A `Set` or `Call` it passes shall fire once when the playhead later crosses it.
- **Sync spans.** `Sync(synced, from, to, position, duration, ease)` shall pause `synced` and add a child that drives its `CurrentTime` from `from` to `to` over `duration`, by default `|to − from|`, with `ease`, by default linear. Two spans of one timer shall hand over at the later span's start.
- **TweenTo.** `TweenTo(time, duration, ease)` shall pause the timeline and return a playing animation of its `CurrentTime`, from where it is to `time`, resolved as a child position. The duration shall default to the distance and the ease to linear. A later `TweenTo` shall take over from where an earlier one is.
- **TweenFromTo.** `TweenFromTo(from, to, duration, ease)` shall seek to `from` at once and then play as `TweenTo(to)` does.
- **Stopping at a pause point.** When a frame the engine plays would carry the playhead across a pause point in its direction of travel, the timeline shall render at the point's iteration time, pause, and then invoke `onPause`.
- **What a pause point ignores.** A pause point the playhead rests on shall not stop it. Seeks, scrubs, `TweenTo` and a parent's sync shall pass through pause points.
- **Placing a pause point.** `AddPause` shall resolve its position as `Call` does, at the end by default, and extend `IterationDuration` to a point past the end.

Changed requirements:
- 035: `Stretch` also scales every pause point.

Other sections:
- **Invariants.** Pause points are iteration times, so unlike a seek to a label they hold under `Reversed` and `PlaybackEase`.
- **Edge cases:**
  - A pause point at 0 or at the end stops nothing beyond what the end does.
  - A looping timeline stops at a point in every iteration.
  - A crossing inside one frame that returns before the frame ends, under a non-monotone `PlaybackEase`, is not seen.
  - A synced timeline's pause points do not stop it or its parent.
  - `TweenTo` on a looping timeline lands in the first iteration, as `Seek(label)` does.
- **Reduced motion.** Under `ReduceAll`, pause points collapse to 0 with every position and never stop a timeline. `TweenTo` lands at once, as every reduced animation does.
- **Allocation.** Adding pause points allocates. Ticking a timeline with pause points, and the start pass, allocate nothing.
- **Provenance:**
  - The start pass replaces upstream's manual `.init()`.
  - `TweenTo`, `TweenFromTo` and `AddPause` come from GSAP, not anime.js.
  - `Sync` spans extend upstream's `sync`.
- **Decisions.** All of the above.

**CORE-ENGINE.** Changed: 012. Each unpaused child ticks at `(Now − child start time) × child speed × engine speed`, or for a timeline at the time of the first pause point that span would cross.

**CORE-ANIMATION.** The "`ImmediateRender` defaults to true" decision gains a sentence: timeline children get their start before the timeline's first frame (CORE-TIMELINE).

**ARCHITECTURE.** The provenance appendix's `timeline/timeline.js` row notes the start pass and the GSAP-derived `TweenTo`, `TweenFromTo` and `AddPause`.

## Tasks

1. **The start pass.**
   - Add the pending flag. `AddChild` sets it while the playhead has not moved. `Init`, `Reset`, `Restart` and `Revert` clear it.
   - Run the pass from the engine's update and from `SeekTime` when the render is not internal.
   - Tests: new `ImmediateRenderTests` cases:
     - `AnAutoplayingTimelineDrawsEveryChildsStartBeforeItsFirstFrame`
     - `TheFirstSeekOfAFreshTimelineDrawsEveryChildsStartFirst`
     - `AChildAddedAfterThePlayheadMovedWaitsForIt`
     - `AChildThatIsNotImmediateIsLeftOutOfTheStartPass`
     - `TheStartPassFiresNothingAndACallStillFiresOnce`
     - `TheStartPassLeavesAnOutsideAnimationAloneUntilItsTakeover`
   - Then run the ported suites listed in What. A failure means the pass is not as specified (not muted, not composition-gated, or moved the playhead) and the code is fixed. The one exception is an assertion on a child the playhead has not reached: it takes `ImmediateRender = false` on that child and a Provenance line.
   - Also run `TimelineEffectTests`, `GlyphRecipeTests` and `ShatterTests`.
2. **Sync spans.** Add the `Sync` overload. Tests: new `TimelinePlayheadTests`:
   - `ASpanWithToBelowFromPlaysTheTimerBackwards`
   - `ASpanTakesItsOwnDurationAndEase`
   - `TwoSpansOfOneTimerHandOverAtTheLaterOnesStart`
   - `TheDefaultSyncIsTheSpanFromZeroToTheDuration`
   - Keep `TimelineCallbacksTests.NestedTimelines` green.
3. **`TweenTo` and `TweenFromTo`.** Tests in `TimelinePlayheadTests`:
   - `TweenToPausesTheTimelineAndLandsWhereASeekToTheLabelLands`
   - `TweenToTakesTheDistanceAsItsDuration`
   - `ALaterTweenToTakesOverFromWhereTheEarlierOneIs`
   - `TweenToFiresTheCallsItCrosses`
   - `TweenFromToSeeksToItsStartAtOnce`
   - `TweenToAnUnknownLabelThrows`
   - `UnderReduceAllTweenToLandsAtOnce`
4. **Pause points.**
   - Add `AddPause`, the stop in the engine's update and the scaling in `Stretch`.
   - Tests in `TimelinePlayheadTests`:
     - `APlayedFrameStopsExactlyOnAPausePoint`
     - `ResumingLeavesThePointItRestsOn`
     - `PlayingBackwardsStopsOnThePointToo`
     - `ALoopingTimelineStopsInEveryIteration`
     - `UnderAPlaybackEaseAPointStopsWhereItsChildrenAre`
     - `SeeksScrubsAndTweenToPassThroughPausePoints`
     - `APointPastTheEndExtendsTheTimeline`
     - `StretchScalesPausePoints`
   - An `AllocationTests` case: ticking across pause points, and the start pass, allocate nothing.
   - A bridge case in `TimelineEffectTests`: `APausePointAtThePositionStartsTheEffectOnResume`, beside the existing `Call`-based one.
5. **Samples.**
   - Kinetic poem and Kinetic poster: replace `Pause().Seek(Duration).Seek(0).Play()` with `.Init()` at the end of the chain, and delete its comment.
   - Kinetic poster: replace the `"CurrentTime"` back-drive with the `Sync` span, and keep its comment about the print.
   - `Showcase/Sticker.cs`: delete the seek pass and its comment.
   - Tests: `KineticPoemPageTests`, `KineticPosterPageTests` (`BreaksAndNoiseGoAndComeBack`, `ATimeReachedBackwardsDrawsWhatItDrewForwards`), `StickerTests`, `StickerMotionTests`, `StickersPageTests`, `SnippetCompileTests`.
   - Add a first-frame test to each page: `KineticPoemPageTests.EveryLaterPhraseIsHiddenOnTheFirstFrame` and `StickerTests.EveryLayerStartsHiddenOnTheFirstFrame`.
6. **Timeline reference page.**
   - The chain gains `.AddPause("flash")`, and its readout says when the timeline stopped there.
   - A "To flash" button calls `TweenTo("flash", ease: Eases.InOutQuad)`.
   - Both go into the page's snippets.
7. **Docs:**
   - The spec changes above, and `PublicAPI.Unshipped.txt` for the core.
   - The GUIDE.md Timelines section:
     - The start pass, and `.Init()` inside layout.
     - `Sync` spans, `TweenTo`, `TweenFromTo` and `AddPause`.
   - A CHANGELOG entry and an `llms.txt` line.
8. **Visual checks on the Desktop gallery:**
   - Kinetic poem and Kinetic poster (`--page kinetic-poster`): no later line shows as either page opens, and the Break act plays the shatter back as before.
   - Stickers: no layer shows before its turn on any sticker.
   - Timeline: Play stops at flash, Play continues, and "To flash" eases there from either side.
   - Tempo's intro (`dotnet run --project samples/Tempo/Tempo.Desktop`) plays as before.

## Open questions

None.
