# Text and glyph fixes

## Why

A code review reported broken right-to-left text, a crash in Jelly warps, and text and icon recipes that leave their control broken when they are canceled or reverted. Each bug below was reproduced in a headless probe or, where marked, read in the source.

**Wrong on screen in right-to-left text**
- Split text under a right-to-left `FlowDirection` is drawn as its mirror image, Latin text included ("Feb" too), as text pieces and as outline pieces.
- Its pieces are also spaced wrongly, by up to a whole word, and so are the pieces of a left-to-right line with Hebrew in it. In such a line the letters of a Hebrew word come out in reverse order.
- `SlotOf` returns a place the piece is not drawn at, so what builds on it is misplaced too.
- `MorphGlyphs` in a right-to-left window draws one glyph where there should be two. The outline read for a character is its neighbor's, or none.
- `Shatter`'s shards and `MorphText`'s leftover letters appear on the other side of a right-to-left window, and `RollDigits` shows its columns in reverse order.

**Left broken when a recipe is canceled or reverted**

| Recipe | After `Cancel()` or `Revert()` |
|---|---|
| `RollDigits` | `Text` is null and the column row stays |
| `MorphGlyphs` | `Text` is null, hidden runs, the width held, a canvas left in the adorner layer |
| `MorphText` | `Text` is null, still split, the width held, a canvas and undisposed bitmaps left in the overlay |
| `WriteIn` | `Text` is null, still split, the width held |
| `Typewriter` | `Text` is null, still split |
| `Shatter` | a canvas left in the overlay |
| Reduced `MorphText`, `MorphGlyphs` | canceled, the block stays half faded; reverted after the swap, it keeps the new text |
| `MorphIcon` | `Data` stays held, so setting it later shows nothing; canceled, the path stays between two icons |
| `RollDigits` on a `DigitRoll` | columns stop mid-roll; reverted, they show the old digits while `Value` is the new number |

- Reverting the scope leaves the same behind, except for `Typewriter`, and `WriteIn` and `MorphText`, whose text comes back but whose width (and overlay canvas) does not.
- `Complete(muteCallbacks: true)`, or an `OnComplete` the caller sets on the returned `WriteIn` timeline, skips the cleanup too. The other recipes clean up the same way.

**Text lost**
- Splitting a block that is already split reads its text as empty. `Typewriter` called twice, or over `WriteIn`, a `RollDigits` or a split of the app's own, ends with an empty block.
- Reverting a splitter a second time wipes a newer split of the same block.

**Crash**
- A Jelly warp throws `IndexOutOfRangeException` when `FontVariations` changes to a shape with more outline points while the springs move. With fewer points, the springs move the wrong points.
- Smaller: each warp animated and reverted on a split leaves one dead effect on the splitter.

## What

1. **Right-to-left splits.** A split block looks like the unsplit one in either flow direction and with mixed scripts. `Lines`, `Words`, `Chars` and staggers stay in reading order, and `SlotOf` is where the piece is drawn. A positive `X` moves a piece right in either direction, as it does in `AnimatedText`.
2. **Outlines.** An outline read from a laid-out block is that of the character asked for, in any run order.
3. **Splitting twice.** A new split of a block reverts the one on it first and starts from its text. Reverting a splitter again does nothing.
4. **Recipe ends.** However a text recipe ends, the block is whole, its width is released and the overlay and adorner layers are clean. Canceled, it shows the text it was heading for; reverted, the text from before.
5. **`Typewriter`** shares the one-effect-per-block rule of the other text recipes.
6. **`MorphIcon`** lets go of the path however it ends: canceled, on the nearer icon; reverted, on the one it started from.
7. **`DigitRoll`** settles on the new number when canceled and goes back to the old one when reverted.
8. **Jelly** keeps wobbling through a change of outline.

**What does not change**
- Held effects (`hold: true`) already give the block back on revert, and still keep their pieces when canceled or completed.
- `CountUp`, `Disintegrate` and `Assemble` end cleanly today.
- `AnimatedText` draws right-to-left and mixed text correctly, and keeps its pieces while detached on purpose (BRIDGE-ANIMATEDTEXT-012).
- No public API.

## Decisions

**Split rows are laid out left to right, in visual order.**
- The root panel gets `FlowDirection.LeftToRight`. Each row's and word's children are added in the order the shaped line draws them; the piece lists keep reading order. Text pieces take the block's `FlowDirection` for shaping and override `BypassFlowDirectionPolicies`.
- Reason: a line's order comes from the bidirectional algorithm, not from one direction for the whole panel. In the probe, word pieces placed this way matched the unsplit text pixel for pixel in Hebrew, Hebrew with Latin, and Latin with Hebrew.
- Rejected: only the `BypassFlowDirectionPolicies` override. It stops text pieces mirroring, but leaves outline pieces mirrored, `SlotOf` wrong and mixed lines in the wrong order.
- Rejected: placing children at computed offsets, for the reason BRIDGE-TEXT already gives: effects and `Wrap` build on the row panels.

**Where a run starts in the text comes from the line's bounds.**
- `TextLine.TextRuns` is in visual order, so adding up run lengths gives wrong indices once anything is reordered. In a right-to-left paragraph even one run is shifted, because the end-of-paragraph run comes first.
- `GlyphCutter` already reads the start from `GetTextBounds`. That moves to an internal helper, `Text/ShapedRuns.cs`, that the splitter and `SkiaOutlineReader` use as well.

**The test project gets a Hebrew font.**
- A subset of an OFL font such as Noto Sans Hebrew, with its license next to it, in `MonacoLabs.Presto.Avalonia.Tests` only.
- Reason: mirroring and slots can be tested with Inter in a right-to-left block, but visual order and mixed scripts need right-to-left letters, and tests must not depend on system fonts.

**A new split replaces the old one.**
- Reason: one split per block is already the limit, and the text is only recoverable from the splitter that holds it.
- Rejected: throwing, which turns a recipe called twice into a crash. Rejected: sharing the pieces, since two splits can ask for different ones.

**Cleanup runs from the timer's end hook as well as `OnComplete`.**
- `Timer.WhenEnded` runs once on complete (muted or not), cancel, revert and the loss of the last tween, after the caller's callbacks. `OnComplete` stays for a recipe synced into another timeline; whichever comes first does the work, once.
- In the probe, running today's cleanup from that hook left every text recipe clean after cancel, revert, scope revert and a muted complete.
- Rejected: `_onRevert`, which misses `Cancel` and keeps the timer from being released to its scope.

**Canceled means the new text, reverted means the old one.**
- Reason for cancel: these recipes mean "change the text", as the decision "A detached text morph completes" says, and a block cannot rest halfway between two texts.
- Reason for revert: it puts back what was there, as a held `MorphGlyphs` and every tween do. A text set from outside meanwhile wins over both.
- `Shatter` canceled leaves the block's `Opacity` where it stands, as any canceled fade does, and removes the shards. The reduced crossfade goes to the block's own opacity, since the new text has to be readable.
- Rejected: leaving a canceled recipe's pieces in place for the app to clean up. They are internal, so it cannot.

**`MorphIcon` keeps its nearest-icon rule.**
- `Finish` runs on every end. A revert seeks to 0 first, so it lands on the starting icon with no special case. `Play` drops the hook before it cancels a running morph to carry on from it.

**Jelly offsets follow the outline.**
- When a piece's contours are replaced, each contour with a counterpart takes its offsets and velocities from the same fraction of the way along the old one. If the number of contours changed, that piece starts at rest.
- Reason: flattening adds and drops points as an outline grows, so an animated weight changes the count all the time, and resetting would freeze the wobble.
- Rejected: only resizing the buffers, which avoids the crash and moves the wrong points.

## Spec changes

**BRIDGE-TEXT**
- Added: "A split block shall draw each piece where the unsplit text draws its characters, unmirrored, under either `FlowDirection` and with runs of both directions in a line. `Lines`, `Words` and `Chars` shall be in reading order."
- Added: "When a block that is already split is split again, the splitter on it shall be reverted first, and the new one shall start from its text."
- Changed, 021, appended: "`Revert` on a splitter already reverted shall do nothing."
- Changed, 054, appended: "The box shall be where the piece is drawn, under either `FlowDirection`."
- Open item "No embedded test font covers a right-to-left script" struck. The edge case that a piece is shaped alone gains: letters of a joining script such as Arabic lose their joined forms in a split by characters, and a word whose characters are not next to each other on screen is placed by its leftmost one.

**BRIDGE-GLYPHS**
- Changed, 016, appended: "whatever order the line draws its runs in".

**BRIDGE-WARP**
- Added: "When a piece's outline is replaced while `Jelly` moves, each contour shall keep its offsets and velocities by the fraction of its points; when the number of contours changed, the piece shall start at rest."
- Changed, 007, appended: "and remove its effect from the splitter".
- Threading line changed to: "Each splitter the composer meets gets one effect asking for a write after every re-split, removed once the composer is gone or meets another splitter."

**BRIDGE-RECIPES**
- Added: "When `WriteIn`, `MorphGlyphs`, `MorphText`, their reduced forms, `Typewriter` or `RollDigits` on a block, not held, ends in any way, the block shall be whole with its width released, and the canvases, pieces and bitmaps gone. Completed or canceled it shall show the end text; reverted, by itself or its scope, the text from before the call; and in either case a text set by anything else meanwhile."
- Added: "When a `Shatter` that is not held ends in any way, its shards and snapshots shall be removed and the bitmaps disposed; canceled, it shall leave the block's `Opacity` where it stands, and reverted, at its own."
- Added: "When a reduced `MorphText` or `MorphGlyphs` crossfade is canceled, the block shall be at its own `Opacity`."
- Added: "When `MorphIcon` ends in any way it shall release `Data`, `Fill` and `Stroke`: canceled, on the icon nearer to where it stands; reverted, on the icon it started from."
- Added: "When `RollDigits` on a `DigitRoll` is canceled, the roll shall settle on the new value; when it is reverted, on the value from before the call."
- Added: "In a right-to-left window, the text recipes shall draw their pieces, shards, snapshots and columns where the block draws its characters."
- Changed, 059: ends "…and revert the split when the animation ends."
- Changed, 089, 093 and 096: `Typewriter` joins the recipes that share one running effect per block and complete when the block leaves the tree.
- The lifetime note on the weak table names `Typewriter`.

## Tasks

Tasks 1 and 2 share no files. Task 3 needs task 1; task 4 shares `recipes.md` with task 3 and follows it.

1. **Right-to-left splits and outlines.** `Text/TextSplitter.cs`, `Text/TextPiece.cs`, new `Text/ShapedRuns.cs`, `Text/GlyphCutter.cs`, `Rendering/Skia/SkiaOutlineReader.cs`; `text.md`, `glyph-outlines.md`. Add the Hebrew test font to `MonacoLabs.Presto.Avalonia.Tests`. In a new `TextDirectionTests`, comparing rendered pixels of the split and unsplit block:
   - `LatinWordsInARightToLeftBlockAreNotMirrored`, `OutlinePiecesInARightToLeftBlockAreNotMirrored`
   - `HebrewSplitByWordsDrawsAsTheUnsplitText`, `MixedScriptsKeepTheirVisualOrderInEitherDirection`
   - `PiecesAreInReadingOrder`, `SlotOfIsWhereAPieceIsDrawnInARightToLeftBlock`
   - `GlyphOutlineTests.AnOutlineInARightToLeftBlockIsTheCharactersOwn`
   - `TextSplitTests.SplittingASplitBlockRevertsTheFirstAndKeepsTheText`, `TextSplitTests.RevertingAnOldSplitLeavesTheNewOne`
   - `AnimatedTextTests` stays green, since `GlyphCutter` moves to the shared helper.
2. **Warps.** `Text/WarpComposer.cs`; `text-warp.md`.
   - `TextWarpTests.JellySurvivesAFontVariationThatAddsOutlinePoints`, `TextWarpTests.JellyKeepsItsWobbleWhenTheOutlineChanges`, `TextWarpTests.ARevertedWarpLeavesNoEffectOnTheSplitter`
3. **Text recipe ends.** `Recipes.cs`, `RecipesGlyphs.cs`, `DigitRoll.cs`; `recipes.md`.
   - One release per recipe, run from `WhenEnded` and `OnComplete`; `Timer._reverting` tells a revert from a cancel.
   - `Typewriter` goes through `TrackMorph`'s table. `RollDigits` and the table's effects end each other, so that a block has one text effect.
   - The overlay canvases and `RollDigits`' row are `LeftToRight`. `Ghosts` places its canvas through the top level (block to window, window to layer): Avalonia's `TranslatePoint` straight between a mirrored visual and the overlay layer gives the wrong point.
   - `GlyphRecipeTests.AnEffectThatIsCanceledLeavesTheBlockWhole` and `GlyphRecipeTests.AnEffectThatIsRevertedShowsTheTextFromBefore`, each over every recipe, with the overlay and adorner counts, the width and, for revert, the scope; `GlyphRecipeTests.AMutedCompleteStillCleansUp`, `GlyphRecipeTests.TextSetMeanwhileSurvivesACancel`
   - `ShatterTests.CancelingRemovesTheShards`, `MorphTextTests.ACanceledMorphDisposesItsSnapshots`, `MorphTextTests.ACanceledReducedMorphIsReadable`
   - `RecipeTests.TypewriterCalledAgainKeepsTheText`, `RecipeTests.TypewriterOverARollKeepsTheRolledText`
   - `RollDigitsTests.ACanceledRollShowsTheNewNumber`, `DigitRollTests.CancelingSettlesAndRevertingGoesBack`
   - `GlyphRecipeTests.PiecesStandOnTheTextInARightToLeftWindow`, over every recipe
4. **Icon morph ends.** `Shapes/IconMorph.cs`; `recipes.md`.
   - `MorphIconTests.ACanceledMorphLandsOnTheNearerIconAndReleasesThePath`, `MorphIconTests.ARevertedMorphShowsTheFirstIcon`, `MorphIconTests.TurningBackMidMorphStillCarriesOn`
5. **Look and changelog.** On the Desktop sample, check the recipe gallery's text recipes, the Warp studio in `Jelly`, and an icon morph clicked repeatedly. Add the fixes to `CHANGELOG.md` under Unreleased.

## Open questions

None.
