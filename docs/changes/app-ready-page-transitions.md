# App-ready page transitions

## Why

The page recipes were shaped to prove that `PrestoPageTransition` works on every Avalonia host, not tuned as motion an app would ship. The sample pass of December 2026 judged the gallery's Page transitions page poor and its transitions unusable in a real app. The causes are in the recipes, and both sample apps already work around some of them:

1. **Pages borrow the element tokens.** Every side lasts `Tokens.Medium` on `Tokens.Ease`: 450 ms on `OutCubic` under `Standard`, where Material's shared axis and fade-through last 300 ms and an iOS push 350 ms, each on a steeper curve. Under `Expressive` a full-width slide lasts 900 ms on `OutBack(2.2)`, so the page overshoots the host and shows the backdrop behind it.
2. **Nothing can be retuned.** `PageSlide` and `PagePush` take an edge and nothing else, no page recipe takes an ease, and the XAML forms take no more. Changing a duration means writing both builders by hand.
3. **Going back plays the ease backwards.** The back direction is the forward pair reversed, eases included (BRIDGE-PAGES-003), so `OutCubic` plays as `InCubic`: the page being returned to starts slowly and stops dead. `PageSharedAxis` also swaps its two durations, so the arriving page gets the 200 ms exit and the leaving page lingers for 450 ms. Tempo builds a mirrored pair by hand to avoid this (`TempoMotion.SharedAxisX`).
4. **Two pages are readable at once.** `PageFade` and `PageSharedAxis` fade the incoming page in from the first frame while the outgoing one is still fading out, so text lies over text for the first 200 ms. Only `PageFadeThrough` stages its fades.
5. **A push has no depth.** `PagePush` dims the covered page by setting its `Opacity` to 0.6, which shows whatever is behind the host through it (on a light theme the page gets lighter), and nothing separates the page sliding over from the one beneath, so two pages with the same background read as one surface.
6. **A dragged page runs ahead of the finger.** `Update` seeks the same eased animations (BRIDGE-PAGES-025), so halfway through a drag an `OutCubic` slide has already travelled 87% of the way.
7. **No recipe is shaped for a modal page.** `NavigationPage.ModalTransition` presents with `Start(null, modal)` and dismisses with `Start(modal, null, forward: false)`; nothing covers one page with another that stays in place.
8. **The XAML default points backwards.** `{presto:PagePush}` and `{presto:PageSlide}` with no `Edge` use `Edge.Left` (BRIDGE-MARKUP-024, inherited), so in a left-to-right app the next page arrives from the left.

The gallery page then shows the recipes at their worst: a 200 px card picked from a ComboBox, no app chrome to show what stays still, pages too empty to show ghosting or depth, three test-harness buttons beside two navigation buttons, and nothing that says which recipe suits which navigation.

## What

Page recipes become a small set chosen by how two pages relate, each tuned to be the default an app would keep:

| Navigation | Recipe | Motion after this change |
|---|---|---|
| Peers with no order (top-level destinations) | `PageFadeThrough` | The outgoing page fades out in the first 30%, then the incoming one fades in growing from 0.92. Unchanged in shape; timed by the page tokens. |
| Peers in an order (tabs, steps), parent to child on desktop | `PageSharedAxis(X, Y or Z)` | Both pages travel `Distance` (or scale, along Z) for the whole duration as one movement; the outgoing page is gone by 30% and the incoming one fades in from there. Going back mirrors the direction. |
| Parent to child (list to detail) | `PagePush(edge)` | The incoming page slides over from `edge`; the covered page shifts a third of the way the other way under a scrim. Going back uncovers it. |
| A modal task (compose, settings) | `PageCover(edge)`, new | The incoming page slides over from `edge` (`Bottom` by default); the covered page stays still under a scrim. Going back, or dismissing a modal, slides it away. |
| A continuous strip (carousel, pager) | `PageSlide(edge)` | Both pages travel the full size. A drag moves them exactly as far as the finger. |
| Pictures, or pages that share a layout | `PageFade` | A short linear crossfade (`Short`). |
| A brand moment | `PageBloom` | Unchanged. |

What makes them usable:

- **Page tokens.** `MotionTokens` gains `PageDuration` and `PageEase`. Page recipes read these instead of `Medium` and `Ease`, so an expressive token set no longer makes a page bounce and a design system tunes pages apart from elements.
- **Every recipe can be retuned.** Each page recipe ends with `duration` and `ease` arguments, and each XAML form takes `Duration` and `Ease`.
- **Back is a mirrored pair.** Every directional recipe sets `BackEnter` and `BackExit`: the direction flips, the eases and the timing do not, so the arriving page always gets the entrance.
- **Fades are staged.** Wherever both pages fade, the outgoing one is at 0 before the incoming one leaves 0.
- **A scrim gives depth.** A new `Scrim` key draws a black overlay over a visual at an animated opacity, on either thread. `PagePush` and `PageCover` use it instead of `Opacity`, so depth no longer depends on what is behind the host.
- **A drag is linear.** `Update` seeks its pair without eases, so a swiped page stays under the finger.
- **The XAML default points forward.** `{presto:PagePush}` and `{presto:PageSlide}` default to `Edge.Right`, `{presto:PageCover}` to `Edge.Bottom`.

What does not change: `PrestoPageTransition` itself (stacking, thread choice, take-over, cancellation, completion), its default of reversing a hand-built pair that sets no back builders, `PageBloom`, and the reduced form of every recipe (a `Short` crossfade per side, with no scrim).

The gallery's Page transitions page is rebuilt around a small app in a phone-sized frame, made of the hosts an Avalonia 12 app would use: tabs along the bottom, a list that pushes a detail page, a photo strip on the detail page that follows a drag, and a compose page presented as a modal. The tab bar and the navigation bar stay still while pages move. Beside the frame, three pickers choose the recipe for each kind of navigation (tabs, push, modal) and a code panel prints the markup of the host that last navigated. Under it, a grid plays every recipe on the same two pages at once, each tile labelled with what it is for, in the way the Motion tokens page compares presets. Writing your own pair and the stress checks (freeze the UI thread as a navigation starts, navigate again mid-flight on the other thread) move into collapsed notes at the bottom.

## Decisions

- **Pages have their own tokens.** `PageDuration` and `PageEase` are members of `MotionTokens`, set by each preset and defaulting to `Standard`'s in a token set that does not set them. Reason: a page crosses the whole surface, so the duration and overshoot that suit a button do not suit it. Rejected: scaling `Medium` by a constant (a design system could not tune pages); fixed values inside each recipe (the tokens would stop restyling pages at all).
- **A preset's page ease never overshoots.** `Standard` is 350 ms on `Eases.OutQuart`, `Expressive` 500 ms on `Eases.OutQuint`, `Reduced` 150 ms on `Eases.None`. Reason: an overshoot on full-size travel uncovers the backdrop at the trailing edge. A token set or a call may still pass a spring.
- **Recipes mirror; the transition still reverses.** Directional recipes set explicit back builders through one helper that takes a direction sign. `PrestoPageTransition` keeps reversing a pair with no back builders. Reason: mirroring is defined for a recipe that knows its own axis, but not for an arbitrary builder (function values, keyframes, scale). Rejected: changing the transition's default (breaks hand-built pairs that rely on reversal); an automatic mirror that negates `X` and `Y`.
- **Fades are linear and staged at 30%; travel takes the ease.** The outgoing page fades to 0 over the first 30% of the duration, the incoming one from 0 over the rest, both linear, while translation and scale run the whole duration on the ease. Reason: two readable pages never overlap, and the split matches fade-through, which already reads well. Rejected: a crossfade the length of the travel (the ghosting in item 4).
- **Shared axis is one movement.** Both sides of `PageSharedAxis` last the same duration, replacing the `Short`/`Medium` ratio. Reason: the two pages are meant to move as one sheet; different durations made the back direction give the entrance to the wrong page.
- **Depth is a scrim, not opacity or a shadow.** `Scrim` (0 to 1) is a black overlay drawn by a composition visual attached to the animated visual, above its content and inside its bounds. Reason: it looks the same on any backdrop and theme, it needs only an opacity track, so it runs on the render thread, and it is useful outside pages (dimming what sits behind a focused card). Rejected: `Opacity` (item 5); `ShadowBlur` on the incoming host, which forces the whole page through an effect layer on the UI thread; an overlay drawn from the incoming host beside itself, which breaks when the host clips.
- **`PageCover` leaves the covered page still.** It gets the scrim and no scale. Reason: a scaled page uncovers the host's background around it, outside the scrim. Rejected: receding to 0.96 as a sheet does.
- **A progress run has no eases.** `Update` builds its paused pair with every ease replaced by `Eases.None`, keeping each property's own start and length, so staged fades stay staged. Reason: the host supplies the progress and its own settle; easing it twice moves the page away from the finger.
- **The XAML edges default forward.** Reason: an unset `Edge` was the enum's first member, which nobody chose, and it plays a push backwards. This changes inherited behavior.
- **The gallery shows transitions in an app, then side by side.** One Reference page holds the app frame, the recipe grid and the notes. Reason: a transition can only be judged against chrome that stays still and pages with real content, and the grid is the comparison that worked for Motion tokens. Rejected: a second Showcase page for the app (the reference would keep its bare card).

## Spec changes

### BRIDGE-TOKENS (`motion-tokens.md`)

- Added: `MotionTokens` shall carry `PageDuration` and `PageEase`, which take part in equality and `with`; a token set that sets neither shall have `Standard`'s.
- Changed BRIDGE-TOKENS-003, -004, -005: `Standard` adds `PageDuration` 350 and `PageEase` `Eases.OutQuart`; `Expressive` 500 and `Eases.OutQuint`; `Reduced` 150 and `Eases.None`.
- Added: a page recipe shall take its default duration and ease from `PageDuration` and `PageEase`, except `PageFade` (`Short`), `PageBloom` (`Long`) and every reduced form (`Short`).

### BRIDGE-EFFECTS (`effects.md`)

- Added: when a `Scrim` frame is written, the bridge shall draw a black overlay over the visual's content, sized to its bounds and resized with it, at that opacity clamped to 0–1.
- Added: `Scrim` shall start from and read as the overlay's current opacity, or 0 without one.
- Added: while a `Scrim` frame is 0, and after a revert, the visual shall carry no overlay.
- Added: the behavior when the visual's composition child-visual slot is already taken (see Open questions).
- Added: a `Scrim(to, from, …)` builder shorthand beside the other effect shorthands.

### BRIDGE-THREAD (`animation-thread.md`)

- Changed BRIDGE-THREAD-006: `Scrim` is a key with a composition counterpart.
- Changed BRIDGE-THREAD-011: the message lists `Scrim` with the properties the compositor animates.
- Added: a compositor `Scrim` shall animate the overlay's opacity on the render thread, and a take-over in either direction shall hand the overlay's opacity over as BRIDGE-PAGES-022 and -023 do for transforms.

### BRIDGE-RECIPES (`recipes.md`)

- Changed BRIDGE-RECIPES-044: each page recipe shall return a new `PrestoPageTransition` whose sides default to `Tokens.PageDuration` and `Tokens.PageEase`, shall take `duration` and `ease` as its last arguments, and shall use only transform, `Opacity` and `Scrim` keys, except `PageBloom`.
- Added: every page recipe but `PageFadeThrough`, `PageFade` and `PageBloom` shall set `BackEnter` and `BackExit` to its forward pair mirrored in direction, with the same eases, durations and staging.
- Added: where both pages fade, the outgoing page shall reach `Opacity` 0 over the first 30% of the duration and the incoming one shall leave 0 from there, both linear.
- Changed BRIDGE-RECIPES-045: `PageFade` shall crossfade linearly over `duration`, default `Tokens.Short`.
- Changed BRIDGE-RECIPES-046: `PageFadeThrough` as now, over `duration` (default `PageDuration`), the incoming page's scale on `ease`.
- Changed BRIDGE-RECIPES-047: `PageSharedAxis` shall move both pages for the whole `duration` on `ease`, the incoming one from `+distance` and the outgoing one to `-distance` along `X` or `Y`, or from `Tokens.Scale` and to `2 - Tokens.Scale` along `Z`, with staged fades; going back the incoming one arrives from `-distance` (or `2 - Tokens.Scale`) and the outgoing one leaves to `+distance` (or `Tokens.Scale`).
- Changed BRIDGE-RECIPES-048: `PageSlide(edge)` as now, with `duration` and `ease`; going back the incoming page arrives from the opposite edge.
- Changed BRIDGE-RECIPES-049: `PagePush(edge)` shall slide the incoming page in from a full size towards `edge` above the outgoing one, which moves a third of the size the other way while its `Scrim` rises from 0 to 0.2; going back the outgoing page leaves towards `edge` above the incoming one, which returns from a third of the size while its `Scrim` falls to 0.
- Added: `PageCover(edge = Bottom)` shall slide the incoming page in from a full size towards `edge` above the outgoing one, which stays in place while its `Scrim` rises from 0 to 0.32; going back the outgoing page leaves towards `edge` and the incoming one's `Scrim` falls to 0. With one side missing (a modal) the other plays alone.
- Changed BRIDGE-RECIPES-050: the reduced form of `PageCover` is the same `Short` crossfade; no reduced form writes `Scrim`.
- Decisions: "Page recipes are transform and opacity only" and "Page recipe shapes" are rewritten from the Decisions above.

### BRIDGE-PAGES (`page-transitions.md`)

- Changed BRIDGE-PAGES-025: `Update` shall create its paused pair with every ease replaced by `Eases.None`, keeping each property's delay and duration, and seek both to `progress × Duration`.
- Changed BRIDGE-PAGES-032: restated from BRIDGE-RECIPES-047.
- Decisions: "Going back reverses the forward pair by default" gains that the recipes set their own back builders and why; "Progress seeks one paused run per transition" gains the linear rule.
- Edge cases: a `Scrim` taken over mid-transition is handed over like a transform.

### BRIDGE-MARKUP (`markup-extensions.md`)

- Changed BRIDGE-MARKUP-021: every page extension but `{presto:PageBloom}` takes `Duration` and `Ease`, and `{presto:PageCover Edge=…}` is added (`PageCoverExtension` joins `types`).
- Changed BRIDGE-MARKUP-022: the page extensions shall not derive from `RecipeExtension`; they take `Ease` in the `EaseParser` grammar and no `Delay`, `Stagger` or `Out`.
- Changed BRIDGE-MARKUP-024: when `Edge` is not set, `{presto:PageSlide}` and `{presto:PagePush}` shall use `Edge.Right` and `{presto:PageCover}` `Edge.Bottom`; `{presto:Slide}` keeps `Edge.Left`.

### Samples and docs

- `docs/ARCHITECTURE.md` §5: the Page transitions page decision (an app frame, a recipe grid, notes).
- `GUIDE.md`: the Page transitions section and the recipe table rows for `Pages`, with the table above saying which recipe suits which navigation.
- `docs/BACKLOG.md`: remove "`PageSharedAxis`'s exit travel without a direct test"; add the follow-ups under Open questions that are not taken.

## Tasks

1. **Page tokens.** Add `PageDuration` and `PageEase` to `MotionTokens` and the three presets; update `PublicAPI.Unshipped.txt`. Tests: `RecipeTests.EachPresetCarriesItsPageTokens`, `RecipeTests.ATokenSetThatSetsNoPageTokensHasStandards`.
2. **`Scrim` on the UI thread.** The key, the builder shorthand, the overlay's lifetime and resize. Tests: `EffectTests.ScrimDrawsABlackOverlayAtTheAnimatedOpacity`, `EffectTests.AScrimOverlayFollowsItsVisualsSize`, `EffectTests.AScrimAtZeroOrRevertedLeavesNoOverlay`, `EffectTests.ScrimStartsFromTheOverlaysCurrentOpacity`, and one for the taken-slot behavior once it is settled.
3. **`Scrim` on the compositor.** The composition counterpart and the hand-over across threads. Tests: `CompositorAnimationTests.AScrimAnimatesItsOverlayOnTheRenderThread`, `AnimationThreadTests.ScrimHasACompositionCounterpart`, `PageTransitionTests.AUIThreadRunTakesOverACompositorScrimFromWhereItStood`, `PageTransitionTests.ACompositorRunTakesOverAUIThreadScrimWithoutDrawingItTwice`; an AOT probe case if the overlay adds a trim hazard.
4. **Linear progress.** Tests: `PageTransitionTests.UpdateMovesAnEasedSlideInProportionToTheProgress`, `PageTransitionTests.UpdateKeepsStagedFadesStaged`.
5. **Recipes.** Shared `duration` and `ease` arguments, staged fades, mirrored back builders, the new `PageSharedAxis`, `PagePush` with its scrim, and `PageCover`; facade methods on `Recipes`. Tests: `RecipeTests.EveryPropertyOfAPageRecipeHasACompositionCounterpart` (extended to `PageCover`), `RecipeTests.PageRecipesReadThePageTokensWhenCalled`, `RecipeTests.ADirectionalPageRecipeGoesBackMirroredOnTheSameEase`, `RecipeTests.NoPageRecipeShowsBothPagesAboveZeroOpacityAtOnce`, `RecipeTests.APagePushScrimsTheCoveredPageInsteadOfFadingIt`, `RecipeTests.APageCoverLeavesTheCoveredPageInPlace`, `RecipeTests.ReducedMotionPlaysEachPageRecipesShortCrossfade` (extended), `PageTransitionTests.ASharedAxisMovesBothPagesForTheWholeDuration` (replaces `ASharedAxisDurationTimesTheIncomingPageAndScalesTheOutgoingOneByShortOverMedium`), `PageTransitionTests.APageCoverPresentsAndDismissesANavigationPageModal`.
6. **Markup.** `Duration` and `Ease` on the page extensions, `PageCoverExtension`, the default edges. Tests: `RecipeMarkupTests.PageMarkupExtensionsProduceTransitionsWithTheirSettings` (extended), `RecipeMarkupTests.AnUnsetPageEdgePointsForward`.
7. **The samples adopt them.** Tempo's `PageSwap` becomes `Recipes.PageSharedAxis(PageAxis.X)` and `SharedAxisX` is deleted; the gallery shell keeps `PagePush(Edge.Right)` and `PageFadeThrough()`. Tests: the existing `Tempo.Tests` and `PrestoGallery.Tests` shell tests, with their timings updated.
8. **The gallery page.** The app frame (tabs, a list that pushes a detail page, a photo strip that follows a drag, a modal compose page), the three recipe pickers, the code panel for the host that last navigated, the recipe grid, and the collapsed notes with a hand-built pair and the stress checks. Tests: `ReferencePagesTests.ThePageTransitionsAppPlaysThePickedRecipeForEachKindOfNavigation`, `ReferencePagesTests.ThePageTransitionsGridPlaysEveryRecipeAndStopsLoopingUnderReducedMotion`, `ReferencePageCodeTests.PageTransitionsPrintsTheMarkupOfTheHostThatLastNavigated` (replaces `PageTransitionsPrintsTheSelectedEdgeWithTheRecipeCall`).
9. **Docs.** `GUIDE.md`, `docs/ARCHITECTURE.md` §5, `docs/BACKLOG.md`.
10. **Desktop checks**, on `--page page-transitions`, at full speed and at the slowest speed setting:
    - Tune by eye and write the results back into the specs: `PageDuration` and `PageEase` per preset, the scrim strengths (0.2 and 0.32) and the fade split (30%).
    - Push and pop, cover and dismiss: the covered page darkens evenly, with no seam, and nothing shows through it.
    - Every recipe going back: the arriving page decelerates into place.
    - Drag the photo strip slowly and release at a quarter, a half and three quarters: the page stays under the pointer and settles without a jump.
    - Freeze the UI thread (Ctrl+U) as a push starts: the push finishes, scrim included.
    - Reduced motion: every navigation is a short crossfade and the grid does not loop.
    - `Expressive` tokens: no page overshoots its host.
    - Tempo: Focus, Stats and Tasks swap both ways as before, without the helper.

## Open questions

1. **A `Scrim` on a visual whose composition child-visual slot is taken** (`CompositorCanvas`, `AnimatedText`, a user's own visual). Recommended: write nothing and report it through `PrestoDiagnostics`, because throwing in the middle of a navigation is worse than a push without its scrim. The alternative is to throw `NotSupportedException`, as an unsupported compositor property does.
2. **`ScrimColor`.** Left out: black is the convention on light and dark themes. Add a color key now if a tinted or white scrim is wanted.
3. **The starting values** in Decisions (350 ms on `OutQuart`, scrims of 0.2 and 0.32) are estimates until task 10; say now if `Standard` should start from other numbers.
4. **The XAML default edge** changes inherited behavior for anyone who wrote `{presto:PagePush}` with no `Edge`. Recommended: change it, with a line in the release notes.
5. **A mirrored back for hand-built pairs.** Not in this change; a pair that wants one sets `BackEnter` and `BackExit`, as now.
6. **Follow-ups for the backlog, not this change**, unless one should be pulled in:
   - Direction and choice per navigation for `TransitioningContentControl`: both sample apps carry an `IsBack` view-model property bound to `IsTransitionReversed`, and the gallery shell swaps `PageTransition` in code and starts a push by hand, because one host has one transition and no notion of depth or order.
   - A back swipe that follows the finger: `NavigationPage`'s edge swipe only calls `PopAsync`, and only a `Carousel` drives `Update`.
   - An edge shadow on the covering page, and flipping `Edge` under a right-to-left `FlowDirection`.
