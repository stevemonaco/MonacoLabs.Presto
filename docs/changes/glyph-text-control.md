# A compositor-backed text control for character effects on long text

## Why

Split text animates controls. Even with lean text pieces (BRIDGE-TEXT's `TextPiece`), each animated character is an Avalonia visual, and every frame it pays the property system's cost: the change event, invalidation and the per-visual composition update. A probe (headless Skia, Release, median of 5, Inter 20 px, 2,303 characters with 1,824 animating `Y` and `Opacity`) measured, per frame, net of the unsplit block:

| Glyph as | visuals | split + layout | retained | UI work / frame | garbage / frame |
|---|---:|---:|---:|---:|---:|
| `TextBlock` (the old splitter) | 2785 | 46 ms | 21.8 MB | 7.1 ms | 1.56 MB |
| lean `Control` | 2303 | 3.4 ms | 9.7 MB | 4.7 ms | 1.56 MB |
| Avalonia `Visual` | 1824 | 2.2 ms | 6.7 MB | 4.6 ms | 1.56 MB |
| **composition visual** | 1824 | 2.1 ms | 3.6 MB | **1.9 ms** | **0.41 MB** |
| one control drawing every glyph | 1 | 1.5 ms | 0.3 MB | 1.1 ms | 0.23 MB |

A lean control fixes the split hitch and memory, but per frame a control and a bare visual cost the same; only composition visuals, which have no property system, cut the frame cost. They cannot replace the splitter's pieces without breaking what pieces are today (controls in `Chars`, style classes, input targets for `Draggable` and pointer proximity, arbitrary property animation, `Path` outlines), so the splitter keeps control pieces and long-text character effects get their own control.

## What

A new control, `GlyphText`, in `MonacoLabs.Presto.Controls`. It shows text like a `TextBlock` — `Text`, the font properties, `Foreground`, `TextWrapping`, `TextAlignment`, `LineHeight`, `LetterSpacing`, `FontFeatures`, `Padding`, `FlowDirection`, styled through Avalonia as any control — and lays it out with one `TextLayout`. It draws nothing itself: it builds one `CompositionCustomVisual` per glyph cluster, each drawing that cluster's glyphs sliced from the shaped runs (so kerning, ligatures and contextual alternates survive), under one container visual per line, attached as its element child visual.

**Glyphs are animation targets, not controls.** `GlyphText.Glyphs` (and `Words`, `Lines`) list `GlyphPiece` objects with typed metadata (index, word and line index, index in line, text, slot) and a member table (`IMemberTarget`, so trim- and AOT-clean): `X`, `Y`, `Scale`, `ScaleX`, `ScaleY`, `Rotate`, `RotateX`, `RotateY` and `Opacity` write straight to the visual's proxy (`Translation`, `Scale`, `RotationAngle` about `CenterPoint`, `Orientation`, `Opacity`); `SkewX`, `SkewY` and `Foreground` are drawn by the visual's handler, with every glyph's drawn state sent as one message per control per frame. `Presto.Animate(text.Glyphs, …)`, `Presto.Stagger` and `TextSplitter.StaggerByLine` work on them.

**Glyphs can play on the render thread.** `PrestoAvalonia.Animate` with a thread argument, `AnimateOnCompositor` and the inherited `PrestoAvalonia.Thread` take glyphs, words and lines as they take visuals, with the same choice between `UIThread`, `PreferCompositor` and `Compositor`. Every member has a render-thread form: the proxy members as key frame tracks, and the drawn ones played by the glyph's handler on the render thread's own frames. So a wave over a long paragraph goes on while the UI thread is blocked, and costs the UI thread nothing per frame. The default stays the UI thread, as everywhere else.

**Text reveals take it.** `TextReveal`, `CharCascade`, `WordFade`, `LineRise` and their markup extensions accept a `GlyphText` wherever they accept a `TextBlock`, playing on its glyphs, words or lines without a split. One that needs something a glyph does not have throws, naming it.

**A glyph can be found under a point.** `GlyphAt(Point)` returns the glyph whose slot holds a point in the control's coordinates, or null, for effects that follow the pointer.

**Re-layout.** A change to the text, the available width or a styled property rebuilds the glyphs after the layout pass, and effects registered with `AddEffect` run again over the new glyphs, keeping an effect's time through `Utils.KeepTime`, as `TextSplitter` does.

**What it does not do:** style classes on glyphs, arbitrary Avalonia properties or bindings on glyphs, glyphs as input elements, `Path` outlines, warps, blur or clip per glyph. Those stay with `TextSplitter`, whose pieces are controls.

## Decisions

- **Glyphs are composition visuals.** Reason: the frame cost of animated text is the property system each Avalonia visual carries (lean `Control` 4.7 ms and bare `Visual` 4.6 ms per frame, both 1.56 MB of garbage), which composition visuals drop (1.9 ms, 0.41 MB) while keeping a per-glyph object for slots, staggers and line containers. Rejected: a lean `Control` or `Visual` per glyph, which is what `TextSplitter` now uses for compatibility and does not cut the frame cost; one control drawing every glyph, cheapest when everything moves, which re-records all the text every frame however few glyphs move and has no per-glyph visual for compositor animations or line clipping.
- **A separate control, not a splitter mode.** Reason: composition glyphs cannot be what the splitter's pieces are (controls in `Chars`, style classes, input targets, any property by name, `Path` outlines), and a mode would make the splitter's API mean two things. Rejected: rebasing `TextSplitter` on composition visuals, which breaks the TypeLab and Typography interactions, class styling and per-piece effects.
- **The control owns its text and layout.** It lays out its own `TextLayout` and draws only through its glyphs. Reason: no host to hide, cover or hand back, so none of the splitter's covers apply, and the glyphs are by construction where the text is.
- **Glyphs come from the shaped runs.** Reason: a resting `GlyphText` draws exactly like a `TextBlock` with the same properties, including the contextual alternates and ligatures the splitter's per-piece shaping loses.
- **Drawn state goes in one message per control per frame.** Reason: `SendHandlerMessage` per glyph per frame would allocate per glyph again. Rejected: mutable state shared with the render thread, which can tear mid-frame.
- **Members over arbitrary properties.** Reason: a glyph has no property system to resolve names against, and a fixed member table keeps the adapter AOT-clean and its writes allocation-free. An unknown member name throws, listing the members.
- **The name is `GlyphText`.** Reason: it says what the control is made of. Rejected: `KineticText`, which sounds like an effect.
- **Skew is drawn, not composed.** `CompositionVisual` offers no skew and no public matrix (Avalonia 12.2.2), so the handler applies it about the glyph's center, innermost, which has to look like the same shorthands on a control. Its render bounds grow with the skew. Rejected: reaching the internal transform matrix, which would also replace the members composed beside it.
- **Drawn members play on the render thread through the handler.** For a compositor animation the handler gets the resolved tracks once and reads them at `CompositionNow` on its own animation frames. Reason: `SkewX`, `SkewY` and `Foreground` have no composition property to key, and without this one drawn member would send a whole effect to the UI thread. Task 5 checks that they keep step with the key frame tracks of the same glyph.
- **The compositor's rules carry over.** Ownership per member, the mirror that keeps time, playback control, `Then`, and one thread per element while animations combine (BRIDGE-THREAD) hold for a glyph as for a visual. Reason: one model to learn, and a glyph is cheaper than a visual, not different.
- **Glyphs that start together share their tracks.** Two glyphs whose animation differs only in its delay use one compiled track. Reason: a sampled start costs about 63 KB per target (BRIDGE-THREAD), which 1,800 glyphs cannot each pay. Function values that differ per glyph compile on their own, and the guide says what that costs.
- **Reveals play on the glyphs in this change.** Reason: long text is where a split costs most, and a control no recipe accepts would be found by nobody.
- **Blur and clip per glyph stay out.** Reason: nothing needs them yet, and a blur per glyph is a filter pass per glyph. `LineRise` clips whole lines, which the line containers do.
- **`GlyphAt` tests slots, not ink.** Reason: pointer effects want the nearest letter to react without gaps, and a slot does not move while its glyph animates.

## Spec changes

**New spec** `docs/specs/avalonia-bridge/glyph-text.md` (`BRIDGE-GLYPHTEXT`), owning `GlyphText` and `GlyphPiece`, depending on BRIDGE-TARGETS, BRIDGE-TEXT, CORE-UTILS and BRIDGE-THREAD. Draft requirements:
- `GlyphText` shall measure and arrange like a `TextBlock` with the same text, font, wrapping, alignment, line height, letter spacing, features, padding and flow direction.
- At rest it shall draw pixel-identically to that `TextBlock`.
- It shall hold one glyph per grapheme cluster, in reading order, one word per run of non-whitespace and one line per laid-out line, each with its slot, text, line index and index in line.
- Each glyph's members shall write the matching property of its composition visual; `SkewX`, `SkewY` and `Foreground` shall reach the render thread in one message per control per frame.
- A glyph with any mix of transform members shall be drawn as a control with the same shorthands is.
- A compositor animation of glyphs, words or lines shall carry every member, draw what the same animation on the UI thread draws, and go on while the UI thread is blocked.
- Under `PreferCompositor` glyph animations shall play on the render thread unless they combine with one on the UI thread.
- Glyphs animated together whose tracks differ only in their delay shall share them.
- `GlyphAt` shall return the glyph whose slot contains the point, or null.
- A change to the text, the available width or a property that affects layout shall rebuild the glyphs after the layout pass and run the effects again, keeping their time.
- Animating an unknown member shall throw, listing the members.
- The control's automation name shall be its text, and glyphs shall not appear in the automation tree.

**BRIDGE-TEXT** (`text.md`): `StaggerByLine` and `LineHeightOf` also accept a `GlyphPiece`; a Decision points long-text character effects at `GlyphText`.

**BRIDGE-TARGETS** (`property-resolution.md`): a `GlyphPiece` resolves through its member table and is owned by its control for detach tracking and scope pruning.

**BRIDGE-THREAD** (`animation-thread.md`): `GlyphPiece` joins `Visual` as a compositor target, with the drawn members as tracks of their own; the edge case that skew is UI-thread only is limited to controls.

**BRIDGE-TEXTREVEAL** (`text-reveal.md`) and **BRIDGE-RECIPES**: the text reveals accept a `GlyphText`.

## Tasks

1. **Draft spec.** `glyph-text.md` and its index row, requirements before code.
2. **Layout and glyph tree.** `GlyphText` properties, measure and arrange through one `TextLayout`; cluster slicing from the shaped runs; the line containers and glyph visuals as the element child visual; rebuild after a layout change; automation. Tests: size matches a `TextBlock` with the same properties; slots match `TextLayout.HitTestTextPosition`; a rendered frame matches the `TextBlock`'s for left, centered and right-to-left text and a gradient `Foreground`.
3. **Glyph members.** The member table, proxy writes, the drawn-state message with skew and `Foreground`, `GlyphAt`, owner and detach routing. Tests: values reach the composition proxies; a skewed, turned and scaled glyph matches a control with the same shorthands; one message per frame for any glyph count; an unknown member throws; an allocation budget per animated glyph per frame.
4. **Effects, staggers and reveals.** `AddEffect` with `KeepTime`, `StaggerByLine`/`LineHeightOf` on glyphs, and the text reveals with their reduced forms. Tests ported from `TextSplitTests`' effect tests.
5. **The render thread.** First a spike: the handler plays a skew beside a `Translation` key frame track with only the compositor's clock running, and both stay within a pixel of the UI thread's frames. Then glyphs as compositor targets, shared tracks and the thread property. Tests: each member drawn frame by frame against the UI thread; a 240 ms freeze; pause, seek, reverse and revert; a rebuild while playing; a hover wave that meets an entrance.
6. **Benchmark.** The probe's long-text case as a bridge test with budgets for build time, retained bytes and per-frame bytes, beside `TextSplitter`'s; for the render thread also the cost and bytes of starting a staggered effect on every glyph.
7. **Gallery.** A Reference page with a long-paragraph character wave and reveal on `GlyphText` beside the same on `TextSplitter`, with a frame-time readout, a thread switch and a button that freezes the UI thread. Visual check on the Desktop sample.
8. **AOT and docs.** An AOT probe case animating a `GlyphPiece` by name on both threads; `PublicAPI.Unshipped.txt`; GUIDE section and `llms.txt`.

## Open questions

None. The spike in task 5 decides how the drawn members keep step; if they cannot, an effect that uses one plays on the UI thread and the spec says so.
