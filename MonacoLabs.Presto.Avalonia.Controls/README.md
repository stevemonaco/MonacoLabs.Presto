# MonacoLabs.Presto.Avalonia.Controls

Ready-made animated controls and behaviors for Avalonia, built on
[MonacoLabs.Presto.Avalonia](https://www.nuget.org/packages/MonacoLabs.Presto.Avalonia). They all follow the user's
reduced-motion setting.

- **Over the page**: `Sheet`, `Drawer`, `Modal`, `ToastHost` and `{presto:ShowToast}`
- **Paging and progress**: `Pager`, `PagerIndicator`, `PullToRefresh`, `ProgressRing`
- **Images**: `FilteredImage` with pixel transitions, `SpriteSheet`, `ImageSequence`
- **Light and shaders**: `Glass`, `GlassGroup`, `Shine`, `Distort`, `ShaderCanvas`
- **Shape and text**: `Connector`, `MorphSurface`, `Marquee`, `Flip`, `SplitFlap`
- **For your own controls**: `Swipe` actions behind a row, a `Selection` indicator that glides, `Accordion` and `Pane`,
  `SubmitButton`, `Skeleton`

## Install

```powershell
dotnet add package MonacoLabs.Presto.Avalonia.Controls
```

It requires **Avalonia 12.2.2** or later and targets **net10.0**; the bridge and core packages come with it. An app that
references an older Avalonia fails restore with NU1605 (package downgrade) until it updates Avalonia.

Before 0.8 all of this was part of `MonacoLabs.Presto.Avalonia`. The namespaces have not changed, except that `Swipe`
moved from `MonacoLabs.Presto.Gestures` to `MonacoLabs.Presto`, so adding this package and rebuilding is enough
otherwise, except in XAML that names the assembly: there,
`clr-namespace:MonacoLabs.Presto.Controls;assembly=MonacoLabs.Presto.Avalonia` becomes `…;assembly=MonacoLabs.Presto.Avalonia.Controls`.

## Quick start

With `xmlns:presto="https://github.com/stevemonaco/MonacoLabs.Presto"`, which covers this package too:

```xml
<Panel>
  <ContentControl Content="{Binding Page}" />
  <presto:Sheet IsOpen="{Binding IsFilterOpen}" Edge="Bottom">
    <TextBlock Text="Filters" Margin="24" />
  </presto:Sheet>
</Panel>
```

From C#, the controls are in `MonacoLabs.Presto.Controls` and the behaviors in `MonacoLabs.Presto`.

## Trimming and NativeAOT

The package is marked `IsTrimmable` and `IsAotCompatible` and builds with no trim or AOT warnings; the controls need no
registration. See the [Trimming and NativeAOT](https://github.com/stevemonaco/MonacoLabs.Presto#trimming-and-nativeaot)
section.

## More

- [The guide](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/GUIDE.md#the-controls-package): the controls and their options
- [Documentation and feature tour](https://github.com/stevemonaco/MonacoLabs.Presto#readme)
- [Changelog](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/CHANGELOG.md)

## License

MIT; see [LICENSE](https://github.com/stevemonaco/MonacoLabs.Presto/blob/main/LICENSE). Presto is inspired by, and
was initially ported from, [anime.js](https://github.com/juliangarnier/anime) by Julian Garnier, used under the MIT
license.