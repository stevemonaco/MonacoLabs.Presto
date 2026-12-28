---
id: BRIDGE-MORPH
title: Morph surface
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Controls/MorphSurface.cs
  - MonacoLabs.Presto.Avalonia/Snapshots.cs
types:
  - MorphSurface
tests:
  - MorphSurfaceTests
  - MorphSurfaceKeyTests
upstream: []
depends:
  - BRIDGE-CONTENTSIZE
  - BRIDGE-CODECS
  - BRIDGE-EFFECTS
  - BRIDGE-LAYOUT
  - BRIDGE-PRESENCE
  - BRIDGE-REDUCED
  - BRIDGE-TOKENS
  - BRIDGE-TRANSFORMS
  - CORE-ANIMATABLE
  - CORE-BUILDER
  - CORE-SPRING
  - CORE-TIMER
---

# Morph surface

## Purpose

`MorphSurface` is a `ContentControl` that stays put and becomes something else when its content changes, as a phone's Dynamic Island does: a pill that turns into a call, a player, and a pill again. Its size, corners, background and shadow move as one object, and the old content gives way to the new inside it. The size is eased by a content size transition (BRIDGE-CONTENTSIZE); the control adds the look, both contents, the clip, and the pieces the two contents share.

## Requirements

### Shape

- **BRIDGE-MORPH-001** — When `Content` changes, the surface shall ease its layout size, corner radius, background and shadow to the new content's, start them in the same frame, and land on them exactly, the brush set included.
  - Tests: `MorphSurfaceTests.ANewContentTakesTheSurfaceToItsSizeCornersAndColorsExactly`, `MorphSurfaceTests.AnInterruptedPillLandsOnHalfItsHeightExactlyWithLayoutRoundingOn`
- **BRIDGE-MORPH-002** — In every frame of a morph the size, corner radius, background and shadow shall be equally far along, all on `Motion`.
  - Tests: `MorphSurfaceTests.SizeCornersAndColorsAreAsFarAlongInEveryFrame`
- **BRIDGE-MORPH-003** — The drawn corner radius shall never pass half the shorter side the surface is drawn at, and a radius a content asks for shall be limited so before the surface eases to it.
  - Tests: `MorphSurfaceTests.CornersNeverPassHalfTheDrawnHeight`
- **BRIDGE-MORPH-004** — When the surface is a pill at both ends, it shall be one in every frame between, overshoot and interruptions included.
  - Tests: `MorphSurfaceTests.PillsStayPillsThroughEveryFrameOfAMorphAndAnInterruption`
- **BRIDGE-MORPH-005** — The surface shall grow and shrink from its own alignment, a centered or stretched one evenly to both sides, and both contents shall be placed in it by that alignment in every frame.
  - Tests: `MorphSurfaceTests.TheSurfaceAndBothContentsStayAnchoredByItsAlignment`
- **BRIDGE-MORPH-006** — When a content takes all the space there is, the surface shall still ease to it, and an overshoot past that space shall spill over by the alignment.
  - Tests: `MorphSurfaceTests.AContentThatFillsItsSpaceEasesAndOvershootSpillsEvenly`
- **BRIDGE-MORPH-007** — An axis along which the surface is stretched shall keep its size while the other eases.
  - Tests: `MorphSurfaceTests.AStretchedSurfaceKeepsItsWidthAndEasesItsHeight`
- **BRIDGE-MORPH-008** — When a new content has the size of the old one, the look shall still ease.
  - Tests: `MorphSurfaceTests.ASwapBetweenContentsOfOneSizeStillEasesTheLook`
- **BRIDGE-MORPH-009** — When the content shown changes size, or the look asked for changes without a new content, the surface shall ease to it as in a morph.
  - Tests: `MorphSurfaceTests.ALookOrSizeChangedOnTheContentShownEasesToo`
- **BRIDGE-MORPH-010** — When a change comes mid-morph, the surface shall go on from the size, corners, background and shadow on screen, and, while `Motion` is a spring, from their speed.
  - Tests: `MorphSurfaceTests.AChangeMidMorphGoesOnFromTheSizeCornersColorsAndSpeedOnScreen`, `MorphSurfaceTests.PillsStayPillsThroughEveryFrameOfAMorphAndAnInterruption`
- **BRIDGE-MORPH-011** — A solid brush, a gradient and no brush shall blend into each other, no brush counting as a transparent one. When either end is a brush of another kind, such as an image, the background shall change at once while the rest eases.
  - Tests: `MorphSurfaceTests.ABackgroundOfAnotherKindOrNoneBlendsWithoutAJumpAndLandsAsSet`, `MorphSurfaceTests.ABackgroundThatCannotBlendLandsAtOnce`

### Looks per content

- **BRIDGE-MORPH-042** — While layout rounding is on, a morph shall place the surface's edges and both contents between whole pixels, the point its alignment holds still staying put in every frame, and the surface shall be on whole pixels again once nothing eases, without a shift as it lands.
  - Tests: `MorphSurfaceTests.WithLayoutRoundingAMorphMovesBetweenPixelsAndLandsOnThem`
- **BRIDGE-MORPH-012** — The surface shall take `SurfaceCornerRadius`, `SurfaceBackground` and `SurfaceBoxShadow` from the content's root, the root of its template included, and its own `CornerRadius`, `Background` and `BoxShadow` for each one the root leaves null.
  - Tests: `MorphSurfaceTests.ContentByTemplateSaysWhatTheSurfaceBecomesOnTheTemplatesRoot`

### Contents

- **BRIDGE-MORPH-013** — When `Content` changes, the old content shall fade out, blur and shrink to `Recipes.Tokens.Scale` while the new one does the reverse, both on an ease of their own that never overshoots.
  - Tests: `MorphSurfaceTests.TheOldContentFadesOutUntouchableAndIsLetGo`
- **BRIDGE-MORPH-014** — Both contents shall be laid out at their final size from the first frame of a morph to its last, so text never reflows.
  - Tests: `MorphSurfaceTests.TextIsLaidOutAtItsFinalSizeFromTheFirstFrame`
- **BRIDGE-MORPH-015** — The contents shall be clipped to the surface as it is drawn, rounded corners included, in every frame and at rest, and the surface itself shall not be clipped, so its shadow draws.
  - Tests: `MorphSurfaceTests.BothContentsAreClippedToTheRoundedSurfaceButNotItsShadow`
- **BRIDGE-MORPH-016** — A content that leaves shall take no hits, keep its styles and data, and be released, a control without a parent, once it has faded out.
  - Tests: `MorphSurfaceTests.TheOldContentFadesOutUntouchableAndIsLetGo`
- **BRIDGE-MORPH-017** — When contents change faster than they fade, each shall leave from the opacity it had, something shall be visible throughout, and only the last shall be left at the end.
  - Tests: `MorphSurfaceTests.ChangesInARowEndOnTheLastContentAloneWithSomethingShownThroughout`
- **BRIDGE-MORPH-018** — When a content still leaving is set again, it shall come back from where it stands.
  - Tests: `MorphSurfaceTests.AContentSetAgainWhileItLeavesComesBackFromWhereItStands`
- **BRIDGE-MORPH-019** — When the content shown is set again, nothing shall happen.
  - Tests: `MorphSurfaceTests.TheSameContentSetAgainDoesNothing`
- **BRIDGE-MORPH-020** — When `Content` becomes null, the surface shall morph to an empty one, and from it to the next content.
  - Tests: `MorphSurfaceTests.NoContentTakesTheSurfaceToNothingAndBack`
- **BRIDGE-MORPH-021** — When `ContentTemplate` changes, the content shown shall be rebuilt in place, without a cross-fade.
  - Tests: `MorphSurfaceTests.ANewTemplateRebuildsTheContentInPlace`
- **BRIDGE-MORPH-022** — The `Presence` settings of a content's root shall not play when it is swapped in or out; an element inside it arrives as part of a view (BRIDGE-PRESENCE-099).
  - Tests: `MorphSurfaceTests.ThePresenceOfAContentsRootStaysOutOfTheMorph`

### Shared pieces

- **BRIDGE-MORPH-029** — When an element of the new content has the `Key` of an element of the content it replaces, it shall glide from the place and size of that element to its own, in step with the shape, and land there exactly. The place is measured from the point of the surface its alignment holds still, so the glide holds while the surface resizes.
  - Tests: `MorphSurfaceKeyTests.APieceWithAKeyInBothContentsGlidesOnTheShapesSpringAndLandsExactly`, `MorphSurfaceKeyTests.AKeySetInATemplateGlides`, `MorphSurfaceKeyTests.APieceStandsWhereItsElementWasDrawnUnderEitherFlowDirection`
- **BRIDGE-MORPH-030** — During a glide only the arriving element shall be drawn, above both contents and clipped to the surface, without its content's opacity, blur or scale, and at full opacity unless it left a content or a fade that was part way, whose opacity it shall start from.
  - Tests: `MorphSurfaceKeyTests.TheArrivingPieceIsWhatIsDrawnAndItsContentFadesAroundIt`, `MorphSurfaceKeyTests.APieceWithAKeyInBothContentsGlidesOnTheShapesSpringAndLandsExactly`, `MorphSurfaceKeyTests.AnInterruptionByAContentWithoutTheKeyFadesThePieceFromWhereItIsDrawn`
- **BRIDGE-MORPH-031** — When the two elements differ in shape, the arriving one shall start at the top left corner and height of the other and keep its own proportions throughout.
  - Tests: `MorphSurfaceKeyTests.PiecesOfDifferentShapesGrowByTheirHeightFromTheTopLeftCorner`
- **BRIDGE-MORPH-032** — An element whose key the other content lacks shall fade with its content.
  - Tests: `MorphSurfaceKeyTests.AKeyOnOneSideOnlyFadesWithItsContent`
- **BRIDGE-MORPH-033** — When several elements of a content have one key, the first in visual-tree order shall stand for it and the others shall fade with their content.
  - Tests: `MorphSurfaceKeyTests.TheFirstOfTwoPiecesWithOneKeyGlidesAndTheOtherFades`
- **BRIDGE-MORPH-034** — Keys shall be looked up in the two contents of one surface, among visible elements with a size, and neither inside a keyed element nor inside a `MorphSurface` in the content.
  - Tests: `MorphSurfaceKeyTests.KeysInsideAKeyedElementOrANestedSurfaceAreNotLookedFor`, `MorphSurfaceKeyTests.AnElementWithoutASizeIsNoCounterpart`
- **BRIDGE-MORPH-035** — When a glide is interrupted, the piece shall go on from the box it is drawn in to its place in the third content, or back in the first, keeping its speed as the shape does (BRIDGE-MORPH-010).
  - Tests: `MorphSurfaceKeyTests.AnInterruptedGlideGoesOnFromWhereThePieceIsDrawnAtItsSpeed`, `MorphSurfaceKeyTests.GoingBackToTheFirstContentMidGlideTurnsThePieceAround`
- **BRIDGE-MORPH-036** — When the third content lacks the key, the piece shall keep gliding from where it is drawn while it fades out over `Recipes.Tokens.Short`, and a content that brings the key back meanwhile shall take it up from there.
  - Tests: `MorphSurfaceKeyTests.AnInterruptionByAContentWithoutTheKeyFadesThePieceFromWhereItIsDrawn`, `MorphSurfaceKeyTests.ThePieceOfAContentWithoutACounterpartIsGoneWhenItsFadeEnds`
- **BRIDGE-MORPH-037** — When a content is replaced before it was laid out, pieces shall glide from the content before it.
  - Tests: `MorphSurfaceKeyTests.AContentReplacedBeforeItIsLaidOutLeavesTheGlideToTheNext`
- **BRIDGE-MORPH-038** — When a glide arrives before its content has faded in, the piece shall stay drawn at its place, at full opacity, until it has.
  - Tests: `MorphSurfaceKeyTests.APieceThatArrivesBeforeItsContentWaitsForItAtFullOpacity`
- **BRIDGE-MORPH-039** — A glide shall replace the arriving element's own `Presence` entrance.
  - Tests: `MorphSurfaceKeyTests.AGlideReplacesTheEntranceOfThePiece`
- **BRIDGE-MORPH-040** — When a glide ends or the surface leaves the visual tree, the elements shall be shown at their own opacity and nothing of the glide shall be left.
  - Tests: `MorphSurfaceKeyTests.DetachingMidGlideShowsThePieceAtRest`, `MorphSurfaceKeyTests.APieceWithAKeyInBothContentsGlidesOnTheShapesSpringAndLandsExactly`

### Without a morph

- **BRIDGE-MORPH-023** — The first content, and one set while the surface is detached or not visible, shall be shown at once, with its size and look.
  - Tests: `MorphSurfaceTests.TheFirstContentAndOneSetWhileDetachedOrHiddenDoNotMorph`
- **BRIDGE-MORPH-024** — When the surface leaves the visual tree mid-morph, it shall land its size and look, release what was leaving, and leave no animation running.
  - Tests: `MorphSurfaceTests.DetachingMidMorphLeavesEverythingAtRest`

### Motion

- **BRIDGE-MORPH-025** — When `Motion` is set, the shape shall take its duration, delay and ease, and the contents shall keep theirs. A builder that animates a property, or sets anything else a layout transition cannot honor (BRIDGE-LAYOUT-040), shall throw `NotSupportedException` when set.
  - Tests: `MorphSurfaceTests.MotionReplacesTheShapesSpringAndTakesOnlyTimingAndAnEase`

### Reduced motion

- **BRIDGE-MORPH-026** — When a morph starts while `ReducedMotion` is set, whatever `Motion` is, the shape shall land at once and the contents shall cross-fade, without blur or scale.
  - Tests: `MorphSurfaceTests.UnderReducedMotionTheShapeLandsAtOnceAndTheContentsCrossFade`

- **BRIDGE-MORPH-041** — When a morph starts while `ReducedMotion` is set, no piece shall glide; keyed elements shall cross-fade with their contents.
  - Tests: `MorphSurfaceKeyTests.UnderReducedMotionPiecesCrossFadeWithTheirContents`

### Defaults

- **BRIDGE-MORPH-027** (inherited) — When `Motion` is null, the shape shall ease on a spring of bounce 0.25 over 500 ms.
  - Tests: `MorphSurfaceTests.AContentThatFillsItsSpaceEasesAndOvershootSpillsEvenly`
- **BRIDGE-MORPH-028** (inherited) — A content shall leave over `Recipes.Tokens.Short` and arrive over 1.5 times that, or over `Short` too under reduced motion, both with `OutQuad`, and blur by `Recipes.Tokens.BlurRadius`.
  - Tests: `MorphSurfaceTests.TheOldContentLeavesOverTheShortTokenAndTheNewOneArrivesOverHalfAsLongAgain`

## Invariants

- At rest the surface holds one content, at opacity 1 with no effect, and draws the brush, shadow and limited radius asked for.
- The surface's children are its own: a page's transforms, effects and margins on the control are never touched.

## Edge cases

- A control that leaves keeps its parent until it has faded, for up to `Recipes.Tokens.Short`. Setting it as the content again is fine; putting it anywhere else before then throws as any control with a parent does.
- When `Content` and `ContentTemplate` change together, the template applies to whichever content is shown as it is set. Templates chosen by data type, or one selecting template, avoid the content that leaves being rebuilt.
- A `MinWidth` or `MinHeight` that takes up part of a change makes that axis land in one frame, as the surface no longer follows its content by the same amount (BRIDGE-CONTENTSIZE-006).
- A change of size of a pixel or less is not eased (BRIDGE-CONTENTSIZE-006).
- An element in the content is still rounded within the content, and siblings the surface pushes are rounded as ever.
- A parent that clips cuts off an overshoot past the space it gives the surface.
- A piece is a picture taken as its glide starts, cropped to its box: what moves in it holds still, a shadow outside the box is not drawn, and an image that has not loaded yet appears when the glide lands.
- A keyed element that the new content's layout moves mid-glide is shown at its new place as the glide lands.
- The arriving element takes hits at its own place during a glide, not where it is drawn.
- When the number of a gradient's stops changes mid-morph, the background goes on from what is on screen but not at its speed.

## Threading and lifetime

- UI thread only, on `Engine.Current`. The shape animates objects private to the control, and leaving the visual tree ends every animation.

## Reduced motion

- BRIDGE-MORPH-026 and -041. The flag is read as each morph starts; one under way plays on. No reduced form has to be written by hand.

## Allocation

- A frame of a morph runs a layout pass and makes a margin and clip geometries, as BRIDGE-CONTENTSIZE does. At rest, a layout pass in the window reads the look and draws nothing new.

- A glide takes one bitmap of its piece as it starts, and frees it as it ends. Its frames only arrange it.

## Provenance

- No upstream counterpart.

## Decisions

- **A control, not a recipe.** Reason: built from `Animate.ContentSize`, `Presence` and `Follow`, the same thing broke when it shrank or was interrupted: the old content spilled out of the smaller surface, contents slid with its left edge, the look ran a frame ahead of the size, and quick changes left it empty. None of that can be put right from app code. Rejected: a recipe and a page.
- **Size is real layout size, built on the content size transition.** Reason: neighbors make room as it grows, and corners and text are never stretched. Rejected: a scaled FLIP, whose corners and shadow scale with the control (BRIDGE-LAYOUT-026).
- **One spring drives the shape; the contents have their own timing.** Reason: a shape may overshoot, but text that overshoots its opacity or blur looks like a fault.
- **The look is retargeted as the resize is, with each channel's speed.** The new motion starts from what is drawn, with a spring thrown at the speed of the one it replaces, in the same layout pass as the resize. Reason: a different way of keeping speed would part a pill's corners from its height after an interruption. Rejected: `Follow`, which starts a frame early and snaps between brushes or shadow lists of different shapes; and adding each change onto the last with `Composition.Additive`, whose color amounts lose their sign when squared for blending.
- **Corners are limited to half the shorter drawn side, and so is their end.** Reason: a radius eased from 18 to 40 beside a height eased from 36 to 80 agrees only at its ends, so the surface would stop being a pill between. With its end limited, any large radius asks for a pill without knowing the content's height. Rejected: easing the radius as written, which holds a card's corners at their limit until the last frames when it comes from 999.
- **The shape is measured without a bound, the contents within the space there is.** Reason: Avalonia caps a desired size at its constraint, which cuts an overshoot off flat and makes the content size transition land a content that fills its space (BRIDGE-CONTENTSIZE-032). An axis that fills the space therefore eases like any other. Rejected: landing it.
- **A new content enters without a delay.** Reason: with a delay, contents changing faster than it were never seen, and the surface was empty. The old one fades faster instead.
- **The contents are clipped at rest too.** Reason: a picture that fills the surface would otherwise lose its rounded corners as the morph lands.
- **A leaving content is hosted, not photographed.** Both contents are live in the surface. Reason: a `Presence` ghost is clipped to the box at the swap, in a layer over the window, so it does not follow a surface that shrinks; and moving a piece from one content to the other needs both there. Accepted: a leaving control keeps its parent until it has faded.
- **`Presence` on a content's root plays nothing here.** Reason: two entrances on one element would fight over its opacity, as with a page under a `PrestoPageTransition`; the surface owns this one.
- **Looks are attached properties on the content's root, named for the surface.** Reason: each state's template then says what the surface becomes. The `Surface` prefix keeps them apart from the root's own `Background` and `CornerRadius`. Null means the surface's own value; `Transparent` asks for none.
- **Keys are looked up inside the surface only.** Reason: both contents are present during a morph, so none of `Connected`'s rules on arrival, roles and windows are needed, and a key in one surface cannot reach another.
- **A glide is a picture above both contents, not a layout transition.** Reason: a shared-element transition (BRIDGE-LAYOUT) moves the element where it stands, inside the content whose fade, blur and scale it takes on, and lands its moves beside a resizing host (BRIDGE-CONTENTSIZE-016). Placed by the surface's own layout, the picture moves in the same frame as the shape. Rejected: fading everything in a content but the keyed branches, which writes to the opacity and effects of the page's own elements and leaves the backgrounds around a piece at full strength; a live `VisualBrush`, which draws the element with the opacity that has to hide it.
- **The arriving element is the one drawn.** Reason: it is what stays, so nothing changes as the glide lands, and an interruption can turn to any later content. It is rendered large enough for the bigger end, up to four times its size. Rejected: the leaving one, which would be swapped for another picture at rest, where it is noticed most.
- **Pieces of different shapes scale by height from the top left corner.** Reason: a name in a box as wide as its text and one in a stretched box start as text of the same size at the same place, and nothing is ever stretched. Rejected: easing the box itself, which squeezes text and pictures; fitting it inside the old box, which shrinks text in a wider box.
- **The first of several elements with one key counts.** Reason: a morph must not throw over a template's content, and the order on screen is the order a reader expects.
- **A piece without a counterpart keeps moving as it fades.** Reason: stopping it dead mid-flight would be the jump the glide exists to avoid.
- **Every change of look or size eases, not only a new content.** Reason: a content that grows, or a state that recolors it, is the same object changing.
- **Layout rounding is off while a morph runs.** The control holds `UseLayoutRounding` at `Animation` priority and puts itself around the pixels it will rest on. Reason: a centered surface's left edge and its contents were each rounded for themselves, so the contents stepped a pixel to and fro in most frames of a morph and the surface looked as if it shook. At rest whole pixels keep the edges sharp. Rejected: rounding the size to even pixels, which keeps the center but moves the edges in steps of two.
- **A layout pass per frame is affordable, except where neighbors resize with it.** Measured with temporary code: a Release build on Windows 11, Ryzen 9 9950X, Arc B580, a 1000x900 window at 60 Hz, six openings and closings each over three runs, timing the layout pass of each frame.

  | Surface | Median | 95th percentile | Worst |
  |---|---|---|---|
  | A pill, 120x36 to 276x152, alone | 0.02 ms | 0.07 ms | 0.15 ms |
  | A pill opening into a form of 40 text boxes | 0.02 ms | 0.06 ms | 7.1 ms |
  | A pill in a stack above that form | 0.02 ms | 0.05 ms | 0.10 ms |
  | A pill above 40 fields that share what height is left | 0.4 ms | 1.3 ms | 14 ms |

  The contents and whatever only moves keep their measure, so the size of the form does not matter; what costs is neighbors that are measured again in every frame. Building the 40-field form took 20 to 30 ms once, in the frame of the swap, and 130 ms the first time. Guidance: any surface fits a frame here, but let it push its neighbors rather than resize them, lay it over a page that is heavy to lay out, and keep a large form's control rather than building it at each opening. Not measured: a phone, or NativeAOT.

## Non-goals

- A flight between two controls: that is `Connected` (BRIDGE-CONNECTED). Here one control stays put.
- A cross-fade between two dissimilar pieces, here or between two controls: the arriving one is drawn from the start.
- `Padding`, `BorderBrush` and `BorderThickness`, which the control inherits and does not draw: a content brings its own.
- A layout transition (`Animate.Layout`) on the surface itself, which would ease again what the morph already eases.
- Theming: the control draws itself and takes no template.

## Open items

None.
