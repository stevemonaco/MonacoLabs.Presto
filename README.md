# MonacoLabs.Presto

[![CI](https://github.com/stevemonaco/MonacoLabs.Presto/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/stevemonaco/MonacoLabs.Presto/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/MonacoLabs.Presto?label=NuGet)](https://www.nuget.org/packages/MonacoLabs.Presto)
[![NuGet downloads](https://img.shields.io/nuget/dt/MonacoLabs.Presto?label=downloads)](https://www.nuget.org/packages/MonacoLabs.Presto)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Avalonia 12.2](https://img.shields.io/badge/Avalonia-12.2-8B44AC)](https://avaloniaui.net/)

A .NET animation library inspired by [anime.js](https://animejs.com/documentation) with a primary focus on Avalonia.

https://github.com/user-attachments/assets/b77e2653-4eef-4585-b3d5-d77da6e53e6c

## Project Status

This is an AI-created library with many iterations via prompts, developing challenging samples, and manual testing.

Code quality and API maintenance are not yet certain, so this library should be considered experimental and aspirational. However, it 
is feature-complete enough to demonstrate impressive capabilities in the gallery and sample app. I'm intending to follow 
Avalonia's latest releases so I can keep up-to-date with new features.

**[Try the gallery in your browser](https://stevemonaco.github.io/MonacoLabs.Presto/)**: a reference page per feature
and multi-feature showcases, each printing the code that runs it.

[Tempo](https://stevemonaco.github.io/MonacoLabs.Presto/tempo/), a focus timer, is a whole app built on Presto.

The GitHub Releases have NativeAOT win-x64 versions, too, but other platforms must be manually built.

## AI-drafted content starts here

| Package | NuGet | What it is |
|---|---|---|
| `MonacoLabs.Presto` | [![NuGet](https://img.shields.io/nuget/vpre/MonacoLabs.Presto?label=)](https://www.nuget.org/packages/MonacoLabs.Presto) | The engine: clock, timers, animations, timelines, tweens, values, eases, stagger, utils, animatable, scope. No UI dependency. |
| `MonacoLabs.Presto.Avalonia` | [![NuGet](https://img.shields.io/nuget/vpre/MonacoLabs.Presto.Avalonia?label=)](https://www.nuget.org/packages/MonacoLabs.Presto.Avalonia) | Avalonia adapter: frame pump, `AvaloniaProperty` targets, transform composition, color/brush/struct codecs, draggable, scroll observer, shapes, text, render-thread scenes and recipes. |
| `MonacoLabs.Presto.Avalonia.Controls` | [![NuGet](https://img.shields.io/nuget/vpre/MonacoLabs.Presto.Avalonia.Controls?label=)](https://www.nuget.org/packages/MonacoLabs.Presto.Avalonia.Controls) | Ready-made controls and behaviors: `Sheet`, `Modal`, `ToastHost`, `Pager`, `Glass`, `ShaderCanvas`, `Connector`, `MorphSurface`, `Swipe`, `Accordion`, `Skeleton` and more. See [the list](GUIDE.md#the-controls-package). |
| `MonacoLabs.Presto.Avalonia.Lottie` | [![NuGet](https://img.shields.io/nuget/vpre/MonacoLabs.Presto.Avalonia.Lottie?label=)](https://www.nuget.org/packages/MonacoLabs.Presto.Avalonia.Lottie) | Lottie playback through SkiaSharp.Skottie: a `LottieView` whose frame Presto animates. See [Lottie](#lottie). |
| `MonacoLabs.Presto.Avalonia.DevTools` | [![NuGet](https://img.shields.io/nuget/vpre/MonacoLabs.Presto.Avalonia.DevTools?label=)](https://www.nuget.org/packages/MonacoLabs.Presto.Avalonia.DevTools) | An in-app animation inspector for MonacoLabs.Presto on Avalonia: freeze, step and slow the engine and watch what it runs. |

**The full manual is [GUIDE.md](GUIDE.md)**: every feature with its API and examples, in one file.

## Install

```powershell
dotnet add package MonacoLabs.Presto
dotnet add package MonacoLabs.Presto.Avalonia
dotnet add package MonacoLabs.Presto.Avalonia.Controls
dotnet add package MonacoLabs.Presto.Avalonia.Lottie
dotnet add package MonacoLabs.Presto.Avalonia.DevTools
```

The bridge requires **Avalonia 12.2.2** or later (an app on an older Avalonia fails restore with NU1605 until it
updates) and every package targets **net10.0**. The core has no package dependencies at all; take it alone if you are
driving a game loop, a view model or your own renderer.

## Avalonia setup

Install the bridge once at startup:

```csharp
public static AppBuilder BuildAvaloniaApp()
    => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .UsePresto()
        .WithInterFont();
```

The bridge's own calls, such as `control.Animate`, and its XAML also install it on first use. A core call given a control,
such as `Presto.Animate(border, new AnimationParams { ["X"] = 100 })`, does not: before the bridge is installed it throws,
or writes local values. See [Avalonia setup](GUIDE.md#avalonia-setup) in the guide for the details and the frame pump.

## Features

| Feature | What it does |
|---|---|
| [Timers](GUIDE.md#timers) and [playback control](GUIDE.md#playback-control) | Play, pause, seek, reverse, stretch and await anything that runs |
| [Values](GUIDE.md#values) and [keyframes](GUIDE.md#keyframes) | Numbers, colors, brushes, gradients, variable-font axes, units and relative values; per-property keyframes |
| [Timelines](GUIDE.md#timelines) | Sequence children with anime.js positions, labels and callbacks |
| [Stagger](GUIDE.md#stagger) | Offset delays and values across many targets, in a line or a grid |
| [Eases](GUIDE.md#eases) | The full anime.js set, springs, and a string parser for XAML |
| [Animatable](GUIDE.md#animatable) | Push values into paused animations, for followers and live input |
| [Scope](GUIDE.md#scope) | Revert everything built inside together |
| [Draggable](GUIDE.md#draggable) and [inertia](GUIDE.md#inertia) | Drag with bounds, snapping and release velocity, out of a list or to reorder it |
| [Transformable](GUIDE.md#transformable) | Pan, pinch-zoom and rotate a control, and fly to a part of its content |
| [onScroll](GUIDE.md#onscroll) | Drive or trigger animations from a `ScrollViewer` |
| [Parallax](GUIDE.md#parallax) | Pictures in layers that move with depth as the pointer, the scroll or a value moves the camera |
| [Shapes](GUIDE.md#shapes) and [connectors](GUIDE.md#connectors) | Stroke drawing, motion paths and path morphing; lines that stay attached to two moving controls and carry light |
| [Split and scramble text](GUIDE.md#split-and-scramble-text), [AnimatedText](GUIDE.md#animatedtext) and [Marquee](GUIDE.md#marquee) | Lines, words and characters as targets; scrambled and morphing text; a text control for character effects on long text; a scrolling marquee |
| [Render thread](GUIDE.md#render-thread) | Composition animations of transforms, opacity and brushes, scenes and layout animations that keep running when the UI thread is busy |
| [Lifecycle animations](GUIDE.md#lifecycle-animations) | Entrances, scroll reveals and exits from XAML |
| [Morph surface](GUIDE.md#morph-surface) | One surface whose size, corners, color and content morph into the next, like a phone's Dynamic Island |
| [State motion](GUIDE.md#state-motion) | Hover, press, focus and view-model states, Framer Motion style |
| [Effects](GUIDE.md#effects) | Blur and backdrop blur, shadows, 3D rotation, clips and masks, image filters, pixel transitions, and [glass](GUIDE.md#glass) that bends the live content behind it |
| [Shaders](GUIDE.md#shaders) | Your own SkSL color filters, masks and lenses on images and `Distort`, image transitions written as programs, generated fills that animate on the render thread (`ShaderCanvas`) and shader foils on `Shine`, with uniforms animated by name |
| [Recipes](GUIDE.md#recipes) | Motion tokens, page transitions, ripples, confetti, sprite sheets and Lottie |
| [Reduced motion](GUIDE.md#reduced-motion) | Each builder states what it becomes when the user asks for less motion |

## Lottie

Lottie files play through a separate package. `LottieView` draws a composition through SkiaSharp.Skottie, and `Playback`
plays it on the render thread, so a spinner keeps moving while the UI thread is busy:

```xml
<presto:LottieView Composition="avares://MyApp/Assets/Lottie/spinner.json" Width="120" Height="120"
                   Playback="{presto:LottiePlayback}" />
```

In a timeline or a trigger, the `PlayLottie` recipe tweens the view's `Frame` like any other property.

See [Lottie](GUIDE.md#lottie) in the guide.

## anime.js → Presto

Every anime.js entry point has a counterpart, and parameter objects keep their names in PascalCase (`duration` →
`Duration`, `onComplete` → `OnComplete`). The guide maps [each entry point](GUIDE.md#animejs--presto) and
[parameter name](GUIDE.md#parameter-names), and lists the [C# differences](GUIDE.md#c-differences).

## Trimming and NativeAOT

All five packages are trimmable and AOT-compatible with no warnings. A plain object animated by member name registers
its type once, before its first animation: `Presto.RegisterTarget<Ship>()`. Avalonia controls need nothing. See
[Trimming and NativeAOT](GUIDE.md#trimming-and-nativeaot) in the guide.

## Platforms and status

Version `0.8.0-preview.1`: the API is settled enough to build against but not frozen. Desktop on Windows is the
development target and fully exercised; the Browser (WebAssembly) and Android heads run with some pages unchecked; iOS
compiles but has not run. The guide's [Platforms and status](GUIDE.md#platforms-and-status) says what was verified on
each.

## More

- [GUIDE.md](GUIDE.md): the complete manual.
- [CHANGELOG.md](CHANGELOG.md): what changed in each release.
- [Feature specs](docs/specs/README.md): each feature's exact behavior and design decisions.
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md): how it is built, and the anime.js provenance map.
- [llms.txt](llms.txt): an index for AI assistants.

## Credits

Presto is inspired by, and was initially ported from, **[anime.js](https://github.com/juliangarnier/anime)** by Julian
Garnier, used under the MIT license. The timing model, the parameter vocabulary and many of the test suites began in
anime.js 4.5.0; the bugs are mine. If you write JavaScript, use the original — its
[documentation](https://animejs.com/documentation) explains many of the concepts the two libraries share.

## License

Presto is MIT licensed — see [LICENSE](LICENSE), which also carries anime.js's own MIT notice.
