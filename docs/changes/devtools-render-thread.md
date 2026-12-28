# Show in DevTools that render-thread work exists

## Why

DevTools lists what the main engine runs. A compositor scene and a `LottieView.Playback`, which plays on the render thread by default, run on engines of their own, so the panel can say "Nothing is animating." while the screen moves. Freeze and the speed buttons do nothing to them either, which looks like a bug.

Compositor-promoted animations are listed already: they appear as rows, though freeze and dilation do not reach them.

The overlay spec has this as a non-goal ("Inspecting or controlling render-thread engines and compositor scenes") with its reason not recorded. Backlog: "Show that render-thread work exists".

## What

A line under the list, shown only while there is such work, such as *On the render thread, not affected by freeze or speed: 2 scenes, 1 Lottie*. Opening it lists each one, read-only: what it is (the scene's type, or the Lottie view), and the control that hosts it. Hovering an entry outlines the control, as hovering a row does.

A `ShaderCanvas` counts as a scene, since it draws through one.

When the list is empty and there is render-thread work, it says "Nothing is animating on the UI thread." instead.

Only the inspected window's work is listed.

**What does not change:** freeze, step, speed, picking, and the engine statistics. Nothing here is a control.

## Decisions

**Entries say what is attached, not what is moving.** Reason: whether a scene's engine is awake is known only on the render thread, and an idle scene is worth seeing too. Lottie views are listed while their render-thread playback runs, which the UI thread knows. Rejected: reading each engine's statistics across threads.

**The hosts report themselves; the panel does not search the visual tree.** `CompositorCanvas` and `LottieView` add themselves to an internal list of weak references in the bridge when they attach, or when playback starts, and leave it when that ends. Reason: the panel refreshes every frame, and walking a large tree that often would disturb what it measures. DevTools also need not refer to the Lottie package.

**Freezing scenes stays out.** Reason: a scene's engine belongs to the render thread and is reached only through messages, a freeze across threads would not stop both at the same instant, and scenes that follow the pointer would stop answering. This is the reason the non-goal lacked.

## Spec changes

- **DEVTOOLS-OVERLAY**:
  - Added: the line, its counts, the entries and the outline; that it is hidden while there is no such work; that only the inspected top level's work is listed.
  - Changed: DEVTOOLS-OVERLAY-074, the text of an empty list.
  - Changed: the non-goal becomes "Controlling render-thread engines and compositor scenes", with its reason, and the edge case that says they are not listed.
- **BRIDGE-SCENES** and **LOTTIE-PLAYBACK**: added, when each reports itself.

## Tasks

1. **The list** in the bridge, with `CompositorCanvas` and `LottieView` reporting. Tests: attach, detach, a scene swapped on a live canvas, playback that ends, is replaced or moves to the UI thread, and that a removed control is collected.
2. **The panel.** Tests: counts, entries, the outline, the hidden state, the empty text in both cases, another window's work left out, and that an unchanged line is not rebuilt (DEVTOOLS-OVERLAY-063).
3. **Look at it** on the Desktop gallery, on Particles, Lottie and Shaders, in both themes, docked and in its own window. Check that the line fits a phone's width.
4. **Docs**: GUIDE's DevTools section and CHANGELOG.

## Open questions

None.
