---
id: BRIDGE-THREAD
title: Animation thread and compositor animations
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
  - MonacoLabs.Presto.Compositor
sources:
  - MonacoLabs.Presto.Avalonia/AnimationThread.cs
  - MonacoLabs.Presto.Avalonia/ThreadedAnimation.cs
  - MonacoLabs.Presto.Avalonia/ThreadChoice.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.cs
  - MonacoLabs.Presto.Avalonia/AnimateExtensions.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorAnimation.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorAnimationParams.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorPart.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorCompiler.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompiledTrack.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CommitAnchor.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorBrush.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorProperty.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorRegistry.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorScratch.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorTracks.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorWarmUp.cs
  - MonacoLabs.Presto.Avalonia/Compositor/ICompositorTrackOwner.cs
  - MonacoLabs.Presto.Avalonia/Compositor/TrackCache.cs
types:
  - AnimationThread
  - ThreadedAnimation
  - CompositorAnimation
  - CompositorAnimationParams
tests:
  - AnimationThreadTests
  - BridgeAllocationTests
  - CompositorAnimationTests
  - CompositionBrushSpikeTests
  - CompositorCompileTests
  - CompositorPlaybackTests
  - CompositorRegistryTests
  - GlyphThreadTests
  - GlyphRevealThreadTests
  - AnimationBuilderBridgeTests
  - DiscretePropertyTests
  - CompositorPageTests
  - ScopePruningTests
  - ThreadMoveTests
  - TriggerThreadTests
  - PresenceThreadTests
  - PresenceExitOnHideTests
  - MotionThreadTests
  - MotionPresenceTests
upstream:
  - src/waapi/waapi.js
  - src/waapi/composition.js
  - tests/suites/waapi.test.js
depends:
  - BRIDGE-INIT
  - BRIDGE-TARGETS
  - BRIDGE-TRANSFORMS
  - BRIDGE-HELPERS
  - BRIDGE-LAYOUT
  - CORE-ANIMATION
  - CORE-TIMER
  - CORE-ENGINE
  - CORE-SCOPE
  - CORE-BUILDER
  - CORE-REDUCED
  - CORE-SPRING
---

# Animation thread and compositor animations

## Purpose

Runs an animation's transform, opacity and brush properties on Avalonia's render thread, so it keeps moving while the UI thread is blocked: the counterpart of upstream's `waapi.animate`, compiled into composition `KeyFrameAnimation`s on each control's own composition visual and on composition brushes it creates for the animated brush properties. A paused Presto `Animation` over a scratch copy of the control's transform, opacity and animated brushes (the mirror) is both the sampler and the playback model. `AnimationThread` lets a caller pick the thread per call, with a silent UI-thread fallback. Layout transitions (BRIDGE-LAYOUT) share the per-property registry. The glyphs, words and lines of an `AnimatedText` are targets too, with the differences BRIDGE-ANIMATEDTEXT states. Also specifies `PrestoAvalonia.AnimateOnCompositor`, `PrestoAvalonia.CanAnimateOnCompositor`, the `PrestoAvalonia.Animate` and `AnimateExtensions.Animate` overloads that take an `AnimationThread`, and `AnimateExtensions.AnimateOnCompositor`.

## Requirements

### Choosing the thread

- **BRIDGE-THREAD-001** — When `thread` is `UIThread`, `Animate(targets, …, thread)` shall run the animation on the engine with `Presto.Animate`, even when every property has a composition counterpart, and return a handle whose `UIThread` is set and `OnCompositor` is false.
  - Tests: `AnimationThreadTests.TheHandleReportsTheThreadTheModePicked`
- **BRIDGE-THREAD-002** — When `thread` is `Compositor`, `Animate` shall run the animation as `AnimateOnCompositor` does and throw the same `NotSupportedException`, with the same message, for a property or setting the compositor lacks.
  - Tests: `AnimationThreadTests.ForcingTheCompositorThrowsWhatAnimateOnCompositorThrows`, `AnimationThreadTests.TheHandleReportsTheThreadTheModePicked`
- **BRIDGE-THREAD-003** — When `thread` is `PreferCompositor`, `Animate` shall run on the render thread when `CanAnimateOnCompositor` holds, every target is a `Visual` or a `GlyphPiece`, and on every `Visual` each key that is not a transform or opacity key resolves to a brush property other than `OpacityMask` and the `Foreground` of an `AnimatedText` (BRIDGE-ANIMATEDTEXT-039) whose current brush (or the mirror's, BRIDGE-THREAD-015) the brush codec decodes, and all targets on the engine otherwise, without throwing for an unsupported property, setting or target. When every target is a `GlyphPiece`, only the settings have to be supported, as every member has a track (BRIDGE-ANIMATEDTEXT-020).
  - Tests: `AnimationThreadTests.TheHandleReportsTheThreadTheModePicked`, `CompositorPageTests.EachThreadModeLaneReportsTheThreadItGot`, `AnimationThreadTests.PreferringTheCompositorForAVisualAndANonVisualRunsBothOnTheUIThread`, `AnimationThreadTests.PreferringTheCompositorFallsBackForABrushItCannotCarryAndEndsWhereAnimateEnds`, `GlyphThreadTests.TheThreadIsChosenAsForVisuals`
- **BRIDGE-THREAD-004** — When `PreferCompositor` falls back, the animation shall end in the same state as `Animate` without a thread argument.
  - Tests: `AnimationThreadTests.AFallbackEndsWhereAnimateEnds`, `AnimationThreadTests.PreferringTheCompositorFallsBackForABrushItCannotCarryAndEndsWhereAnimateEnds`
- **BRIDGE-THREAD-058** — When a target is neither a `Visual` nor a `GlyphPiece`, `AnimateOnCompositor` and `Animate` with `Compositor` shall throw `NotSupportedException` with the message `<type name> is not a Visual. The compositor animates Visuals only.` before compiling anything.
  - Tests: `AnimationThreadTests.ForcingTheCompositorForANonVisualThrowsNamingIt`
- **BRIDGE-THREAD-005** — `CanAnimateOnCompositor` shall resolve the params against `Engine.Current` (so a reduced form is what is checked) and, when a setting is unsupported, return false with the first of `Keyframes`, `FrameRate`, `PlaybackEase`, `Composition`, `Modifier`, `Id`, a non-default `Priority`, `OnBeforeUpdate`, `OnUpdate`, `OnLoop`, `OnPause`, `OnRender`, `WhenDetached` as the reason, or `A setting` for any other setting BRIDGE-THREAD-012 does not carry.
  - Tests: `AnimationThreadTests.CanAnimateOnCompositorNamesWhatDoesNotFit`, `AnimationThreadTests.EverySettingTheCompositorDoesNotCarryIsRejected`
- **BRIDGE-THREAD-006** — When every setting is supported, `CanAnimateOnCompositor` shall return false with the first property key that has no composition counterpart as the reason, or true with a null reason. A key has one when it is a transform or opacity key, or when it names a registered `IBrush` property other than `OpacityMask` (an encoded name matching its owner and name, or a plain name any registered brush property carries) and every brush its value gives, keyframes and `from` included, is one the brush codec decodes. The members only a `GlyphPiece` has there (`SkewX`, `SkewY`, `RotateX`, `RotateY`) have none here.
  - Tests: `AnimationThreadTests.CanAnimateOnCompositorNamesWhatDoesNotFit`, `GlyphThreadTests.TheThreadIsChosenAsForVisuals`
- **BRIDGE-THREAD-007** — The builder overloads shall run a `ToParams()` snapshot of the builder, and the lambda overloads a builder built by the lambda, exactly as the equivalent params do.
  - Tests: `AnimationBuilderBridgeTests.ABuilderRunsOnTheCompositorAsTheEquivalentParamsDo`, `AnimationBuilderBridgeTests.ALambdaRunsOnTheCompositorAsItsBuilderDoes`
- **BRIDGE-THREAD-008** — `ThreadedAnimation.Play`, `Pause`, `Resume`, `Cancel` and `Revert` shall delegate to the live animation and return the handle.
  - Tests: `AnimationThreadTests.TheHandleDelegatesPlaybackToTheLiveAnimation`
- **BRIDGE-THREAD-009** — `ThreadedAnimation.Then()` and `await` shall complete with the handle itself once the live animation completes.
  - Tests: `AnimationThreadTests.ACompositorHandleResolvesWithItsAnimation`, `AnimationThreadTests.AFallbackEndsWhereAnimateEnds`

- **BRIDGE-THREAD-073** — The attached property `PrestoAvalonia.Thread` shall be inherited and default to `UIThread`. The `Animate` triggers (BRIDGE-ATTACH-029), `Presence` arrivals and exits (BRIDGE-PRESENCE-062, BRIDGE-PRESENCE-EXIT-050), `PrestoAvalonia.AnimateExit` and `Motion` states (BRIDGE-MOTION-071) read it, for an `AnimatedText`'s pieces too (BRIDGE-TEXTREVEAL-044).
  - Tests: `TriggerThreadTests.TheThreadIsInheritedAndDefaultsToTheUIThread`, `PresenceThreadTests.AGhostPlaysOnTheThreadItsElementAskedForAsItLeft`, `MotionThreadTests.StatesPlayOnTheThreadTheirElementAsksFor`, `PresenceTests.CancelingTheExitRemovesTheGhost`, `CompositorPageTests.ClearingPlaysEachListsExitsOnItsThreadAndADealBringsTheRowsBack`

### What the compositor can carry

- **BRIDGE-THREAD-010** — The compositor animation shall map the keys given to the `CompositorAnimationParams` `PropertyKey` indexer as follows: `"X"` and `"Y"` to the composition `Translation`, `"Scale"`, `"ScaleX"` and `"ScaleY"` to `Scale` with the uniform scale multiplying each axis scale, `"Rotate"` to `RotationAngle` in radians, `"Opacity"` or `Visual.OpacityProperty` to `Opacity`, and a brush property of the target (an `AvaloniaProperty` of type `IBrush`, by key or name) to the composition brush the animation creates for it. On a `GlyphPiece`, `"RotateX"`, `"RotateY"` and a `"Rotate"` beside them shall map to `Orientation`, and `"SkewX"`, `"SkewY"` and `"Foreground"` to tracks the glyphs' handlers play.
  - Tests: `CompositorCompileTests.XAndYCompileIntoOneSampledTranslationTrack`, `CompositorCompileTests.TheUniformScaleMultipliesTheAxisScales`, `CompositorCompileTests.RotateCompilesToRadians`, `CompositorAnimationTests.TranslationMovesThePixels`, `CompositorCompileTests.ASolidRecolorCompilesToOneSampledColorTrack`, `CompositorCompileTests.EachGradientKindCompilesItsGeometryTracks`, `GlyphThreadTests.EveryMemberDrawsAsOnTheUIThread`
- **BRIDGE-THREAD-011** — When a property of a `Visual` has no composition counterpart, the compositor animation shall throw `NotSupportedException` with the message `'<name>' has no composition property. The compositor animates X, Y, Rotate, Scale, ScaleX, ScaleY, Opacity and brush properties only.`
  - Tests: `CompositorCompileTests.APropertyWithNoCompositionCounterpartThrows`, `DiscretePropertyTests.ABoolHasNoCompositorCounterpart`, `AnimationThreadTests.ForcingTheCompositorThrowsWhatAnimateOnCompositorThrows`
- **BRIDGE-THREAD-065** — When the property is `OpacityMask`, when the start or an end brush is one the brush codec cannot decode (an image, visual or drawing brush; a null start decodes, BRIDGE-CODECS-014), or when a brush property's keyframes do not all draw the same kind with the same reconciled stop count, the compositor animation shall throw the BRIDGE-THREAD-011 exception naming the property. The drawn brush is the start only when the animation gives none of its own.
  - Tests: `CompositorCompileTests.OpacityMaskAndAnUndecodableBrushAreRejectedNamingTheProperty`, `CompositorCompileTests.AnExplicitStartTakesNoBrushFromAnUndecodableDrawnOne`, `CompositorCompileTests.KeyframesDrawingDifferentBrushKindsAreRejected`
- **BRIDGE-THREAD-012** — When `AnimationParams` or a builder run on the compositor set any setting other than the properties, `Duration`, `Delay`, `Ease`, `Loop`, `LoopDelay`, `Alternate`, `Reversed`, `Autoplay`, `PlaybackRate`, `OnBegin`, `OnComplete` and `WhenReduced` (resolved first), or the builder's internal `ReplayOn`, which only a trigger acts on, the call shall throw `NotSupportedException` with the message `<reason> has no counterpart on the compositor.`, the reason being the one BRIDGE-THREAD-005 gives.
  - Tests: `AnimationBuilderBridgeTests.KeyframesAreNotSupportedOnTheCompositor`, `AnimationBuilderBridgeTests.OnUpdateIsNotSupportedOnTheCompositor`, `AnimationThreadTests.ForcingTheCompositorThrowsWhatAnimateOnCompositorThrows`, `AnimationThreadTests.EverySettingTheCompositorDoesNotCarryIsRejected`
- **BRIDGE-THREAD-013** — A rotation given with an angle unit shall compile to the same angle the UI thread would render.
  - Tests: `CompositorCompileTests.AnAngleUnitConvertsTheSameWayItDoesOnTheUIThread`
- **BRIDGE-THREAD-014** — Function-based values and staggers, in the top-level settings and in property values, shall be resolved per target on the UI thread when the animation is created.
  - Tests: `CompositorCompileTests.AStaggeredDelayResolvesPerTarget`, `CompositorCompileTests.PerTargetValuesCompileEachTargetOnItsOwn`
- **BRIDGE-THREAD-015** — Each target shall start from its control's current transform shorthands, opacity and animated brush properties' values, or, for a property another compositor animation drives, from where that animation's mirror stands.
  - Tests: `CompositorCompileTests.EachTargetStartsFromItsControlsShorthandsAndOpacity`, `CompositorRegistryTests.ATakeoverStartsFromWhereTheRunningAnimationsMirrorStands`, `CompositorCompileTests.ASolidRecolorCompilesToOneSampledColorTrack`, `CompositorRegistryTests.ASecondAnimationOnABrushTakesItOverFromWhereTheFirstsMirrorStands`
- **BRIDGE-THREAD-062** — The compositor animation shall reconcile a brush property's start and end with the brush codec (BRIDGE-CODECS) and compile its tracks for one drawn kind over the whole run: solid for a solid-to-solid run, otherwise the gradient kind the codec draws before the last frame (a gradient eased to a solid draws the starting gradient), with one stop per reconciled stop.
  - Tests: `CompositorCompileTests.AGradientToGradientRunCompilesOneStopPerUnionOffset`, `CompositorCompileTests.AGradientToSolidRunDrawsAGradientEndingOnTheColor`, `CompositorCompileTests.EachGradientKindCompilesItsGeometryTracks`
- **BRIDGE-THREAD-063** — A brush property's tracks shall drive, per drawn kind: solid `Color` (the brush's opacity folded into its alpha); linear `Opacity`, `StartPoint` and `EndPoint`; radial `Opacity`, `Center`, `GradientOrigin`, `RadiusX` and `RadiusY`; conic `Opacity`, `Angle` and `Center`; and each stop's `Color` and `Offset`, points and radii keeping the end value's units, and a gradient eased to a solid ending with every stop at the end color.
  - Tests: `CompositorCompileTests.ASolidRecolorCompilesToOneSampledColorTrack`, `CompositorCompileTests.EachGradientKindCompilesItsGeometryTracks`, `CompositorCompileTests.AGradientToSolidRunDrawsAGradientEndingOnTheColor`

### Compiling

- **BRIDGE-THREAD-016** — When a property's track is one tween spanning the whole iteration, it is not a color, its modifier is the default, it has no text modifier, its ease runs from 0 to 1 (staying within 0..1 for opacity and a brush's opacity) and the defaults set no `PlaybackEase`, the compositor animation shall compile it to two key frames eased exactly by the tween's ease.
  - Tests: `CompositorCompileTests.ASinglePlainTweenCompilesToTwoExactKeyFrames`, `CompositorCompileTests.ASinglePlainConicAngleTweenCompilesToTwoExactKeyFramesWhileColorsAreSampled`
- **BRIDGE-THREAD-064** — A brush's color tracks (solid `Color` and each stop's `Color`) shall be sampled from the mirror at 100 linear segments per iteration even when they come from a single plain tween.
  - Tests: `CompositorCompileTests.ASolidRecolorCompilesToOneSampledColorTrack`, `CompositorCompileTests.ASinglePlainConicAngleTweenCompilesToTwoExactKeyFramesWhileColorsAreSampled`
- **BRIDGE-THREAD-017** — Any other track shall be sampled from the mirror at 100 linear segments per iteration, as one is whose ease ends where it starts (`Eases.Wiggle`).
  - Tests: `AnimationThreadTests.AnEaseThatEndsAnywhereDrawsAsOnTheUIThread`, `CompositorCompileTests.XAndYCompileIntoOneSampledTranslationTrack`, `CompositorCompileTests.AnOvershootingEaseCompilesOpacityInsideZeroToOne`
- **BRIDGE-THREAD-074** — When some tracks of a compositor animation compile exactly (BRIDGE-THREAD-016) and others are sampled, only the sampled ones shall be read at the intermediate sample points.
  - Tests: `BridgeAllocationTests.ACompileOfExactAndSampledTracksReadsOnlyTheSampledOnes`, `CompositorCompileTests.ASinglePlainConicAngleTweenCompilesToTwoExactKeyFramesWhileColorsAreSampled`
- **BRIDGE-THREAD-018** (inherited) — Sampled opacity values, a brush's included, shall be clamped to 0..1.
  - Tests: `CompositorCompileTests.AnOvershootingEaseCompilesOpacityInsideZeroToOne`
- **BRIDGE-THREAD-019** — When the ease is a spring, the compiled duration shall be the spring's settling duration and the render thread shall evaluate only its pure solver, so sampling never completes the spring.
  - Tests: `CompositorCompileTests.ASpringEaseCompilesWithoutTheSamplingCompletingIt`, `CompositorCompileTests.AnInertiaCompilesToTheCurveTheUIThreadPlays`
- **BRIDGE-THREAD-020** — `Loop` shall map to an iteration count of loop + 1, or to a forever iteration for an infinite loop.
  - Tests: `CompositorCompileTests.LoopMapsToTheIterationCount`
- **BRIDGE-THREAD-021** — `Alternate` and `Reversed` shall map to the `Normal` and `Alternate` playback directions, a reversed run compiling its key frames mirrored in time, so a reversed animation ends on its start values.
  - Tests: `CompositorCompileTests.AReversedRunCompilesMirroredKeyFramesPlayedForward`
- **BRIDGE-THREAD-022** — When a looping animation has a `LoopDelay`, each cycle shall hold the iteration's end value for the loop delay; an alternating finite loop shall have no trailing hold (BRIDGE-THREAD-023), while a non-alternating one keeps it, holding the end value the mirror ends on.
  - Tests: `CompositorCompileTests.ALoopDelayHoldsTheEndValueForTheRestOfTheCycle`
- **BRIDGE-THREAD-023** — When a finite alternating animation has a `LoopDelay`, the compositor animation shall compile one sampled track over the mirror's whole duration, played once in the `Normal` direction and ending on the mirror's end values; a `Forever` one shall compile one forward-and-back cycle with both holds, repeated forever.
  - Tests: `CompositorCompileTests.AFiniteAlternatingLoopDelayUnrollsIntoOneTrackEndingWithTheMirror`, `CompositorCompileTests.AnAlternatingLoopDelayForeverPlaysForwardAndBackCycles`
- **BRIDGE-THREAD-059** — A finite alternating compositor animation's tracks shall end when its mirror ends, on the mirror's end values; an even number of iterations without a `LoopDelay` compiles to half as many there-and-back cycles in the `Normal` direction.
  - Tests: `AnimationThreadTests.AnAlternatingRunRestsWhereItDoesOnTheUIThread`, `CompositorCompileTests.AnEvenNumberOfAlternatingIterationsCompilesToThereAndBackCycles`, `CompositorCompileTests.AFiniteAlternatingLoopDelayUnrollsIntoOneTrackEndingWithTheMirror`
- **BRIDGE-THREAD-024** — `Delay` shall become the track delay, with the from value drawn from creation on, before the delay elapses.
  - Tests: `CompositorCompileTests.DelayBecomesTheTrackDelayAndLeavesTheFromValueOnKeyFrameZero`
- **BRIDGE-THREAD-025** — When nothing but the top-level delay varies per target, targets with the same starting transform and opacity shall share one set of sampled key frames, each with its own delay and mirror; a differently seeded target, per-target values, a brush property or, under a delay that varies, a property with a delay of its own compile on their own.
  - Tests: `CompositorCompileTests.UniformTargetsSeededAlikeShareTheirSampledTracks`, `CompositorCompileTests.APropertyWithItsOwnDelayKeepsItsDistanceFromAStaggeredOne`, `CompositorCompileTests.ATargetSeededDifferentlyGetsItsOwnTracks`, `CompositorCompileTests.ASharedTrackLeavesItsMirrorWhereSamplingWould`, `CompositorAnimationTests.UniformStaggeredTargetsEachLandOnTheirEndValue`, `CompositorCompileTests.UniformTargetsAnimatingABrushCompileOnTheirOwn`
- **BRIDGE-THREAD-079** — The members of one `Presence` arrival or exit batch (BRIDGE-PRESENCE-020, BRIDGE-PRESENCE-072, BRIDGE-PRESENCE-EXIT-038) shall share tracks as the targets of one animation do (BRIDGE-THREAD-025), while they play the same builder instance and their property values and timing without the delay agree. A member that differs, such as one after the builder, an engine default or the engine's speed has changed or one playing the reduced form, shall compile on its own, and a playback call on one member shall leave the others' tracks as they were.
  - Tests: `PresenceThreadTests.ABatchOfFortyRowsCompilesOnce`, `CompositorCompileTests.ABatchMemberSharesTracksOnlyWhileItsBuilderValuesAndTimingAgree`, `PresenceThreadTests.ReversingOneMemberOfABatchLeavesTheOthersAsTheyWere`, `BridgeAllocationTests.ABatchOfFortyCompilesItsSampledTracksOnce`
- **BRIDGE-THREAD-026** (inherited) — Track durations and delays shall be wall-clock times, scaled by the mirror's speed and the engine's speed, and a cycle shorter than 1 ms shall play over 1 ms.
  - Tests: `CompositorCompileTests.TrackTimesAreWallClockScaledByThePlaybackRateAndTheEngineSpeed`, `CompositorAnimationTests.ACycleShorterThanAMillisecondPlaysOverOne`

### Running on a control

- **BRIDGE-THREAD-027** — When a `Scale` or `Rotate` track runs, the composition `CenterPoint` shall follow the control's `RenderTransformOrigin`, relative origins tracking the control's size, and move at the next frame when the origin changes.
  - Tests: `CompositorAnimationTests.RotationTurnsAboutTheCenterOfTheResizedControl`, `CompositorAnimationTests.AScalePivotsOnTheRenderTransformOrigin`, `CompositorAnimationTests.ChangingTheOriginMidAnimationMovesThePivotAtTheNextFrame`
- **BRIDGE-THREAD-028** — While an `Opacity` track runs, the compositor animation shall hold `Visual.Opacity` at `Animation` priority, so a re-sync of the control (an `InvalidateVisual`) does not stop the fade.
  - Tests: `CompositorAnimationTests.InvalidateVisualDoesNotStopACompositorFade`
- **BRIDGE-THREAD-075** — When an `Opacity` track starts on a visual whose current opacity Avalonia has not synced to the render thread yet (one just attached, or just released from a hold at opacity 0), that sync shall not stop the fade.
  - Tests: `TriggerThreadTests.AFadeStartedInTheAttachDrawsOverAControlsOwnOpacity`, `PresenceThreadTests.AnEntranceHeldByWaitFadesInOnceReleased`, `PresenceThreadTests.AScrollRevealFadesInOnTheRenderThread`
- **BRIDGE-THREAD-029** — When a target's mirror completes, its end opacity, clamped to 0..1, shall be pushed through that hold so the control reports what is drawn.
  - Tests: `CompositorAnimationTests.EveryCompletionHandsTheDrawnOpacityBackToTheControl`
- **BRIDGE-THREAD-066** — While a brush property's tracks run, the compositor animation shall hold the property at `Animation` priority with a composition brush it creates on the target's compositor, of the drawn kind (BRIDGE-THREAD-062), with one gradient stop per reconciled stop and the end value's spread method and brush transforms.
  - Tests: `CompositorAnimationTests.CompletionLeavesTheCodecsEndBrushOnTheProperty`, `CompositorAnimationTests.ASolidRecolorDrawsThePremultipliedMidpointAtHalfTime`
- **BRIDGE-THREAD-067** — When a target's mirror completes, the compositor animation shall push the brush codec's end brush (a `SolidColorBrush` for a solid end, otherwise an ordinary gradient brush) through each brush hold and stop every animation it started on the composition brush and its stops.
  - Tests: `CompositorAnimationTests.CompletionLeavesTheCodecsEndBrushOnTheProperty`
- **BRIDGE-THREAD-068** — When a target whose brush tracks run detaches from the visual tree, the compositor animation shall stop every animation on its composition brushes while the mirror keeps its time, and when it attaches again it shall recompile the brush tracks from the mirror.
  - Tests: `CompositorAnimationTests.ADetachedTargetsBrushStopsTickingAndResumesFromTheMirrorOnAttach`
- **BRIDGE-THREAD-069** — When a target's brush tracks recompile on a compositor other than the one its composition brush was created on, the compositor animation shall draw a new composition brush created on the target's compositor.
  - Tests: manual — headless hosts one compositor per test (`AvaloniaHeadlessPlatform.Compositor`), so a target moved under a second compositor (a second top level with its own render loop) is checked by hand; the throw this avoids is pinned by `CompositionBrushSpikeTests.ABrushFromAnotherCompositorThrowsWhenDrawn`.
- **BRIDGE-THREAD-070** — While a compositor animation drives a brush property of a target, reading the property through the bridge (`Presto.Get`, a UI-thread tween's from value) shall return the brush codec's encoding of the mirror's current value, not the composition brush.
  - Tests: `CompositorAnimationTests.GetReadsABrushPropertyFromTheMirror`
- **BRIDGE-THREAD-030** — When a target has no composition visual yet (outside the visual tree), its tracks and mirror shall start when it attaches.
  - Tests: `CompositorAnimationTests.ATargetOutsideTheTreeStartsWhenItAttaches`
- **BRIDGE-THREAD-072** — When a target's tracks start or recompile while playing, the compositor animation shall re-anchor the target's mirror, just before the commit that carries them, to the position they were compiled from, so the mirror's time runs from that commit, as the render thread's does.
  - Tests: `CompositorAnimationTests.TheMirrorStartsWithTheCommitThatStartsTheRenderThread`
- **BRIDGE-THREAD-031** — When `Autoplay` resolves to false, nothing shall start until `Play` or `Resume`.
  - Tests: `CompositorPlaybackTests.SeekingBeforeTheFirstResumeCarriesOnFromThere`

### Warm-up

- **BRIDGE-THREAD-076** — `PrestoAvalonia.WarmUpCompositor(visual)` shall run the first-use work of compositor animations on the visual's compositor (compiling exact, sampled and brush tracks, building and starting their key frame animations and the pivot expression) on objects that are never drawn, changing nothing on screen and leaving nothing running.
  - Tests: `TriggerThreadTests.WarmingUpDrawsNothingAndLeavesNothingRunning`
- **BRIDGE-THREAD-077** — When the visual is outside the visual tree, `WarmUpCompositor` shall do that work once, when the visual attaches.
  - Tests: `TriggerThreadTests.WarmingUpOutsideTheTreeWaitsForTheAttach`

### Playback control

- **BRIDGE-THREAD-032** — `Pause` shall stop every track and write the mirror's exact current values, and `Resume` shall carry on from there in the current direction.
  - Tests: `CompositorPlaybackTests.PauseFreezesThePixelsAndResumeCarriesOnFromThere`
- **BRIDGE-THREAD-033** — `Seek` shall move the mirror and recompile from its position: a finite animation into the single forward cycle it has left, written directly while paused.
  - Tests: `CompositorPlaybackTests.SeekingToHalfLandsOnTheHalfwayValue`
- **BRIDGE-THREAD-034** — A `Seek` before the first start shall be kept in the mirror, and the first start shall compile from that position rather than from zero.
  - Tests: `CompositorPlaybackTests.SeekingBeforeTheFirstResumeCarriesOnFromThere`
- **BRIDGE-THREAD-035** — When an infinite loop is recompiled, the track shall be one full period starting at the current phase, so the cycle rotates rather than restarts.
  - Tests: `CompositorPlaybackTests.SeekingAnInfiniteLoopRotatesThePhaseInsteadOfRestarting`
- **BRIDGE-THREAD-036** — `Alternate` shall flip the mirror's direction and recompile; `Reverse` shall play backwards and `Play` forwards, resuming in both cases.
  - Tests: `CompositorPlaybackTests.ReverseMidFlightWalksThePixelsBackTowardsTheStart`, `CompositorPlaybackTests.AStaggerReversedMidFlightCompletesWhenTheLastVisualIsHome`
- **BRIDGE-THREAD-037** — Setting `Speed` shall change the mirror's speed and recompile from the current position.
  - Tests: `CompositorPlaybackTests.DoublingTheSpeedCoversTwiceTheDistance`
- **BRIDGE-THREAD-038** — `Restart` shall seek to 0 with callbacks muted and resume; `Complete` shall seek every target to its end.
  - Tests: `CompositorPlaybackTests.RestartAndCompleteLandOnTheStartAndEndValues`
- **BRIDGE-THREAD-071** — Playback control (BRIDGE-THREAD-032 to 038) shall stop and recompile a brush property's tracks from the mirror as it does a visual's, a paused write going to the composition brush and its stops rather than through the hold.
  - Tests: `CompositorPlaybackTests.PauseFreezesARecolorsPixelsAndResumeCarriesOnFromThere`, `CompositorPlaybackTests.SeekingARecolorToHalfLandsOnTheHalfwayColor`, `CompositorPlaybackTests.ReversingARecolorMidFlightWalksTheColorBackTowardsTheStart`
- **BRIDGE-THREAD-039** (inherited) — `CurrentTime`, `Progress`, `Began` and `Speed` shall read the mirror of the target whose delay plus duration is longest.
  - Tests: `CompositorAnimationTests.TimingReadsTheTargetThatFinishesLast`

### Completion and ending

- **BRIDGE-THREAD-040** — `Completed` shall be true once every target's mirror has completed in the current direction.
  - Tests: `CompositorPlaybackTests.AStaggerReversedMidFlightCompletesWhenTheLastVisualIsHome`
- **BRIDGE-THREAD-041** (inherited) — When the last target completes, `OnComplete` shall fire once with that target's mirror, and only the longest target's mirror shall fire `OnBegin`.
  - Tests: `CompositorAnimationTests.OnlyTheLongestTargetBeginsAndTheLastToFinishCompletesOnce`
- **BRIDGE-THREAD-042** — `Then` shall resolve, after invoking its callback, when the animation completes; on an animation already completed it shall invoke the callback and return a completed task at once.
  - Tests: `CompositorAnimationTests.ThenResolvesWhenTheMirrorCompletes`
- **BRIDGE-THREAD-043** — `Cancel` shall detach every track, leaving the pixels where they stand, release the opacity hold, so `Visual.Opacity` reads the control's own value and a later local write is drawn, hold each brush property on the brush codec's encoding of where its mirror stands, stopping its composition brush, until a revert, a takeover or `Presto.Remove` releases it, and leave `Then` unresolved.
  - Tests: `CompositorAnimationTests.CancelFreezesThePixelsWhereTheyAre`, `CompositorAnimationTests.CancelHandsVisualOpacityBackToTheControl`, `CompositorAnimationTests.CancelLeavesTheBrushPixelsWhereTheyStand`
- **BRIDGE-THREAD-044** — `Revert` shall cancel, write identity transforms and the control's own opacity to the composition visual, reset the `CenterPoint`, release the opacity and brush holds, so the control's own opacity and brushes are drawn, and leave every mirror at 0.
  - Tests: `CompositorAnimationTests.RevertPutsTheControlBackAsItWas`, `CompositorAnimationTests.RevertLeavesEveryMirrorAtZeroRatherThanBeforeItsDelay`, `CompositorAnimationTests.RevertDrawsTheControlsOwnBrushAgain`
- **BRIDGE-THREAD-078** — When an animation is reverted after another took over some of its composition properties, `Revert` shall leave those properties to the other animation, and the `CenterPoint` too while another drives the visual's `Scale` or `RotationAngle`.
  - Tests: `CompositorRegistryTests.RevertingAnAnimationLeavesThePropertiesAnotherHasTakenOver`
- **BRIDGE-THREAD-045** — The compositor animation shall register with `Engine.Current.CurrentScope` when there is one, so reverting the scope reverts it.
  - Tests: `CompositorPageTests.ThePageRunsAndRevertsEverythingOnDetach`, `CompositorPageTests.TheBrushLaneRunsOnTheCompositorAndShowsEachSwatchsOwnBrushOnDetach`
- **BRIDGE-THREAD-060** — Once reverted, or once the `Presence` ghost it played on is dismissed, a `CompositorAnimation` and its mirror animations shall count as released to the scope they registered with (CORE-SCOPE); driving its visuals again after that shall make it live again and return it to a scope that pruned it (CORE-SCOPE-052).
  - Tests: `ScopePruningTests.RevertedBridgeRevertiblesArePrunedFromTheirScope`, `ScopePruningTests.TextSwapsWithPresenceInsideAScopeStayBounded`, `ScopePruningTests.ABridgeRevertibleRevivedAfterAPruneIsRevertedByItsScope`
- **BRIDGE-THREAD-057** — When a compositor animation with `Reversed` completes, the visual shall rest on the animation's start values until it is reverted.
  - Tests: `CompositorPlaybackTests.AReversedRunRestsOnItsStartValuesUntilReverted`, `PageTransitionTests.GoingBackWithTheForwardPairNeverBlinksTheIncomingPage`

### Ownership of composition properties

- **BRIDGE-THREAD-046** — When a compositor animation or layout transition starts on a composition property of a visual another compositor animation drives, each brush property counting as a property of its own, the earlier one shall release that property (for a brush property, its hold and every animation on its composition brush), and an animation left with no running track shall cancel with `Then` unresolved.
  - Tests: `CompositorRegistryTests.ASecondAnimationOnOnePropertyCancelsTheFirst`, `CompositorRegistryTests.ALayoutTransitionTakesTheTranslationFromACompositorAnimation`, `CompositorRegistryTests.ASecondAnimationOnABrushTakesItOverFromWhereTheFirstsMirrorStands`
- **BRIDGE-THREAD-047** — Compositor animations on different composition properties of one control, two brush properties or a brush property and a transform included, shall run side by side.
  - Tests: `CompositorRegistryTests.AnimationsOnDifferentPropertiesOfOneControlCoexist`, `CompositorRegistryTests.ABrushAndATranslationOnOneControlRunSideBySide`, `CompositorRegistryTests.TwoBrushPropertiesOfOneControlRunSideBySide`
- **BRIDGE-THREAD-048** — `Presto.Remove(control)` shall cancel every compositor animation on the control or `GlyphPiece`, and `Presto.Remove(control, property)` only the track the property feeds, a brush property resolving per target by key, name or encoded name and releasing its hold, so the control's own brush is drawn.
  - Tests: `CompositorRegistryTests.RemoveCancelsACompositorAnimation`, `CompositorRegistryTests.RemovingOnePropertyLeavesTheOtherRunning`, `CompositorRegistryTests.RemovingABrushPropertyCancelsOnlyItsTrack`, `GlyphThreadTests.RemovingPiecesOrAMemberStopsTheirTracksWhereTheyAre`
- **BRIDGE-THREAD-049** — In a Debug build, starting a transform track on a visual whose transform shorthands are animating, or a shorthand on a visual a compositor transform track drives, shall log one Avalonia `Animations` warning. An element's own `Presence` arrivals and exits, `Animate` triggers and `Motion` states shall log none among themselves or beside a layout transition, whichever starts first.
  - Tests: `CompositorRegistryTests.MixingAShorthandAndACompositorAnimationWarnsOnceEitherWayRound`, `CompositorRegistryTests.MixingAShorthandAndALayoutTransitionWarnsOnceHoweverOftenLayoutMoves`, `MotionPresenceTests.AHoverDuringTheEntranceDrawsOneScaleAndLeavesTheRestToTheArrival`, `MotionPresenceTests.AHoverDuringAUIThreadEntranceDrawsWhatTheUIThreadDraws`, `MotionPresenceTests.AHoverOnTheUIThreadTakesTheCompositorEntranceAlong`, `MotionPresenceTests.ARebuildThatSendsAHeldStateToTheUIThreadTakesTheArrivalAlong`, `MotionPresenceTests.AnElementsOwnMotionBesideALayoutMoveLogsNoMix`, `TriggerThreadTests.ATapOnACardMovedByLiftPulsesWithItOnTheUIThreadAndTheNextOneAloneDoesNot`, `TriggerThreadTests.AChangeDuringAnEntranceSharesTheUIThreadWithIt`

### Sharing a thread and moving between threads

- **BRIDGE-THREAD-080** — Two animations of an element shall combine when both animate transform shorthands (those only the UI thread carries included), both animate `Opacity`, or both animate the same brush property, whichever way each names it and keyframes included. No others shall, such as a shadow, a blur, a clip or a `Width` beside a transform.
  - Tests: `ThreadMoveTests.AnimationsCombineWhenBothMoveATransformOrWriteOneOpacityOrBrush`
- **BRIDGE-THREAD-086** — Under `PreferCompositor`, an arrival, held exit, trigger or `Motion` state that combines with one playing on the UI thread, or with what one that has ended there holds away from rest, shall play on the UI thread. This is no fallback and shall log no BRIDGE-ATTACH-051 note. Animations of a `GlyphPiece` join one playing there too, whoever starts them (BRIDGE-ANIMATEDTEXT-020).
  - Tests: `MotionPresenceTests.AHoverDuringAUIThreadEntranceDrawsWhatTheUIThreadDraws`, `MotionPresenceTests.AHoverInAndOutDuringAUIThreadEntranceLeavesTheNextOneToTheCompositor`, `MotionPresenceTests.AHoverAndAnEntranceThatCombineStandStillTogetherInAFreeze`, `MotionPresenceTests.AUIThreadArrivalTakesAStateMidwayAlongAndGivesItBack`, `MotionPresenceTests.AnEntranceAndAHoverThatDoNotCombineKeepTheirOwnThreads`, `MotionPresenceTests.AHeldExitRightAfterItsArrivalMovedPlaysOnTheUIThreadAndBack`, `MotionPresenceTests.AHideShownAgainAfterItMovedRestsWhereTheArrivalEnded`, `MotionPresenceTests.AnEntranceHeldByWaitPlaysWithTheUIThreadStateThatHolds`, `PresenceExitOnHideTests.ARowHeldByAUIThreadStateLeavesThereAndTheOthersOnTheCompositor`, `MotionPresenceTests.AHeldExitThatMovedOrFollowsAMovedArrivalStandsStillWithTheStateInAFreeze`, `TriggerThreadTests.ATapOnACardMovedByLiftPulsesWithItOnTheUIThreadAndTheNextOneAloneDoesNot`, `TriggerThreadTests.AChangeDuringAnEntranceSharesTheUIThreadWithIt`, `TriggerThreadTests.AStateJoinsATriggerOnTheUIThreadAndGoesBackWhenItEnds`, `TriggerThreadTests.ATriggerThatDoesNotCombineKeepsItsOwnThread`, `TriggerThreadTests.ATriggerAndWhatItCombinesWithStandStillTogetherInAFreezeWhicheverStartsFirst`, `GlyphRevealThreadTests.ARevealThatStartsBesideAWaveOnTheUIThreadJoinsItWithoutANote`
- **BRIDGE-THREAD-087** — When an arrival, trigger or state starts on the UI thread, a state that ends or holds at the attach included, and combines with an arrival, held exit or trigger on the compositor, running or completed, the latter shall move to the UI thread in the same commit, whole, from where it is drawn, with its time, delay, loop, resolved values and callbacks kept (BRIDGE-THREAD-081), and what combines with it shall move along. What does not combine, the layout transitions and the other elements of a batch shall stay on the compositor. A `GlyphPiece` moves alone, at the first write of any UI-thread animation that combines (BRIDGE-ANIMATEDTEXT-037).
  - Tests: `MotionPresenceTests.AHoverOnTheUIThreadTakesTheCompositorEntranceAlong`, `MotionPresenceTests.AnEntranceAndAHoverThatDoNotCombineKeepTheirOwnThreads`, `MotionPresenceTests.AStateThatHoldsOnTheUIThreadAtTheAttachTakesTheArrivalThereInTheSameTurn`, `MotionPresenceTests.ACompletedArrivalThatRestsAwayFromTheBaseMovesWithAStateItCombinesWith`, `MotionPresenceTests.ACompositorHeldExitJoinsAStateOnTheUIThread`, `MotionPresenceTests.AnArrivalThatMovesTakesTheExitItCombinesWithAlong`, `MotionPresenceTests.ARebuildThatSendsAHeldStateToTheUIThreadTakesTheArrivalAlong`, `MotionPresenceTests.AHoverAndAnEntranceThatCombineStandStillTogetherInAFreeze`, `PresenceExitOnHideTests.ARowHeldByAUIThreadStateLeavesThereAndTheOthersOnTheCompositor`, `MotionPresenceTests.AHeldExitThatMovedOrFollowsAMovedArrivalStandsStillWithTheStateInAFreeze`, `TriggerThreadTests.ATapOnACardMovedByLiftPulsesWithItOnTheUIThreadAndTheNextOneAloneDoesNot`, `TriggerThreadTests.ALoopMovesForAHoverAndReturnsToTheCompositorAfterIt`, `TriggerThreadTests.AChangeDuringAnEntranceSharesTheUIThreadWithIt`, `TriggerThreadTests.ATriggerAndWhatItCombinesWithStandStillTogetherInAFreezeWhicheverStartsFirst`, `GlyphRevealThreadTests.OnlyTheGlyphsAWaveReachesMoveToTheUIThread`
- **BRIDGE-THREAD-088** — A loop that was moved shall return to the compositor, at its phase, when nothing on the UI thread combines with it any more, and the states only it kept there shall return with it. One that started on the UI thread stays there until it plays again. A `GlyphPiece` that has moved stays on the UI thread until its animation ends, is replaced or starts over new pieces (BRIDGE-ANIMATEDTEXT, Edge cases).
  - Tests: `TriggerThreadTests.ALoopMovesForAHoverAndReturnsToTheCompositorAfterIt`, `TriggerThreadTests.ALoopAndAHeldStateThatOnlyATapKeptOnTheUIThreadBothReturn`
- **BRIDGE-THREAD-081** — When a running compositor animation is moved to the UI thread, it shall animate the control's own properties from the same commit on, starting where its mirror stands and drawing what the same animation would have drawn on the UI thread throughout, with its resolved values, delay, loop, direction, speed, ease, paused state and handle kept, no callback fired twice and nothing of it left on the composition visual.
  - Tests: `ThreadMoveTests.AStaggeredArrivalMovesUnseenBeforeItsCommitInItsDelayMidwayAndDone`, `ThreadMoveTests.AnUnseededGatherGoesOnFromTheValuesItDrew`, `ThreadMoveTests.ASpringGoesOnAlongItsCurve`, `ThreadMoveTests.AnAlternatingLoopKeepsItsPhaseAndDirection`, `ThreadMoveTests.ARecolorMovesUnseen`, `ThreadMoveTests.PauseResumeAndReverseWorkAsBeforeAroundTheMove`, `ThreadMoveTests.AnAnimationMovedAfterItCompletedStillReverses`, `ThreadMoveTests.CallbacksFireOnceAcrossTheMove`, `MotionPresenceTests.AHoverAndAnEntranceThatCombineStandStillTogetherInAFreeze`, `ThreadMoveTests.WhatATrackCarriedBesideItsTweensMovesWithIt`
- **BRIDGE-THREAD-082** — When a compositor animation is moved, the properties another compositor animation has taken over shall stay with that one.
  - Tests: `ThreadMoveTests.PropertiesAnotherCompositorAnimationTookOverDoNotMove`
- **BRIDGE-THREAD-083** — While an animation is moved, `Presto.GetAnimations`, `Presto.Remove` and a UI-thread animation with `Composition.Replace` shall reach it as they reach any other of the control, and losing its last property to one of them shall end it with `Then` unresolved.
  - Tests: `ThreadMoveTests.AReplacingUIThreadAnimationTakesOverFromAMovedOne`, `ThreadMoveTests.RemovingTheControlsAnimationsEndsAMovedOne`, `ThreadMoveTests.RevertingAMovedAnimationUncoversTheControlsOwnValues`
- **BRIDGE-THREAD-084** — When a moved animation is reverted, running, canceled or completed, it shall uncover the control's own values, except those of properties a UI-thread animation has replaced.
  - Tests: `ThreadMoveTests.RevertingAMovedAnimationUncoversTheControlsOwnValues`, `ThreadMoveTests.AReplacingUIThreadAnimationTakesOverFromAMovedOne`
- **BRIDGE-THREAD-085** — When a moved animation that has not ended is returned to the compositor, it shall go on there from its current phase, paused if it was, without the properties a UI-thread animation has replaced.
  - Tests: `ThreadMoveTests.AMovedLoopReturnsToTheCompositorAtItsPhase`, `ThreadMoveTests.ALoopReturnsWithoutWhatWasReplaced`

### Reduced motion

- **BRIDGE-THREAD-050** — While `PrestoDefaults.ReduceAll` is set, a compositor animation without a reduced alternative shall land on its end values at once.
  - Tests: `CompositorAnimationTests.ReduceAllLandsACompositorAnimationOnItsEndValuesAtOnce`, `GlyphThreadTests.ReduceAllLandsEveryGlyphAtOnceDespiteItsDelay`
- **BRIDGE-THREAD-051** — While `ReducedMotion` is set, params or a builder with `WhenReduced` shall run their reduced form on the compositor, which `ReduceAll` leaves alone.
  - Tests: `CompositorAnimationTests.ReduceAllLeavesAReducedAlternativeOnTheCompositorAlone`, `CompositorAnimationTests.DictionaryParamsOnTheCompositorPlayTheirReducedForm`
- **BRIDGE-THREAD-061** — A compositor animation shall keep the form it was compiled with when the flags change.
  - Tests: `CompositorAnimationTests.ACompositorLoopKeepsItsFormWhenTheFlagFlips`

### Defaults

- **BRIDGE-THREAD-052** — When `Duration`, `Delay` or `Ease` is not set on `CompositorAnimationParams`, the compositor animation shall use `Engine.Current.Defaults`' value.
  - Tests: `CompositorCompileTests.UnsetDurationDelayAndEaseComeFromTheEngineDefaults`
- **BRIDGE-THREAD-053** — When `Autoplay` is not set on `CompositorAnimationParams`, the compositor animation shall start according to `Engine.Current.Defaults.Autoplay`.
  - Tests: `CompositorAnimationTests.AnUnsetAutoplayFollowsTheEngineDefault`
- **BRIDGE-THREAD-054** — When `PlaybackRate` is not set, `Speed` shall start at the engine's default playback rate (1).
  - Tests: `CompositorAnimationTests.AnUnsetPlaybackRateStartsAtTheDefaultSpeed`
- **BRIDGE-THREAD-055** (inherited) — When the animation has no target, `Speed` shall read 1, `CurrentTime` 0 and `Began` false.
  - Tests: `CompositorAnimationTests.WithoutATargetTheTimingReadsItsRestValues`
- **BRIDGE-THREAD-056** — When `muteCallbacks` is not passed, `Seek` shall fire callbacks.
  - Tests: `CompositorPlaybackTests.SeekFiresCallbacksUnlessMuted`

## Invariants

- At most one owner (compositor animation or layout transition) drives each composition property of a visual, and each brush property of it. On a `GlyphPiece` the UI thread counts as an owner too (BRIDGE-ANIMATEDTEXT-031).
- Exactly one of `ThreadedAnimation.UIThread` and `ThreadedAnimation.Compositor` is non-null.
- The mirror and the render thread start in step after a start, a reattach or any control call, the mirror re-anchored to the commit the render thread times its tracks from (BRIDGE-THREAD-072); the next call samples the mirror again.
- A finished visual track stays on the composition visual holding its last key frame until the animation is canceled, reverted or replaced; a finished brush track does not, its composition brush giving way to the codec's end brush (BRIDGE-THREAD-067).

## Edge cases

- Zero targets: `Completed` is true at once, so `Then` resolves immediately.
- A paused or not yet started animation ignores `Pause`; `Resume` on one that never started starts it.
- A `GlyphPiece` has no render transform, so nothing multiplies there: what starts later takes over what both write (BRIDGE-ANIMATEDTEXT-031).
- A shorthand and a compositor transform on one control multiply on the server (render transform, then composition transform): the compositor track also seeds from the shorthand's value, so the two offsets add.
- `Seek` mutes nothing unless asked; `Restart` always mutes.
- A plain brush name passes `CanAnimateOnCompositor` only once a type registering a brush property of that name has loaded; a target's type always has, so `PreferCompositor` is unaffected.
- While a compositor animation fades a control, `Visual.Opacity` reads the control's own value, and so does everything that reads it (`Presto.Get`, bindings, the snapshot `PrestoAvalonia.AnimateExit` plays on, whichever thread its exit gets, except for what a `Motion` state holds, BRIDGE-PRESENCE-EXIT-030).
- A UI-thread brush tween and a compositor brush animation on one property are unsupported: each holds the property at `Animation` priority, and nothing arbitrates between the two holds.
- A base-value change on a brush property with a `BrushTransition` starts the transition under the hold, and it replaces the composition brush a compositor animation holds there until completion or `Cancel` pushes a brush through the hold (`CompositionBrushSpikeTests.ABaseValueChangeUnderTheHoldStartsABrushTransitionThatReplacesTheHeldBrush`); the property's transitions are not lifted for the run.

## Threading and lifetime

- Every entry point and control call is UI-thread only. The mirror ticks on the engine current at creation; its callbacks and `Then` continuations run there and lag the render thread while the UI thread is blocked, catching up afterwards.
- The mirror targets a scratch object when it is created, so `PrestoAvalonia.WhenDetached` never pauses or reverts a compositor animation, a moved one included.
- Survival of a blocked UI thread holds only where the render loop has its own thread; Browser and headless render on the UI thread (see "Browser's blocked-UI-thread limitation is documented, not worked around"). Freeze-proofing is checked by hand on the sample's Compositor page, whose brush lane runs each brush animation beside its UI-thread twin.
- The Avalonia semantics this rests on (client setter equality guard, a set removing the server animation) are pinned by `InvalidateVisualDoesNotStopACompositorFade`, which must be re-run when `AvaloniaVersion` moves.
- The composition-brush semantics the brush tracks rest on (a composition brush draws on `Background`, `BorderBrush`, `Foreground` and `Fill`; `StopAnimation` freezes it where it stands; `OpacityMask` rejects it with an `InvalidCastException` when the visual syncs; a brush from another compositor throws `InvalidOperationException` when drawn; an `Animation`-priority hold is not replaced by a `BrushTransition`, though a base-value change under the hold starts one that is; a forever animation on a detached brush keeps the compositor clock busy until stopped) are pinned by `CompositionBrushSpikeTests`, which must be re-run when `AvaloniaVersion` moves.

## Reduced motion

- `AnimationParams`/builder paths resolve `WhenReduced` before compiling (BRIDGE-THREAD-051); `CompositorAnimationParams` has no `WhenReduced`, so the direct params path only gets `ReduceAll` (BRIDGE-THREAD-050).

## Allocation

- A compile of exact `Y` and `Rotate` tracks and a sampled `Opacity` one allocates about 23.6 KB, down from 31.3 KB before BRIDGE-THREAD-074 (Release, headless). Its time did not change measurably (about 60 µs): most of it is the mirror's 101 seeks, not the reads.
- Compiling a batch of 40 with sampled `X`, `Y` and `Opacity` tracks under `OutBack` allocates about 0.28 MB in 0.2 ms, down from 1.38 MB in 0.9 ms before BRIDGE-THREAD-079. Whole, with each member's own params, mirror and key frame animations, the 40 arrivals take 1.5 MB, down from 2.6 MB, and the 40 exits with their ghosts 2.3 MB, down from 3.4 MB (Release, headless). A batch of one pays 0.7 KB for its cache, since an arrival cannot know whether more follow.
- Creating and every control call (pause, seek, speed…) allocate: they sample the mirror and build composition animations. Starting a brush run also creates a composition brush and its stops, and completing it the codec's end brush. Between calls the render thread runs Avalonia's key frame animations and the UI thread ticks only the mirror, on the core's allocation-free tick; a brush mirror encodes its brush only when read, so its tick allocates nothing either (`BridgeAllocationTests.ACompositorGradientsMirrorTicksWithoutAllocating`).

- Glyphs share one clock and, when only their delay differs, one set of tracks; BRIDGE-ANIMATEDTEXT has their numbers.
- Moving a running animation with sampled `X`, `Y` and `Opacity` tracks to the UI thread takes about 13 µs and 5.0 KB, and a solid recolor 7 µs and 2.3 KB. Returning a loop recompiles it from its mirror: about 30 µs and 41 KB, and 40 µs and 24 KB (Release, headless, warm). Between moves the mirror ticks as any UI-thread animation does.

## Provenance

- Not CSS: tracks are composition `KeyFrameAnimation`s, and only `X`, `Y`, `Rotate`, `Scale*`, `Opacity` and brush properties (through composition brushes) are carried, because only those have composition counterparts; anything else throws instead of falling back, since a silent fallback would defeat the point of the API. Skew and 3D turns of a control, `OpacityMask`, image, visual and drawing brushes and other properties are UI-thread only.
- Playback control is emulated by recompiling from the mirror, because a composition `KeyFrameAnimation` has no pause, seek, rate or readback; upstream sets `playbackRate` and `currentTime` on live WAAPI animations.
- No `composition` or `persist` parameters: composition is always replace within the compositor registry, and finished tracks always persist.
- No `commitStyles`, `forEach`, `currentTime` setter or exposed `animations`; `Seek` replaces the setter.
- `OnComplete` receives the last-finishing target's mirror `Timer`, not the animation; `Then`'s callback receives the animation.
- Exact single-segment tracks use `PrestoEasing` instead of a sampled `linear()`; everything else samples 100 points per iteration, the count upstream's `easingToLinear` uses.
- `AnimationThread`, `ThreadedAnimation` and `CanAnimateOnCompositor` have no upstream counterpart: a browser picks the thread for WAAPI itself, while here the caller chooses (see "The thread is an argument on bridge entry points").

## Decisions

- **Compositor animations are a reduced, separate type.** Like upstream's `waapi.animate`, they have their own registry and carry only `X`, `Y`, `Rotate`, `Scale*`, `Opacity` and brush properties, and they compile by sampling a paused mirror Presto `Animation` on a scratch object (100 samples per iteration), a single two-value tween compiling exactly through `PrestoEasing`; `RotationAngle` is radians on the wire and degrees at the API. Reason: the mirror's `Seek` is Presto's own timing math, so keyframes, eases, modifiers, springs and staggers come for free and the render thread plays what the UI thread would; 100 samples are enough linear segments that a sampled ease reads as its curve; brushes became carried once Avalonia 12.2 added composition brushes, before which a background color could only be a child visual drawn above the control's content. Rejected: keeping every animation on the UI thread (the earlier position, replaced once a busy indicator had to survive a blocked UI thread); writing composition properties directly while keeping Presto's clock, because per-frame sync overwrites them on a managed visual.
- **Unsupported properties throw rather than fall back.** A property or setting with no composition counterpart throws `NotSupportedException` from `AnimateOnCompositor`, including a builder setting it cannot honor and a bridge-only one such as `WhenDetached`. Which settings pass is a whitelist of what `CompositorAnimationParams` carries: everything else must be at its default, checked by record equality, so a setting added later, or one on a subclass of `AnimationParams`, is rejected (as `A setting`) until it is carried. Reason: a silent UI-thread fallback, or a silently dropped setting, would defeat the point of the API, and a fixed list of unsupported settings had already let `WhenDetached` through. Rejected: silent fallback and silent dropping; fallback is opt-in through `PreferCompositor` instead.
- **Only pure eases cross to the render thread.** A spring compiles through its pure solver, never `Spring.Ease`. Reason: the render thread calls the ease per frame, and `Spring.Ease` mutates its completion state as it is sampled.
- **A compositor animation starts at the commit that carries it.** Just before that commit (`Compositor.RequestCompositionUpdate`), the mirror is re-anchored to the position its tracks were compiled from, seeking back with callbacks muted if an engine tick moved it on. Reason: Avalonia times a key frame animation from the batch's `CommittedAt`, not from `StartAnimation`, so the mirror ran ahead of what was drawn by the rest of the frame (measured at 170–210 ms on the gallery's Compositor page at launch), firing `OnComplete` and `Then` early, cutting the end off brush and opacity runs when completion pushed their end values, and jumping the render thread forward at the next control call; starting at the commit also draws the whole animation after a slow first frame, as a browser's WAAPI animation resolves its start time when it is ready. A UI-thread animation created in the same call still starts at creation, so it leads by that frame's length. A layout transition's mirror is anchored the same way (BRIDGE-LAYOUT-050). Rejected: compiling from where the mirror stands at the commit, which aligns with the UI thread but skips the slow first frame on the render thread too and compiles every start twice.
- **Delay holds the from value.** `Delay` maps to the track delay with the initial value set before it. Reason: a UI-thread animation renders its `from` value at creation, so the compositor form looks the same through the delay.
- **The scratch resolves through its own member table.** The mirror's seven properties resolve through the scratch's core member table (CORE-TARGETS), where `Rotate` is an accessor that reads back in degrees and converts an angle unit as the control's own rotation does (BRIDGE-THREAD-013); no adapter is registered for it. Reason: the reflected path loses the scratch's members under NativeAOT, and a registered adapter was asked on every resolution of every target. Rejected: keeping `CompositorScratch.Adapter` for `Rotate` alone.
- **Reversal is compiled into the key frames.** A reversed run compiles its key frames mirrored in time, eases inverted, and plays them `Normal` (`Alternate` when it alternates forever or over an odd number of iterations), its delay holding the forward end it starts on. Reason: Avalonia's key frame instance returns the last frame once a run ends, in any direction, and the first during a delay, so `PlaybackDirection.Reverse` ended on the forward end values. Rejected: writing the end value from the mirror on completion, which lands up to a frame late and would still flash.
- **The pivot follows `RenderTransformOrigin`.** The `CenterPoint` is an expression built from the origin at compile time: a relative origin scales with the control's size, an absolute one is constant, and an origin change restarts it. Reason: a fixed center (the earlier `Size * 0.5`) made a bottom-origin ball squash about its middle while UI-thread shorthands honor the origin; an expression keeps a relative origin correct across resizes, and keeping the absolute origin an expression lets start, restart and stop share one `CenterPoint` animation.
- **Opacity is held and playback is emulated by recompiling.** `Visual.Opacity` is held by an `Animation`-priority binding for the life of a compositor opacity track; `Pause`, `Resume`, `Seek`, `Reverse` and speed stop and recompile from the mirror's position (rotating the cycle for infinite loops), and the mirror supplies time, progress, callbacks and `Then`, up to one frame apart from the render thread. `Cancel` releases the hold, as `Revert` and a hand-over do, so the control's own opacity applies again: the frozen pixels stay until it differs from the last value the hold pushed, and a later local write is drawn. Reason: the server animation dies the moment `Visual.Opacity` changes, and `KeyFrameAnimation` has no pause, seek, rate, completion event or readback; a hold kept after `Cancel` had no owner left to release it, so `Visual.Opacity` reported a stale value and masked local writes. The skew between a call and its commit, once visible, is removed by "A compositor animation starts at the commit that carries it". Rejected: compensating it through `CompositionBatch.Processed`, which completes after the render thread has already timed the tracks.
- **One owner per composition property.** Compositor animations register per (visual, composition property) with replace semantics, as `waapi/composition.js` does, `Presto.Remove(control)` reaches them, and layout transitions share the registry. Mixing a UI-thread transform shorthand and a compositor animation on one control is unsupported and only gets a Debug warning. An element's own arrivals, exits, triggers and states do not mix: on the compositor the later one takes the properties over in the registry, and when one of them plays on the UI thread, those that combine with it play there too, joining it as they start (BRIDGE-THREAD-086) or moving as it starts (BRIDGE-THREAD-087). Reason: the two compose multiplicatively on the server, and additive composition and per-frame callbacks do not exist there.
- **Each brush property is an owner slot of its own.** The registry keys a brush by (visual, `AvaloniaProperty`), so `Background` and `BorderBrush` are independent while a second animation on `Background` takes it over, starting from the first's mirror brush; releasing one brush leaves the target's other tracks running. `Presto.Remove(control, "Background")` releases the brush's hold, drawing the control's own brush, rather than freezing it as a transform freezes. Reason: each brush property gets its own composition brush and hold, so nothing is shared between them that one kind slot would protect; and a frozen brush needs a hold someone keeps, so a removal that kept the claim would leave the property held with nothing able to remove it again. Rejected: one `Brush` slot per visual, under which animating `BorderBrush` canceled a running `Background`.
- **The thread is an argument on bridge entry points.** `AnimationThread { UIThread, Compositor, PreferCompositor }` is taken by `PrestoAvalonia.Animate` and `control.Animate`, which return a `ThreadedAnimation`; `PreferCompositor` falls back, all targets together, when `CanAnimateOnCompositor` fails or a target is not a `Visual`, and `Compositor` throws as `AnimateOnCompositor` does. XAML supplies the argument through a bridge attached property: the `Animate` triggers, `Presence` arrivals and exits, `AnimateExit` and `Motion` states read the inherited `PrestoAvalonia.Thread` from their element (see "XAML reads the thread from an inherited property"), while `PrestoPageTransition.Thread` and the `Thread` of `LottieView.Playback` (LOTTIE-PLAYBACK) are settings of their own, which default to `PreferCompositor`. Reason: the core stays Avalonia-free, `Presto.Animate` could not honor a setting it cannot act on, and one handle holds one animation, so mixed targets cannot split across threads. `CanAnimateOnCompositor` stays target-agnostic, since it answers for the params alone, so a brush key passes when some registered brush property carries its name; `PreferCompositor` also checks each target, falling back when a brush key is not a brush property of the target or its current brush does not decode, since only a target knows its property and its start. Rejected: a setting on the params or the builder.
- **XAML reads the thread from an inherited property.** `PrestoAvalonia.Thread` is read when a trigger, arrival or exit plays and passed on as the thread argument, so the core and the params stay thread-free, a change takes effect at the next play, and a running animation keeps its thread. An element's `Motion` states share one thread, so they read it when their list is built and on attach (BRIDGE-MOTION). It sits on `PrestoAvalonia`, beside the argument it feeds, because `Animate`, `Presence` and `Motion` all read it. Reason: one trigger has one target, so the mixed-target objection does not apply, and one setter on a list, a page or a `Window` covers everything under it. Two apps had written their own workaround for the missing spelling (Tempo's backdrop drift and an outside app's splash pulse and item entrances). Rejected: a second set of compositor trigger properties, which doubles each one and has no answer for `Presence`; `Animate.Thread`, which `Presence` would seem to borrow.
- **`PrestoAvalonia.Thread` defaults to `UIThread`.** An app opts in with one setter on its `Window`. The fallback check is not the reason, at 1.6 µs and 656 B per start. Measured per start (headless, Release, one warm target, without the render thread's own work):

  | Start | exact tracks (`Y`, `Opacity`) | with a sampled track (`X`, `Y`, `Opacity`, `OutBack`) |
  |---|---:|---:|
  | `UIThread` | 12 µs, 5.6 KB | 15 µs, 6.6 KB |
  | `Compositor` | 19 µs, 9.2 KB | 88 µs, 63 KB |
  | `PreferCompositor` | 20 µs, 10 KB | 97 µs, 63 KB |

  Reason: a sampled start costs about six times a UI-thread one, which a long list multiplies; reads of a control's transform and opacity stop matching the screen; a UI-thread shorthand and a compositor transform on one element multiply; Browser gains nothing; and existing apps would change behavior on upgrade. Three trial runs of the gallery's tests bore this out, every page run passing in each:

  | Trial | failed | mixing warnings (BRIDGE-THREAD-049) | fallbacks |
  |---|---:|---:|---:|
  | default flipped, states and exits on the UI thread | 23 of 894 | 330 | 180 |
  | `PreferCompositor` on each test window, states and exits following it (BRIDGE-MOTION-071) | 50 of 914 | 321 | 785 |
  | the same, with what combines sharing a thread (BRIDGE-THREAD-086, -087) | 59 of 928 | 312 | 833 |

  Of the second trial's 50 failures, 45 read `GetAnimations`, a transform or an opacity that no longer reports the motion, 2 expect the Compositor page's UI-thread lanes, which inherited the setter, and 3 click within the first frame of a press state's `Scale`, which the tests' frozen clock draws at 0 (Avalonia divides 0 by 0 for a key frame at 0 evaluated at its start). Of its 321 warnings, 312 are the Board page's cards, whose `Draggable` writes `X` and `Y` as it reverts over a layout transition; they are logged without the setter too, so the first trial's count blamed hover motion for too much. The other 9 were Storefront cards whose `Recipes.Lift` and `Recipes.Glow` shadows keep their states on the UI thread during a compositor entrance; in the third trial, where the entrance joins them, they are gone and only the Board's 312 are left. The third fails the same 50 tests and 9 written since, on the Lifecycle page's card, which read an opacity or a background that no longer reports the motion. Of the second's fallbacks, counted before they are noted once, 435 are state lists built, 308 for a shadow, and 155 the mask shimmer.

  Rejected: defaulting to `PreferCompositor`.
- **A fallback from XAML is noted in Debug builds.** Under `PreferCompositor` a trigger, arrival, exit or `Motion` state list that plays on the UI thread logs one `Animations` warning per builder and reason. Reason: XAML has no `ThreadedAnimation` to ask, so an app could not learn that its render-thread animation is not one; a list sharing a builder logs once. Split text, which always plays on the UI thread, is not a fallback. Rejected: a Release log, noise for an app that expects the fallback; a CORE-DIAGNOSTICS counter, which the core cannot attribute to a thread.
- **Warm-up takes a visual and is never automatic.** `WarmUpCompositor(visual)` uses the visual's compositor and waits for its attach. Reason: the first compositor animation of a process pays 15–21 ms of first-use work (Release, JIT, headless; about 2 ms after a warm-up, which itself takes about 37 ms with brushes included), and only the app knows when that is cheap, such as behind its splash. Rejected: an opt-in on `UsePresto` that runs at the first window, which adds the cost to the very frame an app wants fast; a `TopLevel` parameter, which any visual of the window replaces.
- **The mirror still seeks every sample.** A compile with one sampled track renders the exact tweens at all 100 points although only their ends are read. Reason: skipping them would change how the core's `Seek` renders, for tens of microseconds per start. Rejected for now: a seek that renders chosen tweens only.
- **The opacity hold writes the composition value first.** Starting an opacity track writes `Visual.Opacity` to the composition visual before starting the animation. Reason: Avalonia syncs opacity on the next dirty pass and a changed value removes the running animation, so a fade started in the attach of a control with an opacity of its own, or just after a `Presence` hold at 0, drew no fade.
- **The render thread is named after the compositor.** The API says `Compositor` (`AnimateOnCompositor`, `CompositorAnimation`, `AnimationThread.Compositor`, `Thread="PreferCompositor"` in XAML) and `ThreadedAnimation.OnCompositor` reports the thread obtained. Reason: consistency with the existing compositor types, so that "render thread" in prose only ever means where frames are drawn; "Prefer" signals that fallback is expected, not an error.
- **Browser's blocked-UI-thread limitation is documented, not worked around.** Browser runs compositor animations but its render loop is on the UI thread, so they stop with it; nothing is built for that. The Avalonia internals the compositor path rests on (client setter equality guard, a set removing the running server animation, `Offset + Translation` composition) are pinned by `CompositorAnimationTests.InvalidateVisualDoesNotStopACompositorFade`, which is re-run on every `AvaloniaVersion` bump. Reason: single-threaded WebAssembly has no separate render thread, and the internals are not public contract.
- **Finite expanded compositor loops are unrolled into one sampled track.** A finite alternating loop with a `LoopDelay` samples the mirror over its whole duration (loop delays and reversal included) into one track played once; `Forever` keeps the forward-and-back cycle. Reason: `KeyFrameAnimation` has no loop delay and cannot play half a cycle, so ⌈n/2⌉ cycles played an extra iteration on odd counts and an invisible trailing hold on even ones, while one track over the mirror's exact duration ends where the mirror ends. Rejected: falling back to the UI thread (loses render-thread smoothness for a common case), and stopping at the mirror's end (lands mid-cycle and flashes, as "Reversal is compiled into the key frames" found). Cost: samples are capped at 1000, so a large count loses per-iteration easing precision. A non-alternating finite loop keeps its cycles and their trailing hold, since every cycle ends on the end value the mirror ends on, so the hold is invisible and its exact two-key-frame compile is kept.
- **A batch shares tracks through a cache that lives as long as the batch.** Its key is the builder instance, the property values, the starting transform and opacity, and the timing without the delay; an arrival batch's cache closes with the batch, an exit batch's with the job that starts it, and a lone exit, a held hide and `AnimateExit` have none. Values are compared as they were given, so numbers and strings agree by value, and keyframes and per-property settings only as the same instance. Reason: there is no lifetime to manage, and a builder changed between two members cannot hit stale tracks. Rejected: a cache on the builder, which would need invalidating at every change to it, to the defaults or to the engine's speed; a static cache.
- **Unset settings follow the engine defaults.** Without `Duration`, `Delay`, `Ease`, `Autoplay` or `PlaybackRate`, a compositor animation takes them from `Engine.Current.Defaults`, and `Seek` without `muteCallbacks` fires callbacks (BRIDGE-THREAD-052 to 054, 056). Reason: the same params then time and start alike on either thread, so `PreferCompositor`'s fallback changes only where the animation runs, and `Seek` behaves as `Timer.Seek` does (CORE-TIMER).
- **Render-thread work is a separate API named "Compositor", and a scene owns its engine.** See BRIDGE-SCENES.
- **The brush mirror is the UI-thread codec.** The scratch gets one brush member per animated brush property, keyed by its encoded name so `Background` and `BorderBrush` never collide, tweened through the registered brush codec and read back from the tween's numbers; a brush run never shares tracks between targets. Reason: reconciliation, color space and hue rule then come from BRIDGE-CODECS unchanged, so the render thread draws what the UI thread would; reading the numbers rather than the encoded brush keeps a gradient eased to a solid a gradient to its last sample; brush starts vary per target and are not numbers a seed key can compare. The mirror encodes its brush only when something reads it (`Get`, `Cancel`, a takeover, a page transition's fallback), except on a tween's end frame, which encodes at once because a keyframe rewind resets an ended tween's time without rendering. Reason: the render thread draws the brush and sampling reads the numbers, so encoding every tick and every sample was unread work, measured at about half of a five-stop gradient's recompile and tick. Rejected: re-deriving reconciliation in the compiler.
- **The drawn kind is fixed for the whole run.** A solid-to-gradient run draws a gradient from the first frame; a gradient-to-solid run draws the gradient, its stops easing to the color, then the completion writes the `SolidColorBrush`, as BRIDGE-CODECS-015 does on the UI thread. Keyframes that would draw different kinds or stop counts are rejected (BRIDGE-THREAD-065). Reason: a composition brush cannot change kind, and the stop list itself is not animatable, so the stop count is fixed at the reconciled union when the run starts.
- **Colors are always sampled.** Avalonia's composition color interpolator lerps straight-alpha bytes in sRGB, while Presto interpolates with premultiplied alpha and optionally in another color space with a hue rule (CORE-COLORS, `Tints.Recolor`). Reason: a two-key-frame color track would draw a different midpoint than the same animation on the UI thread. 100 segments keep the difference below a byte.
- **A brush animation creates its own composition brush.** Each animated brush property gets one composition brush the bridge creates, held on the property at `Animation` priority as opacity is (BRIDGE-THREAD-028), its spread method and brush transforms set once from the end value; a composition brush the app assigned is decoded like any `ISolidColorBrush` or `IGradientBrush` and never animated in place. Reason: the brush codecs never modify the brush they start from (BRIDGE-CODECS-007, 016), an app brush may be shared between controls, and a `BrushTransition` does not replace a brush held at `Animation` priority unless a base-value change under the hold starts one (see Edge cases, `CompositionBrushSpikeTests`). Rejected: animating an app-supplied `CompositionBrush` in place.
- **Completion replaces the composition brush, and a detached target stops ticking.** On completion the hold takes the brush codec's end brush and every animation started on the composition brush and its stops stops; on detach they stop too, the mirror keeping its time, and attaching recompiles them from the mirror. A later playback call draws the composition brush again. Reason: composition brushes are activated when created and never deactivated, so a running animation keeps the compositor clock busy even when nothing displays the brush (`CompositionBrushSpikeTests`), and a looping recolor on a page navigated away would keep the render loop awake; the end brush is also what the property should report once it is done.
- **The brush belongs to the visual's compositor.** The composition brush is created from `ElementComposition.GetElementVisual(target).Compositor`, and a target whose tracks recompile under another compositor gets a new one. Reason: since Avalonia 12.2 a brush drawn on a foreign compositor throws `InvalidOperationException` (`CompositionBrushSpikeTests`).
- **Cancel holds the mirror's brush.** `Cancel` pushes the brush codec's encoding of where the mirror stands through the brush hold and stops the composition brush, keeping the hold and the property's registry claim until a revert, a takeover or `Presto.Remove` releases them. Reason: releasing on cancel, as the opacity hold does, would draw the control's own brush at once, because a brush differs where an equal opacity would not; an ordinary brush keeps the pixels where they stand with nothing left ticking on the compositor, as a canceled UI-thread brush tween keeps its hold until revert; and keeping the claim leaves the hold an owner to release it, which "Opacity is held and playback is emulated by recompiling" found missing for opacity. Rejected: releasing the hold on cancel, and leaving the frozen composition brush held, whose client values are its start rather than what is drawn.
- **Get reads the mirror for a brush property.** While a compositor animation holds a brush property, the bridge's property accessor reads it from that animation's mirror: the brush codec's encoding of its current value. Reason: a composition brush's client values are the ones last set, not what the render thread draws, so `Presto.Get`, and a UI-thread tween starting on the property, would otherwise read a stale start; only brush-typed properties consult the registry, so every other read stays as it was. Rejected: returning the composition brush, which is what `GetValue` holds.
- **`OpacityMask` stays UI-thread.** Every spelling of it fails `CanAnimateOnCompositor` with the key as the reason (any owner's `OpacityMask`, since `DrawingGroup` registers a brush property of that name too), `PreferCompositor` falls back for it, and `AnimateOnCompositor` throws for it. Reason: Avalonia converts an opacity mask to an immutable brush (`BrushExtensions.ToImmutable`), which a composition brush is not (`CompositionBrushSpikeTests`), so `Loading.Shimmer` and the mask recipes stay on the UI thread.
- **Undecodable brushes and brush transforms stay out.** An image, visual or drawing brush is rejected with the property as the reason, as an undecodable value is on the UI thread. `Transform` and `RelativeTransform` follow the codec (BRIDGE-CODECS-018). Reason: Avalonia has no composition tile brush, and brush transforms are not `Animated` in the composition schema.

- **Only what combines shares a thread.** Two animations combine when both move a transform, or both write the opacity or the same brush property (BRIDGE-THREAD-080). Reason: what goes wrong on two clocks is two transforms multiplying, or two writers of one property; a color and a position each stay right on a clock of their own. Rejected: every animation of the element, which would put Tempo's all-day backdrop drift on the UI thread after one mode change.
- **The thread is settled when two animations meet, not when the element attaches.** Reason: most cards have both an entrance and a `Recipes.Lift`, and deciding up front would take every such entrance off the render thread, which is what the setting is for; and a blocked UI thread cannot start a hover, so the switch never costs smoothness during a freeze. Rejected: one thread per element, picked at the attach.
- **The UI thread wins.** When two animations combine and one has to play on the UI thread, the other plays there too. Reason: the UI thread carries every property, and an element that stands still whole beats one that moves wrongly.
- **A moved entrance stays on the UI thread until it ends; a moved loop returns.** Reason: an entrance has little left to play, so a return would cost more than it saves, while a loop such as `Recipes.Breathe` would otherwise stay on the UI thread for as long as the element lives after one hover.
- **Elements are not grouped.** A list row, a child or a sibling may play on another thread than its neighbor. Reason: grouping a batch, a panel or a state's followers would let one element take all of them off the render thread, and a batch does not know its later members when the first one starts. `Thread="UIThread"` on the list or the panel keeps it together.
- **Layout moves stay on the compositor.** Reason: they have no UI-thread form, and their offset adds to a state's rather than scaling it, so nothing lands in the wrong place. A row whose entrance plays on the UI thread can still stand still in a freeze while its siblings slide, under the default `Thread` too.
- **The mixing warning knows an element's own motion by its lifetime.** Arrivals, exits, triggers and states play with one shared `WhenDetached.Continue` instance, on the compositor too, where it says nothing else; a trigger whose builder sets a `WhenDetached` keeps that and counts as started through code. Reason: only a pair with an animation started through code can mix, and the side that starts second has to tell what is already running, in Debug builds alone. Rejected: the diagnostics origin, which is recorded only while diagnostics are on.
- **One builder is never split.** `Recipes.Lift` keeps its shadow and its transform on the UI thread. Reason: a split builder has two clocks, so the shadow would lag the lift whenever the UI thread is busy. Rejected: a compositor `Lift` with a UI-thread shadow.
- **Glyphs join as one part of the animation.** A `CompositorAnimation` is made of parts that keep time together, one per visual and one for all its glyphs, words and lines, whose clock stands in for the mirror a visual gets. Reason: the handle, its callbacks, `Then` and scope then work for both and for a mix of them, while glyphs share what a visual keeps for itself. Rejected: a handle type of its own, which `ThreadedAnimation` and every holder would have to tell apart.
- **A moved animation goes on from its mirror's resolved values, not from its builder.** The mirror itself goes on: its tweens are pointed from the scratch at the control's own accessors, composed beside the control's other UI-thread tweens and rendered at once, and the tracks leave the composition visual in the same turn. The `CompositorAnimation` stays the handle. A return points them at a fresh scratch and recompiles (BRIDGE-THREAD-035). Reason: `Recipes.Gather` and any function value may draw at random, so resolving the builder again would send the element somewhere else; the mirror already holds the time, loop, ease, callbacks and paused state, so nothing is copied and `OnBegin` cannot fire twice; and with one handle, whoever waits on `Then` or keeps the animation to revert it needs no exchange. Rejected: writing the scratch through to the control as it renders, under which `Presto.GetAnimations`, `Presto.Remove` and `Composition.Replace` would not see the animation; a new UI-thread `Animation` built from the resolved values, which has to carry over position, direction and callbacks, and leaves holders with a dead handle.

## Non-goals

- Timelines on the compositor; per-frame callbacks; additive composition; reading live server values back (`Get` returns the UI-side value).
- A thread mode for recipes: they are builders and take the thread of whatever plays them.
- Thousands of controls: each gets its own mirror and composition animations. Glyphs of an `AnimatedText` do not (BRIDGE-ANIMATEDTEXT).

## Open items

- BRIDGE-THREAD-069 (compositor affinity) is manual only: headless hosts one compositor, and the by-hand check has not been done.
- Before its first start (`Autoplay` false, or a target not yet in the visual tree), a compositor animation reads as finished: sampling leaves each mirror at its end until `Start` resets it, so `Completed` and `Began` are true, `Progress` is 1, `CurrentTime` is the duration, and `Then` resolves at once, though nothing has played (BRIDGE-THREAD-030, 031, 040, 042, 053).
