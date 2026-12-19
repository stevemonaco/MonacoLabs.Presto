# Reward stickers: a showcase page, not a library feature

## Why

A reward sticker is the small badge a playful app gives for something well done. It springs or slams in, draws its own icon, throws off a ring and a few sparks, and then flies to where it is kept. It was requested for Presto, with the question of whether it deserves a recipe or a control of its own.

It does not. Every part of it exists already:

| Part | What plays it |
|---|---|
| Springs in with a twist | a builder with `Scale` and `Rotate` on `Eases.Spring` |
| Slams down | `Recipes.PopIn(scale: 2.5)`, as BRIDGE-RECIPES decided when it rejected `Recipes.Slam` |
| The ring and icon draw themselves | `Recipes.DrawIn` |
| One icon turns into another | `Recipes.MorphIcon` |
| Sparks and twinkles | `Recipes.Burst` and `Recipes.Sparkles` |
| The surface shakes under a slam | `Recipes.Shake` |
| Flies into its place | `PrestoAvalonia.CreateMotionPath` |
| A ring rings out; rays turn behind it | a few tweens on an ellipse and on a drawn fan |

What is missing is an example. No page shows how to stack these on one timeline so that they read as a single object with weight, and that is the hard part.

## What

A Showcase page, **Stickers** (`--page stickers`): a sheet with six empty places, each a faint outline of what belongs there. Tapping one earns its sticker. It plays large over the sheet, then flies into its place, which gives a little as it lands. Tapping an earned sticker plays it again where it is. A "Start over" button empties the sheet.

Each sticker is a raised disc on a darker lip, with a gloss, a ring and an icon, all drawn in code. The six have a nature-walk theme: sun, leaf, wave, peak, moon and flame. They show three strengths of the same idea:

- **Light** (leaf, wave): springs in with a twist, and the ring and icon draw on.
- **Heavy** (peak, flame): slams down from above, the ring rings out on contact and the sheet shakes.
- **Grand** (sun, moon): rays turn behind it, sparks fly, and once it has landed the icon morphs, the sun into a moon and the moon into a sun.

"How it's built" prints the sticker's timeline, the flight and the rays.

## Decisions

- **A sample, not a control.** Reason: a sticker is mostly its look (disc, lip, gloss, icon), and that is the part every app would want to change. A control would be a list of colors and sizes around one fixed design. Rejected: a sticker control, templated or not.
- **Not a recipe either.** Reason: a recipe is one verb for any element. This is a timeline over five particular layers, so it would have to demand a particular visual tree. Rejected: a recipe that takes the layers as arguments, which is no shorter than the timeline.
- **The expanding ring stays in the sample.** Reason: it is one ellipse with a scale, an opacity and a stroke thickness. Beside `Burst`, which needs a particle surface, there is little for a recipe to hide. If a second page wants one, it goes to the backlog with both uses as evidence.
- **The rays stay in the sample.** Reason: they are a static drawing that spins with `Recipes.Spin`; the motion is already covered.
- **Recipes wherever one fits.** Reason: the page should show that the pieces combine. Where a recipe almost fits and has to be rewritten by hand, that is a finding for the backlog, not a quiet workaround.
- **One timeline per sticker, with the contact as a label.** The ring, the sparks and the shake are placed relative to the moment the disc touches down. Reason: a slam reads as heavy only if everything answers the same frame, and a label keeps that true when the entrance is retimed.
- **The rays' entrance and their spin sit on two elements.** A wrapper scales and fades in on the UI thread while the fan inside it turns on the render thread. Reason: transforms from the two threads multiply on one element (BRIDGE-THREAD), and the spin has to survive a busy UI thread.
- **The flight scales about the sticker's center, into the exact place of the one on the sheet.** Reason: the flying sticker is then replaced by the resting one with no visible swap.
- **Earning another sticker finishes the first.** It lands at once. Reason: two large stickers over one sheet is clutter, and no tap may be lost.
- **Reduced motion fills the place.** The sticker fades in on the sheet with its ring and icon complete. There is no large version, flight, shake, rays or sparks. Reason: those are the motion, and the reward is the sticker.
- **No headline.** Reason: springing letters are shown on the typography pages, and here they would compete with the object.

## Spec changes

None planned. Whatever the page turns up in the library changes the spec that owns it, with a bridge test. ARCHITECTURE §5 gains a line for the page and the reason there is no control.

## Tasks

1. **The sticker, still.** One control in `Showcase/` that draws the layers for an icon and a color at any size. Six icons from one grid, each as a stroke to draw and an outline to fill. Judge all six at 160 and at 64 on the sheet before anything moves. The ring is one open figure that starts at the top, so it draws clockwise from there.
2. **The timeline.** Light and heavy entrances, the ring that rings out, the drawn ring and icon, the icon filling in. Tests: each layer ends at rest and complete; the ring starts on the contact label in both entrances; playing again halfway starts clean.
3. **Grand.** Rays, sparks, twinkles and the morph. Test first that `MorphIcon` works on a path that `DrawIn` has just drawn, since no page combines the two today. If it does not, fix it under BRIDGE-RECIPES.
4. **The sheet.** Earning, the flight, the landing, replay, Start over. Tests: the sticker lands exactly on its place after a resize during the flight; earning a second one during the first leaves both on the sheet; leaving the page mid-flight leaves nothing behind and the engine idle.
5. **Reduced motion, keyboard and phone.** Places are buttons with names that say whether the sticker is earned. Tests for all three.
6. **The page.** Captions, "How it's built", a contact sheet of each strength at six moments in both motion modes, at 1400×1000 and 400×850. Fix what reads wrong.
7. **By hand.** Watch each strength on Desktop in both motion modes: a slam has to feel heavy, and the swap at the end of a flight must not show.
8. **Docs.** The guide's recipes section links the page as its example of combining recipes on a timeline. CHANGELOG has no entry, since no package changes, unless a fix from task 3 needs one.

## Open questions

None.
