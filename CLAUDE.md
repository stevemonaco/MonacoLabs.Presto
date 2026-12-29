# MonacoLabs.Presto

A .NET animation library inspired by and initially ported from [anime.js v4](https://animejs.com/documentation) ([source](https://github.com/juliangarnier/anime), MIT). The goal is an API that is as simple to use from C# as anime.js is from JavaScript: `Presto.Animate(target, ...)`, timelines, staggering, a rich easing set, and full playback control.

The user manual is [GUIDE.md](GUIDE.md) (`README.md` is the landing page, `llms.txt` an index for assistants). The architecture and the anime.js → Presto provenance map live in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md); what each feature does and why is in the specs ([docs/specs/](docs/specs/README.md)); work not done yet is in [docs/BACKLOG.md](docs/BACKLOG.md); new work starts as a change proposal in [docs/changes/](docs/changes/README.md).

## Layout

| Path | Purpose |
|------|---------|
| `MonacoLabs.Presto/` | **Core.** Framework-agnostic engine: clock, engine, timer, animation, timeline, tweens, values, eases, stagger, utils. No Avalonia dependency, ever. |
| `MonacoLabs.Presto.Avalonia/` | **Avalonia adapter ("the bridge").** Frame pump, `AvaloniaProperty` targets, transforms, codecs, triggers, recipes. It never names a type of the controls package, only the internal interfaces in `Controls/` (`IDrawnLine`, `IFrameControl`, `IContentStage`, `IContentSlot`). Root namespace `MonacoLabs.Presto`, shared with the core: namespaces never carry an `Avalonia` segment (it would shadow the `Avalonia.*` namespaces), and folders map onto the root namespace. |
| `MonacoLabs.Presto.Avalonia.Controls/` | The ready-made controls (`Sheet`, `Pager`, `Glass`, `ShaderCanvas`…) and attached UI patterns (`Swipe`, `Selection`, `Accordion`, `Pane`, `SubmitButton`, `Skeleton`), a friend assembly of the bridge with the same root namespace. A finished piece of UI goes here, whether it is a control or an attached property; motion, gestures and effects for any control go in the bridge. `AnimatedText` and `PrestoImageBase` stay in the bridge, which builds on them. |
| `MonacoLabs.Presto.Avalonia.Skia/` | The bridge's Skia render backend, the only code of the bridge that names Skia. Not a package: its assembly ships inside the bridge's. The bridge finds it by name, so a sample or test that references the bridge as a project also references this one, itself or through Lottie. |
| `MonacoLabs.Presto.Avalonia.Lottie/`, `MonacoLabs.Presto.Avalonia.DevTools/` | Optional packages: Lottie playback through Skottie, and Presto's in-app animation inspector (Ctrl+Shift+F12; not Avalonia's Developer Tools). |
| `samples/PrestoGallery/PrestoGallery*/` | Gallery app (shared project + Desktop/Browser/Android/iOS heads). `Pages/` hold the Reference pages, `Builder/` the fluent-builder pages, `Showcase/Pages/` the multi-feature demos, and `Showcase/` their shared kit. The folder is a page's kind; the nav sorts pages by audience (`ViewModels/MainViewModel.cs`, ARCHITECTURE §5). Desktop is the primary dev target. |
| `samples/PrestoGallery/PrestoGallery.SnippetGenerator/` | Sample-only source generator: `<!-- snippet: Name -->` (XAML) and `#region snippet Name` (C#) regions become `PrestoGallery.Showcase.Snippets` consts. |
| `samples/Tempo/Tempo*/` | Standalone focus-timer app (Semi.Avalonia Dark) that dogfoods Presto as an outside consumer would. All its motion is in `Motion/TempoMotion.cs`; decisions in ARCHITECTURE §5. |
| `tests/` | xunit v3 suites: `MonacoLabs.Presto.Tests` (core), `MonacoLabs.Presto.Avalonia.Tests` (the bridge, the controls, Lottie and DevTools, on Avalonia.Headless), `PrestoGallery.Tests`, `Tempo.Tests`. |
| `tests/MonacoLabs.Presto.AotProbe/` | NativeAOT console app on Avalonia.Headless: one `PASS`/`FAIL` line per trim/AOT hazard, exit code = failures. Run by the CI `aot` job. |
| `docs/` | `ARCHITECTURE.md` (goals, architecture, testing strategy, project-wide decisions, samples, provenance appendix), `BACKLOG.md` (open work), `changes/` (change proposals for work in progress). |
| `docs/specs/` | Feature specs, the source of truth for behavior: one folder per package (`core/`, `avalonia-bridge/`, which also covers the controls package, `lottie/`, `devtools/`), each with an `index.md`. Format in `docs/specs/README.md`. |

Build configuration is shared through root `Directory.Build.props` (language/nullable/version) and `Directory.Packages.props` (central package management — add package versions there, never in a csproj).

## Commands (PowerShell)

```powershell
dotnet build MonacoLabs.Presto.slnx
dotnet test --project tests/MonacoLabs.Presto.Tests          # MTP mode (global.json); note --project, not a bare path
'MonacoLabs.Presto.Tests', 'MonacoLabs.Presto.Avalonia.Tests', 'PrestoGallery.Tests', 'Tempo.Tests' | ForEach-Object { dotnet test --project tests/$_ }   # all four suites; --solution stops at the Android heads to ask for a device
tests/PrestoGallery.Tests/bin/Debug/net11.0/PrestoGallery.Tests.exe --report-xunit --results-directory <dir>   # per-test times (after a build)
dotnet run --project samples/PrestoGallery/PrestoGallery.Desktop
dotnet watch --project samples/PrestoGallery/PrestoGallery.Desktop      # hot reload (see below)
dotnet run --project samples/Tempo/Tempo.Desktop               # the Tempo app; -- --skip-intro starts on the main view
dotnet publish tests/MonacoLabs.Presto.AotProbe -c Release -r win-x64 -o artifacts/aot-probe -p:TrimmerSingleWarn=false
artifacts/aot-probe/MonacoLabs.Presto.AotProbe.exe            # exit code = failing cases
dotnet publish samples/PrestoGallery/PrestoGallery.Desktop -c Release -r win-x64 -p:PublishAot=true -o artifacts/gallery
samples/PrestoGallery/aot-smoke.ps1 artifacts/gallery/PrestoGallery.Desktop.exe   # every page for 6 s
samples/PrestoGallery/reel/record.ps1; samples/PrestoGallery/reel/compose.ps1   # re-cut the README's gallery reel (ffmpeg, Release build)
```

A head (gallery Desktop, Tempo.Desktop) publishes with NativeAOT through `-p:PublishAot=true`; the probe sets it in its csproj. When ILC finds no platform linker, point `PATH` and `LIB` at an installed MSVC toolset and Windows SDK and pass `-p:IlcUseEnvironmentalTools=true`.

The Desktop head takes launch options after `--`, such as `-- --page carousel --motion reduced --size 1400x1000`. `--page` takes a slug or title (`--list-pages` prints the slugs) and `--motion` is `full|reduced|system`; `--frame-pacing on|off`, `--swapchain composition|default`, `--warm-up on|off` and `--shader-cache on|off` are for A/B checks. Start checks on a page this way instead of navigating the sidebar. It is a WinExe, so launched directly its output appears only when redirected.

CI (`.github/workflows/ci.yml`, on PRs and by hand) checks formatting, builds, runs the four suites, packs, and runs the AOT probe; `main` requires it to pass. Markdown-only changes outside `docs/specs/` skip it. `release.yml` publishes to nuget.org on a `v*` tag once approved, then `samples.yml` publishes the samples to the release and GitHub Pages.

The SDK is .NET 11 (`global.json`); the packages target net10.0 and the samples net11.0. Tests run on Microsoft.Testing.Platform, and the test projects are `Exe`, so they can also be run directly.

Build the Android/iOS/Browser heads only when asked.

**Specs:** before changing a feature's behavior, read its spec in `docs/specs/` (and the specs in its `depends`), and update its requirements and `Tests:` lines in the same change; a change that diverges from its spec without updating it is incomplete. Every design decision, with its reason, lives in the Decisions section of the spec it governs; a requirement marked `(inherited)` records behavior nobody decided. New work starts as a change proposal in `docs/changes/`, and a new feature as a draft spec (requirements before code). Every public type is owned by exactly one spec's `types`. `SpecTests` (core tests) and `SpecCoverageTests` (bridge tests) enforce the format, the cited tests and paths, and type ownership.

**Implementation workflow:** once a change is agreed, `Workflow({ name: "implement-plan", args: "docs/changes/<name>.md" })` (or a backlog item, or plan text) implements it end to end: it decomposes the change, implements the items with their specs and tests, reviews, runs every suite, and deletes the proposal and the backlog lines it resolved. It never commits. Items that run at once get git worktrees under `.claude/worktrees/`, which `.claude/workflows/tree.ps1` fills and merges back; `maxParallel: 1` turns this off. `implement-changes` chains it over several proposals in order, then runs the AOT probe.

## Dev loop: screenshots, DevTools and Hot Reload

### Screenshots

**Take every screenshot of a Presto app with the `avalonia_devtools` MCP server's `screenshot` tool**, whoever is working: the main session, a subagent or a workflow. Never write a capture script (`PrintWindow`, `CopyFromScreen`, ffmpeg), even for a quick look or a before/after comparison: capturing a window forces it to repaint, so the picture shows things the user never sees.

1. Load the tools with ToolSearch (`+avalonia`), start the Desktop head on the page (`-- --page <slug> --size 1200x900`), then `attach-to-app` with its process id.
2. `search` for a type or `x:Name` (`MainWindow` is the whole window) and pass its node id to `screenshot`. Any control works, one scrolled out of view included, and shaders, compositor scenes and backdrop blur are captured.
3. Send input with `input`. A click sent while a card or sheet is still opening is lost, so wait about a second first.

It cannot show Avalonia's diagnostic overlays (FPS, dirty rects, the graphs) or the title bar: ask the user to look at those. The one exception to all this is `samples/PrestoGallery/reel/`, which records the README's video.

### Developer Tools and Hot Reload

**Developer Tools** (`AvaloniaUI.DiagnosticsSupport`) are attached in Debug builds of the gallery and Tempo. F12 in a running sample opens the `avdt` tool; the `avalonia_devtools` MCP server (`avdt mcp`) inspects the tree and reads and sets properties. Prefer `attach-to-app` over `attach-to-file`.

**Hot Reload** (`AvaloniaUI.DiagnosticsSupport.HotReload`) is a licensed package, referenced by the shared `PrestoGallery` project only in Debug **and only when an `AvaloniaUILicenseKey` MSBuild property is present**; without it the app builds and runs normally. `.axaml` edits are patched into the running app, even without `dotnet watch`. C# edits need `dotnet watch` and follow the usual "rude edit" rules. What was reloaded is echoed to the console. It does not work on WebAssembly.

Two non-obvious constraints:
- The package must be referenced from the project that **owns the XAML** (`PrestoGallery`), not the executable head: its source generator only registers the referencing project's `.axaml` files.
- The runtime reads its flags from the entry assembly, so `AvaloniaHotReloadEnableFileWatcher` lives in `Directory.Build.props`, where every project compiles the same value.

The key comes from the `AvaloniaUILicenseKey` environment variable, or on a machine without it from the same property in a git-ignored `Directory.Build.local.props` next to `Directory.Build.props`.

The DevTools MCP server separately reads `AVALONIA_TOOLS_LICENSE_KEY`. Never commit a key, print it, or paste it into chat; when checking whether it is configured, test for presence only.

## Architecture rules

- **Core knows nothing about Avalonia.** It animates "targets" through small adapter interfaces (property accessors + value interpolation) and is driven by an externally supplied frame source. Anything that touches `Avalonia.*` belongs in the bridge.
- **Each engine is single-threaded**, and the core has no locks. `Presto.Engine` runs on the UI thread, where the bridge guarantees its ticks; a `CompositorScene` has an engine of its own on the render thread, reached from the UI thread only through `Post` and `Invoke`.
- **Time is `double` milliseconds**, the unit every API takes. Seconds mode is a scale factor on the engine, not a second code path.
- **The timing model is covered by tests ported from upstream; change it deliberately, with a spec decision.** The structure those tests exercise (Clock → Timer → Animation/Timeline, linked-list children, `tick()` in render) is subtle and allocation-free; a change that breaks a ported test is a behavior change, not a cleanup.
- **anime.js 4.5.0 is provenance, not the authority.** The specs decide behavior. A git-ignored checkout lives at `tools/anime/` (`src/`, `tests/suites/`); recreate it with `git clone --depth 1 --branch v4.5.0 https://github.com/juliangarnier/anime tools/anime` if missing. When touching a ported module or its ported tests, read the upstream file and its test suite first.

## API conventions

- Public entry point is the static `Presto` class (`Presto.Animate`, `Presto.CreateTimer`, `Presto.CreateTimeline`, `Presto.Stagger`, `Presto.Defaults`, `Presto.Engine`). Everyday use should need one `using MonacoLabs.Presto;`, which the core and the bridge share.
- The builder (`control.Animate(b => b.X(100).Duration(400))`) is the recommended form, in docs and samples too. Under it are `init`-only parameter records with the anime.js names in PascalCase (`Duration`, `Loop`, `OnComplete`…), whose indexer takes the animated properties.
- Anything in anime.js that can be a function-based value (`(target, i, total) => …`) accepts a delegate here; `Stagger` returns such delegates.
- Eases are `Ease` delegates (`double → double`) exposed as `Eases.OutQuad`, `Eases.Out(3)`, `Eases.Spring(...)`, plus a string parser (`"inOutQuint"`, `"out(2)"`) for XAML and defaults.
- Mirror anime.js method names on instances: `Play`, `Pause`, `Resume`, `Restart`, `Reverse`, `Alternate`, `Seek`, `Stretch`, `Complete`, `Cancel`, `Revert`, `Reset`, `Refresh`, plus `Task Then()` / awaitable for `.then()`.

## Code conventions (project-specific)

- File-scoped namespaces; folder structure equals namespace; one public type per file.
- One statement per line: the body of an `if`, `else`, loop or `case` goes on its own line, guard clauses included, with braces only when the condition or a body spans lines. `.editorconfig` holds the rules and CI fails on a violation; fix with `dotnet format whitespace . --folder --exclude .claude`.
- Types are `sealed` unless designed for inheritance. Internal plumbing is `internal` and exposed to tests via `InternalsVisibleTo`.
- Hot-path code (tick, tween render) avoids allocations and LINQ; keep the upstream linked-list approach.
- Libraries and samples stay trim- and AOT-clean: no new reflection, string-path or reflection bindings, `MakeGenericType` or reflection JSON, and no IL2xxx/IL3xxx suppressions. A library type animated by name implements `IMemberTarget`; a sample's plain-object target calls `Presto.RegisterTarget<T>()`. Reach Avalonia internals with `[UnsafeAccessor]`; a git-ignored checkout of its source at `tools/avalonia/` is there to read.
- A public API change updates the project's `PublicAPI.Unshipped.txt` (the RS0016 code fix writes it).
- Test names describe behavior and, when porting, cite the upstream suite in the class name (e.g. `TimingsTests` ↔ `timings.test.js`).
- After changes to the core, the tests are the verification step. After changes to the bridge or a sample, also look at the result in the Desktop sample, as [Screenshots](#screenshots) says.
