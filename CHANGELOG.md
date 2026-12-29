# Changelog

All notable changes to the MonacoLabs.Presto packages are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the packages use
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.8.0-preview.1] - 2026-12-28

The ready-made controls in a package of their own, `MonacoLabs.Presto.Avalonia.Controls`, a pass over the public API before 1.0 (hence the many breaking changes), springs that keep their speed when interrupted with `PreserveVelocity`, controls that screen readers can name, an experimental shader cache on Windows, `LottieComposition.LoadAsync`, and many fixes to playback, gestures, scrolling and right-to-left layout. An app that uses a ready-made control has to add the new package.

### Added

- `Restart`, `Reverse`, `Alternate`, `Seek`, `Complete`, `CurrentTime`, `Progress`, `Speed`, `Began` and `Completed` on `ThreadedAnimation`, which act on the live animation whichever thread it plays on, where code had to branch on `OnCompositor` to reach them. `ThreadedAnimation` is an `IRevertible`.
- `ShaderAnimation.Revert`, which ends the animation and puts the uniforms it wrote back to the values they had before it, also after it completed or was canceled. `ShaderAnimation` is an `IRevertible`.
- The `presto:` XAML prefix reaches the bridge's types in `MonacoLabs.Presto.Shaders`, as in `{x:Static presto:ShaderTileMode.Decal}`.
- `ShaderSupport.CanDraw(program)`, which says whether the platform's renderer draws a shader program. It is false before Avalonia is set up.
- `ShaderProgram.Children`, the names of the child images a program declares, and `ShaderProgram.Asset`, the `Uri` that `Load` read, or null for a program built from text.
- `PreserveVelocity` on `AnimationParams`, `CompositorAnimationParams`, the builder and `Presto.Defaults`: a spring that replaces a running animation of the same property starts at the speed the property has instead of from rest, on either thread. It is off by default.
- `LottieComposition.LoadAsync`, which does what `Load` does on a thread pool thread. In the browser, which has one thread, it still blocks while it parses.
- The Presto DevTools panel shows a line under its list that counts the compositor scenes, `ShaderCanvas`es included, and the `LottieView`s playing on the render thread in the inspected window, which freeze and speed do not affect. Clicking it lists each with the control that hosts it, and hovering an entry outlines that control. While there are any, an empty list says "Nothing is animating on the UI thread." instead of "Nothing is animating."
- The ready-made controls tell screen readers what they are. `Modal`, `Sheet` and `Drawer` are windows or panes that are there only while open, `ProgressRing` has a value, or is a button without Invoke while it is held to confirm, `Pager` has a position that can be set and offers only its selected slide, and `ToastHost` announces each toast, on Windows alone in Avalonia 12.2. `FilteredImage`, `SpriteSheet`, `ImageSequence` and `LottieView` are images once named. Presto adds no text of its own, so an app names them with `AutomationProperties.Name`.
- `PrestoOptions.CacheShaders(directory)`, for `UsePresto(o => ...)`, which keeps the shaders ANGLE compiles on Windows in a folder, so later launches do not freeze to compile them again. It is experimental: using it reports `PRESTO001`, and it does nothing on other platforms and renderers.
- `Sheet.Closed`, on `Drawer` too, raised once per close when the sheet has gone off screen, where `Modal.Closed` is raised as the modal starts to close.

### Changed

- **Breaking:** the ready-made controls and behaviors moved from `MonacoLabs.Presto.Avalonia` to a new package, `MonacoLabs.Presto.Avalonia.Controls`. An app that uses one adds the package and recompiles; the `presto:` prefix is unchanged, and so is every namespace but that of `Swipe` (next entry). XAML that names the assembly (`clr-namespace:MonacoLabs.Presto.Controls;assembly=MonacoLabs.Presto.Avalonia`) has to name the new one for a moved type. It holds `Connector`, `Distort`, `Drawer`, `FilteredImage`, `Flip`, `Glass`, `GlassGroup`, `ImageSequence`, `ImageTransition`, `Marquee`, `Modal`, `MorphSurface`, `Pager`, `PagerIndicator`, `ProgressRing`, `PullToRefresh`, `ShaderCanvas`, `Sheet`, `Shine`, `SplitFlap`, `SpriteSheet`, `ToastHost` and `{presto:ShowToast}`, with their enums, event arguments and `ShaderAnimation`, and the attached `Swipe`, `Selection`, `Accordion`, `SubmitButton` and `Skeleton`, with `Pane`, `SelectionIndicatorMode` and `SubmitState`. `AnimatedText`, `PrestoImageBase`, `CompositorCanvas`, recipes and the other attached behaviors, such as `Reorder`, `Ripple`, `Tilt`, `Magnetic` and `Popover`, stay in `MonacoLabs.Presto.Avalonia`.
- **Breaking:** the types that everyday calls need are in the root namespace, so `using MonacoLabs.Presto;` is enough for them. `PrestoColor`, `OklabColor`, `OklchColor`, `ColorSpace` and `HueInterpolation` moved there from `MonacoLabs.Presto.Values`, `LayoutAnimateMode` from `MonacoLabs.Presto.Compositor` and `Swipe` from `MonacoLabs.Presto.Gestures`. XAML that uses the `presto:` prefix is unchanged.
- **Breaking:** `OklchColor.A` is `OklchColor.Alpha`, as on `OklabColor`, whose `A` is the green to red axis.
- **Breaking:** plumbing left the public API. `TargetParser`, `ValueParser`, `UnitConverter`, `ObjectTargetAdapter`, `AvaloniaObjectTargetAdapter`, `Timer.ResetTime()`, and the constructors of `Clock`, `TimerChildren`, `TimerTweens` and their enumerators are internal, with no replacement. `Presto.Get(target, property, unit)` still converts units.
- **Breaking:** `Timer.Seek(time, muteCallbacks)`, `Timer.Init()`, `Timeline.Init()` and `Timer.Reset()` replace the forms with a last `internalRender` or `softReset` parameter, which only Presto used.
- **Breaking:** `Timer.Canceled` is read-only. Call `Cancel()` in place of setting it true, and `Restart()` in place of setting it false.
- **Breaking:** `Timeline.Labels` is an `IReadOnlyDictionary<string, double>`. Add or move a label with `Timeline.Label`.
- **Breaking:** `PrestoAvalonia.CreateScope` returns a `Scope`, and `ControlScope` is internal: declare the variable or field as `Scope`. It reverts on detach as before.
- **Breaking:** the `renderable` parameter of `Presto.Remove` and `PrestoAvalonia.Remove` is named `timer`. Only calls that name the argument change.
- **Breaking:** `FrameStats` and `TweenSnapshot` are no longer positional records: read their properties in place of `Deconstruct`. Only Presto creates them.
- **Breaking:** `ScrollAxis` is gone: `ScrollObserverParams.Axis`, `ScrollTo`, `ScrollValue` and `ScrollRemainingValue` take Avalonia's `Orientation`, still vertical by default.
- **Breaking:** `ScrollEdge` is gone: `Scroll.CueEdge` takes `Edge`, still `Top` by default. XAML is unchanged.
- **Breaking:** `Drop.IsEnabled` is `Drop.Enabled`, with `EnabledProperty`, `GetEnabled` and `SetEnabled`.
- **Breaking:** `ScrollSnap.Ease` is an `EaseValue?` instead of an `Ease?`, so it also takes an ease's name or a `Spring`, which sets the snap's duration. Code that assigns an ease recompiles as it is.
- **Breaking:** `StaggerParams.UseProperty` and `DraggableAxisParams.MapTo` are a `PropertyKey?` instead of a `string?`, so they also take `PrestoKeys.Of(property)`. A string still converts.
- **Breaking:** `FollowParams.Spring` is gone: give the spring as `Ease`, `Springs.Snappy` for `"snappy"` and `Eases.Spring(bounce: .2, duration: 400)` for `"0.2,400"`. `{presto:Follow Spring=…}` is unchanged.
- **Breaking:** the `marker` parameter of `LottieView.Play` is `segment`, for calls that name it.
- **Breaking:** `Stop`, `MoveTo`, `Cancel`, `Complete`, `Pause`, `Resume` and `Revert` on a `ParticleEffect` return the effect, as on every other handle. Where one was passed as an `Action`, pass a lambda: `() => effect.Stop()`. In an `async` method, discard the result (`_ = effect.Stop();`) to avoid the warning about a missing `await`.
- **Breaking:** `Then`, `ThenOrCancel` and `await` on a `ParticleEffect` or a `ShaderAnimation` give the handle: a `Task<ParticleEffect>` or `Task<ShaderAnimation>` instead of a `Task`. `Then` on both, and on `ThreadedAnimation`, takes an optional callback. A `ParticleEffect`'s also runs on a cancel, on which its `Then` completes.
- **Breaking:** `Recipes.Burst` and `Prebuilt.Particles.Burst` from a control take `distance` before `reduced`. Only calls that pass one of them by position change.
- **Breaking:** the `hold` of `Recipes.MorphIcon` is `holdDuration`, and `{presto:MorphIcon Hold=…}` is `HoldDuration=…`. `hold` in `WriteIn`, `MorphGlyphs` and `Shatter` stays.
- **Breaking:** `MotionTokens` has no positional constructor or `Deconstruct`. Write `new() { Short = 100 }` or `MotionTokens.Standard with { Short = 100 }`; what is not set has `Standard`'s value.
- **Breaking:** `EmitterPath` and `ProjectileHead` have no positional constructor or `Deconstruct`. Write `new EmitterPath { Path = path, Duration = 2000 }`, with `Ease`, `AlignAngle`, `Loop` and `Offset` optional, and `new ProjectileHead { Shape = shape, Size = 4, Color = color }`.
- **Breaking:** a `ShaderUniform` can no longer be constructed or deconstructed. To look one up, compare its properties: `program.Uniforms.Any(u => u is { Name: "origin", Type: ShaderUniformType.Float2 })`.
- **Breaking:** a string end value for a `RelativePoint` (`RenderTransformOrigin`, `ClipCircleCenter`, a gradient brush's `StartPoint`, `EndPoint`, `Center` and `GradientOrigin`) means what it means in XAML. `"50%,50%"` is the center, where it ended at 5000%, and `"20,10"` and `"0.5,0.5"` are DIPs, where they were relative: write percentages or pass a typed `RelativePoint` for the old meaning. Relative strings (`"+=0.1"`) work as before.
- **Breaking:** `ShaderProgram.Source` is `ShaderProgram.Sksl`, a `string?`, and `ShaderProgram.IsCompiled` is gone: ask `ShaderSupport.CanDraw(program)` instead. A renderer that does not run SkSL can then be added without another break.
- **Behavior change:** a `ShaderEffect`, and `ShaderCanvas.Follow`, throw `ArgumentException` for a uniform the program does not declare, or a value of the wrong size, where the native Skia library cannot load too. The value was stored silently there.
- **Behavior change:** a new animation of a property also takes it from a delayed one that has not started, so a tooltip shown with a `Delay` and hidden before it ends stays hidden. A delayed animation with nothing else to animate is canceled, which raises `OnPause` and not `OnComplete`. Code that creates the later step of a sequence first, as two `Animate` calls on one property, loses that step: put the steps in a `Timeline`, or set `ImmediateRender = false` on the waiting one.
- **Behavior change:** a `Motion` state with a spring ease keeps the property's speed when it interrupts another state or animation, and so does a springy return to rest, where each stopped first and started again. `.PreserveVelocity(false)` on the state's builder, or on its `Leave`, restores that.
- XAML that names one `avares://` Lottie file in several places, or in an item template, loads it once and shares the `LottieComposition` for as long as something holds it, where every use loaded its own. `Load` and file paths still give a new composition every time.
- The `Modifier` of an `Additive` or `Offset` animation acts on what the animation adds, not on the sum: `Math.Round` on an `Offset` rounds its amount and leaves a fractional property fractional.
- A `ShaderAnimation` is reverted with the scope it was created in, where it went on running after the scope was reverted.
- Code after an `await` on a `ShaderAnimation` or a `ParticleEffect` no longer runs inside the code that completed it, such as a `Cancel` of the effect. It resumes in a later dispatcher job when awaited on the UI thread, as with every other handle.
- The `ArgumentException` for a member a target does not have also says that a UI bridge may not have been initialized yet, where animating a control's `X` before `UsePresto()` only suggested `RegisterTarget<T>()`.
- The timer that keeps a touch scroll coasting while other timers run is installed on Android only, the one platform that needs it. It ran every 16 ms during a coast on all of them.
- **Behavior change:** `CompositorAnimation.Restart` plays from the beginning, as on the UI thread: forwards after a `Reverse`, and through the delay, so a staggered animation staggers again. It kept the reversed direction, and skipped the delay, which started every target at once.
- The `MonacoLabs.Presto.Avalonia` package holds a second assembly, `MonacoLabs.Presto.Avalonia.Skia`, with the code that draws through Skia. Apps need no change.
- `CreateTransformable` throws `ArgumentOutOfRangeException` for a `MinScale` that is not positive or a `MaxScale` below `MinScale`. A scale of 0 left the target's position at NaN for good, and reversed limits threw in the middle of the first gesture.

### Fixed

- A page navigation turned back mid-flight brings the returning page from where it stands to rest, on either thread, where the page jumped and snapped at the end, or stayed blank until then under `PageSharedAxis` and `PageFadeThrough`.
- An app no longer ends some time after it first builds a shader program or asks `ShaderSupport` where SkiaSharp's native library is missing or does not match. Shaders draw their fallback there.
- On an Avalonia that draws with its own Skia bindings (NSkia, a draft for 12.3) instead of SkiaSharp, or with a renderer that only lends out a SkiaSharp surface (its Impeller draft), an app keeps running and each effect takes the fallback it has on a renderer that is not Skia: `Glass` is a frosted panel, and filters and shaders do not draw, nor do outline effects on NSkia. There, reading a text outline ended the app, and `Glass`, filters and blends drew flat or not at all.
- A playing compositor animation moved to its end, by `Complete` or a `Seek`, stops there at once, as on the UI thread. A `Seek` back in the same turn was undone on the next frame.
- `Reverse`, `Alternate` and `Play` turn any timer round where it stands. An infinite alternating timer, which they used to leave running or make jump, now turns round, without firing `OnPause`, and a timer with a `LoopDelay` no longer jumps.
- `Resume` on a canceled timer that has not reached its end revives it, as `Seek` does: it clears `Canceled`, and a newer animation of the same property takes over from it again.
- `Presto.Remove(target)` also reaches animations that are paused or were never played, timelines included, which went on moving the target once resumed. A paused animation with `Composition.Overlap`, or one still waiting for its start with `ImmediateRender = false`, has to be named as `timer`.
- A callback that moves its own timer or timeline (`Seek`, `Restart`, `Reset`, `Complete`, `Revert`) ends the render that fired it. `Restart` or `Seek(0)` in the last `OnUpdate` plays again instead of completing at 0, and `Complete` in `OnUpdate` completes once instead of overflowing the stack or leaving `Completed` false.
- `Pause`, `Cancel` and `Revert` from a callback that a `Seek` fires stick, and seeking a playing timer to its end leaves it `Completed` and `Paused` at once.
- `ThenOrCancel` completes when the animation completes, whatever its `OnComplete` does, on either thread. A callback that started the next animation of the same property, called `Revert` or `Cancel`, or threw canceled the wait or left it hanging.
- Awaiting a zero-duration child of a timeline resumes when the timeline plays past it, and its `Then` callback runs, where neither ever happened. `ThenOrCancel` on one was canceled when the timeline ended.
- A negative or NaN `Duration` counts as 0, and a finite timer completes whatever its `LoopDelay`, a negative one included. A looped animation of zero duration completes too. Awaiting any of these used to hang.
- `DeltaTime` is 0 at the first update after a timer begins, after a `Restart` and after a seek back, where it was negative for one update.
- `ParticleSystem` throws for a `Rate` that is not finite, for empty `Colors`, and for a `Step` of NaN or infinity, where they hung, left particles alive for good or threw from the first spawn.
- An `Offset` or `Additive` animation whose ease ends at 0 (`Eases.Wiggle`, `Eases.SlowMo` in yoyo mode) moves the property and brings it back, where an `Offset` never moved it and an `Additive` jumped to its to value and stayed there. An `Additive` or `Offset` spring raises its `OnComplete` once, when it settles, instead of on every frame.
- A color channel that rises in an `Additive` animation, or that an `Offset` lowers, goes the right way. `rgba(10,200,10,1)` to `rgba(200,10,10,1)` passed through a red of 358.
- An `Additive` property of an `Animatable` goes to the value it is set to, from where it stands, and keeps a shake that another animation adds on top. At 50, `Set("X", 100)` ended at 150. It leaves the property alone while idle, and `Get`, `GetChannels` and `ValueOf` read the property's value without what other animations add.
- An animation that `Presto.Remove` emptied plays out and completes when it is restarted, where it never completed.
- A looping timeline keeps the length and number of its loops when `Remove` takes children out of it, where it played extra loops and stopped short of its end value.
- `ScrollSnap` goes on snapping after a touch or pen scroll, where the first one stopped it for good, by touch, wheel and mouse. It waits while a finger rests mid-scroll, and snaps once the finger has lifted and the scroll has settled.
- The scroll observers, scroll values, parallax elements and cues on one scroller no longer disturb each other. Reverting the scope of the first one stopped another's smoothed `Sync` where it was and could leave its thresholds at the old layout, and a default `Loop` or `Delay` kept the engine awake after a scroll.
- A window hidden with `Window.Hide()` counts as a minimized one: while every window is hidden or minimized the engine is paused, and it goes on without a jump when one is shown. An app in the tray with a loop on its page kept ticking.
- `WhenDetached` follows an animation or timeline again when it is restarted, reset, resumed or sought after it ended or a detach reverted it, and follows one created while its control is being detached. Such a loop went on running when its control was next removed, and kept the engine awake. Creating or ending an animation in `OnPause` during a detach no longer leaves another animation of the control running.
- A follow (`{presto:Follow}`, `Follow.Bind`) shows a value that is NaN or infinite, or has such a channel, at once, and eases again between finite values. It could stay at NaN or keep the engine awake.
- `Draggable.Reset` mid-drag lets go of the pointer. It kept it, and a capture lost afterwards could refuse every later swipe, reorder, sheet and pull in the app.
- `Draggable.Disable` mid-drag stops the drag completely, where it went on writing the axes, which held off later animations of them, and scrolling the page near a scroller's edge. A throw already let go of still runs on and settles.
- A `Draggable` whose target is removed while its separate `Trigger` stays ends its drag, where it went on moving the removed target until the release.
- A swipe with `Swipe.Dismiss` runs its command and hides the row with `ReduceAll` on or a `Short` token of 0 too, where the row slid out and nothing ran.
- Clearing the swipe properties or `Reorder.Enabled` under a press leaves that press to the other gestures and the scroller, where the control that was turned off still took the pointer.
- A `Pager` autoplays again after it is detached mid-drag, after a canceled touch and after a page scroll that began on a button in a slide. Each stopped it for good.
- A `PullToRefresh` removed mid-pull drops the pull, where it ran its refresh.
- A `ProgressRing` hold ends when the ring loses focus, is disabled, is hidden or leaves the visual tree: it raises `HoldCanceled` and confirms nothing. Tab or Alt+Tab during a Space or Enter hold used to confirm it after the key was let go, and a ring detached mid-hold confirmed by itself once it was back. The first pointer or key owns the hold until it is let go, where a press after a key hold had confirmed confirmed again at once.
- A screen reader no longer finds what has been closed: the content of a collapsed `Pane`, which it could read for as long as the pane stayed collapsed, and the body of an `Accordion` item and the actions of a `Swipe` row, which it could read until their motion ended.
- A `SubmitButton` that is `Busy`, or in any state but `Idle`, before its first layout shows that state collapsed as soon as it has a size, where it was 0 wide until it went idle. One re-templated while collapsed keeps its spinner or mark, where it lost it.
- A `Sheet` or `Drawer` detached mid-glide or mid-drag lands on its detent at once. One detached while closing kept its panel up when it came back, so an edge swipe no longer opened it, and one detached mid-drag came back where the finger left it.
- A `Sheet`'s detents never step back: one that resolves below the one before it rests there instead. `"0,250,0.5"` on a 400 DIP host stood 50 DIP off its edge, and a small nudge upwards closed it.
- An open `Modal` that is hidden or detached unblurs its `Backdrop`, and takes the blur and the focus again when it returns. The backdrop stayed blurred, and focus stayed behind the scrim after a return and in a modal opened before it was attached. Closed while away, it leaves focus where it is, and a closed modal no longer keeps its last focused element alive.
- Escape and back go to the visible `Modal` or `Sheet` that opened last, where one on a hidden page took them and closed unseen.
- A toast's countdown stops while its `ToastHost` is off screen and goes on from where it stood, where a toast with a countdown bar never left once its host had been detached, and one without a bar ran out unseen.
- A `Ripple` key press is canceled when the control loses focus, where it stayed inked, kept the render thread ticking and ignored the next key press.
- A `Connected` flight plays only the `Anchor` and `AnchorAround` entrances in its own window, where it played those of its key in every window.
- Page hosts that share one `PrestoPageTransition` are swiped and settle independently, where each snapped the other's page back.
- `Recipes.ThemeReveal` removes its pictures when its surface leaves the visual tree too, and adds none when `change` throws. A reveal started without a synchronization context threw and left them up for good.
- A gradient keeps its hard edges (two stops at one offset) through a tween to or from a gradient with other offsets, and as an `Additive` or `Offset` amount over a brush with an edge there. The edge became a ramp, which the last frame left on the control.
- A `GridLength` tween writes 0 for a number that is not finite (an infinite end value, a relative string that does not parse, an ease that returns NaN), where it threw in the middle of the tick.
- A null `Geometry` property tweened to text without coordinates, such as `"none"`, gets an empty geometry, where it threw `IndexOutOfRangeException`.
- A one-pixel sprite cell or `CroppedBitmap`, scaled in a `FilteredImage`, `SpriteSheet` or `ImageSequence`, draws its color. It drew nothing, and under a source `ShaderEffect` it threw on the render thread.
- A `Pixelate` or `Shader` transition from an image without a size, such as an empty `DrawingImage`, plays, where it threw from `Render`.
- `ThenOrCancel` on a `ShaderAnimation` is canceled when `ShaderEffect` is swapped before the canvas is shown, where it never ended. `Then` no longer completes after a `Cancel`, an effect swap or a detach, which it could when the animation had just finished on the render thread.
- A `Shine` with a `Blend` or a `ShaderEffect` draws and redraws all of its `Data`. The part past the shine's bounds kept old pixels when the shine changed, and a shine without a size drew nothing.
- Animating a source `ShaderEffect`, or playing a `Shader` transition, over a whole image without filters no longer redraws the image on the CPU every frame. In the gallery's Photo viewer (1 920 px photos, Release build) the median time to prepare one image fell from 4.4 ms to 0.003 ms, and a transition prepares two per frame. Cropped and filtered images are still redrawn.
- Text split in a right-to-left block, or with scripts of both directions in a line, stays where the plain text draws it, unmirrored, and `SlotOf` gives each piece's place there. Outline pieces were mirrored, and mixed lines came out in the wrong order. Changing `FlowDirection` splits the text again. The wrapped lines of a centered or right-aligned block stay where they are too, instead of all starting at the left edge of the widest.
- `Recipes.MorphGlyphs` and outlines read from a block give each character its own shape in right-to-left and mixed text, where they could take a neighbor's.
- `MorphText`, `MorphGlyphs`, `WriteIn`, `Shatter` and `RollDigits` play on the block's text in a right-to-left window, where their pieces were mirrored, off to a side or off screen, and a negative number rolled with its sign on the wrong side. In a scaled block, `MorphText` starts each letter from its old place.
- `MorphText`, `MorphGlyphs`, `WriteIn`, `Typewriter`, `RollDigits` and `Shatter` clean up however they end, where a `Cancel`, a `Revert` or a `Complete` with callbacks muted left the block in pieces and its snapshots and shards in the window. Canceled, the block shows the end text; reverted, the text from before; a text set meanwhile stays. A canceled `Shatter` leaves the block's `Opacity` where it stands.
- Splitting a block that is already split reverts the first split and keeps the text, which was lost. `Typewriter` called again while it plays, or during another text recipe, finishes the running one first.
- `Recipes.MorphIcon` gives the path back however it ends: canceled, it lands on the nearer icon, and reverted, on the first, also after it completed. It stayed between the two icons.
- `Recipes.RollDigits` on a `DigitRoll` comes to rest however it ends: canceled, on the new value, and reverted, on the one from before. It stopped mid-roll.
- A `Pane` animation hands its column back however it ends. Canceled, the column stays at the width it has, with its `MinWidth` and the content's margin restored if it is at least that wide; reverted, it is as it was before the call; and `Complete` with callbacks muted ends as a completed run does. `MinWidth` stayed 0 after any of the three, and after a cancel or a muted `Complete` a `GridSplitter` moved nothing. A completed expand puts back the content's own right margin, where it left 0. An animation that completes stays `Completed` and completes `ThenOrCancel`, which was canceled, and an `await` begun after the end no longer hangs.
- A `Jelly` text warp goes on wobbling when the letters' outlines change under it, as with an animated `FontVariations`, where it threw `IndexOutOfRangeException` in the middle of the tick.
- `PrestoAvalonia.GetAnimations` with an `AvaloniaProperty` installs the bridge on first use, as the other `PrestoAvalonia` calls do.
- `LottieComposition.FromDotLottie` and `FromStream` throw `FormatException` for every archive they cannot read, where a `null` animation threw `NullReferenceException` and a repeated JSON key `ArgumentException`. A `null` asset is skipped, as in plain JSON, where it threw too.
- `LottieComposition.FromDotLottie` and `FromStream` read at most 64 MB of unpacked data from one archive and throw `FormatException` past that. A 17 KB archive could allocate over 500 MB.
- A Lottie file whose `w`, `h`, `fr`, `ip` or `op` is too large for a `double` throws `FormatException` when it is loaded, where an infinite size threw from layout later.
- `NaN` written to `LottieView.Frame` or `Progress` shows the first frame, where both properties became `NaN`.
- A `LottieView` hidden and shown right after its render-thread `Playback` ended no longer runs that playback's engine for another tick.
- Ctrl+Shift+F12 pressed inside a `Flyout` or `ContextMenu` with a popup of its own toggles DevTools for the window that owns it, where the key was swallowed and nothing opened. `PrestoDevTools.Open`, `Close` and `Toggle` on a popup act on that window too.
- The DevTools inspector lets go of an animation and its targets once the selection is cleared, where it kept the last one alive until DevTools closed.
- `Presto.Set` and `Timeline.Set` write their values at once when the ease, or the default one, is a `Spring`. The spring's settling time was used instead of an instant one. `Presto.Set` also takes a value with settings of its own (`new TweenParams { To = … }`), which threw.
- A new animation takes its property over from one that is slowed (by its `Speed` or the engine's), was paused for a while, was seeked back or plays backwards. The older one could go on underneath and leave the property on its own end value once the new one finished or was canceled, such as an element stuck at a `Motion` state's scale after its thread changed in slow motion.
- A looping timeline no longer takes a property back on its next iteration once a new animation has replaced it, as a looping animation does not. Its other children loop on.
- Tab skips the content of a collapsed `Pane`, where it went to controls nobody could see. A control that has the focus as its pane collapses keeps it, and Tab goes on from there to what is outside.
- In a right-to-left window, or one that mixes directions, a `Presence` exit plays over its control's place and moves the way the control would have. It drew off screen.
- In a right-to-left window `ThemeReveal` covers its surface and, like `CircularReveal(from)`, opens from the control it is given, `Confetti`, `Sparkles` and `Burst` play on their anchor, and a `Carry` copy stands on its source. Each was drawn on the wrong side of the window.
- A page opened again with `PageBloom` before its children had risen in shows them, where they stayed invisible or half faded for good.
- In a right-to-left window the exit of an item removed from a list moves the way its row would have, and several leave from the right first. They moved and were ordered as in a left-to-right window.
- Text in an exit keeps its alignment. Centered or right-aligned text, and all text in a right-to-left window, could jump to the left edge of its box as the exit began.
- In a right-to-left window `Modal.Open(from)` reveals from the control it is given, and `Selection.Indicator` lies on the selected item. Each was drawn on the wrong side, or the indicator was hidden.
- In a right-to-left window `PopoverIn` and `PopoverOut` slide a popup out of and back into its anchor from the side it stands on, and the exit of a `ToolTip`, or of a `Popup` closed by light dismiss, moves the way the popup would have.
- A `Transformable` stays in its `Container`, `TextPath` puts text on its shape, and `PointerOffsetValue` and `PointerProximityValue` measure from their control, also when the container, the shape or the tracked surface stands beside it and is mirrored or scaled.
- `WriteIn`, `Typewriter` and `MorphText` complete at once, and a held `WriteIn` reverts, when the block's `Text` is set from elsewhere or its font or `FlowDirection` changes mid-effect, and `Typewriter` also when the block is resized. The block shows its current text, where it was left in pieces with the effect paused.

## [0.7.0-preview.1] - 2026-12-26

SkSL shaders with `ShaderCanvas`, `ShaderEffect` and image transitions of your own, `Glass` panels that bend the live content behind them, `MorphSurface`, `Connector` lines between controls, camera flights for `Transformable`, timeline control with `TweenTo`, `AddPause` and spans in `Sync`, `Composition.Offset`, retimed page transitions with `PageCover` and a `Scrim`, and DevTools in a window of its own.

### Added

- SkSL shaders: `ShaderProgram` (`Shader`, `ColorFilter` and `Blender` programs, or `Load` from an `avares://` `.sksl` asset), compiled when built and throwing `FormatException` with Skia's errors, and `ShaderEffect`, whose uniforms are set and animated by name. `FilteredImage.ShaderEffect` and `Distort.ShaderEffect` apply one after their built-in filters, as a color filter or an alpha mask.
- `ShaderCanvas`, a control filled by a `Shader` program on the render thread, so it keeps moving while the UI thread is busy. It supplies `size`, `time` (seconds, wrapped at `TimeWrap`, held at `ReducedTime` under reduced motion) and `pointer` when the program declares them, combines with what is under it by `Blend`, and draws its `Background` where shaders are unsupported. `Animate` plays an animation of its uniforms on the render thread and returns a `ShaderAnimation` (`Pause`, `Resume`, `Seek`, `Cancel`, `Then`), and `Follow` drives a uniform from a `MotionValue`.
- `ShaderSupport`: `IsAvailable` says whether the process draws shader programs, and `ProbeAsync(topLevel)` reads a window's next frame and answers `ShaderRenderer.Gpu`, `Software` or `None`, so an app can choose another look before it builds a shader.
- Source effects: a `Shader` program that declares `uniform shader content;` samples its host's source at any point through `content.eval(p)`, in DIPs, so lenses, swirls and ripples are one program. On `FilteredImage` it is the image after the built-in filters, on `Distort` the distorted snapshot. `ShaderEffect.TileMode` (`ShaderTileMode.Clamp` or `Decal`) decides what sampling past the edge gives, and the source's pixels are copied once per bitmap.
- `ImageTransitionKind.Shader` and `ImageTransition.Effect`, which swap a `FilteredImage`'s source through your own program over `from`, `to` and `progress`, and play as a `Crossfade` where shaders are unsupported. It has no XAML string form.
- `CompositorScene.FillShader`, which fills a rectangle of a scene of your own through a `Shader` program and returns false where shaders are unsupported.
- `CompositorScene.FillDots` and `StrokeLines`, which draw thousands of dots (`SceneDot`) or hundreds of lines (`SceneLine`, through `ScenePoint`s that each carry a width and an opacity, so a line can taper and fade) in one batch from spans of a scene of your own, combined by a `Blend`. Where the renderer cannot blend, they draw one item at a time as `Normal`.
- `Connector`, a control that draws a line between two others (`From`, `To`) and stays attached while either moves by layout, a transform, a drag or a layout transition. It is a `Straight` line, a `Curve` or an `Elbow` with rounded corners, leaves from the facing sides or from `FromSide` and `ToSide`, and draws on with `Draw`. `Pulse()` sends a comet of light along it and returns a `Timer` to await, cancel or `Sync` to a timeline; `Flow` keeps `Dashes` or `Pulses` running, and is still under reduced motion. A layout transition that carries only one end is eased on the UI thread, in step with the line.
- `MorphSurface`, a `ContentControl` that becomes its next content the way a phone's Dynamic Island does: its layout size, corners, background and shadow move on one spring (`Motion`) while the old content fades out and the new one in, and a change mid-morph goes on from the shape and speed on screen. A content's root says what the surface becomes with `MorphSurface.SurfaceCornerRadius`, `SurfaceBackground` and `SurfaceBoxShadow`, and elements with the same `MorphSurface.Key` in both contents glide from one place to the other. Under reduced motion the shape lands at once and the contents cross-fade.
- `Glass`, a decorator whose background is the live content behind it, bent through a rounded slab: `Thickness`, `Bevel`, `Dispersion`, `Frost`, `Tint`, `Rim` and `LightAngle` set its look and animate by name, and `Glass.ShaderEffect` draws a source effect of your own over the backdrop instead. In a `GlassGroup`, up to eight panels closer than `MergeDistance` flow into one shape and part again. Where shaders do not draw, or under an `Effect` or `OpacityMask`, a glass is a frosted panel.
- `CompositorScene.SupportsBlending`, moved up from `ParticleScene`, so every scene can read whether the renderer blends. Code that reads it from a `ParticleScene` works as before.
- `Shine.Blend`, which draws the band with `Screen`, `Add` or `Multiply` over the art beneath, and `Shine.ShaderEffect`, which replaces the band with a `Shader` program given `position`, `tilt` and `size`.
- `UsePresto(o => ...)` and `PrestoOptions`, which warm the built-in filters (`WarmUpFilters`), shader programs (`WarmUpShaders`) and the compositor (`WarmUpCompositor`) in the first window's render pass. On Desktop, the filter warm-up shortened the gallery's first `Distort` frame gap from over 50 ms to about 20 ms.
- `ThenOrCancel(CancellationToken)` on `ThreadedAnimation`, `CompositorAnimation`, `ShaderAnimation`, `LayoutTransition`, `ContentSizeTransition` and `ParticleEffect`, as on `Timer`: it completes when `Then` would and is canceled when the animation is interrupted first (a cancel, a revert, a takeover, `Presto.Remove`, a shader canvas detaching, swapping its effect or animating the same uniform again, or a retarget of a layout or content size transition), so an `await` can tell the two apart. `ParticleEffect.Then` still completes on cancel.
- `Recipes.ArcFlight` (`Layouts.ArcFlight`) and `{presto:ArcFlight}`, a layout motion for connected flights and layout moves that eases X and the size with `Tokens.Ease` over `Tokens.Long` and Y with `arc` (`InOutCubic`), so the path bends into an arc.
- `Scroll.ProgressFor`, an attached property that shows a scroller's progress on an element from XAML: a `ProgressBar` or `Slider` gets it as its `Value`, any other element as its `ScaleX`, written in the same frame as the scroll. It throws beside `Follow.ScaleX`.
- `Composition.Offset`, whose values are amounts added to wherever the property is: `.Y(-14).Composition(Composition.Offset)` lifts it 14. It joins the property's additive group without setting its base, so a hop or a shake layers on an `Additive` move and a retarget during it still ends with the amount on top. Its amount stays in the property when it completes or is canceled; `Revert` takes it away. Discrete and `Animatable` properties throw for it. Amounts and `Additive` values take the shape of the property's value: a color `Offset` on a gradient brush adds to every stop's color and keeps the gradient, and a gradient amount is resampled onto the brush's stops. A `BoxShadow` amount adds shadow by shadow, keeps each shadow's inset and grows a shorter list, so an `Offset` shadow on a control without one draws it.
- `IAdditiveValueCodec`, a reconciling codec whose `Reshape` puts `Additive` and `Offset` values in the shape of their property's additive base, such as a color amount spread over every stop of a gradient. Codecs without it have their amounts padded or cut to the base's channels.
- `PrestoAvalonia.AfterArrange(control, action)`, which runs `action` once after the first layout pass following the call that gives the control a nonzero size, inside the scope current at the call, and ends unrun when the control detaches first or the returned `IRevertible` is reverted.
- `Timeline.TweenTo` and `TweenFromTo`, which pause a timeline and play its playhead to a time, a label or `TimelinePosition.End`, `TweenFromTo` seeking to its start first, over a duration (by default the distance) and an ease of their own. They return the `Animation` of its `CurrentTime`, which can be awaited, canceled and reverted with its scope; a later one takes over from where the earlier one is, and the `Call`s it crosses fire.
- `Timeline.AddPause`, a pause point that stops a playing timeline exactly at a time, by default its end, either way it plays, in every loop and under a `PlaybackEase`, then calls `onPause`. `Play`, `Resume` and `Reverse` move on from it; seeks, scrubs, `TweenTo` and a parent's `Sync` pass through it, and `Stretch` scales it.
- `Timeline.Sync(synced, from, to, position, duration, ease)`, which drives a span of a timer or animation: backwards when `to` is below `from`, or one section of it, at a duration and an ease of its own. `Sync(synced, position)` is its span from 0 to the duration.
- `EmitterPath.Loop`, which laps an emitter's path, a count of laps after the first or `true` for forever, each lap shaped by the ease. With no `Duration`, emission lasts until the last lap ends, or until `Stop`. On an open path the emitter and its attached particles jump back to the start at a lap's end, and spawns inherit only the move along the path.
- `EmitterPath.Offset`, where the path's clock starts, in ms: `Duration / 4` starts a quarter of the way in. It shortens the emission by as much.
- `ParticleSystem.PathTime`, the path's clock, counting on through the laps, read on the render thread.
- `EmitterParams.SpinOverLife`, a curve that scales each particle's drawn spin rate over its life, so confetti and leaves can spin down to a stop (`new(1, 0, Eases.OutQuad)`) or turn back. `ParticleState.Spin` still reads the drawn rate.
- `inStepWith` on `CompositorCanvas.Emit`: each new emitter that rides a path starts its clock where the given effect's first emitter on a path is, read on the render thread, plus its own `Offset`, so an emitter restarted with new parameters stays in step with another. An effect of another canvas throws `ArgumentException`.
- A running `Recipes.Sparkles` effect stops as by `Stop()` once `ReducedMotion` is set: its live particles finish, `Then()` completes, nothing plays on the anchor, and clearing the flag starts nothing.
- `DraggableParams.DirectionLock`, which commits a drag on both axes to the axis it first moves along, past the threshold, and leaves the other alone until the release, throw included; `Draggable.LockedAxis` reports it. Inside a list that scrolls one way, a locked touch across the list drags and one along it scrolls.
- `Transformable.FlyTo` and `FitTo`, which fly the view to a rectangle of the content, a control inside it or all of it, with a margin around it, pulling back on a long trip. A flight stays within the scale and pan limits, turns the rotation back to 0, cuts to its end with a short fade under reduced motion, and is canceled where the view stands by a gesture or another move. Each returns a `Timer` to await, and `from` builds flights up front for a `Timeline` to `Sync`.
- `Transformable.Zoom`, the scale as a `MotionValue`, for fading or swapping content by zoom level.
- `Modal.IsInitialFocus`, which marks the element in a modal's content that takes focus as it opens, and when a popup it closed takes focus away with nothing focused inside before. A marked element that is disabled, hidden or not focusable is skipped, and with none the panel takes focus as before.
- `Animate.WatchFrom`, the value an entering element's `Watch` is taken to have changed from: when `Presence` would classify the element's arrival as an `Enter`, `OnChanged` plays once for its first value if it differs. The elements a view loads with, the rows a virtualizing list realizes and later attaches still skip the first value. A string matches a value with the same invariant-culture text, ignoring case, so `WatchFrom="False"` works for a `bool`.
- `MotionTokens.PageDuration` and `PageEase`, the duration and ease of a page transition, apart from the elements': 350 ms on `OutQuart` in `Standard`, 500 ms on `OutQuint` in `Expressive` and 150 ms on `None` in `Reduced`. A token set that sets neither has `Standard`'s.
- `duration` and `ease` on every page recipe but `PageBloom`, and `Duration` and `Ease`, an ease string, on their XAML forms, so a recipe is retuned without writing both builders. `PageSlide` and `PagePush` took neither before, and the others no ease.
- `Recipes.PageCover` (`Pages.PageCover`) and `{presto:PageCover}`, a page transition for a modal task: the incoming page slides over from an edge, `Bottom` by default, while the covered page stays still under a scrim of 0.32. Going back, or dismissing a `NavigationPage` modal, slides it away.
- `Scrim`, a shorthand from 0 to 1 that draws a black overlay over a visual's content, with `PrestoKeys.Scrim` and the four `Scrim` builder overloads. It dims a visual the same on any backdrop, where `Opacity` shows what is behind it, and plays on the UI thread or the render thread. On a visual whose composition child-visual slot is taken, such as a `CompositorCanvas` or an `AnimatedText`, it writes nothing and logs one warning to Avalonia's `Animations` log area.
- `PrestoDevTools.Mode` and `DevToolsMode`: on the desktop, DevTools can open in a window of its own, and a button moves the panel between it and the app's window. Floating over the window stays the default, and the only mode on mobile and in the browser.
- An overlays button in the DevTools bar that shows Avalonia's frame rate, dirty rects, and layout and render time graphs on the inspected app, with a drop-down to choose among them. Closing DevTools puts back the ones shown before.

### Changed

- A timeline draws every child's start values before its first frame or seek, as `Init()` does, so a later child's from value no longer waits for the playhead to show and the seek to the end and back is no longer needed. Children added after the playhead moved wait for it, and a child whose `ImmediateRender` is false is left out. A timeline built inside a layout callback still ends its chain with `.Init()`, since its first frame comes after that layout's frame is drawn.
- A content size transition (`AnimateContentSize`, `Animate.ContentSize`) that eases with a spring keeps its speed, each axis its own, when the content changes size again mid-resize, where it started again from rest. An ease with a duration still restarts in full.
- With `ImmediateRender` false, an animation reads the start values you do not give (an implicit from, a relative value's base, a unitless from's unit and the original `Revert` restores) when the playhead first reaches the property instead of when it is created, so a move queued behind one still running starts where that one stands and a value set during the delay is kept. The values are read once and replayed by `Reset`, `Restart` and loops. Timeline children, `Inertia` and `Projectile` tweens still read them at creation.
- Both `CompositorCanvas.Emit` overloads take a new optional `inStepWith` parameter, so code compiled against an earlier version has to be rebuilt. Source that calls them recompiles unchanged.
- A `Draggable` under a scaled, rotated or skewed ancestor, such as a zoomed `Transformable` or a `Viewbox`, moves in its parent's units, so it follows the pointer where it moved by window units, and its `Velocity`, `MinVelocity` and `MaxVelocity` are in the parent's units too. `DragThreshold` and the touch slops stay in window DIPs. A draggable with no transform above it moves as before.
- A full swipe on a `Swipe` side whose command cannot execute springs back with `Dismiss` set too, where the row slid out and hid while nothing ran. A side with `Dismiss` and no command still slides the row out and hides it.
- An exit batch orders its ghosts line by line for its staggers and function values: two share a line when either one's vertical center lies between the other's top and bottom, and each line runs in the `FlowDirection`. Bars on one baseline and top-aligned cards of different heights now leave left to right, where the tallest went first; lists and uniform grids order as before.
- `Presence.Initial`, `Enter` or `Arrive` set on an element after it attaches but before it has loaded, as a `ContainerQuery`'s setter is on a new row, plays as if set at the attach and joins its layout pass's batch, where it played nothing. One set on a loaded element still waits for its next arrival.
- Page recipes are timed by the page tokens: `PageFadeThrough`, `PageSharedAxis`, `PageSlide` and `PagePush` last `PageDuration` on `PageEase`, where they lasted `Medium` on `Ease`, as `PageFade` did, which is now a linear crossfade over `Short`. Under `Standard` a page takes 350 ms on `OutQuart` in place of 450 ms on `OutCubic`, and under `Expressive` it no longer overshoots its host.
- Going back, `PageSharedAxis`, `PageSlide` and `PagePush` play their pair mirrored, with the same eases and durations, where they played it reversed, eases included, so the page returned to no longer starts slowly and stops dead. `PageFade` plays the same pair both ways. A `PrestoPageTransition` of your own with no `BackEnter` or `BackExit` is still reversed.
- `PageSharedAxis` moves both pages for the whole duration and stages its fades: the outgoing page fades out over the first 30% and the incoming one fades in over the rest, where the two crossfaded and the outgoing page took `Short`/`Medium` of the duration. Its fades and `PageFadeThrough`'s are linear, and travel and scale take the ease.
- `PagePush` darkens the covered page with a `Scrim` of 0.2, where it set the page's `Opacity` to 0.6 and showed whatever was behind the host through it.
- `PrestoPageTransition.Update` seeks its pair with every ease replaced by a linear one, so a page dragged in a `Carousel` stays under the finger, where an eased slide ran ahead of it. Both sides are sought to the progress of the pair's whole length, delays included, where each was sought through its own duration, so staged fades stay staged while dragged.
- `{presto:PagePush}` and `{presto:PageSlide}` with no `Edge` use `Edge.Right`, where they used `Edge.Left` and brought the next page in from the left. Write `Edge=Left` to keep that.
- `Recipes.PageFade`, `PageFadeThrough`, `PageSharedAxis`, `PageSlide` and `PagePush`, and their `Prebuilt.Pages` twins, take new optional parameters, so code compiled against an earlier version has to be rebuilt. Source that calls them recompiles unchanged.
- The DevTools panel has its own compact controls in every theme, a page of its own for springs, column titles, tooltips that explain its words and numbers, names such as `Animation 12` for timers without an id, tabular figures that no longer push the bar around, a progress bar that follows the iteration of an endless loop, and a name on each bar of a timeline's track.
- `UsePrestoDevTools` enables the engine's diagnostics at startup, so DevTools lists paused and unplayed animations made before it opened, and closing DevTools leaves diagnostics as they were before it opened.
- The DevTools bar no longer shows Presto's time per frame or its sparkline; `FrameStats.UpdateDuration` still has it.

### Fixed

- A root timer's first `DeltaTime` is 0, instead of a negative number as large as the time its engine had run.
- Creating, refreshing, reverting or clicking a `Draggable` no longer stops an entrance or another animation of its target's X or Y where it stands; a drag takes over from where the target is drawn, also when something else has moved it since.
- A `Draggable` with a `Container` created before its target's first layout waits for it before clamping, instead of shifting the target by the `ContainerPadding`.
- An `Animatable` leaves a running animation of its property alone until its first `Set` or `Fling`, and `Revert` restores the value from just before it.
- An app's own `VisualLayerManager` with an overlay layer no longer throws "Invalid size returned for Measure" when it is measured with infinite space, as in a `ScrollViewer`, after an exit ghost, `MorphText` or `Shatter` has drawn in it.
- A `Presence` exit ghost no longer jumps when a panel above it starts to slide, scale or rotate as its element leaves.
- An animation made before the engine's diagnostics were enabled is registered when it plays; it used to be missing from DevTools while it ran and then appear as ended.
- A `Swipe` row, a `Sheet`, a `PullToRefresh` or a `Reorder` list no longer takes a press that a `Draggable` or a `Transformable` inside it grabbed, which ended that drag as if it had been let go.
- A stretched timeline created a while after the engine started keeps its children's tweens in step with its playhead, where their times drifted from it and an earlier child's values could stay on show over a later one's. `Stretch` also moves a setter child by a factor too small to change its duration, as each step of a dragged slider is.
- A `Connected` flight and a keyed `AnimateSharedElement` stay in their window, where an element could fly from where one stood in another window, such as one closed within three seconds before.
- An `Accordion.Chevron` keeps its angle when its tree moves to another parent or window, where an open item's could turn back to closed.

## [0.6.0-preview.1] - 2026-12-22

Particle effects inside your own `CompositorCanvas`, with projectiles, moving emitters, color ramps and blending, drags that carry a copy out of a list with `DraggableParams.Carry`, loading skeletons on the render thread, the `Fold` recipe, connected flights between views that stay in the tree, `ImmediateRender`, and a `{presto:ReducedMotion}` binding.

### Added

- `CompositorCanvas.Emit`, which starts one emitter, or a list of them as one effect, in a canvas of the app's own and returns a `ParticleEffect`. The particles are in canvas coordinates, so they pan, zoom and clip with the content around the canvas.
- `into` on `Recipes.Confetti`, `Sparkles` and `Burst`, which plays them in a `CompositorCanvas` instead of the window's overlay, and overloads that take a canvas and a `Rect` in its coordinates instead of an anchor. `Prebuilt.Particles` has the same.
- `ParticleScene.Add(parameters, origin, finished)`, which runs a callback on the UI thread once the system's last particle dies.
- `ParticleCurve.Through`, a particle size or opacity through several stops, each an age and a value with an optional ease into it (`ParticleStop<T>`), as in `Through((0, 2), (0.25, 9), (1, 3))`.
- `EmitterParams.ColorOverLife` and `ParticleGradient`, a color ramp over a particle's life, multiplied by its color from `Colors`, so one emitter can go from white through orange to smoke. It cannot be combined with `ColorMix` or `EndColor`.
- `ParticleShape.Blend`, which draws an emitter's particles with `Add`, `Screen` or `Multiply` over each other and the controls beneath the canvas, for fire, sparks and soot. `ParticleScene.SupportsBlending` says whether the renderer can; where it cannot, they draw as `Normal`.
- `ParticleShape.Glow`, a circle that fades out towards its edge, by a `falloff` from 0 (a flat disc) to 1.
- `ImmediateRender` on `AnimationParams`, `CompositorAnimationParams`, `TimelineParams`, `DefaultsParams`, `PrestoDefaults` and `AnimationBuilder`. Set to `false`, a delayed animation leaves its targets alone until its delay ends, instead of showing its start values through it. The default, `true`, changes nothing. On the render thread it is not supported with a delay on brushes and `AnimatedText` pieces, or with a delay on a single property; `PreferCompositor` plays those on the UI thread.
- `CompositorScene.PushBlend`, which blends what a scene of your own draws, such as a laser beam.
- `EmitterParams.Along` and `EmitterPath`, which move a particle emitter along a `MotionPath` over a duration and an ease, as for a comet. With `AlignAngle`, the launch angle is measured from the path's heading, so 180 is exhaust.
- `EmitterParams.Attached`, whose live particles move with their emitter.
- `EmitterParams.InheritVelocity`, the share of a moving emitter's velocity its particles launch with. It cannot be combined with `Attached`.
- `ParticleEffect.MoveTo`, which moves an effect's emitters from the UI thread, as with a dragged control, and leaves a continuous trail.
- `CompositorCanvas.Launch`, which fires a projectile, or many as one effect: a `ProjectileHead` that flies along a path or an arc between two points, an optional trail behind it and an optional impact where it lands (`ProjectileParams`). An `arrived` callback runs on the UI thread as each head lands.
- `{presto:ReducedMotion}`, a one-way `bool` binding that is true while `ReducedMotion` or `ReduceAll` is set on `Presto.Engine` and follows every change, with `Invert` to flip it. `PrestoAvalonia.ReducedMotionBinding` is the same from code.
- `Recipes.Fold` and `FoldOut`, with `{presto:Fold}`, which unfold an element from an `Edge` as it arrives and fold it into one as it leaves, in step with `{presto:Reflow}` and with no `RenderTransformOrigin` to set.
- `Presence.IsOrigin`, which marks the element a batch's stagger starts from, and `FromOrigin` beside `Stagger` on every recipe extension, as in `{presto:Fold Stagger=30, FromOrigin=True}`.
- `DraggableParams.Carry` and `DragCarry`, which drag a copy above the whole window while the element it came from stays put, so one draggable on a list carries any of its rows out of it. `DragCarry.Source` picks the element from the visual that was pressed, `ContentTemplate` builds the copy in place of a snapshot, and `SourceOpacity` dims the source.
- `Draggable.Source` and `Draggable.Item`, the element a carry took its copy from and that element's `DataContext`, both as they were at the grab.
- `Recipes.Sheen` (`Loading.Sheen`) and `{presto:Sheen}`, a loading recipe that sweeps a band of light across an element's solid `Background`, or a shape's `Fill`. Unlike `Shimmer`, it can run on the render thread.
- `Skeleton`, attached properties for loading skeletons. While `Skeleton.IsActive` is true on a container, one band of light sweeps every `Skeleton.IsBone` control below it in phase on the render thread, and `Skeleton.Highlight` sets its color.

### Changed

- A compositor brush animation whose colors do not change, such as a gradient that only moves, compiles far fewer key frames: one for each such color, where it took 100 samples per iteration.
- The name `Background` on a `Shape` animates its `Fill`, so one animation can cover shapes and other elements.
- With `Animate.ItemLayout`, the rows a virtualizing list realizes because others were removed ease in with their neighbors, where they stood in their final slots at once.
- `ParticleCurve.From` and `To` are get-only and read the first and last stops, so `with { From = ... }` no longer compiles. Build a new curve instead.
- An emitter with a `Rate` spreads its particles over each step, where they all appeared at its end, so they no longer clump at low frame rates and a moved emitter leaves an even trail. The particles of existing emitters shift slightly.
- A `ParticleEffect`, a recipe's included, reverts with the scope it was created in, and completes when its canvas leaves the visual tree or is given another scene.
- `Recipes.Confetti`, `Sparkles`, `Burst`, `Disintegrate` and `Assemble`, and `{presto:Burst}`, end when their anchor leaves the visual tree or is hidden, itself or by an ancestor: the particles are cleared at once, and showing the anchor again starts nothing. This cuts short a burst on a row that is then deleted, confetti from a button in a dialog that closes on the same click, and an effect `into` a canvas from a game piece destroyed as it explodes. Launch these from something that stays, such as a parent, the page or the window (with `reduced`, since the default pulses the whole window), or from a `Rect` in a canvas.
- `Recipes.Confetti`, `Sparkles` and `Burst`, and their `Prebuilt.Particles` twins, take a new optional parameter, so code compiled against an earlier version has to be rebuilt. Source that calls them recompiles unchanged.
- `Recipes.Sparkles` covers a scaled or rotated anchor as it is drawn, where it covered its unscaled width and height.
- Image effects, `Distort` and glyph outlines draw through an internal render backend, which keeps Skia in one place. The public API does not change.
- A `Marquee` scrolls under reduced motion, where it used to stand still and clip its content. For a still form, hide it with `IsVisible="{presto:ReducedMotion Invert=True}"` and show another control with `IsVisible="{presto:ReducedMotion}"`.
- A `Marquee` out of view or hidden stops ticking, so the engine can idle, and goes on from where it was once it is back.
- The content of a `Sheet` or `Modal` has overlay and adorner layers of its own. Avalonia dismisses popups through them, so a flyout, menu flyout or drop-down opened in a sheet no longer closes on a press outside the sheet.
- Elements with a `Connected.Key`, `Anchor` or `AnchorAround` arrive and leave when `IsVisible` shows or hides them or an ancestor, as they do when attached or detached, so a list covered in place by a detail view gives and takes flights.
- A keyed row that a virtualizing list recycles while its item is still in the list no longer flies in when it is scrolled back.
- `Connected.DefaultMotion` and `DefaultAnchorMotion` have reduced forms: the flight lands at once and the entrance is a short fade. Entrances play around a flight that reduced motion made instant.

### Fixed

- `Connected.AnchorAround` leaves out parts that are not visible, such as the spare presenter of a `TransitioningContentControl`, which could end at a partial opacity.
- A `StaggerFrom.Target` that is the item container around a leaving element starts at that element's ghost, where it threw.
- A panel in an item container's template no longer keeps an added item's content from playing `Presence.Enter`, or splits the rows of one change into batches of one.
- `Presence.ScrollAnchor` holds when the panel has already compensated for the change, where the rows of an `Animate.ItemLayout` list eased although none had moved on screen.
- Exit ghosts, the leaving letters of `MorphText` and the pieces of `MorphGlyphs` and `Shatter` inside a `Sheet` or `Modal` are drawn in it, so they stay on their element while it slides and clip and close with it, where they were drawn over the whole window.
- An exit ghost in a nested `VisualLayerManager` stands on its element when that layer is moved or scaled, and ends when the layer is hidden or removed. Wrapping a page in one keeps its motion under the sheets and modals after it.
- `Presence` classifies content under a `VisualLayerManager` the same whether or not its overlay and adorner layers exist yet, where an earlier ghost could decide whether an element played `Initial`, `Enter` or `Exit`.
- `Recipes.Confetti`, `Sparkles`, `Burst`, `Disintegrate` and `Assemble` always use the window's own overlay, where a first effect started inside a nested `VisualLayerManager` put it there, cut off by that layer and lost with it.

## [0.5.0-preview.1] - 2026-12-20

Character effects on long text with `AnimatedText`, layered depth with `Parallax`, `Shine` and `DigitRoll`, the `Animate` triggers, `Presence` and `Motion` states on the render thread through `PrestoAvalonia.Thread`, staggers from an element or a point, and particle and morph effects that play inside a timeline.

### Added

- `AnimatedText` (`MonacoLabs.Presto.Controls`), a text control for character effects on long text. It draws as a `TextBlock` does, but each glyph is a composition visual, so animating 1,800 characters takes the UI thread about a tenth of the time it does on split text. `AddEffect` runs effects over its glyphs again when the text or its width changes, and `GlyphAt` finds the glyph under a point.
- `GlyphPiece` (`MonacoLabs.Presto.Text`), a glyph, word or line of an `AnimatedText`, which animates by name through `X`, `Y`, the scales, rotations and skews, `Opacity` and `Foreground`, on the UI or the render thread. `TextSplitter.StaggerByLine` and `LineHeightOf` take it.
- The text reveals work on an `AnimatedText`: `TextReveal.Pieces` and `Mask`, and recipes such as `{presto:CharCascade}`, play on its own lines, words or glyphs without a split, and follow `PrestoAvalonia.Thread`.
- `Parallax`, layered pictures with depth: a host's `Parallax.Scene` (a `ParallaxScene`, `{presto:ParallaxScene Pointer=24, Scroll=70, Drift=5}` in XAML) says how far the pointer, the scroll, an idle drift and the app's own `ShiftX` and `ShiftY` move the camera, and each control below it sets its `Parallax.Depth`. `Parallax.Cover` enlarges a layer just enough that its edges never show. Under reduced motion every layer stays at its layout position. `Scroll.Speed` remains for a single element.
- `PrestoAvalonia.ParallaxValue`, the camera of a `Parallax` scene as a `MotionValue`, for shadows and highlights that move with it.
- `Recipes.DepthIn` and `DepthOut`, with `{presto:Depth}`, which bring the layers of a scene in and out by their depth, and `Recipes.KenBurns`, a slow pan and zoom for a still image.
- `Shine` (`MonacoLabs.Presto.Controls`), a band of light over other content: a white glint by default, a foil or metal ink with other `Stops`. `Position` moves it, `TiltOf` has a tilted control move it, and `RestOpacity` says how much shows while that control is flat.
- `PrestoAvalonia.TiltValue`, how far `Tilt` leans a control as a `MotionValue`, and `Tilt.Over`, another element to follow the pointer over.
- `DigitRoll`, a rolling number for content that draws its own text, played by a new `Recipes.RollDigits` overload.
- `PrestoAvalonia.Thread`, an inherited attached property that has the `Animate` triggers, `Presence` arrivals and exits (held hides too), `PrestoAvalonia.AnimateExit` and `Motion` states under an element play on the render thread (`PreferCompositor` or `Compositor`). Elements arriving or leaving together with one builder share its compiled tracks. An element's states share one thread: the render thread only if it can carry all of them. Under `PreferCompositor` an element's arrivals, held exits, triggers and states play on one thread while they combine, moving to the UI thread mid-flight without a jump when one of them needs it; states and loops return afterwards. The default stays the UI thread, where split text and `Popover` always play.
- `Connected.Role` (`ConnectedRole`: `Both`, `Source` or `Destination`), which makes a key fly one way, as from a splash into the app, so a rebuilt destination shows at rest.
- `Connected.MotionOut`, the flight out of a leaving element when the arriving one sets no `Motion`.
- `Connected.AnchorAround`, which has everything in a container enter alongside a keyed flight, except the elements that are flying.
- `PrestoAvalonia.WarmUpCompositor`, which pays the first compositor animation's one-off cost up front, such as behind a splash.
- `Presence.ExitOnHide`, which plays the exits inside an element before it hides, and `Presence.HideOrder`, which times the element's own exit against them. They work on an element hidden through `IsVisible` and on the content of flyouts, context menus, `Popup`s, `Modal` and `Sheet`.
- `Presence.EnterOnShow` on the content of a flyout, context menu or `Popup` replays the entrances inside it on every open.
- `StaggerFrom.Target(element)` and `StaggerFrom.Point(x, y)`, which stagger outward from an element, animated or not, or from a point. `PrestoAvalonia.Stagger` measures controls for them.
- `StaggerFrom.Parse`, and `StaggerFrom`, `Grid` and `AutoGrid` beside `Stagger` on every recipe extension, as in `{presto:Scale Stagger=25, StaggerFrom=Last, Grid='7,5'}`.
- `Presence` arrivals can stagger from the center or the end of their batch, over a grid or a range, or from an element or a point, on an initial load too.
- `Recipes.MorphIcon` and `{presto:MorphIcon}`, which morph a `Path`'s icon into another and, with a hold, back, and the filled marks `Draws.FilledCheck` and `Draws.FilledCross`.
- `hold` on `Recipes.WriteIn`, `MorphGlyphs` and `Shatter`, which keeps the pieces when the effect completes so its timeline can be sought, reversed and joined to another with `Timeline.Sync`, until it is reverted. `WriteIn` also takes a `step`, the stagger between letters, where 0 traces them all at once. Code compiled against an earlier version has to be rebuilt.
- `timeline.AddEffect(() => Recipes.Assemble(title), position)`, which plays a particle effect as part of a timeline: started, paused, resumed, completed and undone with it. An optional `duration` reserves room for what follows.
- `ParticleEffect.Complete()`, which ends an effect at its end state: `Recipes.Assemble` leaves its block shown and `Disintegrate` hidden.
- A `duration` on `Recipes.Shatter`, `Disintegrate` and `Assemble`, so a timeline knows their length up front. `Shatter`'s goes before `hold` and defaults to `Tokens.Medium`. `Disintegrate`'s plays the same dispersal faster or slower, so its particles travel as far at any length. `Assemble`'s scales the spring to arrive 300 ms before the end, snaps any particle still moving onto its point there and closes with the 300 ms fade; a `duration` of 300 ms or less throws `ArgumentOutOfRangeException`. Without one, `Assemble` settles as before.
- A `distance` on `Recipes.Burst`, how far its sparks travel beyond the anchor's edge (default 58 DIPs), and `Distance` on `{presto:Burst}`.
- `DraggableParams.TouchHold`, how long a touch or pen has to rest on a draggable before it lifts. A touch that moves first scrolls the list around it, which is how a card dragged on both axes can sit in a scroller.
- `CanDismiss`, `Dismissing` and `Refusal` on `Modal` and `Sheet`, so an overlay can refuse to be closed by Escape, back, a tap on the scrim or a drag. `CanDismiss` is bindable, `Dismissing` is cancelable and carries a `DismissReason`, and `Refusal` is the animation the content plays when refused, as in `Refusal="{presto:Shake}"`. `IsOpen = false` and `Close()` always close.

### Changed

- The accessors of `TextReveal.Pieces` and `TextReveal.Mask` take a `Control` instead of a `TextBlock`, for `AnimatedText`. Callers recompile unchanged.
- `PrestoAvalonia.AnimateExit` returns a `ThreadedAnimation?` instead of an `Animation?`, since the exit can play on either thread. Code that only keeps, cancels or awaits it recompiles unchanged; reach the other members through its `UIThread`.
- A `Presence` arrival whose stagger depends on the whole batch (an origin other than the first element or an index, a range, `Grid`, `AutoGrid`, `Reversed` or `Ease`) plays with the batch's true total and laid-out positions, where each element counted only the arrivals so far. A plain `Presto.Stagger(30)` plays as before.
- The Avalonia packages build against Avalonia 12.2.2 and depend on Avalonia >= 12.2.2.
- A layout transition's timer carries the diagnostics origin it was started under, so DevTools shows a `Connected` flight as `Connected`.
- `Motion` states that loop forever pause while their element is hidden and resume where they stood when it shows.
- `Scroll.Smooth` eases mouse-wheel notches on macOS, Linux, Android and Firefox too, not only on Windows. Chromium browsers and Safari report a wheel as they do a touchpad, so there it keeps its native steps.
- A touch or pen press on a `Draggable` inside a `ScrollViewer` that scrolls the other way waits for a direction instead of grabbing: across the drag it scrolls the list, along it the drag starts after 10 DIPs, from where the finger is then. `OnGrab` is raised only once the drag wins, and a tap raises nothing. `Pager` does the same. A mouse, and a touch nothing else could want, still grab on the press.
- Tab and Shift+Tab stay inside an open `Modal`, where they went on to the page behind its scrim.
- A `Modal` closes the flyouts, menus and other light-dismiss popups open on its window as it opens, where they stayed open above it. A popup without light dismiss stays.
- `Recipes.Disintegrate`, `Assemble`, `Burst` and `Prebuilt.Particles.Burst` take their new optional parameter, so code compiled against an earlier version has to be rebuilt. Source that calls them recompiles unchanged.
- `Recipes.Burst` starts its sparks on the anchor's edge, aimed outward, where they started at its center, so they leave an anchor of any size. A small anchor's sparks reach farther by its radius.
- `Recipes.Scatter` and `Gather` fade `Opacity` over their whole flight with `Tokens.Ease`, while the motion keeps `Tokens.EmphasizedEase` or the given ease. Under the default overshooting ease the elements were gone about a third of the way through, so `Shatter`'s shards now stay visible until they land.

### Fixed

- A compositor animation that alternates an even number of times, as with `Loop = 1, Alternate = true`, rests on the value it started from, where it jumped to the far end as it finished.
- A compositor animation of one property draws any ease as the UI thread does: `Eases.Wiggle` stood still, an ease that starts or ends elsewhere than at 0 and 1 was drawn wrong, and a `PlaybackEase` set in `Presto.Defaults` was ignored.
- An animation of 1,000 targets or more, or one with `Composition.Overlap`, that gives a property several keyframes keeps each target on its first value until its stagger delay is over, where it was drawn at the last keyframe's from value.
- A `Swipe` row with `Dismiss` that is recycled or detached while it slides out runs its command once, after the layout pass and for the item that was swiped, where the command ran inside the list's own layout. A command that recycles the row no longer hides the item it shows next.
- A tap that closes an open `Swipe` row no longer clicks a button inside it too.
- An open `Swipe` row scrolled out of sight snaps closed, where a row with focus stayed open and kept taking Escape, and the actions of a recycled row hide at once.
- `Draggable` raises neither `OnDrop` nor `OnDropMiss` when `Stop`, `Reset` or `Revert` is called during the release, or when its target leaves the visual tree, as the row of an archived item does.
- Canceling or pausing `Recipes.Assemble`, or starting it again, while its block fades in stops or holds that fade, where it went on.
- A `ScrollViewer` no longer takes a touch away from a `Draggable` that has grabbed it, which threw the target after 5 DIPs.
- `Tilt` no longer flickers with the pointer near an edge, where the tilt turned the control out from under it.
- A compositor fade started as its control attaches, or as it comes out of an opacity hold, is no longer dropped when the control has an opacity of its own.
- A `PrestoPageTransition` on the render thread finishes when another compositor animation takes over its hosts, where its task never completed.
- Reverting a compositor animation no longer stops another one that has taken over some of its properties.
- Under a staggered delay on several compositor targets, a property with a delay of its own keeps its own timing on every target, where each target repeated the first one's.
- A held `Presence` hide shown again during its exit's delay shows at once, and one on split text ends when its scope is reverted, where the element stayed held visible.
- The pieces of `Recipes.MorphGlyphs` follow the opacity of their block, where they showed at full opacity over a faded one.
- `Animate.OnTapped`, `OnChanged` and `OnCue` return the element to its base values under `PrestoDefaults.ReduceAll`, where they left it at the animation's end.
- The particles of `Recipes.Disintegrate` and `Assemble` lie on the letters of a block scaled by a `Viewbox` or a transform, where they formed the word at its unscaled size.
- The pieces of `Recipes.MorphGlyphs` are no longer cut off at an edge when a nested `VisualLayerManager` does not sit at its parent's origin.
- The `Sine` and `Back` eases are exact at both ends, where a tween could rest a rounding error off its value and keep an effect such as `Distort.Turbulence` on.
- Entering a `Motion` state that animates a brush while an image, visual or drawing brush is drawn shows the state's brush at once, on either thread, while its other properties tween, where the hover threw from the input handler.
- On the UI thread, a `Presence` exit played back over a finished arrival rests where the arrival ended, for every property the arrival animated, where it rested at the element's base values, or at identity for a transform. The render thread already did so.
- Reverting a `Draggable` that was never dragged, or resetting one whose axes already read 0, writes nothing, so beside an `AnimateLayout` move it no longer logs the warning about mixing threads on one element. Reverting a scope no longer reverts an `Animatable`'s animations a second time.
- A `PullToRefresh` detached mid-refresh stops its spin and stops following `ReducedMotion`, where the engine kept it alive. Attached again while the refresh runs, it follows the current flag.
- A compositor animation, `TextSplitter`, `Draggable` or `Transformable` used again after its scope dropped it (driving its visual again, `Refresh`, `Enable`) is reverted with that scope again, as a timer already was, unless the scope was reverted or refreshed in between.
- `Recipes.MorphGlyphs` turns off its block's `ClipToBounds` while it morphs, so a wide character morphing into a narrow one in a block that sizes to its text is no longer cut off at the right. Whatever clips the block still clips the pieces.

## [0.4.0-preview.1] - 2026-12-18

Lottie playback declared on the view and run on the render thread by default, and split text laid out in lighter controls.

### Added

- `TextPiece` (`MonacoLabs.Presto.Text`), the control a split lays out the text of each line, word, space and character in.
- `LottieView.Playback` says what the view plays by itself while it is attached: a `LottiePlayback` (`{presto:LottiePlayback}` in XAML) with `Segment`, `Loop`, `Reverse`, `Speed` and `Thread`. It runs on the render thread by default, starts over when `Playback` or `Composition` changes, and pauses while hidden. `RestartPlayback` replays it, and `PlaybackCompleted` reports its end.

### Changed

- Split text is laid out in `TextPiece` controls instead of `TextBlock`s. They draw the same, but shape once per change and share one shaped layout among identical pieces: splitting 2,300 characters by character and laying them out takes well under half the time it did, a resize re-split about half, and the split holds about 40% less memory. Code that cast pieces to `TextBlock`, and styles that reached them through a `TextBlock` selector, now target `TextPiece` (`presto|TextPiece` in XAML).

### Removed

- `LottieView.RenderThread` and `LottieView.PlayOnRenderThread`: set `LottieView.Playback`, which plays on the render thread by default.
- `LottieView.StopRenderThread`: set `LottieView.Playback` to null, which holds the frame reached.

### Fixed

- `{presto:PlayLottie}` on `Animate.OnAttached` plays a composition that arrives after the attach or changes later, and one with a `Segment` no longer throws when the view has no composition.
- A `.lottie` archive whose manifest names an initial or active animation it does not list throws `FormatException`, as other invalid files do, not `ArgumentException`.
- Split text pieces draw at the block's own size, weight and color under an app-wide `TextBlock` style instead of the style's, which had made the text jump at revert.
- A split block with a `LineHeight` keeps its height instead of collapsing to one line's, and its lines keep the block's baselines.
- A split block splits again when its font changes, as by a class swap, so its line breaks follow; moving it out of the visual tree and back does not split it again.

## [0.3.0-preview.1] - 2026-12-13

A hardening release: fixes from a review of all four packages for hangs, leaks, state and input defects, allocations and cross-thread safety.

### Added

- `MotionValue`, `ParticleShape` and `SceneText` implement `IDisposable`. A time-driven `MotionValue` registers with the current scope and is released with it; disposing a `ParticleShape` frees only a bitmap `FromGeometry` made.

### Changed

- `Inertia` throws `ArgumentOutOfRangeException` for a `TimeConstant` or `RestDelta` that is zero, negative or not finite.
- `LottieComposition` rejects a file with a non-positive width or height, or an out point before its in point, with `FormatException`.
- A `SplitFlap` `Charset` keeps the first of any repeated character, and a null `Charset` reads as empty.
- `Draggable` starts a mouse drag from the left button only.
- `EaseParser.TryParse` returns `false` for an ease whose arguments are out of range instead of throwing.
- Additive number, color and complex tweens tick without allocating; an empty `ParticleScene` and a `ScrollViewer` with no observers let the engine sleep; Lottie builds one Skottie animation per load; a looping `Pager` re-arranges only when a slide changes column; the DevTools overlay repaints only when what it polled changed.

### Fixed

- Hangs: the bounce eases given a time outside 0–1 (an overshooting ease composed with one, an unclamped `Map`), a jelly text warp after a long stall or suspend, an inertia rebound with a very low `BounceStiffness`, and a `SplitFlap` with repeated `Charset` characters or a `FlipDuration` lowered to zero mid-flip.
- `Timer.Settle` always resolves its task, including from the target with a small velocity, and an underdamped settle ends when the spring settles rather than at its first crossing of the target.
- The Avalonia frame source no longer stalls when the window holding the pending frame request closes, prefers an open window that is not minimized, and ignores zero, negative and non-finite frame intervals. `StopwatchFrameSource` keeps pumping after a frame callback throws.
- Leaks of native bitmaps, draw operations and subscriptions in `Distort`, the image controls, visual snapshots, exit ghosts, presence batches, `MotionTracker`, `ProgressRing`, `Marquee`, `Sheet`, text on a path and swipe tracking. A zero-duration animation or `Presto.Set` that completes inside the call detaches its tweens and reports its end to diagnostics.
- Animations created in a `Scope` after `AddOnce` or `KeepTime` are reverted on `Refresh`, and two animations sharing an `Id` compose as separate animations.
- Color strings: HSL hues outside 0–360 wrap, `rgb`/`hsl` prefixes match in any case, surrounding whitespace is ignored and malformed strings are rejected; a string containing `=` is no longer read as a relative value unless it starts with `+=`, `-=` or `*=`.
- Plain-object targets animate `long`, `short`, `byte` and `decimal` members, and a zero-duration additive animation writes its value.
- `Transformable` no longer locks out mouse panning, or starts a phantom pinch, after a press at rest released elsewhere. `Draggable` keeps its drag when a second finger lifts.
- A `ScrollViewer` observer no longer sticks in the pressed state when a press is released outside it, or throws when an observer is removed during an update.
- `Sheet` no longer throws when dragged before its first arrange, follows an `Anchor` changed while open, and presents again when attached while open.
- A stroke drawn in reverse (`"1 0"`) or past its ends by an overshooting ease stays dashed instead of flashing the whole contour.
- A `FilteredImage` source transition runs to the end of its animation rather than stopping the first time an overshooting ease passes 1.
- Brush tweens accept a gradient with no stops and an endpoint that is not a brush; `Tilt` ignores a zero-sized control.
- `Follow`, `Selection` and `Ripple` work before `UsePresto()` has run.
- Non-looping render-thread Lottie playback draws its last frame.
- Compositor scenes run under their own engine with defaults captured on the UI thread, revert their scope on a late detach, and survive scene swaps and moves between canvases. `Cue<T>` subscriptions and `Presto.Delay` cancellation are safe across threads.
- DevTools closes with its window, restoring diagnostics and engine speed; scrubbing across a selection change resumes the root it paused; values follow in-place retargets.
- A compositor animation's and a layout transition's timing (`CurrentTime`, `Progress`, `OnComplete`, `Then`) now runs from the frame that starts it drawing rather than from the call, which on a page whose first layout and render took 100–200 ms had made callbacks fire early, cut off the end of brush and opacity runs, and jumped the drawing forward at the next pause or seek.

## [0.2.0-preview.1] - 2026-12-06

### Added

- A `BackdropBlur` shorthand (`PrestoKeys.BackdropBlur`, `.BackdropBlur(radius)`) that animates a blur on Avalonia 12.2's `Visual.BackdropEffect`, frosting whatever is drawn behind a visual.
- `Modal.BackdropBlur` blurs whatever lies behind the scrim while the modal is open, with no reference to the control behind.
- `FontVariations` (Avalonia 12.2's variable-font settings) animates axis by axis, an axis missing from one end taking the font's default. Glyph outlines and outline split pieces are read at the variable instance, and an outline piece redraws when its own `FontVariations` changes, so a staggered weight wave shows on Skia, which draws text at the default instance. `"TextElement.FontVariations"` and the other `TextElement` text properties resolve on any element.
- Compositor animations carry brush properties: `AnimateOnCompositor`, `AnimationThread.Compositor` and `PreferCompositor` animate any `IBrush` property (`Background`, `Foreground`, `BorderBrush`, `Fill`…) to a color or a solid, linear, radial or conic gradient brush on Avalonia 12.2's composition brushes, drawing what the same animation draws on the UI thread and leaving an ordinary brush on completion. `OpacityMask` and image, visual and drawing brushes stay on the UI thread.

### Changed

- The Avalonia packages build against Avalonia 12.2.0 and depend on Avalonia >= 12.2.0.
- A brush tween keeps the end brush's `Transform`, `TransformOrigin` and `RelativeTransform` (new in Avalonia 12.2) instead of dropping them, so a rotated or scaled gradient no longer snaps unrotated on its first frame.

### Fixed

- A simulated bold or oblique glyph outline matches the ink Avalonia 12.2 draws, where DirectWrite or fontconfig simulates the face.
- Dragging to reorder a `ListBox` no longer jumps an extra slot (or, in a long virtualized list, many) when Avalonia 12.2 scrolls the re-selected item into view.

## [0.1.0-preview.1] - 2026-10-22

The first public preview. All four packages ship together at the same version and depend on each other exactly.

### Core engine (`MonacoLabs.Presto`)

- An anime.js v4.5.0-derived engine with no UI dependency: [timers](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#timers), animations, [timelines](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#timelines) and full [playback control](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#playback-control), with the timing model covered by suites ported from upstream.
- [Values](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#values), [keyframes](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#keyframes), [stagger](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#stagger) and the full [ease set](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#eases), including springs and a string parser.
- [Animatable](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#animatable), [scope](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#scope) and [inertia](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#inertia).
- Trim- and NativeAOT-compatible; see [Trimming and NativeAOT](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#trimming-and-nativeaot).

### Avalonia bridge (`MonacoLabs.Presto.Avalonia`)

- Controls as first-class targets through a typed fluent builder and from XAML; see [Avalonia setup](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#avalonia-setup) and [From XAML](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#from-xaml).
- [Draggable](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#draggable) with drag to reorder, [onScroll](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#onscroll), [shapes](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#shapes) and [split text](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#split-and-scramble-text).
- [Render-thread](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#render-thread) animation, including layout and connected animations.
- [Lifecycle animations](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#lifecycle-animations), [state motion](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#state-motion) and [reduced motion](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#reduced-motion) support.

### Controls (`MonacoLabs.Presto.Controls`, in the bridge package)

- Sheets, drawers, modals, toasts, pagers, pull to refresh, a progress ring, split-flap boards and a [marquee](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#marquee).
- Image controls for [effects](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#effects) (image filters, pixel transitions) and [sprite sheets and image sequences](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#sprite-sheets-and-image-sequences).
- [Recipes](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#recipes): motion tokens, [page transitions](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#page-transitions), ripple, confetti and bursts.

### Lottie (`MonacoLabs.Presto.Avalonia.Lottie`)

- [Lottie](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#lottie) playback through SkiaSharp.Skottie: a `LottieView` whose frame Presto animates.

### DevTools (`MonacoLabs.Presto.Avalonia.DevTools`)

- An in-app overlay that lists running animations and timers with a transport bar, a scrub track, tween tables, ease thumbnails and target highlighting.
