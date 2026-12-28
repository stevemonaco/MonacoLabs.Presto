---
id: CORE-TARGETS
title: Targets, adapters and codecs
package: MonacoLabs.Presto
namespaces:
  - MonacoLabs.Presto
  - MonacoLabs.Presto.Targets
  - MonacoLabs.Presto.Values
sources:
  - MonacoLabs.Presto/Targets
  - MonacoLabs.Presto/Values/DiscreteCodec.cs
  - MonacoLabs.Presto/Values/StructCodec.cs
  - MonacoLabs.Presto/DiscreteRule.cs
  - MonacoLabs.Presto/Presto.cs
  - MonacoLabs.Presto/Animation.cs
  - MonacoLabs.Presto/PropertyKey.cs
types:
  - ITargetAdapter
  - IPropertyAccessor
  - IValueCodec
  - IReconcilingValueCodec
  - IAdditiveValueCodec
  - ObjectTargetAdapter
  - TargetParser
  - DiscreteCodec
  - DiscreteRule
  - StructCodec
  - PropertyKey
tests:
  - TargetsTests
  - ObjectTargetAdapterTests
  - DiscreteValuesTests
  - CodecTests
  - PropertyNamingTests
  - StructCodecTests
  - PropertyKeyTests
  - CompositionTests
upstream:
  - src/core/targets.js
  - tests/suites/targets.test.js
depends:
  - CORE-VALUES
---

# Targets, adapters and codecs

## Purpose

The core animates any object through small adapter interfaces: an `ITargetAdapter` resolves a property name on a target to an `IPropertyAccessor` that reads, writes and reverts it, and an optional `IValueCodec` turns a typed property value into tweenable channels and back. Adapters registered in `Presto.Adapters` are asked first; `ObjectTargetAdapter` (dictionaries, the library's own member tables, and reflection) handles the rest, with codecs from `Presto.Codecs` and `DiscreteCodec` for types nothing interpolates. `TargetParser` flattens the targets argument. Every public API that names a property takes it as a `PropertyKey`, which a string converts to and which the API unwraps to its name before resolution. CORE-VALUES parses through the codecs; CORE-ANIMATION builds tweens on the accessors; the bridge's adapter is specified in its own spec. Also specifies `Presto.Adapters`, `Presto.Codecs` and `Presto.RegisterTarget`.

## Requirements

### Target parsing

- **CORE-TARGETS-001** — When the targets argument is `null`, `TargetParser.Parse` shall return an empty list.
  - Tests: `TargetsTests.NullTargetsAreEmpty`, `TargetsTests.AnimatingNullHasNoTargets`
- **CORE-TARGETS-002** — When the targets argument is not an `IEnumerable<object>` (a single object, a string, a dictionary), `TargetParser.Parse` shall return it as the one target.
  - Tests: `TargetsTests.SingleObjectIsOneTarget`, `TargetsTests.StringIsOneTarget`, `TargetsTests.DictionaryIsOneTarget`
- **CORE-TARGETS-003** — `TargetParser.Parse` shall flatten every `IEnumerable<object>` recursively, in order.
  - Tests: `TargetsTests.NestedArraysAreFlattened`, `TargetsTests.AnimatingNestedArraysFlattensThem`
- **CORE-TARGETS-004** — `TargetParser.Parse` shall skip `null` entries.
  - Tests: `TargetsTests.NullEntriesAreSkipped`
- **CORE-TARGETS-005** — `TargetParser.Parse` shall keep a target that appears more than once (by reference) only at its first position, at any list size.
  - Tests: `TargetsTests.DuplicatesKeepTheirFirstPosition`, `TargetsTests.DuplicatesKeepTheirFirstPositionAtAnySize`
- **CORE-TARGETS-006** — The animation shall build one tween per parsed target and property, in parse order, and expose the parsed list as `Targets`.
  - Tests: `TargetsTests.AnimatingASingleObjectBuildsOneTween`, `TargetsTests.AnimatingAnArrayBuildsOneTweenPerTarget`

### Adapter resolution

- **CORE-TARGETS-007** — When resolving a property, the core shall ask the adapters in `Presto.Adapters` in order and use the first non-null accessor, falling back to `ObjectTargetAdapter`.
  - Tests: `ObjectTargetAdapterTests.RegisteredAdaptersResolveBeforeTheObjectFallback`
- **CORE-TARGETS-008** — The core shall key a tween by the first non-null `Canonicalize` result among the adapters, or by the name as given when none returns one, so every spelling of one property composes against the others.
  - Tests: `PropertyNamingTests.TheQualifiedSpellingSharesTheSameKey`, `PropertyNamingTests.ATypedPropertyOverridesATweenDeclaredByName`, `PropertyNamingTests.ANamedPropertyOverridesATweenDeclaredByHandle`
- **CORE-TARGETS-009** — The animation shall resolve the accessor with the canonical name, once per target and property when it builds its tweens.
  - Tests: `TargetsTests.TheAccessorIsResolvedByCanonicalNameOncePerTargetAndProperty`
- **CORE-TARGETS-010** — `Presto.Remove` and `Presto.GetAnimations` shall match a named property by its canonical name.
  - Tests: `PropertyNamingTests.RemoveByNameCancelsATweenDeclaredByHandle`, `PropertyNamingTests.RemoveByHandleCancelsATweenDeclaredByName`
- **CORE-TARGETS-011** (inherited) — When `Presto.Remove` is called without a renderable, it shall call every adapter's `Removed` with the parsed targets and the property (null for all), after the tweens are removed.
  - Tests: `TargetsTests.RemovingEverythingTellsTheAdapters`
- **CORE-TARGETS-012** (inherited) — When `Presto.Remove` names a renderable, it shall not call `Removed`.
  - Tests: `TargetsTests.RemovingOneRenderableLeavesTheAdaptersAlone`
- **CORE-TARGETS-013** (inherited) — An adapter that does not implement `Canonicalize` or `Removed` shall canonicalize nothing and ignore removals.
  - Tests: `TargetsTests.RemovingEverythingTellsTheAdapters`

### Accessor contract

- **CORE-TARGETS-014** — When an accessor's `GetValue` returns `null`, the core shall take the current value as the number 0.
  - Tests: `ValuesTests.FalsyValuesDecomposeToZero`
- **CORE-TARGETS-015** (inherited) — The renderer shall call `SetValue` with the modified, interpolated number for number and unit tweens, and with NaN for color and complex tweens, whose channels are on the tween.
  - Tests: `ObjectTargetAdapterTests.WritesColorChannelsToColorAndStringMembers`, `ObjectTargetAdapterTests.WritesComplexValuesToStringMembers`
- **CORE-TARGETS-016** — When an animation is reverted, the core shall call `Revert` with the value `GetValue` returned before the animation first wrote, `null` included; a dictionary key whose original was `null` is removed.
  - Tests: `ObjectTargetAdapterTests.RevertRestoresTheValueReadBeforeTheAnimation`, `DiscreteValuesTests.RevertRestoresTheOriginalValue`, `ObjectTargetAdapterTests.RevertRemovesADictionaryKeyTheAnimationAdded`, `ObjectTargetAdapterTests.RevertRestoresANullMember`
- **CORE-TARGETS-017** — When an accessor has a `Codec`, the core shall decompose the property's values through it (CORE-VALUES) and the accessor shall build each frame's typed value with `Encode`.
  - Tests: `ObjectTargetAdapterTests.RegisteredCodecDecodesAndEncodesItsType`

### ObjectTargetAdapter

- **CORE-TARGETS-018** — When the target is an `IDictionary<string, object?>`, the adapter shall read a missing key as `null`.
  - Tests: `ObjectTargetAdapterTests.ReadsMembersAndTreatsMissingDictionaryKeysAsNull`
- **CORE-TARGETS-019** — When the target is an `IDictionary<string, object?>`, the adapter shall write the entry, creating it if missing, as a `double` for a number tween and as the composed string otherwise, with no codec.
  - Tests: `ObjectTargetAdapterTests.DictionaryEntriesHoldNumbersAndComposedStrings`
- **CORE-TARGETS-058** — When the target is a `Timer` (an `Animation` or `Timeline` included), the adapter shall reach `CurrentTime`, `IterationCurrentTime`, `Progress`, `IterationProgress` and `CurrentIteration` without reflection, and throw `ArgumentException` for any other name.
  - Tests: `ObjectTargetAdapterTests.TimerMembersResolveWithoutReflection`, `ObjectTargetAdapterTests.UnknownTimerMemberThrows`
- **CORE-TARGETS-020** — For any other target, the adapter shall reach a public instance property that is both readable and writable, or else a non-readonly public instance field, of that name.
  - Tests: `ObjectTargetAdapterTests.WritesNumericMembersInTheirOwnType`, `ObjectTargetAdapterTests.ReadsMembersAndTreatsMissingDictionaryKeysAsNull`, `ObjectTargetAdapterTests.MemberAccessorOfSupportsAllIntegralAndDecimalTypes`
- **CORE-TARGETS-021** — When no such member exists, the adapter shall throw `ArgumentException` whose message names trimming and NativeAOT, `Presto.RegisterTarget<T>()`, and a UI bridge that may not have been initialized.
  - Tests: `ObjectTargetAdapterTests.UnknownMemberThrows`
- **CORE-TARGETS-022** — When the member is `double`, `float`, `decimal`, `int`, `long`, `short` or `byte`, the adapter shall write the number in the member's own type.
  - Tests: `ObjectTargetAdapterTests.WritesNumericMembersInTheirOwnType`
- **CORE-TARGETS-023** — When the member is integral, the adapter shall round the number half up (toward +∞ on ties, as JavaScript `Math.round`) before writing.
  - Tests: `ObjectTargetAdapterTests.RoundsIntegralMembersHalfUp`
- **CORE-TARGETS-024** — When the member is a `string`, the adapter shall write the composed string: the formatted number, the number and unit, the `rgba()` color or the joined complex value, or the `TextModifier` result.
  - Tests: `ObjectTargetAdapterTests.WritesUnitValuesToStringMembers`, `ObjectTargetAdapterTests.WritesComplexValuesToStringMembers`, `ObjectTargetAdapterTests.WritesColorChannelsToColorAndStringMembers`
- **CORE-TARGETS-025** — When the member is a `PrestoColor`, the adapter shall write the tween's four unrounded channels.
  - Tests: `ObjectTargetAdapterTests.WritesColorChannelsToColorAndStringMembers`, `ColorsTests.AnimatesATypedColorMemberToTheParsedChannels`
- **CORE-TARGETS-026** (inherited) — When the member is an `object`, the adapter shall write a number tween as a `double` and any other tween as its composed string.
  - Tests: `ObjectTargetAdapterTests.ObjectMembersHoldNumbersAndComposedStrings`
- **CORE-TARGETS-027** — When the member is of any other type, the adapter shall use the codec registered for that exact type in `Presto.Codecs`.
  - Tests: `ObjectTargetAdapterTests.RegisteredCodecDecodesAndEncodesItsType`
- **CORE-TARGETS-028** — When no codec is registered for the member's type, the adapter shall use a `DiscreteCodec` for that type with the `Midpoint` rule.
  - Tests: `ObjectTargetAdapterTests.MemberTypeWithoutCodecIsDiscrete`
- **CORE-TARGETS-029** — The adapter shall cache one accessor per (target type, property name) for the process, shared by every instance and engine, and shall return a new accessor per call for dictionary targets.
  - Tests: `ObjectTargetAdapterTests.AccessorsAreCachedPerTypeAndProperty`
- **CORE-TARGETS-030** — When a cached accessor's codec is no longer the one `Presto.Codecs` gives for its member type (or `DiscreteCodec` when none is registered), the adapter shall rebuild that accessor on resolution, so later resolutions use the registry as it stands; tweens already built keep their accessors.
  - Tests: `ObjectTargetAdapterTests.ACodecRegisteredAfterAResolutionAppliesToLaterAnimations`
- **CORE-TARGETS-059** — A library type the library animates by name shall be resolved through its own member table, with the same writes CORE-TARGETS-022 to -028 give a reflected member (supporting every numeric type in CORE-TARGETS-022: `double`, `float`, `decimal`, `int`, `long`, `short` and `byte`), and its codec-typed members rebuilt on resolution as CORE-TARGETS-030 does.
  - Tests: `ObjectTargetAdapterTests.TypedMembersWriteLikeReflectedOnes`, `ObjectTargetAdapterTests.ACodecRegisteredAfterAMemberTableIsBuiltAppliesToItsEntries`, `ObjectTargetAdapterTests.MemberAccessorOfSupportsAllIntegralAndDecimalTypes`
- **CORE-TARGETS-060** — In a Debug build, when the adapter is about to reflect on a type from the core's assembly or one of the three bridge packages' assemblies, matched by exact name, it shall throw `InvalidOperationException` naming the type.
  - Tests: `ObjectTargetAdapterTests.ReflectingOnALibraryTypeFailsInDebug`
- **CORE-TARGETS-061** — `Presto.RegisterTarget<T>()` shall keep `T`'s public properties and fields for the adapter in trimmed and NativeAOT apps, and shall change nothing at run time.
  - Tests: `ObjectTargetAdapterTests.RegisteringATargetChangesNoResolution`
- **CORE-TARGETS-031** — `Revert` shall write the original value back through the member or dictionary entry.
  - Tests: `ObjectTargetAdapterTests.RevertRestoresTheValueReadBeforeTheAnimation`

### Reconciling codecs

- **CORE-TARGETS-032** — When a property's codec is an `IReconcilingValueCodec`, the parser shall offer it every string end value that does not start with `+=`, `-=` or `*=` before parsing the string itself.
  - Tests: `CodecTests.BoxShadowStringsParseAndInterpolate`
- **CORE-TARGETS-033** — The animation shall call `Reconcile(from, to)` once both ends are decomposed and relative values resolved, before kinds, units and channel counts are reconciled by the core (CORE-VALUES); either end may still be the number 0 of a missing value.
  - Tests: `CodecTests.GradientsWithDifferentStopCountsInterpolateOnTheUnionOfTheirOffsets`, `CodecTests.AnAddedShadowGrowsInItsOwnColorFromNothing`, `CompositionTests.AReshapedOffsetKeyframeEndingAtZeroReturnsExactlyToTheBase`
- **CORE-TARGETS-062** — When a property's codec is an `IAdditiveValueCodec`, composition shall call `Reshape(base, value, amount)` to put an `Additive` or `Offset` tween's ends, and the group's other channels once the codec gives the base new channels, in the base's shape (CORE-COMPOSITION-056 to -058).
  - Tests: `CompositionTests.AReshapedOffsetAddsItsAmountToEverySlotAndKeepsTheBasesMode`, `CompositionTests.AnAmountWithMoreSlotsGrowsTheBaseAndTheLiveSiblingsFollow`

### Struct codecs

- **CORE-TARGETS-051** — `StructCodec<T>` shall decode a `T` into one channel per component its `decompose` returns, in order.
  - Tests: `StructCodecTests.InterpolatesEachComponent`
- **CORE-TARGETS-052** — When the value is not a `T`, `StructCodec<T>` shall not claim it.
  - Tests: `StructCodecTests.DoesNotClaimAnotherType`
- **CORE-TARGETS-053** — `StructCodec<T>` encoding shall pass the tween's lerped channels to `compose` and return its result.
  - Tests: `StructCodecTests.InterpolatesEachComponent`

### Discrete values

- **CORE-TARGETS-034** — A discrete tween shall run one `Number` channel from 0 to 1 and write its from or its to value whole, through the codec's `Encode`.
  - Tests: `DiscreteValuesTests.ABoolSwitchesHalfwayByDefault`
- **CORE-TARGETS-035** — The discrete tween shall follow its `TweenParams.Discrete` rule when set, and the codec's `Rule` otherwise.
  - Tests: `DiscreteValuesTests.EachRuleSwitchesAtItsOwnPoint`, `DiscreteValuesTests.ABoolSwitchesHalfwayByDefault`
- **CORE-TARGETS-036** — Under `Midpoint`, the tween shall write the to value once its eased progress reaches 0.5.
  - Tests: `DiscreteValuesTests.ABoolSwitchesHalfwayByDefault`
- **CORE-TARGETS-037** — Under `AtStart` the tween shall write the to value once progress is above 0, and under `AtEnd` only once it reaches 1.
  - Tests: `DiscreteValuesTests.EachRuleSwitchesAtItsOwnPoint`
- **CORE-TARGETS-038** — Under `TrueThroughout`, when exactly one end is `true`, the tween shall hold `true` everywhere strictly between the ends; `FalseThroughout` shall do the same for `false`.
  - Tests: `DiscreteValuesTests.EachRuleSwitchesAtItsOwnPoint`
- **CORE-TARGETS-039** — When neither or both ends are the rule's `bool`, `TrueThroughout` and `FalseThroughout` shall switch as `Midpoint`.
  - Tests: `DiscreteValuesTests.ThroughoutRulesFallBackToTheMidpointForAnEnum`
- **CORE-TARGETS-040** — The tween shall pick its value from the eased progress on every render, so seeking and reversing cross the switch at the same point both ways.
  - Tests: `DiscreteValuesTests.SeekingAndReversingCrossTheSwitchBothWays`
- **CORE-TARGETS-041** — Discrete keyframes shall each switch by the rule within their own segment.
  - Tests: `DiscreteValuesTests.KeyframesSwitchHalfwayThroughEachSegment`
- **CORE-TARGETS-042** — `DiscreteCodec` shall accept a value of its type as is, convert a number to a `bool` (non-zero is `true`) or to an enum (truncated to its underlying value).
  - Tests: `DiscreteValuesTests.SetWritesABoolAndAnEnum`, `DiscreteValuesTests.AnAnimatableRetargetSnaps`
- **CORE-TARGETS-043** — When a discrete value is relative (`"+=1"`), `DiscreteCodec` shall throw `ArgumentException`.
  - Tests: `DiscreteValuesTests.RelativeValuesThrow`
- **CORE-TARGETS-044** (inherited) — When a discrete value is neither of the type nor a convertible number, `DiscreteCodec` shall throw `ArgumentException`.
  - Tests: `DiscreteValuesTests.AValueNeitherOfTheTypeNorANumberThrows`
- **CORE-TARGETS-045** — When a discrete property's composition is `Additive` or `Offset`, the animation shall throw `ArgumentException`.
  - Tests: `DiscreteValuesTests.AdditiveThrows`, `DiscreteValuesTests.OffsetThrows`
- **CORE-TARGETS-046** — `Presto.Set` shall write a discrete value at once, and `Revert` shall restore the original value.
  - Tests: `DiscreteValuesTests.SetWritesABoolAndAnEnum`, `DiscreteValuesTests.RevertRestoresTheOriginalValue`
- **CORE-TARGETS-047** — `Refresh` shall re-read a function-valued discrete end.
  - Tests: `DiscreteValuesTests.RefreshReReadsAFunctionValue`
- **CORE-TARGETS-048** — A discrete tween's frame shall not allocate; both ends are boxed once when the tween is built.
  - Tests: `AllocationTests.DiscreteTweenTicksWithoutAllocating`

### Defaults

- **CORE-TARGETS-049** (inherited) — When nothing has been registered, `Presto.Adapters` and `Presto.Codecs` shall be empty, so every property resolves through `ObjectTargetAdapter` and every member type without a built-in write is discrete.
  - Tests: `UtilsTargetsTests.GetObjectProperties`, `ObjectTargetAdapterTests.MemberTypeWithoutCodecIsDiscrete`
- **CORE-TARGETS-050** — When `rule` is not given, a `DiscreteCodec`'s `Rule` shall be `Midpoint`, as CSS does.
  - Tests: `DiscreteValuesTests.ABoolSwitchesHalfwayByDefault`

### Property keys

- **CORE-TARGETS-054** — The `PropertyKey` conversion from a string shall wrap that string as the key's name, and from `null` shall throw `ArgumentNullException`.
  - Tests: `PropertyKeyTests.ConversionWrapsTheString`, `PropertyKeyTests.NullThrowsArgumentNullException`
- **CORE-TARGETS-055** — Two keys shall be equal when their names are ordinally equal.
  - Tests: `PropertyKeyTests.KeysCompareByOrdinalName`
- **CORE-TARGETS-056** — A public API given a `PropertyKey` shall behave exactly as it did given the key's name: resolution, canonicalization, composition and removal see the same string.
  - Tests: `AnimationBuilderTests.AKeyAndItsStringGiveEqualParams`, `PropertyKeyTests.ConversionWrapsTheString`
- **CORE-TARGETS-057** — When an API is given `default(PropertyKey)`, it shall throw `ArgumentException`.
  - Tests: `PropertyKeyTests.DefaultKeyThrowsArgumentException`

## Invariants

- `Presto.ResolveAccessor` never returns null: the fallback adapter either returns an accessor or throws.
- A tween's `Property` is always the canonical name, and its accessor was resolved for that name.
- `TargetParser.Parse` never returns `null` entries or the same reference twice.

## Edge cases

- A collection of value types (`int[]`, `List<double>`) is not an `IEnumerable<object>` and is one target; each boxed value-type target is distinct by reference.
- A `Dictionary<string, double>` is not an `IDictionary<string, object?>`, so it is reached by reflection and its keys throw `ArgumentException`.
- A read-only or write-only property, or a `readonly` public field, is not reached; for a read-only or write-only property, a non-readonly public field of the same name is used instead if there is one, otherwise resolution throws `ArgumentException`.
- A unit tween into a numeric member writes the number without its unit; a number to value on a `PrestoColor` member is made transparent black (CORE-VALUES).
- A discrete tween's `Modifier` applies to its 0–1 channel, so it moves the switch point.
- An enum value given as a string (`"Right"`) is not parsed; it throws `ArgumentException`.
- A codec whose `Encode` returns another type makes the member write throw `InvalidCastException`.
- In a trimmed or NativeAOT app, a plain type not passed to `RegisterTarget<T>()` may have no reachable members, even ones the app uses, and throws CORE-TARGETS-021.
- Under NativeAOT a reflected member's expression trees run interpreted: correct, but slower and allocating on every frame (measured in Under NativeAOT, plain objects keep interpreted expression trees).

## Threading and lifetime

- `Presto.Adapters` and `Presto.Codecs` are plain collections read from every engine's thread without locks: populate them before any animation starts and do not change them while animations may resolve.
- Member tables are static and immutable, shared by every instance and engine.
- `Presto.RegisterTarget<T>()` may be called from any thread.
- The `ObjectTargetAdapter` accessor cache is a `ConcurrentDictionary` held for the process, whose codec-typed entries are rebuilt on resolution when their codec no longer matches `Presto.Codecs`; accessors hold compiled delegates, not targets, so they keep no target alive.
- `Removed` runs on the thread that called `Presto.Remove`.

## Reduced motion

- Not affected: resolution, codecs and discrete rules do not depend on duration. A discrete tween collapsed by `ReduceAll` lands on its to value (CORE-REDUCED).

## Allocation

- Resolution allocates (reflection and expression compilation on the first resolve of a (type, property) pair, a new accessor per dictionary resolve or stale codec-typed table entry) and runs when tweens are built; a member table's accessors are built once per type.
- Per frame, writes to numeric members (reflected or from a member table) and `PrestoColor` members and discrete writes allocate nothing; string, `object` and dictionary writes allocate the string or the boxed number.

## Provenance

- Targets are objects only; there are no selectors or node lists, so a string is a target rather than a query.
- Upstream's non-browser `parseTargets` flattens without skipping `null` or removing duplicates; here both are always done, which is what upstream's browser path does.
- Upstream picks a tween type (CSS, attribute, transform, object) per property; here adapters, accessors and codecs take that role, and typed members are written in their own type.
- Originals of 0, `""` and `null` are captured and restored by `Revert`, where upstream skips nil and empty ones (see "Revert restores falsy originals").
- Discrete values and reconciling and additive codecs have no upstream counterpart: typed `bool` and enum members could not otherwise be animated, and padding differently shaped values with zeros interpolates them wrongly. Upstream treats a non-numeric string as a complex value, which Presto keeps for strings.

## Decisions

- **Revert restores falsy originals.** Any original the animation read, 0, `""` and `null` included, is written back like any other. The dictionary accessor removes the key when the original is `null`, as a missing key and a stored `null` both read as `null`. Reason: upstream's nil and empty check fits the DOM, where an empty inline style means "none" and revert removes it, but on objects and typed members these are real values: skipping 0 left a reverted `{ x: 0 }` at its animated value, and skipping `null` left an added dictionary key, a null string member and a bridge property that was `null` at their animated values. Rejected: upstream's check; telling a missing key from a stored `null`, which `GetValue` cannot and would need a wider `IPropertyAccessor`.
- **Property keys are canonicalized, not keyed on accessors.** Every spelling of a property (a name, a typed property handle) resolves to one canonical string key wherever a caller-supplied name meets a target: tween construction, `Get`, the `Remove` filter and `Animatable`'s lookups. Reason: two spellings landed in different sibling registries, so composition never fired between them and `Remove` missed tweens declared the other way; canonicalizing fixes all three with no change to the composer and keeps plain-object targets working. Rejected: keying the composer on the resolved accessor or a property-key struct (structurally cleaner, but it touches tweens, animations, the composer and `Animatable`).
- **One key type for every key-taking API.** `PropertyKey` replaces `string` (not an overload beside it) on every public API that names a property, with an implicit conversion from `string` and none back, so no overload becomes ambiguous. The core defines the type; the bridge defines the shorthand keys. Reason: the withdrawn string constants (`bc0f00f`) typed only the indexer and became a third spelling; a key type accepted everywhere is the same spelling in every position, and replacing rather than overloading keeps one indexer. Rejected: string constants again (no type at the parameter); a second indexer overload beside `this[string]`; an analyzer (could check only shorthands).
- **A key is its name.** Keys compare by ordinal name, and every API unwraps the name at its public boundary, before canonicalization; the adapter interfaces, the composer and the params' storage keep `string`. Reason: tweens are keyed by canonical name (above), and a key that carried more would need a second composition path.
- **Types without a codec animate as discrete values.** `DiscreteCodec` runs one channel from 0 to 1 and writes the from or to object whole, both boxed once on the tween; non-numeric strings keep the complex-value path (CORE-VALUES). Reason: `bool` and enum properties could not be set by timelines, keyframes or `Presto.Set`, while CSS (`allow-discrete`) and GSAP handle them; frames stay allocation-free. Rejected: throwing `NotSupportedException`.
- **The discrete switch rule is a hybrid.** `TweenParams.Discrete` overrides the rule the codec was built with; the core default is CSS's `Midpoint`, and an adapter may build a property's codec with another (a visibility flag with `TrueThroughout`). The rule is read from eased progress, and the throughout rules act as `Midpoint` unless exactly one end is that `bool`. Reason: a fade-out should stay visible until it ends and a fade-in show from its first frame, CSS's midpoint is the general default, and reading eased progress makes seeks, reversals and keyframe segments switch at the same point.
- **Discrete values reject relative values, `Additive` and `Offset`.** Both throw, and an `Animatable` over a discrete member snaps to each new value. Reason: not recorded beyond there being no meaningful arithmetic on discrete values.
- **Codecs can reconcile ends of different shapes.** An `IReconcilingValueCodec` claims non-relative string end values before the core parses them and makes both ends the same kind and channel count before the core pads them; discrete fields ride as channels. Reason: the core can only pad the shorter channel list with zeros, which is wrong for colors and offsets when shapes differ (two- against three-stop gradients, one shadow against two), and it misparses strings like `"0 4 16 0 #40000000"` as a complex value whose numbers include hex digits.
- **Reshaping additive values is an opt-in interface, `IAdditiveValueCodec`.** It extends `IReconcilingValueCodec` with `Reshape`, which composition calls to put an `Additive` or `Offset` tween's values in its group's base shape (CORE-TARGETS-062, CORE-COMPOSITION "Additive values take the base's shape when they compose"). Reason: the core must know whether a codec reshapes before it rebuilds an offset's implicit from or hands it built ends, and an opt-in type leaves every existing reconciling codec composing as it did; values whose shape cannot differ between ends have nothing to reshape, hence the base interface. Rejected: a default method on `IReconcilingValueCodec` (a no-op default cannot tell the core it did nothing, so it would need a handled result on every call, or existing codecs' offsets would change); `Reshape` on `IValueCodec`.
- **`StructCodec<T>` is a public core codec.** It moved from the bridge, which registers `Thickness`, `CornerRadius`, `Point`, `Size`, `Rect` and `Vector` through it. Reason: tweening a struct of doubles needs no UI framework, and any adapter or app can register one in `Presto.Codecs`; `compose` receives the tween's reused channel array, which the constructor documents.
- **Changing a codec invalidates cached accessors.** A cached accessor for a codec-typed member keeps the codec it captured, and resolution compares it with `Presto.Codecs` (or `DiscreteCodec` when none is registered) and rebuilds the entry when they differ; tweens already built keep their accessors. The check runs when tweens are built, not per frame, and keeps `Presto.Codecs` a plain dictionary. Reason: registration order otherwise silently decided which codec applied, since a member resolved before its codec was registered stayed discrete for the life of the process. Rejected: documenting that codecs must be registered before the first resolution.
- **Internal targets declare typed member tables; reflection is for user types only.** Each library type the library animates by name (`Timer`, the animatable's callbacks target, and the bridge's own targets) implements the internal `IMemberTarget`, whose static table maps names to accessors built from typed get and set delegates (or to a dedicated `IPropertyAccessor` where the write differs, as the bridge's compositor `Rotate` converts units); those typed accessors share the reflected path's write rules, codec choice and stale-codec rebuild. The adapter checks for it after dictionaries and before reflection; adapters in `Presto.Adapters` still resolve first. Reason: it removes the reflection dependency instead of rooting it for trimming and NativeAOT, is checked at compile time, costs a frame what a compiled expression does (a delegate call, no boxing for numbers), and keeps the core lock-free and `Presto.Adapters` empty. The interface exposes the table rather than a lookup method so the unknown-member error can list the names it holds. Rejected: `[DynamicDependency]` on each type (a new target regresses silently and still runs interpreted expression trees under AOT); a registered adapter per type (a check on every resolution, and default registrations against CORE-TARGETS-049); a source generator (an analyzer package to ship for a handful of types); dictionary targets (a boxed number per frame).
- **The unknown-member error names "the UI bridge", and no framework.** It says that a bridge that provides the target's properties may not have been initialized. Reason: before a bridge has registered its adapter, its shorthands are unknown members of a control, and `RegisterTarget<T>()` alone would be the wrong advice; the core never names a UI framework.
- **Member tables are closed.** A name a table lacks throws `ArgumentException` listing the names it holds, and never falls back to reflection. Reason: a fallback would put library types back on the reflected path, working under JIT while failing under NativeAOT. Before this, reflection also reached `Timer.Speed`, `Reversed`, `Canceled` and the callback properties (`bool` and delegates as discrete values); that was never specified and is dropped.
- **Readonly fields are rejected at resolution.** `ObjectTargetAdapter` ignores `readonly` (`IsInitOnly`) fields, throwing `ArgumentException` as it does for read-only properties. Reason: compiling an assignment to a `readonly` field fails or mutates immutable state; rejecting it at resolution surfaces the standard unknown-member error.
- **Library types reaching reflection fail Debug runs.** The check matches the four library assembly names exactly and compiles only into Debug builds, like the engine's `[Conditional("DEBUG")]` assertions. Reason: the suites run in Debug, so a new internal target without a member table fails the first test that animates it, with no AOT build. Rejected: a name-prefix match, which catches the test assemblies; relying on the AOT probe alone, which covers only the paths it drives.
- **Plain objects opt in through `Presto.RegisterTarget<T>()`, and nothing on the `Animate` path is `[RequiresUnreferencedCode]`.** `T` is annotated `[DynamicallyAccessedMembers(PublicProperties | PublicFields)]`, and the reflection discovery carries one `[UnconditionalSuppressMessage]` whose justification names `RegisterTarget<T>` and the Debug check. Reason: a `[DynamicallyAccessedMembers]` generic parameter is the one annotation both ILLink and ILC honor for a value whose static type is `object`; `Animate(object, …)` mostly receives UI elements resolved by a registered adapter, which never reach reflection, so `[RequiresUnreferencedCode]` there would warn on every call to protect a minority path, and it cannot sit on `ObjectTargetAdapter.Resolve` because `ITargetAdapter.Resolve` lacks it (IL2046). Rejected: a type-level `[DynamicallyAccessedMembers]`, verified ignored; generic `Animate<T>` overloads, which overload resolution would route controls and arrays through, and which `Set`, `Get`, `Remove`, `CreateAnimatable` and `Timeline.Add` would each need as twins.
- **`RegisterTarget<T>()` is annotation only.** It records nothing and builds no accessors. Reason: the annotation is what keeps the members, and eager accessors would compile delegates for members nobody animates. The cost is a public method with an empty body, which its doc comment explains.
- **Under NativeAOT, plain objects keep interpreted expression trees.** Reason: they were shown correct, and the library's own targets no longer use them. Allocation-free AOT frames for a user type come from an `ITargetAdapter`. Measured per engine tick with every property moving, as medians on a Ryzen 9 9950X (Windows 11, .NET 10, win-x64):

  | Targets | Properties each | NativeAOT, expression trees | NativeAOT, typed member table | JIT, either |
  |---|---|---|---|---|
  | 100 | 2 `double` | 24 µs, 48,000 bytes | 4 µs, 0 bytes | 3 to 12 µs, 0 bytes |
  | 1,000 | 2 `double` | 234 µs, 480,000 bytes | 45 µs, 0 bytes | 33 to 35 µs, 0 bytes |
  | 1,000 | 1 `PrestoColor` | 142 µs, 264,000 bytes | 51 µs, 0 bytes | 38 to 58 µs, 0 bytes |

  So a property costs about 0.1 µs and 240 to 264 bytes more per frame: nothing for a handful of objects, while a scene of 1,000 hands the collector some 29 MB a second at 60 Hz. Rejected: a separate `PropertyInfo` get/set path when dynamic code is unsupported, which boxes too and adds a second path to test; a source generator that writes a member table for a type marked `[PrestoTarget]`, which needs an analyzer in the package, a public `IMemberTarget` and a `partial` type, and does not see properties other generators write. Typed delegates that `RegisterTarget<T>()` makes from its properties ran as fast as a member table in a trial (47 µs and 0 bytes for the second row) and need none of that, so they are what to try if this is to be improved.
- **No scene-graph adapter ships.** The adapter interface allows one, but upstream's three.js adapter is not ported. Reason: not recorded.

## Non-goals

- Selector parsing or querying any tree.
- Private, static or indexer members.
- Parsing enum names or other typed values from strings in the fallback adapter.

## Open items

- `IReconcilingValueCodec.TryParse` has no core test; it is pinned only through the bridge's codecs (`CodecTests`).
- CORE-TARGETS-061 is pinned at run time only; that trimmed and NativeAOT apps keep a registered type's members is covered by the AOT probe's `registered-target` case (`tests/MonacoLabs.Presto.AotProbe`).
