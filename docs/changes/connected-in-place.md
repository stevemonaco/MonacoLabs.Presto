# Connected animations for views that stay in the tree

## Why

`Connected` treats arrival as attachment: an element flies when it attaches to the visual tree, and gives its place away when it detaches (BRIDGE-CONNECTED, "Arrival is attachment"). That fits a `ContentControl` that swaps views. It does not fit the most common phone layout, a list whose detail view covers it: the list stays attached, so opening a row flies out and going back flies nothing.

The gallery's Inbox page needed four workarounds, all recorded in the backlog under "Inbox findings" and "Candidate features":

- **Nothing flies back to a covered row.** The page takes the list out of the tree and keeps its scroll offset by clearing the `Template` of a `ContentControl` around it from a style.
- **A row that scrolls out of sight and back within three seconds flies in.** The virtualizing panel detaches its content, which prepares the key, and the next realization claims it. The page keeps its rows `Source` and turns them to `Both` through a class bound to their width, which is 0 until after the attach.
- **Reduced motion is ignored.** `DefaultMotion` and `DefaultAnchorMotion` have no reduced form, so a flight and its entrances play in full. The page writes its own `Flight` builder. Giving the default an instant reduced form is not enough today, because a flight that lands in one frame plays nothing around it (BRIDGE-CONNECTED-033).
- **`AnchorAround` animates parts nobody can see.** It picks a `TransitioningContentControl`'s spare presenter too, and a from-only entrance that starts there ends at a partial opacity. Tempo's `PageSwap` states its end values to avoid that.

## What

**Showing is arriving, hiding is leaving.** A keyed element arrives when it attaches *or becomes effectively visible*, and leaves when it detaches *or stops being effectively visible*. A list hidden by `IsVisible` under a compact reader then gives and takes flights in both directions:

```xml
<Panel>
    <ListBox ItemsSource="{Binding Messages}" IsVisible="{Binding !IsReading}" />  <!-- rows: Connected.Key="{Binding AvatarKey}" -->
    <local:Reader IsVisible="{Binding IsReading}" />                               <!-- avatar: the same key -->
</Panel>
```

The list keeps its scroll offset, selection and realized rows. `Anchor` and `AnchorAround` follow the same rule, so a reader that is shown again plays its entrance again. A hidden element holds no key: nothing flies from it, and it does not stop another element from preparing one.

**Virtualization is neither.** A row whose container the list recycles while its item is still in the list prepares nothing, so scrolling back to it shows it at rest.

**Reduced forms.** Under reduced motion the default flight lands at once, and the default entrance is a short fade. Entrances around a flight that reduced motion made instant still play.

**Hidden parts are left out** of an `AnchorAround` batch.

What does not change: a `Key` that changes on an attached element does not fly (BRIDGE-CONNECTED-006), roles, the claim order, the three-second lifetime, and flights being clipped by their ancestors.

## Decisions

- **Effective visibility counts as presence.** Reason: to the user, a covered view and a removed one are the same navigation, and which of the two an app uses is a matter of keeping state. `Animate.OnAttached` and `Motion` already follow effective visibility through the same internal Avalonia event (BRIDGE-ATTACH-032). This replaces "Arrival is attachment; a key change is not an arrival", whose second half stays. Rejected: an opt-in `Connected.IsActive` flag, one more thing to bind that always repeats `IsVisible`. Rejected: documenting the `Template` trick, which rebuilds every row on each Back.
- **An element never flies from an entry it prepared itself.** Reason: hiding a view and showing it again with no counterpart in between is not a handoff. Without this rule, a tab page shown again within three seconds after a resize would fly from its old slot.
- **The list's own hiding of a container is not leaving.** `VirtualizingStackPanel` hides recycled containers with `IsVisible`, so visibility changes that originate at an item container are ignored, and only those at or above the list count. Reason: recycling says nothing about the item.
- **The scrolling fix is on the leaving side.** Reason: when a row leaves, the list can say whether its item is still there. On the arriving side, a row realized by `ScrollIntoView` as the reader closes looks the same as one realized by a wheel, and the first should fly. Accepted: a row realized by hand within three seconds of the reader closing, when no row was there to receive the flight, still flies from the reader.
- **A reduced flight is instant, and the entrances fade.** Reason: the travel is what reduced motion asks to remove, and the fade keeps the change of view readable. The backlog line suggested a reduced flight "long enough that `AnchorAround` still fades its parts", which would keep the travel only to satisfy -033, so -033 changes instead. Rejected: crossfading the flown element, a non-goal of the spec.
- **A flight that did not move still plays nothing around it.** Reason: -033's other half stands. An instant flight because of reduced motion had somewhere to go; one between identical slots did not.

## Spec changes

**BRIDGE-CONNECTED**
- Added: a keyed element, an anchored element and an `AnchorAround` container shall be *present* while attached and effectively visible. "Attaches", "detaches" and "attached" in -001, -002, -009 to -011, -013 to -015, -018, -028, -030 and -034 are restated as "becomes present", "stops being present" and "present".
- Added: a change of effective visibility that originates at an item container shall make nothing below it arrive or leave.
- Added: when a keyed element leaves because its list recycled its container while the list is present and still holds the item, it shall prepare nothing.
- Added: a keyed element shall not claim an entry it prepared itself, and shall discard it.
- -008 changed: the slot is recorded on layout passes while the element is present, so the pass that hides it does not overwrite it.
- -023, -024 extended with the reduced forms: a flight of zero duration; `Opacity` from 0 over `Tokens.Short` with no delay.
- -030 changed: parts exclude descendants that are not visible.
- -033 changed: a flight that lands in one frame because its builder's reduced form does shall count as moving for `Anchor` (-013) and `AnchorAround`, when its source and slot differ.
- Decisions as above; the edge cases on `ContentControl` swaps gain the hidden-view case. The Reduced motion section's advice to give a reduced flight a duration is struck.

**BRIDGE-LAYOUT**: a flight's owner can tell an instant landing from one that had no distance to cover (internal).

**BRIDGE-REDUCED**: -028's examples name `Connected`.

## Tasks

1. **Tests for the order of events.** With hidden views, one binding hides the list and another shows the reader in the same turn, in either order. Write failing tests for both orders, in both directions, before changing code. Record in the edge cases which path (live element or prepared entry) each takes.
2. **Presence by effective visibility.** Share the visibility accessor in `Animate.cs` instead of copying it. Tests: hidden list and reader fly both ways; a hidden element is no source and does not block a preparation; an ancestor's `IsVisible` counts; an element attached hidden arrives when first shown; `Anchor` and `AnchorAround` replay when shown again; an element shown again with no counterpart does not fly; a `Presence.ExitOnHide` view leaves when its held hide ends.
3. **Virtualization.** Tests: a `Both` row scrolled out and back within three seconds stays at rest, with recycled and with new containers; a row whose item was removed still prepares; a list removed whole still prepares its rows; a recycled container's hide and show move nothing.
4. **Reduced forms and -033.** Tests: under reduced motion the default flight lands in one frame, while an anchored element and a container's parts fade; a flight with no distance still plays nothing; an app's own reduced form with a duration behaves as today.
5. **Hidden parts.** Test: a from-only batch over a `TransitioningContentControl` leaves its spare presenter alone, and it shows at full opacity when used later.
6. **Samples.** Inbox: hide the list with `IsVisible`, drop the `Template` style, the `placed` class and `InboxMotion.Flight`'s reduced form. Tempo's `PageSwap` goes back to a from-only motion. Visual check on Desktop with `--page inbox` at 500 and 1000 DIPs wide, with `--motion full` and `reduced`: open and close from the top, the middle and after scrolling; the list keeps its offset.
7. **Docs.** GUIDE, *Connected animations*: arrival as presence, a covered-list example, the reduced forms, and a note that a `ContentControl` reuses its view for content of the same type, so nothing flies between two messages unless the host builds a new view (the backlog's fourth `Connected` item). CHANGELOG under Changed: keyed elements hidden by `IsVisible` now take part.

Resolves these backlog lines: the two [BRIDGE-CONNECTED] candidate features, and the three [BRIDGE-CONNECTED] Inbox findings.

## Open questions

None.
