# Give the shipped controls automation peers

## Why

A screen reader is told nothing about most of Presto's controls. `AnimatedText` has a peer of its own, `SplitFlap` and split text set an automation name, and `Marquee` hides its copies. The rest fall back to Avalonia's default peer: a dialog is not announced as one, a progress ring has no value, a pager has no position, and a toast appears in silence.

Keyboard focus is in better shape: `Modal` traps Tab and gives focus back to the opener.

It blocks apps with accessibility requirements, and the peers are part of what each control is, so they should be there before 1.0. Backlog: "Accessibility of the shipped controls".

## What

| Control | Role | Value or state |
|---|---|---|
| `Modal`, and `Sheet` and `Drawer` while they block what is behind them | `Window` | In the tree only while open |
| `Sheet`, `Drawer` otherwise | `Pane` | In the tree only while open |
| `ToastHost` | `List`, a polite live region | Announces each toast's text as it arrives |
| `ProgressRing` that only shows progress | `ProgressBar` | `Value` as a read-only range from 0 to 1 |
| `ProgressRing` that is held to confirm | `Button` | No Invoke |
| `Pager` | `Pane` | The slide as a range from 1 to the count, settable; slides off screen are left out |
| `PagerIndicator` | None | Hidden, as it repeats the pager |
| `Flip` | None | Only the face that shows is in the tree |
| `FilteredImage`, `ImageSequence`, `SpriteSheet`, `LottieView`, `ImageTransition` | `Image` | Left out unless the app names it |
| `Shine`, `ShaderCanvas`, `Connector` | None | Hidden, as decoration |

A name comes from the app through `AutomationProperties.Name`, as on any Avalonia control. Presto adds no text of its own.

`Accordion`, `Pane`, `Selection`, `SubmitButton`, `Swipe` and `Skeleton` are attached to controls that have peers already. The work checks them and changes only what the motion breaks, such as a collapsed body that can still be read.

**What does not change:** looks, motion, focus and keyboard handling.

## Decisions

**A modal has the `Window` role.** Reason: Avalonia's peers have no dialog role, and nothing in 12.2's sets UI Automation's `IsDialog`. Rejected: `Pane`, which says nothing of what opened.

**A toast is announced by its host.** Reason: Avalonia's Windows backend raises the live region event when the *name* of an element with a `LiveSetting` changes. A new element that arrives with its name set changes nothing, so the host's peer takes the newest toast's text as its name. Rejected: a live setting on each toast.

**Positions are ranges, not text such as "3 of 8".** Reason: Presto ships no localized strings, and a screen reader reads a range in the user's language.

**Peers follow the state, not the motion.** A sheet that is closing has left the tree, and a ring's value changes with `Value`, not with each frame. Reason: a peer that changed on every tick would flood the reader and allocate on the tick path.

**A ring held to confirm offers no Invoke.** It is confirmed by holding Space or Enter, as today, and the guide tells apps to say so in `AutomationProperties.HelpText`. Reason: the hold exists to prevent accidents (Tempo clears all data with it), and an Invoke would confirm at once. Rejected: an Invoke that confirms, and one that starts a hold, which would finish it unattended.

**Peers are internal.** Reason: nobody needs to derive from them, and internal ones can change after 1.0.

## Spec changes

- One requirement per row of the table, in the control's own spec: BRIDGE-MODAL, BRIDGE-SHEET, BRIDGE-SUBMIT (the ring), BRIDGE-PAGER, and those of the toast host, the flip card, the images, Lottie, the shine, the shader canvas and the connectors.
- **ARCHITECTURE**: the decision that positions are ranges and that peers follow state, since they cover every control, and the rule that a new control states its role in its spec.

## Tasks

1. **`ToastHost` first**, as it rests on an assumption about Avalonia: check on the Desktop gallery, with a UI Automation client listening for the live region event, that a toast raises it with its text, also when two arrive together and when the same text comes twice. The client is a throwaway script.
2. **`Modal`, `Sheet` and `Drawer`.** Tests through `ControlAutomationPeer.CreatePeerForElement`: the role, open and closed, and what is behind a blocking one.
3. **`ProgressRing`, `Pager`, `PagerIndicator` and `Flip`.** Tests: role, range, setting a pager's position, and which slides and faces are in the tree.
4. **Images and decoration.** Tests that an unnamed one is left out and a named one is an image.
5. **The attached behaviors.** Check each through its peers and the UI Automation client. Fix what is wrong, or record that nothing is.
6. **Docs.** GUIDE and CHANGELOG. Listening to the gallery's pages and Tempo's hold-to-clear dialog with Narrator needs a person, so it becomes a line under the backlog's manual checks. Note in the guide what was checked and on which platform: in Avalonia 12.2 only the Windows backend has live regions.

## Open questions

None.
