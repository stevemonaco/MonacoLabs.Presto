---
id: BRIDGE-GLASS
title: Glass
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Glass.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/GlassDrawOperation.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/GlassProgram.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/GlassGroup.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/GlassGroupDrawOperation.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/GlassPanel.cs
types:
  - Glass
  - GlassGroup
tests:
  - GlassTests
  - GlassGroupTests
upstream: []
depends:
  - BRIDGE-BACKENDS
  - BRIDGE-SHADERS
  - BRIDGE-EFFECTS
  - BRIDGE-TARGETS
  - BRIDGE-REDUCED
  - BRIDGE-CONNECTOR
---

# Glass

## Purpose

`Glass` is a decorator whose background is the live content behind it, bent through a rounded slab with a beveled edge, a color fringe, frost, a tint and a lit rim. In a `GlassGroup`, panels that come close flow into one shape. `Glass.ShaderEffect` replaces the built-in look with a source program of the app's (BRIDGE-SHADERS), whose `content` is the backdrop. It draws through the backdrop fill of BRIDGE-BACKENDS.

## Requirements

### The look

- **BRIDGE-GLASS-001** — `Glass` shall fill its bounds, rounded by `CornerRadius`, with what is drawn behind it, bent as through a slab of that shape: near the edge by the slope of its bevel, and not at all where the slab is flat.
  - Tests: `GlassTests.TheEdgeShowsWhatLiesFurtherInAndTheFlatMiddleWhatIsUnderIt`, `GlassTests.AResizedGlassBendsAtItsNewEdge`
- **BRIDGE-GLASS-002** — `Thickness` shall set how far the edge bends light and `Bevel` how wide, in DIPs from the edge, the bending part is; with either at 0 the backdrop shall show unbent. A `Bevel` past the middle of the shorter side shall count as reaching it.
  - Tests: `GlassTests.WithoutThicknessOrBevelNothingBends`, `GlassTests.TheUniformsFollowThePropertiesTheSizeAndTheCorners`
- **BRIDGE-GLASS-003** — `Dispersion`, a share from 0 to 1, shall bend red by that share less than green and blue by that share more, so a color fringe shows where the edge bends light and nowhere else.
  - Tests: `GlassTests.DispersionFringesTheEdgeAndNotTheMiddle`
- **BRIDGE-GLASS-004** — `Frost` shall blur the backdrop by that radius in DIPs before it is bent.
  - Tests: `GlassTests.FrostBlursTheBackdrop`
- **BRIDGE-GLASS-005** — `Tint` shall be drawn over the backdrop at its color's own alpha.
  - Tests: `GlassTests.TheTintLiesOverTheBackdropAtItsOwnAlpha`
- **BRIDGE-GLASS-006** — `Rim`, a strength from 0 to 1, shall light the edge with white, brightest where the edge faces `LightAngle`, the direction the light comes from in degrees clockwise from the right.
  - Tests: `GlassTests.TheRimIsBrightestWhereItFacesTheLight`
- **BRIDGE-GLASS-016** — `CornerRadius` shall set each corner on its own; radii too large for a side shall shrink together, the bevel and the rim following the outline drawn.
  - Tests: `GlassTests.EachCornerHasItsOwnRadius`, `GlassTests.TheUniformsFollowThePropertiesTheSizeAndTheCorners`
- **BRIDGE-GLASS-017** — `Thickness`, `Bevel` and `Frost` below 0 shall count as 0, `Dispersion` and `Rim` shall be clamped to 0–1, and a number that is not finite shall be rejected with `ArgumentException`.
  - Tests: `GlassTests.TheDefaultsAreClearGlassAndBadValuesAreClampedOrRejected`
- **BRIDGE-GLASS-007** — Every look property shall be animatable by name, as any Avalonia property is (BRIDGE-TARGETS), and a change shall show in the next frame.
  - Tests: `GlassTests.TheLookAnimatesByName`, `GlassTests.InXamlTheLookIsSetByAttributes`

### The backdrop

- **BRIDGE-GLASS-008** — `Glass` shall bend only what lies within its own bounds, or in a group the group's (BRIDGE-GLASS-037): a sample point past them shall take the nearest pixel inside.
  - Tests: `GlassTests.TheEdgeNeverShowsWhatLiesPastTheGlass`
- **BRIDGE-GLASS-009** — When anything behind the glass changes, or the glass moves, the glass shall show it in the same frame, the same as if the whole window had been redrawn.
  - Tests: `GlassTests.ContentChangingUnderTheGlassShowsAsAFullRedrawWould`, `GlassTests.AMovingGlassShowsAsAFullRedrawWould`

- **BRIDGE-GLASS-018** — While neither the glass nor anything behind it changes, the glass shall not be redrawn and shall request no frames.
  - Tests: `GlassTests.AGlassOverStillContentRedrawsNothing`

### The child and input

- **BRIDGE-GLASS-010** — The child shall be drawn over the glass, unbent, and take input as it does in any decorator. It shall not be clipped to the corners.
  - Tests: `GlassTests.TheChildIsDrawnOverTheGlassUnbentAndUnclipped`, `GlassTests.TheGlassIsHitInItsRoundedShapeAndItsChildTakesInput`
- **BRIDGE-GLASS-019** — `Glass` shall take part in hit testing within its rounded shape, whatever its `Tint`, and let input outside its corners through to what is behind.
  - Tests: `GlassTests.TheGlassIsHitInItsRoundedShapeAndItsChildTakesInput`

### Fallback

- **BRIDGE-GLASS-011** — Where the backend does not draw the program (BRIDGE-BACKENDS-043), or the backdrop cannot be read (BRIDGE-BACKENDS-037), `Glass` shall be a frosted panel: `Tint` in its rounded shape, over a blur of radius `Frost` of what the layer it draws into holds, with no bend, fringe or rim. This shall be decided on each draw.
  - Tests: `GlassTests.InsideALayerTheGlassIsAFrostedPanel`, `GlassTests.AnUncompiledProgramGivesTheFrostedPanel`
- **BRIDGE-GLASS-012** — Where a backdrop blur does not draw either, `Glass` shall draw `Tint` alone.
  - Tests: `GlassTests.WithoutShadersOrABackdropTheTintIsDrawnAlone`

### Groups

- **BRIDGE-GLASS-013** — `Glass` panels in one `GlassGroup` that come close shall flow into one shape, whose bevel and rim run around the joined outline, and part again as they move away.
  - Tests: `GlassGroupTests.PanelsFlowTogetherAsTheyComeCloseAndPartAgain`, `GlassGroupTests.TheRimRunsAroundTheJoinedOutlineAndNotAcrossTheGap`
- **BRIDGE-GLASS-014** — When a panel leaves its group while joined to another, by being removed, reparented or hidden, the shape shall go on without it in the next frame, and the group shall hold no reference to a panel no longer in it.
  - Tests: `GlassGroupTests.APanelThatLeavesMidMergeLeavesTheOthersAsTheyWouldBeWithoutIt`, `GlassGroupTests.ARemovedPanelIsNotKeptAliveByItsGroup`, `GlassGroupTests.APanelDrawsAloneOutsideAndMergesWithTheNearestGroup`
- **BRIDGE-GLASS-025** — `MergeDistance`, in DIPs, shall be the gap between two facing edges below which they bulge toward each other; they shall touch at half of it. At 0 panels shall only overlap. A value below 0 shall count as 0, and one that is not finite shall be rejected with `ArgumentException`.
  - Tests: `GlassGroupTests.PanelsFlowTogetherAsTheyComeCloseAndPartAgain`, `GlassGroupTests.TheMergeDistanceSetsHowFarPanelsReach`
- **BRIDGE-GLASS-026** (inherited) — When nothing is set, `MergeDistance` shall be 32.
  - Tests: `GlassGroupTests.TheMergeDistanceSetsHowFarPanelsReach`
- **BRIDGE-GLASS-027** — A panel further than `MergeDistance` from every other shall look as it does alone, its transform and opacity included, but for its frost (BRIDGE-GLASS-029), the antialiasing of its outline and the lit line, which keeps its width when the panel is scaled.
  - Tests: `GlassGroupTests.DistantPanelsAreDrawnAsTheyWouldBeAlone`
- **BRIDGE-GLASS-028** — Where panels merge, each point of the shape shall take `Thickness`, `Bevel`, `Dispersion`, `Tint`, `Rim` and `LightAngle` from the panels around it, blended by nearness. A change of any of them shall show in the next frame.
  - Tests: `GlassGroupTests.AMergedShapeBlendsThePanelsLooksByNearness`, `GlassGroupTests.AChangedLookShowsInTheNextFrame`
- **BRIDGE-GLASS-029** — All the merging panels of a group shall have one frost: the average of their `Frost`, weighted by each panel's area times its opacity.
  - Tests: `GlassGroupTests.TheFrostOfAGroupIsItsPanelsAveragedByTheirSizeAndOpacity`
- **BRIDGE-GLASS-030** — When a panel or an ancestor of it inside the group moves or fades on the UI thread, by layout, a render transform or a layout transition, the shape shall follow in the same frame as the panel's child.
  - Tests: `GlassGroupTests.AnAnimatedPanelMergesFrameByFrameInStepWithItsChild`
- **BRIDGE-GLASS-031** — While a panel fades, its glass and its bridges to the others shall fade with it, without a jump at either end, and the panels it overlaps or joins shall stay as opaque as they are. A panel of no size or no opacity shall add nothing.
  - Tests: `GlassGroupTests.APanelFadingOnEitherThreadLetsGoWithoutAJump`, `GlassGroupTests.AFadedPanelLeavesTheOneItOverlapsWhole`, `GlassGroupTests.APanelThatLeavesMidMergeLeavesTheOthersAsTheyWouldBeWithoutIt`
- **BRIDGE-GLASS-032** — A panel shall belong to the nearest `GlassGroup` around it, and to no other.
  - Tests: `GlassGroupTests.APanelDrawsAloneOutsideAndMergesWithTheNearestGroup`
- **BRIDGE-GLASS-033** — The eight panels that have been in a group longest shall merge. Any past them shall draw alone, and the next in line shall take the place of one that leaves.
  - Tests: `GlassGroupTests.PanelsPastTheLimitDrawAloneUntilThereIsRoom`
- **BRIDGE-GLASS-034** — While a panel has a `ShaderEffect`, it shall stay out of the merge, draw its program alone and take no place among the eight.
  - Tests: `GlassGroupTests.APanelWithAShaderEffectStaysOutOfTheMerge`
- **BRIDGE-GLASS-035** — A panel in a group and its child shall take input as they do alone. The group itself and the glass between panels shall take none.
  - Tests: `GlassGroupTests.PanelsAndTheirChildrenTakeInputAndTheGapLetsItThrough`
- **BRIDGE-GLASS-036** — Where BRIDGE-GLASS-011 or BRIDGE-GLASS-012 gives a glass its fallback, each panel of a group shall be its own frosted panel, at its own frost, transform and opacity, and none shall merge.
  - Tests: `GlassGroupTests.InsideALayerEachPanelIsItsOwnFrostedPanel`, `GlassGroupTests.AnUncompiledProgramGivesEachPanelItsFrostedPanel`
- **BRIDGE-GLASS-037** — The group shall read, redraw and draw into its own bounds only: the glass is cut off there, a sample point past them takes the nearest pixel inside, and BRIDGE-GLASS-009 holds for the group as for a glass.
  - Tests: `GlassGroupTests.ContentChangingUnderAGroupShowsAsAFullRedrawWould`

- **BRIDGE-GLASS-038** — A group shall draw with a program made for its number of panels, and with the one that fades panels only while their opacities differ, each compiled when first drawn.
  - Tests: `GlassGroupTests.AGroupsProgramIsMadeForItsPanelsAndFadesOnlyWhenTheyDiffer`

### Your own program

- **BRIDGE-GLASS-015** — When `ShaderEffect` is set to a source effect, `Glass` shall draw its program in place of the built-in look, in the same rounded shape, its `content` the backdrop sampled in DIPs from the glass's top left and past its bounds by the effect's `TileMode`. `Frost` shall blur `content` first; `Tint` and the other look properties shall not be drawn, except `Tint` in the fallback.
  - Tests: `GlassTests.AShaderEffectReplacesTheLookAndKeepsTheCornersAndTheFrost`, `GlassTests.PastTheBackdropAShaderEffectsTileModeApplies`, `GlassTests.AnUncompiledProgramGivesTheFrostedPanel`
- **BRIDGE-GLASS-020** — Where the program declares it, `float2 size` shall be the glass's size in DIPs, set on a copy of the effect's values so the app's effect is never written.
  - Tests: `GlassTests.AShaderEffectReplacesTheLookAndKeepsTheCornersAndTheFrost`
- **BRIDGE-GLASS-021** — Setting `ShaderEffect` to an effect whose program is not a `Shader` with `content` as its only child shall throw `ArgumentException` and leave the property unchanged.
  - Tests: `GlassTests.AnEffectThatIsNoSourceProgramIsRejected`
- **BRIDGE-GLASS-022** — While the glass is attached, a change of the effect shall redraw it; a detached glass, or one whose `ShaderEffect` was replaced, shall hold no handler on it.
  - Tests: `GlassTests.ADetachedGlassHoldsNoHandlerAndAReattachedOneBendsAndRedrawsAgain`

### The app's own backdrop effect

- **BRIDGE-GLASS-023** — `Glass` shall never set its own `BackdropEffect`. One the app sets, or animates with `BackdropBlur` (BRIDGE-EFFECTS), shall be drawn under the glass, which then bends its result.
  - Tests: `GlassTests.TheGlassLeavesItsOwnBackdropEffectToTheApp`

### Defaults

- **BRIDGE-GLASS-024** (inherited) — When nothing is set, `CornerRadius` shall be 20, `Thickness` 24, `Bevel` 16, `Dispersion` 0.1, `Frost` 2, `Tint` white at an alpha of 48 of 255, `Rim` 0.7 and `LightAngle` 225, the top left.
  - Tests: `GlassTests.TheDefaultsAreClearGlassAndBadValuesAreClampedOrRejected`

## Invariants

- No type of the feature names a Skia type (BRIDGE-BACKENDS-015).
- The backdrop is read again on every draw; no picture of it is kept between frames.

## Edge cases

- Where two glasses overlap outside a group, the upper one bends what is drawn beneath it, the lower one included; nothing more is promised.
- Opacity on the glass or an ancestor opens no layer, so the glass still bends. An `Effect` or an `OpacityMask`, the glass's own included, opens one and gives the fallback, as does `Opacity` where Avalonia draws it through a layer. The fallback's blur then shows only what the layer holds, not the window behind it.
- In a `BitmapCache`, `content` is what the cached content drew under the glass, else transparent, so the tint and the rim remain.
- A `VisualBrush` of the glass records without a surface and shows the tint alone.
- Anything that redraws on the glass, such as a blinking caret in its child, redraws everything under its bounds.

- An app's `BackdropEffect` on a `Glass` covers its whole rectangle, so it also shows in the corners the rounded shape leaves empty; `Frost` stays inside the shape.
- `ClipToBounds` clips the child to the glass's rectangle, not to its corners; a `Border` with the same `CornerRadius` around the child clips to those.
- The glass has one visual child more than its `Child`, an empty one that never draws or takes input (see An invisible marker).
- With a `Thickness` well above `Bevel` the edge shows what lies far across the glass, mirrored, as a thick lens does.
- A group draws its glass beneath its whole layout: a `Background` on a panel inside the group covers the glass, and content between two panels lies over the bridge that joins them.
- A panel at the edge of its group is cut where it bulges or is scaled past it; `Padding` on the group makes room. A clip inside the group, such as a `ScrollViewer`'s, does not clip the glass.
- An `Effect` or `OpacityMask` on a panel or between it and its group changes the child but not the glass, so a shadow there does not cost the refraction.
- A `BackdropEffect` of the app's on a panel covers the glass the group drew for it.
- A motion or fade on the compositor (BRIDGE-THREAD) is followed from its playback mirror, as a connector's is (BRIDGE-CONNECTOR-016): the glass trails the child by what the render thread is ahead, and is exact again when the motion ends. An app that wants them in step plays it on the UI thread.
- A skewed panel, or one turned in 3D, is drawn as the nearest box that is only scaled and turned.
- Three or more panels that meet at one point join in the order they came to the group, so the hollow between them can be a little uneven.
- Two panels side by side with straight edges in line and less than half of `MergeDistance` between them swell a little past those edges where they meet; rounded corners take that up.

## Threading and lifetime

- The look properties are set on the UI thread, and the glass is drawn from a snapshot of them on the render thread. Which form it draws is decided there, on each draw.
- The glass listens to its `ShaderEffect` only while it is in the visual tree. The marker belongs to the glass for good, and Avalonia tracks its effect only while it is attached.
- A group follows each of its panels with the class a connector follows its ends with, only while the panel is attached to it, and gathers them into one snapshot when it is drawn on the UI thread.

## Reduced motion

- Not affected: glass has no motion of its own and moves only when something animates it.

## Allocation

- Each frame in which a panel of a group moves or changes also allocates a list of the panels, their uniforms and a draw operation.
- A draw allocates what a backdrop fill does (BRIDGE-BACKENDS Allocation). Each change of a property also records a draw operation and an array of the uniforms. It is not budgeted.

## Provenance

- No upstream counterpart.

## Decisions

- **Refraction is computed from the panel's own shape.** A signed distance to the rounded rectangle gives the bevel's height, the height gives a normal, and the normal bends the sample point. Reason: it follows any size and corner radius with no texture, and it is how the Codrops cards work. Rejected: a displacement image per size.
- **Merging is a smooth minimum of those distances.** Reason: the bevel then runs correctly around the joined outline. Rejected: `Distort.Goo`, which blurs and thresholds pixels and leaves no edge to light.
- **A decorator with named properties, not a shorthand on any `Visual`.** Reason: it has its own drawing, a fallback and a group, and eight shorthands would crowd every builder. Rejected: extending `BackdropBlur`.
- **No glass over glass.** Where two overlap outside a group, the upper one bends what is drawn beneath, the lower panel included, and nothing more is promised. Reason: each level is another copy of the surface.
- **An invisible marker makes the compositor redraw what lies under the glass.** A child arranged over the glass's bounds, with `Opacity` 0, a `BackdropEffect` blur of radius 1 and a `VolatileBackdropEffectCache`, never draws, but Avalonia adds its whole pixel bounds to the dirty region when a change touches them. Reason: without it, a partial redraw leaves last frame's glass under the glass, which is then bent again: 400 to 702 wrong pixels when content under a glass changed, and none with the marker, at scales 1, 1.25 and 1.5, but for up to 12 pixels of text on one edge row at 1.25 that Avalonia's own volatile effect gets wrong too. All of it is public API, but no API promises it, so a test has to compare a partial redraw with a full one. Rejected: a radius of 0, which the volatile pass skips; the effect on the glass itself, right but drawn, at 1.24 to 1.41 ms for four panels against 0.56 to 0.62; a retained cache, which redraws only part of the bounds.
- **The glass copies its own region of the surface and samples the copy.** Reason: it is the cheapest path that gives a program `content` (see the cost below). Rejected: sampling the result of a `BackdropEffect` blur on the same visual, 1.53 to 1.69 ms for four panels, which blurs outside the rounded corners; a layer with a displacement filter as its backdrop per color channel, 1.72 to 1.85 ms and no `content`; copying the whole surface, 0.75 to 0.79 ms in a 1200×900 window and more in a larger one.
- **Inside a layer the glass is a frosted panel.** Reason: the surface then lacks what the layer holds, such as the card around the glass, and bending the window without it would show a picture that is not there. The glass's own `Effect` or `OpacityMask` would leave the right backdrop, but the draw cannot tell that case apart, so it falls back too, and a shadow has to be drawn some other way. Rejected: showing the window through the layer, which nothing in Avalonia 12.2 reads.
- **The cost is a copy per panel, and less than `BackdropBlur`.** Measured on a Ryzen 9 9950X and an Intel Arc B580, Windows 11, high performance power plan, scale 1, 420×132 panels over a list that moves every frame; milliseconds from a synchronous flush before the panels to one after them, medians of 121 frames in Release, as the range over the last two of three rounds. The browser is a WASM AOT Release publish in headless Edge (WebGL), and its column also reads one pixel at each end, which waits for the GPU:

  | Drawn | Desktop (OpenGL, 1200×900), 1 panel | 4 panels | Browser, 4 panels |
  |---|---|---|---|
  | Nothing (the two flushes) | 0.27 | | 0.8 |
  | `BackdropBlur` 16 (retained) | 0.73 to 0.91 | 1.78 to 1.89 | 1.5 to 1.6 |
  | `BackdropBlur` 16, volatile | 0.61 to 0.74 | 1.34 to 1.40 | 1.4 |
  | Glass | 0.39 to 0.42 | 0.56 to 0.62 | 1.0 |
  | Glass, frost 16 | 0.73 to 0.80 | 1.29 to 1.54 | 1.6 |

  Reason: four frosted panels leave about nine tenths of a 60 Hz frame, so the glass can be live rather than a still copy. Not in the numbers: redrawing what lies under a panel, which a small change beneath it causes for its whole bounds. Phones, higher scalings and a software-rendered browser were not measured.

- **The bend is a ray refracted through the slab.** The bevel is a quarter ellipse, `Thickness` high and `Bevel` wide; a ray from above is refracted at its surface with an index of 1.5 and followed down through `Thickness`, so the edge pixel samples about as far in as the glass is thick. Reason: it bends most at the very edge, dies out smoothly where the slab turns flat, and always samples inwards, so the limit of BRIDGE-GLASS-008 is met only by very thick glass. The normal is a difference of neighboring distances, so it works for any distance function, a merged one included. Rejected: following the ray only through the bevel's height at that point, which bends nothing at the edge itself, where glass bends most.
- **The property is `ShaderEffect`, not the proposal's `Effect`.** Reason: `Visual.Effect` exists and means a blur or a shadow over the whole control; hiding it would give a style's `Effect` setter and an animation by name another meaning on a `Glass`. `ShaderEffect` is also what `ShaderCanvas`, `Shine`, `FilteredImage` and `Distort` call theirs.
- **A program without `content` is rejected.** Reason: it would draw nothing (BRIDGE-BACKENDS-041), silently, and a `ShaderCanvas` is the control for one.
- **The glass is hit-testable whatever its tint.** Reason: it reads as a solid panel, so a press on it should not reach the content it covers, as with a `Border` that has a background. `IsHitTestVisible` turns it off, the child included.
- **The child is not clipped to the corners.** Reason: no `Decorator` clips on its own, a focus ring or a shadow of the child may reach past the edge, and Avalonia's rounded clip for `ClipToBounds` is an internal interface.
- **The default tint does not promise legible text.** Looked at on Desktop over the Photo viewer and Marquee pages: white text on the default glass reads well over a dark page and blue sky and is lost over white clouds. No default can serve both text colors: white text keeps a contrast of 4.5:1 over any backdrop from a black tint of 54% on, and black text from a white tint of 46% on, and either hides most of the refraction. So the default stays faint, and an app that puts text over a backdrop it does not control sets a tint of that strength; a black one of 55% was looked at and reads over clouds and grass alike. Rejected: a stronger default, which would make every lens and empty panel a gray plate; choosing the tint from the backdrop, which would have to read pixels back.
- **A group is a decorator that draws for its panels.** Each `Glass` finds the nearest group when it is attached and tells it when it leaves, and draws nothing but its hit shape while the group draws it. Reason: one shape needs one draw, and one draw needs one read of the backdrop; registering from the panel also covers templates, virtualized lists and reparenting without a walk of the tree. Rejected: an attached property with a group name, which has no bounds to draw in and no place beneath the children.
- **The group's bounds are the area read and redrawn.** Reason: the joined shape bulges past every panel, and a bound around the panels would change with each move. The cost is a copy, a blur and a fill of the whole group, and a redraw of what lies under it whenever any of that changes, so a group belongs around a toolbar and not around a window.
- **The distance is where the flow begins.** The smooth minimum is quadratic, `mix(a, b, t) - k·t·(1 - t)` with `t` clamped, so panels further apart than `MergeDistance` do not touch each other's shape at all, facing edges meet at half of it, and `t` is each panel's share of the look and the normal. Reason: a panel far away has to look as it does alone. Rejected: an exponential one, in which every panel moves every other a little.
- **Each panel keeps its look, blended by nearness.** Reason: panels then look the same in a group and out of it, and a tinted button colors only its own end of a bridge. Rejected: look properties on the group, which would double eight of them and leave a panel's own without effect.
- **One frost for a group, averaged by size and opacity.** Reason: there is one read and so one blur; weighting lets a panel that shrinks or fades let go of its share by degrees. Rejected: the largest `Frost`, which jumps when that panel is gone; a blur per panel, which costs a pass each.
- **A fade is drawn in layers.** For each distinct opacity among its panels the group draws the shape of those at least that opaque, weighted by the step to the next. Reason: a distance has no half-present panel, so only a mix of the shape with and without it is right at both ends, over an overlapped panel too; panels of one opacity, the usual case, cost one layer. Rejected: shrinking the panel as it fades, which draws a half-opaque one too small; weighting the distance, which leaves a hole in the panel under it.
- **Eight panels merge at most.** Uniform arrays are unsupported (BRIDGE-SHADERS-005), so each is six numbered uniforms, and every pixel measures its distance to every panel. The rest draw alone, first come first served. Reason: a toolbar fits, and a panel past the limit should lose the flow and not vanish. Rejected: choosing by nearness, which would swap panels in mid-motion.
- **A program per number of panels, fading or not.** Reason: the driver compiles a program as it is first drawn, in the frame that draws it, and one program for eight fading panels took 2.9 to 4.6 s of a first frame. Measured once each with temporary code, as the frame that first draws a group in a Release gallery on Windows 11 with an Arc B580, about 250 ms of which is the page itself: 300 ms for two panels, 400 for six and 500 for eight; fading, 510 for four, 820 for six and 1,430 for eight. So the first fade of a large group can still cost a visible pause; panels that scale from small keep to the cheap program. Rejected: compiling them all ahead, which moves the wait to where nothing may need it.
- **A panel with a `ShaderEffect` stays out.** Reason: the program draws one rounded shape and knows nothing of the distances, so there is nothing to blend it by.
- **A layout transition of a panel is eased on the UI thread,** as it is for the end of a connector (BRIDGE-CONNECTOR-013), and with the same class. Reason: the glass and the child must land in the same frame, and the group is drawn from the UI thread.

## Non-goals

- Light that comes from outside the panel's bounds, and refraction between stacked glasses.
- Showing the window behind a layer the glass is in.

## Open items

- The NativeAOT path (the look and `MergeDistance` animated by name, the group's program, a `ShaderEffect` and the `[UnsafeAccessor]`s of the backdrop read and the frosted fallback) is pinned by the AOT probe's `glass` case (`tests/MonacoLabs.Presto.AotProbe`), not by the suites.
