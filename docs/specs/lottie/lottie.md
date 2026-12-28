---
id: LOTTIE-PLAYBACK
title: Lottie playback
package: MonacoLabs.Presto.Avalonia.Lottie
namespaces:
  - MonacoLabs.Presto.Lottie
  - MonacoLabs.Presto.Lottie.Prebuilt
sources:
  - MonacoLabs.Presto.Avalonia.Lottie/LottieComposition.cs
  - MonacoLabs.Presto.Avalonia.Lottie/LottieCompositionConverter.cs
  - MonacoLabs.Presto.Avalonia.Lottie/LottieSegment.cs
  - MonacoLabs.Presto.Avalonia.Lottie/LottieView.cs
  - MonacoLabs.Presto.Avalonia.Lottie/LottieDrawOperation.cs
  - MonacoLabs.Presto.Avalonia.Lottie/LottiePlayerHandle.cs
  - MonacoLabs.Presto.Avalonia.Lottie/LottieVisualHandler.cs
  - MonacoLabs.Presto.Avalonia.Lottie/LottiePlayback.cs
  - MonacoLabs.Presto.Avalonia.Lottie/LottiePlaybackExtension.cs
  - MonacoLabs.Presto.Avalonia.Lottie/PlayLottieExtension.cs
  - MonacoLabs.Presto.Avalonia.Lottie/RecipesExtensions.cs
  - MonacoLabs.Presto.Avalonia.Lottie/Prebuilt/LottieRecipes.cs
  - MonacoLabs.Presto.Avalonia.Lottie/Properties/AssemblyInfo.cs
types:
  - LottieComposition
  - LottieCompositionConverter
  - LottieSegment
  - LottieView
  - LottiePlayback
  - LottiePlaybackExtension
  - PlayLottieExtension
  - LottieRecipes
  - RecipesExtensions
tests:
  - LottieCompositionTests
  - DotLottieTests
  - LottieSegmentTests
  - LottieViewTests
  - LottieRecipeTests
  - LottiePlaybackTests
  - LottieRenderThreadTests
  - LifetimeHiddenTests
  - ReferencePagesTests
upstream: []
depends:
  - BRIDGE-IMAGE
  - BRIDGE-RECIPES
  - BRIDGE-MARKUP
  - BRIDGE-TARGETS
  - BRIDGE-ATTACH
  - BRIDGE-REDUCED
  - BRIDGE-THREAD
  - BRIDGE-INIT
  - BRIDGE-SCENES
  - CORE-BUILDER
  - CORE-REDUCED
  - CORE-COMPOSITION
---

# Lottie playback

## Purpose

Plays Lottie animations through SkiaSharp.Skottie, in a separate package so the bridge takes no Skottie dependency. A `LottieComposition` is the parsed, immutable file. A `LottieView` (a `PrestoImageBase`, see BRIDGE-IMAGE) draws one fractional `Frame` of it, so anything that can tween, seek, scroll-sync or bind a `double` plays it. `Play`/`PlaySegment`, the `PlayLottie` recipe (BRIDGE-RECIPES) and `{presto:PlayLottie}` (BRIDGE-MARKUP) are linear `Frame` tweens on the main engine. `LottieView.Playback` takes a `LottiePlayback` that says what the view plays by itself while it is attached: on the render thread, so a spinner keeps moving while the UI thread is blocked, or as a tween of `Frame` when its `Thread` is `UIThread`. `Frame` and `Progress` stand still during render-thread playback.

## Requirements

### Composition: parsing

- **LOTTIE-PLAYBACK-001** (inherited) — The composition shall read `Width`, `Height`, `FrameRate`, `InPoint` and `OutPoint` from the top-level `w`, `h`, `fr`, `ip` and `op`, and report `Size` as `Width` by `Height` and `Duration` as `(OutPoint - InPoint) / FrameRate * 1000` milliseconds.
  - Tests: `LottieCompositionTests.MetadataComesFromTheTopLevelFields`
- **LOTTIE-PLAYBACK-002** — When the input is not JSON, Skottie cannot build an animation from it, any of `w`, `h`, `fr`, `ip`, `op` is missing, not a number or not finite, any of `w`, `h` or `fr` is not above 0, or `op` is below `ip`, the factory shall throw `FormatException`, so `Size` is positive and `Duration` is always finite and non-negative.
  - Tests: `LottieCompositionTests.InvalidInputThrowsFormatException`
- **LOTTIE-PLAYBACK-003** (inherited) — When `FromStream` reads JSON that starts with a UTF-8 byte order mark, the composition shall drop the mark before parsing.
  - Tests: `LottieCompositionTests.LoadsAFileUriOrPathWithAByteOrderMark`
- **LOTTIE-PLAYBACK-004** — When the stream passed to `FromStream` starts with the zip signature `PK\x03\x04`, it shall be read as `FromDotLottie` with the default animation.
  - Tests: `DotLottieTests.FromStreamDetectsTheZipSignature`
- **LOTTIE-PLAYBACK-005** (inherited) — `Load` shall open a relative URI as a file path, a `file://` URI by its local path, and any other absolute URI (`avares://`) through the asset loader, then read the stream as `FromStream` does.
  - Tests: `LottieCompositionTests.LoadsAnAvaloniaAsset`, `LottieCompositionTests.LoadsAFileUriOrPathWithAByteOrderMark`
- **LOTTIE-PLAYBACK-101** — `LoadAsync` shall load on a thread pool thread, where the platform has threads, and give the results and exceptions `Load` gives for the same URI.
  - Tests: `LottieCompositionTests.LoadAsyncGivesWhatLoadGives`, `LottieCompositionTests.LoadAsyncThrowsWhatLoadThrows`, `LottieCompositionTests.LoadAsyncOpensAnAvaloniaAssetOffTheCallingThread`
- **LOTTIE-PLAYBACK-102** — When its token is canceled before the call or while it loads, `LoadAsync` shall end with `OperationCanceledException`, whether the load itself succeeds or fails.
  - Tests: `LottieCompositionTests.ATokenCanceledBeforehandEndsLoadAsync`, `LottieCompositionTests.ATokenCanceledWhileLoadingEndsLoadAsyncWhateverTheLoadComesTo`
- **LOTTIE-PLAYBACK-006** — The type converter shall convert a URI string to a composition, so XAML can set `Composition` from one: an `avares://` URI to the shared instance (LOTTIE-PLAYBACK-103), and a file path or any other URI through `Load`, giving a new composition each time.
  - Tests: `LottieCompositionTests.TheTypeConverterLoadsAUriString`, `LottieCompositionTests.ConvertingAFileAgainLoadsItAgain`, `LottieRecipeTests.TheMarkupExtensionPlaysItsSegmentOnAttach`
- **LOTTIE-PLAYBACK-103** — While the composition the type converter gave for an `avares://` URI is alive, converting that URI again, on any thread, shall return the same instance; once it has been collected, the next conversion shall load the asset again. `Load` shall not return the shared instance.
  - Tests: `LottieCompositionTests.ConvertingAnAvaloniaAssetAgainSharesTheComposition`, `LottieCompositionTests.ConvertingAnAvaloniaAssetOnManyThreadsAtOnceLoadsItOnce`, `LottieCompositionTests.ACollectedCompositionIsLoadedAgain`
- **LOTTIE-PLAYBACK-104** — When a conversion fails, the next conversion of the same URI shall try to load it again.
  - Tests: `LottieCompositionTests.AFailedConversionIsRetriedByTheNext`
- **LOTTIE-PLAYBACK-007** (inherited) — As an `IImage`, the composition shall report `Size` for layout and draw nothing; only a `LottieView` draws it.
  - Tests: `LottieViewTests.AsAnImageTheCompositionReportsItsSizeAndDrawsNothing`
- **LOTTIE-PLAYBACK-073** — The factory shall build one Skottie animation to validate the input and hand it to the first player that draws the composition within 5 seconds of loading, so loading and showing one view builds once; every later player shall build its own, and an animation no player took in that time shall be disposed, so the first player then builds its own too.
  - Tests: `LottieCompositionTests.TheFirstPlayerTakesTheAnimationLoadingBuiltAndALaterOneBuildsItsOwn`, `LottieCompositionTests.AValidatingAnimationNoPlayerTookIsReleasedAndTheFirstPlayerBuildsItsOwn`, `LottieCompositionTests.AnUnclaimedValidatingAnimationIsReleasedOnItsOwn`
- **LOTTIE-PLAYBACK-008** (inherited) — A composition read from plain JSON shall have empty `AnimationIds`.
  - Tests: `DotLottieTests.TheFirstAnimationIsReadByDefaultAndTheManifestIdsAreListed`

### Composition: markers and segments

- **LOTTIE-PLAYBACK-009** — The composition shall expose the JSON `markers` as `Segments` in file order, named by `cm`, starting at `tm`; a marker with `dr > 0` shall end at `tm + dr`, and one without shall end at the smallest later marker start, or `OutPoint` when none is later.
  - Tests: `LottieSegmentTests.MarkersBecomeSegmentsAndZeroDurationMarkersRunToTheNextMarkerOrTheOutPoint`
- **LOTTIE-PLAYBACK-010** (inherited) — When a marker's `cm` is a JSON object string with a string `name`, the segment shall be named by that `name`; any other `cm` shall be used as written.
  - Tests: `LottieSegmentTests.MarkersBecomeSegmentsAndZeroDurationMarkersRunToTheNextMarkerOrTheOutPoint`
- **LOTTIE-PLAYBACK-011** (inherited) — When the JSON has no `markers` array, `Segments` shall be empty.
  - Tests: `LottieSegmentTests.MissingMarkersGiveNoSegments`
- **LOTTIE-PLAYBACK-012** (inherited) — `TryGetSegment` shall return the first segment whose name equals the given name ignoring case, and false when none does.
  - Tests: `LottieSegmentTests.TryGetSegmentIgnoresCase`

### Composition: dotLottie

- **LOTTIE-PLAYBACK-013** (inherited) — `FromDotLottie` shall list the manifest's `animations[].id` in manifest order as `AnimationIds`.
  - Tests: `DotLottieTests.TheFirstAnimationIsReadByDefaultAndTheManifestIdsAreListed`
- **LOTTIE-PLAYBACK-014** — When no `animationId` is given, `FromDotLottie` shall read the manifest's `initial.animation`, else its `activeAnimationId`, else its first animation.
  - Tests: `DotLottieTests.TheManifestsInitialAnimationIsReadByDefault`, `DotLottieTests.TheFirstAnimationIsReadByDefaultAndTheManifestIdsAreListed`
- **LOTTIE-PLAYBACK-015** — When an `animationId` is given, `FromDotLottie` shall read `animations/<id>.json`, or `a/<id>.json` when that is missing.
  - Tests: `DotLottieTests.AnAnimationIsReadById`
- **LOTTIE-PLAYBACK-016** (inherited) — When the manifest lists no animation with the given `animationId`, `FromDotLottie` shall throw `ArgumentException` naming the id and listing the available ids.
  - Tests: `DotLottieTests.AnUnknownAnimationIdThrowsListingTheAvailableIds`
- **LOTTIE-PLAYBACK-017** — When the archive has no `manifest.json`, lists no animations, has a `null` in its list of animations, names an initial or active animation it does not list, has no JSON for the chosen animation, repeats a key in an object it reads, or is not a valid zip or JSON, `FromDotLottie` shall throw `FormatException`.
  - Tests: `DotLottieTests.AMissingManifestThrowsFormatException`, `DotLottieTests.ADefaultAnimationTheManifestDoesNotListThrowsFormatException`, `DotLottieTests.AMalformedManifestOrAssetListThrowsFormatException`
- **LOTTIE-PLAYBACK-099** — When the entries `FromDotLottie` reads from an archive unpack to more than 64 MB together, an image counting once per asset that uses it, it shall stop reading and throw `FormatException`.
  - Tests: `DotLottieTests.AnArchiveThatUnpacksPastTheLimitThrowsFormatException`
- **LOTTIE-PLAYBACK-018** — `FromDotLottie` shall inline each image asset the archive holds (looked up under the asset's `u` folder, then `images/`, then `i/`) into the JSON as a base64 `data:` URI, leaving assets already given as `data:` URIs or not found in the archive unchanged and skipping an asset that is `null`.
  - Tests: `DotLottieTests.AnArchiveImageIsDrawnWhereItsLayerSits`, `DotLottieTests.ANullAssetIsSkipped`
- **LOTTIE-PLAYBACK-019** — An image asset given as a `data:` URI in plain JSON shall be drawn.
  - Tests: `DotLottieTests.ADataUriImageInPlainJsonIsDrawn`
- **LOTTIE-PLAYBACK-020** — `FromDotLottie` shall ignore the archive's themes and state machines.
  - Tests: `DotLottieTests.ThemesAndStateMachinesAreIgnored`
- **LOTTIE-PLAYBACK-071** — `FromDotLottie` shall read an archive with reflection-based JSON serialization disabled.
  - Tests: untested

### View: Frame and Progress

- **LOTTIE-PLAYBACK-021** — The view shall draw `Frame` as given, fractional frames included, without flooring.
  - Tests: `LottieViewTests.FractionalFramesAreDrawnAsGivenNotFloored`
- **LOTTIE-PLAYBACK-022** — While `Composition` is set, the view shall coerce `Frame` to `InPoint`..`OutPoint`, and `NaN` to `InPoint`; it shall always coerce `Progress` to 0..1, and `NaN` to 0.
  - Tests: `LottieViewTests.FrameAndProgressClampToTheComposition`
- **LOTTIE-PLAYBACK-023** — When `Frame` changes and the composition has frames, the view shall set `Progress` to `(Frame - InPoint) / (OutPoint - InPoint)`; when `Progress` changes, it shall set `Frame` to `InPoint + Progress * (OutPoint - InPoint)`. Both sync through `SetCurrentValue`.
  - Tests: `LottieViewTests.FrameAndProgressFollowEachOther`
- **LOTTIE-PLAYBACK-024** — When `Composition` changes, the view shall reset `Frame` to the new `InPoint` and `Progress` to 0, and draw by seeking relative to the new in point.
  - Tests: `LottieViewTests.ChangingTheCompositionResetsFrameToItsInPointAndSeeksFromIt`
- **LOTTIE-PLAYBACK-025** — A tween, a seek, a reverse, a timeline child, a scroll-synced animation or a motion value driving `Frame` shall redraw the frame it sets.
  - Tests: `LottieViewTests.AnAnimationSeeksPlaysAndReversesTheFrame`, `LottieViewTests.ATimelineChildDrivesTheFrame`, `LottieViewTests.AScrollSyncedAnimationDrivesTheFrame`, `LottieViewTests.AMotionValueDrivesTheFrame`

### View: drawing

- **LOTTIE-PLAYBACK-026** — The view shall measure by the composition's `Size` and place it by `Stretch` and `StretchDirection` as an image, clipped to its bounds; the inherited `Source` is not used.
  - Tests: `LottieViewTests.StretchScalesTheComposition`
- **LOTTIE-PLAYBACK-027** — The view shall draw through the base's color filters (`Grayscale`, `Tint` and the rest; see BRIDGE-IMAGE) when they are not identity.
  - Tests: `LottieViewTests.GrayscaleAppliesToTheLottieOutput`, `LottieViewTests.TintAppliesToTheLottieOutput`
- **LOTTIE-PLAYBACK-028** (inherited) — When `Composition` is null or the placed rect does not intersect the view's bounds, the view shall draw nothing.
  - Tests: `LottieViewTests.NothingIsDrawnWithoutACompositionOrWhenThePlacedRectMissesTheBounds`
- **LOTTIE-PLAYBACK-029** — The view shall hold at most one Skottie player at a time, built on first draw and shared with the composition visual of a render-thread `Playback`, and release it on detach and on a `Composition` change once neither the visual nor a pending draw holds it.
  - Tests: `LottieViewTests.DetachingReleasesTheOnlyPlayerTheViewEverHeld`, `LottieRenderThreadTests.TheViewAndItsVisualsShareOnePlayerReleasedOnDetach`
- **LOTTIE-PLAYBACK-030** — When an immediate context (a snapshot or a Presence exit ghost) renders the view, it shall draw the current frame and release its hold on the player at once, a view rendered after its detach included.
  - Tests: `LottieViewTests.AnExitGhostSnapshotsTheFrameWithoutKeepingAPlayer`, `LottieRenderThreadTests.AnExitGhostTakenAfterTheDetachShowsTheFrameReached`

### View: playback verbs

- **LOTTIE-PLAYBACK-031** — `Play()` shall return an animation on the current engine that tweens `Frame` linearly (`Eases.None`) from `InPoint` to `OutPoint` over `(OutPoint - InPoint) / FrameRate * 1000 / speed` ms, and completes at `OutPoint`.
  - Tests: `LottieSegmentTests.PlayRunsTheWholeCompositionAtItsFrameRate`
- **LOTTIE-PLAYBACK-032** — `Play(segment)` shall play the segment `TryGetSegment` finds, ignoring case, timed by its frame span at the frame rate divided by `speed`.
  - Tests: `LottieSegmentTests.PlayAMarkerRunsItsSegmentAndSpeedScalesTheDuration`, `ReferencePagesTests.LottieRunsAndReverts`
- **LOTTIE-PLAYBACK-033** — When `reverse` is true, `Play` shall tween from the segment's end to its start.
  - Tests: `LottieSegmentTests.ReversePlaysTheSegmentFromItsEnd`
- **LOTTIE-PLAYBACK-034** — When `loop` is true, the animation shall repeat the segment forever.
  - Tests: `LottieSegmentTests.LoopRestartsTheSegment`
- **LOTTIE-PLAYBACK-035** — `PlaySegment(from, to)` shall tween `Frame` from `from` to `to`, backwards when `to` is the lower, over `|to - from| / FrameRate * 1000 / speed` ms.
  - Tests: `LottieSegmentTests.PlaySegmentWithToBelowFromPlaysBackwards`
- **LOTTIE-PLAYBACK-036** — When a play starts while another is tweening the view's `Frame`, the new one shall replace it and the first shall be canceled (default replace composition, CORE-COMPOSITION).
  - Tests: `LottieSegmentTests.StartingAnotherPlayReplacesTheFirst`
- **LOTTIE-PLAYBACK-037** (inherited) — When the composition has no marker of the given name (or there is no composition), `Play(segment)` shall throw `ArgumentException` listing the composition's marker names.
  - Tests: `LottieSegmentTests.AnUnknownMarkerThrowsNamingTheMarkers`
- **LOTTIE-PLAYBACK-038** (inherited) — When `Composition` is null, a play's duration shall be 0.
  - Tests: `LottieSegmentTests.WithoutACompositionAPlayLastsZero`
- **LOTTIE-PLAYBACK-070** — When `speed` is not above 0 (NaN included), `Play`, `Play(segment)`, `PlaySegment` and both `PlayLottie` recipes shall throw `ArgumentOutOfRangeException` before looking up a segment; the recipes throw when built, not per target.
  - Tests: `LottieSegmentTests.ANonPositiveSpeedThrowsFromEveryPlayMethod`, `LottieRecipeTests.ANonPositiveSpeedThrowsWhenTheRecipeIsBuilt`

### View: declared playback

- **LOTTIE-PLAYBACK-077** — While the view is attached with `Playback` and `Composition` set, it shall play the `Playback`'s segment with its loop, direction and speed, timed and reduced as `Play` is: on an engine of a composition visual's own, or as a tween of `Frame` on the current engine when `Thread` is `UIThread`.
  - Tests: `LottiePlaybackTests.ItPlaysItsSegmentInItsDirectionAtItsSpeed`, `LottiePlaybackTests.ItLoopsTheWholeCompositionForwardsByDefault`, `LottieRenderThreadTests.ItAdvancesWithoutTheUIThreadEngineWhileFrameStandsStill`
- **LOTTIE-PLAYBACK-078** — When the view attaches, when `Playback` or `Composition` changes while it is attached, and when `RestartPlayback` is called, the view shall start `Playback` from its start, whatever order the two were set in.
  - Tests: `LottiePlaybackTests.EveryOrderOfPlaybackCompositionAndAttachEndsPlaying`, `LottiePlaybackTests.AChangedCompositionPlaysItsOwnRangeFromItsStart`, `LottiePlaybackTests.AChangedPlaybackOrARestartStartsOverButAnEqualRecordDoesNot`, `LottiePlaybackTests.ReattachingStartsOver`
- **LOTTIE-PLAYBACK-079** — When the view detaches or `Playback` becomes null, the view shall stop that playback at the frame reached. Once a playback has stopped or ended, `Frame` shall hold that frame and take a later write.
  - Tests: `LottiePlaybackTests.AClearedPlaybackOrADetachHoldsTheFrameReached`, `LottiePlaybackTests.PlaybackCompletedIsRaisedOnceAtTheEndWhichIsHeld`
- **LOTTIE-PLAYBACK-080** — When the composition has no marker of the name `Playback` gives, the view shall log a warning naming the marker and those there are, play nothing and hold the in point.
  - Tests: `LottiePlaybackTests.AMissingMarkerIsLoggedAndHoldsTheInPoint`
- **LOTTIE-PLAYBACK-081** — When a `LottiePlayback` is given a `Speed` not above 0 (NaN included), it shall throw `ArgumentOutOfRangeException`.
  - Tests: `LottiePlaybackTests.ANonPositiveSpeedThrows`
- **LOTTIE-PLAYBACK-082** — When a non-looping `Playback` ends, the view shall raise `PlaybackCompleted` once on the UI thread; one that was stopped, replaced or detached shall not raise it.
  - Tests: `LottiePlaybackTests.PlaybackCompletedIsRaisedOnceAtTheEndWhichIsHeld`, `LottiePlaybackTests.PlaybackCompletedIsNotRaisedForOneThatWasCutShort`, `LottiePlaybackTests.APlaybackCompletedHandlerCanStartTheNextPlayback`, `LottieRenderThreadTests.ACompletionStillOnItsWayIsDroppedOnceThePlaybackIsCutShort`
- **LOTTIE-PLAYBACK-083** — When a caller's `Play` or other tween of `Frame` runs while `Playback` plays, it shall replace the `Playback` without `PlaybackCompleted` (one on the render thread at the tween's first change of `Frame`), and stopping, showing or a reduced-motion change shall then leave the caller's animation alone.
  - Tests: `LottiePlaybackTests.ACallersPlayReplacesPlaybackAndKeepsRunning`
- **LOTTIE-PLAYBACK-091** — When `Playback` starts while a caller's animation tweens the view's `Frame`, it shall replace that animation. A start on the render thread shall leave one that is paused or was never played as it is.
  - Tests: `LottiePlaybackTests.StartingReplacesACallersPlay`, `LottieRenderThreadTests.AnUnplayedTweenOfTheFrameSurvivesItsStart`
- **LOTTIE-PLAYBACK-084** — While the view is not effectively visible or the app is hidden, `Playback` shall be paused and request no animation frames, and shall then resume where it was; one that starts while hidden shall wait at its start. Showing the view shall not resume a pause the view did not make.
  - Tests: `LottiePlaybackTests.HidingPausesAndShowingResumesWhereItWas`, `LottiePlaybackTests.StartingWhileHiddenWaitsAtTheStart`, `LottiePlaybackTests.UnderReducedMotionOneStartedWhileHiddenCompletesOnceShown`, `LottiePlaybackTests.ShowingDoesNotResumeAPauseTheViewDidNotMake`, `LifetimeHiddenTests.RenderThreadLottiePlaybackPausesWhileHiddenAndResumesWhereItWas`, `LifetimeHiddenTests.ALottieViewDetachedWhileHiddenIsCollectable`
- **LOTTIE-PLAYBACK-085** — While `Design.IsDesignMode` is true, `Playback` shall play nothing.
  - Tests: `LottiePlaybackTests.ItPlaysNothingInDesignMode`

### Recipe and markup

- **LOTTIE-PLAYBACK-039** — `Recipes.PlayLottie` (the `extension(Recipes)` member) shall return the same builder as `LottieRecipes.PlayLottie` with the same arguments.
  - Tests: `LottieRecipeTests.TheRecipeReadsEachViewsComposition`
- **LOTTIE-PLAYBACK-040** — The recipe shall resolve the segment, its direction and its duration per target from that target's own composition, as `LottieView.Play` would; its default `loop` is true.
  - Tests: `LottieRecipeTests.TheRecipeReadsEachViewsComposition`, `LottieRecipeTests.TheRecipePlaysANamedSegmentInReverseAfterItsDelay`
- **LOTTIE-PLAYBACK-041** — When `delay` is given, the recipe shall set it as the builder's `Delay`.
  - Tests: `LottieRecipeTests.TheRecipePlaysANamedSegmentInReverseAfterItsDelay`
- **LOTTIE-PLAYBACK-042** (inherited) — For a target that is not a `LottieView`, or is one with no composition, the recipe shall resolve a zero-length segment at frame 0 with duration 0.
  - Tests: `LottieRecipeTests.AnyOtherTargetIsAZeroLengthSegment`, `LottieRecipeTests.ACompositionSetAfterTheAttachPlays`
- **LOTTIE-PLAYBACK-043** (inherited) — When a target has a composition without the named segment, the recipe shall throw `ArgumentException` when it is animated on that target, not when it is built.
  - Tests: `LottieRecipeTests.AMissingSegmentThrowsWhenAnimatedNotWhenBuilt`
- **LOTTIE-PLAYBACK-076** — When `Composition` changes on an attached view, an `OnAttached` animation of the `PlayLottie` recipe shall replay against the new composition (BRIDGE-ATTACH-046).
  - Tests: `LottieRecipeTests.ACompositionSetAfterTheAttachPlays`, `LottieRecipeTests.AChangedCompositionPlaysItsOwnRangeAndDuration`
- **LOTTIE-PLAYBACK-044** — `{presto:PlayLottie}` shall build `LottieRecipes.PlayLottie(Segment, Loop, Reverse, Speed, Delay)`, with `Loop` defaulting to true, and play it where it is set (for example `Animate.OnAttached`).
  - Tests: `LottieRecipeTests.TheMarkupExtensionPlaysItsSegmentOnAttach`
- **LOTTIE-PLAYBACK-045** — When the extension's `Duration` or `Ease` is set, it shall override the recipe's frame-rate duration or linear ease.
  - Tests: `LottieRecipeTests.TheMarkupExtensionTakesAnExplicitDurationAndEase`
- **LOTTIE-PLAYBACK-046** (inherited) — The extension shall have no exit form: on `Presence.Exit` or with `Out` set it shall build the same forward recipe.
  - Tests: `LottieRecipeTests.TheMarkupExtensionHasNoExitFormSoOutPlaysForward`
- **LOTTIE-PLAYBACK-086** — `{presto:LottiePlayback}` shall give a `LottiePlayback` with the settings written in it.
  - Tests: `LottiePlaybackTests.TheMarkupExtensionSetsPlaybackFromXaml`

### Reduced motion

- **LOTTIE-PLAYBACK-047** — While reduced motion is on, `PlayLottie`, `Play` and `PlaySegment` shall jump to the segment's end frame (its start when reversed) in a zero-duration animation and not loop.
  - Tests: `LottieRecipeTests.ReducedMotionLandsOnTheSegmentsEndWithoutLooping`
- **LOTTIE-PLAYBACK-087** — While reduced motion is on, a looping `Playback` shall land on the segment's end and raise `PlaybackCompleted`.
  - Tests: `LottiePlaybackTests.UnderReducedMotionALoopLandsOnTheSegmentsEndAndCompletes`
- **LOTTIE-PLAYBACK-088** — When the reduced-motion flags change, `Playback` shall start over when Following a change (BRIDGE-REDUCED) asks for a replay.
  - Tests: `LottiePlaybackTests.AReducedMotionChangeReplaysALoop`, `LottiePlaybackTests.AReducedMotionChangeLeavesAFinitePlaybackAlone`

### Render-thread playback

- ~~**LOTTIE-PLAYBACK-048**~~ — Removed with `RenderThread`: the composition visual exists only while a render-thread `Playback` runs (LOTTIE-PLAYBACK-077) and shares the view's player (LOTTIE-PLAYBACK-029).
- ~~**LOTTIE-PLAYBACK-049**~~ — Removed with `PlayOnRenderThread`: `Playback` plays on the render thread (LOTTIE-PLAYBACK-077).
- ~~**LOTTIE-PLAYBACK-050**~~ — Removed: `Frame` stands still during render-thread playback and takes the frame reached when it stops (LOTTIE-PLAYBACK-092).
- **LOTTIE-PLAYBACK-092** — While render-thread playback runs, `Frame` and `Progress` shall not change; when it ends they shall be set to its end frame, and when it is stopped or replaced or the view detaches, to the last frame the render thread drew.
  - Tests: `LottieRenderThreadTests.ItAdvancesWithoutTheUIThreadEngineWhileFrameStandsStill`, `LottiePlaybackTests.AClearedPlaybackOrADetachHoldsTheFrameReached`, `LottieRenderThreadTests.ItDrawsItsFinalFrameAndIdlesWhileTheUIThreadIsBlocked`
- **LOTTIE-PLAYBACK-093** — When render-thread playback starts or ends, the view shall show a frame of the composition in every compositor frame, with no blank one between its own drawing and the visual's.
  - Tests: `LottieRenderThreadTests.NoFrameIsBlankOrOutOfOrderAsItStartsAndEnds`
- **LOTTIE-PLAYBACK-094** — When layout resizes the view during render-thread playback, the visual shall draw into the new bounds in the frame that shows them.
  - Tests: `LottieRenderThreadTests.AResizeReachesTheVisualInTheFrameThatShowsIt`
- **LOTTIE-PLAYBACK-096** — When an immediate context renders the view during render-thread playback, the view shall draw the last frame the render thread drew, or `Frame` when it has drawn none.
  - Tests: `LottieRenderThreadTests.ASnapshotShowsTheFrameReachedThroughTheSharedPlayer`, `LottieRenderThreadTests.ASnapshotShowsFrameBeforeTheRenderThreadHasDrawn`
- **LOTTIE-PLAYBACK-097** — While render-thread playback runs, the view shall be hit-tested over the same area as when it does not.
  - Tests: `LottieRenderThreadTests.ThePointerHitsThePlacedCompositionWhetherOrNotItPlays`
- **LOTTIE-PLAYBACK-098** — While render-thread playback runs, only the visual shall draw the composition on screen, not the view as well.
  - Tests: `LottieRenderThreadTests.TheViewIsNotDrawnTwiceOnScreen`
- ~~**LOTTIE-PLAYBACK-051**~~ — Removed with `PlayOnRenderThread`: there is no kept request; `Playback` starts over on attach (LOTTIE-PLAYBACK-078).
- ~~**LOTTIE-PLAYBACK-052**~~ — Removed with `StopRenderThread`: setting `Playback` to null stops it at the frame reached (LOTTIE-PLAYBACK-079).
- **LOTTIE-PLAYBACK-053** — When `Frame` or `Progress` changes during render-thread playback other than by the view's own writes, the view shall stop the playback and draw the frame written; `Playback` then starts again only at the next attach, change or `RestartPlayback`.
  - Tests: `LottieRenderThreadTests.WritingFrameOrProgressStopsItAtTheFrameWritten`
- ~~**LOTTIE-PLAYBACK-054**~~ — Removed with `RenderThread`: the view draws its own `Frame` again whenever render-thread playback ends or stops (LOTTIE-PLAYBACK-092, -093).
- **LOTTIE-PLAYBACK-055** (inherited) — When render-thread playback ends or is stopped, or the view detaches, the visual shall pause its engine, let go of the shared player and its layer paint, and clear its cached scene, so subsequent renders or scenes cannot touch disposed state.
  - Tests: `LottieRenderThreadTests.TheViewAndItsVisualsShareOnePlayerReleasedOnDetach`
- **LOTTIE-PLAYBACK-056** (inherited) — When the visual's engine runs out of children or is paused, it shall stop requesting render-thread animation frames.
  - Tests: `LottieRenderThreadTests.ItDrawsItsFinalFrameAndIdlesWhileTheUIThreadIsBlocked`, `LottiePlaybackTests.HidingPausesAndShowingResumesWhereItWas`
- **LOTTIE-PLAYBACK-100** — When the view is hidden and shown after its render-thread playback has ended, the visual's engine shall not run again.
  - Tests: `LottieRenderThreadTests.ShowingAfterTheEndDoesNotRunTheEngineAgain`
- **LOTTIE-PLAYBACK-072** — When non-looping render-thread playback completes on its final tick, the visual shall invalidate and draw the final frame before stopping animation frame requests.
  - Tests: `LottieRenderThreadTests.ItDrawsItsFinalFrameAndIdlesWhileTheUIThreadIsBlocked`
- **LOTTIE-PLAYBACK-074** — The render-thread visual shall keep its layer paint across scenes whose effect and bounds are unchanged, such as a redraw, and replace it when either changes.
  - Tests: `LottieRenderThreadTests.ARedrawReusesTheLayerPaintUntilAFilterOrTheBoundsChange`
- **LOTTIE-PLAYBACK-075** — The render-thread visual shall start its engine from a copy of the main engine's own defaults that the view takes on the UI thread when it creates the visual, and shall not read `Presto.Defaults` on the render thread.
  - Tests: `LottieRenderThreadTests.ItUsesDefaultsSnapshottedOnTheUIThread`
- **LOTTIE-PLAYBACK-105** — While render-thread playback runs, and only then, the bridge's internal list of render-thread work (BRIDGE-SCENES, Listing render-thread work) shall hold one entry for the view, a view hidden meanwhile included.
  - Tests: `LottieRenderThreadTests.TheViewIsListedAsRenderThreadWorkUntilItsPlaybackCompletes`, `LottieRenderThreadTests.TheViewIsNoLongerListedOnceItsRenderThreadPlaybackIsCutShort`
- ~~**LOTTIE-PLAYBACK-068**~~ — Removed with `PlayOnRenderThread`: no request is kept, so a `Frame` or `Progress` written before `Playback` starts has nothing to drop, and a changed `Composition` starts it over (LOTTIE-PLAYBACK-078).

### Platforms

- **LOTTIE-PLAYBACK-057** — The package shall load, parse and draw compositions in the Browser head with no extra build flags, trimmed or not.
  - Tests: manual — a startup probe, untrimmed and trimmed; the gallery's Lottie page (`samples/PrestoGallery/PrestoGallery/Pages/LottiePage.axaml`), before its `Playback` lanes, driven in Chrome on `net11.0-browser` (Avalonia 12.2, SkiaSharp 4, Skottie 4.151.2) under `dotnet run`, untrimmed.
- **LOTTIE-PLAYBACK-058** — In the Browser head, render-thread playback shall run on the UI thread and therefore stall with it (see Browser's blocked-UI-thread limitation is documented, not worked around).
  - Tests: manual — block the UI thread with a `Playback` spinner showing in the Browser head.

### Accessibility

- **LOTTIE-PLAYBACK-106** — To automation, the view shall be an image only while named, as BRIDGE-IMAGE-087 says, and playing shall raise no event.
  - Tests: `FilteredImageTests.OnlyANamedOneIsAnImageToAutomation`, `LottieViewTests.PlayingRaisesNoAutomationEvent`

### Defaults

- **LOTTIE-PLAYBACK-059** (inherited) — When `Frame` is not set and no composition is set, the view shall hold frame 0.
  - Tests: `LottieViewTests.WithoutACompositionFrameAndProgressHoldZero`
- **LOTTIE-PLAYBACK-060** (inherited) — When `Progress` is not set and no composition is set, the view shall hold progress 0.
  - Tests: `LottieViewTests.WithoutACompositionFrameAndProgressHoldZero`
- ~~**LOTTIE-PLAYBACK-061**~~ — Removed with `RenderThread`: what the view plays by itself runs on the render thread by default (LOTTIE-PLAYBACK-095), and it draws its own `Frame` the rest of the time (LOTTIE-PLAYBACK-021).
- **LOTTIE-PLAYBACK-062** (inherited) — When `Play` or `PlaySegment` is not given `loop`, the animation shall play the segment once and complete.
  - Tests: `LottieSegmentTests.PlayRunsTheWholeCompositionAtItsFrameRate`
- **LOTTIE-PLAYBACK-063** (inherited) — When `Play` is not given `reverse`, it shall play the segment from its start to its end.
  - Tests: `LottieSegmentTests.PlayRunsTheWholeCompositionAtItsFrameRate`
- **LOTTIE-PLAYBACK-064** (inherited) — When `Play` or `PlaySegment` is not given `speed`, it shall play at a speed of 1, the composition's own frame rate.
  - Tests: `LottieSegmentTests.PlayRunsTheWholeCompositionAtItsFrameRate`
- **LOTTIE-PLAYBACK-065** (inherited) — When the `PlayLottie` recipe is not given a segment, or the extension's `Segment` is not set, it shall play each target's whole composition.
  - Tests: `LottieRecipeTests.TheRecipeReadsEachViewsComposition`
- **LOTTIE-PLAYBACK-066** (inherited) — When the `PlayLottie` recipe is not given `reverse` or `speed`, or the extension's `Reverse` or `Speed` is not set, it shall play forwards at a speed of 1.
  - Tests: `LottieRecipeTests.TheRecipeReadsEachViewsComposition`
- **LOTTIE-PLAYBACK-067** (inherited) — When the `PlayLottie` recipe is not given `delay`, it shall leave the builder's `Delay` unset, so the usual delay defaults apply.
  - Tests: `LottieRecipeTests.WithoutADelayTheRecipeLeavesDelayUnset`
- **LOTTIE-PLAYBACK-089** — When `Playback` is not set, the view shall play nothing by itself.
  - Tests: `LottiePlaybackTests.WithoutAPlaybackTheViewPlaysNothing`
- **LOTTIE-PLAYBACK-090** — When a `LottiePlayback` or its markup extension leaves them unset, it shall play the whole composition, looping, forwards and at a speed of 1.
  - Tests: `LottiePlaybackTests.ItLoopsTheWholeCompositionForwardsByDefault`, `LottiePlaybackTests.TheMarkupExtensionSetsPlaybackFromXaml`
- **LOTTIE-PLAYBACK-095** — When `Thread` is not set, `Playback` shall run on the render thread.
  - Tests: `LottiePlaybackTests.ItLoopsTheWholeCompositionForwardsByDefault`, `LottieRenderThreadTests.ItDrawsItsFinalFrameAndIdlesWhileTheUIThreadIsBlocked`

## Invariants

- A `LottieComposition` never changes after construction; it holds the JSON bytes, the metadata and, until a player takes it or 5 seconds pass, the Skottie animation that validated it; each view owns its own Skottie animation, shared with its render-thread visual, the first view taking that one and the rest building from the JSON.
- With a composition set, `InPoint <= Frame <= OutPoint` and `0 <= Progress <= 1` after every write.
- The live player count (`LottiePlayerHandle.Live`) returns to its earlier value once every view that drew is detached.

## Edge cases

- `Frame` set before `Composition` is not clamped; setting the composition then resets it to `InPoint`.
- With no composition, or with `OutPoint == InPoint`, a `Frame` write does not update `Progress`, and a `Progress` write sets `Frame` to `InPoint` (0 without a composition).
- A marker without `cm` gets the name `""`, not null; a marker without `tm` starts at 0. A marker's `tm + dr` is not clamped to `OutPoint`; the view's coercion clamps the frame drawn.
- `PlaySegment` does not clamp `from`/`to`; out-of-range values are clamped by `Frame` coercion as the tween writes them.
- A caller's `Play` running across a `Composition` change keeps its old range and duration, clamped to the new composition, unless a `Playback` starts and replaces it.
- A `Frame` or `Progress` write while a UI-thread `Playback` tweens `Frame` is overwritten by the next tick, as with any running tween.
- A write of the value `Frame` or `Progress` already holds is not a change, so it does not stop render-thread playback, though the visual is on another frame.
- The last frame the render thread drew can be a frame older than its engine, and older still when the view was clipped out of sight and not drawn.
- The app's hidden state reaches a UI-thread `Playback` only through the main engine, so it keeps playing when `PauseOnHidden` is off, and a zero-length one that starts while the app is hidden completes at once either way. On the render thread it pauses and waits in both cases.
- Under reduced motion a visible UI-thread `Playback` completes inside the attach, set or `RestartPlayback` that starts it, so a `PlaybackCompleted` handler may start another `Playback`, but one that always calls `RestartPlayback` recurses without end. On the render thread it completes in a later dispatcher job.
- `Load`, `LoadAsync` and the type converter let file and asset errors (`FileNotFoundException` and the like) propagate unwrapped.
- Setting a view's `Composition` to the shared instance it already shows is not a change, so nothing resets or starts over.

## Threading and lifetime

- Compositions are shareable across views and threads. The type converter loads under a lock, so threads that convert `avares://` URIs at once wait for each other. Seek and render of one player are serialized under a lock, because an offscreen snapshot may render on the UI thread while the render thread draws, and the view shares its player with its render-thread visual.
- `Play`, `PlaySegment` and the recipe tween on the current engine (normally `Presto.Engine` on the UI thread), so they follow DevTools' freeze and time dilation. So does a `Playback` on the UI thread.
- Render-thread playback tweens the visual handler's `Frame` through its member table rather than reflection (CORE-TARGETS), on an engine owned by the visual, driven by the compositor's animation frames, and ignores the main engine's freeze and dilation. That engine is built on the render thread from defaults the view copied on the UI thread when it created the visual (LOTTIE-PLAYBACK-075), so the render thread never reads `Presto.Defaults`.
- The composition visual exists only while a render-thread playback runs; each start creates one, and the view draws its own `Frame` the rest of the time. The visual and its first scene and play message go out in the compositor commit that clears the view's own drawing, and the visual leaves in the commit that brings it back. The handler posts its completion to the UI thread with the frame reached.
- A UI-thread `Playback` runs on the engine current when it starts. The view owns its lifetime: it stops it on detach itself, whatever `PrestoAvalonia.WhenDetached` says, and is registered for visibility and the static hidden signal (BRIDGE-INIT) only while attached and for the reduced-motion signal only while its playback is live.
- The animation a composition built at load passes to one player through an atomic exchange, because UI-thread snapshots and the render thread can both reach a composition; that player disposes it. A composition that is loaded but never drawn releases it after 5 seconds (LOTTIE-PLAYBACK-073). The delay that does so holds the composition, so one nobody uses, a shared one included, stays alive for those 5 seconds after loading.

## Reduced motion

- The reduced form lands on the segment's end frame (its start when reversed), duration 0, no loop. This deviates from `PlayFrames` (BRIDGE-FRAMES), which holds frame 0, because a Lottie segment ends on the state it plays into.

## Allocation

- Not on the core tick path. Each UI-thread render allocates one draw operation, during render-thread playback too, plus a filter paint while a color filter is active; a render-thread frame causes no UI-thread render; a render-thread scene message allocates a filter paint only when its effect or bounds differ from the last scene's (LOTTIE-PLAYBACK-074). Loading parses the JSON once for metadata and builds one Skottie animation, which the first player reuses, and starts the one-shot delay that releases it unclaimed (LOTTIE-PLAYBACK-073). Converting an `avares://` URI whose composition is alive does none of that. The converter keeps a URI and a weak reference for every asset it has loaded. The recipe's per-target function values allocate a segment lookup per call.

## Provenance

- No upstream counterpart.

## Decisions

- **Lottie plays through Skottie; it is not interpreted.** A Presto-driven control draws through Skia's Skottie, with dotLottie folded in. Reason: Skottie costs about as much as sprite playback, and `SkiaSharp.Skottie` matches the SkiaSharp Avalonia resolves; dotLottie proved cheap in the spike. Rejected: a native interpreter (layers to Presto tweens and Avalonia shapes, as big as writing a renderer); `Lottie` (formerly `Avalonia.Skia.Lottie`), which at 12.0.0 has no markers, dotLottie or filters and needs a SkiaSharp 3.119.3 preview where Avalonia 12.2 resolves 3.119.4.
- **Lottie is a separate package sharing the XAML namespace.** `MonacoLabs.Presto.Avalonia.Lottie` maps into the bridge's XAML namespace, so one `presto:` prefix reaches it; the recipe lives in `LottieRecipes`, and an `extension(Recipes)` block makes `Recipes.PlayLottie` work. Reason: the bridge takes no Skottie dependency, and the bridge's static `Recipes` cannot see the package.
- **`Frame` is drawn as given and clamped.** `Frame` is a `double` that is not floored, coerced to `InPoint`..`OutPoint`; `Progress` mirrors it both ways, and a new `Composition` resets it to `InPoint`. Reason: Lottie is vector, unlike `SpriteSheet`'s cells.
- **An immutable, shared composition and a player per view.** `LottieView.Composition` takes a `LottieComposition` holding the JSON bytes and metadata, read by `FromJson`, `FromStream`, `FromDotLottie`, `Load(Uri)`, `LoadAsync(Uri)` or the XAML converter; the inherited `Source` is unused. Each view gets its Skottie animation lazily in its draw operation, held by a ref-counted handle that serializes seek and render under a lock. Reason: views share one parse; offscreen snapshots and exit ghosts render the same operation synchronously on the UI thread while the render thread may draw. Rejected: a `Source` property (a URI, stream or JSON), as first sketched.
- **`LoadAsync` is `Load` on the thread pool, and a cancellation waits for the running load.** The token is checked before and after `Load`, and a cancellation wins over what the load came to. Reason: `Load` is synchronous and cannot be interrupted, and a task that ends with its load leaves nothing running that could fail unobserved. Rejected: ending the task at once and abandoning the load, which has to swallow that load's failure to save a wait that is short for any ordinary file. Measured in Release on a Ryzen 9 9950X (Windows 11, .NET 10.0.16, JIT, from `file://` URIs), as medians over five processes, a warm load being the median of 2,000 in each:

  | File | Load | Total | Read and unzip | Metadata | Skottie |
  |---|---|---|---|---|---|
  | `trophy.lottie`, 2,299 bytes | warm | 0.98 ms | 0.56 ms | 0.29 ms | 0.10 ms |
  | `trophy.lottie` | first in the process | 31.8 ms | 15.4 ms | 3.9 ms | 11.3 ms |
  | `orrery.json`, 25,518 bytes | warm | 0.61 ms | 0.04 ms | 0.42 ms | 0.13 ms |
  | `orrery.json` | first in the process | 21.7 ms | 3.7 ms | 5.1 ms | 11.3 ms |

  So on a desktop the gallery's largest file, once warm, takes well under a frame (16.7 ms at 60 Hz), and only the first load in a process, which also compiles code and loads native libraries, takes more than one. `LoadAsync` still earns its place on phones, which are slower, and for files with embedded images or larger than the gallery's.
- **The converter shares compositions through weak references, and only the converter does.** Reason: the cache needs no size limit, eviction or API to clear it, and never keeps the JSON of a file nobody shows alive. Rejected: a strong cache with a limit, which needs settings; caching in `Load`, whose callers may expect to read a file again.
- **Only `avares://` URIs are shared.** Reason: an embedded asset cannot change while the app runs, and a file can. Rejected: sharing files too and watching their timestamps.
- **A list scrolled until no row shows the asset loads it again.** Accepted, once the composition has been collected. Reason: it follows from holding only weak references, and an app that minds keeps the composition in a resource or a field. Rejected: keeping a composition for a while after its last use, which needs a setting again.
- **There is no asynchronous load from XAML yet.** Reason: a converter has to return a value at once, and `LoadAsync` with a binding covers the need. Rejected for now: a second property on `LottieView` that takes a `Uri`, which needs rules for what shows meanwhile and how a failure is reported.
- **The animation built to validate a composition is handed to its first player.** The factory checks the metadata with `JsonDocument` first, then builds the Skottie animation once and keeps it; the first `LottiePlayerHandle` to render takes it through `Interlocked.Exchange` and disposes it on release, and later players build their own. Reason: LOTTIE-PLAYBACK-002 still throws at load, while the common single-view case parses the JSON and decodes its base64 images once instead of twice. The kept animation is disposed after 5 seconds if no player has taken it, by the same `Interlocked.Exchange`, so exactly one of the player and the release gets it. Reason: an app that preloads many compositions and shows few would otherwise hold a full native Skottie instance, decoded images included, for each one for as long as the composition lives, and a composition has no owner to dispose it. Rejected: deferring Skottie validation to first render (breaks LOTTIE-PLAYBACK-002); disposing the validating animation at once, which builds twice for the common load-then-show; making `LottieComposition` disposable, since it is shared between views and created by a XAML type converter, so nothing owns it.
- **Reduced Lottie playback lands on the segment's end.** Under reduced motion `PlayLottie` and the view's play methods jump to the segment's end frame and hold it, without looping. Reason: a Lottie segment ends on the state it plays into (a toggle's "on"); a sprite loop has no such state, which is why `PlayFrames` holds frame 0 instead.
- **dotLottie is one animation, with images inlined.** A composition reads one animation (the manifest's initial or active one, else the first, or one by id); referenced images are rewritten to base64 `data:` URIs and every composition builds through `DataUriResourceProvider(preDecode: true)`; themes and state machines are not read. Reason: Skottie's `ResourceProvider` is abstract with no public constructor, so it cannot be subclassed from C# to serve images straight from the zip.
- **Malformed archives are caught by shape, not by a blanket catch.** A `null` animation or asset entry is checked where it is read: a `null` in the manifest's list throws `FormatException`, and a `null` asset is skipped, because plain JSON with `"assets":[null]` loads and Skottie ignores it. `JsonNode` throws `ArgumentException` when an object with a duplicated key is first read, which a filter turns into `FormatException` while the method's own `ArgumentException` for `animationId` gets through. Reason: an app that catches `FormatException` around a user-picked file should not crash on a bad one. Rejected: parsing with `AllowDuplicateProperties = false`, which would also reject duplicates deep inside layers, which load because `JsonNode` never reads those objects; catching `NullReferenceException`, which would hide real bugs.
- **The size limit is on what is read from one archive, not on the file.** The unpacked bytes of every entry read (the manifest, the animation and each embedded image, counted once per asset that uses it) are added up while they are copied, and passing 64 MB stops the read. Reason: the cost comes from the inlining, where each image is copied, written as base64 text and serialized again, so memory grows with unpacked size times uses; an entry's declared `Length` comes from the archive and cannot be trusted, and entries nobody reads cost nothing. 64 MB is far above any animation meant for an app (usually well under 5 MB) and below what hurts a phone much. Rejected: a limit on `FromStream`'s input or on plain JSON, where the cost is proportional to what the caller chose to open; a public option, which nothing asks for yet and which can be added without a break.
- **Numbers must be finite.** `JsonElement.GetDouble` returns infinity for a number too large instead of failing, so `w`, `h`, `fr`, `ip` and `op` are rejected when they are not finite. Reason: LOTTIE-PLAYBACK-002 promises a positive `Size` and a finite `Duration`, and an infinite size throws from layout, far from the file that caused it.
- **`NaN` shows the first frame.** Reason: `Math.Clamp` returns `NaN` for `NaN`, which breaks the invariant that `Frame` lies within the composition; `SpriteSheet` shows frame 0 for a `NaN` too (BRIDGE-FRAMES-003). Without a composition `Frame` is not coerced, and setting the composition then resets it. Rejected: throwing, since a binding or a spring can pass through `NaN` and a property setter should not crash the app.
- **`PlayLottie` on `OnAttached` replays when the composition changes.** The recipe names `Composition` through the builder's internal `ReplayOn`, and with no composition it plays nothing. Reason: a composition that arrived after the attach never played, and one with a `Segment` threw out of the attach. Only `OnAttached` replays, because it is the "while attached" trigger; a recipe played by any other trigger reads the composition when it plays. Rejected: replaying every `OnAttached` animation on a `LottieView`, since a fade-in would replay too.
- **`Playback` is a property on the view, not only a recipe.** Reason: "play whatever is shown" is state, not a trigger, so a late or changed composition plays in whatever order the properties are set, and an `AnimationBuilder` is a UI-thread tween of `Frame`, so it cannot start render-thread playback. Rejected: having `PlayLottie` start the render thread, since it would have to return an animation that controls nothing, and would break inside a timeline.
- **One `LottiePlayback` value rather than a property per setting.** Reason: changing several settings is then one change and one restart, and the settings cannot be mistaken for defaults of `Play(...)`, which has parameters of the same names. Rejected: flat properties, which are easier to bind one at a time (a speed slider), though each change would restart playback. A view model can bind the whole record.
- **`RestartPlayback` exists because equal records are equal.** Assigning an equal `LottiePlayback` is not a property change, so replaying a one-shot needs a verb. Rejected: a class with reference equality, where whether an assignment replays depends on who built the object.
- **A marker missing from the composition is logged, not thrown.** `Playback` logs a warning listing the markers there are, plays nothing and holds the in point. Reason: the composition is often data, and a user picking a file without the marker should not crash the app from a property setter. `Play(segment)` and `PlayLottie` keep throwing.
- **Completion is a plain event on the view.** Reason: it follows `Modal.Closed` and `ProgressRing.Confirmed`. The render thread posts it with the playback it belongs to, and the view drops it if that playback has since been replaced, stopped or detached.
- **Hidden means paused.** On the render thread the visual's engine is `Hidden` while the app is, as a scene's is (BRIDGE-SCENES-010), or while the view is not effectively visible. On the UI thread the view pauses its own animation while it is not effectively visible, as `OnAttached` does (BRIDGE-ATTACH-032), and the main engine pauses while the app is hidden. Reason: the engine pauses and resumes without a jump, and Avalonia ticks a custom visual for as long as it is attached to a root, shown or not, so a loop nobody sees would keep the render loop awake. Rejected: removing the visual while hidden, which loses the position.
- **`Playback` follows a reduced-motion change on either thread.** It starts over by the rule of Following a change (BRIDGE-REDUCED); on the render thread that creates a new visual with a fresh copy of the defaults. Reason: a spinner declared in XAML should not keep spinning after the user turns motion off, and nothing is passed across threads that a start does not already pass.
- **Declared playback runs on the render thread by default.** Reason: what a view plays by itself is mostly spinners and illustrations, which matter most while the UI thread is busy, and as new API it changes no existing view. Rejected: the UI thread by default, which keeps `Frame` live for the few views that show it and makes every spinner opt in to not stuttering.
- **The fallback is `Thread` on the playback, using the bridge's `AnimationThread`.** Reason: `PrestoPageTransition.Thread` already has this type, default and XAML spelling, and which thread a playback runs on is a fact about that playback. `Compositor` and `PreferCompositor` mean the same here, since every Lottie playback can run on the render thread. Rejected: turning the former `LottieView.RenderThread` on by default, which would send `Play`, timelines and scroll sync through the composition visual too, where a `Frame` write shows one frame late; a nullable `RenderThread` whose meaning depends on `Playback`.
- **The old render-thread members are removed, not kept beside `Playback`.** `RenderThread`, `PlayOnRenderThread` and `StopRenderThread` are gone: set `Playback` to start, set it to null to stop. Reason: two ways to ask for the same playback need rules for which one wins, and `RenderThread` without a playback gained nothing, since the view's own draw operation is already drawn on the render thread. The packages are in preview, where a break is allowed and recorded (ARCHITECTURE §4). Rejected: obsolete forwarding members, which would keep the mode switch alive in the code.
- **The view and the composition visual share one Skottie player.** The view owns the handle and passes the visual a reference. Reason: the handle already counts references and serializes seek and render under a lock, so sharing it makes a hand-over between the two free and lets a snapshot draw without parsing the file again. Rejected: a player for each side, which parses once more per playback.
- **A snapshot draws the last frame the render thread published.** While the visual plays, `Render` still adds its draw operation, with that frame, and disposes it right after `Custom`. An immediate context has drawn it by then; the compositor has only recorded it, and a disposed operation draws nothing but still answers hit tests. Reason: Avalonia hit-tests a control by what it draws, and an immediate context never sees the child visual. Rejected: an operation that draws in the recording too, which would draw the picture twice.
- **`Frame` is set to the frame reached when render-thread playback stops, for whatever reason.** Reason: the view goes back to drawing `Frame`, so the picture must not jump, and an exit ghost taken after the detach shows the right frame. The value is the last one drawn, which can be one frame old; a playback that ends passes its exact end frame. Rejected: writing it during playback, a UI-thread job per frame that would stall with the thread and then catch up.
- **A `Frame` or `Progress` write stops render-thread playback.** Reason: a write is a seek, so the caller wants that frame.
- **A start on the render thread removes the running tweens of `Frame`.** Reason: on the UI thread the new tween replaces them by itself (CORE-COMPOSITION), and one left running would stop the playback with its next write.
- **The render-thread engine's defaults are snapshotted once per visual.** `LottieView` takes `Presto.Engine.OwnDefaults with { }` when it creates the visual and gives it to the handler, as BRIDGE-SCENES does at attach (see The scene engine's defaults are snapshotted on the UI thread at attach). Reason: the handler builds one engine per visual, so a snapshot per play message would be ignored after the first; a recreated visual picks up current defaults, reduced motion included, as a reattached `CompositorScene` does.
- **`SkiaSharp.Skottie` is pinned to Avalonia's SkiaSharp.** It is pinned to the exact SkiaSharp version Avalonia resolves, re-checked on every `AvaloniaVersion` bump. Reason: Skottie P/Invokes into that same `libSkiaSharp`.
- **No per-layer recoloring, expressions, or text and effects beyond Skottie.** Reason: Skottie's property observers are not in SkiaSharp's public API, and Skottie does not run expressions.
- **`Play` calls its marker name `segment`.** Reason: `LottieSegment`, `TryGetSegment`, `LottiePlayback.Segment` and `PlayLottie` use that word for the same name; "marker" is only what the JSON calls it.
- **`Play` plays once, and `PlayLottie` loops.** Reason: a call plays a clip, while a recipe decorates.
- **Lottie speed is rejected, not clamped.** `speed` not above 0 throws `ArgumentOutOfRangeException`, unlike `Engine.Speed`, which clamps. Reason: it is a method argument, not a live property, so a bad value is a caller bug; a negative speed would otherwise read as "reverse", which `reverse` already says.
- **Filters live on an `Image`-compatible base control.** See BRIDGE-IMAGE.
- **Browser's blocked-UI-thread limitation is documented, not worked around.** See BRIDGE-THREAD.

## Non-goals

- dotLottie themes and state machines; more than one animation per composition.
- Per-layer recoloring (Skottie's property observers are not public in SkiaSharp), expressions, and Lottie text and effects beyond what Skottie draws.
- A native Lottie interpreter.
- A `Source` on the view: compositions are set through `Composition`.

## Open items

- Reduced motion is pinned through the recipe and `Playback`; nothing tests it for `Play`/`PlaySegment`.
- While a `Playback` runs on the render thread, the view is blank in a `VisualBrush`, which records the view's drawing and replays it later, as the compositor does.
- Render-thread playback ignores DevTools freeze and dilation; not tested either way.
- LOTTIE-PLAYBACK-071 is covered only by the AOT probe's `dot-lottie` case (`tests/MonacoLabs.Presto.AotProbe`): the reflection switch is process-wide and read once, so an in-suite test cannot turn it off reliably.
