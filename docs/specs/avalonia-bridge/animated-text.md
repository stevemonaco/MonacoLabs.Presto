---
id: BRIDGE-ANIMATEDTEXT
title: Animated text
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Controls
  - MonacoLabs.Presto.Text
sources:
  - MonacoLabs.Presto.Avalonia/Controls/AnimatedText.cs
  - MonacoLabs.Presto.Avalonia/Text/GlyphPiece.cs
  - MonacoLabs.Presto.Avalonia/Text/GlyphCutter.cs
  - MonacoLabs.Presto.Avalonia/Text/GlyphVisualHandler.cs
  - MonacoLabs.Presto.Avalonia/Text/GlyphPlayback.cs
  - MonacoLabs.Presto.Avalonia/Compositor/GlyphTracks.cs
  - MonacoLabs.Presto.Avalonia/Compositor/SharedTrack.cs
types:
  - AnimatedText
  - GlyphPiece
tests:
  - AnimatedTextTests
  - GlyphMemberTests
  - GlyphThreadTests
  - GlyphRevealThreadTests
  - ScopePruningTests
  - TargetOwnerTests
  - BridgeAllocationTests
upstream: []
depends:
  - BRIDGE-TARGETS
  - BRIDGE-TRANSFORMS
  - BRIDGE-TEXT
  - CORE-UTILS
  - BRIDGE-THREAD
---

# Animated text

## Purpose

`AnimatedText` is a text control for character effects on long text. It lays its own text out as a `TextBlock` would and shows it through composition visuals, one per glyph, which cost far less per animated frame than the controls of a `TextSplitter` (BRIDGE-TEXT). Its `Glyphs`, `Words` and `Lines` are `GlyphPiece` objects: animation targets with a fixed set of members, not controls.

## Requirements

### Layout and drawing

- **BRIDGE-ANIMATEDTEXT-001** — `AnimatedText` shall measure and arrange to the size of a `TextBlock` with the same text, font properties, wrapping, alignment, line height, letter spacing, font features, padding and flow direction, layout rounding included.
  - Tests: `AnimatedTextTests.AtRestItHasTheSizeAndDrawingOfATextBlockWithTheSameProperties`
- **BRIDGE-ANIMATEDTEXT-002** — At rest it shall draw pixel-identically to that `TextBlock`, with a gradient `Foreground` running across each line as it does there, apart from ink past the bounds, which a `TextBlock` clips and an `AnimatedText` shows.
  - Tests: `AnimatedTextTests.AtRestItHasTheSizeAndDrawingOfATextBlockWithTheSameProperties`, `AnimatedTextTests.AGradientRunsAcrossEachLineAsOnATextBlock`
- **BRIDGE-ANIMATEDTEXT-003** — A pointer anywhere in its bounds shall be over the control.
  - Tests: `AnimatedTextTests.ThePointerReachesItAnywhereInItsBounds`
- **BRIDGE-ANIMATEDTEXT-004** — The control's automation name shall be its text, and glyphs shall not appear in the automation tree.
  - Tests: `AnimatedTextTests.ItsAutomationNameIsItsTextAndItsGlyphsAreNotInTheTree`

### Pieces

- **BRIDGE-ANIMATEDTEXT-005** — `Glyphs` shall hold one glyph per grapheme cluster that is not whitespace, in reading order whatever the flow direction, except that graphemes shaped together into a ligature shall be one glyph with the text of them all.
  - Tests: `AnimatedTextTests.PiecesAreInReadingOrderAndKnowTheirWordAndLine`, `AnimatedTextTests.RightToLeftFlowKeepsReadingOrderWhereItMovesTheGlyphs`, `AnimatedTextTests.ALigatureIsOneGlyphWithTheTextOfAllItsCharacters`
- **BRIDGE-ANIMATEDTEXT-006** — `Words` shall hold one word per run of non-whitespace on a line, and `Lines` one line per laid-out line, blank ones included.
  - Tests: `AnimatedTextTests.PiecesAreInReadingOrderAndKnowTheirWordAndLine`
- **BRIDGE-ANIMATEDTEXT-007** — Each piece shall carry its index in its list, its text, its line's index, its index among its kind on that line, and the index of its word, which for a line is that of its first word.
  - Tests: `AnimatedTextTests.PiecesAreInReadingOrderAndKnowTheirWordAndLine`
- **BRIDGE-ANIMATEDTEXT-008** — A glyph's `Slot` shall be the box the text layout gives its characters, in the control's coordinates, a word's the union of its glyphs' slots, and a line's the line's box without trailing whitespace.
  - Tests: `AnimatedTextTests.SlotsAreWhereTheLayoutPutsTheText`, `AnimatedTextTests.PiecesAreInReadingOrderAndKnowTheirWordAndLine`
- **BRIDGE-ANIMATEDTEXT-009** — `GlyphAt` shall return the glyph whose slot contains the point, or null.
  - Tests: `AnimatedTextTests.GlyphAtFindsTheGlyphWhoseSlotHoldsThePoint`

### Rebuild and effects

- **BRIDGE-ANIMATEDTEXT-010** — When the text, the available width or a property that affects layout changes, the control shall replace its pieces after the layout pass, once however many changed.
  - Tests: `AnimatedTextTests.ALayoutChangeReplacesTheGlyphsOnceAndRunsTheEffectsAgainKeepingTheirTime`, `AnimatedTextTests.AWidthChangeReplacesTheGlyphsOnlyWhenItMovesText`
- **BRIDGE-ANIMATEDTEXT-011** — When `Foreground`, the size or position of the control without moving its text inside it, or its width while every line keeps its text and its start, changes, the control shall keep its pieces. Justified text moves with any width change.
  - Tests: `AnimatedTextTests.AForegroundAHeightOrAPositionChangeKeepsTheGlyphs`, `AnimatedTextTests.AWidthChangeReplacesTheGlyphsOnlyWhenItMovesText`
- **BRIDGE-ANIMATEDTEXT-041** — The control shall replace its pieces at most once per frame: a layout pass that would replace them again before the next frame shall have them replaced, and the effects run, once at the start of that frame, from the latest layout.
  - Tests: `AnimatedTextTests.LayoutsWithinOneFrameReplaceTheGlyphsOnceAndTheLatestAtTheNextFrame`, `GlyphRevealThreadTests.NewGlyphsGoOnAtTheTimeTheOldOnesHadReached`
- **BRIDGE-ANIMATEDTEXT-038** — While the control is in the visual tree it shall follow changes to its `Foreground` brush itself, gradient stops included, so that a UI-thread animation of `Foreground` draws as on a `TextBlock`.
  - Tests: `AnimatedTextTests.AnAnimationOfItsForegroundDrawsAsOnATextBlock`, `AnimatedTextTests.AForegroundBrushChangedInPlaceIsFollowedWhileTheControlIsShown`
- **BRIDGE-ANIMATEDTEXT-039** — The control's own `Foreground` shall have no counterpart on the compositor, whose brush glyphs cannot draw: an animation of it plays on the UI thread under `PreferCompositor` and throws under `Compositor`. While one it inherits plays there, the text shall keep the last color it had, and take the animation's when that has ended.
  - Tests: `AnimatedTextTests.AForegroundIsDrawnWhicheverThreadIsAskedFor`, `AnimatedTextTests.AnInheritedForegroundThatPlaysOnTheCompositorShowsOnceItHasEnded`
- **BRIDGE-ANIMATEDTEXT-012** — When the control leaves the visual tree it shall release its visuals and keep its pieces, and when it is attached again, in the same window or another, it shall show the same pieces unless the layout has changed.
  - Tests: `AnimatedTextTests.AttachingAgainShowsTheSameGlyphs`, `AnimatedTextTests.RemovingItBeforeItsGlyphsAreMadeLeavesThemForTheNextTime`
- **BRIDGE-ANIMATEDTEXT-013** — `AddEffect` shall run the effect at once when the pieces exist and again after each time they are replaced, running the `Action` it returned before that.
  - Tests: `AnimatedTextTests.ALayoutChangeReplacesTheGlyphsOnceAndRunsTheEffectsAgainKeepingTheirTime`, `AnimatedTextTests.AnEffectAddedBeforeTheFirstLayoutWaitsForTheGlyphs`
- **BRIDGE-ANIMATEDTEXT-014** — The `Timer` overload of `AddEffect` shall hand the returned timer's playback position to the timer its next run creates (`Utils.KeepTime`).
  - Tests: `AnimatedTextTests.ALayoutChangeReplacesTheGlyphsOnceAndRunsTheEffectsAgainKeepingTheirTime`
- **BRIDGE-ANIMATEDTEXT-036** — The `ThreadedAnimation` overload of `AddEffect` shall have the animation its next run creates go on, on whichever thread each plays, as long after its creation as the last one had got, every piece after its own delay. One that was turned back shall go on back.
  - Tests: `GlyphRevealThreadTests.NewGlyphsGoOnAtTheTimeTheOldOnesHadReached`, `GlyphRevealThreadTests.ShownAgainMidHeldHideTheExitPlaysBackFromWhereItStands`, `AnimatedTextTests.AWaveAddedAsAnEffectGoesOnOverTheGlyphsAResizeMakes`
- **BRIDGE-ANIMATEDTEXT-042** — When the last animation of that overload had finished, the one its next run creates shall finish at once at the same end, on either thread: every new piece at its end values, or at its start for one that was turned back, however long its own run is.
  - Tests: `AnimatedTextTests.ARevealThatHasFinishedStaysFinishedOverTheGlyphsAResizeMakes`
- **BRIDGE-ANIMATEDTEXT-040** — `RemoveEffect` shall forget the effect registered with that delegate and undo its current run: run the `Action` it returned, or revert the `Timer` or `ThreadedAnimation`; later replacements shall not run it.
  - Tests: `AnimatedTextTests.ARemovedEffectIsUndoneAndNotRunAgain`

### Members

- **BRIDGE-ANIMATEDTEXT-015** — Each glyph, word and line shall animate by name through `X`, `Y`, `Scale`, `ScaleX`, `ScaleY`, `Rotate`, `RotateX`, `RotateY` and `Opacity`, written to its composition visual, and through `SkewX`, `SkewY` and `Foreground`, drawn by its glyphs. Angles take units as BRIDGE-TRANSFORMS-011 states, `Scale` multiplies the axis scales, and `Opacity` is clamped to 0–1.
  - Tests: `GlyphMemberTests.MembersAreWrittenToTheCompositionVisual`, `GlyphMemberTests.GlyphsStaggerAndPlayInATimeline`
- **BRIDGE-ANIMATEDTEXT-016** — `SkewX`, `SkewY` and `Foreground` shall reach the render thread in one message per control per frame, however many pieces change; the other members shall send none.
  - Tests: `GlyphMemberTests.DrawnMembersReachTheRenderThreadInOneMessageAFrame`, `GlyphMemberTests.ComposedMembersSendNoMessage`
- **BRIDGE-ANIMATEDTEXT-017** — A glyph, word or line with any mix of transform members shall be drawn as a control in its slot with the same shorthands is.
  - Tests: `GlyphMemberTests.AMixOfMembersDrawsAsTheSameShorthandsOnAControl`, `GlyphMemberTests.ASkewOfAWordOrLineSkewsItsGlyphsTogether`
- **BRIDGE-ANIMATEDTEXT-018** — Animating an unknown member shall throw `ArgumentException`, listing the members.
  - Tests: `GlyphMemberTests.AnUnknownMemberThrowsListingTheMembers`
- **BRIDGE-ANIMATEDTEXT-022** — A glyph shall be drawn in its own `Foreground`, or else its word's, its line's or the control's, whichever comes first.
  - Tests: `GlyphMemberTests.APieceDrawsInItsOwnForegroundOrThatOfWhatHoldsIt`
- **BRIDGE-ANIMATEDTEXT-023** — Reverting a member shall return it to rest, whatever it held before the animation, and `Foreground` to following what holds the piece.
  - Tests: `GlyphMemberTests.ARevertReturnsEveryMemberToRest`, `GlyphMemberTests.APieceDrawsInItsOwnForegroundOrThatOfWhatHoldsIt`
- **BRIDGE-ANIMATEDTEXT-024** — An animation of pieces shall follow `WhenDetached` with their control, and the pieces shall show where their members stand when the control is attached again.
  - Tests: `GlyphMemberTests.DetachingPausesAndAttachingAgainResumesOnTheSamePieces`
- **BRIDGE-ANIMATEDTEXT-025** — A drawn member shall never be cut off by where the glyph was drawn before.
  - Tests: `GlyphMemberTests.ADrawnMemberIsNeverCutOffOnTheFrameItTrails`

### Snapshots and masks

- **BRIDGE-ANIMATEDTEXT-026** — When Avalonia renders the control into a bitmap (a `Presence` ghost, a `Connected` flight) or a `VisualBrush`, the control shall draw its text there, each piece where its members put it.
  - Tests: `GlyphMemberTests.AMixOfMembersDrawsAsTheSameShorthandsOnAControl`, `GlyphMemberTests.APresenceGhostShowsTheTextWithItsMembers`, `GlyphMemberTests.AVisualBrushShowsTheText`
- **BRIDGE-ANIMATEDTEXT-027** — The bridge shall be able to draw one piece alone at its slot, with its own members and without the motion of its word and line.
  - Tests: `GlyphMemberTests.APieceCanBeDrawnAloneAtItsSlot`
- **BRIDGE-ANIMATEDTEXT-028** — While the bridge masks the lines, which it does not by default, each line shall be clipped to its slot while the line moves behind it.
  - Tests: `GlyphMemberTests.MaskedLinesMoveBehindTheirSlots`

### Render thread

- **BRIDGE-ANIMATEDTEXT-019** — A compositor animation of glyphs, words or lines shall carry every member, draw what the same animation on the UI thread draws, and go on while the UI thread is blocked.
  - Tests: `GlyphThreadTests.EveryMemberDrawsAsOnTheUIThread`, `GlyphThreadTests.EveryTimingDrawsAsOnTheUIThread`, `GlyphThreadTests.AGradientForegroundDrawsAsOnTheUIThread`, `GlyphThreadTests.ADrawnSkewKeepsStepWithATranslationInAFreeze`, `GlyphThreadTests.AWaveGoesOnWhileTheUIThreadIsBlocked`
- **BRIDGE-ANIMATEDTEXT-020** — Under `PreferCompositor`, glyph animations shall play on the render thread unless they combine (BRIDGE-THREAD-080) with one playing on the UI thread, or a setting, member or brush cannot play there, `ImmediateRender` false with a delay included (BRIDGE-THREAD-090). One that would take a composition property over from an animation still moving another member of it there, as an `X` does from a `Y`, shall play on the UI thread and take that animation along (BRIDGE-ANIMATEDTEXT-037).
  - Tests: `GlyphThreadTests.TheThreadIsChosenAsForVisuals`, `GlyphThreadTests.PreferringTheCompositorJoinsWhatItCombinesWithOnTheUIThread`, `GlyphRevealThreadTests.AHoverWaveThatMeetsAnEntranceJumpsNowhereAndLeavesEveryGlyphAtRest`
- **BRIDGE-ANIMATEDTEXT-021** — Glyphs animated together that start alike and differ only in their delay shall share one set of tracks; function values that differ per glyph compile on their own.
  - Tests: `GlyphThreadTests.GlyphsThatDifferOnlyInDelayShareTheirTracks`, `BridgeAllocationTests.AWaveOnTheRenderThreadStaysWithinBudget`
- **BRIDGE-ANIMATEDTEXT-029** — While glyphs play on the render thread, the work of the UI thread per frame shall not depend on how many there are.
  - Tests: `GlyphThreadTests.OneClockTicksHoweverManyGlyphsPlay`, `BridgeAllocationTests.AWaveOnTheRenderThreadStaysWithinBudget`
- **BRIDGE-ANIMATEDTEXT-030** — `Pause`, `Resume`, `Play`, `Seek`, `Reverse`, `Alternate`, `Speed`, `Restart`, `Complete`, `Cancel`, `Revert`, `Then` and a scope shall act on pieces as on visuals (BRIDGE-THREAD), a revert returning members to rest (BRIDGE-ANIMATEDTEXT-023).
  - Tests: `GlyphThreadTests.PlaybackControlDrawsAsOnTheUIThread`, `GlyphThreadTests.ReversingAWaveWalksEveryGlyphHomeFromWhereItIs`, `GlyphThreadTests.ItsScopeRevertsItAndThenResolvesWhenTheLastGlyphIsDone`, `ScopePruningTests.RevertedBridgeRevertiblesArePrunedFromTheirScope`, `ScopePruningTests.AnimatedTextSwapsInsideAScopeStayBounded`
- **BRIDGE-ANIMATEDTEXT-031** — When an animation on either thread starts writing a member that one on the other thread plays, it shall take the member over from where it is drawn, its own delay included, and the other shall go on with the rest of its members and pieces. One on the compositor takes over the whole composition property the member feeds.
  - Tests: `GlyphThreadTests.AUIThreadAnimationTakesAMemberOverFromWhereItIsDrawn`, `GlyphThreadTests.ACompositorAnimationTakesAMemberOverFromWhereTheUIThreadHasIt`, `GlyphThreadTests.ACompositorAnimationThatLosesEveryMemberEndsWithoutCompleting`, `GlyphRevealThreadTests.AHoverWaveThatMeetsAnEntranceJumpsNowhereAndLeavesEveryGlyphAtRest`
- **BRIDGE-ANIMATEDTEXT-037** — When the UI thread writes a member of a piece that combines (BRIDGE-THREAD-080) with what a compositor animation plays of it, whoever started either, the UI thread shall draw that piece's part of the compositor animation from then on, whole, from where it is drawn and without a jump. Its time, playback control, callbacks and handle stay with the animation, whose other pieces stay on the render thread.
  - Tests: `GlyphRevealThreadTests.AHoverWaveThatMeetsAnEntranceJumpsNowhereAndLeavesEveryGlyphAtRest`, `GlyphRevealThreadTests.OnlyTheGlyphsAWaveReachesMoveToTheUIThread`, `GlyphThreadTests.WhatAUIThreadAnimationTakesAlongDrawsAsOnTheUIThread`
- **BRIDGE-ANIMATEDTEXT-032** — Reading a member, and a snapshot of the control, shall give where the render thread draws the piece.
  - Tests: `GlyphThreadTests.ReadingAndSnapshotsShowWhereThePieceIsDrawn`
- **BRIDGE-ANIMATEDTEXT-033** — When the control is attached again, the tracks of its pieces shall start again from where their animation's clock stands. The clock keeps time meanwhile, except that a loop without a piece left to show stops until one is shown.
  - Tests: `GlyphThreadTests.AttachingAgainStartsTheTracksFromTheClock`, `GlyphThreadTests.AnAnimationThatStartsWhileTheControlIsDetachedWaitsForIt`
- **BRIDGE-ANIMATEDTEXT-034** — A compositor animation of pieces the control has replaced shall change nothing on screen; a finite one completes and a loop stops.
  - Tests: `GlyphThreadTests.ReplacedPiecesLetGoOfTheirAnimations`
- **BRIDGE-ANIMATEDTEXT-035** — A glyph shall ask for animation frames only while a drawn member of it, its word or its line plays and the control is shown.
  - Tests: `GlyphThreadTests.AGlyphAsksForNoFramesOnceItsDrawnMembersAreDoneOrOutOfSight`

## Invariants

- Every glyph belongs to one word and every word to one line, and their visuals nest the same way.
- The pieces match the last layout whenever effects run.

## Edge cases

- The piece lists are empty until the control has been laid out in the visual tree.
- Until a replacement put off to the next frame (BRIDGE-ANIMATEDTEXT-041), the control shows its last pieces in its new bounds, so a window painted at once during a drag can show the previous line breaks for that paint.
- A word broken across lines is a word on each of them.
- Lines that do not fit the control's height are not laid out, as in a `TextBlock`, so they have no pieces.
- A skew or `Foreground` change written by the UI thread, the control's own included, is drawn one compositor frame after it, and so trails the composed members written with it by a frame. Played on the render thread they are in step from their second frame on.
- `X` and `Y` are one composition property, as the three scales, the three rotations and the two skews are, so an animation that is forced onto the compositor and takes over one of them leaves the others standing where they were.
- A piece that has moved to the UI thread stays there until its animation ends, is replaced or starts over new pieces, a loop included.
- On the render thread each piece loops by itself, and `Seek` and `Restart` put every piece at the same time of its own run, which drops the stagger, as for visuals (BRIDGE-THREAD). On the UI thread a staggered loop repeats as a whole.
- After a `Seek` or `Restart` has dropped the stagger, new pieces have it again.
- The skew of a word or line is applied inside its glyphs' own transforms, so a glyph that also moves or turns on its own does so unskewed, where a control inside a skewed one would not.
- A snapshot shows the members as the UI thread holds them when it is taken, cropped to the control's bounds as any control's is.
- Writes to pieces the control has replaced change nothing.
- An image brush as `Foreground` covers each glyph rather than the line, and a brush with no immutable form (a visual or drawing brush) draws nothing.

## Threading and lifetime

- Properties, pieces and effects are used on the UI thread; each glyph's handler draws on the render thread from immutable glyph runs and brushes. The buffer of changes a frame's message carries belongs to one thread at a time: the UI thread fills it, and takes it back once the render thread has marked it done. Replaced glyph runs are released on the render thread, which may still be drawing them.
- Pieces that have moved to the UI thread are drawn by one timer per animation, which runs after its clock and only while any has moved.
- Where a piece stands during a compositor animation is worked out from the clock when something asks, so the members the UI thread holds are stale until then. Tracks and brushes handed to the render thread are immutable.
- The control holds its visuals, and listens to its `Foreground` brush, only while it is in the visual tree, so a brush shared as a resource does not keep it alive. A piece holds its control, so nothing else has to map one to the other.

## Reduced motion

- Not affected: showing text is not motion. The animations built on it state their own reduced forms.

## Allocation

- Building the pieces is not on the tick path. Text shaped for measuring is reused for arranging.
- The long text: 2,303 characters of Inter 20 px wrapped at 800 px, `Y` and `Opacity` animating on all 1,824 glyphs (Release, headless Skia, medians):

  | | `AnimatedText` | `TextBlock` and its `TextSplitter` |
  |---|---:|---:|
  | build and layout | 4.4 ms, 7.3 MB | 24 ms, 21 MB |
  | memory held | 7.1 MB | 13.0 MB |
  | UI thread per frame | 0.24 ms | 3.1 ms |
  | whole frame, drawing included | 4.1 ms, 0.36 MB | 7.7 ms, 1.54 MB |
  | UI thread per frame, played on the render thread | 0.01 ms, 0 bytes | |

  A `TextBlock` lays the text out in 1.4 ms and draws a frame of it in 2.1 ms. Of the memory, 3.5 MB is Avalonia's visual for each glyph on both threads, 0.8 MB the containers of the 480 words, and the rest the pieces with their members, the glyph runs, which snapshots draw too, and the handlers.
  - Pinned, the times apart, by `BridgeAllocationTests.ALongTextStaysWithinBudget`.
- Writing a number member allocates nothing per glyph. A `Foreground` frame costs about 135 bytes per animated piece: recoloring the codec's brush, and an immutable copy for the render thread. The compositor adds about 160 bytes per glyph it redraws.
  - Pinned by `BridgeAllocationTests.AnAnimatedGlyphTicksWithinBudget`.
- Starting a staggered `Y` and `Opacity` wave on all of those glyphs on the render thread takes 1.8 ms and 2.5 MB, or 1 µs and 1.4 KB per glyph. `X`, `Y` and `Opacity` under `OutBack` take 1.5 KB and `SkewX` and `Foreground` 0.7 KB, also in 1 µs or less. Most of it is Avalonia's copy of the animation for each visual. Values of their own cost each glyph about 40 KB and 41 µs when they have to be sampled, and 9 KB and 3.5 µs when they compile exactly. While it plays, the UI thread allocates nothing, nor does drawing number members of the pieces it has taken along.
  - Pinned, the times and the values of their own apart, by `BridgeAllocationTests.AWaveOnTheRenderThreadStaysWithinBudget`, `BridgeAllocationTests.GlyphsTakenAlongToTheUIThreadTickWithoutAllocating`.

## Provenance

- No upstream counterpart. `AddEffect` follows BRIDGE-TEXT's.

## Decisions

- **Glyphs are composition visuals.** Reason: the frame cost of animated text is the property system each Avalonia visual carries (for 1,824 moving characters, 4.7 ms per frame as lean `Control`s and 4.6 ms as bare `Visual`s, both with 1.56 MB of garbage), which composition visuals drop (1.9 ms, 0.41 MB) while keeping a per-glyph object for slots, staggers and line containers. Rejected: a lean `Control` or `Visual` per glyph, which is what `TextSplitter` uses for compatibility and does not cut the frame cost; one control drawing every glyph, cheapest when everything moves (1.1 ms), which re-records all the text every frame however few glyphs move and has no per-glyph visual for compositor animations or line clipping.
- **A separate control, not a splitter mode.** Reason: composition glyphs cannot be what the splitter's pieces are (controls in `Chars`, style classes, input targets, any property by name, `Path` outlines), and a mode would make the splitter's API mean two things. Rejected: rebasing `TextSplitter` on composition visuals, which breaks the TypeLab and Typography interactions, class styling and per-piece effects.
- **The control owns its text and layout.** It lays out its own `TextLayout` and draws only through its glyphs. Reason: there is no host to hide, cover or hand back, so none of the splitter's covers apply, and the glyphs are by construction where the text is.
- **Glyphs come from the shaped runs.** Reason: a resting `AnimatedText` draws exactly like a `TextBlock` with the same properties, including the contextual alternates and ligatures the splitter's per-piece shaping loses.
- **A glyph draws in its run's space.** A cluster keeps its place in the shaped run, its visual sits at the control's origin, and a gradient is fixed where the whole run would have it. Reason: glyph positions and gradient colors then come out of the same arithmetic as the `TextBlock`'s, so they are identical rather than a rounding step apart. Rejected: a visual offset to each slot, whose glyphs could be shared between equal characters but can fall on another subpixel position.
- **Whitespace has no glyph.** Reason: there is nothing to see move, the count drops by a fifth (1,824 of 2,303 characters in the probe text), and indexes and staggers then equal those of `TextSplitter.Chars`.
- **A ligature is one glyph.** Its piece has the text and slot of every character in it. Reason: its ink is one shape that cannot be divided between characters. Rejected: a piece per character with all the ink in the first, which keeps the splitter's count but gives effects pieces that show nothing; shaping without ligatures, which changes the text at rest. Consequence: from the first ligature on, indexes are lower than in `TextSplitter.Chars`.
- **Words and lines are containers.** A line's visual holds its words' and a word's its glyphs'. Reason: a word or line then moves and fades as one without writing to every glyph, and its members combine with its glyphs'.
- **The control does not clip.** Reason: a `TextBlock` clips to its bounds, which would cut glyphs as they leave the line, and the splitter turns that off for the same reason.
- **Pieces are compared by layout, not by property changes.** They are replaced only when the text, typography, wrapping, alignment, origin, or where each line starts in the text and across the control differ from those they were cut with, and for justified text the width. Reason: a control taken out of the tree loses its inherited font values and regains them on its way back, and the animations `WhenDetached` paused still hold its pieces; a window resized only in height does not move the text; and most widths of a drag move none either (5 of 40 one-DIP steps rewrapped the long text below), while every replacement runs the effects over all the glyphs again. Rejected: comparing the width, which replaced the pieces at every step of a drag.
- **At most one replacement per frame, the first at once.** A layout pass that would replace the pieces again in the same frame leaves its layout for an animation frame callback, which replaces them from the latest layout before that frame's layout pass. Reason: Avalonia lays a window out at once for each size message of a drag (`WindowBase.HandleResized`), which can outpace the frames, and a replacement re-runs every effect: a UI-thread wave over the long text took about 45 ms to restart in a Debug build, against 4 ms for the layout. Over 40 one-DIP steps, with each its own frame, the two decisions took a step from 72 ms to 10 ms on average with a UI-thread wave, and from 23 ms to 3 ms on the render thread (Debug, headless). Rejected: deferring every replacement, which shows each text change a frame late, as Avalonia runs animation frame callbacks before the layout pass; debouncing as `TextSplitter` does (BRIDGE-TEXT-017), which leaves the old line breaks in the new width for the whole drag, with no text block underneath.
- **A finished effect stays finished over new pieces.** `ThreadedAnimation`'s time keeping lands the new animation at the end the last one reached. Reason: a finished clock has stopped counting, and on the render thread the clock follows the piece that finishes last, which once every piece has finished is the first one, so the time it gave was short and the reveal played again; and a narrower width adds lines, whose longer stagger would replay the pieces past the old end even with the right time.
- **The whole control takes the pointer.** Reason: an effect that follows the pointer asks `GlyphAt` from the control's own pointer events, which a control that draws nothing itself would not get.
- **Drawn state goes in one message per control per frame.** The control's root visual passes it to the glyphs' handlers on the render thread. Reason: `SendHandlerMessage` per glyph per frame would allocate per glyph again. Rejected: mutable state shared with the render thread, which can tear mid-frame.
- **What a glyph draws changes with its bounds.** The handler keeps a message's state until the compositor next asks for its bounds. Reason: the compositor reads the bounds before it delivers messages, so a skew drawn at once would be cut off at the edge of the old ones, and shown whole only a frame later; trailing by one frame is not visible, a flickering edge is. Rejected: carrying the skew in the visual's `Size`, which arrives with the composed members but has no room for a glyph, word and line skew at once.
- **A frame's message is filled at the commit.** It is sent on the first drawn write and filled by a callback of the commit that carries it, with one entry per changed glyph. Reason: a glyph whose skew, color and line all change in a frame is worked out once, and a message sent from such a callback would only leave with the next commit.
- **`Rotate` joins the 3D turn's quaternion.** Beside `RotateX` or `RotateY` the angle is part of `Orientation`, after them, and `RotationAngle` is 0. Reason: the compositor applies `RotationAngle` before `Orientation`, where the shorthands turn a control in 3D first (BRIDGE-TRANSFORMS-003). Alone it stays in `RotationAngle`, which a key frame track can turn through more than half a turn.
- **A word or line skews through its glyphs.** Each glyph is drawn with its own skew, then its word's, then its line's, each about its own center. Reason: the words and lines are container visuals, which draw nothing to skew. Rejected: undoing the glyph's composed transform around the word's skew, which would be exact for glyphs that move on their own but would need a message for every one that does, each frame.
- **A revert goes to rest, not to the value before.** Reason: the transform shorthands do on a control, and a held earlier animation would otherwise leave a glyph displaced.
- **The control draws its text wherever composition visuals do not show.** Avalonia renders a control into a bitmap or brush inside transforms it has pushed and gives the compositor a bare context, which is how the two are told apart. Reason: a ghost, a connected flight and a `Marquee`'s mirrors would be blank. Each glyph keeps its `GlyphRun` for this. Rejected: a custom draw operation that only an immediate context runs, as `LottieView` uses, which leaves a `VisualBrush` blank.
- **Every line has a container around it.** It clips only while the lines are masked. Reason: one visual per line costs next to nothing, and switching a mask on or off then keeps the visuals and what animates them.
- **Members over arbitrary properties.** Reason: a glyph has no property system to resolve names against, and a fixed member table keeps the adapter AOT-clean and its writes allocation-free. An unknown member name throws, listing the members.
- **The name is `AnimatedText`.** Reason: it says what the control is for, in the words people search with; its pieces keep the names of what they are (`GlyphPiece`, `Glyphs`, `Words`, `Lines`). Rejected: `GlyphText`, its name before release, which says how it is built; `AnimatableTextBlock`, which suggests it derives from `TextBlock`; `MotionText`, which reads as part of `Motion`; `KineticText`, which sounds like an effect.
- **Skew is drawn, not composed.** `CompositionVisual` offers no skew and no public matrix (Avalonia 12.2.2), so the handler applies it about the glyph's center, innermost, which has to look like the same shorthands on a control. Its render bounds grow with the skew. Rejected: reaching the internal transform matrix, which would also replace the members composed beside it.
- **Drawn members play on the render thread through the handler.** For a compositor animation the handler gets the resolved tracks once and reads them at `CompositionNow` on its own animation frames. Reason: `SkewX`, `SkewY` and `Foreground` have no composition property to key, and without this one drawn member would send a whole effect to the UI thread. Avalonia times key frames from the commit that carries them, so the handler reads the same commit's time, and it moves in the pass of the frame that evaluates key frames, before bounds are read, so the two are in step. Rejected: timing from when the message arrives, up to a frame later than the key frames; the UI thread as a fallback, which the spike (`ADrawnSkewKeepsStepWithATranslationInAFreeze`) showed unnecessary.
- **A drawn color blends between samples.** The handler gets the immutable brushes the UI thread's codec gives at 100 points an iteration and blends neighbors. Reason: the codec works on UI-thread objects, and showing the nearest sample would step visibly in a long run. A change of brush kind switches at the sample where it happens.
- **The compositor's rules carry over.** Ownership per member, the mirror that keeps time, playback control, `Then`, and one thread per element while animations combine (BRIDGE-THREAD) hold for a glyph as for a visual. Reason: one model to learn, and a glyph is cheaper than a visual, not different.
- **Glyphs that start together share their tracks.** Two glyphs whose animation differs only in its delay use one compiled track. Reason: a sampled start costs about 63 KB per target (BRIDGE-THREAD), which 1,800 glyphs cannot each pay. Function values that differ per glyph compile on their own. A glyph under way plays the same track from a negative delay, so a pause, a seek and an attach compile nothing, and a reversal or a new speed compiles once. Rejected: recompiling what each glyph has left, as for a visual.
- **One clock ticks for all the pieces of an animation.** It is the one that finishes last, and how far ahead of it each piece is tells where that piece stands when something asks. Reason: a mirror per glyph would keep the UI thread paying per glyph, which moving the wave off it is meant to end.
- **A sampled track on one line is sent as three key frames.** An easing reads the samples. Reason: Avalonia copies every key frame for every visual, 7 KB per glyph for an `X`, `Y` and `Opacity` run under `OutBack`.
- **An even there-and-back run is one cycle.** Reason: Avalonia ends an alternating animation on its last key frame whichever way it was going, so it would jump to the far end as it finished.
- **A member has one owner.** A piece knows which compositor animation plays each of its composition properties, and the first write from the UI thread takes the member from it and the drawing of what is left ("What the UI thread writes takes the piece along"), while a compositor animation that starts removes the UI-thread tweens. Reason: on a control a render transform and a composition transform multiply, but a glyph has only its composition visual, where a direct write ends the running track and a tween left running would end it every frame. Rejected: the registry that visuals use, a table per glyph.
- **What the UI thread writes takes the piece along.** A write to a member that combines with a compositor animation's has the UI thread draw that animation's part of the piece from the animation's own clock. Reason: a hover wave on `X` would otherwise end an entrance's `Y` where it stood, as both feed one composition property, and leave the glyph there. It goes by the write rather than by who starts what, as waves are started through code, where BRIDGE-THREAD-087 only knows an element's own motion. Rejected: a UI-thread animation per piece, which would resolve random values again and needs its own playback beside the clock's; moving every piece of the animation, which takes a whole paragraph off the render thread for one hovered glyph.
- **A wave that would strand another member prefers the UI thread.** Reason: the render thread has one track per composition property, so an `X` there cannot run beside an entrance's `Y`. Rejected: compiling the rest of the entrance into the wave's track, which gives every glyph tracks of its own.
- **Effects are removed by the delegate given, not a handle.** `RemoveEffect` takes the delegate passed to `AddEffect`. Reason: keeps `AddEffect` fluent. Rejected: returning a handle from `AddEffect`.
- **New pieces go on by elapsed time, not by progress.** `Utils.KeepTime`, which takes a `Timer`, hands over the iteration and the progress in it. Reason: every piece on the render thread loops by itself, and a text of another length makes a staggered run longer, so the same progress is another moment of the wave.
- **The glyph-only members pass only when the targets are known.** `CanAnimateOnCompositor`, which sees no targets, goes on answering for controls, and `Animate` and `AnimateOnCompositor` check pieces against their member table. Reason: a control has no skew or 3D turn there, and its answer must not depend on what else exists. Rejected: an overload that takes targets, which nothing needs yet.
- **A loop out of sight stops its clock.** Reason: the engine would tick it, and through it keep the replaced pieces and their control alive, with nothing to show. A finite run goes on, so that `Then` still resolves when a resize replaces the pieces, as on the UI thread.
- **Reveals play on the glyphs.** The text reveals accept an `AnimatedText` wherever they accept a `TextBlock`. Reason: long text is where a split costs most, and a control no recipe accepts would be found by nobody.
- **Blur and clip per glyph stay out.** Reason: nothing needs them yet, and a blur per glyph is a filter pass per glyph. `LineRise` clips whole lines, which the line containers do.
- **`GlyphAt` tests slots, not ink.** Reason: pointer effects want the nearest letter to react without gaps, and a slot does not move while its glyph animates.

## Non-goals

- Style classes on glyphs, arbitrary Avalonia properties or bindings on glyphs, glyphs as input elements, `Path` outlines, warps, and blur or clip per glyph. `TextSplitter`, whose pieces are controls, has them.
- Text decorations, a background, trimming and inlines.

## Open items

- A loop does not return to the render thread once nothing on the UI thread combines with it any more, as a control's does (BRIDGE-THREAD-088), so an idle wave moves there glyph by glyph as the pointer passes.
- No embedded test font covers a right-to-left script. Right-to-left flow is tested on Latin text, whose punctuation and spaces do form right-to-left runs; shaped right-to-left clusters (Arabic joining, Hebrew marks) are untested.
- A transform of the `Foreground` brush changed in place (the `Angle` of a `RotateTransform` it keeps) is not followed until something else about the brush changes; a `TextBlock` follows it.
- An inherited `Foreground` that plays on the compositor jumps from the first color to the last (BRIDGE-ANIMATEDTEXT-039); a `TextBlock` shows it playing. A control shown first while one plays draws nothing until it ends.
