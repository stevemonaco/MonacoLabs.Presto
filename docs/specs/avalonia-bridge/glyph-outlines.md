---
id: BRIDGE-GLYPHS
title: Glyph outlines
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
  - MonacoLabs.Presto.Text
sources:
  - MonacoLabs.Presto.Avalonia/Text/GlyphOutlines.cs
  - MonacoLabs.Presto.Avalonia/Text/BlockGlyphs.cs
  - MonacoLabs.Presto.Avalonia/Text/ShapedRuns.cs
  - MonacoLabs.Presto.Avalonia/Text/GlyphContours.cs
  - MonacoLabs.Presto.Avalonia/Text/GlyphShards.cs
  - MonacoLabs.Presto.Avalonia/Text/GlyphPoints.cs
  - MonacoLabs.Presto.Avalonia/Text/GlyphSampling.cs
  - MonacoLabs.Presto.Avalonia/Rendering/Skia/SkiaOutlineReader.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.Shapes.cs
types:
  - GlyphShards
  - GlyphPoints
  - GlyphSampling
tests:
  - GlyphOutlineTests
  - GlyphShardsTests
  - GlyphPointsTests
  - RenderBackendTests
upstream: []
depends:
  - BRIDGE-TEXT
  - BRIDGE-SHAPES
  - BRIDGE-CODECS
  - BRIDGE-BACKENDS
---

# Glyph outlines

## Purpose

Reads the outlines of text as geometry, so letters can change shape: `PrestoAvalonia.GlyphOutline` gives the outline of one character of a `TextBlock` as its character piece (BRIDGE-TEXT) lays it out, and `PrestoAvalonia.TextOutline` the outline of shaped text, for a `Path` in XAML or for sampling. `GlyphShards` cuts an outline into shards that tile it, for `Recipes.Shatter` (BRIDGE-RECIPES), and `GlyphPoints` samples points along or inside it, for particle text (BRIDGE-PARTICLES). Behind them, an internal contour model flattens an outline into closed figures classified as outer contours or holes, which the outline pieces, multi-contour morphs (BRIDGE-SHAPES) and warps build on. `PrestoAvalonia` is owned by BRIDGE-HELPERS; this spec specifies its `GlyphOutline` and `TextOutline`. Internally, the outlines and slots of a laid-out block's own characters are read from its text layout, in context, and characters can be hidden in place, for `Recipes.MorphGlyphs`.

## Requirements

### Outlines

- **BRIDGE-GLYPHS-001** — `GlyphOutline(block, index)` shall return the outline of the block's character at `index`, counted as `TextSplitter.CharsOf` counts the graphemes a character split makes pieces of, shaped with the block's font family, style, weight, stretch, font variations, size, letter spacing and font features, in the coordinates of that character's piece, with the nonzero fill rule; while the block is split, it shall read the text from before the split.
  - Tests: `GlyphOutlineTests.EachCharOutlineLandsOnItsPieceInsideItsSlot`, `GlyphOutlineTests.GlyphOutlineCountsCharactersWithoutWhitespace`, `GlyphOutlineTests.OutlinesShapeWithTheBlocksFontFeatures`
- **BRIDGE-GLYPHS-002** — When `index` is not the index of one of the block's characters, `GlyphOutline` shall throw `ArgumentOutOfRangeException`.
  - Tests: `GlyphOutlineTests.GlyphOutlineCountsCharactersWithoutWhitespace`
- **BRIDGE-GLYPHS-003** — `TextOutline(text, typeface, fontSize, fontFeatures)` shall return the outline of `text` shaped with `fontFeatures` (none when null) and broken into lines as a `TextLayout` does, with its origin at the top left of the first line box and the nonzero fill rule.
  - Tests: `GlyphOutlineTests.TextOutlineOriginIsTheTopLeftOfTheFirstLineBox`, `GlyphOutlineTests.TextOutlineStacksLinesDownward`, `GlyphOutlineTests.TextOutlineTakesFontFeatures`
- **BRIDGE-GLYPHS-004** — A character with no outline (whitespace, a missing glyph, or a glyph of a font carrying color or bitmap tables: `COLR`, `CBDT`, `sbix` or `SVG `) shall add nothing to an outline, so a character made only of such glyphs has an empty outline; when the backend cannot read outlines (BRIDGE-BACKENDS), every text outline shall be empty.
  - Tests: `GlyphOutlineTests.WhitespaceHasAnEmptyOutline`, `GlyphOutlineTests.EmojiHasAnEmptyOutline`, `RenderBackendTests.WithoutOutlinesATextOutlineIsEmptyAndItsPieceIsText`
- **BRIDGE-GLYPHS-005** — When the font simulates bold or oblique, the outline shall carry the simulation as the renderer draws it; on the Skia backend, read from the platform's typeface when the platform (DirectWrite, fontconfig) simulated inside it, and emboldened or skewed by -0.3 through Skia for any simulation it did not.
  - Tests: `GlyphOutlineTests.ASimulatedBoldOrObliqueOutlineCoversTheInkAvaloniaDraws`
- **BRIDGE-GLYPHS-018** — When the text is shaped at an instance of a variable font (`Typeface.FontVariations`, or a block's `FontVariations`), each glyph's outline shall be the one Avalonia reads from the font's `glyf` and `gvar` tables at the instance's coordinates (`GlyphTypeface.GetGlyphOutline`), scaled from design units and skewed by -0.3 for an oblique simulation; a glyph with no such outline (a CFF font) shall be read at the default instance as before.
  - Tests: `GlyphOutlineTests.AVariableInstancesOutlineIsReadAtItsCoordinates`
- **BRIDGE-GLYPHS-016** — Read from a laid-out block's text layout, each grapheme's outline shall be the glyphs that layout shaped for it, in context, relative to the grapheme's slot: the union of the layout's hit-test rectangles for it, in block coordinates, whatever order the line draws its runs in.
  - Tests: `GlyphOutlineTests.AGraphemesOutlineInContextIsTheGlyphTheBlockDraws`, `GlyphOutlineTests.AnOutlineInARightToLeftBlockIsTheCharactersOwn`, `GlyphRecipeTests.HidingACharacterKeepsTheBlocksLayout`
- **BRIDGE-GLYPHS-017** — Hiding some of a block's graphemes shall leave its glyphs, their positions and the in-context outlines those of the plain text, and restoring them shall leave the block as plain `Text` with a binding on `Text` still updating it.
  - Tests: `GlyphRecipeTests.HidingACharacterKeepsTheBlocksLayout`, `GlyphRecipeTests.HideThenRestoreKeepsABoundTextUpdating`

### Contour model

- **BRIDGE-GLYPHS-006** — Flattening shall turn every figure of an outline into a closed polygon, closing open figures as a fill does, and shall subdivide curves and straight segments alike so that no segment, the closing one included, exceeds a fixed maximum length in DIPs.
  - Tests: `GlyphOutlineTests.FlatteningCapsEverySegmentStraightEdgesIncluded`
- **BRIDGE-GLYPHS-007** (inherited) — The maximum flattened segment length shall be 3 DIPs.
  - Tests: `GlyphOutlineTests.FlatteningCapsEverySegmentStraightEdgesIncluded`
- **BRIDGE-GLYPHS-008** — Each flattened figure shall be classified: a figure inside no other is outer; a figure inside others takes the kind opposite to the smallest figure containing it when their windings differ, and that figure's kind when they match.
  - Tests: `GlyphOutlineTests.OHasAnOuterContourAndAHole`, `GlyphOutlineTests.BHasOneOuterContourAndTwoHoles`, `GlyphOutlineTests.ClassifiesHolesWhicheverWayTheOuterContourWinds`
- ~~**BRIDGE-GLYPHS-009**~~ — Removed: nothing converted flattened figures back to a geometry; warps build their own polygons as they map each point.

### Shards

- **BRIDGE-GLYPHS-010** — `GlyphShards.Of(outline, count, seed)` shall return shards in the outline's coordinates, each one or more closed figures with the nonzero fill rule, each of positive area, whose areas sum to the area of the outline's flattened figures (outer figures less their holes).
  - Tests: `GlyphShardsTests.ShardAreasSumToTheOutlineArea`, `GlyphShardsTests.EveryShardIsClosed`
- **BRIDGE-GLYPHS-011** — It shall triangulate each outer figure by ear clipping, with its holes bridged into it, then merge triangles sharing an edge, the region of smallest area with a neighbor first, into a neighbor drawn from `Utils.CreateSeededRandom(seed)`, until `count` regions remain or no region has a neighbor; so it returns `count` shards for an outline of one part with at least `count` triangles, one region per part at least, and the same shards for the same seed.
  - Tests: `GlyphShardsTests.TheCountIsHonoredExceptThatSeparatePartsNeverMerge`, `GlyphShardsTests.TheSameSeedGivesTheSameShardsAndAnotherSeedOthers`
- **BRIDGE-GLYPHS-012** — When `count` is less than 1, `Of` shall throw `ArgumentOutOfRangeException`, and when the backend cannot read the outline's figures, `ArgumentException`.
  - Tests: `GlyphShardsTests.TheCountIsHonoredExceptThatSeparatePartsNeverMerge`, `RenderBackendTests.WithoutOutlinesShardsAndPointsThrow`

### Points

- **BRIDGE-GLYPHS-013** — `GlyphPoints.Sample(outline, spacing, Edge)` shall return, for each flattened figure in path order, `round(length / spacing)` points (at least one) spread evenly by distance along it from its first point.
  - Tests: `GlyphPointsTests.EdgePointsAreSpacedAlongEveryContour`
- **BRIDGE-GLYPHS-014** — With `Fill`, it shall return one point per cell of a `spacing` grid laid from the top left of the figures' bounds, at the cell's center moved by up to a quarter of `spacing` on each axis by `Utils.CreateSeededRandom(seed)`, kept only when inside the flattened figures by the even-odd rule; so holes stay empty and the same seed gives the same points.
  - Tests: `GlyphPointsTests.FillPointsAreInsideTheOutlineAndNoneInsideHoles`, `GlyphPointsTests.TheSameSeedGivesTheSamePointsAndAnotherSeedOthers`
- **BRIDGE-GLYPHS-015** — With both flags it shall return the edge points, then the fill points; when `spacing` is not positive it shall throw `ArgumentOutOfRangeException`, and when the backend cannot read the outline's figures, `ArgumentException`.
  - Tests: `GlyphPointsTests.TheSameSeedGivesTheSamePointsAndAnotherSeedOthers`, `RenderBackendTests.WithoutOutlinesShardsAndPointsThrow`

## Invariants

- A flattened figure has at least three points, and its last point joins its first.
- Outline coordinates are DIPs at the requested font size; nothing is scaled by the render scaling.

## Edge cases

- Empty text and whitespace give an empty geometry, whose bounds are empty.
- A grapheme of several glyphs (a base letter and a combining mark) gives one outline holding every glyph's figures.
- Glyphs of a fallback font used for characters the typeface lacks are read from that fallback font.
- Outer figures that overlap (common in variable fonts) are cut each on its own, so their shards overlap where they do; a degenerate ring with no ear is clipped anyway, so cutting always ends.
- On Avalonia 12.2's Skia backend an instance's outline is not the ink of the same text in a `TextBlock`: Skia draws the default instance's glyph shapes at the instance's advances (BRIDGE-GLYPHS-018).
- A font collection's stream holds every face; the face whose family name matches the typeface is read, else the first.
- When the backend cannot read outlines, text outlines are empty, as for a character without one, and a geometry's figures are unreadable (BRIDGE-BACKENDS-019).
- On the Skia backend, when Avalonia.Skia no longer has `GeometryImpl.FillPath`, or `SkiaTypeface.SKTypeface` and `PlatformSimulations`, the first outline read (of a platform-simulated face, for the latter) throws `MissingMethodException`.

## Threading and lifetime

- UI thread, as text layout is. The Skia backend caches the `SKTypeface` it reads for each Avalonia glyph typeface for as long as that glyph typeface lives; a variable font's instances share their default instance's.

## Reduced motion

- Not affected: outlines are geometry, not motion.

## Allocation

- Not on the tick path. Reading an outline shapes the text and allocates its geometry; flattening allocates each figure's point array once, for later per-frame use without further allocation.

## Provenance

- No upstream counterpart: DOM text has no outline, so anime.js morphs only paths converted by hand.

## Decisions

- **Outlines are read through the render backend.** It hands figures over as Presto segments (BRIDGE-BACKENDS), and the geometry returned is built from those. The Skia backend reads them as follows. The spike found no Skia-free way to enumerate a glyph's figures: `Geometry` exposes no figures, and `GlyphRun.BuildGeometry` and `FormattedText.BuildGeometry` return an opaque platform geometry. The public `IPlatformTypeface.TryGetStream` gives the font data, from which an `SKTypeface` is made; `SKFont.GetGlyphPath` gives each glyph's path, placed at the glyph positions of a `TextLayout`, and `SKPath` iteration gives the figures. A geometry's `SKPath` is read from Avalonia.Skia's internal `GeometryImpl` through `[UnsafeAccessor]`, so the trimmer and NativeAOT keep it and a renamed member throws instead of reading nothing. Reason: contours are required, only a renderer has them, and the bridge already depends on Avalonia.Skia (BRIDGE-BACKENDS Decisions). Rejected: matching an `SKTypeface` by family name through Skia's font manager, which misses fonts embedded as Avalonia resources; building the geometry by parsing the path's SVG text, which rounds coordinates to six digits.
- **The public outline keeps its curves; the contour model flattens.** `GlyphOutline` and `TextOutline` return the font's quadratic and cubic segments with the font's nonzero fill rule, and flattened figures render nonzero too. Reason: a `Path` showing an outline should be as smooth as text, while morphs and warps need points; one fill rule at rest and in motion keeps overlapping contours (variable fonts keep them) filled, where even-odd drew their overlap as a hole mid-animation.
- **Outlines are for display text.** Outlines are unhinted geometry, which differs slightly from a `TextBlock`'s rendering at small sizes, so features that show outlines return to plain text when they finish. Reason: the swap is invisible at display sizes and keeps text selectable and accessible at rest. Rejected: matching hinting, which Avalonia geometry cannot do.
- **Glyphs without an outline are empty.** A color, emoji or bitmap glyph is judged by its font carrying color or bitmap tables, and a missing glyph (glyph 0) by its index, and both add nothing to an outline; features built on outlines fall back to a text piece for a character whose outline is empty. Reason: one bad character must not break an effect, and a color font's monochrome fallback outline is not what the text shows. Rejected: parsing `COLR` per glyph, which would keep a color font's plain glyphs but is not worth it for display text.
- **Holes are classified by containment, then winding.** Reason: containment alone misreads fonts whose contours overlap with the same winding (common in variable fonts), and winding alone depends on the font's convention (TrueType outer contours run clockwise, PostScript ones counter-clockwise).
- **Shards are triangles merged smallest first, as plain geometries.** Ear clipping with hole bridging handles any outline the contour model reads, and merging the smallest region first keeps shards of similar size out of the slivers a curve's fan of ears leaves; the points flattening adds along straight edges are dropped first, as they only add slivers. A shard is the boundary of its triangles (edges whose reverse it does not hold), so it draws as one figure without seams. `Of` returns `IReadOnlyList<Geometry>` and a shard pivots about its `Bounds` center. Reason: a caller places and spins a shard with what a `Geometry` already exposes. Rejected: a shard type carrying its centroid, a second public type for one point; Voronoi or random-line cuts, which need polygon clipping against curved outlines and holes.
- **Fill points are a jittered grid.** Reason: a grid gives the even density particles need to tile the letters, and a jitter of at most a quarter cell hides the grid's rows once the particles move while keeping every point in its own cell. Rejected: Poisson-disk sampling, which costs more for no visible difference at particle sizes. Edge points are spread evenly over each figure rather than exactly `spacing` apart, so a closed figure has no short last gap.
- **Straight segments are subdivided too.** Reason: a warp maps points, so a long straight stem with only its two ends would stay straight; subdividing at load keeps every later frame allocation-free apart from its output geometry.
- **On the Skia backend, a face the platform simulated is read from Avalonia.Skia's typeface, not the font data.** Since Avalonia 12.2, DirectWrite and fontconfig embolden or slant inside the typeface they match, and Avalonia.Skia adds through Skia only the simulations the platform did not apply; the font data holds the face as designed, so re-simulating it through Skia drew a heavier bold than the ink. Its `SKTypeface` and `PlatformSimulations` are internal to Avalonia.Skia and read through `[UnsafeAccessor]`. Reason: the outline must cover the ink Avalonia draws (BRIDGE-GLYPHS-005). Rejected for now: always reading the platform's typeface, which is what Avalonia draws but would move every outline off the public `TryGetStream` path to fix a case only simulation shows.

- **A variable instance's outline is read at its coordinates, not as Skia draws it.** An instance's glyphs come from Avalonia's managed `glyf` reader at the instance (`GetGlyphOutline`, its Skia path read as for any geometry), placed at the instance's advances. Reason: Avalonia tracks variations on `GlyphTypeface` so that outline readers are variation-correct whatever the platform draws, and Avalonia.Skia 12.2 draws text in the default glyph shapes with the instance's advances, which an outline matching it would copy as thin letters spread apart; the instance is what the settings ask for, matches the font's own static instance, and is what Skia will draw once it applies variations. SkiaSharp 3.119 has no variable-font arguments to read it through. Rejected: matching the ink, the rule BRIDGE-GLYPHS-005 follows for simulations, for instances too.
- **Where a run starts in the text comes from the line's bounds.** `TextLine.TextRuns` is in visual order, so the internal `ShapedRuns` reads each run's start from `GetTextBounds`, for the outline reader, the splitter (BRIDGE-TEXT) and `AnimatedText` (BRIDGE-ANIMATEDTEXT) alike. Reason: adding up run lengths gives wrong indices once anything is reordered, and in a right-to-left paragraph even one run is shifted, because the end-of-paragraph run comes first.

## Non-goals

- Stroke (single-line) fonts and open contours.
- Hinted outlines matching small text pixel for pixel.

## Open items

- The missing-glyph case of BRIDGE-GLYPHS-004 has no test. The emoji test does reach the color-font path: on the Windows headless font set the emoji shapes to a real glyph of Segoe UI Emoji, which the test checks is not glyph 0.
