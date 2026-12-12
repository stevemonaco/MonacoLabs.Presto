# Fix state, input, and rendering correctness defects

## Why

A codebase review uncovered concrete state-corruption, input-handling, and rendering defects across all four packages that break real user interactions:
- `Scope._once` is set to `true` by `AddOnce`/`KeepTime` and never restored, silently leaking animations created afterwards across `Refresh()`.
- `Transformable` records an uncaptured press at rest and never removes it if the pointer releases elsewhere, permanently locking out mouse panning and causing phantom touch pinches; `Draggable` aborts active drags on a second finger lift and grabs right/middle clicks.
- `LottieVisualHandler` skips `Invalidate()` on the final frame of non-looping render-thread playback and leaves a dangling disposed `_layerPaint` on detach.
- `FilteredImage` aborts transitions on the first frame where `TransitionProgress >= 1`, breaking spring/overshoot and looping transitions.
- `DrawAccessor` passes negative dash/gap values to Skia on reversed slices (`"1 0"`) or spring overshoot, causing Skia to disable dashing and flash the full contour solid.
- `PrestoDevTools` leaks `s_openCount` if a window closes while the overlay is open, leaving diagnostics enabled and preventing engine thaw/speed restoration; `RootInspector` and `ScrubTrack` also have null/divide-by-zero crashes.
- `Follow`, `Selection`, and `Ripple` can run before `PrestoAvalonia.EnsureInitialized()`, violating the optional-`UsePresto()` guarantee and throwing `KeyNotFoundException` on Avalonia codecs.
- Several core/bridge helpers have sharp edge-case crashes (`Composer` comparing `Parent.Id` strings and passing `TweenLink.Parent` to additive lists, `BrushCodec` 0-stop/non-decodable crash, `Sheet` empty `_stops`, `ScrollContainer` stuck `PointerDown` and collection-modified crash, `CompanionProperties` name collisions, `Tilt` zero-bounds `NaN`, `PrestoColor`/`ValueParser` regex and hue-wrapping bugs, `EaseParser.TryParse` throwing `ArgumentException`, `ObjectTargetAdapter.MemberAccessor.Of` casting crash for `long`/`short`/`byte`/`decimal`).

## What

1. **Core state, composition, parsing, and target fixes:**
   - `Scope`: save and restore `_once` in `AddOnce`/`KeepTime` (`try/finally`) and ensure `Refresh()` runs with `_once = false` and `KeepTime` calls `Reuse()` and runs inside `Execute(...)`.
   - `Composer`: compare `tween.Parent != prevParent` (reference equality, not `Id` strings) in `ComposeReplacedTween`; pass `TweenLink.Additive` when adding `lookupTween` to `additiveSiblings`.
   - `PrestoColor` & `ValueParser`: escape `\.` in `HslExec`/`HslaExec`, anchor RGB/HSL regexes and tighten `ValueParser.IsColor`, normalize HSL hue modulo `1.0`, make `rgb`/`hsl` prefix checks case-insensitive, and restrict `DecomposeString`'s relative-operator check to `+`/`-`/`*`.
   - `EaseParser.TryParse`: catch `ArgumentException` (including `ArgumentOutOfRangeException`) as well as `FormatException`.
   - `ObjectTargetAdapter.MemberAccessor.Of<TTarget, TValue>`: support `long`, `short`, `byte`, and `decimal` in `setNumber` (matching `IsNumeric`), and ignore `readonly` fields in `Create`.
2. **Rendering & media correctness fixes:**
   - `LottieVisualHandler`: always `Invalidate()` after `onFrame()` ticks in `OnAnimationFrameUpdate` before returning on `_onFrame is null`, so the final frame of non-looping playback draws; set `_layerPaint = null` (and clear `_scene`) in `Detach()`. Validate `Width > 0`, `Height > 0`, and `OutPoint >= InPoint` in `LottieComposition`.
   - `FilteredImage`: tear down `_outgoing`/`_snapshot`/`_transition` on transition animation completion/revert/cancel rather than `TransitionProgress >= 1`; call `Release()` directly in `OnDetachedFromVisualTree`.
   - `DrawAccessor`: normalize reversed `start > end` ranges or clamp `dash` and `gap` to `>= 0` before writing `Shape.StrokeDashArray`, so Skia never rejects the dash array on `"1 0"` or spring overshoot/undershoot.
   - `BrushCodec`: handle 0-stop gradients and non-decodable endpoints without `ArgumentOutOfRangeException`/`IndexOutOfRangeException`.
   - `Tilt`: guard `bounds.Width <= 0 || bounds.Height <= 0` in `HandleMoved` so zero-sized controls never inject `NaN`.
3. **Input, gesture, scroll, and control fixes:**
   - `Transformable`: do not record a pointer in `_pointers`/`_count` until manipulation actually starts (or capture/track cleanly without leaking uncaptured presses); guard `Enable()` after `Revert()` to re-claim `GestureOwners`.
   - `Draggable`: check `e.Pointer == _pointer` in `HandleReleased` and `HandleCaptureLost`; require left mouse button on `PointerType.Mouse`; wrap `DropZones` cleanup in `try/finally`; guard `RearmLayoutAfter` against unhandled `async void` exceptions.
   - `ScrollContainer`: track pointer press/release per pointer without leaking `PointerDown = true` when a non-capturing press releases outside; iterate snapshots or index-safe loops in `UpdateValues`/`UpdateParallaxes`/`UpdateCues`; guard `-1` in `RemoveValue`.
   - `Sheet`: guard `_stops.Length == 0` in `TakesFromScroller`, `Won`, `HandleMoved`, and `Lift`; reposition flyout when `Anchor` changes while open.
   - `CompanionProperties.For`: include `property.Id` in the registered attached property name to eliminate cross-namespace collisions.
   - Auto-initialization: call `PrestoAvalonia.EnsureInitialized()` in `Follow` / `Follower` / `FollowExtension`, `Selection`, and `Ripple`.
4. **DevTools lifecycle and robustness fixes:**
   - `PrestoDevTools`: hook `TopLevel` close/detach (`Window.Closed` or `DevToolsOverlay.OnDetachedFromVisualTree`) to call `Close(top)`, preventing `s_openCount` leaks.
   - `RootInspector`, `ScrubTrack`, `DevToolsOverlay`: guard `Root is null` in button/key handlers; capture the scrubbed root in `BeginScrub` so `EndScrub` resumes the right root across selection changes; guard `Bounds.Width <= 0` and `cycle <= 0` in `ScrubTrack`; capture the pointer on `_grip` press in `DevToolsOverlay`.

What does not change: existing public APIs (except stricter `LottieComposition` dimension validation), existing ported anime.js timing/composition behavior for valid inputs, and default gesture thresholds.

## Decisions

- **Reference equality for `Composer` animation identity.** Two distinct animations given the same `Id` are separate timelines/animations and must still override looped siblings; `tween.Parent != prevParent` is both faster and exact. Rejected: keeping string `Id` comparison.
- **Unify `DrawAccessor` clamping to non-negative dash/gap.** For `start > end`, swap `(start, end)` (or compute `abs` span from `min(start, end)`) and clamp `dash >= 0`, `gap >= 0` so reversed `"1 0"` draws the full stroke and spring overshoot stays clamped rather than flashing solid. Rejected: letting negative dashes pass to Avalonia.
- **`FilteredImage` cleanup hooks animation completion/cancellation, not `TransitionProgress >= 1`.** A transition built with `Eases.OutBack` or a bouncy `Spring` legitimately crosses `1.0` mid-flight and returns; releasing on `OnComplete` (and on revert/detach) matches how every other transition control cleans up. Rejected: checking `TransitionProgress >= 1` only when ease is monotonic (not inspectable on arbitrary `Ease` delegates).
- **`Transformable` only adds a pointer to `_pointers` when it captures it (or when a second touch arrives to start a pinch).** If a mouse press at rest (`!PanAtRest && Scale <= MinScale`) does not start panning, returning *before* mutating `_pointers`/`_count` keeps mouse state clean. For touch, if a first uncaptured touch stays pending only to detect a second touch, subscribe at the `TopLevel` (or clear on `PointerExited`/new press) so a release outside `_trigger` cannot strand `_count == 1`. Rejected: unconditionally capturing every mouse press at rest (blocks clicks and parent scrolling).
- **`PrestoDevTools` hooks overlay detach to guarantee `Close(top)`.** Calling `Close(top)` from `DevToolsOverlay.OnDetachedFromVisualTree` handles window close, single-view unload, and manual overlay removal uniformly across Desktop, Browser, and mobile without requiring a `Window`-only `Closed` cast. Rejected: `Window.Closed` alone (misses non-window `TopLevel`s).

## Spec changes

- **CORE-SCOPE:** `AddOnce` and `KeepTime` shall restore `_once` on exit and `Refresh` shall register non-once animations into `_revertibles` even after `AddOnce`/`KeepTime` have run.
- **CORE-COMPOSITION:** Looped-sibling override shall distinguish animations by instance identity, not `Timer.Id`.
- **CORE-COLORS / CORE-VALUES / CORE-EASEPARSER / CORE-TARGETS:** Fix `PrestoColor` HSL/RGB regexes, case-insensitivity, and arbitrary-angle hue wrapping; restrict `ValueParser` relative operators to `+`, `-`, `*`; require `EaseParser.TryParse` to return `false` (never throw) for out-of-range ease arguments; support `long`, `short`, `byte`, `decimal` in `MemberAccessor.Of`.
- **LOTTIE-PLAYBACK:** Non-looping render-thread playback shall draw its final frame; `Detach` shall null `_layerPaint`; `LottieComposition` shall reject non-positive `w`/`h` or `op < ip` with `FormatException` (**LOTTIE-PLAYBACK-002**).
- **BRIDGE-IMAGE:** `FilteredImage` source transitions shall release their snapshot on animation completion, cancellation, or detach—never prematurely on a spring/ease overshoot crossing `1.0`.
- **BRIDGE-SHAPES:** `DrawAccessor` shall never write negative dash or gap lengths into `StrokeDashArray` for reversed ranges (`"1 0"`) or overshooting eases.
- **BRIDGE-TRANSFORMABLE / BRIDGE-DRAGGABLE / BRIDGE-SCROLLOBSERVER / BRIDGE-SHEET / BRIDGE-CODECS / BRIDGE-EFFECTS / BRIDGE-FOLLOW / BRIDGE-INIT / BRIDGE-SELECTION / BRIDGE-RIPPLE:** Record the pointer, multi-touch, `PointerDown`, empty `_stops`, `BrushCodec`, `Tilt`, `CompanionProperties`, and auto-`EnsureInitialized` requirements above.
- **DEVTOOLS-OVERLAY:** Closing or detaching a `TopLevel` while DevTools is open shall close DevTools for that `TopLevel`, restoring `Diagnostics.Enabled`, thaw/dilation, and `CaptureCreationTrace` once the last overlay closes.

## Tasks

1. **Core state, composition, parsing, ease parser, and targets.**
   - Files: `MonacoLabs.Presto/Scope.cs`, `Core/Composer.cs`, `Values/PrestoColor.cs`, `Values/ValueParser.cs`, `EaseParser.cs`, `Targets/ObjectTargetAdapter.cs`.
   - Tests (`ScopeTests`, `CompositionTests`, `ColorTests`, `ValuesTests`, `EaseParserTests`, `TargetsTests`): `AnimationsAfterAddOnceAreRevertedOnRefresh`, `DistinctAnimationsWithSameIdOverrideLoopedSiblings`, `ColorParsingRejectsMalformedHslAndWrapsLargeHues`, `NonOperatorEqualsStringIsNotTreatedAsRelativeMultiply`, `TryParseReturnsFalseForInvalidEaseArguments`, `MemberAccessorOfSupportsAllIntegralAndDecimalTypes`.
2. **Lottie, `FilteredImage`, `DrawAccessor`, `BrushCodec`, `Tilt`.**
   - Files: `MonacoLabs.Presto.Avalonia.Lottie/LottieVisualHandler.cs`, `LottieComposition.cs`, `MonacoLabs.Presto.Avalonia/Controls/FilteredImage.cs`, `Shapes/DrawAccessor.cs`, `Values/BrushCodec.cs`, `Tilt.cs`.
   - Tests (`LottieRenderThreadTests`, `LottieCompositionTests`, `ImageTransitionTests`, `ShapesTests`, `CodecTests`, `TiltTests`): `NonLoopingRenderThreadPlaybackRendersItsFinalFrame`, `ZeroDimensionLottieThrowsFormatException`, `SpringSourceTransitionCompletesWithOvershootWithoutPrematureRelease`, `ReversedOrOvershootingDrawProducesNonNegativeDashes`, `BrushCodecHandlesZeroStopGradientAndNullEndpoints`, `TiltIgnoresPointerMoveOnZeroSizedControl`.
3. **Auto-initialization and `CompanionProperties`.**
   - Files: `MonacoLabs.Presto.Avalonia/Follow.cs`, `Bindings/Follower.cs`, `Bindings/CompanionProperties.cs`, `Selection.cs`, `Ripple.cs`.
   - Tests (`FollowTests`, `SelectionTests`, `RippleTests`): `FollowBindInitializesBridgeBeforeUsePresto`, `CompanionPropertiesDoNotCollideAcrossNamespaces`, `SelectionAndRippleInitializeBridgeOnFirstUse`.
4. **Input, gestures, scroll container, and `Sheet`.**
   - Files: `MonacoLabs.Presto.Avalonia/Gestures/Transformable.cs`, `Draggables/Draggable.cs`, `Events/ScrollContainer.cs`, `Controls/Sheet.cs`.
   - Tests (`TransformableTests`, `DraggableTests`, `ScrollObserverTests`, `SheetTests`): `UncapturedMousePressAtRestDoesNotLockOutSubsequentPan`, `SecondFingerReleaseDoesNotAbortActiveDrag`, `RightClickDoesNotStartDrag`, `ScrollContainerPointerDownDoesNotStickWhenReleasedOutside`, `SheetDragBeforeArrangeDoesNotThrow`, `ChangingSheetAnchorWhileOpenMovesFlyout`.
5. **DevTools cleanup and robustness.**
   - Files: `MonacoLabs.Presto.Avalonia.DevTools/PrestoDevTools.cs`, `DevToolsOverlay.cs`, `RootInspector.cs`, `ScrubTrack.cs`.
   - Tests (`DevToolsTests`): `ClosingWindowWhileDevToolsIsOpenRestoresDiagnosticsAndEngineState`, `ScrubbingAcrossSelectionChangeResumesOriginalRoot`, `ZeroWidthScrubTrackDoesNotSeekNaN`.
6. **Visual checks on the Desktop sample.**
   - `--page photo-viewer` (mouse press at scale 1, wheel zoom, then pan); `--page shapes` (draw `"1 0"` and bouncy draw); `--page lottie` (non-looping render-thread playback lands on end frame); DevTools F12 open + close window.

## Open questions

None.
