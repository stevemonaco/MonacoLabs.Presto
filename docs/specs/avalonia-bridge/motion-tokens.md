---
id: BRIDGE-TOKENS
title: Motion tokens
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/MotionTokens.cs
types:
  - MotionTokens
tests:
  - RecipeTests
  - MotionStateTokensTests
  - FollowerTests
  - ScrollToTests
  - ProgressRingTests
  - BuilderRecipePagesTests
upstream: []
depends:
  - CORE-EASES
  - CORE-COLORS
---

# Motion tokens

## Purpose

`MotionTokens` is a motion system's named durations, eases and travel in one immutable record. `Recipes.Tokens` (BRIDGE-RECIPES) holds the one every recipe, and most bridge controls, read their defaults from instead of literals; three presets cover brisk, expressive and toned-down motion. Pages have a duration and an ease of their own, apart from the elements'.

## Requirements

### The record

- **BRIDGE-TOKENS-001** — `MotionTokens` shall be an immutable record, so `with` derives a variant without changing the original and two tokens with equal members compare equal.
  - Tests: `RecipeTests.SwappingTheTokensRestylesLaterCallsButNotBuildersAlreadyMade`, `BuilderRecipePagesTests.MotionTokensPlaysEachColumnUnderItsOwnPresetAndRestoresTheTokensOnDetach`
- **BRIDGE-TOKENS-002** — A member that is not set shall have `Standard`'s value, so `new MotionTokens()` equals `Standard`; `ColorSpace` and `Hue` are then `ColorSpace.Oklab` and `HueInterpolation.Shorter`.
  - Tests: `MotionStateTokensTests.NewMotionTokensAreTheStandardOnes`
- **BRIDGE-TOKENS-013** — `MotionTokens` shall carry `PageDuration` and `PageEase`, which take part in equality and `with`.
  - Tests: `RecipeTests.EachPresetCarriesItsPageTokens`

### Presets

- **BRIDGE-TOKENS-003** — `Standard` shall be `Short` 200, `Medium` 450, `Long` 650, `Ease` `Eases.OutCubic`, `EmphasizedEase` `Eases.OutBack()`, `Distance` 24, `Scale` 0.9, `BlurRadius` 12, `StaggerStep` 50, `PageDuration` 350, `PageEase` `Eases.OutQuart`.
  - Tests: `RecipeTests.AnExitEndsAtItsStatedValues`, `RecipeTests.StaggerDelaysEachElementOfABatchByTheTokenStep`, `RecipeTests.ReflowTakesItsTimingFromTheTokensAndIsALayoutMotion`, `RecipeTests.EachPresetCarriesItsPageTokens`
- **BRIDGE-TOKENS-004** — `Expressive` shall be `Short` 450, `Medium` 900, `Long` 1200, `Ease` `Eases.OutBack(2.2)`, `EmphasizedEase` `Eases.OutElastic(1, .5)`, `Distance` 64, `Scale` 0.6, `BlurRadius` 24, `StaggerStep` 90, `PageDuration` 500, `PageEase` `Eases.OutQuint`.
  - Tests: `FollowerTests.EachTimingSourceResolves`, `BuilderRecipePagesTests.MotionTokensPlaysEachColumnUnderItsOwnPresetAndRestoresTheTokensOnDetach`, `RecipeTests.EachPresetCarriesItsPageTokens`
- **BRIDGE-TOKENS-005** — `Reduced` shall be `Short` 120, `Medium` 150, `Long` 200, both eases `Eases.None`, `Distance` 0, `Scale` 1, `BlurRadius` 0, `StaggerStep` 0, `PageDuration` 150, `PageEase` `Eases.None`, giving short linear moves with no travel.
  - Tests: `RecipeTests.TheReducedPresetIsShortAndLinearWithNoTravel`, `RecipeTests.EachPresetCarriesItsPageTokens`
- **BRIDGE-TOKENS-006** (inherited) — Each preset property shall return the same instance on every read.
  - Tests: `BuilderRecipePagesTests.RecipeGalleryPlaysTilesInTheirReducedFormsAndRestoresThePresetOnDetach`
- **BRIDGE-TOKENS-007** (inherited) — Choosing the `Reduced` preset shall not set `PrestoDefaults.ReducedMotion`, and setting the flag shall not change `Recipes.Tokens`.
  - Tests: `BuilderRecipePagesTests.RecipeGalleryPlaysTilesInTheirReducedFormsAndRestoresThePresetOnDetach`

### Consumers

- **BRIDGE-TOKENS-008** — Every recipe shall take its default durations, eases, travel and stagger step from `Recipes.Tokens` as BRIDGE-RECIPES states per family.
  - Tests: `RecipeTests.SwappingTheTokensRestylesLaterCallsButNotBuildersAlreadyMade`, `RecipeTests.ReorderLiftGrowsOverARaisedShadowWithTheTokenTimingReadAtCallTime`
- **BRIDGE-TOKENS-009** — `Tints.Recolor` shall mix in `ColorSpace` with `Hue` unless given its own space and hue; no other bridge code reads these two members.
  - Tests: `RecipeTests.RecolorFollowsTheTokensSpaceFromTheCurrentBackgroundAndEndsExactly`
- **BRIDGE-TOKENS-010** — When `FollowParams.Token` is the only timing given, a follower shall ease over the tokens' `Medium` with their `Ease`.
  - Tests: `FollowerTests.EachTimingSourceResolves`
- **BRIDGE-TOKENS-011** — An animated scroll with no duration of its own shall last `Recipes.Tokens.Short` plus 150 ms per viewport traveled, capped at `Long`, on `Ease`.
  - Tests: `ScrollToTests.TheDefaultDurationGrowsWithTheViewportsTraveledAndCaps`
- **BRIDGE-TOKENS-012** — The bridge controls and helpers that animate on their own (`Accordion`, `Pane`, `Flip`, `Modal`, `PagerIndicator`, `ProgressRing`, `PullToRefresh`, `Sheet`, `Ripple`, `Selection`, `SubmitButton`, swipe and transformable release) shall read their default timings from `Recipes.Tokens` when each move starts; their specs give the members.
  - Tests: `ProgressRingTests.AHoldFillsTheRingAndConfirmsAtOneThenRewindsOnRelease`
- **BRIDGE-TOKENS-014** — A page recipe shall take its default duration and ease from `PageDuration` and `PageEase`, except `PageFade` (`Short`, linear), `PageBloom` (`Long`, `Eases.InOutQuart`) and every reduced form (`Short` on `Ease`).
  - Tests: `RecipeTests.PageRecipesReadThePageTokensWhenCalled`, `RecipeTests.ReducedMotionPlaysEachPageRecipesShortCrossfade`

## Invariants

- A `MotionTokens` instance never changes; restyling means assigning a new one to `Recipes.Tokens`.

## Edge cases

- Tokens with `Distance` 0 or `Scale` 1 make the travelling recipes fade in place.
- Zero `StaggerStep` makes `stagger: true` start every element together.
- Negative or NaN members are not validated; the recipes pass them through.
- A `PageEase` that overshoots (a spring, `Eases.OutBack()`) carries a page that travels its full size past the host and shows the backdrop at its trailing edge; no preset has one.

## Threading and lifetime

- Immutable and thread-agnostic; `Recipes.Tokens` is a plain static read on the UI thread.

## Reduced motion

- Not affected: tokens are data. `MotionTokens.Reduced` is a style for apps that tone motion down without the flag; the flag's reduced forms read `Short` (and for loading, `Long`) from whatever tokens are current.

## Allocation

- Not on the tick path.

## Provenance

- No upstream counterpart.

## Decisions

- **Motion tokens live in the library.** The public `MotionTokens` record, moved from the sample, has `Standard`, `Expressive` and `Reduced` presets, and `Recipes.Tokens` supplies every recipe's default duration, ease, distance, scale, blur radius and stagger step; named arguments override one call. Reason: replacing `Recipes.Tokens` restyles the whole app.
- **The eases are named `Ease` and `EmphasizedEase`.** Reason: `Standard` is already a preset name.
- **The members are `init` properties that default to `Standard`'s.** An app writes `MotionTokens.Standard with { … }` or `new() { … }`. Reason: tokens will grow, and a member added to a positional record changes its constructor and `Deconstruct`, which breaks. `Standard`'s `OutBack()` is one shared instance, since records compare an ease by reference and each call makes a new one. Rejected: positional parameters, with later members as `init` properties beside them, which split one list of tokens in two.
- **`ColorSpace` and `Hue` are tokens.** They default to `Oklab` and `Shorter`, and `Recipes.Recolor`, a one-shot Tints recipe, mixes in them from each element's current color; reduced motion keeps it. Reason: no existing recipe had a color state with a known `from` (Glow starts from current, FlashTint snaps, particle palettes are fixed), so a new recipe was needed, and a color change is not motion.
- **Pages have their own tokens.** `PageDuration` and `PageEase` are members of `MotionTokens`, set by each preset. Reason: a page crosses the whole surface, so the duration and overshoot that suit a button do not suit it (under `Expressive` a full-width slide lasted 900 ms on `OutBack(2.2)` and overshot its host). Rejected: scaling `Medium` by a constant (a design system could not tune pages); fixed values inside each recipe (the tokens would stop restyling pages at all).
- **A preset's page ease never overshoots.** `Standard` is 350 ms on `Eases.OutQuart`, `Expressive` 500 ms on `Eases.OutQuint`, `Reduced` 150 ms on `Eases.None`. Reason: an overshoot on full-size travel uncovers the backdrop at the trailing edge. A token set or a call may still pass a spring. The Desktop checks kept `Standard`'s and `Expressive`'s values as proposed, at full speed and at 0.1×: forward and back, every recipe's arriving page slowed into place without passing its rest or uncovering the host at its trailing edge.
- **Recipes are factories that read the tokens at call time.** See BRIDGE-RECIPES.
- **The default scroll motion grows with the viewports traveled.** See BRIDGE-SCROLL.

## Non-goals

- Per-scope or per-engine tokens: there is one `Recipes.Tokens`, read at call time.
- Change notification when `Recipes.Tokens` is replaced: builders already made keep their values.

## Open items

- `Reduced`'s `PageDuration` and `PageEase` are the proposed values, not yet watched on the Desktop sample: the Desktop checks played the page recipes under `Standard` and `Expressive` only.
