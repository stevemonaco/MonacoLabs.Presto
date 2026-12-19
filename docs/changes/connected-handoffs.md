# One-way Connected flights, and everything else arriving around them

## Why

`Connected` assumes two views that fly into each other forever. A splash, a login or an onboarding screen hands over once, and Tempo's intro shows what that costs today:

- **A key stays live.** After the intro's ring lands on the Focus view, every later swap that rebuilds that view flies the ring from its last slot again and replays its anchors' fades. Tempo binds the key to `FocusViewModel.RingKey` and clears it on the first page swap.
- **The leaving side cannot say how its flight moves.** Motion is read only from the arriving element (BRIDGE-CONNECTED-004), so the intro's `IntroFlight` sits on the Focus ring and the title-bar wordmark, where it applies to every later arrival too.
- **"Fade in everything but the flying parts" has to be spelled part by part.** A fade on the arriving view would fade the flight with it, so Tempo marks eleven elements in two views with a `handoff` class.

Backlog items: the two `[BRIDGE-CONNECTED]` lines under Tempo findings, and BRIDGE-CONNECTED-022, whose requirement disagrees with the code.

## What

```xml
<!-- The intro -->
<Panel presto:Connected.Key="ring" presto:Connected.Role="Source" presto:Connected.MotionOut="{x:Static m:TempoMotion.IntroFlight}" />

<!-- The app -->
<Panel presto:Connected.Key="ring" presto:Connected.Role="Destination" />
<Grid presto:Connected.AnchorAround="ring" />
```

- **`Connected.Role`** says which way an element flies. `Both` is the default and today's behavior. A `Source` gives its place to the next arrival and never flies in. A `Destination` flies in and never gives its place away, so a rebuilt view shows its ring at rest.
- **`Connected.MotionOut`** on the leaving element shapes the flight out of it, when the arriving element sets no `Motion` of its own.
- **`Connected.AnchorAround`** on a container makes everything in it enter alongside that key's flight, except the branches that hold a flying element.

With these, Tempo drops `RingKey`, its eleven `handoff` classes and the misplaced `IntroFlight` setters.

## Decisions

- **Direction is a property of the element, not of the key or of time.** Reason: the two views know which end they are, and a role needs no state that outlives a view. Rejected: `Connected.Once`, which has to remember process-wide that a key has flown and needs a reset for sign-out and tests; a longer or shorter preparation lifetime, which guesses.
- **Precedence is the arriving `Motion`, then the leaving `MotionOut`, then `DefaultMotion`.** Reason: BRIDGE-CONNECTED rejected falling back to the leaving element's `Motion`, because on a round trip each side shapes the flight into itself. A separate property keeps that rule and gives the leaving side a voice only when it asks for one.
- **A prepared entry carries its `MotionOut`.** Reason: in a `ContentControl` swap the leaving element is gone when the arriving one attaches. The builder is snapshotted as it leaves.
- **`AnchorAround` splits the container at its flying branches.** Going down from the container, a child that contains no element flying with this arrival enters whole; a child that contains one is entered into. Reason: opacity on an ancestor would fade the flight, and the parts are exactly what an app would have marked by hand. Rejected: cutting the flight out of its ancestors by lifting it into the overlay, which stays a non-goal.
- **The parts are one batch.** They are the targets of one compositor animation in visual-tree order, so a stagger in the container's `Motion` cascades them. Reason: a handoff that fades eleven things at once looks like one fade, and the order is already there.
- **Parts are picked in the layout pass that follows the attach, before the first draw.** Reason: a keyed element attaches before its later siblings exist. Start values are written in that pass, so no part draws at rest first.
- **A flight's origin is `"Connected"`.** The layout transition keeps the diagnostics origin it was created under and gives it to its mirror. This makes the code match BRIDGE-CONNECTED-022, and DevTools then names every layout transition by what started it.

## Spec changes

**BRIDGE-CONNECTED**
- -001, -002, -009 and -010 gain the role: a `Destination` shall neither prepare its key nor be flown from while attached; a `Source` shall not fly.
- -004 changed to the precedence above.
- -005 and -017 extended to `MotionOut` and to a container's `Motion`.
- -022 keeps its wording and gains its test.
- Added:
  - When `Role` is not set, it shall be `Both`.
  - A key prepared by an element with `MotionOut` shall carry it to the arrival that claims it.
  - When a flight of its key is in flight in the layout pass after it attaches, a container with `AnchorAround` shall play its `Motion`, or `DefaultAnchorMotion`, on its outermost descendants that hold no element flying under any key, as one batch in visual-tree order.
  - With no flight in flight, the container shall show normally.
  - Detaching the container, or clearing `AnchorAround`, shall revert the batch.
- `ConnectedRole` joins the spec's `types`.

**BRIDGE-LAYOUT**: a transition's mirror shall carry the diagnostics origin current when the transition was created.

## Tasks

1. **Specs.** The wording above.
2. **Roles.** Tests: a source and destination pair through a `ContentControl` and a `TransitioningContentControl`; a rebuilt destination shows at rest; two destinations never fly from each other; changing the role on an attached element.
3. **`MotionOut`.** Tests for each step of the precedence, for a live and a prepared source, and for a builder the role cannot carry.
4. **`AnchorAround`.** Tests: one and two flying branches at different depths; a stagger; a part that also has `Presence.Arrive` (the later start owns the property, as for any two compositor animations); content templated late; no frame with a part at rest.
5. **Origin.** The test BRIDGE-CONNECTED-022 lacks, and one for a plain layout transition.
6. **Tempo.** The simplification above, with `IntroTests` unchanged. Watch the intro frame by frame on Desktop in both motion modes for a pop in the ring or the wordmark.
7. **Gallery.** The Connected XAML page's detail view uses `AnchorAround`, which replaces its per-element anchor.
8. **Docs.** `PublicAPI.Unshipped.txt`, the guide's Connected section with the splash handoff as its example, an AOT probe case, CHANGELOG.

## Open questions

None.
