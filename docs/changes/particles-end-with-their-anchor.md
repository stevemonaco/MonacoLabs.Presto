# Particle effects that end with their anchor

Builds on the `into` canvases of the particle recipes ([BRIDGE-PARTICLES](../specs/avalonia-bridge/particles.md)).

## Why

`Confetti`, `Sparkles` and `Burst` read their anchor once, when they are called: its bounds, its transform and its window. After that nothing looks at it again. An app that uses them met two symptoms:

- **Particles play on the wrong page.** Its navigator keeps the previous page in the tree, hidden with `IsVisible="False"`, so a swipe can reveal it. The page never detaches or unloads, so the app's cleanup never runs, and a looping `Sparkles` goes on at the badge's old place, over the new page. A one-shot does the same for as long as its particles live, up to 2.6 s for `Confetti`, and is usually fired without keeping the `ParticleEffect`.
- **Particles draw over a sheet that covers the badge.** They are in the window's `OverlayLayer`, above everything in the app's tree.

An effect ends early today only when its canvas detaches or changes scene (-076), when the scope it was created in is reverted (-077), or with a timeline (-061, -069). None of these happens when a page is hidden, and a recipe called from a click handler usually has no scope.

The second symptom already has an answer in 0.6.0: with `into`, the particles are drawn in a `CompositorCanvas` of the app's own, at that canvas's place in the z-order. A page wrapped in a `VisualLayerManager` does not help, as particle recipes stay on the window's layer on purpose ("Particles stay on the window"). What is missing is something that shows it, so this change adds a demo. The rest is about lifetime.

## What

**An anchored effect ends when its anchor is gone.** Gone means detached from the visual tree, or no longer effectively visible, whether the anchor or an ancestor was hidden. The particles are removed at once and the effect completes. The app keeps no handle:

```csharp
_ = Recipes.Burst(like);        // navigating away takes the sparks along
_ = Recipes.Sparkles(badge);    // ends when the badge's page is hidden
```

This is the default and has no switch. It holds for `Confetti`, `Sparkles`, `Burst`, `Disintegrate`, `Assemble` and `{presto:Burst}`, in the window's overlay and with `into`.

**Being gone is judged at the end of the turn.** An anchor that is moved to another parent, or hidden and shown again, within one dispatcher job keeps its effect. One that is still hidden when the job that called the recipe ends gets no effect.

**An ended effect stays ended.** When the anchor is shown again, the app starts a new one.

**A demo of z-order on the Particles page.** A new section, *Under the UI*, has a small app in a frame: a page with two sparkling badges and a sheet that slides over them. One badge uses the window's overlay and sparkles on top of the sheet; the other passes `into` a canvas that lies under the sheet, and is covered. A second button switches the framed app to another page by `IsVisible`, and both badges' particles go with their page.

What does not change: the overloads that take a canvas and a `Rect`, `Emit` and `Launch` have no anchor and run as they do now. The recipes still read the anchor's place once, so particles do not follow an anchor that moves.

## Decisions

- **Effective visibility counts, not only attachment.** Reason: a page kept hidden for a swipe back is exactly the case an app cannot catch, since nothing unloads. `Animate.OnAttached`, `Motion` and the marquee follow the same signal.
- **Opacity, clipping, scrolling and being covered do not count.** Reason: `Disintegrate` and `Assemble` set their own block's `Opacity` to 0, so an opacity rule would end them as they start, and a fade-out often launches the burst that goes with it. An anchor scrolled out of view usually comes back, knowing about it means a check on every layout pass, and confetti should not vanish because its button scrolled away. For particles that scroll, clip or get covered with their surroundings, an `into` canvas placed there does it exactly. Rejected: `Parallax`' in-view test, which suits a loop that pauses and resumes, not an effect that ends.
- **The particles are cleared at once.** Reason: whatever outlives the page is drawn over the next one, which is the bug. Rejected: `Stop`, which leaves up to 2.6 s of it; fading the live particles out over `Tokens.Short`, which is the same bug for a shorter time.
- **It ends as by `Complete()`, not `Cancel()`.** Reason: for the emitters the two are equal ("`Complete` on an emitter equals `Cancel`"), but a canceled `Assemble` leaves its title at `Opacity` 0, and the page would come back without it. It follows "An effect nothing can resume is completed, not frozen".
- **It is the default.** Reason: nobody who writes `_ = Recipes.Burst(control)` expects sparks on another page, and an opt-in would have to be known before the bug is met. Rejected: a parameter that opts in.
- **There is no parameter to opt out or to choose between stopping and clearing.** Reason: an effect that should outlive a control has the wrong anchor. One that stays works today: a parent, the page, or the window itself for `Confetti(from: Edge.Bottom)`, where the anchor only picks the window. An effect at the place of something being removed is a `Rect` in a canvas, as Arena's explosions are. Rejected: `outlive: true`, a sixth or seventh optional argument on three recipes and `{presto:Burst}` for a case that has a spelling.
- **This breaks three uses, and the changelog names them.** A burst on a row that is then deleted; confetti from a button in a dialog that closes on the same click; `into` with a game piece that is destroyed as it explodes. Each now shows nothing, or is cut short. The fix is one of the anchors above. A window used as the anchor also gets the reduced form, a pulse of the whole window, so the guide says to pass `reduced` with it.
- **It is judged at the end of the turn, in a job of `Send` priority.** Reasons: a control that is reparented detaches and attaches in one turn, and a badge is often shown by the same change that fires its burst. Code awaiting the effect also resumes as it completes, and must not run inside Avalonia's walk over the tree. The job runs before the next layout and render, so nothing is drawn late. `Presence` ends its batches the same way. Rejected: ending inside the event.
- **A looping effect does not resume.** Reason: it has completed. `Then()` has resolved, its scope has dropped it, and a one-shot that resumed would play its last half second out of context. Rejected: pausing `Sparkles` while hidden and going on when shown, as `Animate.OnAttached` does with loops, since the effect would then never complete on a page that stays hidden, and the two kinds of recipe would follow different rules.
- **`Then()` completes normally.** Reason: that is what it does after `Cancel` and after the canvas detaches (-028, -076). The code after an `await` therefore runs when the user navigates away, as it already does for those. Rejected: a canceled task, which would throw `TaskCanceledException` into every `await Recipes.Confetti(submit)`.
- **The reduced form does not follow the rule.** Reason: it is an animation of the anchor itself, so it is hidden with it, and ending it midway would leave the anchor's opacity between two values. The effect returned with it is already complete, so there is nothing to end.
- **Two events per effect, and no polling.** The effect subscribes to the anchor's `DetachedFromVisualTree` and to `IsEffectivelyVisibleChanged`, which Avalonia raises from the walk it already does and which Presto already reaches through `Animate.AddVisibilityHandler`. Both are dropped as the effect completes, however it does. Reason: a burst of 24 sparks costs two subscriptions once, and a long-lived anchor holds no finished effect. The overlay does not track anchors, since `into` effects need the same rule.

## Spec changes

**BRIDGE-PARTICLES**
- Added: when the anchor of a running effect of `Confetti`, `Sparkles`, `Burst`, `Disintegrate` or `Assemble`, in the overlay or with `into`, is detached or not effectively visible at the end of the dispatcher job in which it became so, the effect shall end as by `Complete()` (-057), and no frame drawn after that shall show its particles.
- Added: an anchor in a window but not effectively visible when the recipe is called shall be treated the same at the end of that job.
- Added: showing or attaching the anchor again shall not start the effect again.
- Added: a completed effect shall hold no subscription on its anchor.
- -020 unchanged: an anchor outside a window emits nothing. -025 unchanged: the reduced form plays whatever the anchor's visibility.
- -017 unchanged, and "Particles stay on the window" with it: `into` is the answer to z-order.
- Edge cases added: opacity, clipping and scrolling end nothing; during a page transition the old page stays visible, so its particles last until it is hidden; a hide that `Presence` holds for an exit ends the effect once the element is hidden; an effect in a timeline ends while the timeline plays on, and a loop that creates it again under a hidden anchor shows nothing.
- Edge case "The anchor's place in the canvas is read when the recipe is called" is kept.
- Threading and lifetime: a running effect is also held by its anchor.
- Decisions as above.

**CORE-PARTICLES**: no change. The core knows no anchor.

## Tasks

1. **End with the anchor.** `ParticleEffect` takes the anchor from the recipes and from `Disintegrate` and `Assemble`. Tests in `ParticleRecipeTests`, over the overlay and `into`, for each recipe where they differ:
   - `AnEffectEndsWhenAnAncestorOfItsAnchorIsHidden`: a looping `Sparkles` under a panel whose `IsVisible` turns false completes, has no live particle and draws no pixel in the next frame.
   - `AnEffectEndsWhenItsAnchorIsDetached`.
   - `AOneShotWhoseAnchorGoesAwayMidFlightIsCleared`: `Confetti` hidden at 300 ms leaves nothing on the page shown in its place.
   - `AnAnchorShownAgainStartsNothing`.
   - `AnAnchorMovedToAnotherParentKeepsItsEffect`, and one hidden and shown within a turn.
   - `AnAnchorShownInTheTurnOfTheCallGetsItsEffect`, and one that stays hidden gets none.
   - `AFadedOrScrolledAwayAnchorKeepsItsEffect`.
   - `AnAssembleWhoseBlockIsHiddenLeavesItShown`, and a `Disintegrate` leaves it at `Opacity` 0.
   - `AwaitingAnEffectEndedByItsAnchorCompletesNormally`, with a continuation that removes a sibling of the anchor.
   - `EffectsWithoutAnAnchorIgnoreHiddenControls`: a `Rect` recipe, `Emit` and `Launch`.
   - `ACompletedEffectLetsGoOfItsAnchor`: after it finishes, is stopped or is canceled, an anchor that lives on does not keep the effect alive.
   - `TheReducedFormPlaysOnWhenItsAnchorIsHidden`.
   - `AFirstEffectFromInsideANestedLayerUsesTheWindowsAndOutlivesTheNestedOne` expects the opposite today: it removes the nested layer with the anchor in it and looks for particles. It keeps its first half, and its second becomes: the effect ends, and the window's overlay plays the next one.
   - In `TimelineEffectTests`: a timeline whose effect ended this way plays on to its end and can be sought back and played again.
2. **Existing callers.** Check each anchored call in the samples against the rule: the Storefront badge, the Micro-interactions heart, Submit flow, Stickers, Kinetic poster, Particle type, the XAML page, and Tempo's intro and focus burst. Their tests pass unchanged, or the anchor moves to something that stays.
3. **Under the UI.** The Particles page section above, in a clipped frame, with a `Sheet` and an effects canvas between the page and the sheet, and its code beneath as its neighbors have. A badge that is shown again starts a new `Sparkles`. Under reduced motion the badges pulse, and the caption says that nothing is emitted. Tests in `ReferencePagesTests`: over the open sheet, the `into` badge leaves no pixel and the other one does; switching the framed page completes both effects; leaving the gallery page does too. Visual check on Desktop with `--page particles`, in both themes.
4. **Docs.** GUIDE, *Confetti, sparkles and bursts*: the lifetime rule, what to use as the anchor of an effect that should outlive a control, that a looping effect has to be started again when its page comes back, and a sentence on z-order that points to `into`; *Motion behind an overlay* links to it. XML docs on `Prebuilt.Particles` and `ParticleEffect`. CHANGELOG under Changed, naming the three uses it breaks. No public API changes.

## Open questions

None.
