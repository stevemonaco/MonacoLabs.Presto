# MonacoLabs.Presto.Avalonia.Lottie

Lottie playback for [MonacoLabs.Presto.Avalonia](https://www.nuget.org/packages/MonacoLabs.Presto.Avalonia), drawn
through SkiaSharp.Skottie. `LottieView` shows a `Composition`, and its `Playback` says what it plays by itself: on the
render thread by default, so a spinner keeps moving while the UI thread is blocked. `Frame` and `Progress` are ordinary
styled properties, so a tween, a timeline, `Seek`, a scroll-synced animation or a binding drives them like any other. It
reads JSON and dotLottie (`.lottie`) files and plays named marker segments. Presto drives the frame and does not
interpret Lottie itself.

## Install

```powershell
dotnet add package MonacoLabs.Presto.Avalonia.Lottie
```

Requires **Avalonia 12.2.2** or later and targets **net10.0**; the bridge and core packages come with it. An app that
references an older Avalonia fails restore with NU1605 (package downgrade) until it updates Avalonia.

A `net11.0-browser` app also has to reference `SkiaSharp.Skottie` 4.151.2 itself. Avalonia uses SkiaSharp 4 there and
SkiaSharp 3 everywhere else, and this package brings the Skottie for SkiaSharp 3:

```xml
<PackageReference Include="SkiaSharp.Skottie" Version="4.151.2" />
```

## Quick start

```xml
<presto:LottieView Composition="avares://MyApp/Assets/Lottie/spinner.json" Width="120" Height="120"
                   Playback="{presto:LottiePlayback}" />
```

`xmlns:presto="https://github.com/stevemonaco/MonacoLabs.Presto"` covers this package too. `LottiePlayback` takes
`Segment`, `Loop`, `Reverse`, `Speed` and `Thread`, and playback starts over when `Playback` or `Composition` changes.
`RestartPlayback()` plays it again, and `PlaybackCompleted` reports its end.

Timelines, triggers and seeking drive `Frame` on the UI thread instead, through `Play` and the `PlayLottie` recipe:

```csharp
using MonacoLabs.Presto;
using MonacoLabs.Presto.Lottie;

toggle.Composition = LottieComposition.Load(new Uri("avares://MyApp/Assets/Lottie/toggle.json"));
toggle.Play();                                    // the whole composition once, at its frame rate
toggle.Play("on");                                // a marker's segment, ignoring case
toggle.PlaySegment(60, 0, loop: true, speed: 2);  // a frame range, backwards when to is the lower
timeline.Add(toggle, Recipes.PlayLottie("on", loop: false), 0);
```

`LottieComposition` is immutable and can be shared between views; input Skottie cannot play throws
`FormatException`. `LottieComposition.LoadAsync` loads one off the UI thread.

## Trimming and NativeAOT

The package is marked `IsTrimmable` and `IsAotCompatible` and builds with no trim or AOT warnings; `LottieView` needs
no registration. See the [Trimming and NativeAOT](https://github.com/stevemonaco/MonacoLabs.Presto#trimming-and-nativeaot)
section.

## More

- [Lottie documentation](https://github.com/stevemonaco/MonacoLabs.Presto#lottie): playback, threads, segments,
  recipe, dotLottie and what is out of scope
- [Documentation and feature tour](https://github.com/stevemonaco/MonacoLabs.Presto#readme)
- [Changelog](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/CHANGELOG.md)

## License

MIT; see [LICENSE](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/LICENSE). Presto is inspired by, and
was initially ported from, [anime.js](https://github.com/juliangarnier/anime) by Julian Garnier, used under the MIT
license.
