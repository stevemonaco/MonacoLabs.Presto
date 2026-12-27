# A package for the controls

## Why

`MonacoLabs.Presto.Avalonia` holds both the adapter that animates any Avalonia control and some twenty finished controls, such as `Sheet`, `Modal`, `Pager` and `Glass`. An app that only wants `control.Animate(…)` gets all of them in its references and its autocomplete, and nothing in the build keeps the adapter from depending on a control. Moving public types breaks every app that uses them, so it should happen while the packages are in preview: this is for 0.8.0-preview.1.

The split was tried on a copy of the repo, with the design below. The five libraries, the gallery's Desktop head and Tempo build. Of the bridge suite's 6,233 tests one fails, the check that each public type has a spec, which task 3 changes. Both packages pack. Not tried: the gallery's and Tempo's own tests, the AOT probe, and the Browser and mobile heads.

The gain is a boundary, not size: in Release, the new assembly is 204 KB and the bridge's is still 1,135 KB.

## What

1. A new package, `MonacoLabs.Presto.Avalonia.Controls`, holds the shipped controls and depends on `MonacoLabs.Presto.Avalonia` at exactly its version.
2. An app that uses one of them adds the package and recompiles. Namespaces and the `presto:` prefix stay the same, so its code does too, with one exception: a XAML namespace that names the assembly (`clr-namespace:MonacoLabs.Presto.Controls;assembly=MonacoLabs.Presto.Avalonia`) has to name the new one.

| Moves | Stays in the bridge |
|---|---|
| `Sheet`, `Drawer`, `Modal`, `ToastHost`, `Toast`, `{presto:ShowToast}` | `AnimatedText` |
| `Pager`, `PagerIndicator`, `PullToRefresh`, `ProgressRing` | `PrestoImageBase` |
| `FilteredImage`, `ImageSequence`, `SpriteSheet`, `ImageTransition` | `CompositorCanvas` and scenes |
| `Glass`, `GlassGroup`, `Shine`, `Distort`, `ShaderCanvas`, `ShaderAnimation` | `ShaderEffect`, `ShaderProgram`, `ShaderSupport` |
| `Connector`, `MorphSurface`, `Marquee`, `Flip`, `SplitFlap` | Recipes, and attached behaviors such as `Ripple`, `Swipe`, `SubmitButton` and `Skeleton` |

Enums and event arguments go with their control. In all, 36 public types move.

**What does not change**
- The Lottie and DevTools packages, which do not need the controls. `LottieView` builds on `PrestoImageBase`.
- `Recipes.PlayFrames`, and the builder methods for image filters (`Brightness`, `Tint` and the others).
- The Skia backend stays in the bridge (see Decisions).

## Decisions

**Controls move; what animates a control of the app's own stays.**
- Reason: the bridge is then what every app needs, and the line is easy to tell: a type you put in your view tree is a control, a property you attach to your own control is not.
- Rejected: moving recipes and attached behaviors as well. `Presence`, layout transitions and recipes work together inside the bridge, and separating them would need far more than the four small interfaces this split does.

**`AnimatedText` stays.**
- Reason: it is the bridge's second kind of text. `TextReveal`, the text recipes, `Presence` and the glyph tracks each treat it beside a split `TextBlock`, and its pieces (`GlyphPiece`) are animation targets of the bridge.
- Rejected: moving it with its glyph code, which would leave the text recipes needing a hook into another package for half of what they do.

**`PrestoImageBase` stays.**
- Reason: the builder's filter methods name its properties, and `LottieView` derives from it. Moved, it would take about 75 builder methods along and make Lottie depend on the controls.

**`ShaderAnimation` moves with `ShaderCanvas`.** It is the handle of that control alone, and holds it.

**The bridge learns about a control through four internal interfaces.**

| Interface | Implemented by | Asked by |
|---|---|---|
| `IDrawnLine` | `Connector` | the `Draw` shorthand |
| `IFrameControl` | `SpriteSheet`, `ImageSequence` | `PlayFrames` |
| `IContentStage`, `IContentSlot` | `MorphSurface`'s own panels | `Presence`, to tell content the surface moves itself |

- `ConnectorEnd` stays in the bridge, since the compositor and layout transitions tell it about every move.
- Reason: these are the only places where the bridge named a control that moves.

**The new package is a friend of the bridge.**
- `InternalsVisibleTo`, as for Lottie and DevTools, and pinned to the exact version by `PinSiblingPackages`.
- Reason: the controls draw through the internal render seam and share the arena, the dismissal of popups and the reduced-motion followers. Without friend access the compiler reports at least 84 errors in 13 files. Making those members public would freeze them before 1.0.

**No forwarding from the old assembly.**
- Reason: a type forward needs a reference from the bridge to the controls, which already refer to the bridge. An app compiled against 0.7 has to be recompiled.
- Rejected: turning `MonacoLabs.Presto.Avalonia` into a package that only refers to an adapter and the controls. It would keep old references working, but keep the all-in-one install as the default.

**Folders and namespaces stay.**
- The project's root namespace is `MonacoLabs.Presto`, with `Controls/` and `Shaders/` folders, so `MonacoLabs.Presto.Controls` spans two assemblies, as `MonacoLabs.Presto` does.
- Reason: "Avalonia packages share the core's namespace" (ARCHITECTURE), and nobody's `using` changes.

**The control specs stay in `docs/specs/avalonia-bridge/`.**
- That folder covers both packages. A spec's `package` names either one, and the ownership test reads both assemblies together.
- Reason: a requirement id starts with its folder's prefix and is never reused, so a new folder would renumber 17 specs, and three of them (`image-effects.md`, `shaders.md`, `progress-and-submit.md`) own types on both sides.
- Rejected: a `controls/` folder with a prefix of its own.

**The Skia backend does not move yet.**
- Reason: Avalonia is about to have more than one renderer (SkiaSharp, NSkia, NImpeller), and their APIs decide where that line belongs. The internal seam already keeps Skia in one folder. The backlog line [BRIDGE-BACKENDS] stays.

## Spec changes

- **BRIDGE-MARKUP** (`markup-extensions.md`). The requirement from `api-polish.md` that every public namespace is mapped to `presto` covers both assemblies.
- **The 14 specs whose types all move**: `package` becomes `MonacoLabs.Presto.Avalonia.Controls`, and `sources` get the new paths. They are `connectors`, `distort`, `flip-card`, `glass`, `marquee`, `modal`, `morph-surface`, `pager`, `pull-to-refresh`, `sheet`, `shine`, `split-flap`, `sprite-frames` and `toast-host`.
- **The three mixed specs** keep `MonacoLabs.Presto.Avalonia` and get the new paths.
- **BRIDGE-BACKENDS** (`render-backends.md`). The rule that only `Rendering/Skia/` names Skia covers the new project too.
- **`docs/specs/README.md`** and the bridge's `index.md`: the folder covers two packages.
- **ARCHITECTURE.md**: the packages section gets the decisions on what moves, on friend access and on Skia.

## Tasks

Run this first, so the other proposals edit the controls in their new place.

1. **The interfaces, inside the bridge.** Add the four and use them in `Shapes/DrawAccessor.cs`, `Targets/AvaloniaObjectTargetAdapter.cs`, `Prebuilt/Sprites.cs` and `Presence`. The suites stay green with everything still in one project.
2. **The project.** Create `MonacoLabs.Presto.Avalonia.Controls`, move the files with `git mv`, and add it to the solution.
   - `InternalsVisibleTo` for it in the core and the bridge, and from it to the bridge tests and the AOT probe.
   - `AssemblyInfo.cs` with the XAML mappings for `MonacoLabs.Presto`, `.Controls` and `.Shaders`.
   - Move the types' lines from the bridge's `PublicAPI.Shipped.txt` to the new project's (568 lines in the trial).
   - Doc comments in the bridge that link to a moved type name it in plain code instead (about ten).
   - References from the bridge tests, the AOT probe, the gallery and Tempo. Two gallery pages name the assembly in XAML: `KineticPosterPage.axaml` and `LiquidTypePage.axaml`.
3. **Tests that read the repo's layout.**
   - `SpecCatalog` accepts both package names for the bridge folder, and `SpecCoverageTests.EveryPublicBridgeTypeIsOwnedByExactlyOneSpec` passes both assemblies.
   - The Skia search in `RenderBackendTests` covers the new project.
   - The XAML namespace test from `api-polish.md` covers both assemblies.
4. **Packaging.**
   - A pack line in `ci.yml` and `release.yml`, and five expected packages instead of four in `release.yml`.
   - Record the 36 removed types in the bridge's `CompatibilitySuppressions.xml`, by packing once with `-p:ApiCompatGenerateSuppressionFile=true`. Check that it lists those types and nothing else.
   - The new project clears `PackageValidationBaselineVersion`, since nothing has shipped to compare with. Add a backlog line to restore it after the release.
   - Before tagging, the user checks that the nuget.org Trusted Publishing policy may create a new package id.
   - The backlog line on `.snupkg` files says five packages.
5. **Docs.**
   - CHANGELOG, under breaking changes: the package to add, the list of controls, and the XAML namespace that names the assembly.
   - A README for the package. The package tables and install commands in `README.md`, `GUIDE.md` (each control's section says which package it is in) and `llms.txt`, and the layout table in `CLAUDE.md`.
6. **Verify the whole.** All four suites, the AOT probe, both Desktop heads started once, and a new app outside the repo that installs the packed packages: once with the bridge alone, and once with the controls and a `presto:Sheet` in XAML.

## Open questions

None.
