# Lottie and DevTools fixes

## Why

An external review of 0.7.0-preview.1 claimed bugs in the two optional packages (its items 25 to 28). These are the ones that reproduced, and two more found while checking them (the duplicated keys and the infinite numbers).

**Lottie: a bad file or a bad number gets past the checks.**
- A malformed `.lottie` archive can throw `NullReferenceException` (a `null` in the manifest's `animations` or in the animation's `assets`) or `ArgumentException` for a "key" parameter (a duplicated JSON key), where LOTTIE-PLAYBACK-017 promises `FormatException`. An app that catches `FormatException` around a user-picked file crashes.
- A JSON number too large for a `double` reads as infinity. `"w": 1e999` loads, and the view then throws "Invalid size returned for Measure" out of layout. `"fr": 1e999` loads with a `Duration` of 0.
- Nothing limits what an archive unpacks to. A 17 KB archive whose 16 MB image is used by two assets allocated 533 MB while loading.
- Writing `NaN` to `LottieView.Frame` or `Progress` is not clamped: both become `NaN` and Skottie is asked to seek there.

**DevTools: the gesture is lost inside flyouts and context menus.** With `UsePrestoDevTools`, Ctrl+Shift+F12 pressed while the focus is in a `Flyout` or `ContextMenu` with a native popup is swallowed and opens nothing.

Two small leftovers go with them: showing a view again after its render-thread playback has ended restarts that playback's engine for a tick, and the DevTools inspector holds the last inspected root after the selection is cleared.

## What

**Lottie**
1. Every archive `FromDotLottie` and `FromStream` cannot read throws `FormatException`, malformed JSON structure included. An `animationId` the manifest does not list still throws `ArgumentException`.
2. A composition whose `w`, `h`, `fr`, `ip` or `op` is not finite throws `FormatException`.
3. `FromDotLottie` reads at most 64 MB of unpacked data from one archive and throws `FormatException` past that.
4. `Frame` and `Progress` never hold `NaN`: with a composition a `NaN` frame becomes `InPoint`, and a `NaN` progress becomes 0.
5. A render-thread playback that has ended stays ended when its view is hidden and shown.

**DevTools**
6. `Attach`, `Open`, `Close` and `Toggle` on a popup act on the window (or other top level) that owns it, as they already do for the DevTools window. The gesture therefore toggles DevTools for the app's window from inside any native popup.
7. When the selection is cleared, the inspector lets go of the root it showed.

**What does not change**
- Plain JSON is not size-limited, and `LottieComposition.FromJson` still accepts duplicated keys.
- `UsePrestoDevTools` still attaches to every `TopLevel`, popups included.
- An ended root stays in the inspector while it is selected, even after the list has dropped it (see Decisions).
- DevTools' per-frame polling (DEVTOOLS-OVERLAY-013).
- No public API changes.

## Decisions

**Malformed archives are caught by shape, not by a blanket catch.**
- A `null` animation or asset entry is checked where it is read. A `null` manifest entry throws `FormatException`; a `null` asset is skipped, because plain JSON with `"assets":[null]` already loads and Skottie ignores it.
- `JsonNode` throws `ArgumentException` when an object with a duplicated key is first read. That one is turned into `FormatException` by a filter that lets the method's own `ArgumentException` for `animationId` through.
- Rejected: parsing with `AllowDuplicateProperties = false`. It would also reject duplicates deep inside layers, which load today because `JsonNode` never reads those objects.
- Rejected: catching `NullReferenceException`, which would hide real bugs.

**The limit is on what is read from one archive, not on the file.**
- The unpacked bytes of every entry read (the manifest, the animation and each embedded image, counted once per asset that uses it) are added up while they are copied, and passing 64 MB stops the read.
- Reason: the cost comes from the inlining. Each image is copied, written as base64 text and serialized again, so memory grows with unpacked size times uses. An entry's declared `Length` comes from the archive and cannot be trusted, and entries nobody reads cost nothing.
- 64 MB is far above any animation meant for an app (they are usually well under 5 MB) and below what hurts a phone much.
- Rejected: a limit on `FromStream`'s input or on plain JSON. There the cost is proportional to what the caller chose to open.
- Rejected: a public option. Nothing asks for one yet, and it can be added without a break.

**Numbers must be finite.** `JsonElement.GetDouble` returns infinity instead of failing, so `Number` rejects a value that is not finite. Reason: LOTTIE-PLAYBACK-002 already promises a positive `Size` and a finite `Duration`, and an infinite size throws from layout, far from the file that caused it.

**`NaN` shows the first frame.** Reason: `Math.Clamp` returns `NaN` for `NaN`, which breaks the invariant that `Frame` lies within the composition. `SpriteSheet` shows frame 0 for a `NaN` too (BRIDGE-FRAMES-003). Without a composition `Frame` is not coerced, as today; setting the composition then resets it. Rejected: throwing, since a binding or a spring can pass through `NaN` and a property setter should not crash the app.

**A popup stands for the top level that owns it.**
- `InspectedBy` follows `PopupRoot.ParentTopLevel` up, through nested popups, before it looks up the open panel.
- Reason: a `PopupRoot` has no overlay layer, so DevTools can never be shown in one, but its key handler still marks the gesture handled. A `Flyout` or `ContextMenu` popup is not in the window's visual tree, so the key event ends at the popup and never reaches the window's own handler. A `ComboBox`'s popup is in its template, so there the window sees the key first and it works today.
- Rejected: not attaching to `PopupRoot`. The keystroke would no longer be swallowed, but it would still do nothing in a flyout.

**The selected root outlives its row.** The list drops an ended root once 32 others have ended after it, but the inspector keeps showing it until another row is selected, the selection is cleared or DevTools closes. Reason: in a busy app 32 animations end within a second or two, and losing the root being read would make ended roots useless. The cost is one root and its targets held while DevTools is open; closing DevTools releases the whole panel. Rejected: dropping the selection with the row.

## Spec changes

**LOTTIE-PLAYBACK** (`docs/specs/lottie/lottie.md`)
- 002: "… any of `w`, `h`, `fr`, `ip`, `op` is missing, not a number or not finite, …".
- 017: "When the archive has no `manifest.json`, lists no animations, has a `null` in its list of animations, names an initial or active animation it does not list, has no JSON for the chosen animation, repeats a key in an object it reads, or is not a valid zip or JSON, `FromDotLottie` shall throw `FormatException`."
- 018: add "and skipping an asset that is `null`".
- Add under *Composition: dotLottie*: "When the entries `FromDotLottie` reads from an archive unpack to more than 64 MB together, an image counting once per asset that uses it, it shall stop reading and throw `FormatException`."
- 022: "While `Composition` is set, the view shall coerce `Frame` to `InPoint`..`OutPoint`, and `NaN` to `InPoint`; it shall always coerce `Progress` to 0..1, and `NaN` to 0."
- Add under *Render-thread playback*: "When the view is hidden and shown after its render-thread playback has ended, the visual's engine shall not run again."
- Decisions: the first four above.

**DEVTOOLS-OVERLAY** (`docs/specs/devtools/overlay.md`)
- 005: add "or in a popup that belongs to it".
- Add under *Hosting*: "`Open`, `Close`, `Toggle` and the attached gesture on a `PopupRoot` shall act on the top level that owns the popup, through any popups between them."
- 029: "The list shall keep one row object per timer or tween across refreshes, updated in place, and keep the selection until another row is selected or it is cleared, even when a filter hides its row or the row's root is no longer among the recently ended."
- 034: add "and holds no timer then".
- Edge cases: "Where popups are drawn in the overlay layer (Browser, mobile), the gesture pressed inside a `Flyout` or `ContextMenu` does nothing, since the event ends at the popup."
- Decisions: the last two above.

## Tasks

Tasks 1 and 2 share no source, test or spec file and can be built at the same time; both only add lines to `CHANGELOG.md`.

1. **Lottie.** `LottieComposition.cs`, `LottieView.cs`, `LottieVisualHandler.cs`, `lottie.md`, and the `FormatException` sentence and size limit in GUIDE.md's Lottie section.
   - `FromDotLottie`: read entries through one helper that counts bytes against the archive's budget (an internal constant). Keep accepting an entry with a UTF-8 byte order mark, which `JsonNode.Parse(Stream)` skips and the span overload does not.
   - `DotLottieTests.AMalformedManifestOrAssetListThrowsFormatException`: a theory over `[null]` and `[null,{…}]` as `animations`, and a duplicated key in the manifest and in the animation's root.
   - `DotLottieTests.ANullAssetIsSkipped`; `DotLottieTests.AnUnknownAnimationIdThrowsListingTheAvailableIds` stays green.
   - `DotLottieTests.AnArchiveThatUnpacksPastTheLimitThrowsFormatException`: an image used by enough assets to pass the limit, so the test never holds more than a few MB per entry; one just under it loads.
   - `LottieCompositionTests.InvalidInputThrowsFormatException`: add `1e999` for `w`, `h` and `fr`, and `-1e999` for `ip`.
   - `LottieViewTests.FrameAndProgressClampToTheComposition`: add `NaN` for both, and a valid write after it.
   - `LottieVisualHandler.Hide` resumes only a playback that has not completed. `LottieRenderThreadTests.ShowingAfterTheEndDoesNotRunTheEngineAgain`, sending `HiddenMessage(false)` to a handler of its own whose playback has ended, since in a view the completion job usually removes the visual first. `LottiePlaybackTests.UnderReducedMotionOneStartedWhileHiddenCompletesOnceShown` stays green.
2. **DevTools.** `PrestoDevTools.cs`, `RootInspector.cs`, `ScrubTrack.cs`, `TweenTable.cs`, `TargetHighlighter.cs`, `overlay.md`.
   - `InspectedBy` follows `PopupRoot.ParentTopLevel`.
   - `DevToolsShellTests.TheGestureInsideAPopupTogglesTheOwningWindow`: a theory over `Flyout`, `ContextMenu`, `ComboBox` and a flyout opened from inside another. The headless platform draws popups in the overlay layer by default; the test turns `AvaloniaHeadlessPlatformOptions.OverlayPopups` off on the running platform's options and restores it.
   - `RootInspector.Refresh` with no selection clears the track's root and cached texts and the tween table's rows; `TargetHighlighter.Update` empties its scratch list of visuals before it returns.
   - `DevToolsInspectorTests.ClearingTheSelectionLetsGoOfTheRoot`, through a `WeakReference`, with DevTools still open.
   - `DevToolsListTests.TheSelectedRootStaysInspectedAfterItLeavesTheList`: 33 later roots end.
   - By hand on Desktop: open a flyout in the gallery, press Ctrl+Shift+F12, and see DevTools open in the window and close again.

## Open questions

None.
