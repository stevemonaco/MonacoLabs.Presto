# Move the ready-made behaviors to the controls package

## Why

`MonacoLabs.Presto.Avalonia.Controls` took the controls out of the bridge, but six ready-made UI patterns stayed because they are attached properties: `Swipe`, `Selection`, `Accordion`, `Pane`, `SubmitButton` and `Skeleton`. They are finished pieces of UI like the controls, and nothing in the bridge uses them. `Toast`, in the controls package, does use `Swipe`.

The bridge's API is frozen at 1.0, so it should hold only what the rest builds on. The controls package first ships in 0.8.0-preview.1, so moving them in that release gives apps one migration instead of two.

The move was tried on a copy of the repo at `8cef1a5`. No code had to change beyond an XAML namespace mapping:
- The libraries, the test projects, the AOT probe and both Desktop heads build with no warnings.
- All four suites pass (11,294 tests), with the specs' paths updated.
- Both packages pack, and the only types reported missing from the bridge are the eight that move.

Not tried: publishing and running the probe under NativeAOT, the Browser and mobile heads, and looking at the samples.

The gain is a boundary, not size: about 1,900 lines and 82 lines of public API. In Release the controls assembly is 246 KB after the move, and the bridge's 1,094 KB.

## What

1. Eight public types move to `MonacoLabs.Presto.Avalonia.Controls`, with their two internal helpers:

| Feature | Public types | Internal |
|---|---|---|
| Swipe actions | `Swipe` | `SwipeTracker` |
| Selection indicator | `Selection`, `SelectionIndicatorMode` | |
| Accordion and collapsible pane | `Accordion`, `Pane` | |
| Submit button | `SubmitButton`, `SubmitState` | |
| Skeletons | `Skeleton` | `SkeletonSpan` |

2. An app that uses one of them adds the controls package and recompiles. Namespaces and the `presto:` prefix stay the same. XAML that names the assembly (`clr-namespace:MonacoLabs.Presto;assembly=MonacoLabs.Presto.Avalonia`, or `.Gestures`) has to name the new one for a moved type.

**What does not change**
- Any behavior, or any requirement's wording.
- `Ripple`, `Tilt`, `Magnetic`, `Popover`, `Reorder`, `Draggable`, `Transformable`, `Parallax` and every recipe stay in the bridge.
- `GestureOwners`, `GridLengthCodec` and `LayoutMotion`, which these features' specs list as sources, stay in the bridge.

## Decisions

**A ready-made UI pattern goes in the controls package, whether it is a control or an attached property.**
- This replaces the rule that a type you put in your view tree is a control and a property you attach is not. The bridge keeps what animates an app's own controls: motion, gestures and effects that apply whatever the control is for.
- Reason: these six give a control a role (an indicator, a spinner, action rows, a foldable section) rather than a motion. How a feature is attached says little about whether every app needs it.
- ARCHITECTURE section 4 rejected moving attached behaviors, because `Presence`, layout transitions and recipes work together inside the bridge. That holds for those, but no file of the bridge names any of these six.
- Rejected: leaving them until 2.0. It is the same break later, for more users.

**`Reorder` stays.**
- Reason: it adds no UI of its own. It is a drag gesture over the app's items, built on the bridge's drag and layout motion, and belongs beside `Draggable`.
- Rejected: moving it because it acts on one kind of control, as `Swipe` does. `Swipe` also hosts the action content behind a row.

**`Ripple`, `Tilt`, `Magnetic` and `Popover` stay.**
- Reason: the first three are effects for any control, and `Presence` installs `Popover` and counts a popup closing as a hide.

**Namespaces stay, and the controls assembly maps one more.**
- `Swipe` stays in `MonacoLabs.Presto.Gestures`, so the controls assembly maps that namespace to `presto:` too.
- Reason: "Avalonia packages share the core's namespace" (ARCHITECTURE), and nobody's `using` changes. Without the mapping, `presto:Swipe` would not resolve.

**No forwarding from the bridge**, for the reason the controls had: a forward needs a reference from the bridge to the controls, which already refer to the bridge.

## Spec changes

No requirement is added, changed or struck.

- **BRIDGE-SWIPE, BRIDGE-SELECTION, BRIDGE-ACCORDION, BRIDGE-SUBMIT, BRIDGE-SKELETON**: `package` becomes `MonacoLabs.Presto.Avalonia.Controls`, and `sources` get the new paths. The specs stay in `docs/specs/avalonia-bridge/`.
- **BRIDGE-ACCORDION**, Non-goals: "the bridge ships no themes" becomes "Presto ships no themes".
- **`docs/specs/README.md`**: two specs own types in both packages (image effects, shaders), no longer three.
- **ARCHITECTURE.md** section 4: "The ready-made controls are a package of their own" gets the new rule, its reason and the reason `Reorder` stays.

## Tasks

Run this after the proposals already in `docs/changes/`, and before tagging 0.8.0-preview.1. `control-lifecycle-fixes.md`, `gesture-lifecycle-fixes.md` and `internal-structure.md` edit these files at their present paths.

1. **Move the files** with `git mv`, keeping their folders: `Accordion.cs`, `Pane.cs`, `Selection.cs`, `SelectionIndicatorMode.cs`, `Skeleton.cs`, `SkeletonSpan.cs`, `SubmitButton.cs` and `SubmitState.cs` to the project's root, `Swipe.cs` and `SwipeTracker.cs` to `Gestures/`.
   - `ChildHost`, which `internal-structure.md` adds for `Selection`, `SubmitButton` and `SwipeTracker`, moves along if nothing in the bridge uses it by then.
   - Map `MonacoLabs.Presto.Gestures` in the controls' `AssemblyInfo.cs`.
   - Move the types' lines from the bridge's `PublicAPI.Shipped.txt` to the controls' (82 in the trial), and any in `PublicAPI.Unshipped.txt`.
2. **Specs**, as above. `SpecTests` and `SpecCoverageTests` check the paths, packages and type ownership.
3. **Packaging.** Add the eight types to the bridge's `CompatibilitySuppressions.xml`, by packing it once with `-p:ApiCompatGenerateSuppressionFile=true`. Check that the file goes from 36 entries to 44 and that the new ones are those types.
4. **Docs.**
   - CHANGELOG: extend the breaking change already under Unreleased with the eight types, and correct its last sentence, which says attached behaviors stay.
   - The controls package's README (a line for the behaviors, and the `assembly=` note) and the project's `Description`.
   - The bridge's README, if `api-polish.md` has named `Skeleton` there.
   - `GUIDE.md`: "The controls package" lists `SubmitButton` as staying; "Controls and behaviors", the swipe paragraph and "Skeletons" say which package each is in.
   - The controls row of the package table in `README.md`, `llms.txt`, and the layout table in `CLAUDE.md`, which sends what animates the app's own controls to the bridge.
5. **Verify the whole.** All four suites and the AOT probe. On the Desktop gallery, one page for each of the five features, and Tempo's task rows, whose swipes use the moved type.

## Open questions

None.
