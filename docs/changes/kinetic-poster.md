# Kinetic poster: every glyph effect on one scrubbable timeline

## Why

The backlog holds a `[SAMPLE]` Kinetic poster page chaining every glyph-geometry block, "deferred until those pieces have settled". They have: outlines, multi-contour morphs, warps, shards, particle text and `Distort` all shipped, each with a page of its own. No page uses them together, and Kinetic poem, the closest, had to rebuild two of them by hand because the recipes could not be sought.

`seekable-text-effects.md` fixes that. This page is its acceptance test: if a poster that uses every effect can be dragged back and forth from one slider, with no glyph code of its own, the change worked.

## What

A Showcase page, **Kinetic poster** (`--page kinetic-poster`). One portrait poster fills the stage. It composes itself over about 14 seconds and comes to rest as a finished print. A transport bar scrubs the whole thing, and a chip per act jumps to it.

Each act is the effect its words describe:

| Act | Text | Effect |
|---|---|---|
| Ink | *Signal* in Dancing Script | `WriteIn`, held |
| Count | a large `8` → `&` → `B` in Playfair Display | `MorphGlyphs`, held, so the counters open and close |
| Bend | THE LINE BENDS, in Archivo | the Twist and Wave warps |
| Break | UNTIL IT BREAKS | `Shatter`, held, re-forming when scrubbed back |
| Dust | NOISE | `Disintegrate`, then `Assemble`, through `AddEffect` |
| Melt | the whole poster | `Distort` with a looped `TurbulencePhase`, easing to still |

The rest state is the point: a two-color poster with every line locked into one grid. Pressing "Print" hides the controls, so it can be looked at.

## Decisions

- **No effect code in the page.** It may lay text out and place library calls on a timeline. A missing capability becomes a library fix or a backlog line, not a workaround. Reason: that is what makes it a test of the library, and the poem's workarounds are what prompted the change it depends on.
- **Kinetic poem stays.** Reason: it is paced by a beat and shows splits and staggers; the poster is paced by the hand on the slider and shows outlines and rasters. Their shared code goes away with `seekable-text-effects.md`.
- **Two blocks for a word with two effects.** Reason: a block hosts one split at a time. The act boundaries swap blocks at matching frames.
- **The slider shows `Dust` as whole or gone.** Particles are played, not sought, so scrubbing through that act switches between its end states and playing through it shows the particles. The act's caption says so. Reason: an honest limit, shown where it applies.
- **Two colors, three fonts, one grid.** Ink on warm paper, with one red. All fonts are already bundled. Reason: the effects are loud, so the design must not be.
- **Reduced motion shows the finished print**, with each act's text fading in. Reason: it is the recipes' own reduced form.

## Spec changes

None of its own. Anything the page needs changes the owning spec in the same commit. ARCHITECTURE §5 gains a line saying what the page is for and how it differs from Kinetic poem.

## Tasks

1. **Wait for `seekable-text-effects.md`.** The page does not start without `hold`, `step`, `Complete` and `AddEffect`.
2. **The print.** The finished poster as static XAML in a `Viewbox`, at 1400×1000 and 400×850. Get it right before anything moves.
3. **The timeline.** One act at a time, with its label and chip. After each, scrub from end to start and compare the first frame with the print's opposite end.
4. **Page test.** Seek to every label, forward and backward, in both motion modes: each act's text is drawn, no overlay or adorner is left behind, and leaving the page mid-act reverts cleanly.
5. **Frame time** of a full play on Desktop in Release, with the Melt act noted on its own, since `Distort` re-renders its child.
6. **Findings.** What the library made hard goes to the backlog under its spec id.
7. **Registration.** The nav entry, the printed snippet, the phone layout test. The backlog's Kinetic poster line is deleted.

The user judges the print after task 2 and the motion after task 3.

## Open questions

None.
