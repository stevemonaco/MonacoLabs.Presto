---
id: CORE-ANIMATION
title: Animation and tweens
package: MonacoLabs.Presto
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto/Animation.cs
  - MonacoLabs.Presto/AnimationParams.cs
  - MonacoLabs.Presto/Tween.cs
  - MonacoLabs.Presto/TweenParams.cs
  - MonacoLabs.Presto/TweenSnapshot.cs
  - MonacoLabs.Presto/TimerTweens.cs
  - MonacoLabs.Presto/Core/Renderer.cs
  - MonacoLabs.Presto/Presto.cs
types:
  - Animation
  - AnimationParams
  - Tween
  - TweenParams
  - TweenSnapshot
  - TimerTweens
tests:
  - AnimationsTests
  - TweensTests
  - ParametersTests
  - FunctionBasedValuesTests
  - ValuesTests
  - KeyframesTests
  - ControlsTests
  - IntrospectionTests
  - CallbacksTests
  - TargetsTests
  - SpringTests
  - LeaksTests
  - DiscreteValuesTests
  - ReducedMotionTests
  - PropertyNamingTests
  - ImmediateRenderTests
  - AllocationTests
  - SpringMomentumTests
  - AnimationBuilderTests
upstream:
  - src/animation/animation.js
  - tests/suites/animations.test.js
  - tests/suites/tweens.test.js
  - tests/suites/parameters.test.js
  - tests/suites/function-based-values.test.js
  - tests/suites/leaks.test.js
depends:
  - CORE-TIMER
  - CORE-VALUES
  - CORE-TARGETS
  - CORE-EASES
  - CORE-KEYFRAMES
  - CORE-COMPOSITION
  - CORE-STAGGER
  - CORE-REDUCED
---

# Animation and tweens

## Purpose

An `Animation` is a timer (CORE-TIMER) that resolves its parameters into one `Tween` per target, property and keyframe, then derives its own delay and duration from those tweens. This spec covers how the parameters become tweens, how a tween renders, and the animation-level controls `Refresh`, `Revert` and `Stretch`. Keyframes are CORE-KEYFRAMES, composition between tweens is CORE-COMPOSITION, value parsing is CORE-VALUES. The `AnimationParams` indexer takes a `PropertyKey` (CORE-TARGETS). Also specifies `Timer.Tweens`, `Presto.Animate` and `Presto.Set`.

## Requirements

### Construction

- **CORE-ANIMATION-001** — When `Presto.Animate` is called, the animation shall build one tween per parsed target, per property and per keyframe, then initialize itself and raise the owner engine's `TimerCreated`.
  - Tests: `TargetsTests.AnimatingASingleObjectBuildsOneTween`, `TargetsTests.AnimatingAnArrayBuildsOneTweenPerTarget`, `TargetsTests.AnimatingNestedArraysFlattensThem`, `HostHookTests.TimerCreatedFiresAfterInit`
- **CORE-ANIMATION-002** — When the targets parse to nothing, the animation shall build no tweens.
  - Tests: `TargetsTests.AnimatingNullHasNoTargets`
- **CORE-ANIMATION-003** — The animation shall order its tweens by target, then by property in declaration order, then by keyframe, and `Tweens` shall enumerate them in that order without allocating.
  - Tests: `IntrospectionTests.ChildrenAndTweensEnumerateInOrderWithoutAllocating`, `KeyframesTests.GeneralKeyframesInheritTheInstanceParameters`
- **CORE-ANIMATION-004** — When the same property is assigned twice through the indexer, the parameters shall keep its first position with the last value.
  - Tests: `AnimationBuilderTests.DuplicatePropertyKeepsItsFirstPositionWithTheLastValue`
- **CORE-ANIMATION-005** (inherited) — When the indexer getter reads a property that was never assigned, it shall throw `KeyNotFoundException`.
  - Tests: `AnimationsTests.ReadingAPropertyThatWasNeverAssignedThrows`
- **CORE-ANIMATION-006** — The animation shall key each tween by the canonical property name the first claiming adapter returns, so every spelling of one property composes against the others.
  - Tests: `PropertyNamingTests.ATypedPropertyOverridesATweenDeclaredByName`, `PropertyNamingTests.ANamedPropertyOverridesATweenDeclaredByHandle`
- **CORE-ANIMATION-007** — The animation's `Id` shall be the `Id` parameter, or else a process-wide sequence number as a string.
  - Tests: `AnimationsTests.TheIdIsTheParameterOrElseTheNextAnimationNumber`
- **CORE-ANIMATION-008** — When no tween is built, the animation shall have a `Constants.MinValue` duration and zero iterations, and complete on its first frame.
  - Tests: `AnimationsTests.CompletesInstantlyIfNoAnimatablePropsProvided`

### Settings resolution

- **CORE-ANIMATION-009** — When a setting (`Duration`, `Delay`, `Ease`, `PlaybackEase`, `Modifier`, `Composition`, `PreserveVelocity`, `OnRender`, timer settings) is null, the animation shall take it from its parent timeline's defaults, or else from its owner engine's `Defaults`.
  - Tests: `TimelinesTests.DefaultParametersAreInheritedByChildren`
- **CORE-ANIMATION-068** — `ImmediateRender` shall be the first value set among: the animation's own, the parent timeline's `TimelineParams.ImmediateRender`, the timeline's `Defaults`, the owner engine's `Defaults` (a scope's while it executes).
  - Tests: `ImmediateRenderTests.TheValueComesFromTheParamsThenTheTimelineThenItsDefaultsThenTheEngines`, `ImmediateRenderTests.AScopesDefaultsApplyToWhatItCreates`
- **CORE-ANIMATION-080** — `PreserveVelocity` shall decide whether a spring that takes over a moving property keeps its speed (CORE-COMPOSITION-062), and shall be off when neither the animation nor its defaults set it; a reduced form that sets it shall override it.
  - Tests: `SpringMomentumTests.TheSettingComesFromTheCallThenTheDefaults`, `SpringMomentumTests.AReducedFormCanTurnItOff`, `AnimationBuilderTests.EveryTimerSettingAndCallbackMatchesTheIndexer`
- **CORE-ANIMATION-081** — `Presto.Set` and an animation collapsed by `ReduceAll` shall ignore `PreserveVelocity`.
  - Tests: `SpringMomentumTests.SetIsUnaffected`, `SpringMomentumTests.ReduceAllStillLandsAtOnce`
- **CORE-ANIMATION-010** — When a property's value is a `TweenParams`, its non-null settings shall override the animation's for that property.
  - Tests: `ParametersTests.SpecificPropertyParameters`, `TweensTests.ProperlyAssignSpecificTweenProperties`
- **CORE-ANIMATION-011** — When `Composition` is unset and the animation has 1000 targets or more, its tweens shall use `Composition.Overlap`.
  - Tests: `AnimationsTests.AThousandTargetsOverlapUnlessACompositionIsSet`
- **CORE-ANIMATION-012** — When a value, duration, delay or ease is a `FunctionValue`, the animation shall evaluate it per target with the target, its index and the target count, reading numeric strings as numbers.
  - Tests: `FunctionBasedValuesTests.BasicFunctionBasedValues`, `FunctionBasedValuesTests.FunctionBasedStringValuesAreConvertedToNumbers`
- **CORE-ANIMATION-013** — When a function-based value returns a from/to pair, the tween shall use it as its from and to values.
  - Tests: `FunctionBasedValuesTests.FunctionBasedValuesReturningFromToArrayValues`, `FunctionBasedValuesTests.FunctionBasedValuesInsideFromToArrayValues`
- **CORE-ANIMATION-014** — When a function-based value returns a `TweenParams` with a `To`, the tween shall take its `To` and its settings, `Modifier` and `TextModifier` included, as if the property had been declared in object form, so each target can have its own.
  - Tests: `FunctionBasedValuesTests.AFunctionReturningTweenParamsGivesEachTargetItsOwnModifiers`
- **CORE-ANIMATION-015** — When a value is a `ChainedFunctionValue`, the animation shall pass it the previous keyframe's tween, or in a timeline the latest sibling tween of the same timeline on that property.
  - Tests: `FunctionBasedValuesTests.ChainedFunctionValuesInKeyframesReadThePreviousKeyframeEndValue`, `FunctionBasedValuesTests.ChainedFunctionValuesOnTimelineChildrenReadThePreviousChildEndValue`
- **CORE-ANIMATION-016** — When a duration or delay resolves to something that is not a number, the animation shall read it as 0.
  - Tests: `AnimationsTests.ANonNumericDurationOrDelayReadsAsZero`
- **CORE-ANIMATION-017** — When the animation's `Ease` is a `Spring`, every tween's duration shall be the spring's settling duration whatever `Duration` says, except one that keeps the speed it takes over (CORE-COMPOSITION-067), and the spring shall report its completion to this animation unless every tween plays a thrown copy of it (CORE-COMPOSITION-068).
  - Tests: `SpringTests.SpringEaseOverridesTheAnimationDurationParameter`, `SpringTests.SpringEaseParametersAffectTheAnimationDuration`
- **CORE-ANIMATION-018** — When a tween's own ease is a `Spring`, that tween's duration shall be the spring's settling duration, or the thrown copy's when it keeps the speed it takes over (CORE-COMPOSITION-067).
  - Tests: `SpringTests.SpringEaseOverridesTheTweenDurationParameter`
- **CORE-ANIMATION-019** — When `PlaybackEase` is set and `Ease` is not, the tweens shall default to linear, while a tween that declares its own ease keeps it.
  - Tests: `KeyframesTests.ArrayKeyframesWithPlaybackEase`
- **CORE-ANIMATION-020** — While `PlaybackEase` is set, the animation shall ease its whole playhead, delays included, through it.
  - Tests: `ParametersTests.PlaybackEaseOnAnimation`

### Values

- **CORE-ANIMATION-021** — When a property is given a bare value, its tween shall run from the target's current value to that value.
  - Tests: `ValuesTests.TweenEndValueTypes`, `TweensTests.SingleTweenTimings`
- **CORE-ANIMATION-022** — When a `TweenParams` has a `From` and no `To`, its tween shall run from `From` to the target's current value.
  - Tests: `ValuesTests.FromAndFromToValues`
- **CORE-ANIMATION-023** — When a property's value is an array of plain values, one value shall be a to value, two a from/to pair, and more than two a from/to first keyframe followed by one keyframe per remaining value.
  - Tests: `KeyframesTests.AnArrayOfOneRawValueIsASimpleValue`, `KeyframesTests.AnArrayOfTwoRawValuesBecomesFromToValues`, `KeyframesTests.TheFirstOfMoreThanTwoRawValuesIsUsedAsAFromValue`, `ValuesTests.FromToValuesShorthand`
- **CORE-ANIMATION-024** — When a to value carries a relative operator (`+=`, `-=`, `*=`), it shall apply to the tween's from value; a relative from value shall apply to the previous sibling's to value, or else to the target's original value, as they stand when the tween resolves its ends.
  - Tests: `ValuesTests.RelativeValuesWithOperators`, `ValuesTests.RelativeFromValues`, `ValuesTests.RelativeFromToValues`, `ValuesTests.RelativeValuesInsideKeyframes`, `ImmediateRenderTests.ARelativeFromAppliesToTheSiblingLiveAtTheStart`
- **CORE-ANIMATION-025** — When a from value has no unit, it shall take the unit of the previous sibling, or else of the target's original value; when the two ends' units still differ, the from value shall be converted to the to value's unit (CORE-VALUES).
  - Tests: `UnitsTests.ShouldMatchAnyUnitsFromOriginalValues`, `UnitsTests.ConvertsAngleUnitsAgainstTheOriginalValue`, `KeyframesTests.ArrayKeyframesInheritUnitsFromTheKeyframeBeforeThem`
- **CORE-ANIMATION-026** — When the two ends are of different kinds, the animation shall promote the simpler end: a number to every channel of a complex value, a number to a unit value, and a non-color to a color with zeroed channels.
  - Tests: `AnimationsTests.TheSimplerEndIsPromotedToTheOthersKind`
- **CORE-ANIMATION-027** — When two complex ends have different numbers of channels, the shorter one shall be padded with zeros and take the longer one's strings.
  - Tests: `AnimationsTests.TheShorterComplexEndIsPaddedWithZerosAndTakesTheLongersStrings`
- **CORE-ANIMATION-028** — While the animation is a timeline child, a tween without a from value whose previous sibling belongs to the same timeline shall start from that sibling's end value.
  - Tests: `TimelinesTests.TimelineValues`, `TimelineCallbacksTests.TimelineMixSetAndAdd`
- **CORE-ANIMATION-029** — When the property is discrete, its tween shall run one channel from 0 to 1 and write the from or to object whole, switching by the `TweenParams.Discrete` rule or else the property's own rule.
  - Tests: `DiscreteValuesTests.ABoolSwitchesHalfwayByDefault`, `DiscreteValuesTests.EachRuleSwitchesAtItsOwnPoint`
- **CORE-ANIMATION-030** — When a discrete property is given `Composition.Additive` or `Composition.Offset`, the constructor shall throw `ArgumentException`.
  - Tests: `DiscreteValuesTests.AdditiveThrows`, `DiscreteValuesTests.OffsetThrows`
- **CORE-ANIMATION-031** — When an `Inertia` or `Projectile` is a keyframe or part of a from/to pair, or targets a color or complex property, the constructor shall throw `ArgumentException`.
  - Tests: `InertiaTests.AnInertiaInAKeyframeArrayThrows`, `InertiaTests.AColorPropertyThrows`
- **CORE-ANIMATION-032** — When a `TweenParams` has a `TextModifier`, the tween shall write the string it returns for the current number instead of the composed value.
  - Tests: `FunctionBasedValuesTests.TextModifiersWriteStringsAndSettleOnTheValueAtOne`

### Timing

- **CORE-ANIMATION-033** — The animation shall start each tween at its delay after the previous keyframe's end, apply the animation delay to the first keyframe only, and move the earliest first-tween start out of the tweens into its own `Delay`, so `Duration` excludes it.
  - Tests: `TweensTests.SingleTweenTimings`, `TweensTests.KeyframesTweenTimings`, `AnimationsTests.TweensTimingInheritance`, `KeyframesTests.TheFirstKeyframeDelayIsTransferredToTheAnimationDelay`
- **CORE-ANIMATION-034** — The animation's `IterationDuration` shall be the latest tween end, never below `Constants.MinValue` once the delay is moved out, and its `Duration` the iterations with their loop delays, or `Constants.MinValue` when that is not above 0 or is NaN.
  - Tests: `AnimationsTests.TweensTimingInheritance`, `ParametersTests.ZeroDurationAnimationWithInfiniteLoop`, `ParametersTests.ZeroDurationAnimationWaitsOutItsDelay`
- **CORE-ANIMATION-035** — When a tween's duration is 0, the animation shall give it `Constants.MinValue`, so it writes its end value on its first render.
  - Tests: `ParametersTests.ZeroDurationAnimation`, `AnimationsTests.AnimateTheProgressOfAnAnimationWithZeroDurationTweens`
- **CORE-ANIMATION-079** — When a tween's duration is negative or NaN, it shall count as 0 (see CORE-TIMER, "A negative duration counts as 0").
  - Tests: `TimingsTests.ANegativeOrNaNDurationPlaysAsZero`, `TimingsTests.ANegativeTweenDurationIsZeroAmongOtherKeyframes`
- **CORE-ANIMATION-066** — When an animation with a `Constants.MinValue` duration has a `Delay`, it shall hold its start values through the delay and land, firing `OnComplete` once, when the delay ends; without a delay it lands synchronously (CORE-TIMER-038).
  - Tests: `ParametersTests.ZeroDurationAnimationWaitsOutItsDelay`, `ParametersTests.ZeroDurationAnimation`
- **CORE-ANIMATION-036** — The animation shall round tween start, end and duration times to 12 decimals.
  - Tests: `KeyframesTests.ArrayBasedKeyframesWithFloatingPointDurations`, `ValuesTests.RendersNextKeyframeAtExactBoundaryWhenOffsetHasFloatRoundingDrift`
- **CORE-ANIMATION-037** — The animation shall place each tween's absolute start and end at its own offset plus its parent's offset plus the tween's local times.
  - Tests: `IntrospectionTests.TweenSpanGettersMatchTheTimelinePosition`

### Rendering

- **CORE-ANIMATION-038** — When the animation renders, each live tween shall write `Modifier(lerp(from, to, Ease(t)))`, `t` being its clamped time since its start over its duration.
  - Tests: `AnimationsTests.ValuesEndAtTheirCorrectEndPositionWhenSeeked`, `AnimationsTests.ValuesEndAtTheirCorrectStartPositionWhenSeekedInReverse`, `TweensTests.SimpleTweenEase`
- **CORE-ANIMATION-039** — The modifier shall apply to every interpolated number before it is written: plain numbers, unit values, each channel of a complex value and each channel of a color.
  - Tests: `ParametersTests.Modifier`
- **CORE-ANIMATION-040** — The animation shall write a number value unrounded, and round unit and complex values to `Globals.Precision` (4) decimals on frames strictly between progress 0 and 1.
  - Tests: `AnimationsTests.NumbersAreWrittenUnroundedAndUnitAndComplexValuesToFourDecimals`
- **CORE-ANIMATION-041** — When a frame wrote at least one tween at a current time above 0, the animation shall invoke `OnRender` once after the tweens, unless callbacks are muted.
  - Tests: `CallbacksTests.OnRenderOnAnimation`
- **CORE-ANIMATION-042** — When `Autoplay` is false and a tween has an explicit from value, construction shall write the from values and invoke `OnRender` once; while `ImmediateRender` is false it shall do neither.
  - Tests: `CallbacksTests.OnRenderWithAutoplayFalse`, `ImmediateRenderTests.WithAutoplayFalseCreationNeitherWritesNorInvokesOnRender`
- **CORE-ANIMATION-067** — While `ImmediateRender` is false, the animation shall not write a property, forced renders and time jumps included, until the playhead reaches that property's first tween, each target's and property's own delay included; from then on, backward seeks included, it shall render as it does while true, until `Reset` or `Restart` makes every property wait again.
  - Tests: `ImmediateRenderTests.ADelayedFromLeavesTheTargetAloneUntilItsDelayEndsAndThenRendersAsUsual`, `ImmediateRenderTests.WithoutADelayTheFirstWriteIsTheFirstFrame`, `ImmediateRenderTests.ATimeJumpInsideTheDelayWritesNothingAndOnePastItLandsOnTheEnd`, `ImmediateRenderTests.ASeekBeforeTheStartWritesOnlyOnceTheTweenHasRendered`, `ImmediateRenderTests.EachTweenWaitsForItsOwnStart`, `ImmediateRenderTests.KeyframesWaitForTheFirstOneAndThenRunAsUsual`, `ImmediateRenderTests.LoopsWriteTheirStartValuesAfterTheFirstIteration`, `ImmediateRenderTests.ASeekIntoALaterIterationReachesEveryTween`, `ImmediateRenderTests.ThePlaybackEaseDecidesWhenATweenIsReached`
- **CORE-ANIMATION-069** — While `ImmediateRender` is false and the animation plays reversed, a property shall be reached at the end of its last tween; reversing it midway shall reach nothing the playhead has not.
  - Tests: `ImmediateRenderTests.AReversedAnimationStartsFromItsLastTween`, `ImmediateRenderTests.ReversingMidwayStartsNothingThePlayheadHasNotReached`
- **CORE-ANIMATION-070** — An internal render, or moving the animation to another target before a property is reached, shall not count as reaching it.
  - Tests: `ImmediateRenderTests.AnInternalSeekDoesNotCountAsAWrite`, `ImmediateRenderTests.RetargetingBeforeTheStartWritesNothing`
- **CORE-ANIMATION-071** — While `ImmediateRender` is false, a zero-duration animation shall write its end value when its delay ends, or at once without one.
  - Tests: `ImmediateRenderTests.SettersLandWhenTheirDelayEndsAndAtOnceWithoutOne`
- **CORE-ANIMATION-073** — While `ImmediateRender` is false, a root animation shall resolve a property's implicit from value, relative from value, a unitless from value's unit and its relative to values when the property is reached (CORE-ANIMATION-067). It shall resolve them against the target and the property's replace siblings as they stand then, chain the property's later keyframes again, and then compose the property (CORE-COMPOSITION-046).
  - Tests: `ImmediateRenderTests.AnImplicitFromIsReadWhenThePropertyIsReached`, `ImmediateRenderTests.AQueuedMoveTakesOverFromWhereTheEarlierOneStands`, `ImmediateRenderTests.ARelativeToAppliesToTheValueReadAtTheStart`, `ImmediateRenderTests.ARelativeFromAppliesToTheSiblingLiveAtTheStart`, `ImmediateRenderTests.LaterKeyframesChainOffTheStartValue`, `ImmediateRenderTests.AUnitlessFromTakesTheUnitReadAtTheStart`, `ImmediateRenderTests.AnAdditiveTweenThatCreatesItsGroupAtTheStartTakesTheValueThen`
- **CORE-ANIMATION-074** — The values resolved at a property's first reach shall be kept through `Reset`, `Restart`, loops and seeks.
  - Tests: `ImmediateRenderTests.RestartReplaysTheValuesReadAtTheFirstStart`
- **CORE-ANIMATION-075** — An `Inertia` or `Projectile` tween, a timeline child, and an animation moved to another target before a property is reached shall resolve their ends at creation, whatever `ImmediateRender` says.
  - Tests: `ImmediateRenderTests.AnInertiaReadsItsStartAtCreation`, `ImmediateRenderTests.ATimelineChildResolvesWhenItIsAdded`, `ImmediateRenderTests.RetargetingBeforeTheStartKeepsTheResolvedValues`
- **CORE-ANIMATION-076** — A function value shall be evaluated at creation; a relative value it returns shall apply when the tween resolves its ends.
  - Tests: `ImmediateRenderTests.AFunctionIsEvaluatedAtCreationAndTheRelativeValueItReturnsAppliesAtTheStart`
- **CORE-ANIMATION-077** — Until a property is reached, `GetFrom` and `GetTo` shall report the ends resolved at creation.
  - Tests: `ImmediateRenderTests.GetFromReportsTheCreationValueUntilTheStart`
- **CORE-ANIMATION-043** — The animation shall frame-throttle rendering by its `FrameRate` and scale it by its `PlaybackRate` as any timer does.
  - Tests: `ParametersTests.FrameRateThrottlesAnimationRendering`, `ParametersTests.PlaybackRateOnAnimation`, `AnimationsTests.AdvancesByOneFrameImmediatelyAfterBeingPlayed`

### Set

- **CORE-ANIMATION-044** — When `Presto.Set` is called, the animation shall build every tween as a from/to pair of the given value with a `Constants.MinValue` duration and `Composition.Overlap` unless set, and start at once so the values are written before it returns. An ease or duration, whether the animation's, a value's own or a default, shall change neither, and a value with settings of its own (a `TweenParams`) shall set its `To`. A function value is resolved once per target, and one that returns an array (a from/to pair or keyframes) sets its last item.
  - Tests: `UtilsTargetsTests.SetObjectProperties`, `UtilsTargetsTests.SetWritesTheToValueOfAFunctionReturningAFromToPair`, `UtilsTargetsTests.SetObjectPropertiesToSpecificUnit`, `UtilsTargetsTests.SetWritesAtOnceAndLeavesASpringAlone`, `DiscreteValuesTests.SetWritesABoolAndAnEnum`
- **CORE-ANIMATION-072** — `Presto.Set` shall ignore `ImmediateRender`.
  - Tests: `ImmediateRenderTests.PrestoSetWritesAtOnceWhateverImmediateRenderSays`
- ~~**CORE-ANIMATION-045**~~ — Removed: `Presto.Set` now raises `TimerCreated` (CORE-PRESTO-019).

### Refresh

- **CORE-ANIMATION-046** — When `Refresh` is called, every tween with a function-based from or to value shall re-evaluate it against the target's current state.
  - Tests: `ControlsTests.RefreshAnAnimation`, `ControlsTests.RefreshAnAnimationFromValue`, `ControlsTests.RefreshAnAnimationFromValueInObjectForm`, `ControlsTests.RefreshAnAnimationWithFromToValues`, `DiscreteValuesTests.RefreshReReadsAFunctionValue`
- **CORE-ANIMATION-078** — When a refreshed function returns a `TweenParams`, the tween shall take its from and to values, its text modifier, and its modifier when it has one; when it returns a from/to pair, the tween shall take both ends.
  - Tests: `ControlsTests.RefreshAFunctionThatReturnsAWholeTween`, `ControlsTests.RefreshAFunctionThatReturnsAFromToPair`, `ScrambleTextTests.RefreshingAScrambleSettlesOnTextTheAppChangedSince`
- **CORE-ANIMATION-047** — When a refreshed tween has a function-based to value and no function-based from value, and the function returned no from value itself, its from value shall be re-read from the target, and a relative to value re-applied against it.
  - Tests: `ControlsTests.RefreshAnAnimationWithRelativeValues`
- **CORE-ANIMATION-048** — When a refreshed from value's unit differs from the tween's, it shall be converted to the tween's unit.
  - Tests: `ControlsTests.RefreshAnAnimationWithFromToUnitConversionAndRelativeOperator`
- **CORE-ANIMATION-049** — `Refresh` shall leave tweens without function-based values, all timings and the playhead untouched.
  - Tests: `ControlsTests.RefreshAnAnimationWithRelativeValues`, `CallbacksTests.RefreshInsideAnOnLoopOnAnimation`
- **CORE-ANIMATION-050** — When `Refresh` is called on an animation whose duration is `Constants.MinValue`, it shall restart the animation so the refreshed values are written once. A timeline child shall instead write them only when the playhead has passed it and no later sibling has taken the property over, without callbacks, and otherwise be left for the timeline to render.
  - Tests: `AnimationsTests.RefreshingAZeroDurationAnimationWritesTheRefreshedValues`, `AnimationsTests.RefreshingAZeroDurationTimelineChildLeavesItToTheTimeline`, `AnimationsTests.RefreshingAZeroDurationTimelineChildDoesNotOverwriteALaterSibling`

### Revert

- **CORE-ANIMATION-051** — The animation shall capture each property's original value from the target when it resolves the property: at creation, or when a waiting root animation's property is reached; 0, `""` and `null` included (CORE-TARGETS "Revert restores falsy originals").
  - Tests: `ControlsTests.RevertAnAnimation`, `ObjectTargetAdapterTests.RevertRemovesADictionaryKeyTheAnimationAdded`, `ObjectTargetAdapterTests.RevertRestoresANullMember`, `ImmediateRenderTests.RevertRestoresTheValueReadAtTheStart`
- **CORE-ANIMATION-052** — When `Revert` is called, the animation shall seek to 0 without callbacks, cancel, and write the captured original value of every property it has written back through its accessor's `Revert`; a property `ImmediateRender` false kept from being written, ever, shall be left as it is.
  - Tests: `ControlsTests.RevertAnAnimation`, `DiscreteValuesTests.RevertRestoresTheOriginalValue`, `InertiaTests.RevertRestoresTheStart`, `ImmediateRenderTests.RevertLeavesAPropertyThatWasNeverWrittenAlone`, `ImmediateRenderTests.RevertRestoresOnlyThePropertiesThatWereWritten`, `ImmediateRenderTests.RevertInTheDelayAfterARestartRestoresTheOriginal`, `ImmediateRenderTests.RevertRestoresAReversedPropertyOfWhichOnlyTheLastKeyframeRendered`
- **CORE-ANIMATION-053** — When an animation that replaced earlier ones is reverted, the property shall return to the value captured before the first of them.
  - Tests: `ScopeTests.ReplacedAnimationsDoNotAccumulateAndRevertStillRestoresTheOriginal`

### Stretch and awaiting

- **CORE-ANIMATION-054** — When `Stretch` is called, the animation shall scale every tween's durations, delay, start and current time by the new over the old duration.
  - Tests: `ControlsTests.StretchAnAnimation`, `ControlsTests.StretchScalesKeyframeDelaysProportionally`, `ControlsTests.StretchScalesGlobalDelayAndKeyframeDelaysProportionally`
- **CORE-ANIMATION-055** — When an animation is stretched, it shall rebuild its tweens' absolute times from their scaled local times: a top-level animation from its kept offset, a timeline child from its scaled offset plus its timeline's unchanged one (see CORE-TIMER, "Stretch keeps a root timer's offset").
  - Tests: `AnimatablesTests.RetargetingAZeroDurationPropertyLongAfterTheEngineStartedStillEases`, `ControlsTests.StretchATimelineCreatedAfterTheEngineStartedKeepsItsChildrensTweensInStep`
- **CORE-ANIMATION-056** — When stretched to 0, every tween shall collapse to `Constants.MinValue`, and a later stretch shall give every tween the same duration.
  - Tests: `ControlsTests.StretchAnAnimation`
- **CORE-ANIMATION-057** — `Then` and `await` shall complete with the animation itself when it completes (CORE-CALLBACKS).
  - Tests: `PromisesTests.ThenOnAnimation`, `PromisesTests.AwaitAnAnimation`

### Tween introspection

- **CORE-ANIMATION-058** — `Tween.Delay`, `StartTime` and `Duration` shall report the tween's local timing, and `AbsoluteStart`/`AbsoluteEnd` its engine-time span.
  - Tests: `IntrospectionTests.TweenSpanGettersMatchTheTimelinePosition`
- **CORE-ANIMATION-059** — `Tween.IsOverridden` shall turn true once a newer tween on the same property takes it over.
  - Tests: `IntrospectionTests.IsOverriddenFlipsWhenANewerAnimationTakesTheProperty`
- **CORE-ANIMATION-060** — `GetFrom`, `GetTo` and `GetCurrent` shall return copies: the number, the channels of a color or complex value, and the value composed as the string a target would receive.
  - Tests: `IntrospectionTests.GetCurrentMatchesTheTarget`
- **CORE-ANIMATION-061** — `GetCurrent` shall return the value the tween last rendered whatever its composition, a `Composition.Overlap` number or unit tween included.
  - Tests: `IntrospectionTests.GetCurrentOnAnOverlapTweenReadsTheRenderedValue`

### Reduced motion

- **CORE-ANIMATION-062** — While the owner engine's `ReducedMotion` is set and `WhenReduced` is given, the animation shall play the parameters with `WhenReduced`'s properties and keyframes, each setting and callback it sets overriding these, and its own `WhenReduced` ignored.
  - Tests: `ReducedMotionTests.WhenReducedReplacesThePropertiesAndKeepsTheCallbacks`, `ReducedMotionTests.WhenReducedKeepsTheStaggerAndTheSettingsItDoesNotSet`, `ReducedMotionTests.WhenReducedOverridesTheEaseItSets`, `ImmediateRenderTests.WhenReducedOverridesImmediateRender`
- **CORE-ANIMATION-063** — While `ReducedMotion` is clear, `WhenReduced` shall be ignored.
  - Tests: `ReducedMotionTests.WhenReducedIsIgnoredWhileTheFlagIsClear`
- **CORE-ANIMATION-064** — While the owner engine's `ReduceAll` is set, the animation shall give every tween a `Constants.MinValue` duration and no delay and play one iteration, except for a reduced form and for `Presto.Set`.
  - Tests: `ReducedMotionTests.ReduceAllWritesTheEndValueOnTheFirstFrameAndCompletes`, `ReducedMotionTests.ReduceAllEndsAKeyframedPropertyOnItsLastKeyframe`, `ReducedMotionTests.ReduceAllLeavesADictionaryReducedFormAlone`
- **CORE-ANIMATION-065** — While `ReduceAll` is set, an `Inertia` or `Projectile` tween shall resolve its end before collapsing, so the property lands on the physical end.
  - Tests: `InertiaTests.ReduceAllLandsOnTheSnappedClampedTargetInOneFrame`, `ProjectileTests.ReduceAllLandsOnTheEndAtOnce`

## Invariants

- Every tween belongs to exactly one animation's tween list; its `Parent` never changes.
- A tween's `Duration` is never 0: the smallest is `Constants.MinValue` (1e-11).
- An animation's `Duration` is `Constants.MinValue` or positive; it is never 0 or NaN.
- After construction, the first-starting tween of the animation has a local `StartTime` of 0.

## Edge cases

- A target count above 1000 silently switches the default composition to `Overlap`, so a large group never overrides an earlier animation of the same properties.
- A keyframe array of length 1 is one plain keyframe; a `TweenParams` array of any length is keyframes even at length 2.
- `Refresh` does not re-run function-based durations, delays or eases, nor take those of a `TweenParams` a function returns, so a refreshed `ScrambleText` plays over its first duration even when the text got longer.
- Animating a `Timer` or `Animation` as a target (its `CurrentTime` or `Progress`) works through the plain object adapter (`AnimationsTests.AnimateTheProgressOfAnAnimationWithZeroDurationTweens`).
- While `ImmediateRender` is false, an implicit from value is read when the property is reached: created at 0 and changed to 60 while waiting, it starts from 60 (`ImmediateRenderTests.AnImplicitFromIsReadWhenThePropertyIsReached`).
- A `ChainedFunctionValue` on a later keyframe of a waiting root animation is evaluated at creation, so it saw the previous keyframe's end as resolved then, not as it resolves at the start.
- A `Refresh` before a waiting root animation's property is reached is overtaken by the read at the start, which resolves again from the values the functions returned at creation.
- Under `ReduceAll` delays are dropped (CORE-ANIMATION-064), so on a playing animation `ImmediateRender` has no visible effect (`ImmediateRenderTests.UnderReduceAllTheEndValueIsWrittenAtOnce`).
- `Reverse` on a finite, alternating animation with an even iteration count mirrors the playhead into the last iteration, which reaches every property whatever `ImmediateRender` says.
- The indexer's dictionary is shared by a `with` copy; nothing mutates it after construction.

## Threading and lifetime

- Constructed and driven on the owner engine's thread: `Engine.Current` at construction, or the parent timeline's engine. Construction uses thread-static scratch values.
- Once completed, the engine detaches the animation's tweens from composition (CORE-COMPOSITION); `Restart`, `Reset` or `Seek` re-attach them. An idle animation holds its targets strongly until it is released.
- After everything it ran completes, the engine holds no tickable (`LeaksTests.EngineShouldNotContainAnyActiveTickable`).

## Reduced motion

- `WhenReduced` replaces the form while `ReducedMotion` is set; `ReduceAll` collapses every tween to its end value in one frame, keyframes and springs included. See CORE-REDUCED.

## Allocation

- Construction allocates the tweens, their channel arrays and closures for function-based values, none for plain ones (`AllocationTests.ReadingAPlainValueAsAPossibleFunctionAllocatesNothing`); it reuses thread-static `DecomposedValue` scratch.
- Waiting under `ImmediateRender` false allocates nothing per frame (`ImmediateRenderTests.WaitingAndRunningTicksDoNotAllocate`). Resolving a property at its start allocates what reading the target costs, plus channel arrays only when a complex value's channel count changed.
- Rendering a number or unit tween allocates nothing beyond what the accessor's write costs; complex and color strings are composed only when a target needs a string.
- `Tweens` enumerates without allocating. `GetFrom`, `GetTo` and `GetCurrent` allocate and are meant for tools.

## Provenance

- Original values are captured even when 0, empty or null, so `Revert` restores them; upstream skips falsy originals.
- `Stretch` of a top-level animation keeps its offset and rebuilds absolute times: a top-level offset is the engine time the timer was created at, and multiplying it by the factor of a stretch from a `Constants.MinValue` duration lost the precision a frame needs, so a release tween started late or never. A timeline child rebuilds them too, around its timeline's offset, which a stretch keeps for the same reason.
- Color channels interpolate with premultiplied alpha, so a fade from a transparent color does not take on its RGB mid-way (CORE-COLORS).
- Discrete properties tween instead of throwing, so `bool` and enum properties can be animated (CORE-TARGETS).
- A zero-duration animation with a delay waits it out, where upstream `resume()` renders it once inside the delay (see "A zero-duration animation honors its delay").
- Every tween stores its rendered number; upstream skips it for `composition: 'none'`, which left `GetCurrent` on an `Overlap` tween reading its from value.
- `PreserveVelocity` has no upstream counterpart: upstream's springs start from rest (CORE-COMPOSITION).
- `ImmediateRender` has no upstream counterpart: upstream always renders the start values (see "`ImmediateRender` defaults to true").
- Resolving a waiting root animation's ends at its start has no upstream counterpart: upstream resolves every tween at creation.
- `TextModifier`, `Inertia`/`Projectile` values, `WhenReduced` and `ReduceAll` have no upstream counterpart.
- No DOM-specific tween types, `persist` or WAAPI conversion: there is no DOM, and upstream's `persist` exists only on its WAAPI path.

## Decisions

- **Modifiers take a number; per-target modifiers come from a function value.** `Modifier` and `TextModifier` are `Func<double, …>`, as upstream's `modifier` is; a target that needs its own (counters with different precision in one call) gets it from a function-based value returning a `TweenParams` (CORE-ANIMATION-014). Reason: that form already carries every tween setting per target, so a second per-target spelling for the modifiers would duplicate it at the cost of a union on four parameter types. Rejected: a `(target, index, total)` form of `Modifier`/`TextModifier`.
- **Upstream's linked lists are kept, and tweens hang off the timer.** Engine children, timeline children and tweens use upstream's intrusive linked lists, and the tween list lives on `Timer`. Reason: an intrusive list links and unlinks in O(1) and ticks without allocating, and keeping upstream's structure lets its regression suites port one-to-one; on `Timer`, the renderer and the additive animation work on any timer.
- **Params are init-only records with a key indexer.** `AnimationParams` mixes property tweens (through its `PropertyKey` indexer, CORE-TARGETS) and settings in one initializer, and a derived params type can add a typed indexer; `TweenParams` is a sealed class. Reason: records let `Timeline.Set` override with `with`, and indexer initializers are the only C# syntax that mixes typed members and arbitrary keys in one initializer, mirroring the JS object literal. Rejected: a collection-initializer `Add` design, which cannot mix with settings.
- **`Presto.Set` sets the last value of a function returning an array.** Upstream `utils.set` wraps a function value as a from/to pair of itself, so a function that returns a from/to pair or keyframes nests an array in each end and fails to decompose; `Set` resolves the function once and sets the array's last item, the value the animation would end on (CORE-ANIMATION-044). Reason: a motion-state motion (BRIDGE-MOTION) that morphs from the current value applies through `Set` when its element attaches already in the state.
- **Function values receive the group's target list.** Reason: it lets `Stagger` resolve auto-grids from the targets.
- **Dictionary params take `WhenReduced`; timers and timelines do not.** `AnimationParams.WhenReduced` has the builder's semantics: under the flag its properties replace these and the settings it sets override them, and a nested `WhenReduced` is ignored. Reason: a timer animates nothing, and each timeline child picks its own form.
- **A zero-duration animation honors its delay.** `Resume` renders a zero-duration timer at once only when it has no delay; otherwise it waits the delay out and lands (CORE-ANIMATION-066, CORE-TIMER-038). Reason: a delay is part of the schedule (stagger, orchestration). Upstream's render lands inside the delay and never links the timer into the engine, so whenever float noise left the duration at or below `Constants.MinValue` (a 50 ms delay, not a 100 ms one) the animation held its start for good, which broke zero-duration motion-state returns under `StaggerChildren`/`DelayChildren`. Rejected: keeping upstream and documenting a 1 ms duration as the workaround.
- **`ImmediateRender` defaults to true.** Reason: staggered entrances, `from` animations and every recipe rely on start values being written at once; otherwise each would flash its end state before it starts. An effect that must stay out of sight until its turn opts out. Timeline children get their start before the timeline's first frame (CORE-TIMELINE). Rejected: flipping the default and setting `ImmediateRender = true` in the recipes.
- **`PreserveVelocity` is off unless asked for.** A plain `Animate` starts its springs from rest; the call, a scope or `Presto.Defaults` turns the setting on, and a host may turn it on for the animations it creates itself. Reason: the springs are ported and start at rest, and a kept speed changes the settling time that `Duration` and `Then` report. Rejected: on everywhere, which changes existing animations silently; no setting at all, which leaves a visible stop wherever a spring is interrupted.
- **The name is GSAP's `immediateRender`.** Reason: it says what it does and users coming from GSAP know it; anime.js has no equivalent. Rejected: `DelayBehavior` with `SetInitialValueBeforeDelay`/`AfterDelay` (long, and names the delay rather than the write); an inverted `HoldUntilStart`.
- **`ImmediateRender` governs every render at the start, not only creation.** `Reset` and `Restart` hold the targets again (CORE-TIMER-076). Reason: one rule is easier to predict, and a restart is the same situation as creation. Rejected: creation only, which would show a restarted flash early.
- **Once a property has been reached, it renders as usual.** Seeking back before its start writes its start value. Reason: the animation then owns the property, and a scrub must show what the animation shows; only the moment of the first write moves.
- **Waiting is per property, not per keyframe.** The keyframes of one target's property start together at the first one reached. Reason: they already take turns (CORE-COMPOSITION-012, -045), so a wait of their own would add nothing.
- **`Revert` leaves a never-written property alone.** Reason: there is nothing to undo, and the app may have changed the value in the meantime. Rejected: writing the value captured at creation, which would overwrite that change.
- **`Presto.Set` ignores the ease.** A `Spring` neither gives it a duration nor gets its `Parent` set or its `OnComplete` raised. Reason: a tween from a value to itself has nothing to ease, but a spring's settling time replaced the instant duration, so the old value stayed until the next frame; a builder shared with `Animate`, or a default ease, may carry one. Rejected: upstream's behavior, which lets the spring's duration win.
- **`Presto.Set` ignores `ImmediateRender`.** Reason: `Set` promises that the values are written before it returns, and a builder shared with `Animate` may carry the flag.
- **A waiting root animation resolves its ends when its property is reached.** Everything that reads the target or its siblings moves together: the implicit from, relative from and to values, a unitless from's unit and the original `Revert` restores. Reason: CORE-COMPOSITION-046 already moved the takeover to the start, and a from value read at creation made a queued move jump back at exactly the moment it took over; GSAP reads start values lazily under `immediateRender: false` for the same reason. A relative to value or a unit taken from a from value read at creation would be as stale as that from value. Rejected: moving only the implicit from (`"+=50"` would apply to a from the tween no longer starts at); resolving nothing at creation (`Duration`, `GetFrom` and `GetTo` would read nothing until the start, and a physics tween's duration needs its start).
- **The start is read once.** Reason: re-reading on a `Restart` of a finished `to` animation would read its own end, so it would stand still; keeping the first reach's values matches `ImmediateRender` true, which replays the values it read at creation. Rejected: re-reading at every reach.
- **Timeline children, physics tweens and retargeted animations resolve at creation, and timeline children compose when added.** Timeline children: a timeline chains each child's implicit from off the sibling before it while it is built (CORE-ANIMATION-028, CORE-TIMELINE-018), and a seek must land on the same values whatever played before, so a child resolved at its first reach would make the values depend on the path; for the same reason a waiting child composes, and cancels a fully overlapped outside animation, when it is added. Physics tweens: an `Inertia` or `Projectile` duration is solved from its start, and the animation's duration is fixed when it is created. Retargeted animations: `Retarget` promises to go on from the values the animation resolved (CORE-ANIMATION-070), and the compositor has already drawn from them; the compositor's mirror resolves at creation for the same reason. Rejected: reading a timeline child lazily when it is the first of its property, which would make that one child behave unlike the rest.
- **`persist` is not ported.** Reason: in anime.js 4.5.0 it exists only on the WAAPI path.
- **Inertia is a to-value, shaped like Spring is an ease.** See CORE-INERTIA.
- **The builder is the documented, typed spelling; the indexer stays beside it.** See CORE-BUILDER.
- **Introspection is read-only and allocation-free.** See CORE-TIMER.
- **`TweenSnapshot` is not a positional record.** It has `init` properties, and only Presto constructs one with values. Reason: a member added to a positional record changes its constructor and `Deconstruct`, which breaks every caller, and a snapshot will grow as the inspector shows more.

## Non-goals

- No per-tween interpolation space; color paths go through keyframes (CORE-KEYFRAMES).
- No string-keyed type safety: property names are checked at run time by the adapters.

## Open items

- None.
