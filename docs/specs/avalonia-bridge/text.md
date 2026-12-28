---
id: BRIDGE-TEXT
title: Text splitting
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Text
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/Text/TextSplitter.cs
  - MonacoLabs.Presto.Avalonia/Text/TextPiece.cs
  - MonacoLabs.Presto.Avalonia/Text/TextPieceLayouts.cs
  - MonacoLabs.Presto.Avalonia/Text/ShapedRuns.cs
  - MonacoLabs.Presto.Avalonia/Text/PieceEffects.cs
  - MonacoLabs.Presto.Avalonia/Text/SplitTextParams.cs
  - MonacoLabs.Presto.Avalonia/Text/SplitPieceParams.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.Shapes.cs
types:
  - TextSplitter
  - TextPiece
  - SplitTextParams
  - SplitPieceParams
tests:
  - TextSplitTests
  - TextDirectionTests
  - TextPieceTests
  - TextRevealTests
  - ScopePruningTests
upstream:
  - src/text/split.js
  - tests/suites/text.test.js
depends:
  - BRIDGE-INIT
  - BRIDGE-TARGETS
  - CORE-TIMER
  - CORE-ANIMATION
  - CORE-KEYFRAMES
  - CORE-TIMELINE
  - CORE-UTILS
  - CORE-SCOPE
  - CORE-EASES
  - BRIDGE-GLYPHS
  - BRIDGE-ANIMATEDTEXT
---

# Text splitting

## Purpose

Initially ported from anime.js `splitText`. A `TextSplitter` takes a `TextBlock`'s text apart into line, word and character controls laid out inside the block, re-splits when the block's width changes, and runs registered effects over each split. With `Outlines`, character pieces draw the glyph outlines of BRIDGE-GLYPHS instead of text. Per-piece triggers built on the splitter are BRIDGE-TEXTREVEAL. Also specifies `PrestoAvalonia.SplitText`.

## Requirements

### Splitting

- **BRIDGE-TEXT-001** — `SplitText` shall initialize the bridge and, with no parameters, split into word pieces only, without spaces in them.
  - Tests: `TextSplitTests.DefaultsToWordsOnly`
- **BRIDGE-TEXT-002** — When created inside an ambient scope, the splitter shall register with it.
  - Tests: `TextSplitTests.ASplitInsideAScopeIsRevertedWithIt`
- **BRIDGE-TEXT-003** — The splitter shall split at once when the block has a positive width, and otherwise at its first size change.
  - Tests: `TextSplitTests.EffectRunsOnceAfterTheSplit`
- **BRIDGE-TEXT-004** — The splitter shall break the text into lines by measuring a copy of the block with its font family, size, style, weight, stretch, letter spacing, font features, font variations, `FlowDirection`, line height, wrapping and padding at the block's width, trimming trailing whitespace from each line.
  - Tests: `TextSplitTests.SplitsLinesOnly`, `TextSplitTests.SplitsWordsAndLines`, `TextSplitTests.ATabularBlockSplitsOnTabularSlots`, `TextSplitTests.SplitLinesSitOnTheWholeBlocksBaselinesAtItsLineHeight`
- **BRIDGE-TEXT-064** — Every line, word, space and character holding text shall be a `TextPiece` that inherits the block's font family, size, style, weight, stretch, letter spacing, font features, font variations, foreground and text decorations, takes the block's line height as a local value, and is not reached by styles that target `TextBlock`.
  - Tests: `TextPieceTests.APieceTakesTheSplitBlocksTypographyButNotAnAppWideTextBlockStyle`, `TextSplitTests.PiecesTakeTheHostsTypographyOverAnAppWideTextBlockStyle`, `TextSplitTests.AStyledSplitIsAsWideAsItsWholeText`, `TextSplitTests.SplitLinesSitOnTheWholeBlocksBaselinesAtItsLineHeight`
- **BRIDGE-TEXT-067** — A `TextPiece` shall measure and draw as a `TextBlock` with the same text and text properties draws an unwrapped, left-aligned line.
  - Tests: `TextPieceTests.APieceMeasuresAndDrawsLikeATextBlockWithTheSameTextAndProperties`
- **BRIDGE-TEXT-068** — The text pieces of one split with the same text and text properties shall share one shaped layout, which a piece lets go of when a property it was shaped with changes.
  - Tests: `TextPieceTests.IdenticalPiecesOfASplitShareOneShapedLayout`, `TextPieceTests.APieceWhoseFontKeepsChangingHoldsOnlyItsCurrentLayout`
- **BRIDGE-TEXT-069** — Each text or outline piece of a row shall take up the advance that row's text, shaped whole in the block's typography, gives its characters, through a margin of the difference from its own shaped width (on its right, or on its left for a piece shaped right to left), so every piece starts where the unsplit line puts its first character; a glyph cluster shaped across pieces (a ligature) shall be shared among them in proportion to their own widths.
  - Tests: `TextSplitTests.CharPiecesSitWhereTheWholeLineShapesThem`, `TextSplitTests.WordAndSpacePiecesSitWhereTheWholeLineShapesThem`, `TextSplitTests.ASplitRowIsExactlyAsWideAsTheLineItWasMeasuredFrom`, `TextSplitTests.EveryWrappedLinesPiecesSitWhereThatLineShapesThem`, `TextSplitTests.CharsSplitOutOfALigatureShareItsAdvanceInOrder`, `TextSplitTests.AStyledSplitIsAsWideAsItsWholeText`
- **BRIDGE-TEXT-071** — A split block shall draw each piece where the unsplit text draws its characters, unmirrored, under either `FlowDirection` and with runs of both directions in a line. `Lines`, `Words` and `Chars` shall be in reading order.
  - Tests: `TextDirectionTests.LatinWordsInARightToLeftBlockAreNotMirrored`, `TextDirectionTests.OutlinePiecesInARightToLeftBlockAreNotMirrored`, `TextDirectionTests.HebrewSplitByWordsDrawsAsTheUnsplitText`, `TextDirectionTests.ALeftToRightBlocksRowsAreAlignedAsItsLines`, `TextDirectionTests.MixedScriptsKeepTheirVisualOrderInEitherDirection`, `TextDirectionTests.SpacesInsideThePiecesKeepAMixedLinesOrder`, `TextDirectionTests.PiecesAreInReadingOrder`
- **BRIDGE-TEXT-065** — While split, a block whose `LineHeight` is set shall have it covered with NaN at `Animation` priority, so the split keeps the block's height and every line's baseline, and the cover shall be removed on revert.
  - Tests: `TextSplitTests.SplitLinesSitOnTheWholeBlocksBaselinesAtItsLineHeight`
- **BRIDGE-TEXT-005** — `LineHeight` shall be the height of the first measured line, available inside an effect before the pieces are laid out.
  - Tests: `TextSplitTests.MeasuresTheLineHeightBeforeThePiecesAreLaidOut`
- **BRIDGE-TEXT-006** — With `Lines` set, each wrapped line shall become one line piece; with neither words nor characters on, the line piece shall hold the line's text.
  - Tests: `TextSplitTests.SplitsLinesOnly`, `TextSplitTests.SplitsLinesAndChars`
- **BRIDGE-TEXT-007** — With `Words` set, each run of non-whitespace shall become one word piece, with each whitespace run left as an unrecorded text piece between them.
  - Tests: `TextSplitTests.DefaultsToWordsOnly`, `TextSplitTests.SplitsWordsAndLines`
- **BRIDGE-TEXT-008** — With `Chars` set, each grapheme cluster of a word shall become one character piece, nested inside its word piece when words are on too.
  - Tests: `TextSplitTests.SplitsCharsOnly`, `TextSplitTests.SplitsWordsAndChars`, `TextSplitTests.SplitsLinesWordsAndChars`
- **BRIDGE-TEXT-009** — With `IncludeSpaces`, the whitespace pieces shall be dropped and a no-break space appended to every word that is not the last on its line, inside its last character piece when characters are on.
  - Tests: `TextSplitTests.IncludeSpacesKeepsTheFollowingSpaceInsideThePiece`
- **BRIDGE-TEXT-010** — A kind's `Class` shall be added to the style classes of every piece of that kind.
  - Tests: `TextSplitTests.AppliesTheCustomStyleClasses`
- **BRIDGE-TEXT-011** — A kind's `Wrap` shall put each of its pieces inside its own clipping `Border`, while `Lines`/`Words`/`Chars` list the inner pieces.
  - Tests: `TextSplitTests.WrapsEachPieceInAClippingContainer`
- **BRIDGE-TEXT-012** — Every recorded piece shall carry `LineIndexProperty`, the index of the wrapped line it sits on, and its position among its kind's pieces on that line, both set before any effect runs.
  - Tests: `TextSplitTests.EveryPieceKnowsItsLineInsideAnEffect`, `TextSplitTests.StaggerByLineStepsByLineAndByPositionInTheLine`
- **BRIDGE-TEXT-013** (inherited) — While split, the block's `Text` shall be null and its `Inlines` one `InlineUIContainer` whose root keeps the block at the height of its plain text.
  - Tests: `TextSplitTests.SplittingKeepsTheHostTheHeightOfItsPlainText`
- **BRIDGE-TEXT-014** — While split, the block's automation name shall be its text and every piece shall be hidden from automation (`AccessibilityView.Raw`).
  - Tests: untested
- **BRIDGE-TEXT-015** — While split, the block's `ClipToBounds` shall be false at `Animation` priority, so any local or style value comes back on revert.
  - Tests: `TextSplitTests.TurnsOffTheHostClipWhileSplitAndRestoresItOnRevert`, `TextSplitTests.AHostThatDidNotClipStillDoesNotAfterRevert`
- **BRIDGE-TEXT-016** — Only the block's plain text shall be split; inline formatting is not carried onto the pieces.
  - Tests: untested

### Re-split and effects

- **BRIDGE-TEXT-017** — After the first split, a width change shall restart a 150 ms × `Globals.TimeScale` debounce, and when it completes with a width different from the last split the splitter shall split again: cleanups first, then the effects over the new pieces.
  - Tests: `TextSplitTests.EffectRunsAgainWhenTheWidthChanges`, `TextSplitTests.ResizeResplitsWithinTheDebounceInSecondsMode`
- ~~**BRIDGE-TEXT-061**~~ — Removed: rows now take their line's shaped advances (BRIDGE-TEXT-069), so a block sized to its text keeps its width when split and the 1 DIP allowance had nothing left to absorb (`TextSplitTests.ASizeToContentBlockKeepsItsWidthWhenSplitAndIsNotSplitAgain`).
- **BRIDGE-TEXT-018** — `AddEffect` shall run the effect at once when the pieces exist and again after every split, running the `Action` it returned before the next split and on revert.
  - Tests: `TextSplitTests.EffectRunsOnceAfterTheSplit`, `TextSplitTests.CleanupSeesThePiecesItsEffectWasGiven`
- **BRIDGE-TEXT-019** — The `Timer` overload of `AddEffect` shall hand the returned timer's playback position to the timer the next split creates (`Utils.KeepTime`), and revert the last one with the splitter.
  - Tests: `TextSplitTests.TheAnimationAnEffectReturnsKeepsItsTimeAcrossARespilt`, `TextSplitTests.RevertRevertsTheAnimationAnEffectReturned`
- **BRIDGE-TEXT-070** — `RemoveEffect` shall forget the effect registered with that delegate and undo its current run: run the `Action` it returned, or revert the `Timer`; later splits shall not run it.
  - Tests: `TextSplitTests.ARemovedEffectIsUndoneAndNotRunAgain`
- **BRIDGE-TEXT-020** — `Refresh` shall split again at the current width, running the cleanups and then the effects.
  - Tests: `TextSplitTests.RefreshRunsTheCleanupsAndTheEffectsAgain`
- **BRIDGE-TEXT-021** — `Revert` shall stop responding to resizes and text changes, run the cleanups, empty the piece lists, put back the block's current text (its text when the splitter was created, or the last one set from outside since, BRIDGE-TEXT-059) when it is split, and clear the automation name and the clip and line-height overrides. `Revert` on a splitter already reverted shall do nothing.
  - Tests: `TextSplitTests.RevertRunsTheCleanupsAndStopsRespondingToResizes`, `TextSplitTests.RevertRestoresTheOriginalTextBlock`, `TextSplitTests.RevertingAnOldSplitLeavesTheNewOne`, `TextRevealTests.ABoundTextChangedMidRevealResplitsKeepingTheTimeAndEndsOnTheNewTextStillBound`
- **BRIDGE-TEXT-072** — When a block that is already split is split again, the splitter on it shall be reverted first, and the new one shall start from its text.
  - Tests: `TextSplitTests.SplittingASplitBlockRevertsTheFirstAndKeepsTheText`, `TextSplitTests.ABlockSplitTwiceBeforeItHasAWidthKeepsTheSecondSplit`
- **BRIDGE-TEXT-062** — Once reverted, a `TextSplitter` shall count as released to the scope it registered with (CORE-SCOPE); `Refresh` after that shall make it live again and return it to a scope that pruned it (CORE-SCOPE-052).
  - Tests: `ScopePruningTests.ARevertedSplitIsPrunedFromItsScope`, `ScopePruningTests.TextSwapsWithPresenceInsideAScopeStayBounded`, `ScopePruningTests.ABridgeRevertibleRevivedAfterAPruneIsRevertedByItsScope`
- **BRIDGE-TEXT-059** — When the block's `Text` is set by anything other than the splitter, the splitter shall take the new text as its own and, once it has split, split it again at once: cleanups first, then the effects over the new pieces. The split of a `WriteIn`, `Typewriter` or `MorphText` is the exception, here and in -017 and -066: it is not split again, and the recipe ends instead (BRIDGE-RECIPES-150).
  - Tests: `TextRevealTests.ABoundTextChangedMidRevealResplitsKeepingTheTimeAndEndsOnTheNewTextStillBound`
- **BRIDGE-TEXT-066** — When the block's font family, size, style, weight, stretch, letter spacing, font features, font variations or `FlowDirection` change once it has split, or it is attached to the visual tree, the splitter shall check on the dispatcher's next turn and, if the block is in the visual tree and any of them differs from the last split, split again once: cleanups first, then the effects over the new pieces.
  - Tests: `TextSplitTests.ATypographyChangeWhileSplitSplitsAgainAtTheNewSize`, `TextSplitTests.AStyledBlockMovedOutOfTheTreeAndBackKeepsItsPiecesUnlessItsFontChanged`, `TextDirectionTests.AFlowDirectionChangeWhileSplitSplitsAgain`
- **BRIDGE-TEXT-060** — The splitter shall write the block's `Text` only with `SetCurrentValue`, so a binding on it survives the split and the revert.
  - Tests: `TextRevealTests.ABoundTextChangedMidRevealResplitsKeepingTheTimeAndEndsOnTheNewTextStillBound`, `TextRevealTests.ABindingSurvivesARevealWithNoTextChange`
- **BRIDGE-TEXT-054** — `SlotOf` shall return the piece's layout box in the block's coordinates, before transforms, for any piece of the current split, valid from the first effect of that split; for a control that is not a piece of this splitter it shall throw `ArgumentException`. The box shall be where the piece is drawn, under either `FlowDirection`.
  - Tests: `TextDirectionTests.SlotOfIsWhereAPieceIsDrawnInARightToLeftBlock`, `TextSplitTests.SlotOfGivesEachPiecesLayoutBoxInBlockCoordinates`, `TextSplitTests.SlotOfIsValidInsideTheFirstEffect`, `TextSplitTests.SlotOfIsValidInsideTheFirstEffectOnACenteredBlock`, `TextSplitTests.SlotOfIgnoresRenderTransforms`, `TextSplitTests.SlotOfFollowsAResplit`, `TextSplitTests.SlotOfRejectsAControlThatIsNotAPieceOfThisSplit`

### Outline pieces

- **BRIDGE-TEXT-055** — With `Outlines` set, each character piece shall be a `Path` whose `Data` is the character's outline (BRIDGE-GLYPHS-001, shaped with the block's font features) in piece-local coordinates and whose `Fill` is the block's `Foreground` at split time, sized to and placed on the slot a text piece would have had; it is recorded, decorated, hidden from automation and re-split like a text piece.
  - Tests: `TextSplitTests.OutlinePiecesArePathsOnTheSlotsOfTextPieces`, `TextSplitTests.OutlinePiecesAreFilledWithTheBlocksForeground`, `TextSplitTests.AResplitKeepsTheOutlinePieces`
- **BRIDGE-TEXT-063** — When an outline piece's `TextElement.FontVariations` changes, set on the piece or inherited from the block, the piece shall take the outline, contours and measured slot of its character at those variations (BRIDGE-GLYPHS-018), so pieces animated one by one draw their own instance.
  - Tests: `TextSplitTests.OutlinePiecesRedrawAtTheirOwnFontVariations`
- **BRIDGE-TEXT-056** — With `Outlines` set and `Chars` not set, creating the splitter shall throw `ArgumentException`.
  - Tests: `TextSplitTests.OutlinesWithoutCharsThrows`
- **BRIDGE-TEXT-057** — A character whose outline is empty (BRIDGE-GLYPHS-004) shall be split into a text piece as without `Outlines`.
  - Tests: `TextSplitTests.ACharacterWithoutAnOutlineStaysATextPiece`

### Scramble

- ~~**BRIDGE-TEXT-022**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-023**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-024**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-025**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-026**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-027**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-028**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-029**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-030**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-031**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-032**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-033**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-034**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-035**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-036**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-037**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-038**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-039**~~ — Moved to CORE-SCRAMBLE.

### Defaults

- **BRIDGE-TEXT-040** — When `SplitTextParams.Words` is not set, the splitter shall split words, so parameters that set only `Lines` or `Chars` still give word pieces.
  - Tests: `TextSplitTests.SplitsWordsAndLines`, `TextSplitTests.SplitsWordsAndChars`
- **BRIDGE-TEXT-041** — When `SplitTextParams.Lines` or `Chars` is not set, the splitter shall make no pieces of that kind.
  - Tests: `TextSplitTests.SplitsWordsAndChars`
- **BRIDGE-TEXT-042** — When `IncludeSpaces` is not set, it shall be false.
  - Tests: `TextSplitTests.SplitsWordsAndChars`
- **BRIDGE-TEXT-043** — When a kind's `Class` is not set, its pieces shall get no added style class.
  - Tests: `TextSplitTests.WithoutAClassOrWrapThePiecesGetNoStyleClassAndNoClippingContainer`
- **BRIDGE-TEXT-044** — When a kind's `Wrap` is not set, its pieces shall not be wrapped in a clipping `Border`.
  - Tests: `TextSplitTests.WithoutAClassOrWrapThePiecesGetNoStyleClassAndNoClippingContainer`
- **BRIDGE-TEXT-058** — When `Outlines` is not set, it shall be false, so character pieces are text pieces.
  - Tests: `TextSplitTests.SplitsCharsOnly`
- ~~**BRIDGE-TEXT-045**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-046**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-047**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-048**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-049**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-050**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-051**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-052**~~ — Moved to CORE-SCRAMBLE.
- ~~**BRIDGE-TEXT-053**~~ — Moved to CORE-SCRAMBLE.

## Invariants

- A block is split by at most one splitter at a time (BRIDGE-TEXT-072); each piece records the splitter that made it.
- Piece lists are empty whenever the block is not split.

## Edge cases

- With `Lines`, `Words` and `Chars` all null the block is still re-laid out as one plain row per line, with no recorded pieces.
- `Refresh` after `Revert` splits again but no longer follows resizes.
- A `Text` set before the first split only changes the text that split is made from.
- A `Text` set after `Revert` is kept: a second `Revert` does nothing, and a `Refresh` splits that text.
- A piece is shaped alone, so letters of a joining script such as Arabic lose their joined forms in a split by characters.
- A word whose characters are not next to each other on screen, such as one of two scripts, or a Hebrew word whose comma a left-to-right line puts after the next word, is drawn whole where its leftmost character is, and the words after it move along.
- With `IncludeSpaces`, where the line puts a word and the space after it apart, the space overlaps the piece beside the word, whose glyphs stay in place.

## Threading and lifetime

- UI thread only. The resize debounce is an engine timer; the splitter listens to the block's `SizeChanged`, `Text` and font changes and its attachment to the visual tree until reverted. A font check is posted to the UI dispatcher, at most one at a time.
- Splitters and their debounce timer belong to the ambient scope when one is active.

## Reduced motion

- Not affected: splitting is not motion. The animations built on them state their own reduced forms (BRIDGE-TEXTREVEAL, BRIDGE-RECIPES).

## Allocation

- Not on the tick path, except that an outline piece whose `FontVariations` change redraws: one shaped outline, one measured copy and one parsed geometry per change, and a text piece whose font or foreground changes shapes one layout per change, as a `TextBlock` does.

## Provenance

- Pieces are `Control`s inside the block's `InlineUIContainer`, not DOM spans; the piece tree comes from `SplitPieceParams` instead of HTML templates, and upstream's `clone`, `debug`, function templates and `wrap` modes other than clip are not ported.
- Accessibility uses the block's automation name instead of a visually hidden copy.
- The host's clip is turned off while split, because a `TextBlock` clips to its bounds by default and would cut off pieces transformed past the line box, where upstream's spans overflow freely.
- Upstream wraps every effect in `keepTime`; here only the `Timer` overload is, since an `Action` effect has no time to keep.
- `RemoveEffect` has no upstream counterpart, where an effect lasts until `revert`.
- Lines are measured on a styled copy of the block rather than by reading rendered word positions, so no font-ready wait exists.

## Decisions

- **Unset options split words and nothing else.** Without settings the splitter makes plain word pieces, with no line or character pieces, spaces, classes or clipping wrap (BRIDGE-TEXT-040 to 044). Reason: `SplitText(block)` alone then gives pieces to animate, and each option adds one kind of piece or decoration.
- **Effects are removed by the delegate given, not a handle.** `RemoveEffect` takes the delegate passed to `AddEffect`. Reason: keeps `AddEffect` fluent. Rejected: returning a handle from `AddEffect`.
- **Line-aware stagger and line height are public helpers.** `TextSplitter.StaggerByLine` returns a function value stepping by line index and by position in the line, and `LineHeightOf` reads the owning split's `LineHeight` (0 for a non-piece). Both also take the pieces of an `AnimatedText` (BRIDGE-ANIMATEDTEXT). Reason: recipes must say "from one line down" before pieces have bounds, which the Typography sample page had computed by hand.
- **Character effects on long text belong on an `AnimatedText`.** The splitter keeps its control pieces, for effects that need what a control has: style classes, input, any property by name, outlines, blur or clip per piece. Reason: each animated piece pays for a control's property system every frame, which an `AnimatedText`'s composition visuals do not (BRIDGE-ANIMATEDTEXT), but nothing that uses those features could run on them.
- **`SlotOf` instead of a `Measure` API.** `MorphText` captures the old slots, sets the new text, splits it, and FLIPs each new piece from its partner's old slot. Nothing has to be measured offscreen. Rejected: `TextSplitter.Measure(block, text)`, a second layout path that would have to match the real one.
- **The split lays its pieces out itself.** Effects run before the host's next layout pass, so the split measures and arranges its piece tree at the block's padding and text alignment, where the host's arrange puts it. Reason: `SlotOf` and exit ghosts need bounds from the first effect, without forcing a layout pass on the host from inside its own `SizeChanged`.
- **Outline pieces are `Path` controls inside the existing splitter, not a new text control.** Reason: every split-piece feature (stagger, `SlotOf`, re-split on resize, reveal triggers, effects, `Draw`, `MorphTo`) then works on outlines for free, and warps get per-letter stagger for free. Rejected: an `OutlineText` control drawing the whole string as one geometry, which would need its own copy of all of that.
- **An outline piece keeps its flattened contours and its grapheme.** Each outline piece carries the contour model of its outline (BRIDGE-GLYPHS) and the text it stands for, read internally by `"Draw"` and `MorphText` and later by warps and shards. Reason: the outline is read once per split rather than by every feature again, and a `Path` has no `Text` to pair letters by.
- **An outside `Text` change re-splits, and the splitter's own writes keep the binding.** While split, a `Text` the splitter did not write becomes its text and is split at once, keeping an effect's time as a resize re-split does; every write goes through `SetCurrentValue`, and `Revert` puts back the current text. Reason: a bound block then ends showing its current text with its binding intact (a reveal on Tempo's Stats best-day line froze the text it started with). Rejected: ending the reveal at once, which loses the animation of a value that changes during the arrival. The recipes that return the timeline they play on the pieces do end (BRIDGE-RECIPES, "A split that is about to be redone ends the recipe that made it").
- **Pieces take their line's shaped advances through a right margin.** Every text or outline piece gets a right margin of the difference between its characters' advance in the line and its own width (BRIDGE-TEXT-069); one shaped right to left gets it on its left, where right-to-left kerning moves a glyph. Reason: pieces shaped one by one lose the pair kerning between them, so a split by characters drew glyphs up to about 0.5 DIP (Montserrat 18 px) from the unsplit line and they shifted at revert. A margin keeps each piece's `Bounds` on what it draws, so transforms about its center do not move, and works the same for outline `Path`s; the delta is fixed at split time, so a piece whose own font is animated still changes its width. Both widths are shaped in the block's typography, so a style that gives pieces another font keeps the block's kerning delta. Rejected: an advance override in `TextPiece.MeasureOverride`, which narrows `Bounds` and cannot reach outline pieces; a panel placing children at precomputed offsets, which replaces the row `StackPanel`s that effects and `Wrap` build on. Consequence: a local `Margin` set on a kerned piece before the split is replaced, and a style's `Margin` is covered.
- **Split rows are laid out left to right, in visual order.** The root panel gets `FlowDirection.LeftToRight`, and each row's and word's children are added in the order the shaped line draws them, while the piece lists keep reading order. Text pieces override `BypassFlowDirectionPolicies`. Reason: a line's order comes from the bidirectional algorithm, not from one direction for the whole panel. Rejected: only the `BypassFlowDirectionPolicies` override, which stops text pieces mirroring but leaves outline pieces mirrored, `SlotOf` wrong and mixed lines in the wrong order; placing children at computed offsets, since effects and `Wrap` build on the row panels.
- **A piece is shaped in the direction of its lowest embedding level in the line**, which is the block's for a whole line. Reason: a piece shaped alone in the block's direction puts the comma of a Latin word in a right-to-left line on the wrong side, and draws the brackets around it reversed. Levels, positions and advances come from the line as it was wrapped, whose neighbors decide where digits, punctuation and a trailing space go. Only the rows of `IncludeSpaces`, whose spaces differ from the block's, are shaped again.
- **A block whose lines do not start at its left edge aligns its rows itself, with the trailing space of a wrapped line counted.** That is every right-to-left block, and a left-to-right one that is centered or aligned to its end. Avalonia puts that space on the left of a right-to-left line, which starts further right where there is no room for it there, and on the right of a left-to-right one, which when aligned right ends a space short of the edge. Reason: the rows otherwise start at the edge of the widest one, or jump by up to a space at revert.
- **The bridge tests embed a Hebrew font.** `Assets/Fonts` in the bridge test project holds a subset of Noto Sans Hebrew with its OFL license next to it. Reason: visual order and mixed scripts need right-to-left letters, which Inter lacks, and tests must not depend on system fonts.
- **A `FlowDirection` change splits again, as a font change does.** Reason: the pieces hold the order and directions of the split they were made for, where mirrored panels used to follow the block.
- **A new split replaces the old one.** Reason: one split per block is already the limit, and the text is only recoverable from the splitter that holds it. Rejected: throwing, which turns a recipe called twice into a crash; sharing the pieces, since two splits can ask for different ones.
- **A block resizing by its own split is an ordinary resize.** The 1 DIP allowance for a block widened by its own split (BRIDGE-TEXT-061) is removed. Reason: it existed because rows summed independently shaped widths, so a block sized to its text (Title sequence's centered PRESTO) widened by 2 DIPs, re-split itself once and left a timeline animating the pieces it had replaced; with shaped advances the row is the line's width to rounding error, and the allowance would also have swallowed a real resize under 1 DIP.
- **Font features reach the splitter and outlines.** The measuring copy and every outline take the block's `FontFeatures`. Reason: with features ignored, a `+tnum` block split on proportional slots and jumped at revert, in every split recipe.
- **Font variations reach the splitter, and outline pieces follow their own.** The measuring copy takes the block's `FontVariations`, and an outline piece redraws whenever its own `TextElement.FontVariations` changes, through a class handler on `Path`. Reason: Avalonia 12.2's Skia backend draws a text piece in the font's default glyph shapes at the instance's advances, so a variable weight wave over text pieces only changes their spacing, while an outline piece is read at the instance (BRIDGE-GLYPHS-018) and shows it. Rejected: a splitter mode re-reading every piece each frame, which would redraw pieces nothing animates.
- **Text pieces are `TextPiece` controls, not `TextBlock`s.** A `TextPiece` draws one unwrapped line exactly as a `TextBlock` would (BRIDGE-TEXT-067), using the same property objects, so styles, bindings and animations by name reach it as they reached a block piece; it shapes once per change rather than in both measure and arrange, and identical pieces of a split share one shaped layout (BRIDGE-TEXT-068). Reason: on 2,303 characters split into characters, the split and its layout pass fell from about 44 ms to about 18 ms, a re-split from about 56 ms to about 22 ms, and the memory held from 21.8 MB to 12.5 MB. Rejected: a bare `Visual` per piece, which is not an input element (TypeLab's draggable letters, pointer proximity, hit-testing styles), cannot sit in a `Panel` or in `Chars`, and measured the same per-frame cost as a control; composition visuals, whose glyphs cannot be what pieces are today and which have their own control, `AnimatedText` (BRIDGE-ANIMATEDTEXT).
- **Text pieces inherit the block's typography.** Reason: an app style giving every `TextBlock` a font size or foreground outranked the inherited value while pieces were `TextBlock`s, so pieces drew at the style's size and jumped to the block's on revert; `TextPiece`s are reached only by styles that target them, so inheritance gives the block's own values and follows its changes live. The measuring copy, outside the tree, still takes them as local values. Rejected: copying every font value onto each piece, which cost nine local values per piece.
- **The foreground stays inherited.** Text pieces do not copy the block's `Foreground`. Reason: a copy would stop following a theme change or an animation of the block's foreground while split, and effects that color pieces animate above any local value anyway.
- **A font change re-splits on the next dispatcher turn.** Copied font values do not follow the block, so a change to any of them (a responsive class swap) splits again, which also redoes the line breaks. The check waits one dispatcher turn, before the next layout, and compares with the values of the last split. Reason: a block moved out of the tree and back loses its inherited and style font values and regains them, which re-split it at once and replaced the pieces a `TextPath` held; waiting also folds a class swap's several changes into one split. Consequence: animating the block's own font size or variations while it is split re-splits every frame; animate the pieces instead. Rejected: splitting at once, and debouncing like a resize, which leaves the pieces at the old size for the debounce.
- **The block's line height moves to the pieces while split.** Avalonia applies a `TextBlock`'s `LineHeight` to each of its lines, and a split block has one line holding every row, so a block with a line height collapsed to one line's height. The split covers it with NaN (BRIDGE-TEXT-065) and gives it to the text pieces and the measuring copy, so rows, baselines and `LineHeight` match the whole block. Reason: found by the line-position test written with the typography fix.
- **An outline piece is sized by measuring its text.** Its `Width` and `Height` come from measuring the piece's text in the block's font, so its slot is exactly the text piece's, trailing no-break space included. Reason: an outline's bounds are its ink, not the advance and line box that layout needs.

## Non-goals

- Rich text or inline formatting; `TextBox` or other text controls.
- Timeline children that re-point to new pieces after a re-split; effects rebuild instead.

## Open items

- BRIDGE-TEXT-014 disagrees with the code: only the text pieces (`TextBlock`s, and outline `Path`s) are set to `AccessibilityView.Raw`; a word or line piece that holds character pieces is a panel left at `AccessibilityView.Default`, so with `Chars` not every piece is `Raw`. Untested until decided.
- BRIDGE-TEXT-016 needs an owner decision: the splitter reads only `TextBlock.Text`, so a block whose content is formatted `Inlines` (no `Text`) splits into no pieces at all, rather than into its text unformatted as the requirement suggests. Untested until decided.
- A character piece is shaped alone, so its glyph loses contextual alternates and ligatures (Inter's `calt` raises a colon between figures, which a lone `:` never gets; Archivo's `fi` draws as two glyphs on the ligature's advance). Positions keep the line's kerning (BRIDGE-TEXT-069).
- `IncludeSpaces` collapses a run of spaces into one trailing no-break space, so such a row is shaped from its own text and is narrower than the unsplit line.
- Outline pieces do not take the block's `LineHeight`: their slot and outline stay at the natural line box, so on a block with a line height they sit above the text pieces' baseline, and a line of outline pieces alone is spaced at the natural height.
- While split, a change to the block's `LineHeight` alone is not followed: it sits under the cover until the next split reads it.
