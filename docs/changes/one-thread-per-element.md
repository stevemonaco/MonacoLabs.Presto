# Keep an element's motion on one thread while it combines

## Why

Under `PrestoAvalonia.Thread="PreferCompositor"` each builder picks its own thread. One builder never splits: if the compositor lacks one of its properties, all of it plays on the UI thread. Two builders on one element can, and then a render transform and a composition transform multiply, each on a clock of its own. While the UI thread is blocked, one goes on and the other stands still.

Measured headless, on a 40 px card whose entrance scales from 0.5 over 480 ms and whose hover scales to 1.5 over 160 ms, hovered 160 ms in:

| The card's builders | Frame after the hover | Hover done, entrance still running | 240 ms UI-thread freeze |
|---|---|---|---|
| both on the UI thread (correct) | 26 px, then 32 | 60 px | both stop |
| entrance with a shadow on the UI thread, hover on the compositor | 26 px, then **20** | 50 px | the hover goes on over a stopped entrance |
| entrance on the compositor, hover with a shadow on the UI thread | 26 px, then 28 | 50 px | the entrance goes on under a stopped hover |

The second row is wrong with nothing blocked: the card shrinks before it grows, as the compositor track seeds from the render transform it then multiplies with. The third is what `Recipes.Lift` does on every card with an entrance. BRIDGE-THREAD-049 only warns about both, in Debug builds.

This replaces a backlog item that asked for `Lift` and `Glow` to play their transform on the compositor and leave the shadow behind. That would split one builder across the two clocks.

## What

While two animations of one element combine, they play on one thread. Two animations combine when both move a transform, or both animate the opacity or the same brush property. When one of them has to play on the UI thread, the other joins it there:

- **The UI-thread one is already playing.** An entrance, trigger or state that starts on the element plays on the UI thread too.
- **The UI-thread one starts second.** The compositor animation moves to the UI thread in the same frame and goes on from where it is drawn.

Nothing moves when the two do not combine, so a `Glow` on hover leaves the entrance on the render thread, and Tempo's backdrop keeps drifting there while a state recolors it.

Only `PreferCompositor` is affected. `UIThread` never mixes, and `Compositor` already throws for what does not fit.

## Decisions

- **The thread is settled when two animations meet, not when the element attaches.** Reason: most cards have both an entrance and a `Lift`, and deciding up front would take every such entrance off the render thread, which is what the setting is for. A blocked UI thread cannot start a hover, so the switch never costs smoothness during a freeze. Rejected: one thread per element, picked at attach.
- **Only what combines shares a thread.** Reason: the shift comes from two transforms multiplying, or from two writers of one property. A color and a position each stay right on a clock of their own. Rejected: every animation of the element, which would put Tempo's all-day drift on the UI thread after one mode change.
- **The UI thread wins.** Reason: it carries everything, and an element that stands still whole beats one that moves wrongly.
- **One builder is never split.** `Lift` keeps its shadow and its transform on the UI thread. Reason: a split builder has two clocks, so the shadow would lag the lift whenever the UI thread is busy. Rejected: a compositor `Lift` with a UI-thread shadow.
- **A moved animation goes on from its mirror's resolved values, not from its builder.** Reason: `Gather` and any function value may draw at random, so resolving the builder again would send the element somewhere else. Delay, stagger index, loop position, callbacks and `Then` carry over, and `OnBegin` does not fire twice.
- **States come back as a rebuild does.** States that joined a UI-thread entrance or trigger return to the compositor when it ends, through the `Lend` and `TakeBack` that exits use. If it ended away from the element's base transform, they stay until it is reverted. Reason: the value it holds would multiply with them again.
- **A moved entrance stays on the UI thread until it ends; a moved loop returns.** Reason: an entrance has little left to play, while a loop such as `Breathe` would otherwise stay on the UI thread for as long as the element lives after one hover.
- **Elements are not grouped.** A list row, a child or a sibling may play on another thread than its neighbor. Reason: grouping a batch, a panel or a state's followers would let one element take all of them off the render thread, and a batch does not know its later members when the first one starts. `Thread="UIThread"` on the list or the panel keeps it together.
- **Layout moves stay on the compositor.** Reason: they have no UI-thread form, and their offset adds to a state's rather than scaling it, so nothing lands in the wrong place. A row whose entrance plays on the UI thread can still stand still in a freeze while its siblings slide, under the default `Thread` too. The guide says so.

## Spec changes

**BRIDGE-THREAD**
- Added:
  - Two animations of an element combine when both animate transform shorthands, or both animate `Opacity` or the same brush property.
  - Under `PreferCompositor`, an arrival, held exit, trigger or `Motion` state that combines with one playing on the UI thread shall play on the UI thread.
  - When an arrival, trigger or state starts on the UI thread and combines with one on the compositor, the latter shall move to the UI thread in the same commit, from where it is drawn, with its time, delay, loop, resolved values and callbacks kept.
  - A loop that was moved shall return to the compositor when nothing on the UI thread combines with it.
- -049 keeps its warning for animations started through code with a thread argument. An element's own arrivals, exits, triggers and states shall log none.
- Decision "One owner per composition property" gains the rule. The default-thread decision's trial is run again, where the 9 Storefront warnings should be gone.

**BRIDGE-PRESENCE** -062 and **BRIDGE-ATTACH** -029: the thread asked for, unless the animation combines with one on the UI thread.

**BRIDGE-MOTION**
- -071 gains the same exception. -074 extended to a property taken from an animation that was moved.
- Added: states that joined a UI-thread arrival or trigger shall go back to their own thread when it ends at the element's base transform, or when it is reverted.

## Tasks

1. **Spike.** Move a running `CompositorAnimation` to the UI thread from its mirror: a staggered arrival still in its delay, an unseeded `Gather`, a spring, an alternating loop, a brush. Show that no frame jumps, and record what a move costs. If the mirror cannot drive the element itself, record the way chosen.
2. **States join a UI-thread arrival.** `Presence` lends the states while such an arrival plays. Tests: the second row of the table draws what the UI thread draws, frame by frame; a hover in and out during the entrance; an entrance that ends away from base; a detach halfway.
3. **An arrival joins a UI-thread state.** Tests: the third row; `Glow` leaves the entrance on the compositor; a state that holds at the attach; a completed arrival that rests away from base; a held exit starting right after a move.
4. **Triggers.** `OnTapped` with a `Pulse` on a card held by `Lift`; an `OnAttached` loop that moves for a hover and returns after it; `OnChanged` during an entrance.
5. **Freeze tests.** Each pair above with only the compositor's clock running for 240 ms: the parts that combine stand still together, and the first frame after it matches the UI thread.
6. **Trial.** The gallery's tests with `PreferCompositor` at the window, as before, beside the earlier numbers. The setter is not left on.
7. **Gallery and docs.** The States page's card gets an entrance to replay, watched on Desktop with the freeze button and a real mouse. The guide's "Choosing the thread" replaces its warning about hover scales with the rule, and says what can drift between elements and how to pin a list. An AOT probe case, CHANGELOG.

The exits inside an `ExitOnHide` host take the host's thread (BRIDGE-PRESENCE), so each of them follows the rule on its own element.

## Open questions

None.
