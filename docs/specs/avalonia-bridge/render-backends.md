---
id: BRIDGE-BACKENDS
title: Render backends
package: MonacoLabs.Presto.Avalonia
namespaces: []
sources:
  - MonacoLabs.Presto.Avalonia/Rendering
  - MonacoLabs.Presto.Avalonia.Skia
types: []
tests:
  - RenderBackendTests
  - FilteredImageTests
  - DistortTests
  - GlyphOutlineTests
  - ParticleSceneTests
  - CompositorRenderTests
  - ShaderProgramTests
  - PrestoAvaloniaTests
  - ShaderSupportTests
  - ShaderAssetsTests
  - SkiaBackendTests
upstream: []
depends: []
---

# Render backends

## Purpose

The internal seam between the bridge's features and what draws them, for drawing Avalonia's own API cannot express. A feature describes what it draws as plain data and asks the backend of its drawing context to draw it, or asks the platform's backend for an outline as plain data; everything that names a SkiaSharp or Avalonia.Skia type is inside the Skia backend. BRIDGE-IMAGE and BRIDGE-DISTORT draw their filter layers through it, and BRIDGE-GLYPHS reads text and geometry outlines, for itself and for BRIDGE-SHAPES' morphs. BRIDGE-PARTICLES draws its blended particles through it, and BRIDGE-SCENES a scene's own blended drawing and, through the same fill as the particles, its dots (`CompositorScene.FillDots`); its lines go through a stroke (`CompositorScene.StrokeLines`). BRIDGE-SHADERS compiles its programs through the providers (`IRenderBackendProvider`), each of which answers for one renderer, Skia's included; a filter layer draws them as `Program` elements, a source layer fills its bounds through a program that samples image children, a program fill fills a shape through one, for `CompositorScene.FillShader` (BRIDGE-SCENES), and a backdrop fill fills a shape through one that samples what is already drawn there, for BRIDGE-GLASS. It has no public types.

## Requirements

### Selection

- **BRIDGE-BACKENDS-045** — When a drawing context, a geometry or the platform's shaders are asked about, the registered providers shall be asked from the last registered to the first, then the Skia one, and the first that answers shall be used, each question on its own; when none answers, the neutral backend shall be. The requirements below say what the Skia provider answers.
  - Tests: `RenderBackendTests.ARegisteredProviderDrawsItsOwnContextsAndLeavesTheOthersToSkia`, `RenderBackendTests.AProviderThatOnlyDrawsLeavesOutlinesToSkia`, `RenderBackendTests.TheLastRegisteredProviderIsAskedFirst`
- **BRIDGE-BACKENDS-046** — When a registration is disposed, its provider shall no longer be asked.
  - Tests: `RenderBackendTests.ADisposedRegistrationIsNoLongerAsked`
- **BRIDGE-BACKENDS-047** — When a provider is registered after a program was built, it shall answer for that program as for one built later, except that a program it rejects shall read as not compiled, without an error.
  - Tests: `ShaderProgramTests.AProviderRegisteredLaterAnswersForAProgramBuiltBefore`
- **BRIDGE-BACKENDS-048** — The Skia provider shall be found without a call by the app, on any thread and before Avalonia's platform is set up, also trimmed and under NativeAOT.
  - Tests: `ShaderProgramTests.AProgramCompilesOffTheUiThreadWithoutAPlatform`, `ShaderAssetsTests.EveryShaderAssetCompiles`, `SkiaBackendTests.TheSkiaBackendIsFoundSoABadProgramThrows`
- **BRIDGE-BACKENDS-049** — When the Skia backend's assembly is not there, the neutral backend shall draw and read, and building a program shall not throw.
  - Tests: `RenderBackendTests.WithoutTheSkiaAssemblyTheNeutralBackendDrawsAndProgramsBuild`
- **BRIDGE-BACKENDS-001** — When Avalonia.Skia draws with SkiaSharp and the drawing context offers a Skia API lease of Avalonia.Skia's own, the Skia backend shall draw into it and report every feature supported, except `Shaders`, which it shall report only while Skia's native library loads, `Gpu`, which it shall report only while the lease has a GPU context, and `Backdrop`, which it shall report as BRIDGE-BACKENDS-037 says.
  - Tests: `RenderBackendTests.AContextWithASkiaLeaseSelectsTheSkiaBackend`, `ShaderSupportTests.WithoutTheNativeLibraryAWindowProbesAsNone`
- **BRIDGE-BACKENDS-002** — When the drawing context offers no Skia API lease, or one that is not Avalonia.Skia's, or Avalonia.Skia does not draw with SkiaSharp, the neutral backend shall draw into it.
  - Tests: `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature`, `RenderBackendTests.AContextWithASkiaLeaseSelectsTheNeutralBackendWhereAvaloniaDrawsWithOtherBindings`, `RenderBackendTests.ASkiaLeaseThatIsNotAvaloniaSkiasSelectsTheNeutralBackend`
- **BRIDGE-BACKENDS-044** — Whether Avalonia.Skia draws with SkiaSharp shall be answered once per process, on any thread, before the platform is set up too, and without loading Skia's native library.
  - Tests: `RenderBackendTests.TheReferencedAvaloniaDrawsWithSkiaSharpAsAnyThreadCanTell`
- **BRIDGE-BACKENDS-003** — The neutral backend shall report every feature unsupported: filter layers, blending, outlines, shaders, the GPU and the backdrop.
  - Tests: `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature`
- **BRIDGE-BACKENDS-016** — When an outline is read, on the UI thread with no drawing context, the backend shall be the Skia one when Avalonia.Skia built the platform's geometries and draws with SkiaSharp, and otherwise the neutral one, which shall report outlines unsupported.
  - Tests: `RenderBackendTests.AGeometrySkiaDidNotBuildSelectsTheNeutralBackendWhichReadsNoOutline`, `RenderBackendTests.AGeometryBuiltWithOtherBindingsSelectsTheNeutralBackendWhichReadsNoOutline`, `RenderBackendTests.ARendererThatBorrowsSkiasGeometriesStillHasItsOutlinesRead`
- **BRIDGE-BACKENDS-035** — Asked with no drawing context whether the platform draws shader programs, the backends shall answer yes when the platform's renderer is Avalonia.Skia's, it draws with SkiaSharp and Skia's native library loads, and no before Avalonia's platform is set up.
  - Tests: `ShaderSupportTests.ShadersAreAvailableOnTheSkiaPlatformButNotWithoutTheNativeLibrary`, `ShaderSupportTests.WhereAvaloniaDrawsWithOtherBindingsNoProgramDrawsButABadOneStillThrows`, `ShaderSupportTests.ARendererThatOnlyBorrowsSkiasGeometriesDrawsNoProgram`
- **BRIDGE-BACKENDS-004** — When the backend reports a feature unsupported, the caller shall take that feature's own fallback; for a filter layer, the bitmap unfiltered.
  - Tests: `FilteredImageTests.WithoutASkiaLeaseAFilteredDrawDrawsTheBitmapUnfilteredAndDoesNotThrow`, `DistortTests.WithoutASkiaLeaseTheSnapshotDrawsUnfiltered`

### Filter layers

- **BRIDGE-BACKENDS-005** — A filter layer shall apply its chain's elements in order, each to the previous one's output.
  - Tests: `DistortTests.TheEffectsApplyAsTurbulenceThenGooThenGlitch`, `FilteredImageTests.ColorFiltersApplyToThePixelsADissolveKeeps`
- **BRIDGE-BACKENDS-006** — A filter layer shall compile its chain once, on its first draw, whatever the number of draws, and release the compiled chain when it is disposed.
  - Tests: `RenderBackendTests.AFilterLayerCompilesOnceAndReleasesItsFilterWhenDisposed`
- **BRIDGE-BACKENDS-007** — The matrix element shall map every pixel's color through its 5×4 matrix, with offsets in 0..1 units.
  - Tests: `RenderBackendTests.AMatrixMapsTheColors`, `FilteredImageTests.InvertTurnsRedCyan`
- **BRIDGE-BACKENDS-008** — The displacement element shall move pixels by up to its amount through seeded fractal noise, moved along x by its shift, with the edges extended and the result cropped to the layer.
  - Tests: `RenderBackendTests.ADisplacementFraysTheEdgesWithinTheAmount`, `FilteredImageTests.RippleKeepsTheEdgesOpaque`
- **BRIDGE-BACKENDS-009** — The pixelate element shall draw uniform blocks from the layer's top left, each one nearest-sampled pixel, with the edges extended.
  - Tests: `RenderBackendTests.APixelationSamplesOnePixelPerBlock`, `FilteredImageTests.PixelateDrawsPartialEdgeBlocksOpaque`
- **BRIDGE-BACKENDS-010** — The dissolve element shall hide pixels where seeded fractal noise is below the threshold its amount sets, and all of them at 1.
  - Tests: `RenderBackendTests.ADissolveHidesPixelsByItsAmount`
- **BRIDGE-BACKENDS-011** — The wipe element shall hide what is ahead of a feathered linear edge at its angle.
  - Tests: `RenderBackendTests.AWipeHidesWhatIsAheadOfItsEdge`
- **BRIDGE-BACKENDS-012** — The blur element shall blur by its radius, converted to a sigma as `BlurEffect` converts its own.
  - Tests: `RenderBackendTests.ABlurSpreadsTheEdges`
- **BRIDGE-BACKENDS-013** — The band shift element shall move each of its horizontal bands along x by that band's offset.
  - Tests: `RenderBackendTests.ABandShiftMovesEachBandByItsOwnOffset`
- **BRIDGE-BACKENDS-014** — The channel offset element shall move red left and blue right of green by its shift and add the three back together.
  - Tests: `RenderBackendTests.AChannelOffsetSplitsRedLeftAndBlueRight`

### Shaders

- **BRIDGE-BACKENDS-025** — Wherever it supports `FilterLayers`, the Skia backend shall build a `Program` element over the layer: a color filter program as a map of each pixel's color, a shader program as a mask whose alpha keeps the layer's pixels, its `p` in DIPs from the layer's top left, each with the uniform values the element carries except a declared `float2 size`, which shall be the layer bounds' size.
  - Tests: `RenderBackendTests.AColorFilterProgramThatInvertsDrawsAsTheInvertMatrixDoes`, `RenderBackendTests.AMaskProgramKeepsThePixelsWhereItsAlphaIsOneMeasuredFromTheLayersTopLeft`, `RenderBackendTests.AContextWithASkiaLeaseSelectsTheSkiaBackend`, `FilteredImageTests.AShaderMaskHidesTheLeftHalfOfTheDrawnImage`
- **BRIDGE-BACKENDS-026** — On the neutral backend, which supports no `FilterLayers`, a layer whose chain holds a `Program` shall draw unfiltered (BRIDGE-BACKENDS-004).
  - Tests: `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature`
- **BRIDGE-BACKENDS-027** — When a `Program` element's program is one that the backend did not compile, or a blender, the Skia backend shall leave that element out and draw the rest of the chain.
  - Tests: `RenderBackendTests.AChainDrawsItsOtherElementsWithoutAnUncompiledProgram`, `RenderBackendTests.AChainDrawsItsOtherElementsWithoutABlenderProgram`
- **BRIDGE-BACKENDS-029** — A program fill shall fill a rectangle, rounded or not, through a shader program with the uniform values it is given, its `p` in DIPs from the rectangle's top left, combined with what is under it by its blend as BRIDGE-BACKENDS-020 combines, and at the context's opacity. A declared `size` is not set for it: the caller supplies it.
  - Tests: `RenderBackendTests.AProgramFillDrawsWhereItsProgramSaysMeasuredFromTheRectsTopLeft`, `RenderBackendTests.AProgramFillCombinesWithTheBackdropByItsBlend`, `RenderBackendTests.AProgramFillTakesTheContextsOpacity`, `RenderBackendTests.AShapeFillPaintsOnlyInsideTheShapeMeasuredFromItsBoundsTopLeft`
- **BRIDGE-BACKENDS-030** — A program fill of a geometry shall paint only inside the geometry, its `p` measured from the top left of the geometry's bounds. It takes the platform's geometry, which the caller builds on the UI thread.
  - Tests: `RenderBackendTests.AShapeFillPaintsOnlyInsideTheShapeMeasuredFromItsBoundsTopLeft`
- **BRIDGE-BACKENDS-031** — A program fill of a program that the backend did not compile, or of one that declares a child shader, shall draw nothing; its callers take only `Shader` programs. The neutral backend shall not support program fills (BRIDGE-BACKENDS-003).
  - Tests: `RenderBackendTests.AnUncompiledProgramFillsNothing`, `RenderBackendTests.AProgramThatDeclaresAChildFillsNothing`, `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature`
- **BRIDGE-BACKENDS-033** — Wherever it supports `FilterLayers`, the Skia backend shall fill a source layer's bounds, at the context's opacity, through its `Program` element's shader program, its `p` in DIPs from the bounds' top left and a declared `float2 size` the bounds' size, with each image child bound under its name. Each child shall be built once per filter layer, on its first draw, from its source image's pixel copy: its source pixels drawn through its own chain at their own size, mapped onto its destination in DIPs and sampled past its edges by the element's tile mode. A child whose chain is empty and whose source is its whole bitmap shall be sampled from the copy itself, with no surface of its own. The built children shall be released with the layer.
  - Tests: `RenderBackendTests.ASourceProgramThatMirrorsContentDrawsAsTheFlippedBitmap`, `RenderBackendTests.SamplingPastTheLeftEdgeFollowsTheTileMode`, `RenderBackendTests.AMatrixBeforeASourceProgramReachesContent`, `RenderBackendTests.AContentOfTwiceTheDpiSamplesAtTheSameDips`, `RenderBackendTests.TwoLayersOverOneSourceImageMakeOneCopyReleasedWithItsLastHolder`, `RenderBackendTests.AWholeUnfilteredChildDrawsAsItDidThroughItsOwnSurface`
- **BRIDGE-BACKENDS-034** — Where the backend does not support `FilterLayers`, a source layer shall draw each child's bitmap unfiltered, in order, and copy no pixels (BRIDGE-BACKENDS-004).
  - Tests: `RenderBackendTests.WithoutFilterLayersASourceLayerDrawsEachChildsBitmapPlainly`
- **BRIDGE-BACKENDS-032** — The Skia backend shall reuse the shader it last built for a program, on that thread, while the uniform values it is given are the same snapshot instance, and dispose it when it builds the next one; once it holds shaders for 1 024 programs, the next new program shall dispose all of them first.
  - Tests: `RenderBackendTests.AnUnchangedSnapshotReusesTheBuiltShaderAndANewOneRebuildsIt`
- **BRIDGE-BACKENDS-043** — Asked whether it draws a program, the Skia backend shall answer yes when it draws into a context, supports `Shaders` and has compiled the program, and no otherwise. The neutral backend shall answer no. Neither looks at the program's children: a host draws only a program whose children it binds.
  - Tests: `RenderBackendTests.ABackendDrawsOnlyAProgramItCompiled`

### Backdrop

- **BRIDGE-BACKENDS-037** — The Skia backend shall report `Backdrop` only while the context draws straight onto a surface it can read: not while Avalonia has a layer open for an `Effect`, an `OpacityMask` or a layered opacity, on the control or an ancestor, and not in a context without a surface. Plain opacity opens no layer. The neutral backend shall not support backdrop fills (BRIDGE-BACKENDS-003).
  - Tests: `RenderBackendTests.ABackdropIsReadUnderOpacityButNotInsideALayer`, `RenderBackendTests.AContextWithASkiaLeaseSelectsTheSkiaBackend`, `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature`
- **BRIDGE-BACKENDS-038** — A backdrop fill shall fill a rectangle, rounded or not, through a shader program with the uniform values it is given and what is already drawn within the rectangle as its child `content`, at the context's opacity. The program's `p`, and the coordinates it samples `content` at, shall be DIPs from the rectangle's top left, at any render scaling and transform, and where the rectangle reaches off the surface. A declared `size` is not set for it: the caller supplies it.
  - Tests: `RenderBackendTests.AnIdentityProgramReproducesTheBackdrop`, `RenderBackendTests.ABackdropProgramSamplesInDipsFromTheShapesTopLeft`, `RenderBackendTests.ABackdropPartlyOffTheSurfaceKeepsItsPlace`, `RenderBackendTests.ABackdropFillTakesTheContextsOpacityAndStaysInsideItsShape`
- **BRIDGE-BACKENDS-039** — Sampling `content` past the pixels read shall give the nearest edge pixel with `Clamp` and transparency with `Decal`.
  - Tests: `RenderBackendTests.SamplingABackdropPastItsBoundsFollowsTheTileMode`
- **BRIDGE-BACKENDS-040** — With a blur above 0, the backdrop shall be blurred before the program samples it, by that radius in DIPs as `BlurEffect` blurs, mirrored at its edges.
  - Tests: `RenderBackendTests.ABackdropIsBlurredBeforeItsProgramByTheSameDipsAtAnyScaling`
- **BRIDGE-BACKENDS-041** — A backdrop fill of a program that the backend did not compile, or of one whose only child is not `content`, shall draw nothing.
  - Tests: `RenderBackendTests.ABackdropFillOfAProgramThatIsUncompiledOrLacksContentDrawsNothing`
- **BRIDGE-BACKENDS-042** — A backdrop fill shall read the backdrop anew on every draw and release every native object it made before it returns.
  - Tests: `RenderBackendTests.ABackdropFillReleasesItsNativeObjects`

### Warm-up

- **BRIDGE-BACKENDS-028** — The Skia backend's warm-up shall draw a 16-DIP layer through each chain it is given into a scratch surface made on the lease's GPU context (a raster surface without one), flush it without submitting and drop it, drawing nothing into the context. The neutral backend shall not support it.
  - Tests: `ShaderProgramTests.AWarmedProgramIsDrawnUnseenInTheFirstWindowsRenderPass`, `PrestoAvaloniaTests.TheWarmUpVisualDrawsInOneRenderedFrameAndIsGoneAfter`

### Blending

- **BRIDGE-BACKENDS-020** — Between the push and the pop of a blend, the Skia backend shall combine whatever is drawn with what is under it: over it for `Normal`, added and clamped at white for `Add`, brightened for `Screen` and darkened for `Multiply`. What is drawn after the pop shall not be blended.
  - Tests: `RenderBackendTests.ABlendCombinesAnyDrawingWithTheBackdropUntilItsPop`
- **BRIDGE-BACKENDS-021** — Between the push and the pop of a blend, the neutral backend shall combine each bitmap drawn with what is under it, to the same colors as BRIDGE-BACKENDS-020.
  - Tests: `RenderBackendTests.TheNeutralBackendsBlendCombinesABitmapWithTheBackdropUntilItsPop`
- **BRIDGE-BACKENDS-022** — A fill shall draw rounded rectangles in order, each through its own transform, in its color at its opacity times the context's, and each combined by the blend with what is under it, the ones before it included. The Skia backend shall do it in one lease; the neutral backend does not support it.
  - Tests: `ParticleSceneTests.EveryShapeAddsEachParticleToTheOnesUnderIt`, `ParticleSceneTests.OverlappingParticlesBlendWithEachOtherAndTheControlUnderTheCanvas`, `ParticleSceneTests.ABlendedShapeKeepsItsRotationFlutterAndSize`, `CompositorRenderTests.ALaterDotCoversTheOnesBeforeIt`, `CompositorRenderTests.ADotsOpacityMultipliesItsColorsAlpha`, `CompositorRenderTests.OverlappingDotsBlendWithEachOtherAndTheControlUnderTheCanvas`
- **BRIDGE-BACKENDS-023** — The backend asked for by a caller that draws only bitmaps shall be the neutral one on every context, a Skia one included, so each bitmap also blends with the ones before it.
  - Tests: `RenderBackendTests.TheNeutralBackendsBlendCombinesABitmapWithTheBackdropUntilItsPop`, `ParticleSceneTests.EveryShapeAddsEachParticleToTheOnesUnderIt`

- **BRIDGE-BACKENDS-024** — A fill with a falloff above 0 shall draw the circle in its box, its alpha falling linearly to 0 at the edge over that outer part of the radius. The Skia backend shall cache one shader per color and falloff, and dispose all of them when a new one would exceed 1 024.
  - Tests: `ParticleSceneTests.AGlowFallsFromItsOpacityInTheCenterToNothingAtItsEdge`, `ParticleSceneTests.AFullGlowCacheDisposesItsShaders`

### Strokes

- **BRIDGE-BACKENDS-036** — A stroke shall draw lines through their ranges of points in order, their width and opacity running evenly between neighboring points, antialiased at any width, in their color at its opacity times the context's, and each combined by the blend with what is under it, the ones before it included. The Skia backend shall do it in one lease; the neutral backend does not support it.
  - Tests: `RenderBackendTests.AStrokeTakesTheContextsOpacity`, `CompositorRenderTests.AThinSlantedLineCoversAsMuchAsItsWidth`, `CompositorRenderTests.ALineTapersFromItsWidthAtOneEndToNothingAtTheOther`, `CompositorRenderTests.ALineFadesFromOpaqueToNothing`, `CompositorRenderTests.LinesDrawInOrderAndBlendWithEachOtherAndTheControlUnderTheCanvas`, `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature`

### Outlines

- **BRIDGE-BACKENDS-017** — Reading a geometry shall return its figures' segments in path order (move, line, quadratic, conic with its weight, cubic, close), curves kept, each with its points from its start to its end.
  - Tests: `RenderBackendTests.AGeometrysFiguresComeBackAsTheSameSegments`, `RenderBackendTests.AGeometryBuiltFromAnOutlineIsTheOneItsPathDataParsesTo`
- **BRIDGE-BACKENDS-018** — Reading a range of a text layout shall return the segments of the glyphs shaped for it, in the layout's coordinates (BRIDGE-GLYPHS-004, -005, -018).
  - Tests: `GlyphOutlineTests.AGraphemesOutlineInContextIsTheGlyphTheBlockDraws`, `GlyphOutlineTests.EmojiHasAnEmptyOutline`
- **BRIDGE-BACKENDS-019** — When the backend cannot read outlines, a text outline shall be empty, so an outline split makes a text piece of the character; a morph shall run as one figure; and `GlyphShards.Of` and `GlyphPoints.Sample` shall throw `ArgumentException`.
  - Tests: `RenderBackendTests.WithoutOutlinesATextOutlineIsEmptyAndItsPieceIsText`, `RenderBackendTests.WithoutOutlinesAMorphOfSeveralFiguresRunsAsOne`, `RenderBackendTests.WithoutOutlinesShardsAndPointsThrow`

### Isolation

- **BRIDGE-BACKENDS-015** — The bridge and the controls package shall not reference SkiaSharp or Avalonia.Skia from their code: neither assembly shall name one among its references, and no source file of theirs shall name one of their types, comments included.
  - Tests: `RenderBackendTests.OnlyTheSkiaBackendReferencesSkia`

## Invariants

- No member of the seam has a Skia type in its signature.
- The Skia canvas is leased only to push a layer, to pop one, to fill (a source layer's and a backdrop's fill included) or to stroke, never while Avalonia draws into it (BRIDGE-IMAGE Decisions). A source layer's children are sampled from the pixel copy itself or built on raster surfaces of their own (BRIDGE-BACKENDS-033), never on the leased canvas.
- No code outside `MonacoLabs.Presto.Avalonia.Skia` holds a pixel copy as a Skia type: a source image keeps it as an `IDisposable`.
- Whether the backdrop can be read is asked of Avalonia's own context before the canvas is leased, never of the lease.
- A draw queries its context for a backend once, again only for the backend that blends bitmaps, once per `CompositorScene.PushBlend` of a blend other than `Normal`, once per `CompositorScene.FillDots` of at least one dot, once per `CompositorScene.StrokeLines` of at least one line, and once per `CompositorScene.FillShader` of a program that declares no child shader.

## Edge cases

- On an Avalonia that draws with NSkia an app may have SkiaSharp's native library, as one with Lottie does, or not. What draws is the same: the neutral backend, whose fallbacks never call SkiaSharp.
- On a renderer that draws by itself but keeps Avalonia.Skia's geometries, as Avalonia's Impeller draft does, outlines are read and everything else takes its fallback.
- An empty chain draws a plain layer; the features draw without one when every effect is at identity.
- A `Program` element of a plain chain, or of a warm-up chain, whose program declares a child shader is left out as an unbuildable one is (BRIDGE-BACKENDS-027): only a source layer binds children.
- `Backdrop` is an answer for the moment it is asked: a caller asks on every draw, in the draw. A layer the seam itself pushed (a filter layer or a blend) is not known to Avalonia, so a backdrop fill inside one reads what lies under the layer; no caller does that.
- A backdrop fill reads the axis-aligned box of whole device pixels around its rectangle, so under a rotation, or at a fraction of a pixel, `content` holds a little of what lies past the rectangle before the tile mode applies. The part of a rectangle off the surface is past its edge too.
- Under a transform that scales unevenly, a backdrop's blur takes the geometric mean of the two scales.
- In a `BitmapCache` or a `RenderTargetBitmap` the backdrop is what that surface holds, transparent where nothing was drawn.
- A backdrop fill under a transform that cannot be inverted, or wholly off the surface, draws nothing.
- Asking a backend for a feature it does not support throws `NotSupportedException`; callers ask `Supports` first. The exception is a blend on the neutral backend of a drawing context, which applies to bitmaps although `Blending` is unsupported; a caller that draws only bitmaps pushes it without asking. The Skia backend chosen for reading outlines has no canvas, so it does not support filter layers or blending; neither does the neutral one chosen for that.
- On the Skia backend, drawings that overlap between one push and pop cover each other as usual and blend with the backdrop as one layer; on the neutral backend each bitmap also blends with the ones before it.
- A blend combines with whatever has been drawn into the surface it draws on: the controls beneath the canvas too, unless an ancestor is drawn into a layer of its own, as one with an `Effect` or an `OpacityMask` is, which then holds all there is to blend with.
- With `SkiaOptions.UseOpacitySaveLayer` set, Avalonia draws a bitmap's opacity through a layer of its own, so a bitmap drawn at an opacity under a bitmap blend is drawn as `Normal`.
- When Avalonia no longer has `ImmediateDrawingContext.PlatformImpl`, or `PushRenderOptions` and `PopRenderOptions` on `IDrawingContextImpl`, the neutral backend's first blend throws `MissingMethodException`.

## Threading and lifetime

- The Skia provider is looked up once per process, on the thread that first asks a question or builds a program, and the answer, a missing assembly included, is kept.
- The providers are kept in an array that is replaced as a whole when one is registered or its registration disposed, since the render thread reads it, without a lock, and programs are built on any thread. A provider registered late compiles an earlier program on the thread that first asks about it, once, while other threads that ask about that program wait.
- A chain is immutable data built on the UI thread. A backend is selected, and compiles, pushes and pops, on the thread that renders the context: the render thread, or the UI thread for an offscreen draw.
- A backend holds its context, the Skia one also that context's lease feature, so it lives no longer than one render. Outlines are read on the UI thread, through a backend without a context that is shared by every read; the Skia one caches a typeface per Avalonia glyph typeface (BRIDGE-GLYPHS).
- The paint, the falloff shaders and the program shaders of the Skia backend's fills, and the lists its strokes are built in, outlive the render: they are held per thread, so without a lock, and the next fills and strokes reuse them. The arrays a stroke hands to Skia are rented from the shared pool while it draws. A program shader holds its program until it is replaced or the cache is cleared.
- A program's compiled effect, unlike the falloff shaders (BRIDGE-BACKENDS-024), is held once per process in a thread-safe weak table keyed by the program, built when the program is built on any thread and shared by the UI and render threads. A `Program` element carries an immutable snapshot of the uniform values, taken on the UI thread.
- The compiled chain belongs to the draw operation's filter layer, which disposes it; each native stage is released once the next one holds its own reference to it.
- A source layer's compiled shader, which holds its built children, belongs to the layer in the same way. The source image's pixel copy is shared by every layer over it: it is made on the thread that renders, by the first layer drawn, and released when the source image's last holder disposes it; a shader built from it, as a whole image without a chain is, holds its own native reference.

## Reduced motion

- Not affected: the seam draws what the features ask for, and they apply the reduced form.

## Allocation

- Not budgeted. Each draw operation allocates its chain, and its first draw the native filters; each render allocates one backend, plus one per pushed scene blend, and on Skia a lease per push, pop, fill or stroke and a paint per pushed blend. A fill allocates 120 bytes, backend included, whatever the number of rectangles (BRIDGE-PARTICLES-086, BRIDGE-SCENES-042). A stroke allocates 200, backend included, whatever the number of lines and points (BRIDGE-SCENES-050); the vertices are copied into native memory, up to twice as many as the lines need, since a pooled array is passed whole. A program fill allocates a lease, and a shader with its native copy of the uniforms only when the snapshot changed (BRIDGE-BACKENDS-032), written through a uniform buffer kept per program and thread; a rounded rectangle also allocates its Skia counterpart, and a geometry the shader placed at its bounds. A backdrop fill allocates 680 bytes in managed wrappers and the lease, and 3 480 with a blur, 1 744 of those SkiaSharp's wrapper of the scratch surface's canvas; natively it copies its region of the surface on every draw, and once more to blur it. A source image's first draw allocates its pixel copy, the size of its bitmap; each source layer's first draw allocates, per child, a raster surface of the child's source pixels, its image and its image shader, or only the image shader when the child is a whole bitmap without a chain, and then the program's shader; later draws allocate a lease. Reading an outline allocates its segments, and for text an empty geometry to select the backend by.

## Provenance

- No upstream counterpart.

## Decisions

- **The seam is internal for now.** Reason: its shape is only proven once a second real backend exists, and a public interface would freeze it early. It is written as if it were public (no Skia types in its signatures, documented members), so opening it for custom backends later is a visibility change. Rejected: a public `IPrestoRenderBackend` now.
- **Effects are described as data, compiled by the backend.** Reason: the filter chain is what differs between backends; the control logic (rasters, snapshots, transitions, progress) does not. Data also makes the chains testable without drawing. Rejected: backend-specific draw-operation subclasses per feature, which would duplicate the control logic per backend.
- **Glyph outlines cross the seam as Presto geometry.** An outline is an array of segments that keep their curves, in single precision as the renderer holds them. Reason: the contour classification, flattening and shard triangulation are pure geometry and already run on point arrays after flattening. Only reading the path needs Skia. Rejected: keeping `SKPath` in `GlyphContours`, which would tie the whole text pipeline to SkiaSharp; points flattened by the backend, since the public outline keeps its curves (BRIDGE-GLYPHS Decisions).
- **The Skia project references the bridge, as a later renderer package will.** The backend is a project of its own, `MonacoLabs.Presto.Avalonia.Skia`, which the bridge cannot reference back, so `RenderBackends` finds its provider by name, once, through a static method reached with `[UnsafeAccessor]` and `[UnsafeAccessorType]`; where the assembly is missing, the neutral backend draws. Reason: the Skia backend then uses exactly what another renderer's package can use, which tests the boundary now. The lookup needs no reflection, and it answers whenever it is first asked, so a program in a `static readonly` field still compiles as it is built. Rejected: a third project under both, with the seam in it, since `ShaderProgram`, `Blend` and the scene types would move to another assembly, and `ShaderProgram` would still have to call up into Skia; a module initializer in the Skia assembly, which would never run, since nothing loads an assembly that nothing references; a setup call, which an app can forget without seeing an error.
- **The Skia backend comes with the bridge's package.** It is a project of its own, not a package of its own. Reason: it is small and draws for every app on Avalonia's default renderer, so a package of its own would ask each app for a reference and a setup call, and one that forgot them would lose its effects without an error. Avalonia's move to NSkia changes the bindings inside Avalonia.Skia, so one backend serves whichever a version draws with. A renderer that Avalonia does not include by default (Impeller, WebGPU) gets a package of its own: its native libraries would reach every app, and a stable package should not depend on preview bindings. The cost is that an app on such a renderer still carries Avalonia.Skia, which Avalonia's Impeller draft needs for its geometries anyway. Rejected: a Skia package that apps add; every backend in the bridge; an effects package of its own (`MonacoLabs.Presto.Avalonia.Effects`), since the effects draw through the seam and hold nothing that a renderer changes.
- **One package holds both assemblies.** The bridge's project builds the Skia project while it packs and adds its assembly beside its own; the Skia project is not packable, and Lottie references it with `PrivateAssets="all"`, so Lottie's package depends only on the bridge's. `.github/workflows/check-packages.ps1` checks both packages in CI and before a release. The Skia assembly embeds its symbols, which grows it from 43 to 56 KB. Reason: apps install the same package as before and make no setup call, and the symbols of another project's assembly do not reach the symbol package by themselves. Rejected: a Skia package that apps add, for the reasons above.
- **Skia is hidden from the bridge's compiler, not from its package.** A target takes the compile assets of `Avalonia.Skia` and `SkiaSharp` out of the bridge's own build, so a Skia type in its code does not compile, while its package still depends on `Avalonia.Skia` as before. Reason: an app may name a Skia type through Presto, as Tempo does with `SkiaOptions`. Rejected: `ExcludeAssets="compile"` on the reference, which reaches the package's dependency as `exclude="Compile"`, so such an app would stop compiling. Accepted: the target removes items that the .NET SDK names (`ResolvedCompileFileDefinitions`). If an SDK renames them, the bridge builds as before without the guard, so `RenderBackendTests.OnlyTheSkiaBackendReferencesSkia` keeps checking the references of the built assemblies.
- **Selection is by drawing-context feature, not by platform.** Reason: the same app can draw through Skia on screen and through another implementation offscreen or in headless tests. The feature query is what Avalonia exposes per context. Rejected: one backend chosen for the platform at startup, which would be wrong for such a context.
- **Each question goes to the registered backends in turn.** A provider answers for its renderer: a backend for a drawing context or null, a backend that reads a geometry or null, whether the platform draws shaders with it, and whether it has compiled a program. Reason: Avalonia's Impeller draft draws by itself but builds its geometries with Avalonia.Skia, so there an Impeller provider draws and Skia's reads the outlines. Rejected: one active backend for the whole app, which cannot say that, and which "Selection is by drawing-context feature, not by platform" already rules out.
- **A program is compiled by the providers there are when it is built.** One registered later compiles a program when it is first asked about it, since the program keeps its text. Reason: Skia's errors still arrive where the program is built, and a renderer's package can register at startup, after static fields have run. The late question can come on the render thread, where nothing can catch, so an error there only reads as not compiled. A provider is given each program once, so Skia's does not compile late what was built while its library was missing. Rejected: compiling at the first question for every provider, which would move Skia's errors there too.
- **Registration is internal and can be undone.** `RenderBackends.Register` returns an `IDisposable`, which tests use. Reason: the seam's shape is only proven by a second real renderer ("The seam is internal for now"), whose package gets friend access when it is written. Rejected: a public registration now, which would freeze that shape.
- **On an Avalonia that draws with NSkia, the neutral backend takes over whole.** Reason: Presto's packages accept a later Avalonia, and there ([#23167](https://github.com/AvaloniaUI/Avalonia/pull/23167), run at 12.3.999-cibuild0101993-alpha) a SkiaSharp lease draws on a blank surface of its own that is then drawn into the window, and geometries hold NSkia paths. Layers, blends and backdrops were lost, and reading an outline threw, which ended the app. Only fills and strokes drawn as `Normal` within one lease would still work, and only where the native library is present, which Avalonia no longer brings. Rejected: keeping those, which would make what draws depend on whether the app references Lottie, and copies a surface per lease.
- **A lease counts only when Avalonia.Skia made it.** Reason: Avalonia's Impeller draft (branch `dev/timill/init-impeller`, read but not run) offers a SkiaSharp lease on OpenGL whose canvas is a blank texture drawn into the window when the lease ends, so layers, blends and backdrops would be lost as on NSkia. The lease is judged by its assembly rather than the context, which may be a proxy. Rejected: accepting it for fills drawn as `Normal`, for the reason given for NSkia above.
- **Whether the platform draws shaders is asked of Avalonia's registered renderer.** An `[UnsafeAccessor]` reads `IPlatformRenderInterface` from `AvaloniaLocator`. Reason: the Impeller draft builds its geometries with Avalonia.Skia, so a geometry no longer tells who draws. Avalonia marks the locator as private API, as it does the other internals the backends reach, and no public API names the renderer without a window. Rejected: keeping the geometry as the test, which would report shaders available where none draws; the type of a new `RenderTargetBitmap`, which allocates a surface to answer.
- **The bindings are recognized by the type of a private static field.** An `[UnsafeAccessor]` reads `DrawingContextImpl.s_acrylicNoiseShader` as an `SKShader`; a `MissingFieldException` means other bindings. Reason: it needs no instance, thread or platform, calls no native code and works under NativeAOT. If Avalonia renames the field while still on SkiaSharp, effects fall back, and a test on the referenced Avalonia fails. Rejected: reading `FillPath` from a new geometry, since a `Geometry` made on the render thread gives that thread a `Dispatcher`; comparing Avalonia's version, as the one that ships NSkia is not known; looking up a type by name, which is reflection.
- **An outline's backend is chosen by the assembly of a geometry's platform implementation.** A geometry is judged by its own, text by an empty geometry's. Reason: the read has no drawing context to query, and the implementation is what the Skia backend reads. Rejected: asking `AvaloniaLocator` for the renderer, as shader support does: one that is not Avalonia.Skia's may still use its geometries, which can then be read.
- **The Skia backend says whether its library loads.** `Supports` of `Shaders` is false while it does not. Reason: whoever asks a backend for shaders then gets the whole answer, so nothing outside the Skia project names the Skia compiler. Rejected: each caller checking the library beside `Supports`, as the probe of `ShaderSupport` did.
- **The bridge references `Avalonia.Skia`.** Only as a package its own package depends on: its code cannot use it. Reason: it provides the lease feature and SkiaSharp to the Skia backend in that package, Skia is the renderer on every head the repo ships, and every head already carries it.
- **Blending has a path on each backend.** Skia blends a layer of anything drawn, leased as filter layers are; the neutral backend sets `RenderOptions.BitmapBlendingMode`, which Avalonia applies to bitmaps only, so it reports `Blending` unsupported. Rejected: a feature of its own for bitmap blending, which no caller would ask for.
- **Blended particles are filled on the leased Skia canvas, not drawn as blended sprites.** Measured in a custom visual over a colored control, 1 000 overlapping 16 DIP discs added in 16 colors, median of 120 frames in Release, recording plus a synchronous GPU flush:

  | Path | Desktop (Windows, OpenGL) | Browser (WASM Release publish, headless Edge, WebGL) |
  |---|---|---|
  | `Normal` ellipses, for reference | 0.8 ms | 1.3 ms |
  | Tinted 64 px sprites under `BitmapBlendingMode` | 3.9 ms | 4.1 ms |
  | One Skia lease, a paint with the blend mode | 0.7 ms | 1.1 ms |
  | One Skia layer per particle | 18 to 25 ms | 12 ms |

  All three blended paths gave the same pixels on both heads, combined with the control under the visual and with each other. Reason: the lease costs what normal drawing does, and one rounded rectangle is exactly a rect, a rounded rect, a circle or a streak at any size, where a sprite would need a texture per color and would distort a corner radius or a streak's ends as it stretches. So where both paths are available the lease wins. Rejected: sprites, although they allocate nothing per frame; one layer around a system, inside which its particles cover each other instead of adding up.
- **Lines are stroked as one triangle strip with feathered edges.** Measured in a custom visual, 100 lines of 48 points tapering from 4 to 1 DIP and fading out, on Windows (OpenGL, Intel Arc B580) at scale 1, median of 120 frames in Release, recording plus a synchronous GPU flush; the error is the root mean square over the touched pixels, of 255, of one line at 7° against the same line drawn 16 times larger:

  | Path | Frame | Allocated | Error at 1 DIP, GPU | Error at 2 DIPs, GPU | Translucent line crossing itself |
  |---|---|---|---|---|---|
  | `DrawVertices`, hard edges | 0.9 ms | 80 B | 72 | 60 | darker |
  | `DrawVertices`, feathered edges, one call | 0.8 ms | 80 B | 5 | 4 | darker |
  | `DrawVertices`, feathered edges, a call per line | 1.1 ms | 8 000 B | as above | as above | darker |
  | Filled outline per line, one opacity | 22 ms | 8 000 B | 22 | 15 | even |
  | Filled outline per line, a gradient shader each | 19 ms | 21 600 B | not measured | not measured | even |
  | Filled outline per segment, each its own opacity | 14 ms | 376 000 B | not measured | not measured | not looked at |

  Skia does not antialias vertices, on the GPU or on a CPU raster, so the strip's outer vertices are transparent and its color falls off over one device pixel; a part thinner than a pixel stays a pixel wide and fades by its width. At 0°, 33° and 45° the feathered error was 3 to 17 at 1 DIP and 6 to 7 at 2 DIPs, on both. Reason: the strip is the fastest and the closest at 1 to 2 DIPs on a GPU, and only vertices take an opacity per point that follows a bend. A line that crosses itself gets darker there, which two lines do as well. Rejected: the filled outline, which is even at a crossing but costs over twenty times as much, needs a path per line, and has no opacity along a line that bends.
- **A scene's dots and lines stay one fill and one stroke at the size of a globe.** Measured through `CompositorScene.FillDots` and `StrokeLines` in a scene over a colored control, 6 000 dots 4 DIPs across in 16 colors and 100 lines of 48 points tapering from 4 to 1 DIP and fading out, all moved every frame (moving them is not in the numbers). Windows on a Ryzen 9 9950X and an Intel Arc B580 at scale 1, high performance power plan; medians of 120 frames in Release, recording plus a synchronous GPU flush, as the range over the repeated rounds of two runs, on Desktop without each run's first round, in which the `Normal` lines took 2.1 ms:

  | Drawn, `Normal` / `Add` | Desktop (OpenGL, 1200×900) | Browser (WASM AOT Release publish, headless Edge, WebGL on D3D11, 1176×808) |
  |---|---|---|
  | 6 000 dots | 3.4 to 4.3 / 4.0 to 4.6 ms | 3.8 to 3.9 / 4.3 to 4.4 ms |
  | 100 lines | 0.7 to 0.8 / 0.7 to 0.8 ms | 0.7 to 0.8 / 0.7 to 0.8 ms |
  | Both | 3.9 to 4.5 / 4.3 to 5.2 ms | 4.6 / 5.0 to 5.1 ms |

  A flush does not wait for the GPU in a browser (an empty one took 0.01 ms), so the same scenes were also timed up to the read of one pixel, which does: in the browser the dots took 5.2 to 5.4 / 5.6 to 5.8 ms, the lines 1.5 / 1.5 and both 5.8 to 5.9 / 6.2 to 6.4, 0.8 of it the read; on Desktop 3.6 to 3.7 / 4.1 to 4.3, 1.1 to 1.5 / 1.0 to 1.9 and 4.1 to 4.3 / 4.5 to 4.7, 0.4 to 0.5 of it the read. Reason: both together fit a 60 Hz frame on either head with more than half of it left, so the fill needs no faster path for small circles. Phones were not measured.
- **A stroke's turns share their inner vertices.** Up to 22.5° a turn is a miter; above, the outer side is an arc of steps of at most that, all joined to one inner vertex, which reaches back no further than the shorter of its two segments. Reason: a translucent line covers no pixel twice at a turn, and nothing sticks out. Rejected: overlapping segments with round joints, which show as darker spots.
- **A stroke pads pooled arrays.** Reason: SkiaSharp copies a whole array into its vertices and takes no count, and repeating the last vertex adds only triangles without an area. Rejected: arrays of the exact size, allocated whenever the number of vertices changes; one grow-only array, whose largest batch every smaller one would pay for.
- **Falloff shaders are cached per color, opaque, on a circle of radius 1.** Reason: the paint's alpha gives each particle its opacity and the canvas its size, so a system needs one shader per color. They are held by the backend's thread rather than by a scene. Reason: a shader depends on nothing of the scene's, and the seam needs no member to build and release one. Rejected: a white shader tinted by a color filter, which needs a filter per color instead.
- **Bitmaps blend through `BitmapBlendingMode` on Skia too.** Reason: Avalonia's `Bitmap` does not give out its Skia image, the mode applies to each bitmap on its own, and a layer per bitmap is the slow path above. Glyph runs do not give theirs out either and take no bitmap blend, so each blended glyph is a layer clipped to the glyph, which holds for the few dozen glyphs a scene can draw anyway (BRIDGE-PARTICLES).
- **A backend that blends only bitmaps draws every particle as `Normal`.** Reason: one answer for the app, `ParticleScene.SupportsBlending`, instead of one per shape. Rejected: blending `Bitmap` particles there alone.
- **The neutral blend reaches Avalonia's drawing context through `[UnsafeAccessor]`.** Reason: `ImmediateDrawingContext` has no `PushRenderOptions` in Avalonia 12.2; its `PlatformImpl` has one, but both are hidden from the reference assembly. The NativeAOT probe runs the accessors. Rejected: no blend on the neutral backend, since the accessors work.
- **A program fill reuses its shader while the snapshot is the same instance.** Building an `SKShader` copies the uniforms into new native data, and a `ShaderEffect` hands back the same snapshot until a value is set, so reference equality says "unchanged" for free. The shader is cached per program and thread, beside the falloff shaders, and bounded as they are. Reason: a shader canvas fills every frame, mostly with only `time` changed, and an idle one should allocate nothing. Rejected: comparing the values, which costs a pass over them per fill; a cache keyed by the effect, which the seam does not see.
- **A rectangle fill draws at the origin of a translated canvas; a geometry fill places the shader at its bounds.** Reason: the cached shader then needs no local-matrix copy per frame for the rectangle a canvas fills, while a geometry's path belongs to Avalonia and cannot be moved. One member takes a `RoundedRect`, so a plain rectangle and rounded bounds share it.
- **A program fill sets no `size` of its own.** Reason: unlike a filter layer, whose bounds the backend alone knows (BRIDGE-BACKENDS-025), the caller of a fill knows its size and supplies it with the other built-in uniforms. Rejected: overwriting a declared `size`, which would hide the caller's value.
- **A backdrop fill copies its own region of the surface, on every draw.** The region is `SKSurface.Snapshot` of the rectangle's device pixels, bound as an image child under the inverse of the canvas matrix. Reason: it gives a program an ordinary `content` in DIPs, and it was the cheapest of the paths measured (BRIDGE-GLASS Decisions). What is drawn beneath can change every frame, so nothing is kept. Rejected: copying the whole surface, which grows with the window; a layer whose backdrop goes through a displacement filter, which gives a program no `content`; a cached program shader as BRIDGE-BACKENDS-032 keeps, since the child it holds is new each time.
- **Whether the backdrop can be read is asked of Avalonia.** The Skia backend reads `IDrawingContextImplWithBackdropSupport.IsBackdropSamplingSafe` through `[UnsafeAccessor]`, on the draw that asks. Reason: inside a layer the surface lacks what the layer holds, and only Avalonia's context counts its layers; the canvas's save count includes plain clips and transforms. Rejected: drawing the wrong backdrop there.
- **A backdrop fill takes one `RoundedRect`, and its blur is an argument.** Reason: a panel fills its rounded shape and a group a plain rectangle its program masks, so both use one member. The blur runs once on the copied pixels, in a scratch surface, before the program samples them at several points. Rejected: a `FilterChain` before the program, of which only the blur has a user; a geometry, which nothing asks for; a blend, for the same reason.
- **A source image is copied whole, and each layer draws its child from the copy at the source's own pixel size.** The copy depends only on the bitmap, so a host's layers share it however their source rects, chains and sizes change, and a child drawn at the source rect's size samples 1:1, is clamped or cut at that rect rather than the bitmap's edge, and keeps its chain's lengths in DIPs under a matrix that maps the destination onto it. Reason: the chain applies once per layer and the program then only samples. A whole image without a chain has neither to apply nor to cut, so its child is the copy's own image shader. The source rect counts as whole within 1/1000 of a pixel, since a host computes it through its stretch, whose rounding moves an edge by about 1e-13; a real cut that small moves no color by a level. Drawing such an image on a surface cost 0.6 ms at 512 px square, 2.5 at 1 024 and 8.3 at 2 048 in a Debug build, on every frame of an animated uniform or a transition. In the Photo viewer's `Shader` transitions between its whole photos (1 920 by 1 024 to 1 293 px; Release, Windows, Ryzen 9 9950X), the median child took 4.4 ms before and 0.003 ms after, and each frame builds two. Rejected: the bitmap's own shader for a part too, which cannot clamp or cut at the part's edge; for now, a cache of the cut image per source rect, which would help a cropped photo but adds a lifetime to manage; copying only the drawn region, which a new crop would copy again; filtering in the program's own layer, which has no image filter to run a runtime shader (BRIDGE-SHADERS Decisions).
- **An unbuildable source program draws nothing.** The backend stands in an empty shader. Reason: unlike a chain, a source layer has no other element to draw, and its host already took the neutral fallback where the feature is missing (BRIDGE-BACKENDS-034).
- **An unbuildable `Program` element is left out, not thrown.** Reason: a shader is decoration (BRIDGE-SHADERS Decisions), and a chain compiles on the thread that renders, where no caller can catch. Rejected: failing the whole layer, which would hide the built-in elements too.
- **The warm-up is a seam member that draws off the context.** Reason: a program's pipeline is cached per GPU context, so the draw has to use the window's context during its render pass, but nothing it draws may reach the window (BRIDGE-INIT Decisions). The flush records the draws without submitting them, which the window's own end of frame does. Rejected: a warm-up through `PushFilterLayer` into the context, which shows.
- **The glitch's bands are computed before the seam.** `Distort` seeds the band heights and offsets, and the chain carries the results. Reason: every backend then draws the same bands without repeating the random sequence. Rejected: passing the seed and strength.

## Non-goals

- A second real backend, custom backends supplied by an app, and a separate Skia package.
- Lottie, which is a separate Skia-only package: it leases the canvas itself and calls the Skia backend's filter compiler directly.

## Open items

- That the Skia provider is found under NativeAOT (BRIDGE-BACKENDS-048) is pinned by the AOT probe's `skia-lookup` case (`tests/MonacoLabs.Presto.AotProbe`).
- manual — that it is found in a trimmed app: publish an app trimmed from the packages and check that a program Skia rejects throws. A console app published so for win-x64 threw, and with the Skia assembly deleted it did not.
- manual — the missing assembly of BRIDGE-BACKENDS-049 is only simulated in the suite. A console app without it fell back normally, trimmed and under NativeAOT, where the runtime throws `TypeLoadException` instead of `FileNotFoundException`.
