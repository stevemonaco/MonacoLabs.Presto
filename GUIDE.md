# MonacoLabs.Presto guide

The complete manual for the MonacoLabs.Presto packages: every feature, its API and the behavior worth knowing, in one
file so it can be read top to bottom, searched, or handed to an AI assistant whole. The [README](README.md) is the short
version; each feature's full behavior and design decisions are in the [feature specs](docs/specs/README.md).

## Contents

- [Quick start](#quick-start) · [Avalonia setup](#avalonia-setup) · [The controls package](#the-controls-package)
- [Feature tour](#feature-tour): [Timers](#timers) · [Playback control](#playback-control) · [Values](#values) ·
  [Keyframes](#keyframes) · [Timelines](#timelines) · [Stagger](#stagger) · [Eases](#eases) ·
  [Animatable](#animatable) · [Motion values](#motion-values) · [Scope](#scope) · [Draggable](#draggable) · [Inertia](#inertia) ·
  [Transformable](#transformable) · [onScroll](#onscroll) · [Parallax](#parallax) · [Shapes](#shapes) · [Connectors](#connectors) ·
  [Split and scramble text](#split-and-scramble-text) · [AnimatedText](#animatedtext) · [Marquee](#marquee) ·
  [Render thread](#render-thread) ·
  [Lifecycle animations](#lifecycle-animations) · [Modals and sheets](#modals-and-sheets) · [Morph surface](#morph-surface) ·
  [Controls and behaviors](#controls-and-behaviors) · [State motion](#state-motion) · [Effects](#effects) · [Glass](#glass) · [Recipes](#recipes) · [Reduced motion](#reduced-motion) ·
  [Accessibility](#accessibility)
- [anime.js → Presto](#animejs--presto) · [C# differences](#c-differences)
- [Presto DevTools](#presto-devtools) · [Trimming and NativeAOT](#trimming-and-nativeaot) ·
  [Platforms and status](#platforms-and-status) · [Running the sample and the tests](#running-the-sample-and-the-tests)

## Quick start

### A plain object

```csharp
using MonacoLabs.Presto;

var ship = new Ship();

var animation = Presto.Build()
    .Property(nameof(Ship.X), 320)                      // 0 → 320
    .Property(nameof(Ship.Opacity), from: 1, to: 0.2)   // explicit from → to
    .Duration(1250)
    .Ease(Eases.InOutQuint)
    .Loop(1)
    .Alternate()
    .OnUpdate(_ => Console.WriteLine($"{ship.X:0} {ship.Opacity:0.00}"))
    .Animate(ship);

await animation;                                // anime.js .then()

sealed class Ship
{
    public double X { get; set; }
    public double Opacity { get; set; } = 1;
}
```

Properties are found by reflection and cached as delegates. Frames come from the built-in `StopwatchFrameSource`, which
posts to the `SynchronizationContext` of the thread that started it; tests swap in `ManualFrameSource` and call
`Advance(16)`. A trimmed or NativeAOT app registers the type first; see [Trimming and NativeAOT](#trimming-and-nativeaot).

### An Avalonia control

```csharp
using Avalonia;
using MonacoLabs.Presto;

Square.Animate(b => b                          // or Presto.Build()…Animate(Square)
    .X(320)                                     // transform shorthand → RenderTransform
    .Y(-40)
    .Rotate(from: -180)
    .Scale(1.4)
    .Property(Border.BorderBrushProperty, "#2563eb")   // any AvaloniaProperty
    .Background("#ff6b6b")                      // brush, from a CSS color string
    .Duration(1250)
    .Delay(250)
    .Ease(Eases.InOutQuint)
    .Loop()
    .Alternate());
```

Values are written at `BindingPriority.Animation`, so `Revert()` puts the control's own values back exactly.
An animated `Width` or `Height` on a layout-rounded control moves in whole device-pixel steps from where it started, so a
centered control's two edges move together; `UseLayoutRounding="False"` opts out.

### The builder and parameter objects

The builder is the recommended way to write an animation in C#. The transform and [effect](#effects) shorthands,
`Opacity`, `Width`, `Height`, `Background`, `Foreground`, `CornerRadius`, `BorderThickness`, `Margin`, `Padding` and the
`Draw` / `Text` / `Data` pseudo-properties are bridge extension methods, so a typo fails to compile. Anything else is
`Property(SomeControl.SomeProperty, …)`, or `Property("Name", …)` for a name resolved at run time: a plain object's
property (`nameof` keeps it checked), or an Avalonia property by name, attached ones included (`"Canvas.Left"`). A
property given only `to` is a bare value, and any other argument (`from`, `duration`, `ease`, …) makes it a
`TweenParams`. Naming a property again replaces its value but keeps its position, and a second callback replaces the
first.

Under the builder is the anime.js-shaped parameter object, an `init`-only record whose indexer takes the
properties. The builder's terminals produce one (`ToParams()`), and `Animate`, `Set`, timelines and the render thread
take either:

```csharp
Square.Animate(new() { ["X"] = 320, ["Rotate"] = new TweenParams { From = -180 }, Duration = 1250 });
```

The same keys, typed:

```csharp
using static MonacoLabs.Presto.PrestoKeys;

Square.Animate(new() { [X] = 320, [Rotate] = new TweenParams { From = -180 }, Duration = 1250 });
PropertyKey key = PrestoKeys.Of(Border.CornerRadiusProperty);   // a real property held as a value
```

Reach for it when the property names are data (a preset table, a loop over names), when porting anime.js code line for
line, or for an [`Animatable`](#animatable), which has no builder. Its keys are `PropertyKey`s: a string converts
implicitly, and `PrestoKeys` names every bridge shorthand so a typo fails to compile. The rest of these docs use the
builder.

A builder is a reusable recipe. `Animate`, `Set` and `ToParams` each take a fresh snapshot, so changing the builder
afterwards never touches an animation already running:

```csharp
var pop = Presto.Build().Scale(from: 0.6, to: 1).Opacity(from: 0, to: 1).Duration(400).Ease(Eases.OutBack());
pop.Animate(first);
pop.Delay(200).Animate(second);                 // first keeps its zero delay
```

`With` varies a copy of a shared builder and leaves the original untouched (`Clone` is the bare copy). Anywhere a
builder is taken, a lambda also works; it configures a fresh `Presto.Build()`:

```csharp
pop.With(b => b.Delay(Presto.Stagger(60))).Animate(row.Children);   // pop itself is unchanged
control.Animate(b => b.X(100).Duration(400));
```

Timelines and the render thread take a builder wherever they take parameters:

```csharp
var slide = Presto.Build().X(300).Duration(600).Ease(Eases.OutQuad);
Presto.CreateTimeline()
    .Add(a, slide)
    .Add(b, slide, "-=400")
    .Add(d, x => x.Y(-40).Duration(400), "<")
    .Add(strip.Children, Presto.Build().Y(-14), Presto.Stagger(60))
    .Set(c, Presto.Build().Opacity(0), "<");

var spin = icon.AnimateOnCompositor(Presto.Build().Rotate(360).Duration(1200).Ease(Eases.None).Loop());
```

`AnimateOnCompositor` throws `NotSupportedException`, naming the setting, for anything the builder set that the
[render-thread model](#render-thread) has no counterpart for (`Keyframes`, `OnUpdate`, `Composition`, …).
`icon.Animate(builder, AnimationThread.PreferCompositor)` takes the render thread when the builder fits and the UI
thread when it doesn't, without throwing; [Choosing the thread](#choosing-the-thread) has the three modes.

#### From XAML

The attached properties (`xmlns:presto="https://github.com/stevemonaco/MonacoLabs.Presto"`, which also covers the controls and Lottie packages) take a builder three ways:

```xml
<Border presto:Presence.Arrive="{x:Static local:Motions.FadeUp}" />
<TextBlock presto:Presence.Arrive="{presto:Fade Direction=Up, Distance=48, Delay=100}" />
<PathIcon presto:Animate.OnAttached="{Binding Emphasis}" />
```

Use `x:Static` for a fixed recipe shared as-is, a markup extension when the markup parameterizes it per element, and a
binding when the view model decides which animation runs. `Presence.Arrive`, `Initial`, `Enter`, `Reveal` and `Exit` play only
for their own moment of an element's lifecycle ([Lifecycle animations](#lifecycle-animations)), so entrances belong
there. `Animate.OnAttached` plays each time the visual attaches to the visual tree, including a virtualizing list's
recycling, and is reverted on detach, so it is the trigger for loops and timers tied to being on screen, such as a
skeleton shimmer or a countdown; a new value reverts the old animation and plays the new one, and `null` reverts and
stops listening. Nothing runs in design mode on either. Both can play on the render thread: see
[Choosing the thread](#choosing-the-thread).

For a moment rather than a state, such as a failed save or a finished session, the view model exposes a core `Cue` (or
`Cue<T>`, which carries a value) and calls `Raise()`; it binds no event by name and needs no reflection. `Animate.Cue`
listens while the element is attached, `Animate.OnCue` plays a builder each time it is raised, and `Animate.DoOnCue` runs a
`CueAction`: `{presto:Burst}`, `{presto:ShowToast}`, `{presto:ScrollToItem}`, `{presto:MorphGlyphs}` or `{presto:MorphIcon}`, or your own
subclass. `Animate.DoOnChanged` runs the same actions when `Animate.Watch` changes.

```xml
<TextBox presto:Animate.Cue="{Binding ValidationFailed}" presto:Animate.OnCue="{presto:Shake}" />
<presto:ToastHost presto:Animate.Cue="{Binding Saved}" presto:Animate.DoOnCue="{presto:ShowToast Duration=3000}" />
<TextBlock presto:Animate.Watch="{Binding Remaining}" presto:Animate.DoOnChanged="{presto:MorphGlyphs}" />
```

## Avalonia setup

Install the bridge once at startup:

```csharp
public static AppBuilder BuildAvaloniaApp()
    => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .UsePresto()
        .WithInterFont();
```

This points the engine at the Avalonia frame source and registers the adapter and codecs. The bridge's own entry points
also do it on first use, through `PrestoAvalonia.EnsureInitialized()`: `control.Animate`, the `PrestoAvalonia` calls,
`AvaloniaAnimationParams`, the builder's Avalonia methods (`X`, `Opacity`, …) and its XAML. A core call does not when it is
given a control and a plain `AnimationParams`, or a builder that only names properties by string, so without `UsePresto()`
the result depends on what ran before it:

```csharp
// Before the bridge is installed:
Presto.Animate(border, new AnimationParams { ["X"] = 100 });       // throws ArgumentException
Presto.Animate(border, new AnimationParams { ["Opacity"] = 0 });   // writes local values, which hide a style's even after Revert
```

`UsePresto(o => ...)` does the same, then names first-use work to pay when the first window or view loads: the
built-in filters, your own shader programs and the compositor (see [Shaders](#shaders)).

Frames come from `TopLevel.RequestAnimationFrame`, re-requested every frame while the engine has children, with a
render-priority `DispatcherTimer` fallback until a `TopLevel` exists. The engine stops the pump when nothing is running.

### The controls package

Animating the controls you already have needs only `MonacoLabs.Presto.Avalonia`. The ready-made controls and
behaviors are a package of their own:

```powershell
dotnet add package MonacoLabs.Presto.Avalonia.Controls
```

It holds `Sheet`, `Drawer`, `Modal`, `ToastHost` and `{presto:ShowToast}`; `Pager`, `PagerIndicator`, `PullToRefresh` and
`ProgressRing`; `FilteredImage`, `SpriteSheet`, `ImageSequence` and `ImageTransition`; `Glass`, `GlassGroup`, `Shine`,
`Distort` and `ShaderCanvas`; and `Connector`, `MorphSurface`, `Marquee`, `Flip` and `SplitFlap`. They are in the
`MonacoLabs.Presto.Controls` namespace.

It also holds the behaviors that make a control of yours into a finished piece of UI: `Accordion`, `Pane`, `Selection`,
`SubmitButton`, `Skeleton` and `Swipe`, in the `MonacoLabs.Presto` namespace.
Everything is under the same `presto:` prefix.

Recipes, the behaviors for any control or list (`Ripple`, `Tilt`, `Magnetic`, `Popover`, `Reorder`), `AnimatedText`,
`PrestoImageBase`, `CompositorCanvas`, `ShaderProgram` and `ShaderEffect` come with `MonacoLabs.Presto.Avalonia`.

## Feature tour

### Timers

```csharp
var timer = Presto.CreateTimer(new()
{
    Duration = 1000,
    Loop = true,
    FrameRate = 30,
    OnUpdate = t => CurrentTimeText.Text = t.CurrentTime.ToString("0"),
    OnLoop = _ => loops++,
});
```

### Playback control

Every timer, animation and timeline has the same controls:

```csharp
animation.Pause().Resume();
animation.Restart();
animation.Reverse();
animation.Alternate();
animation.Seek(250);
animation.Progress = 0.5;
animation.Stretch(2000);
animation.Complete();
animation.Cancel();
animation.Revert();                     // undo the writes, restore the target
await animation.Then(a => Log(a.Id));
await Presto.Delay(300);                // hold between animations, in engine time
```

`Then` never resolves for an animation that is canceled, reverted or replaced first, so the code after it does not run once
something else owns the target. Code that must not hang awaits `ThenOrCancel` instead, which completes when `Then` would and
is canceled when the animation is interrupted. Its token cancels only the wait:

```csharp
try { await panel.Animate(b => b.Opacity(0)).ThenOrCancel(token); panel.IsVisible = false; }
catch (OperationCanceledException) { }  // interrupted, or the token canceled the wait
```

The bridge's handles have it too: `ThreadedAnimation`, `CompositorAnimation`, a `ShaderCanvas`'s `ShaderAnimation`,
`LayoutTransition`, `ContentSizeTransition` and `ParticleEffect`.

Hold between animations with `Presto.Delay`: it waits in engine time, so it follows `Engine.Speed`, DevTools dilation
and a manually advanced frame source in tests, and it takes a `CancellationToken`. Use `Task.Delay` only for simulated
work that should take wall-clock time.

An animation writes its start values when it is created, also when it has a delay, which is what a staggered entrance needs:
the items hide at once and appear in turn. For an effect that must stay out of sight until its turn, set `ImmediateRender` to
false, and each property is left alone until the playhead reaches it:

```csharp
flash.Animate(b => b.Opacity(from: 1, to: 0).Scale(from: 0.35, to: 1.4).Delay(150).Duration(400).ImmediateRender(false));
```

`Restart` and `Reset` make it wait again, and an earlier animation of the same property plays on until the new one starts
(a [timeline](#timelines)'s children take over when they are added). A start value you do not give, and a relative value's
base, are read when the playhead reaches the property, so a move queued behind one still running starts where that one stands;
a timeline child and the compositor read them when they are created. `Presto.Defaults.ImmediateRender` sets it for every
animation.

### Values

```csharp
.X(220)                                             // number
.Rotate("1turn")                                    // deg / rad / turn
.X("+=140").Scale("*=1.5")                          // relative
.Property(RangeBase.ValueProperty, "75%")           // percentage of the current value
.Opacity(from: 0.2, to: 1)                          // from → to
.Background("hsl(280, 70%, 60%)")                   // #rgb, #rrggbbaa, rgb(), rgba(), hsl(), hsla()
.BorderThickness(new Thickness(10))                 // typed structs, via codecs
.Background(new LinearGradientBrush { … })          // linear/radial/conic, solid ↔ gradient
.BoxShadow("0 14 28 2 #804c8dff")                   // shadow lists, padded as CSS pads them
.Property("RenderTransformOrigin", "50%,50%")       // a RelativePoint reads as in XAML: "20,10" and "0.5,0.5" are DIPs
.Y((target, i, total) => -10 - i * 6)               // per target
```

Gradients with different stop counts are resampled onto the union of their offsets and keep their hard edges (two stops at
one offset), a solid brush takes the gradient's shape, and a gradient eased to a color ends on a `SolidColorBrush`. Two
kinds of gradient interpolate their stops, while the geometry snaps to the end value's. An `Additive` or `Offset`
brush keeps the shape of the brush beneath: a color `Offset` on a gradient adds to every stop's color, so a brightening
that ends at 0 returns to the exact gradient.

Color tweens blend RGB pseudo-linearly with premultiplied alpha. For a perceptual path, `PrestoColor.Mix(from, to, t, space, hue)` mixes the
CSS Color 4 way in `Srgb`, `LinearSrgb`, `Oklab` or `Oklch` (with CSS hue arcs and gamut mapping), and `k.Color(...)`
turns one color tween into keyframes along that mix, keeping the ease's timing exact and adding segments (up to 16) until the
drawn color stays within about one just-noticeable difference (deltaEOK 0.02) of the mix:

```csharp
pill.Animate(b => b.Property("Background", k => k.Color("#2563eb", "#f59e0b", ColorSpace.Oklch, duration: 600, ease: Eases.OutCubic)));
var start = PrestoColor.FromOklch(0.7, 0.15, 0);   // also ToOklch, WithOklch(c: 0.04), ShiftOklch(dl: 0.06)
glow.Animate(b => b.Property("Background", k => k.Color(start, start, ColorSpace.Oklch, HueInterpolation.Increasing,
                                                        duration: 8000, ease: Eases.None)).Loop());   // an even-brightness hue cycle
```

A new animation of a property takes it over from the one running (`Composition.Replace`, the default). `Overlap` leaves the
running one alone, `Additive` sums its motion onto it, and `Offset` adds an amount to wherever the property is, on top of
any additive motion:

```csharp
puck.Animate(b => b.X(240).Composition(Composition.Additive));                                                // a move others sum onto
puck.Animate(b => b.Y(k => k.To(-24, duration: 150).To(0, duration: 250)).Composition(Composition.Offset));   // a hop on top
badge.Animate(b => b.Y(-14).Composition(Composition.Offset));                                                 // lifts it 14 and stays
```

An `Offset` starts from the amount 0, and its amount stays in the property when it completes or is canceled, so a retarget
of the move during the hop still lands hopped; `Revert` takes it away. Discrete and `Animatable` properties cannot be
`Offset`, and `PreferCompositor` plays it on the UI thread, as it does any `Composition`. The gallery's Lantern lake page
(`--page lantern-lake`) shows `Offset` layered on elements that already move: the lanterns' own motion is `Additive`, and
a tap, a gust or a drag lays an `Offset` over it.

A new animation also takes the property from a delayed one still waiting to start, and cancels it when it has nothing else
to animate, so hiding a tooltip before its delay ends keeps it hidden. A waiting one with `ImmediateRender` false still
plays, and a [timeline](#timelines) takes the steps of a sequence in any order. The `Modifier` of an `Additive` or `Offset`
animation acts on what the animation adds, not on the sum.

### Keyframes

Per-property, each frame with its own duration and ease. Each `To` is a frame ending on that value, so the first frame
starts from the property's current value:

```csharp
box.Animate(b => b
    .X(k => k.To(200, duration: 500, ease: Eases.OutQuad).To(80, duration: 300, delay: 200).To(0, duration: 600, ease: Eases.InOutQuad)));
```

Or a shared timeline of frames, by order (`Frame`) or by percentage (`At`), but not both:

```csharp
box.Animate(b => b
    .Keyframes(k => k
        .Frame(f => f.Y(-40).Rotate(-20))
        .Frame(f => f.X(220).Ease(Eases.OutQuad))
        .Frame(f => f.X(0).Rotate(0).Duration(600)))
    .Duration(2000));

box.Animate(b => b
    .Keyframes(k => k
        .At(0, f => f.X(0).Scale(1))
        .At(60, f => f.Scale(1.6))
        .At(100, f => f.X(0).Scale(1)))
    .Duration(2500)
    .Ease("linear"));
```

### Timelines

```csharp
var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 600, Ease = Eases.OutQuad } })
    .Add(a, x => x.X(300), 0)                       // absolute position
    .Add(b, x => x.X(300))                          // appended
    .Add(c, x => x.X(300), "-=400")                 // relative to the end
    .Add(d, x => x.X(300), "<")                     // the previous child's end ("<<" for its start)
    .Label("flash", "+=200")
    .Add(e, x => x.Rotate(360), "flash")            // at a label
    .Add(new TimerParams { Duration = 400, OnUpdate = t => Show(t) }, 20)
    .Call(_ => Log("half way"), "flash")
    .Sync(existingAnimation, 0);

tl.Seek(tl.Labels["flash"]);
```

The string positions keep their anime.js forms. Each has a typed twin that resolves the same way, and a label handle
from `Label(name, out var handle, …)` replaces the label string:

```csharp
var tl = Presto.CreateTimeline()
    .Add(a, x => x.X(300))
    .Add(b, x => x.X(300), TimelinePosition.PreviousEnd)        // "<"
    .Add(c, x => x.X(300), TimelinePosition.PreviousStart)      // "<<"
    .Label("flash", out var flash, TimelinePosition.End + 200)  // "+=200"
    .Add(e, x => x.Rotate(360), flash + 100);                   // "flash+=100"

tl.Seek(flash);
```

A timeline draws every child's start values before its first frame or seek, so a from value or a later entrance never
shows the state before it, with no `Init()` and no seek to the end and back. That covers the children added before the
playhead first moves; one added after waits for the playhead to reach it. `Init`, `Reset` and `Restart` write the starts
too. With `ImmediateRender = false` in the `TimelineParams`, children that do not set their own wait until the playhead
reaches them.

A timeline built inside a layout callback (`LayoutUpdated`, `PrestoAvalonia.AfterArrange`) gets its first frame only after
that layout's frame is drawn, so it ends its chain with `.Init()`, which writes the starts at once:

```csharp
PrestoAvalonia.AfterArrange(Stage, () => Presto.CreateTimeline()
    .Add(Title, b => b.Opacity(from: 0))
    .Add(Subtitle, b => b.Opacity(from: 0))
    .Init());
```

`Sync(synced, from, to, …)` drives a span of a timer or animation: backwards when `to` is below `from`, or one section of
it, over `duration` (by default the distance) with `ease` (by default linear). Two spans of one timer hand over at the
later one's start, and `Sync(synced, position)` is the span from 0 to its duration:

```csharp
tl.Sync(shatter, 0, shatter.Duration, 0)                                   // plays it
  .Sync(shatter, shatter.Duration, 0, 2500, duration: 800, ease: Eases.OutQuad);  // and back, faster
```

`TweenTo(time)` plays the playhead to a time, a label or `TimelinePosition.End`, landing where `Seek` there lands, and
`TweenFromTo(from, to)` seeks to `from` first. Each pauses the timeline and returns an `Animation` of its `CurrentTime`,
with a duration (by default the distance in milliseconds) and an ease of its own, which can be awaited or canceled and
reverts with its scope. A later `TweenTo` takes over from where the earlier one is, the `Call`s it crosses fire, and the
timeline stays paused where it lands:

```csharp
await tl.TweenTo("flash", ease: Eases.InOutQuad);
tl.TweenFromTo(0, "flash", duration: 400);
```

`AddPause(position, onPause)` stops a playing timeline exactly at a time, by default its end so far: the frame that would
cross it renders there instead, then the timeline pauses and `onPause` runs. The point is where the children are, so it
stops the timeline either way it plays, in every loop and under a `PlaybackEase`. `Play`, `Resume` and `Reverse` move on
from the point it rests on, while seeks, scrubs, `TweenTo` and a parent's `Sync` pass through. A point past the end extends
the timeline, and `Stretch` scales the points with the rest:

```csharp
var tour = Presto.CreateTimeline()
    .Add(Intro, b => b.Opacity(from: 0))
    .AddPause(onPause: _ => Next.IsEnabled = true)    // stops after the intro
    .Add(Details, b => b.Opacity(from: 0));

Next.Click += (_, _) => tour.Play();
```

`Recipes.WriteIn`, `Shatter` and `MorphGlyphs` join a timeline through `Sync` with `hold: true`, and particle effects through
[`AddEffect`](#confetti-sparkles-and-bursts).

### Stagger

```csharp
Presto.Animate(strip.Children, b => b.Y(-14).Delay(Presto.Stagger(60)).Duration(450));   // 60 ms apart

Presto.Stagger(new double[] { 0, 700 }, new() { Ease = "inOutQuad" });   // a range, eased
Presto.Stagger(50, new() { From = StaggerFrom.Center, Total = 24 });
Presto.Stagger(40, new() { Grid = [7, 4], Axis = StaggerAxis.X, Reversed = true });
PrestoAvalonia.Stagger(40, new() { From = StaggerFrom.Center });         // grid measured from the layout
```

`Presto.Stagger` also produces the value of a property (`.X(Presto.Stagger(6))`) and the position of a timeline
child (`.Add(targets, parameters, Presto.Stagger(60))`).

A stagger can also start from what the user touched: `StaggerFrom.Target(element)`, animated or not, or
`StaggerFrom.Point(x, y)`. For controls use `PrestoAvalonia.Stagger`, which measures them where they are laid out, the
element anywhere in the window and the point in the window's coordinates. Here the other cards leave, the ones nearest
the opened card first:

```csharp
Recipes.FadeOut()
    .Delay(PrestoAvalonia.Stagger(40, new() { From = StaggerFrom.Target(opened) }))
    .Animate(cards.Children.Where(card => card != opened));
```

From an element or a point, one step is the gap between neighboring targets: the distance from the target nearest the
origin to its own nearest neighbor, so in a grid one cell away is one step. Every group the stagger is used on is measured
again. An element that cannot be measured, such as one no longer in a window, throws `ArgumentException`.

### Eases

```csharp
Eases.OutQuad;  Eases.InOutQuint;  Eases.OutInBounce;  Eases.None;
Eases.Out(3);   Eases.InOutBack(1.7);   Eases.OutElastic(1, .3);
Eases.CubicBezier(.17, .67, .83, .67);
Eases.Steps(5);
Eases.Linear(0, "0.25 75%", 1);
Eases.Irregular(10, 1);
Eases.Spring(mass: 1, stiffness: 100, damping: 10, velocity: 0);
Eases.FromPath("M0,0 C0.3,0 0.4,1.2 0.7,1.1 C0.85,1.05 0.9,1 1,1");   // GSAP CustomEase, y up
Eases.Wiggle(6, WiggleType.Anticipate);   Eases.Rough(20, 1);           // GSAP CustomWiggle, RoughEase
Eases.SlowMo(.5, .8);   Eases.ExpoScale(.5, 4);                          // GSAP SlowMo, ExpoScaleEase
EaseParser.Parse("outElastic(1.2, .4)");
EaseParser.Parse("wiggle(6, anticipate)");
```

An `Ease` is just `double → double`, and anywhere one is accepted a string works too (`Ease = "inOutQuint"`). Avalonia's
own `Easing` types convert both ways through `PrestoEasing`.

A spring that takes a property over from a running animation starts from rest, which stops the property for a moment.
With `PreserveVelocity` it starts at the speed the property has, whatever ease the old animation used, and lasts as long
as that takes to settle:

```csharp
card.Animate(b => b.X(200).Ease(Eases.OutQuart).Duration(600));
card.Animate(b => b.X(0).Ease(Eases.Spring(stiffness: 120, damping: 12)).PreserveVelocity());   // mid-flight: swings on, then turns back
```

It is off by default; `Presto.Defaults.PreserveVelocity = true` turns it on for every animation. A spring still starts from
rest with a delay, in a timeline, after its first keyframe, or when it does not compose by `Replace`.
[State motion](#state-motion) has it on.

The GSAP-style eases have no anime.js counterpart. `FromPath` takes M/L/H/V/C path data, normalized to run from (0, 0)
to (1, 1), and y may overshoot in between. `Wiggle` is 0 at both ends, so the to-value is the swing amplitude and the
property comes back to its start. `Rough` and a `WiggleType.Random` wiggle use `Random.Shared` unless given a `Random`.
In strings (`fromPath(…)`, `wiggle(n, type)`, `rough(points, strength)`, `slowMo(ratio, power, yoyo)`,
`expoScale(start, end, ease)`) they are seeded with 1, so a string always gives the same curve.

### Animatable

A set of paused per-property animations you push values into — for cursor followers and other continuously changing
targets, where a new animation per frame would be wasteful. It takes a parameter object, and a bare number on a
property is that property's duration, as in anime.js:

```csharp
var follower = Cursor.CreateAnimatable(new() { ["X"] = 500, ["Y"] = 500, Ease = Eases.Out(3) });

follower.Set("X", point.X).Set("Y", point.Y);    // eases toward the value over 500 ms
follower.Set("X", -140, 1200, "inOutQuad");      // one-off duration and ease
var x = follower.Get("X");
follower.Revert();

var typed = Cursor.CreateAnimatable(new() { [X] = 500, [Y] = 500 });   // with PrestoKeys' typed keys
typed.Set(X, point.X).Set(Y, point.Y);
```

With a spring ease, `PreserveVelocity = true` keeps a property's momentum across retargets: each new spring starts
with the velocity the value already has instead of from rest, so a flicked follower swings through the turn. This is
not in anime.js, so it is opt-in. A plain animation has the same setting, see [Eases](#eases):

```csharp
var dot = Dot.CreateAnimatable(new() { ["X"] = new(), Ease = new Spring(stiffness: 90, damping: 9), PreserveVelocity = true });
```

A property may be `Additive` (`["X"] = new() { Duration = 500, Composition = Composition.Additive }`), so that a shake played
as an `Offset` sits on top of it while it goes to each value you set.

### Motion values

A `MotionValue` is a live number that others derive from, so one source such as a scroll offset or a drag drives several
properties with no event handlers (Motion's `useMotionValue`, `useTransform` and `useSpring`):

```csharp
var scrolled = PrestoAvalonia.ScrollValue(Scroller);
Follow.SetY(Hero, scrolled.Map(y => y * -0.3));                                        // moves with the scroll
Follow.Bind(Header, Visual.OpacityProperty, scrolled.Map([0.0, 160.0], [0.0, 1.0]));   // fades in over 160 DIPs

var target = Presto.CreateMotionValue();
Follow.SetX(Dot, target.Spring(Springs.Snappy));
target.Set(240);                                                                       // the dot springs over
```

- **Sources:** `Presto.CreateMotionValue` (the one kind that takes `Set`), a timer's `ProgressValue`, `Animatable.ValueOf`,
  `Draggable.XValue` / `YValue`, `ScrollObserver.ProgressValue`, and on `PrestoAvalonia` `ScrollValue`,
  `ScrollRemainingValue`, `PointerValue`, `PointerOffsetValue`, `PointerProximityValue` and `ValueOf`, which reads any
  numeric property.
- **Derived values:** `Map` (a function, or ranges whose outputs may also be colors, structs or strings), `Combine`,
  `Snap`, `Resist` (rubber-bands past its bounds), `Spring`, `Lag`, `Trail` (a chain of followers) and `VelocityOf`.
- **Reading:** `Value` is current whenever you read it, and `Changed` is raised at most once a frame.
- **Lifetime:** a value read from a control stops when the control leaves the visual tree and does not start again, so
  create it on each attach.
- **`timer.Scrub(value)`** has a value drive a timer's playhead, and `timer.Settle()` springs it to rest on release.

`Follow` also eases a plain bound property to each new value instead of jumping:

```xml
<Border Opacity="{presto:Follow {Binding HeaderOpacity}, Spring=Gentle}" />
<Path presto:Follow.Rotate="{Binding DialAngle}" presto:Follow.Timing="{x:Static local:Motions.Dial}" />
```

The extension and `Follow.Bind` work on any animatable property, and the attached `Follow.X`, `Y`, `Scale`, `ScaleX`,
`ScaleY`, `Rotate`, `Blur` and `Draw` on the shorthands. Timing is `Springs.Gentle` unless set. In XAML,
`Spring` takes a preset's name or a bounce and a duration (`Spring='0.2,400'`); in code a spring is the `Ease`, as in
`new FollowParams { Ease = Springs.Snappy }`. The first value, one that comes with a new `DataContext`, and every value
under [reduced motion](#reduced-motion) snap. A `MotionValue` is written as it is, so smooth it with `Spring`.

### Scope

A lifetime: everything built inside reverts together.

```csharp
var scope = Presto.CreateScope(new ScopeParams { Defaults = d => d.Ease = Eases.OutQuad });
scope.Add(_ => Presto.Animate(model, b => b.Property(nameof(model.Progress), 100)));
scope.Revert();
```

The bridge roots a scope on a control, reverting when it leaves the visual tree:

```csharp
PrestoAvalonia.CreateScope(this).Execute(_ =>
{
    PrestoAvalonia.CreateDraggable(Card, new() { Container = Stage });
});
```

`PrestoAvalonia.AfterArrange` runs code once a control has a current size: after the first layout pass following the
call that leaves it with a nonzero width and height. What the code creates registers with the scope current at the call,
and the wait ends unrun if the control leaves the visual tree first or the returned `IRevertible` is reverted:

```csharp
protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
{
    base.OnAttachedToVisualTree(e);
    PrestoAvalonia.AfterArrange(Stage, () => Dot.Animate(b => b.X(Stage.Bounds.Width - Dot.Width).Duration(800)));
}
```

### Draggable

```csharp
PrestoAvalonia.CreateDraggable(SpringCard, new()
{
    Container = Stage,
    Snap = Utils.Snap(40),
    Y = new DraggableAxisParams { Enabled = false },
    ReleaseStiffness = 40,
    ReleaseDamping = 8,
    OnGrab = d => Log("grab"),
    OnUpdate = d => Show(d.X, d.Y, d.ProgressX, d.ProgressY),
});
```

An axis moves `X` or `Y` unless `MapTo` names another property, by name (`"Canvas.Left"`) or as
`PrestoKeys.Of(Canvas.LeftProperty)`.

Escape mid-drag, which anime.js does not handle, ends the drag and springs the target back to where it was grabbed,
then `OnRelease` and `OnSettle` run as for a release; `CancelOnEscape = false` turns that off.

Without `Carry` (see [below](#dragging-out-of-a-list)), a mouse grabs on the press. Inside a `ScrollViewer` that scrolls across the drag, a touch or pen waits for a direction:
along the drag it grabs after 10 DIPs, any other way it scrolls, and `OnGrab` runs only once the drag has won. A target
dragged on both axes has no such direction, so it grabs on the press unless `TouchHold` has the finger rest first:

```csharp
PrestoAvalonia.CreateDraggable(BoardCard, new() { TouchHold = 350 });   // rest 350 ms to lift, move first to scroll
```

`DirectionLock = true` commits a drag on both axes to the axis it first moves along, judged on the move that passes
`DragThreshold`, and leaves the other axis alone until the release, throw included. `LockedAxis` reads that axis from the
first `OnDrag` through `OnSettle`, and null before. Inside a list that scrolls one way, a locked touch across the list
drags the target and one along it scrolls:

```csharp
PrestoAvalonia.CreateDraggable(Card, new()
{
    DirectionLock = true,
    OnDrag = d => AxisText.Text = $"{d.LockedAxis}",   // Horizontal or Vertical
});
```

A drag under a scaled, rotated or skewed ancestor, such as a zoomed `Transformable` or a `Viewbox`, follows the pointer:
the movement is measured in the units of the target's parent, and so are `Velocity`, `MinVelocity` and `MaxVelocity`,
which keeps a throw the same length on screen. `DragThreshold` and the touch slops stay in window DIPs.

A press a draggable grabbed is its own: a `Swipe` row around it leaves that press alone. To let a touch swipe the row
from the draggable, set `TouchHold`: a finger that moves first swipes the row, and one that rests lifts the draggable.

#### Dragging out of a list

A target inside a scroller is clipped by it. With `Carry` the pointer drags a copy above the whole window instead, while
the element it came from stays put, and one draggable created on the list serves every row, recycled or not:

```csharp
PrestoAvalonia.CreateDraggable(Messages, new DraggableParams
{
    Carry = new() { Source = pressed => pressed.FindAncestorOfType<Avatar>(includeSelf: true) },
    TouchHold = 350,
    DropGroup = "folders",   // the zones: presto:Drop.Group="folders"
    CanDrop = (_, zone) => Folder(zone) != Inbox.Folder,
    OnDrop = drag => Inbox.Move(Folder(drag.Zone!), (MailMessageViewModel)drag.Item!),
});
```

- `DragCarry.Source` picks the element to carry from the visual that was pressed, or returns null to leave the press
  alone. Unset, it is the draggable's own target.
- `DragCarry.ContentTemplate` builds the copy from the item, as for a "3 items" badge. Unset, the copy is a snapshot of
  the source. `DragCarry.SourceOpacity` dims the source while its copy is out.
- `Draggable.Source` and `Draggable.Item`, its `DataContext`, stay as they were at the grab. The drag outlives its row, so
  scrolling or recycling it, or removing its item, does not end the drag.
- The copy stops where it is let go, with no throw unless `MaxVelocity` is set. After a drop it is removed once `OnDrop`
  has run, and on a miss it fades. With `DropMiss.ReturnHome` it springs back to its source, or fades when that is gone or
  out of view.
- A zone with `presto:Drop.Enabled="False"` takes no drops until it is enabled again.
- `Container` and `Reparent` do not work with `Carry` and throw; `ContainerBounds` does work.

A carry grabs once the pointer has moved past `DragThreshold`, a mouse included, so clicks still reach the row. Set
`TouchHold` when a whole row is the source: a finger that moves first then scrolls the list. Unset, a touch grabs after 3
DIPs in any direction, before the scroller's 5, so a finger that starts on a source never scrolls, which suits a drag
handle.

#### Drag to reorder

`Reorder` makes an `ItemsControl` or `ListBox` drag-to-reorder, as Motion's `Reorder` and Flutter's
`ReorderableListView` do. Grabbing a container (or, when its template has one, a `Reorder.Handle`) lifts it and it follows
the pointer. Each neighbor midpoint it crosses moves its item one step, and on release it springs into its slot:

```xml
<ListBox ItemsSource="{Binding Tasks}" presto:Reorder.Enabled="True" presto:Reorder.Lift="{presto:Reorder}"
         presto:Animate.ItemLayout="{presto:Reflow}">
    <ListBox.ItemTemplate>
        <DataTemplate>
            <StackPanel Orientation="Horizontal">
                <PathIcon Data="{StaticResource GripIcon}" presto:Reorder.Handle="True" />
                <TextBlock Text="{Binding Title}" />
            </StackPanel>
        </DataTemplate>
    </ListBox.ItemTemplate>
</ListBox>
```

`Animate.ItemLayout` slides the neighbors aside; the dragged container is left out of it. `Reorder.Lift` defaults to
`Recipes.ReorderLift()` (scale 1.03 and a raised shadow), `{presto:Reorder Intensity=2}` doubles it, and `Reorder.Axis`
is `Vertical` unless set. An `ObservableCollection<T>` is moved in place with `Move(old, new)`. Each step first raises
the bubbling `Reorder.Moving` (`Item`, `OldIndex`, `NewIndex`, settable `Cancel`), and when `Reorder.Command` is set it
receives the same args and the view model makes the move, which any other `IList` needs. Escape cancels a drag back to
its start index one step at a time, Alt+Up/Down (Alt+Left/Right horizontally) moves the focused item, and holding the
pointer near an edge scrolls the list. The dragged container is focused to keep it realized in a virtualizing panel, so
a non-focusable one can be recycled when a drag scrolls it far past the viewport.

### Inertia

Framer Motion's `inertia` and GSAP's InertiaPlugin, which are not in anime.js. An `Inertia` goes where a `To` goes: the
value coasts from a velocity and decays to rest. `ModifyTarget` snaps where it lands, and crossing `Min` or `Max` hands
over to a bounce spring that settles on the bound. The end value, ease and duration are worked out from the start
value, so a `Duration` beside it is ignored.

```csharp
card.Animate(b => b.X(new Inertia(velocity) { ModifyTarget = Utils.Snap(240), Min = -960, Max = 0 }));

follower.Fling("X", new Inertia() { Min = -300, Max = 300 });    // coasts from its current velocity
follower.Fling("Y", tracker.Velocity, new Inertia() { Max = 0 }); // or from a given one

PrestoAvalonia.CreateDraggable(Sheet, new()
{
    Container = Stage,
    X = new DraggableAxisParams { Enabled = false },
    ReleaseInertia = new Inertia() { TimeConstant = 250 },
});
```

`Animatable.Fling` replaces the property's ease and duration until the next `Set`. `DraggableParams.ReleaseInertia` is
opt-in: the default release stays the ported anime.js throw. When it is set, each axis flings at the pointer's velocity,
with the container as `Min`/`Max` and `Snap` as `ModifyTarget` unless the template sets its own. For a gesture of your
own, feed a `VelocityTracker` and pass its `Velocity` on:

```csharp
var tracker = new VelocityTracker();
Sheet.PointerMoved += (_, e) => tracker.Add(e.GetPosition(Stage).Y, Presto.Engine.FrameSource.Now);
Sheet.PointerReleased += (_, _) =>
{
    Sheet.Animate(b => b.Y(new Inertia(tracker.Velocity) { Min = 0, Max = 400 }));
    tracker.Reset();
};
```

Velocity is in units per engine-time unit, so per **millisecond** by default, not per second as in Framer. The ideal
travel is `Power · Velocity · TimeConstant` (defaults 1 and 350). Framer's defaults, power 0.8 and timeConstant 700
with velocity per second, are `new Inertia(v) { Power = 1.14, TimeConstant = 700 }` here.

A `Projectile` (GSAP Physics2D, Flutter's `GravitySimulation`) also goes where a `To` goes. It flies from a launch
velocity under constant acceleration and friction for the tween's `Duration`, or its own:

```csharp
var (x, y) = Projectile.Launch(speed: .6, angleDegrees: -60, gravity: .0015);   // -90 is straight up, Y points down
Ball.Animate(b => b.X(x).Y(y).Duration(900));

chip.Animate(b => b.Y(new Projectile(-1) { Acceleration = .002, Friction = .001 }));
```

Velocity and acceleration are per engine-time unit, and `Friction` is the fraction of velocity lost per millisecond. The
end value is where the physics puts it, so a toss that comes down on its start ends exactly there. It is split at the
apex into two tweens to get there.

### Transformable

Pan, pinch-zoom and rotate on one control, which anime.js has no counterpart for. Two fingers zoom and rotate about
their midpoint while one pans, and a scale pushed past `MinScale` or `MaxScale` rubber-bands. On release the pan and
rotation coast with an `Inertia` and the scale springs back inside its limits. A double-tap toggles zoom about the tap
point and Ctrl+wheel zooms about the cursor. `ZoomTo`, `PanTo`, `RotateTo` and `Reset` animate through the same
`Settle` animation, and `FlyTo` and `FitTo` [fly the view](#flying-to-a-part-of-the-content) to a part of the content or
all of it.

```csharp
using MonacoLabs.Presto.Gestures;

// Photo sits in a Border with ClipToBounds, its parent, which bounds the pan.
var viewer = Photo.CreateTransformable(new()
{
    Rotate = true,
    RotationSnap = 90,
    MaxScale = 5,
    OnSettle = t => Readout.Text = $"{t.Scale:0.##}× at {t.Rotation:0}°",
});
ResetButton.Click += (_, _) => viewer.Reset();
```

- **`PanAtRest`** is off by default. At `MinScale` a one-finger drag is left alone, so a `ScrollViewer` or `Carousel`
  around the photo still gets the swipe. Two fingers always engage, and once zoomed in one finger pans.
- **`MinScale`** must be above 0 and at most `MaxScale`; creating the transformable throws otherwise.
- **`WheelZoom`** is `WithControl` by default, which leaves a plain wheel to an enclosing scroller. `Always` zooms on
  every wheel and `None` never does.
- **One gesture owner per control.** Creating a `Transformable` on a control that a live `Draggable` drives throws, and
  so does the reverse. `Revert()` frees the control.
- **The transform is the `X`, `Y`, `Scale` and `Rotate` shorthands**, about `RenderTransformOrigin`. A `RenderTransform`
  of your own stays underneath them and is not part of the math. A `Motion` hover on the same control would animate
  the same shorthands, so put hover motion on an inner element.

#### Flying to a part of the content

`FlyTo` centers an area of the content in the container, as large as fits with a margin around it, and a long trip pulls
back on its way:

```csharp
// Board is a Canvas larger than the Border around it, so it needs a MinScale below 1 to fit whole.
var camera = Board.CreateTransformable(new() { MinScale = 0.1, PanAtRest = true });

camera.FlyTo(new Rect(1200, 400, 640, 360));    // a part of the board
await camera.FlyTo(card, margin: 48);           // a control inside it, then wait for the landing
camera.FitTo();                                 // all of it
```

- **The rect is in the target's own coordinates**, before its pan and zoom: (0, 0) is the board's top left, and a direct
  child's `Bounds` is such a rect. The margin is in the parent's units, 24 by default, so it does not zoom.
- **Limits apply.** A flight stays inside `MinScale`, `MaxScale` and `PanBounds`, so an area near an edge may land off
  center, and it turns the rotation back to 0.
- **Interruption:** a grab, a wheel zoom, another move or a new flight takes over from where the view stands. That cancels
  the flight, so an `await` on it stays pending; `ThenOrCancel()` is canceled instead.
- **Reduced motion:** under [reduced motion](#reduced-motion) a flight cuts to its end and fades in there.

A flight is a `Timer` that lasts longer the farther it goes, and several go on one [timeline](#timelines). Each names the
area it starts `from`, which returns it paused for the timeline to play:

```csharp
var tour = Presto.CreateTimeline()
    .Sync(camera.FlyTo(intro.Bounds, from: new Rect(Board.Bounds.Size)))
    .Sync(camera.FlyTo(details.Bounds, from: intro.Bounds), "+=800");    // after a stop of 800 ms
```

Taking over cancels only the flight in motion, not the timeline, whose next flight takes the view back. Pause the timeline
when the user takes over, and build it again to replay it.

`Zoom` is the scale as a [`MotionValue`](#motion-values), updated by gestures, flights and everything else that changes it.
Here the labels fade out as the view zooms out:

```csharp
Follow.Bind(Labels, Visual.OpacityProperty, camera.Zoom.Map([0.4, 0.8], [0.0, 1.0]));
```

### onScroll

Watches a control cross a `ScrollViewer`'s thresholds, and drives whatever is linked to it:

```csharp
PrestoAvalonia.OnScroll(new() { Target = RevealCard }).Link(reveal);        // play on enter

PrestoAvalonia.OnScroll(new()
{
    Target = ThresholdCard,
    Enter = "bottom-=120 top",
    Leave = "top center",
    OnEnter = _ => Highlight(true),
    OnLeave = _ => Highlight(false),
});

PrestoAvalonia.OnScroll(new() { Target = SyncCard, Sync = true }).Link(timeline);   // scrub with the scroll
```

The axis is vertical unless `Axis = Orientation.Horizontal`.

anime.js has no pinning, snapping or scroll speeds. Presto adds them in the shape of GSAP ScrollTrigger and ScrollSmoother:

```csharp
PrestoAvalonia.OnScroll(new()
{
    Target = Stage,
    Enter = "center center",
    Leave = "center center+=960",
    Sync = true,
    Pin = true,                       // held in place for 960px of scroll
    Snap = ScrollSnap.Labels,         // or .25, or Utils.Snap([0, .3, 1]); tune with `with { Duration = 600 }`
}).Link(storyTimeline);
```

```xml
<ScrollViewer presto:Scroll.Smooth="True">
    <StackPanel>
        <Border presto:Scroll.Speed="0.6" />   <!-- moves at 60% of the scroll once it enters -->
        ...
    </StackPanel>
</ScrollViewer>
```

- **`Pin`** holds the target with its own `"Y"` (or `"X"`) shorthand, moved in the scroller's offset notification, so it
  never lags by a frame. Animate the target's children, not its `X`/`Y`. `PinSpacing` (on by default) adds the pinned
  distance to its trailing margin, so what follows arrives after the pin ends. Reverting the observer releases both.
- **`Snap`** eases the scroller's `Offset` to the snapped progress once scrolling has settled inside the thresholds
  with no pointer down, and any user scroll interrupts it. `ScrollSnap.Labels` lands exactly on a label under a linear
  `Sync`. Its `Ease` takes an ease, an ease's name or a spring, which sets its own duration.
- **`Scroll.Speed`** moves an element by `(1 − speed) ×` the scroll since it entered the viewport: below 1 it lags,
  above 1 it leads. It suits one loose element; layers that make up a picture belong in a [`Parallax`](#parallax) scene.
- **`Scroll.Smooth`** eases mouse-wheel notches instead of jumping, and leaves touchpads and touch alone. In Chromium
  browsers and Safari it does nothing, because they report a wheel the same way as a touchpad.
- **`Scroll.ProgressFor`** shows how far a scroller, or a list that templates one, has scrolled: 0 at the start, 1 at
  the end. A `ProgressBar` or `Slider` gets it as its `Value`, any other element as its `ScaleX`, under which a `ScaleX`
  animation still plays. It moves in the same frame as the content, reduced motion included, and throws beside
  `Follow.ScaleX`:

  ```xml
  <Border presto:Scroll.ProgressFor="{Binding #Page}" RenderTransformOrigin="0%,50%" Height="3" Background="Coral" />
  <ProgressBar presto:Scroll.ProgressFor="{Binding #Page}" />
  ```

  In code, the same reading as a value is `PrestoAvalonia.ScrollValue(scroller, progress: true)`.
- **Scroll velocity as a value** is `PrestoAvalonia.ScrollValue(scroller).VelocityOf()`.
- **`PrestoAvalonia.ScrollTo(scroller, offset)`** eases to an offset and `ScrollToIndex(list, index)` to an item, realized
  or not; any scroll by the user stops them. `{presto:ScrollToItem}` does the latter from a `Cue<T>`.
- **`Scroll.StickToEnd`** follows content that grows while the scroller is at its end, as a chat log does.
  `Presence.ScrollAnchor` on a list keeps the rows being read in place when others are added or removed above them.
- **`Scroll.FadeEdges`** fades each end of a scroller that has more content past it, and `Scroll.CueFor` with `CueEdge`
  shows an element of your own, such as a shadow, by the same rule.

### Parallax

There are two tools, and which one fits depends on what moves:

- **`Scroll.Speed`**, [above](#onscroll), is for a loose element in an article that should lead or lag the text around
  it. Its travel counts from where it entered the viewport and has no limit.
- **`Parallax`** is for a picture made of layers. They move as one under a camera, by a limited travel, and line up as
  you laid them out whenever the camera rests.

A host says what moves the camera, and each control below it, however deep, says how deep it is in the picture:

```xml
<Panel ClipToBounds="True" presto:Parallax.Scene="{presto:ParallaxScene Pointer=24, Scroll=70, Drift=5}">
    <Image presto:Parallax.Depth="-1" presto:Parallax.Cover="True" Source="{StaticResource Sky}" Stretch="UniformToFill" />
    <Path presto:Parallax.Depth="-0.4" Data="{StaticResource Ridge}" Fill="#2B3A67" />
    <TextBlock Text="Night crossing" />                               <!-- no depth: stays put -->
    <Path presto:Parallax.Depth="0.8" Data="{StaticResource Grass}" Fill="#0B0819" />
</Panel>
```

`Depth` 0, the default, is the picture plane and never moves; negative is farther away, positive nearer. Each amount of
the scene is how many DIPs a layer at depth 1 travels at most for that input, and a layer moves by its depth times their
sum. So a layer at −0.5 goes half as far, the other way:

| Amount | Moves the camera with | A near layer goes | At rest |
|---|---|---|---|
| `Pointer` | the pointer over the host, through `Spring` (`Springs.Gentle` unless set) | against the pointer | when the pointer is away |
| `Scroll` | the host's way through the nearest `ScrollViewer`, on the axis that one scrolls | with the page, but faster | with the host centered in the viewport |
| `Shift` | `Parallax.ShiftX` and `ShiftY` on the host, each a number or a `MotionValue` from −1 to 1 | right and down for 1 | at 0 |
| `Drift` | nothing: a slow wander on both axes | either way | at the start, before it eases in |

A host at the top of its page never reaches the center, so its layers start slightly apart. `ShiftX` and `ShiftY` take
whatever the app has: the slide of a `Pager`, or a pinned scroll, which `Scroll` does not see because a pin leaves the
layout where it was:

```csharp
Parallax.SetShiftX(slide, pager.OffsetOf(index));                                       // a carousel with depth
Parallax.SetShiftY(Scene, pinned.ProgressValue.Map(progress => 1 - (2 * progress)));    // pinned: a ScrollObserver
```

- **`Parallax.Cover`** enlarges a layer about its center just enough that its edges never enter its layout box, so a sky
  needs no margins of its own. Let the host clip. The factor counts every amount at once: `Shift` on both axes even when
  only one of the two is set, so keep the amounts small beside a covered layer's shorter side.
- **`PrestoAvalonia.ParallaxValue(host, axis)`** is the camera as a `MotionValue` from −1 to 1, positive towards the
  right and the bottom, for what is not a translation of a layer. Here a shadow slides under a light that stays still:

  ```csharp
  Follow.SetX(Shadow, PrestoAvalonia.ParallaxValue(Wall, Orientation.Horizontal).Map(lean => 13 + (11 * lean)));
  Follow.SetY(Shadow, PrestoAvalonia.ParallaxValue(Wall, Orientation.Vertical).Map(lean => 17 + (11 * lean)));
  ```

  It stops for good when the host leaves the visual tree, so create it each time the host attaches.
- **Sharing an element.** A layer's offset lies under its `X` and `Y` shorthands, so an entrance or a hover plays over it
  and returns to it. `Follow.X`, `Follow.Y` and `Magnetic.Enabled` want the same place and throw next to a `Depth`,
  `Follow.Scale` fights `Cover`, and `Scroll.Speed` hides the scene's movement along the scroll. Put one of the two on a
  wrapper.
- **Entrances.** `{presto:Depth}` ([Recipes](#recipes)) brings each layer in from a distance and scale set by its depth,
  while the scene goes on moving it. `Recipes.KenBurns` pans and zooms a still image that has no layers.
- **Reduced motion** puts every layer at its layout position and stops the drift. `Cover` keeps its scale, so the picture
  does not change size.
- **Touch** has no pointer part: a finger is scrolling or gone. `Scroll`, `Shift` and `Drift` work as ever.
- **It runs on the UI thread**, and a scene that is scrolled out of view or hidden does no work.

### Shapes

```csharp
PrestoAvalonia.CreateDrawable(SignaturePath).Animate(b => b.Draw(from: "0 0", to: "0 1").Duration(2200));   // stroke dash reveal

var motion = PrestoAvalonia.CreateMotionPath(TrackPath);
Rider.Animate(b => b.X(motion.X).Y(motion.Y).Rotate(motion.Rotate).Duration(3000));

Point[] stops = [new(20, 120), new(120, 30), new(240, 150), new(360, 40)];
var spline = PrestoAvalonia.CreateMotionPath(stops, curviness: 1.2, autoRotate: 90);   // GSAP MotionPath curviness
Track.Data = PrestoAvalonia.MotionPathGeometry(stops, curviness: 1.2);

MorphPath.Animate(b => b.Data(PrestoAvalonia.MorphTo(starGeometry)).Duration(900));
```

The point-list overload runs a Catmull-Rom spline through the points at constant speed. `curviness` 0 is the straight
polyline, 1 the standard curve, and higher values loosen it. `closed: true` joins the last point back to the first.
`autoRotate` adds degrees to the tangent angle on either overload. The rider sits at the origin of the container the
points are in, and the core `MotionPath.Through` gives the same spline without Avalonia.

`Recipes.MorphIcon` is `MorphTo` for small icons, filled or stroked. It ends on the icon's exact geometry, scaled into the
first one's bounds (`fit: false` for icons that share a box), and with a `holdDuration` it morphs back. Canceled, it lands on the
nearer icon; reverted, on the first:

```csharp
Recipes.MorphIcon(CopyIcon, Draws.FilledCheck, holdDuration: 1200);   // "Copied!"; again meanwhile, it holds longer
```

```xml
<Path Data="{StaticResource CopyIcon}" Fill="White" presto:Animate.Cue="{Binding Copied}"
      presto:Animate.DoOnCue="{presto:MorphIcon To={x:Static presto:Draws.FilledCheck}, HoldDuration=1200}" />
```

A filled icon needs a filled mark (`Draws.FilledCheck`, `FilledCross`) and a stroked one a stroked mark (`Draws.Check`,
`Cross`). On `Animate.DoOnChanged`, a watched `bool` shows `To` while true and the path's own icon while false.

### Connectors

`Connector` draws a line between two controls and stays on them while either moves, by layout, a transform, a drag or a
[layout animation](#layout-animation-from-xaml). Put it in a panel over or under the controls; it takes no room and no
hits:

```xml
<Panel>
  <Canvas>
    <Border x:Name="Build" Classes="node" />
    <Border x:Name="Deploy" Classes="node" Canvas.Left="300" Canvas.Top="120" />
  </Canvas>
  <presto:Connector x:Name="Line" From="{Binding #Build}" To="{Binding #Deploy}"
                    Shape="Elbow" Stroke="SlateGray" Flow="Dashes" />
</Panel>
```

`Shape` is `Straight`, `Curve` (the default, bent by `Curvature`) or `Elbow`. Each end leaves from the side facing the other
control unless `FromSide` or `ToSide` names one. While an end is hidden or detached, no line is drawn.

`Pulse` sends a comet of light along the line, from `From` to `To`, and returns a [`Timer`](#timers) to await, cancel or `Sync`
to a timeline. Several may run at once, each keeping to the line as it moves:

```csharp
Line.Animate(b => b.Draw(from: "0 0", to: "0 1").Duration(600));   // draws itself on
await Line.Pulse();
await Line.Pulse(Colors.OrangeRed, length: 120, duration: 700, ease: Eases.InOutQuad);

Presto.CreateTimeline()
    .Sync(Line.Pulse(duration: 500))
    .Add(Deploy, b => b.Scale(1.1).Duration(150));
```

`Flow` keeps a stream going: `Dashes` makes the line itself travel, `Pulses` sends evenly spaced comets of `PulseColor` over it.
It stops while there is nothing to see. When the connector is detached or hidden, a playing pulse completes, so an `await`
does not hang. Under reduced motion `Flow` stands still, and a pulse lights the whole line and fades.

A layout animation that moves one end runs on the UI thread, so the control and the line land in the same frame. An end
moved by `AnimateOnCompositor` stays on the render thread, and the line trails it slightly until it lands.

### Split and scramble text

```csharp
PrestoAvalonia.SplitText(Headline, new SplitTextParams
{
    Lines = new SplitPieceParams { Wrap = true },
    Chars = new SplitPieceParams { Class = "split-char" },
})
.AddEffect(split => Presto.Animate(split.Chars, b => b.Y(from: 44, to: 0).Opacity(from: 0, to: 1).Delay(Presto.Stagger(18))));

Transmission.Animate(b => b.Text(Presto.ScrambleText(new ScrambleTextParams { Text = "Signal acquired", From = ScrambleFrom.Center })));
```

The text of each line, word, space and character is a `TextPiece`, a light control that draws like a one-line
`TextBlock` and inherits the block's typography and foreground. Styles for `TextBlock` do not reach it; style pieces
through their class, as in `<Style Selector="presto|TextPiece.split-char">`.

#### Text reveals

`TextReveal.Pieces` (`None`, `Lines`, `Words`, `Chars`) on a `TextBlock`, or on an [`AnimatedText`](#animatedtext), which plays
it on its own pieces without a split, turns any builder into a text reveal:
`Presence.Initial`/`Enter`/`Arrive`/`Reveal`, `Animate.OnAttached` and `Animate.OnTapped` play it on the block's split
pieces instead of the block, each piece taking its own index and the piece count for function values and staggers.
`Motion` states and `Animate.OnChanged` still animate the block. `TextReveal.Mask="True"` wraps each piece in its own
clipping border.

```xml
<TextBlock Classes="headline" TextWrapping="Wrap" Text="{Binding Headline}"
           presto:Presence.Initial="{presto:LineMask}" />
<TextBlock Text="{Binding Body}" presto:TextReveal.Pieces="Words"
           presto:Presence.Reveal="{presto:Fade Direction=Up, Stagger=20}" />
```

The block is held at `Opacity` 0 from the trigger until it has been laid out and split, a resize re-splits it and the
reveal carries on at the same time, and a reveal that completes puts the text back together (a looping one stays
split). Reduced-motion forms play on the block unsplit. `TextSplitter.StaggerByLine(lineStep, pieceStep, start)` is a
delay function of line index × `lineStep` + index on the line × `pieceStep`, and `TextSplitter.LineHeightOf(piece)` is
the owning split's line height (0 for a control that is not a piece). Both take the
pieces of an `AnimatedText` too. The ready-made reveals are [recipes](#recipes).

#### Variable fonts

`FontVariations` (Avalonia 12.2's `TextElement.FontVariations`) tweens axis by axis from a `FontVariationSettings` or a
string such as `"wght=900, wdth=125"`. An axis one end leaves out takes the font's default, so `"wght=900"` from an
unset block starts at the font's own weight. Written values are rounded to whole axis units, since Avalonia caches a
typeface per instance and never evicts it. Avalonia 12.2's Skia backend draws a `TextBlock` in the default instance's
glyph shapes at the instance's spacing, so for a visible weight wave split into outline pieces, which are read at each
piece's own instance and redraw when its `FontVariations` changes:

```csharp
var split = PrestoAvalonia.SplitText(Word, new SplitTextParams { Words = null, Chars = new(), Outlines = true });
split.AddEffect(s => Presto.Animate(s.Chars, b => b
    .Property(TextElement.FontVariationsProperty, k => k
        .To("wght=900, wdth=125", duration: 700, ease: Eases.InOutSine)
        .To("wght=100, wdth=62", duration: 1400, ease: Eases.InOutSine)
        .To("wght=500, wdth=94", duration: 700, ease: Eases.InOutSine))
    .Delay(Presto.Stagger(120))
    .Loop()));
```

`PrestoAvalonia.TextOutline` and `GlyphOutline` read a variable font at the typeface's or block's instance too.

A block split with `Outlines` can also be bent as a whole: `TextWarp.Kind` picks `Wave`, `Bend`, `Bulge`, `Twist`, `Melt`,
`Perspective` or `Jelly`, and the block's `"Warp"` property is its strength, 0 for none.

#### Text on a path, morphs and split-flap boards

`TextPath` lays a `TextBlock`'s characters along any `Shape`'s contour, each turned to the tangent. `Offset` (0–1 of the
length) is where `Align` (`Start`, `Center`, `End`) anchors the text, and `Shift` lifts it off the contour. The text
re-places once per frame while the shape's geometry, size or position changes, so it rides a `MorphTo` of the path, and
animating `TextPath.OffsetProperty` from 0 to 1 runs it along. Animations of the characters' `X`, `Y` and `Rotate` layer
over the placement. Past the ends of an open path characters hide; on a closed one they wrap.

```xml
<Path x:Name="Curve" Data="M 20,120 C 120,0 280,240 380,120" Stroke="Gray" />
<TextBlock Text="TYPE THAT RIDES THE CURVE" presto:TextPath.Path="{Binding #Curve}"
           presto:TextPath.Offset="0.5" presto:TextPath.Align="Center" presto:TextPath.Shift="8" />
```

`Recipes.MorphText(block, text, explode, ignoreCase)` turns a block's text into new text letter by letter: each letter
the two texts share flies from its old place to its new one, the old letters left over `Scatter` away and the new ones
`PopIn`. `explode: true` bursts the shared letters apart first. It returns the `Timeline`, and calling it mid-morph
finishes the running one first. Reduced, the block crossfades.

```csharp
Recipes.MorphText(word, "HEARTS", explode: true);   // from SHATTER
```

Three recipes play on the letters' outlines. `Recipes.WriteIn(block)` traces each letter and fills it in, `step` apart
(`Tokens.StaggerStep`; 0 traces them all at once). `Recipes.MorphGlyphs(block, text)` morphs each changed character into
the one that takes its place, as a clock or a label wants. `Recipes.Shatter(block)` breaks the letters into flying shards over
`duration` (`Tokens.Medium`) and leaves the block hidden. Reduced, the block fades instead.

Each cleans up however it ends, as `MorphText` does: canceled, the block shows the end text at once, and reverted, the
text from before. A canceled `Shatter` leaves the block as faded as it stands.

To play one inside a longer timeline, pass `hold: true`: it keeps its pieces, so the timeline can be sought and reversed
through it, and gives the block back when it or its scope is reverted or the block leaves the window. Text set from
elsewhere also reverts a held `WriteIn` or `MorphGlyphs`, as a new font does a `WriteIn`. A block holds one
effect at a time, so a second one reverts the first. Held shards draw in the nearest adorner layer, past any
`ClipToBounds` around the block; put a `VisualLayerManager` inside the clipping element to clip them. To keep any of
these effects under a sheet or a modal, see [Motion behind an overlay](#motion-behind-an-overlay).

```csharp
var sequence = Presto.CreateTimeline()
    .Sync(Recipes.WriteIn(title, step: 0, hold: true), 0)
    .Sync(Recipes.MorphGlyphs(count, "100", hold: true), 500)
    .Sync(Recipes.Shatter(farewell, duration: 800, hold: true), 2000);
```

`SplitFlap` is a departures-board control: each cell folds through its `Charset` (default space, `A`–`Z`, `0`–`9`,
`.:-/`) to the new `Text`, one step per `FlipDuration` (60 ms), cell `i` starting `i × CellStagger` (50 ms) late. It
pauses its timer once every cell rests, and reduced motion fades the changed cells in at once.

```xml
<presto:SplitFlap Text="{Binding Gate}" Cells="6" FontSize="28" Foreground="White"
                  CellBackground="#222" CornerRadius="4" CellSpacing="3" />
```

### AnimatedText

`AnimatedText` (`MonacoLabs.Presto.Controls`) is a text control for character effects on long text. It lays out and draws
its text as a `TextBlock` with the same font, wrapping, alignment, spacing and padding does, but shows each glyph
through a composition visual rather than a control, so there is nothing to split.

```xml
<presto:AnimatedText x:Name="Copy" Text="{Binding Body}" FontSize="20" TextWrapping="Wrap" />
```

```csharp
Copy.AddEffect(text => Presto.Animate(text.Glyphs, b => b
    .Y(from: 24, to: 0).Opacity(from: 0, to: 1)
    .Duration(500)
    .Delay(TextSplitter.StaggerByLine(lineStep: 120, pieceStep: 12))));
```

`Glyphs`, `Words` and `Lines` list `GlyphPiece`s in reading order, each with its `Text`, `Slot` (its box in the
control), `Index`, `WordIndex`, `LineIndex` and `IndexInLine`. Spaces have no glyph, and a ligature is one. A piece
animates by name, through `Presto.Animate`, a timeline or a recipe, with `Presto.Stagger` or `TextSplitter.StaggerByLine`
(`PrestoAvalonia.Stagger` measures controls, not pieces). It has these members and throws for any other:

- `X`, `Y`, `Scale`, `ScaleX`, `ScaleY`, `Rotate`, `RotateX`, `RotateY` and `Opacity`
- `SkewX`, `SkewY` and `Foreground`, which are redrawn rather than composed

The pieces exist once the control has been laid out in a window and are replaced when its text or width changes.
`AddEffect` runs an effect over each new set, and the animation it returns goes on at the time the last one had
reached.

`GlyphAt(point)` finds the glyph whose slot holds a point, for effects that follow the pointer. A slot stays where it is
while its glyph moves:

```csharp
GlyphPiece? over = null;
Copy.PointerMoved += (_, e) =>
{
    var glyph = Copy.GlyphAt(e.GetPosition(Copy));
    if (glyph == over) return;
    over = glyph;
    if (glyph != null) Presto.Animate(glyph, b => b.Y(k => k.To(-10, duration: 120).To(0, duration: 500, ease: Eases.OutBack())));
};
```

**AnimatedText or `SplitText`?** Glyphs are not controls: they take no style classes, bindings, input or other properties,
and have no outlines, warps, blur or clip of their own. For any of those, split a `TextBlock`. For a long text that only
has to move, fade or change color, `AnimatedText` costs far less. It has no inlines, text decorations, background or
trimming, and does not clip glyphs that leave its bounds. With `Y` and `Opacity` animating on every character
of 2,303 (1,824 without the spaces; Inter 20 px, Release build on headless Skia, Windows):

| | `AnimatedText` | `TextBlock` with `SplitText` |
|---|---:|---:|
| Build and layout | 4.4 ms | 24 ms |
| Memory held | 7.1 MB | 13.0 MB |
| UI thread per frame | 0.24 ms | 3.1 ms |
| Whole frame, drawing included | 4.1 ms | 7.7 ms |
| Garbage per frame | 0.36 MB | 1.54 MB |

**Text reveals** work on it as on a `TextBlock`: `presto:Presence.Reveal="{presto:CharCascade}"`, or
`TextReveal.Pieces` with any builder. `LineWipe` and `WordBlur` need a clip and a blur, so they throw as arrivals and
held exits, as does `TextReveal.Mask` on `Words` or `Chars`. An `AnimatedText` leaving the tree can use all of them, as it
exits through snapshots.

**On the render thread** pieces play with the same [choice of thread](#choosing-the-thread) as controls, every member
included, and keep moving while the UI thread is blocked. Text reveals follow `PrestoAvalonia.Thread`:

```csharp
Copy.AddEffect(text => PrestoAvalonia.Animate(text.Glyphs, b => b
    .Y(-6).Duration(600).Ease(Eases.InOutSine).Delay(Presto.Stagger(12)).Loop().Alternate(),
    AnimationThread.PreferCompositor));
```

While it plays, the UI thread's work does not grow with the number of glyphs. Starting it does cost something per glyph.
Glyphs that differ only in their delay share one compiled animation, so a staggered `X`, `Y` and `Opacity` under
`OutBack` started on those 1,824 glyphs in 1.4 ms and 2.6 MB. A function value that gives each glyph a different end,
such as `.Y(Presto.Stagger(2))` or a random one, compiles an animation per glyph: 76 ms and 72 MB for the same three
members, 6 ms and 17 MB for a linear `Y` and `Opacity`. On a long text, stagger the delay, or play such an effect on the
UI thread. On the render thread a staggered loop repeats glyph by glyph, where on the UI thread it repeats as a whole.

### Marquee

`Marquee` scrolls its content continuously: the content is laid out once and repeated end to end, `Gap` (24) apart,
at `Speed` (60 DIPs per second) in `Direction` (`Left`, `Right`, `Up`, `Down`). Copies of data content are built from
the same `ContentTemplate`, so buttons in them click; copies of a control are mirrors. Screen readers and Tab see the
content once. `FadeEdges` fades both ends over that many DIPs.

```xml
<presto:Marquee Speed="60" Gap="48" FadeEdges="32" Content="{Binding Logos}">
  <presto:Marquee.ContentTemplate>
    <DataTemplate>
      <ItemsControl ItemsSource="{Binding}" ItemTemplate="{StaticResource Logo}">
        <ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation="Horizontal" Spacing="48"/></ItemsPanelTemplate></ItemsControl.ItemsPanel>
      </ItemsControl>
    </DataTemplate>
  </presto:Marquee.ContentTemplate>
</presto:Marquee>

<presto:Marquee Mode="WhenOverflowing" Content="{Binding TrackTitle}"/>
```

Every change of speed or direction eases rather than snaps. `IsPaused` (two-way by default, for a pause button) eases
the strip to a stop, and so does the pointer over it or keyboard focus brought in by Tab while `PauseOnHover` is on.
`Mode="WhenOverflowing"` scrolls only while the content is longer than the marquee, and otherwise shows it once, placed
by the content alignment. A marquee scrolled out of view or hidden stops ticking, and goes on from where it was once it
is back.

Put photos in as `Image` rather than `ImageBrush`. Avalonia draws an `ImageBrush` without smoothing between pixels, so at a
slow speed the photo steps a whole pixel at a time. Decode them near the size they show at (`Bitmap.DecodeToWidth`):
photos that overflow Skia's GPU cache, 29 MB unless `SkiaOptions.MaxGpuResourceSizeBytes` says otherwise, are uploaded
again every frame.

It scrolls under [reduced motion](#reduced-motion) too, since its motion is how the content is read. An app that wants a
still form swaps one in:

```xml
<presto:Marquee IsVisible="{presto:ReducedMotion Invert=True}" Content="{Binding TrackTitle}" />
<ScrollViewer IsVisible="{presto:ReducedMotion}" HorizontalScrollBarVisibility="Auto">
    <TextBlock Text="{Binding TrackTitle}" />
</ScrollViewer>
```

### Render thread

Everything above runs on the UI thread, which means everything above stops when the UI thread does. A `CompositorScene`
does not: it is a world of its own — its own `Engine`, its own `Scope`, its own drawing — animated and drawn by
Avalonia's compositor.

```csharp
using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;

public sealed class SpinnerScene : CompositorScene
{
    private readonly Dot[] _dots = [.. Enumerable.Range(0, 12).Select(_ => new Dot())];

    protected override void OnAttached() =>
        Presto.Animate(_dots, b => b                             // registers with this scene's engine
            .Opacity(from: 1, to: 0.15)
            .Duration(900)
            .Delay(Presto.Stagger(75, new() { From = StaggerFrom.Center }))
            .Ease(Eases.InOutSine)
            .Loop());

    protected override void OnRender(ImmediateDrawingContext context, Size size)
    {
        for (var i = 0; i < _dots.Length; i++)
        {
            var angle = i * Math.Tau / _dots.Length - Math.PI / 2;
            var center = new Point(
                size.Width / 2 + Math.Cos(angle) * 22,
                size.Height / 2 + Math.Sin(angle) * 22);
            context.DrawEllipse(Brush(Colors.SteelBlue, _dots[i].Opacity), null, center, 4, 4);
        }
    }

    private sealed class Dot { public double Opacity { get; set; } = 1; }
}
```

A `CompositorCanvas` hosts it. The scene goes to the render thread when the canvas enters the visual tree, and its scope
is reverted when the canvas leaves:

```csharp
var spinner = new CompositorCanvas { Width = 64, Height = 64, Scene = new SpinnerScene() };

spinner.Post("pulse");                                  // → OnMessage("pulse"), on the render thread
spinner.Invoke<SpinnerScene>(s => s.Engine.Speed = 2);  // ditto, against the live scene
```

The rules that come with the thread:

- **From attach on, the scene belongs to the render thread.** `OnAttached`, `OnMessage`, `OnRender` and the callbacks of
  everything they create run there. In Debug the engine's thread pin catches UI-thread code that reaches into a live
  scene.
- **The UI thread talks to it through `Post` and `Invoke<TScene>` only.** Both go through the compositor's batch queue
  and arrive in order; messages posted before the canvas is shown are queued behind the attach.
- **Scene callbacks must not touch controls.** `OnUpdate`, `OnComplete` and the rest fire off the UI thread;
  `PostToUI(Action)` is the way back. `Then()` and `await` on a scene timer complete on the thread pool, because the
  render thread has no synchronization context.
- **Drawing is `ImmediateDrawingContext`**: bitmaps, lines, rectangles, ellipses and glyph runs, with immutable brushes
  and pens. `Brush(color, opacity)` caches them per scene, so drawing from a tween does not allocate a brush per frame.
  `PushBlend(context, blend)` combines what is drawn with what is under it, and `FillDots` and
  `StrokeLines` draw thousands of dots or hundreds of lines at once. There is no path or geometry drawing beyond `StrokeLines`:
  Presto's own render seam is internal, so if you need paths, lease the Skia canvas yourself through Avalonia's `ISkiaSharpApiLeaseFeature`.
- **The scene's `Engine` is its own.** It starts from a copy of `Presto.Defaults`, and after that `Presto.Engine`'s
  speed, fps and pause state do not apply to it.

Light adds up, and `PushBlend` draws it that way. Here a beam brightens the controls beneath the canvas as well as the scene:

```csharp
protected override void OnRender(ImmediateDrawingContext context, Size size)
{
    using (PushBlend(context, Blend.Add))                                 // or Screen, Multiply
        context.DrawLine(new ImmutablePen(Brush(Colors.DeepSkyBlue, _beam.Opacity), 6), _origin, _impact);
}
```

What is drawn inside one push is blended as a single layer, so for two beams to add up where they cross, give each its own
push. On a renderer that cannot blend, it draws as usual.

For many dots or lines, keep them in arrays and hand the scene spans of them. A `ScenePoint` carries its own width and opacity,
which run evenly to the next point, so one line can taper to nothing. Here a comet's tail does, over a field of stars:

```csharp
public sealed class CometScene : CompositorScene
{
    private readonly SceneDot[] _stars = new SceneDot[2000];
    private readonly ScenePoint[] _tail = new ScenePoint[48];
    private readonly SceneLine[] _lines = [new(Start: 0, Count: 48, Colors.DeepSkyBlue)];

    protected override void OnAttached() => Presto.CreateTimer(new());                // redraws every frame

    protected override void OnRender(ImmediateDrawingContext context, Size size)
    {
        for (var i = 0; i < _stars.Length; i++)
        {
            var place = new Point(i * Math.Sqrt(2) % 1 * size.Width, i * i * Math.Sqrt(3) % 1 * size.Height);
            _stars[i] = new(place, Radius: 1, Colors.White, Opacity: 0.5 + 0.5 * Math.Sin(Now / 400 + i));
        }
        for (var i = 0; i < _tail.Length; i++)
        {
            var angle = Now / 600 - i * 0.03;                             // the head is point 0
            var left = 1 - i / 47d;                                       // 1 at the head, 0 at the end of the tail
            _tail[i] = new(new Point(size.Width / 2 + Math.Cos(angle) * 80, size.Height / 2 + Math.Sin(angle) * 80), Width: 6 * left, Opacity: left);
        }
        FillDots(context, _stars);
        StrokeLines(context, _tail, _lines, Blend.Add);
    }
}
```

Each call draws its whole span in one batch and allocates next to nothing once warm, however many dots or lines there are. Each
item blends with the ones before it as well as with what is beneath. Where the renderer cannot blend, both draw one item at a
time as `Normal`, a line in segments of one width and opacity, and the scene's `SupportsBlending` turns false once something
with another blend has drawn.

`ParticleScene` is a ready-made scene of emitted particles: `canvas.Emit(emitterParams, origin)`, called on the UI thread,
starts a core `ParticleSystem` drawn as a `ParticleShape` (rect, rounded rect, circle, glow, streak, glyph or bitmap), capped
at `MaxLive` particles, and returns a `ParticleEffect` to stop, pause, cancel or await it; see
[Particles in your own canvas](#particles-in-your-own-canvas). Code already on the render thread, such as an
`Invoke<ParticleScene>` callback, calls the scene's `Add(parameters, origin, finished)` instead, which returns the
`ParticleSystem` and runs `finished` on the UI thread once its last particle dies.

A scene only draws itself. To move an *existing* control on the render thread — through the composition visual Avalonia
already gives it — there is `AnimateOnCompositor`, the anime.js `waapi.animate` analog:

```csharp
var spin = icon.AnimateOnCompositor(b => b.Rotate(360).Duration(1200).Ease(Eases.None).Loop());
await busyWork;                 // the icon keeps turning even while this blocks the UI thread
spin.Revert();
```

It is a reduced model, not a second `Animate`. The animation is compiled up front into composition key frames, so:

- **What it animates:** `X`, `Y`, `Rotate`, `Scale`, `ScaleX`, `ScaleY`, `Opacity`, [`Scrim`](#effects) and brush properties
  of a control, and every member of an [`AnimatedText`](#animatedtext)'s pieces. Anything else throws: it is an
  `AvaloniaProperty` write, which stops with the UI thread.
- **`PreserveVelocity`** takes the speed from the compositor animation it interrupts, not from one on the UI thread, and
  `AnimatedText` pieces always start from rest.
- **What it leaves out:** per-frame callbacks, `Additive` composition and timelines.
- **Playback control** (`Pause`, `Resume`, `Play`, `Reverse`, `Alternate`, `Seek`, `Restart`, `Complete`, `Progress`,
  `Speed`) stops what is running and starts a freshly compiled animation from where the UI-side model stands, so the two
  are a frame apart until the next call.
- **Waiting:** a takeover, `Presto.Remove` or a revert cancels `ThenOrCancel`, where `Then` stays pending.
- **`ImmediateRender` false** leaves the control as it is until the delay ends, even while the UI thread is blocked. An
  earlier compositor animation of the same property still stops at once, and start values are read when the animation is
  created. With it, a delay on a brush, on an `AnimatedText` piece or on a single property throws.

On WebAssembly the render thread is the UI thread; see [Platforms and status](#platforms-and-status).

A brush property is any `IBrush` property of the target (`Background`, `Foreground`, `BorderBrush`, `Fill`,
`Stroke`…), by key or by name, and its end value is what the UI thread takes: a color, a color string, a
`SolidColorBrush`, or a linear, radial or conic gradient brush.

```csharp
var recolor = swatch.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 2000, Ease = "linear" });
```

The run looks the same as on the UI thread, because the same brush codec reconciles the start and end brushes (stops,
color space, hue rule) and samples them, except for colors that never change; for the length of the run the property
holds a composition brush, and completion leaves an ordinary `SolidColorBrush` or gradient brush there.
`PrestoAvalonia.Get` on a brush property a compositor animation drives reads what is drawn, not the composition brush's
start values. `OpacityMask` stays on the UI thread, and with it `Loading.Shimmer` and the mask recipes (for a skeleton
that keeps moving, use `Recipes.Sheen` or [`Skeleton`](#skeletons)); image, visual and drawing brushes are rejected; and
`CompositorScene` drawing still takes only immutable brushes.

#### Choosing the thread

`Animate` with an `AnimationThread` picks the thread for params, a builder or a builder lambda, and returns a
`ThreadedAnimation` that says which one it got (`OnCompositor`) and exposes the live animation (`UIThread` or
`Compositor`). It controls either one the same way, with `Play`, `Pause`, `Resume`, `Restart`, `Reverse`, `Alternate`,
`Seek`, `Complete`, `Cancel`, `Revert`, `Then` and `ThenOrCancel`, and reads its `CurrentTime`, `Progress`, `Speed`, `Began`
and `Completed`; `Progress` and `Speed` can be set too:

| Mode | Runs on | When the animation doesn't fit |
|---|---|---|
| `AnimationThread.UIThread` | the UI thread's `Presto.Engine`, always | — |
| `AnimationThread.Compositor` | the render thread, as `AnimateOnCompositor` | throws `NotSupportedException` naming the property or setting |
| `AnimationThread.PreferCompositor` | the render thread when it fits | falls back to the UI thread silently |

```csharp
var spin = icon.Animate(Presto.Build().Rotate(360).Duration(1200).Loop(), AnimationThread.PreferCompositor);
if (!spin.OnCompositor) Log("spinner stops while the UI thread is busy");
bool fits = PrestoAvalonia.CanAnimateOnCompositor(builder, out var reason);   // reason: "Blur", "OnUpdate"…
```

An animation fits when every property is one of `X`, `Y`, `Rotate`, `Scale`, `ScaleX`, `ScaleY`, `Opacity` and `Scrim`, or a
brush property other than `OpacityMask` whose brushes the brush codec decodes (any member, on the pieces of an
[`AnimatedText`](#animatedtext)), and it sets none of `Keyframes`, `FrameRate`, `PlaybackEase`, `Composition`, `Modifier`,
`Id`, `Priority`, `OnBeforeUpdate`, `OnUpdate`, `OnLoop`, `OnPause` or `OnRender`, nor `ImmediateRender` false where the
compositor cannot wait, as above. `CanAnimateOnCompositor` answers without running
anything and names the first property or setting that fails. [Page transitions](#page-transitions) and a `LottieView`'s [`Playback`](#lottie) default to `PreferCompositor`.

From XAML, `PrestoAvalonia.Thread` picks the thread for the `Animate` triggers (`OnAttached`, `OnTapped`, `OnChanged`,
`OnCue`), the `Presence` arrivals (`Initial`, `Enter`, `Arrive`, `Reveal`), `Presence.Exit` with its held hides
(`Presence.HideMode="Hold"`), `AnimateExit`, and [`Motion` states](#state-motion). It is inherited, so it covers everything
under the element it is set on, up to a whole `Window`. It is read each time an animation plays; an element's states read
it when they are set and when the element attaches:

```xml
<Border presto:PrestoAvalonia.Thread="PreferCompositor" presto:Animate.OnAttached="{x:Static local:Splash.Pulse}" />
<ItemsControl presto:PrestoAvalonia.Thread="PreferCompositor" presto:Presence.Arrive="{x:Static local:Cards.Rise}" />
```

The pulse keeps moving, and rows keep arriving and leaving, while the UI thread loads content. The default is `UIThread`. Before
setting it on a whole window, know that on the render thread a control's `Opacity` and transform read their resting
values while the animation runs, and that a start with an overshooting ease or `X` and `Y` together costs several times a
UI-thread one. The text reveals and exits of a `TextBlock` and `Popover` closes stay on the UI thread, while those of an
[`AnimatedText`](#animatedtext) follow the property, except for the snapshots a leaving one exits through. What
`PreferCompositor` cannot carry plays on the UI thread; a Debug build of the bridge logs why to Avalonia's `Animations` log area, once per builder.

An element's `Motion` states share one thread. If one of them needs something the compositor cannot carry, such as the
shadow in `Recipes.Lift`, a keyframed brush (`Recipes.Recolor`), or `X` in one state and `Y` in another, they all stay on the
UI thread.

Two animations of one element that both move a transform, or both animate `Opacity`, `Scrim` or the same brush property, would come
apart on two threads. So under `PreferCompositor` an element's arrivals, held exits, triggers and states play on the UI thread
while they combine with one that has to play there: an entrance moves over without a jump when the pointer brings in a
`Recipes.Lift`. The states, and a loop such as `Recipes.Breathe`, return to the render thread afterwards. A `Glow`, which moves
nothing, leaves the entrance where it is.

Elements do not share a thread with their neighbors. A list row, or a layout move such as `Animate.Layout`, may play on another
thread than the row beside it, and they drift apart while the UI thread is blocked. `Thread="UIThread"` on the list or the panel
keeps it together.

The first compositor animation of a process costs 15 to 25 ms of one-off work on the UI thread. Pay it where nobody is
looking, such as behind a splash:

```csharp
PrestoAvalonia.WarmUpCompositor(window);   // any visual of the window; draws nothing
```

The same composition transform eases a control into its new place whenever layout moves it, as FLIP:

```csharp
PrestoAvalonia.AnimateLayout(card, duration: 300, ease: Eases.OutQuint);   // or card.AnimateLayout(300, Eases.OutQuint)
PrestoAvalonia.AnimateSharedElement(thumbnail, heroImage, duration: 400, ease: Eases.OutQuint);
```

Where the control was and where layout has just put it are measured on the UI thread, the move is inverted onto the
composition `Translation`, and the render thread eases that back to identity, so the move survives a blocked UI thread.
`LayoutAnimateMode.PositionAndSize` inverts a resize onto the composition scale as well, about the control's top left
corner, which scales its content with it. `LayoutAnimateMode.PositionAndSizeCorrected` counter-scales the control's
direct children on the render thread so they keep their size and alignment; what the control draws itself, corner
radius and shadow included, still scales, so a rounded surface wants [`Animate.ContentSize`](#content-size) instead. Layout itself is unchanged: `Bounds` is right in the same pass and only the
pixels lag behind, so a control is hit where layout put it while it is still drawn on the way there. `Revert()` takes it
off again. `await transition` (or `Then()`) waits for the move in flight; `ThenOrCancel()` waits for the same move but is
canceled when it is canceled, reverted, retargeted by another layout change or replaced, where `Then()` stays pending.

A shared element is measured where it is seen, scroll included, so a card in a scrolled list flies from the right place.
When the two views never exist at once, as with navigation driven by a view model, prepare the source under a key
before its view goes and start the target from that key when the next view is built, as the Community Toolkit's
connected animations do:

```csharp
PrestoAvalonia.PrepareSharedElement("photo", thumbnail);                        // leaving view
PrestoAvalonia.AnimateSharedElement("photo", heroImage, 500, Eases.OutQuint);   // arriving view; null if nothing prepared
```

A prepared entry keeps only the rectangle and lapses after three seconds. Every layout and shared-element call also
takes an `AnimationBuilder` for its motion: duration, delay, ease, and per-axis eases given as `.X(ease: …)`,
`.Y(ease: …)` or `.Scale(ease: …)`; easing X and Y differently curves the flight into an arc. Layout owns the values,
so giving X, Y or Scale a value, or setting anything else, throws.

```csharp
PrestoAvalonia.AnimateSharedElement("photo", heroImage, Presto.Build().Duration(600).Ease(Eases.OutQuint).Y(ease: Eases.InOutCubic));
```

During the flight a control is still drawn inside its own parents, so one flying into a clipped container, such as a
`ScrollViewer`, is clipped to it until it lands.

#### Layout animation from XAML

`Animate.Layout` keeps the same transition armed while the control is attached, and `Animate.ItemLayout` arms one on
every item container of a list. `{presto:Reflow}` is the [recipe](#recipes-from-xaml) made for them:

```xml
<Border presto:Animate.Layout="{presto:Reflow}" presto:Animate.LayoutMode="PositionAndSize" />

<ItemsControl ItemsSource="{Binding Rows}" presto:Animate.ItemLayout="{presto:Reflow 320}">
    <ItemsControl.ItemTemplate>
        <DataTemplate><Border presto:Presence.Enter="{presto:Fade}" presto:Presence.Exit="{presto:Blur}" /></DataTemplate>
    </ItemsControl.ItemTemplate>
</ItemsControl>

<Style Selector="StackPanel.accordion > Border">
    <Setter Property="presto:Animate.Layout" Value="{presto:Reflow}" />
    <Setter Property="presto:Animate.LayoutMode" Value="PositionAndSize" />
</Style>
```

Attaching records where the control is without easing its arrival, detaching reverts, and changing the builder or the
mode re-arms; `null` stops. `Animate.LayoutMode` set on the list applies to its containers. A container that is realized
or recycled lands in its slot at once instead of flying there from its old one, and a pass that only scrolls the list
eases nothing. A `Connected` flight or a code `AnimateLayout` call on the same control wins its move; the property takes
over again after a flight lands. The builder takes the same timing and eases as the code API and throws for anything
else.

Layout and `Presence` recipes drive the same composition `Translation` and `Scale`, so the container moves and the content
arrives: put the layout property on the container (or a wrapper) and `Presence` on its content, as the list above does.
An opacity-only or blur entrance can share the element.

#### Content size

`Animate.ContentSize` (or `PrestoAvalonia.AnimateContentSize(host, duration, ease)` / `host.AnimateContentSize(…)`)
eases a host's real layout size on the UI thread whenever its content changes size, as Compose's `animateContentSize`
does, and clips the content meanwhile. Nothing is scaled, so corner radius, shadow and text stay true, and the content is
laid out at its final size from the first frame, so text never rewraps. The host is laid out every frame, which suits a
panel rather than hundreds of rows.

```csharp
panel.AnimateContentSize(300, Eases.OutQuint);   // or presto:Animate.ContentSize="{presto:Reflow}" in XAML
panel.Child = nextView;                          // a view with presto:Presence.Enter and Exit swaps through a ghost
```

Swapping the host's `Content` or `Child` resizes it from the size drawn to the new content's while `Presence` ghosts the
old content out, clipped to the old box, and enters the new one (≈ `AnimatedContent` with `SizeTransform`). The host owns
its size: `Animate.Layout` on it eases only its moves, and its neighbors' layout moves land with the resize rather than
trailing it. The builder takes timing and an ease only. With a spring, a resize interrupted by another change keeps its
speed instead of starting again from rest. `ThenOrCancel()` waits for the resize in flight, and is canceled
when it is canceled, reverted, retargeted or replaced.

For a surface whose corners, color and shadow change with its size as well, use a [`MorphSurface`](#morph-surface).

#### Connected animations from XAML

With view-model navigation (a `ContentControl` or `TransitioningContentControl` swapping views through DataTemplates),
the prepare and start calls can move into markup, and neither view needs code:

```xml
<!-- Gallery item template -->
<Border Classes="photo" presto:Connected.Key="{Binding Id, StringFormat=photo-{0}}" />

<!-- Detail view -->
<Border Classes="photo hero"
        presto:Connected.Key="{Binding Id, StringFormat=photo-{0}}"
        presto:Connected.Motion="{presto:ArcFlight}" />
<StackPanel presto:Connected.Anchor="{Binding Id, StringFormat=photo-{0}}">…</StackPanel>
```

| Property | Type | Question | Where |
|---|---|---|---|
| `Key` | `string?` | Which element is the same thing in both views? | The matching element in both views |
| `Role` | `ConnectedRole` | Which way does it fly: `Both` (the default), only out (`Source`) or only in (`Destination`)? | A keyed element |
| `Motion` | `AnimationBuilder?` | How does this element arrive? | A keyed element (its flight), an anchored one (its entrance) or an `AnchorAround` container (its parts' entrance) |
| `MotionOut` | `AnimationBuilder?` | How does the flight out of this element move, when the arriving one sets no `Motion`? | A keyed element that leaves |
| `Anchor` | `string?` | Which keyed flight does this element arrive with, without flying itself? | Elements around the destination |
| `AnchorAround` | `string?` | Which keyed flight does everything in here arrive with, except what is flying? | A container around the destination |

An element arrives when it attaches to the visual tree or becomes effectively visible, and leaves when it detaches or is
hidden, itself or through an ancestor; `Anchor` and `AnchorAround` follow the same rule. An arriving keyed element flies
from another visible element with its key, or else from where the last one to leave was drawn, and otherwise shows
normally, as it does when it is hidden and shown again with no counterpart in between. A row that a virtualizing list
recycles while its item is still in the list neither leaves nor arrives, so scrolling back shows it at rest.

The arriving element's `Motion` wins, then the leaving element's `MotionOut`; the leaving element's `Motion` is never
used. With neither, flights use `Connected.DefaultMotion` (500 ms, `OutQuint`), and anchored entrances with no `Motion`
use `Connected.DefaultAnchorMotion` (rise 24 px and fade in over 400 ms, `OutQuart`, 150 ms delay); both are settable.
`{presto:ArcFlight}` (`Recipes.ArcFlight` in code) bends the flight into an arc: X and the size ease out over
`Tokens.Long` while Y eases in and out. `{presto:ArcFlight 620, Arc=inOutQuad}` sets the duration and Y's ease.

Under [reduced motion](#reduced-motion) the default flight lands at once and the default entrance is a short fade.
A `Motion` of your own needs its own `WhenReduced`, such as `.WhenReduced(b => b.Duration(0))` on a flight with no delay.
Entrances still play around a flight that reduced motion made instant.

So a list can stay in the tree under the view that covers it, and rows fly out and back while it keeps its scroll offset,
selection and realized rows:

```xml
<Panel>
    <ListBox ItemsSource="{Binding Photos}" SelectedItem="{Binding Selected}" IsVisible="{Binding !IsReading}">
        <ListBox.Styles>
            <Style Selector="ListBoxItem"><Setter Property="ClipToBounds" Value="False" /></Style>
        </ListBox.Styles>
        <ListBox.ItemTemplate>
            <DataTemplate x:DataType="local:Photo">
                <Border Classes="photo" presto:Connected.Key="{Binding Id, StringFormat=photo-{0}}" />
            </DataTemplate>
        </ListBox.ItemTemplate>
    </ListBox>
    <Border Classes="photo hero" IsVisible="{Binding IsReading}"
            presto:Connected.Key="{Binding Selected.Id, StringFormat=photo-{0}}" />
</Panel>
```

Themes clip a `ListBoxItem`, which would hide a flight into a row until it is inside it. Set `Selected` before
`IsReading`: a key that changes on a visible element does not fly it.

For the same reason nothing flies between two messages shown in one `ContentControl`: it reuses its view for content of
the same type, so only the keys change. Use a host that builds a new view each time, such as a
`TransitioningContentControl` with `PageTransition="{x:Null}"`.

A splash, a login or an onboarding screen hands over once. Give its element the `Source` role and the app's the
`Destination` role, and the app's view shows at rest whenever it is rebuilt later:

```xml
<!-- The intro -->
<Panel presto:Connected.Key="ring" presto:Connected.Role="Source"
       presto:Connected.MotionOut="{x:Static local:Motions.IntroFlight}" />

<!-- The app -->
<Grid presto:Connected.AnchorAround="ring" presto:Connected.Motion="{x:Static local:Motions.HandoffFade}">
    <local:TitleBar />
    <Panel presto:Connected.Key="ring" presto:Connected.Role="Destination" />
    <local:Controls />
</Grid>
```

`AnchorAround` animates the largest pieces of the container that hold no flying element, since fading an ancestor would
fade the flight with it: here the title bar and the controls, or the title bar's own parts if a wordmark in it flies under
another key. Parts that are not visible are left out. The rest are one animation in visual-tree order, so a
`Presto.Stagger` delay in `Motion` cascades them, and it replaces a `Presence` arrival or an `Anchor` entrance of their
own. The container enters once each time it arrives, being shown again included: with no flight on its key it shows
normally, and swapping a view inside it later does not replay it. A flight that did not move, or one that is instant in
full motion, plays nothing around it.

### Lifecycle animations

`Presence` classifies every arrival and departure of an element once, by one rule, and plays the builder for that moment:

| Moment | When | Property |
|---|---|---|
| **Initial** | the element appears with its view: the window's first show, a page navigated in, the rows a list starts with, a view shown again | `Presence.Initial` |
| **Enter** | it arrives on its own into a view that has loaded: an item added, content swapped in, a child added to a panel | `Presence.Enter` |
| **Reveal** | it is scrolled into view, as a row of a virtualizing list or anywhere else under a `ScrollViewer` | `Presence.Reveal` |
| **Exit** | it leaves on its own while its loaded parent stays: an item removed, content swapped out | `Presence.Exit` |
| *Unload* | it leaves with its view, such as a page navigated away | nothing plays |

`Presence.Arrive` plays on every classified arrival, Initial and Enter alike, and a set `Initial` or `Enter` wins for its
own moment. So "rise on page load, slide when added" is `Arrive` plus one override:

```xml
<DataTemplate x:DataType="local:Task">
    <Border Classes="task"
            presto:Presence.Arrive="{x:Static local:Motions.RiseIn}"
            presto:Presence.Enter="{x:Static local:Motions.SlideIn}"
            presto:Presence.Exit="{x:Static local:Motions.SlideOut}">…</Border>
</DataTemplate>
```

The rule: an arriving element's ancestors are walked up past the new wrappers around it, such as its item container,
and stop at the first panel or other host. What an item container's template holds, panels included, never stops the walk. A loaded host (`Control.IsLoaded`) means the element entered on its own; a host
still in its first layout means it came with its view. A departure exits only when every visual between the element and
the root of what was removed wraps only it, and the parent it leaves has loaded. Inside a list the list itself decides: a row
enters only when its item was just added and exits only when it was just removed, so a virtualizing `ListBox` can scroll
without rows animating as it realizes and recycles them.

Elements arriving in one pass under one panel form a batch, and each one's position in it is the index its function
values and staggers see, so `RiseIn = Presto.Build()….Delay(Presto.Stagger(60))` ripples a list in with no code.
The list can also come in from its center or its end, or over a grid or a range: a stagger whose values depend on the
whole batch (`Center`, `Last`, `Random`, an element or a point, `Grid`, `AutoGrid`, `Reversed`, `Ease`, a range) is worked
out once the layout pass has brought in every element, before anything is drawn. Until then the elements stand at their
start values. A function value that reads the total is not waited for and sees only the arrivals so far.

```xml
<Border presto:Presence.Arrive="{presto:Fade Stagger=30, StaggerFrom=Center}">…</Border>
```

A builder set on an element that has already loaded plays nothing until its next arrival or show. One set after the
attach but before the element has loaded counts as set at the attach, so the `Enter` that a `ContainerQuery`'s setter
gives a new row plays, in its pass's batch.

`Presence.Reveal` plays when an element is scrolled into view. It never plays on Initial, Enter or a recycle, and `Arrive`
does not cover it. Under a `ScrollViewer` with no virtualizing list between them, the element is held hidden until its top
reaches the bottom of the viewport, or until the `Presence.RevealThreshold` you set (`"bottom-=120 top"`, as
[`OnScroll`](#onscroll)'s `Enter`). It reveals once, or each time with `RevealOnce` false.

In a virtualizing list it plays when the list realizes a row for an item it already had. By default a row reveals once
per item (`Presence.RevealOnce`, default `true`): the list remembers every item whose row has been shown, whether by
Initial, Enter or Reveal, so scrolling back up plays nothing. A realized row counts as shown only once a layout pass
ends with it in the viewport, so rows inserted above a scrolled list reveal a scroll step at a time as the reader
scrolls back up to them. The list forgets an item that leaves `Items`, and a reset clears the memory; with `RevealOnce`
false every realization reveals. Rows realized in one layout pass form a batch like any other, so a stagger ripples them
in the scroll direction. A jump or fling that moves the list more than one viewport in a pass snaps instead: its rows
are marked seen and land at rest.

```xml
<DataTemplate x:DataType="local:Event">
    <Border Classes="event"
            presto:Presence.Initial="{presto:Fade Direction=Up, Stagger=60}"
            presto:Presence.Reveal="{presto:Fade Direction=Up, Distance=12, Stagger=30}">…</Border>
</DataTemplate>
```

A removed control is gone in the same frame, since an items container may be recycled at once and a panel child
re-added. So an exit plays on a *ghost*: a snapshot of the element, drawn where the element was and clipped as it was, in
the nearest overlay layer: the window's, or [one nested around the element](#motion-behind-an-overlay). The ghost is an `Image`,
so an exit animates the transform shorthands, the [effect](#effects) shorthands and `Opacity`. It keeps the element's
styles and resources, and a transform the shorthands held moves onto it; content that was animating inside the element
holds still. The snapshot is taken before the element's own entrance is reverted, so a row removed mid-entrance
leaves from where it was drawn. An element added back while its ghost is still exiting dismisses the ghost. Code that
removes a control itself can call `PrestoAvalonia.AnimateExit(control, builder)` first, in the same frame. It plays on the
control's [`PrestoAvalonia.Thread`](#choosing-the-thread) and returns a `ThreadedAnimation?`, `null` when the control is
not on screen.

Because a ghost leaves layout at once, an enter normally plays alongside the exit (`Presence.Mode`'s default `Sync`, which
is why there is no Motion-style `popLayout`). `Presence.Mode="Wait"` on a content host or list plays the exit first, like Motion's
`AnimatePresence mode="wait"`: what arrives under it stays at opacity 0, its entrance held back, until every exit in
flight there has ended. Content swapped again while held leaves unseen, with no ghost.

```xml
<ContentControl Content="{Binding Step}" presto:Presence.Mode="Wait" />

<DataTemplate x:DataType="local:Step">
    <Border presto:Presence.Enter="{presto:Slide Edge=Right, Distance=48}"
            presto:Presence.Exit="{presto:Slide Edge=Left, Distance=48}">…</Border>
</DataTemplate>
```

`Animate.OnAttached` is the unclassified "while attached" trigger for loops and timers; see [From XAML](#from-xaml).

#### Rows that come and go

A row that folds away while the others close the gap needs three parts, all in markup:

```xml
<ListBox ItemsSource="{Binding Messages}" presto:Animate.ItemLayout="{presto:Reflow}"
         presto:PrestoAvalonia.Thread="PreferCompositor">
    <ListBox.ItemTemplate>
        <DataTemplate x:DataType="local:MessageViewModel">
            <Border presto:Presence.Enter="{presto:Fold}"
                    presto:Presence.Exit="{presto:Fold Stagger=30, FromOrigin=True}"
                    presto:Presence.IsOrigin="{Binding IsLastPicked}">…</Border>
        </DataTemplate>
    </ListBox.ItemTemplate>
</ListBox>
```

- **`{presto:Fold}`** unfolds the row from its top edge, or another `Edge`, and folds it back as it leaves. It lasts as long
  as `{presto:Reflow}` with the same ease, and the row needs no `RenderTransformOrigin`.
- **[`Animate.ItemLayout`](#layout-animation-from-xaml)** eases the other rows, and the ones a virtualizing list realizes to
  fill the gap come in with their neighbors.
- **`Presence.IsOrigin`** marks where the batch starts for a recipe with `FromOrigin`, here the message picked last, so a bulk
  archive spreads from it both ways. It is read as each row leaves, so the command that removes the rows can clear it. With
  several marked the last in order is the origin, and with none the first row.

The reflow always plays on the render thread. `Thread="PreferCompositor"` puts the fold there too, which keeps the two exactly
in step; on the UI thread, the default, the fold can run up to 12 ms ahead.

A row can also go by a swipe. `Swipe.Leading` and `Swipe.Trailing` (in [the controls package](#the-controls-package))
hold the actions a horizontal drag reveals, and a release past half the row's width commits that side: it runs
`Swipe.LeadingCommand` or `TrailingCommand` with `CommandParameter` (or `Command`, given the `Edge`), and with
`Swipe.Dismiss` it slides the row out first, so a command that removes the item plays the row's `Presence.Exit` where
the swipe left it. A side commits only when its command can execute, or with `Dismiss` and no command at all, which
slides the row out and hides it. A side whose command cannot execute stops at its actions' width, and a full swipe on it
springs back instead of committing, with or without `Dismiss`.

#### Showing and hiding

An element's own `IsVisible` is a moment too: turned on it plays `Enter`, turned off it plays `Exit`, so a bound
`IsVisible` animates with no more code. `Presence.HideMode` says how it leaves. `Hold`, the default, keeps the element
in its slot until its exit has played on the element itself; shown again midway, the exit plays back from where it stands.
`Ghost` closes the slot at once and plays the exit on a snapshot.

Two switches bring in what is *inside* the element, its host. `Presence.EnterOnShow` replays the entrances of its content
each time it is shown, and `Presence.ExitOnHide` plays their exits when it is hidden, keeping it visible until the
last has ended:

```xml
<StackPanel IsVisible="{Binding IsMenuOpen}"
            presto:Presence.EnterOnShow="True" presto:Presence.ExitOnHide="True">
    <Button Content="Rename" presto:Presence.Enter="{presto:Fade Direction=Up, Stagger=30}"
            presto:Presence.Exit="{presto:Fade Direction=Down, Stagger=20}" />
    …
</StackPanel>
```

The exits play on the elements themselves, as one batch in the order they appear. `StaggerFrom=Last` in the exit's recipe
starts them at the last row: `{presto:Fade Direction=Down, Stagger=20, StaggerFrom=Last}`.

When the host has an `Exit` of its own, `Presence.HideOrder` times it: `AfterChildren` (the default) waits for the
content, `Together` starts with it, and with `BeforeChildren` the content waits for the host. Shown again before it has
hidden, the host and its content all play back together from where they stand, and no entrance replays.

Both switches also work in a flyout, a context menu, a `Popup`, a `Modal` and a `Sheet`. Set them, with `HideOrder`, on
the root of your own content, since the presenter around it belongs to the theme; a menu has no such root, so style its
`MenuFlyoutPresenter` or `ContextMenu`. The surface's own close, such as `Popover.Close` or the sheet's glide, is then
the host's exit. A `Modal` and a `Sheet` replay entrances with no switch.

```xml
<Flyout presto:Popover.Close="{presto:Popover}">
    <StackPanel presto:Presence.EnterOnShow="True" presto:Presence.ExitOnHide="True">…</StackPanel>
</Flyout>
```

Where the surface cannot stay open, its content leaves with it in one piece: a tooltip, a `Popup` closed by light dismiss
(one closed through `IsOpen` waits) and a host with `HideMode="Ghost"`. Under [reduced motion](#reduced-motion) a host
hidden through `IsVisible` plays each exit's reduced form, while popups, a modal's content and sheets close at once.

### Modals and sheets

`Modal` shows its content over a scrim, and `Sheet` slides its content out from an `Edge` (`Drawer` is a `Sheet` on the
left edge that a swipe in from that edge opens). Put either last in the panel it should cover, and bind `IsOpen`:

```xml
<Button Content="Delete" Command="{Binding AskToDelete}" presto:Modal.IsOrigin="True" />

<presto:Modal IsOpen="{Binding IsConfirmOpen}" BackdropBlur="10">…</presto:Modal>
<presto:Sheet IsOpen="{Binding IsDetailsOpen}" Detents="0,0.5,1">…</presto:Sheet>
```

A modal grows in a circle from the button that opened it when that button sets `Modal.IsOrigin`, or from the element given
to `Open(element)` in code, and shrinks back into it. A sheet is dragged between its `Detents`, closed at the first;
`DetentIndex` says which one it rests on. With `Presentation="Anchored"` it opens in a flyout at its `Anchor` instead, so a
style can turn one sheet into a popover on a wide window.

The user dismisses either with Escape, the system's back (both go to the visible overlay that opened last) or a tap on the scrim,
and a sheet with a drag too. The app can refuse:

```xml
<presto:Sheet IsOpen="{Binding IsDetailsOpen}" CanDismiss="{Binding !HasUnsavedChanges}" Refusal="{presto:Shake}">…</presto:Sheet>
```

- **`CanDismiss`** set false refuses every way the user has of closing it.
- **`Dismissing`** is raised while `CanDismiss` is true. Its `Reason` is `Escape`, `Back`, `Scrim` or, on a sheet, `Drag`,
  and setting `Cancel` refuses this one time.
- **`Refusal`** plays on the content each time a dismissal is refused. Nothing plays when it is unset.

Both raise `Closed` once per close, whoever closed them: a modal as it starts to close, a sheet once it has gone off screen
or, with a first detent above 0, come to rest on it. A sheet opened again before that raises nothing, so its `Closed` is the
place to remove it or clear what it showed.

Only the user can be refused: `IsOpen = false` and `Modal.Close()` always close and ask nothing. A refused Escape or back
is still handled, so it does not go on to the page or to an overlay underneath. A sheet that refuses still drags between
its open detents, and one dragged closed goes back to the nearest of them. Light dismiss of an anchored sheet's flyout
counts as `Scrim`.

While a modal is open, Tab stays inside it, and closing it gives focus back to the element that had it. As it opens, it
closes the flyouts, menus and other light-dismiss popups open on its window, which would draw above it. A sheet does
neither, since the page beside it can stay in use. A modal and a sheet each need a name for screen readers; see
[Accessibility](#accessibility).

As it opens, a modal focuses the first element in its content marked with `Modal.IsInitialFocus` that is enabled, visible
and focusable, or else the content's panel, so a reply box takes typing at once:

```xml
<TextBox Text="{Binding Draft}" presto:Modal.IsInitialFocus="True" />
```

When a popup the modal closed takes focus away as it closes, focus goes back to the element inside that last had it, or
else to the same initial focus.

Under [reduced motion](#reduced-motion) a modal's content shows and hides at once while its scrim still fades, a sheet
lands on its detent at once, and `Refusal` plays its reduced form: `{presto:Shake}` blinks the opacity.

#### Motion behind an overlay

Exit ghosts, the leaving letters of `MorphText` and the pieces of `MorphGlyphs` and `Shatter` draw in Avalonia's overlay
and adorner layers, above everything else in the nearest `VisualLayerManager`. The content of a `Sheet` or a `Modal` has one
of its own, so what plays in it moves, clips and closes with it. A page has only the window's, which is above the sheet and
the modal too. When a page can play one of these while an overlay in the same window is open, such as a countdown behind a
settings sheet, wrap the page and put the overlays after it:

```xml
<Panel>
    <VisualLayerManager x:Name="Pages" EnableOverlayLayer="True">
        <local:Pages />
    </VisualLayerManager>
    <presto:Sheet IsOpen="{Binding IsSettingsOpen}">…</presto:Sheet>
    <presto:Modal IsOpen="{Binding IsConfirmOpen}" Backdrop="{Binding #Pages}">…</presto:Modal>
</Panel>
```

A modal's `Backdrop` should be the wrapper, as here, so that the ghosts blur with the page. [Particle
recipes](#confetti-sparkles-and-bursts) stay on the window's overlay, above the sheet, unless given `into`. They end
when the control they came from is hidden or removed.

One limit comes from Avalonia:

- A flyout, menu flyout or drop-down opened inside the wrapper closes on a press outside it only if that press can reach the
  wrapper's layers. A clip above the wrapper, or a control drawn after it, keeps the press away and the popup stays open.
  The same goes for one opened in a sheet or a modal: a press outside a sheet's bounds does not close it.

### Morph surface

`MorphSurface` is a `ContentControl` that stays put and becomes its next content, as a phone's Dynamic Island does. Its size,
corners, background and shadow move on one spring while the old content blurs and fades out and the new one in. Give it a
template per state and change its `Content`:

```xml
<presto:MorphSurface Content="{Binding Activity}" HorizontalAlignment="Center" VerticalAlignment="Top"
                     CornerRadius="999" Background="Black" BoxShadow="0 8 24 0 #60000000">
    <presto:MorphSurface.DataTemplates>
        <DataTemplate DataType="local:Idle">
            <Border Width="120" Height="36" />
        </DataTemplate>
        <DataTemplate DataType="local:Call">
            <StackPanel Orientation="Horizontal" Spacing="12" Margin="16">
                <Border Width="44" Height="44" CornerRadius="22" Background="Orange" presto:MorphSurface.Key="picture" />
                <TextBlock Text="{Binding Name}" Foreground="White" VerticalAlignment="Center" />
            </StackPanel>
        </DataTemplate>
        <DataTemplate DataType="local:Player">
            <StackPanel Width="260" Spacing="12" Margin="20" presto:MorphSurface.SurfaceCornerRadius="32"
                        presto:MorphSurface.SurfaceBackground="#1C1C2E">
                <Border Width="80" Height="80" CornerRadius="14" HorizontalAlignment="Left" Background="Orange"
                        presto:MorphSurface.Key="picture" />
                <TextBlock Text="{Binding Title}" Foreground="White" />
            </StackPanel>
        </DataTemplate>
    </presto:MorphSurface.DataTemplates>
</presto:MorphSurface>
```

- **Looks.** `SurfaceCornerRadius`, `SurfaceBackground` and `SurfaceBoxShadow` on a content's root say what the surface becomes
  for it; without them it takes its own `CornerRadius`, `Background` and `BoxShadow`. Corners never pass half the shorter
  side, so any large radius is a pill, and a pill stays one all the way to the next.
- **Size.** It is real layout size, as with [`Animate.ContentSize`](#content-size), so neighbors make room, and both contents are
  laid out at their final size, so text never rewraps. The surface grows from its own alignment: a centered one opens
  evenly to both sides.
- **Shared pieces.** An element with the same `MorphSurface.Key` in both contents glides from one place and size to the other
  instead of fading. The arriving one is drawn, as a picture, so what moves in it holds still until it lands. Keys count
  within one surface.
- **Interruptions.** A change mid-morph goes on from the size, corners, colors and speed on screen, and so does a gliding piece.
- **Timing.** `Motion` replaces the shape's spring. It takes timing and an ease only, and the contents keep their own:

```csharp
surface.Motion = Presto.Build().Ease(Eases.Spring(bounce: .4, duration: 600));
```

A control used directly as `Content` keeps its parent until it has faded out, so set it as the content again if you like, but do
not put it elsewhere at once. The surface is laid out in every frame of a morph, so let it push its neighbors rather than
resize them. Under [reduced motion](#reduced-motion) the shape lands at once and the contents, keyed pieces included,
cross-fade.

### Controls and behaviors

Ready-made controls and attached behaviors. All but `Popover` and `Magnetic` are in
[the controls package](#the-controls-package). They follow [reduced motion](#reduced-motion). What they tell a
screen reader is under [Accessibility](#accessibility), and each one's spec has its full behavior.

| Control | What it is |
|---|---|
| `Pager`, `PagerIndicator` | A carousel of `Slides` that a drag throws and snaps, paged by keyboard, `SelectedIndex` or `GoTo`, with `Loop` and `AutoplayInterval`; its dots or progress bar. `Position` and `OffsetOf(slide)` are [motion values](#motion-values). |
| `ToastHost` | A stack of up to `MaxCount` toasts. `Show(content, duration)` adds one that dismisses itself; hover or focus holds it, and a swipe dismisses it. |
| `PullToRefresh` | Pulls its content down from the top and holds it while the `Refresh` task runs. |
| `ProgressRing` | A ring of `Value` 0–1, whole or in `Segments`. With a `HoldDuration` it is a hold-to-confirm button that runs its `Command` when full. |
| `Flip` | A card that turns over from `Front` to `Back` while `IsFlipped` is set. |

| Attached to | Property | What it does |
|---|---|---|
| `Expander`, `TreeViewItem` | `Accordion.Enabled` | Eases the body open and closed and springs the chevron. `Accordion.Group` on a parent keeps one `Expander` open; `Accordion.Chevron`, in degrees, marks a chevron of your own. |
| `ListBox`, `TabStrip`, `TabControl`, `TreeView` | `Selection.Indicator` | One pill, or a bar with `IndicatorMode="Underline"`, that glides to each new selection. |
| `Flyout`, `ContextMenu`, `Popup`, `ToolTip` | `Popover.Open`, `Popover.Close` | Plays a builder as it opens and before it closes. `{presto:Popover}` grows it from its anchor. |
| `Button` | `SubmitButton.State` | Collapses to a spinner while `Busy`, then draws a check or a cross. `SubmitButton.Run(button, task)` sets the states from a task. |
| Any control | `Magnetic.Enabled` | Pulls it towards a pointer within `Radius` (48) by `Strength` (0.35). |

```xml
<presto:Pager x:Name="Photos" Loop="True" AutoplayInterval="4000">…</presto:Pager>
<presto:PagerIndicator Pager="{Binding #Photos}" />

<TabStrip presto:Selection.IndicatorMode="Underline">
    <presto:Selection.Indicator>
        <Template><Border Height="3" CornerRadius="1.5" Background="White" /></Template>
    </presto:Selection.Indicator>
</TabStrip>

<presto:ToastHost presto:Animate.Cue="{Binding Saved}" presto:Animate.DoOnCue="{presto:ShowToast Duration=3000}"
                  presto:Animate.ItemLayout="{presto:Reflow}">
    <presto:ToastHost.ItemTemplate>
        <DataTemplate>
            <Border presto:Presence.Arrive="{presto:Slide Edge=Bottom, Distance=24}"
                    presto:Presence.Exit="{presto:Fade Out=True}"><TextBlock Text="{Binding}" /></Border>
        </DataTemplate>
    </presto:ToastHost.ItemTemplate>
</presto:ToastHost>
```

A `ToastHost` owns its items, so setting `ItemsSource` throws, and its motion is the template's, as above.
`Pane.Toggle(column, content)` collapses a `Grid` column and brings back the width a splitter gave it, clipping the content
rather than reflowing it. Tab and screen readers skip the content while it is collapsed.

To filter a list with row motion, bind it to a `FilteredView<T>` over your `ObservableCollection<T>`. It raises one change
per row, so rows enter, leave and slide, where a reset would replace them all:

```csharp
Shown = new FilteredView<Product>(products, product => product.Category == Category);
// after Category changes:
Shown.Refresh();
```

### State motion

`Motion` gives an element states. While a state's condition holds, the properties its builder names go to its values;
when the condition stops holding, they go back. This is Framer Motion's `whileHover`/`whileTap`/`whileFocus` and variants,
keyed on Avalonia's own pseudo-classes and classes.

```xml
<Button Content="Save"
        presto:Motion.Hover="{x:Static local:Motions.Lift}"
        presto:Motion.Press="{x:Static local:Motions.Squish}"
        presto:Motion.Focus="{x:Static local:Motions.Ring}" />

<Border Classes="status" presto:Motion.State="{Binding Status}">
    <presto:Motion.States>
        <presto:MotionStates>
            <presto:MotionState When="Syncing" Motion="{x:Static local:Motions.Pulse}" />
            <presto:MotionState When="Failed" Motion="{x:Static local:Motions.Alarm}" Leave="{x:Static local:Motions.Calm}" />
            <presto:MotionState When=".selected:pointerover" Motion="{x:Static local:Motions.Raise}" />
        </presto:MotionStates>
    </presto:Motion.States>
</Border>
```

```csharp
public static readonly AnimationBuilder Lift = Presto.Build().Y(-4).Duration(220).Ease(Eases.OutQuart);
public static readonly AnimationBuilder Squish = Presto.Build().Scale(.95).Duration(120).Ease(Eases.OutQuad);
public static readonly AnimationBuilder Pulse = Presto.Build().Opacity(k => k.To(.35).To(1)).Duration(900).Loop();
public static readonly AnimationBuilder Calm = Presto.Build().Duration(900).Ease(Eases.OutQuad);   // timing only
```

| Property | Holds while |
|---|---|
| `Hover` | `:pointerover` |
| `Focus` | `:focus-visible`: keyboard focus only, so a click does not play it (`When=":focus"` plays on both) |
| `Press` | `:pressed`, which Presto synthesizes for every element, not only buttons: a left button, touch or pen press until release or capture loss, so a touch that turns into a scroll ends it |
| `States` | each `MotionState`'s `When` |
| `LocalStates` | each `MotionState`'s `When`, layered after `States` |
| `State` | *(not a state)* an `object?` whose `ToString()`, split on whitespace and commas, names the bare-name conditions that hold; an enum matches by name |

A `When` is ANDed tokens on the element itself: `:pseudo-class`, `.class`, and a leading bare name matched against
`Motion.State`, as in `:checked`, `.selected:pointerover` or `Failed:focus`. It is not a selector: descendant, child and
template parts throw `ArgumentException`. For anything a selector can express, set `Motion.State` from a style setter and
name that token in the state. Here hovering a card nudges its arrow; when the selector stops matching, the setter's value
goes away and the arrow returns:

```xml
<Style Selector="Path.arrow">
    <Setter Property="presto:Motion.States">
        <presto:MotionStates>
            <presto:MotionState When="hot" Motion="{x:Static local:Motions.Nudge}" />
        </presto:MotionStates>
    </Setter>
</Style>
<Style Selector="Border.card:pointerover Path.arrow">
    <Setter Property="presto:Motion.State" Value="hot" />
</Style>
```

`Motion.State` takes one value. To combine several, `{presto:StateTokens}` takes two to four bindings and yields the
union of their tokens. A `true` bool contributes its binding path's last member name, so `{Binding IsRunning}` matches
`When="IsRunning"`; `false` or `null` contributes nothing, and any other value splits as `State` does:

```xml
<Border presto:Motion.State="{presto:StateTokens {Binding Mode}, {Binding IsRunning}}">
    <presto:Motion.States>
        <presto:MotionStates>
            <presto:MotionState When="Break" Motion="{x:Static local:Motions.Cool}" />
            <presto:MotionState When="IsRunning" Motion="{x:Static local:Motions.Pulse}" />
        </presto:MotionStates>
    </presto:Motion.States>
</Border>
```

A local `Motion.States` replaces a style's. To add to it instead, set `Motion.LocalStates`; where both lists name a
property, the local one wins:

```xml
<ToggleButton Classes="tool">
    <presto:Motion.LocalStates>
        <presto:MotionStates>
            <presto:MotionState When=":checked" Motion="{x:Static local:Motions.Glow}" />
        </presto:MotionStates>
    </presto:Motion.LocalStates>
</ToggleButton>
```

States layer by declaration order: `Hover`, then `Focus`, then `Press`, then the `States` entries, then the
`LocalStates` entries, then states added from code, and a later state wins the properties it shares with an earlier
one. So press wins a shared `Scale` over hover, and letting go returns it to hover's value. A property no holding state names returns to rest: an
`AvaloniaProperty` to its base value (the style, binding or local value beneath the animation, read as it returns, so
one changed mid-hover is honored), a transform shorthand to its identity. When that return finishes, the animated
value is reverted, uncovering the equal value beneath. The return uses the leaving state's `Leave` builder if it has
one, otherwise the state's own timing; `Leave` takes only duration, delay and eases (`.Scale(ease: …)`), and a value
there throws. State values are absolute: a relative `"+=4"` or a `From` without a `To` throws, since a state re-enters.

Each transition plays one animation per state that gains or loses properties, with replace composition, so it takes
them over from where they stand: a hover during a `Presence.Enter` goes straight to the lift, and the entrance keeps
the rest. A state with a spring ease keeps the speed of what it interrupts, so a hover that turns into a press swings on
instead of stopping first; `.PreserveVelocity(false)` on its builder, and on its `Leave` if it has one, starts it from rest.
States that already hold when the element attaches are applied instantly, so a recycled row or a view shown
again arrives in its state instead of replaying it; detaching cancels and reverts every state animation. A
`MotionState` is immutable, so one `MotionStates` list can be shared through a style while each element keeps its own
runtime state. Nothing runs in design mode.

From code, `WhileHover`, `WhilePressed`, `WhileFocused` and `While(when, …)` add a state after the declared ones, taking
a builder or a lambda; disposing the handle removes it, and its properties return like those of any state that stops
holding:

```csharp
using var hover = card.WhileHover(b => b.Y(-4).Scale(1.02).Duration(180).Ease(Eases.OutQuad));
Motion.SetState(chip, SyncStatus.Failed);
```

In C#, an enclosing namespace's members beat types brought in by `using`, so an app namespace named `Motion`,
`Presence` or `Connected` (an app's `Motion/` folder, say) shadows the Presto type of that name. Alias it:
`using PrestoMotion = MonacoLabs.Presto.Motion;`.

`Motion.State` also reaches every visual descendant with states that does not set its own, so one value drives a whole
subtree, as Motion's variants do. The parent times those children: `Motion.StaggerChildren` starts each one that many
milliseconds after the previous, in on-screen order (top to bottom, then left to right) from `Motion.StaggerFrom`, which
throws for a `StaggerFrom.Target` or `Point`, as the children are timed by order, not by distance;
`Motion.DelayChildren` shifts them all; and `Motion.Order` plays the parent's own animations `Together` with them,
`BeforeChildren` or `AfterChildren`. Clearing the state mid-stagger returns the started children from where they stand
and never starts the rest.

```xml
<Style Selector="Border.item">
    <Setter Property="Opacity" Value="0" />
    <Setter Property="presto:Motion.States">
        <presto:MotionStates>
            <presto:MotionState When="Open" Motion="{x:Static local:Motions.SlideIn}" />
        </presto:MotionStates>
    </Setter>
</Style>

<Border Classes="menu" Opacity="0" presto:Motion.State="{Binding MenuState}"
        presto:Motion.StaggerChildren="40" presto:Motion.DelayChildren="60" presto:Motion.Order="BeforeChildren">
    <presto:Motion.States>
        <presto:MotionStates>
            <presto:MotionState When="Open" Motion="{x:Static local:Motions.Unfold}" />
        </presto:MotionStates>
    </presto:Motion.States>
    <StackPanel>
        <Border Classes="item"><TextBlock Text="New file" /></Border>
        <Border Classes="item"><TextBlock Text="Share" /></Border>
    </StackPanel>
</Border>
```

States play on the thread [`PrestoAvalonia.Thread`](#choosing-the-thread) asks for, which is the UI thread unless you set
it. On either thread, a state that loops forever pauses while its element is hidden.

One-shot triggers are not states and stay on `Animate`. `Animate.OnTapped` plays its builder on each tap, restarting
it; `Animate.OnChanged` plays each time `Animate.Watch` changes, but not for its first value. Both revert when the
animation completes or the element detaches:

```xml
<Button presto:Motion.Press="{x:Static local:Motions.PressIn}"
        presto:Animate.OnTapped="{x:Static local:Motions.Pop}" />
<TextBlock Text="{Binding Count}"
           presto:Animate.Watch="{Binding Count}"
           presto:Animate.OnChanged="{x:Static local:Motions.Bump}" />
```

An element added to a live list skips its first value too. `Animate.WatchFrom` is the value an entering element is taken
to have changed from: when [`Presence`](#lifecycle-animations) would classify its arrival as an `Enter`, `OnChanged` plays
once if its first `Watch` value differs. The elements a view loads with, the rows a virtualizing list realizes as it
scrolls and every later attach still skip it. A string matches a value whose invariant-culture text is the same, ignoring
case, so `WatchFrom="False"` works for a `bool`, and `{x:Null}` is a baseline of null. Tempo's session dots pop when a
session past a task's estimate adds one already filled, while those shown with the list do not:

```xml
<Ellipse presto:Animate.Watch="{Binding IsFilled}" presto:Animate.WatchFrom="False"
         presto:Animate.OnChanged="{x:Static local:Motions.Pop}" />
```

### Effects

Blur, backdrop blur, drop shadow, 3D rotation and clip or mask reveals are shorthands, like the transform ones. They
are written at `Animation` priority and changed in place every frame, so nothing is allocated per frame, and `Revert()`
uncovers the control's own `Effect`, `BackdropEffect`, `Clip`, `OpacityMask` or `RenderTransform`.

```csharp
card.Animate(b => b.Shadow(0, 12, 24, Color.Parse("#66000000")).Duration(300).Ease(Eases.OutQuad));
title.Animate(b => b.Blur(from: 12, to: 0).Opacity(from: 0, to: 1).Duration(500));
glassCard.Animate(b => b.BackdropBlur(18).Duration(400));
list.Animate(b => b.Scrim(0.4).Duration(300));   // dims what sits behind a focused card
tile.Animate(b => b.RotateY(180).Perspective(600).Duration(700).Ease(Eases.InOutQuart));
photo.Animate(b => b.ClipCircle(from: 0, to: 1).ClipCircleCenter(new RelativePoint(0.2, 0.3, RelativeUnit.Relative)).Duration(600));

photo.Animate(b => b.ClipInset(from: "50%", to: "0%").Duration(900).Ease(Eases.OutQuart));
photo.Animate(b => b.MaskSweep(from: 0, to: 1).MaskSweepAngle(90).Duration(1100));
```

| Shorthand | Drives | Values |
|---|---|---|
| `Blur` | `BlurEffect.Radius` | DIPs |
| `BackdropBlur` | the `BlurEffect` on `Visual.BackdropEffect`, which filters what is drawn behind the visual | DIPs |
| `Scrim` | the opacity of a black overlay drawn above the visual's content, inside its bounds | 0–1 |
| `ShadowX`, `ShadowY`, `ShadowBlur` | `DropShadowEffect.OffsetX` / `OffsetY` / `BlurRadius` | DIPs |
| `ShadowColor` | `DropShadowEffect.Color` | color string, `Color` |
| `ShadowOpacity` | `DropShadowEffect.Opacity` | 0–1 |
| `RotateX`, `RotateY` | `Rotate3DTransform.AngleX` / `AngleY` | degrees (`turn` / `rad` accepted, as `Rotate`) |
| `Perspective` | `Rotate3DTransform.Depth` | DIPs; 0 is no perspective |
| `ClipInset` | `Visual.Clip` rectangle | left, top, right, bottom in `Thickness` order (`"10%"`, `"0 20"`, `"0 0 100% 0"`, a `Thickness`), each in DIPs or `%` of the bounds |
| `ClipCircle` | `Visual.Clip` ellipse | radius fraction, 1 reaching the corner farthest from the center |
| `ClipCircleCenter` | the circle's center | `RelativePoint`, default 50%, 50% |
| `MaskSweep` | `Visual.OpacityMask` gradient | progress, 0 hidden to 1 shown |
| `MaskSweepAngle` | the sweep's direction | degrees, 0 sweeping left to right (`turn` / `rad` accepted) |
| `MaskSweepFeather` | the soft edge's width | fraction of the sweep, default 0.2 |

Each has the usual four builder overloads (bare, tween settings, `FunctionValue`, keyframes), plus `ShadowColor(Color)`,
`ClipInset(Thickness)`, `ClipCircleCenter(RelativePoint)` and `Shadow(x, y, blur, color)`, which sets the four shadow
shorthands at once. A user effect of the same kind supplies a shadow's or blur's starting values; without one a shadow
starts black, opaque, unblurred and at no offset, so animating `ShadowBlur` alone shows it.

- **One effect per visual.** Avalonia has no effect group, so animating a blur and a shadow on one visual at once throws
  `InvalidOperationException` from the `Animate` or `Set` call; one after the other switches the kind. Put the blur on
  an inner element of a shadowed card, and on a `Border` prefer `BoxShadow`, which is cheaper and not exclusive. A
  visual likewise holds one clip, so `ClipInset` and `ClipCircle` together throw too.
- **Removed at rest.** Any effect costs an offscreen pass, so a blur of 0, or a shadow whose `ShadowOpacity` ended at
  0, is removed rather than left installed. A reveal that ends fully visible (every inset 0, a radius of 1, a sweep at
  1) removes its clip or mask the same way.
- **Backdrop blur is its own shorthand.** `BackdropBlur` frosts whatever is drawn behind the visual (Avalonia 12.2's
  `BackdropEffect`), so a translucent card over moving content reads as glass, while `Blur` re-renders the visual itself.
  It never conflicts with the other shorthands, starts from the control's own backdrop blur, and is removed at radius 0.
  Only Avalonia.Skia draws it (headless drawing does not), and over a backdrop that moves every frame it costs a
  re-filter of the visual's area each frame (see [Platforms and status](#platforms-and-status)). `Modal.BackdropBlur`
  uses it to blur whatever lies behind the scrim. For a panel that also bends what is behind it, use [`Glass`](#glass).
- **A scrim dims without `Opacity`.** `Opacity` shows whatever is behind the visual through it, so a page dimmed that
  way gets lighter on a light theme; `Scrim` looks the same on any backdrop. Its overlay fills the rectangle of the
  visual's bounds and follows its size, starts from the opacity it is drawn at, never conflicts with the other
  shorthands, and is taken away at 0 and by `Revert()`. It sits in the visual's composition child-visual slot. On a
  visual whose slot is taken (a `CompositorCanvas`, an `AnimatedText`, one with a [`Ripple`](#ripple) or a child visual
  of your own) a `Scrim` writes nothing and does not throw, and Avalonia's `Animations` log area gets one warning for
  that visual.
- **UI thread only, except `Scrim`.** The composition layer has no counterpart for the others, so `AnimateOnCompositor`
  throws `NotSupportedException` for them. A `Scrim` also plays on the [render thread](#render-thread), on the same
  overlay.

#### Image filters

CSS color filters are properties of `PrestoImageBase`, an `Image`-like control (`Source`, `Stretch`,
`StretchDirection`) whose `Render` subclasses can override. `FilteredImage` is its plain form, and `SpriteSheet` and
`ImageSequence` derive from it too, so frames are filtered the same way. A subclass that overrides `Render` can draw
any image, or several cells of one, through the protected `DrawImage(context, image, sourceRect)`, which applies the
filters and places the cell by `Stretch` within the control. The filters are ordinary styled properties, so
they animate, bind, style and revert like any other; each has a typed builder method with the usual four overloads, and
the colors also take a `Color`.

```xml
<presto:FilteredImage Source="/Assets/Photos/port-blanc.jpg" Grayscale="1" Stretch="UniformToFill" />
```

```csharp
Motion.SetHover(photo, Recipes.Colorize());       // to full color while hovered, back to grayscale after
photo.Animate(b => b.Sepia(from: 0.8).Brightness(from: 1.6).Duration(900));
photo.Animate(b => b.HueRotate(360).Duration(4000).Loop());
photo.Animate(b => b.Duotone(1).DuotoneShadow(Colors.Navy).DuotoneHighlight(Colors.Gold));
```

| Property | Identity | Range | CSS |
|---|---|---|---|
| `Brightness` | 1 | 0 (black) and up | `brightness()` |
| `Contrast` | 1 | 0 (flat gray) and up | `contrast()` |
| `Saturate` | 1 | 0 (gray) and up; above 1 oversaturates | `saturate()` |
| `Grayscale` | 0 | 0–1 | `grayscale()` |
| `Sepia` | 0 | 0–1 | `sepia()` |
| `HueRotate` | 0 | degrees | `hue-rotate()` |
| `Invert` | 0 | 0–1 | `invert()` |
| `Tint`, with `TintColor` (white) | 0 | 0–1: maps luminance onto `TintColor`, black staying black | none |
| `Duotone`, with `DuotoneShadow` (black) and `DuotoneHighlight` (white) | 0 | 0–1: maps luminance from the shadow to the highlight color | none |

The filters compose into one color matrix in a fixed order, Brightness → Contrast → Saturate → Grayscale → Sepia →
HueRotate → Tint → Duotone → Invert, rather than CSS's per-declaration order, so each can animate on its own. With every
filter at its identity the image draws plain, with no offscreen layer. A source that is not a bitmap (a `DrawingImage`)
is rasterized once per size to be filtered, and a renderer without Skia draws the image unfiltered. Filters run on the
UI thread, not the compositor: `AnimateOnCompositor` throws `NotSupportedException` for them.

#### Pixel transitions

Three pixel effects sit beside the filters on `PrestoImageBase`, built from Skia's own noise, displacement and matrix
filters rather than shaders. They are styled properties with typed builder methods like the filters, so each can reveal
or hide a single image on its own:

| Property | Identity | Tuning | Effect |
|---|---|---|---|
| `Dissolve` | 0 | `DissolveScale` (noise size in DIPs, 24), `DissolveSoftness` (edge width, 0.1) | 0 to 1: the image breaks up into noise until it is gone |
| `Pixelate` | 1 | | block size in DIPs from the image's top-left, each block one sampled pixel |
| `Ripple` | 0 | `RippleScale` (noise size in DIPs, 32) | displacement in DIPs over noise; the image never draws past its own rect |

`Seed` (an `int`) picks the noise for both `Dissolve` and `Ripple`, so the same seed draws the same pattern every frame
and every run. The effects apply after the color filters, in the order Ripple → Pixelate → Dissolve, so the dissolve
mask is never rippled or pixelated; at identity the image still draws plain.

```xml
<presto:FilteredImage Source="/Assets/Photos/mongolia.jpg" Seed="7"
                      presto:Presence.Enter="{x:Static local:Motions.DissolveIn}" />
```

```csharp
public static readonly AnimationBuilder DissolveIn = Presto.Build().Dissolve(from: 1, to: 0).Duration(900).Ease(Eases.OutQuad);
photo.Animate(b => b.Pixelate(to: 32, ease: Eases.InQuad).Opacity(to: 0, delay: 300, duration: 400).Duration(700));
photo.Animate(b => b.Ripple(12).RippleScale(48).Duration(1200).Alternate().Loop());
```

`FilteredImage` also swaps its `Source` through a transition. Set `SourceTransition` and every `Source` change plays one
from the old image, including changes through a binding; without it a change snaps, as `Image` does. The XAML string
form is a kind and an optional duration in ms (`"Dissolve"`, `"Wipe 800"`); the element form takes the tuning. In code,
`TransitionTo` sets `Source` at once and returns the `Animation`, so it can be awaited, put in a timeline or reverted,
which snaps to the new source.

```xml
<presto:FilteredImage Source="{Binding Photo}" SourceTransition="Dissolve 600" />
<presto:FilteredImage Source="{Binding Photo}">
    <presto:FilteredImage.SourceTransition>
        <presto:ImageTransition Kind="Wipe" Angle="45" Feather="0.3" />
    </presto:FilteredImage.SourceTransition>
</presto:FilteredImage>
```

```csharp
await hero.TransitionTo(next, ImageTransitionKind.Dissolve);
hero.TransitionTo(next, ImageTransitionKind.Pixelate, b => b.Duration(900).Ease(Eases.InOutCubic));
hero.SourceTransition = new ImageTransition { Kind = ImageTransitionKind.Ripple, PeakRipple = 30, Builder = Presto.Build().Duration(1000) };
```

| `ImageTransitionKind` | What plays | Tuning on `ImageTransition` |
|---|---|---|
| `Crossfade` (default) | the old image fades out as the new one fades in | |
| `Dissolve` | the new image appears through seeded noise over the old one | the image's `Seed`, `DissolveScale`, `DissolveSoftness` |
| `Pixelate` | the old image breaks into blocks that grow to a peak mid-way, then shrink away on the new image | `PeakPixelate` (24) |
| `Ripple` | a crossfade under a displacement that peaks mid-way | `PeakRipple` (20), the image's `RippleScale` |
| `Wipe` | the new image is revealed behind a soft edge sweeping across the old one, as `MaskSweep` | `Angle` (0, left to right), `Feather` (0.2) |
| `Shader` | your own SkSL transition program mixes the two images (see below) | `Effect` (required), its uniforms |

**Shader transitions.** `Shader` plays a [program](#shaders) you write: a `ShaderProgram.Shader` that declares
`uniform shader from;`, `uniform shader to;` and `uniform float progress;`, set as `ImageTransition.Effect`. `from` is
the old image as the control drew it (or what was on screen, when it interrupts another transition), `to` is the new
one at its placement, both through the filters and a `ShaderEffect` that does not sample its source, and `progress`
runs from 0 to 1 on the timing, clamped. `p` and a declared `float2 size` are the control's bounds in DIPs.
`progress` is written into the draw's copy of the values, never into your effect, so its other uniforms (an angle, a
seed, a tint) are yours to set and animate. Without an `Effect`, or with one that does not declare `from` and `to`,
`TransitionTo` throws `ArgumentException` before `Source` changes, as setting `SourceTransition` does. `Shader` has no
XAML string form, since it needs a program, and `ImageTransition.Parse("Shader")` throws `FormatException`. Where the
renderer cannot draw the program, it plays as a `Crossfade` on the same timing.

```csharp
static readonly ShaderProgram RadialWipe = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/radial-wipe.sksl"));

hero.SourceTransition = new ImageTransition { Kind = ImageTransitionKind.Shader, Effect = new ShaderEffect(RadialWipe) };
await hero.TransitionTo(next, new ImageTransition
{
    Kind = ImageTransitionKind.Shader,
    Effect = new ShaderEffect(ShaderProgram.Shader("""
        uniform shader from; uniform shader to; uniform float2 size; uniform float progress;
        half4 main(float2 p) { return p.x < size.x * progress ? to.eval(p) : from.eval(p); }
        """)),
});
```

`Builder` gives the timing; without one a transition runs 600 ms on `Eases.InOutQuad`. The color filters apply to both
images, and each keeps its own `Stretch` placement. Changing `Source` while a transition is running starts the next one
from what is on screen: the current composite is captured and becomes the outgoing image, so nothing jumps. The
outgoing image is released when the transition completes or is reverted, and detaching mid-transition completes it.

A `Presence` exit cannot dissolve or pixelate an image: the exit ghost is a plain `Image` snapshot with none of these
properties. Play the effect on the live element, await it, then remove the element, as the Image effects page does.
`Presence.Enter` has no such limit, since the entrance plays on the element itself.

#### Distort

`Distort` draws its child, usually display text, through three animatable raster effects: `Turbulence` displaces it over
noise that `TurbulencePhase` makes flow, `Goo` fuses nearby shapes like metaballs, and `Glitch` splits the color channels and
shifts bands. All are in DIPs and 0 at rest. Under [reduced motion](#reduced-motion) they draw as 0.

```csharp
liquid.Animate(b => b.Property(Distort.TurbulenceProperty, from: 18, to: 0).Property(Distort.TurbulencePhaseProperty, 2).Duration(1200));
```

#### Shaders

Your own SkSL runs through two types in `MonacoLabs.Presto.Shaders`. A `ShaderProgram` is the program, and a
`ShaderEffect` is a program plus the values of its uniforms, which you set and animate by name. A program's kind is
fixed by its factory, and `ShaderProgram.Load(uri)` reads an `avares://` `.sksl` asset and takes the kind from the
signature of its `main`. `Sksl` is the program's text, `Asset` the `Uri` that `Load` read (null for a program built from
text), and `Children` the names of the images it samples, its `uniform shader` declarations.

An app that wants no runtime shaders can leave this section out: apart from what you write yourself, only
[`Glass`](#glass) runs an SkSL program. Everything else, blur, filters, `Distort` and `Shine` included, uses Skia's
built-in effects. The gallery tags every page and sample that needs one with "SkSL".

| Factory | `main` | What it does |
|---|---|---|
| `ShaderProgram.Shader` | `half4 main(float2 p)` | generates a color at each point; a host uses its alpha as a mask |
| `ShaderProgram.ColorFilter` | `half4 main(half4 c)` | maps each pixel's color, which arrives premultiplied |
| `ShaderProgram.Blender` | `half4 main(half4 src, half4 dst)` | combines two colors; no host takes one yet |

```csharp
using MonacoLabs.Presto.Shaders;

public static readonly ShaderProgram WarmCool = ShaderProgram.ColorFilter("""
    uniform float amount;
    half4 main(half4 c) { return half4(saturate(c.rgb + half3(0.18, 0.04, -0.18) * amount * c.a), c.a); }
    """);

var grade = new ShaderEffect(WarmCool);
photo.ShaderEffect = grade;                 // a FilteredImage; Distort.ShaderEffect works the same way
grade["amount"] = 0.5;
Presto.Build().Property("amount", from: -1.0, to: 1.0).Duration(1500).Alternate().Loop(1).Animate(grade);
```

The gallery's Shaders page (`--page shaders`) shows each host on a card beside the `.sksl` asset it loads, and its
Shader lab edits SkSL live, with a control for each uniform and a Copy as C# button.

- **Compiled when built.** The factory compiles the program at once, on any thread and before Avalonia is set up, so a
  `static readonly` field works. SkSL that Skia rejects throws `FormatException` carrying Skia's errors. Where the
  native Skia library cannot load, the program is built all the same: it keeps its declared uniforms and children, and
  draws nothing.
- **Checking support.** `ShaderSupport.IsAvailable` says, before anything is built, whether this process draws
  programs at all. `await ShaderSupport.ProbeAsync(topLevel)` reads the window's next frame and answers `Gpu`,
  `Software` (a CPU raster: every program draws, but each pixel costs CPU time) or `None`, so an app can keep a
  full-window effect off a software renderer. `ShaderSupport.CanDraw(program)` says whether the platform's renderer draws
  one program, and is false before Avalonia is set up. It has two limits: a GPU driver can still reject the program, and
  a host draws only a program whose children it binds. Each host still falls back on its own where it cannot draw.
- **Uniforms.** `Uniforms` lists what the program declares, in order: `float`, `float2` to `float4`, `int`, and a
  `layout(color)` `half4`/`float4` as `Color`. A new effect starts every uniform at 0. Set a number through the indexer
  or `Set(name, double)`, a `float2` through `Set(name, Point)` or `Set(name, Vector)`, a color through
  `Set(name, Color)` and any uniform through `Set(name, params ReadOnlySpan<float>)`. A name the program does not
  declare, or a value of the wrong size, throws `ArgumentException`.
- **Animated by name.** An effect is a target like any other: `float` and `int` uniforms animate as numbers (an `int`
  rounded), a `float2` as a `Point`, and a color as a `Color` (`["tint"] = TweenValue.Of(Colors.Blue)`). Each change
  raises `Changed` and redraws the host. `float3` and `float4` uniforms are set only.
- **Hosts.** `FilteredImage.ShaderEffect` and `Distort.ShaderEffect` apply the effect last, after every built-in filter
  and distortion. A `ColorFilter` maps the pixels; a `Shader` keeps them by its alpha. An effect over a `Blender`
  throws `ArgumentException` and leaves the property as it was. `p` is in DIPs from the top left of the drawn image (or
  of the `Distort`), and a `uniform float2 size;` the program declares is filled with that area's size, so
  `half4 main(float2 p) { return half4(step(size.x / 2, p.x)); }` keeps the right half. Where a drawing context has no
  Skia, a `FilteredImage` draws unfiltered. Under reduced motion a `Distort` drops its distortions but keeps its shader effect.
- **Source effects.** A `Shader` program that declares `uniform shader content;` reads its host's pixels at any point
  through `content.eval(p)`, in the same DIPs `main` receives, so lenses, swirls and ripples are one program. On a
  `FilteredImage`, `content` is the image after the built-in filters (a grade and a lens compose); on a `Distort`, it
  is the child's snapshot after turbulence, goo and glitch. The host fills the drawn area with the program instead of
  drawing the source. `ShaderEffect.TileMode` decides what sampling past the edge gives: `ShaderTileMode.Clamp`, the
  default, repeats the edge pixels, and `Decal` gives transparency. The source's pixels are copied once per bitmap and
  render scaling (about 13 ms for a 2 048 px photo on a desktop), so animating a uniform copies nothing.

```csharp
var lens = new ShaderEffect(ShaderProgram.Shader("""
    uniform shader content;
    uniform float2 center;
    uniform float zoom;
    half4 main(float2 p) {
        float d = length(p - center) / 80.0;
        return content.eval(d < 1.0 ? center + (p - center) * mix(zoom, 1.0, d * d) : p);
    }
    """)) { ["zoom"] = 0.5 };
photo.ShaderEffect = lens;
photo.PointerMoved += (_, e) => lens.Set("center", e.GetPosition(photo));
```

**Generated fills.** `ShaderCanvas` (`MonacoLabs.Presto.Controls`) is a control filled by a `Shader` program on the
render thread, through a compositor scene of its own, so its surface keeps moving while the UI thread is busy. This is
the gallery's noise field on the Shaders page:

```xml
<presto:ShaderCanvas x:Name="NoiseField" Height="200" Background="{x:Static showcase:Palette.AccentDeep}" />
```

```csharp
private static readonly ShaderProgram NoiseFieldProgram = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/noise-field.sksl"));

var noise = new ShaderEffect(NoiseFieldProgram);
noise.Set("deep", Palette.Background.Color);
noise.Set("mid", Palette.AccentDim.Color);
noise.Set("glow", Palette.Aqua.Color);
NoiseField.ShaderEffect = noise;

// On every attach: each one starts a new scene, so time restarts from 0 and the last attach's animations have ended.
NoiseField.Animate(b => b.Property("warp", from: .4, to: 2.4).Duration(5000).Ease(Eases.InOutSine).Loop().Alternate()
    .WhenReduced(still => still.Property("warp", 1.4).Duration(0).Loop(false)));
```

- **Built-in uniforms.** The canvas sets the ones the program declares before each draw: `uniform float2 size;` (its
  size in DIPs), `uniform float time;` (seconds since it attached, on the compositor clock, starting again from 0 every
  `TimeWrap` seconds, 3 600 by default) and `uniform float2 pointer;` (the pointer in its DIPs, or (-1, -1) while the
  pointer is outside it). The pointer is read on the top level, so controls laid over the canvas do not hide it.
- **Your uniforms.** Set them on the `ShaderEffect` on the UI thread. Whatever you set before a frame reaches the canvas
  on the next compositor frame, the latest value of each uniform. Reading the effect returns what you set, never a
  render-thread animated value. A UI-thread animation of the effect also reaches the canvas, but a frame late.
- **`Animate(builder)`** plays the builder on the render thread with the canvas's uniforms as its targets and returns a
  `ShaderAnimation`. Its `Pause`, `Resume`, `Seek` and `Cancel` reach the animation on the next compositor frame, and
  `Then()` (or `await`) gives the handle on the UI thread once it completes, staying pending after `Cancel`; `Then` takes
  an optional callback, as a timer's does. `ThenOrCancel()` is canceled instead, by `Cancel`, `Revert`, a detach or an
  effect swap. The reduced form is picked when you call it. Called before the canvas is shown, it starts once it is;
  detaching the canvas or swapping `ShaderEffect` ends it.
- **`ShaderAnimation.Revert`** ends the animation and puts the uniforms it wrote back to the values they had before it, on
  the next compositor frame, also after it completed or was canceled. The [scope](#scope) the animation was created in
  reverts it too.
- **`Follow(uniform, value)`** drives a `float` or `int` uniform from a `MotionValue`, and `Follow(uniform, x, y)` a
  `float2` from two. Each change is set on the effect, as a set from code is. Disposing the result stops it; detaching
  the canvas suspends it until the canvas is shown again.
- **`Blend`** (`Normal`, `Add`, `Screen`, `Multiply`) combines the fill with what is under the canvas.
- **Fallback.** Where the renderer cannot draw the program, or there is no `ShaderEffect`, the canvas fills itself with
  `Background`.
- **Reduced motion and hidden apps.** While `ReducedMotion` or `ReduceAll` is set on `Presto.Engine`, `time` stands at
  `ReducedTime` (0 by default) and resumes from there when both are cleared. Pick a still form for your own animations
  with `WhenReduced`, as above, and the canvas draws one still frame. While the app is hidden, `time` stops and resumes
  where it was.
- **Idle canvases.** A program that declares no `time`, with no animation running, asks for no frames and redraws only
  when a value changes.

A `CompositorScene` of your own fills with a program through the protected `FillShader(context, effect, rect, blend)`.
`p` is in DIPs from the rect's top left, and the scene sets and animates the effect from its own code on the render
thread. It returns false, having drawn nothing, where the renderer cannot draw the program or the program declares a
child, so the scene can draw its own fallback:

```csharp
protected override void OnRender(ImmediateDrawingContext context, Size size)
{
    if (!FillShader(context, _effect, new Rect(size), Blend.Screen)) context.DrawRectangle(_fallback, null, new Rect(size));
}
```

A program that is not a `Shader` throws `ArgumentException` from `ShaderCanvas.ShaderEffect` and from `FillShader`.

**Warm-up.** The first draw of a filter in a process builds GPU work on the render thread, and the first effect over a
program builds its member table. `UsePresto(configure)` pays both when the first window or view loads, behind whatever
it shows first:

```csharp
AppBuilder.Configure<App>()
    .UsePlatformDetect()
    .UsePresto(o => o.WarmUpFilters().WarmUpShaders(Grades.WarmCool).WarmUpCompositor());
```

`WarmUpFilters()` draws one unseen layer through each built-in filter the image controls and `Distort` use,
`WarmUpShaders(...)` one through each color filter and shader program that `CanDraw` is true for, and
`WarmUpCompositor()` does what `PrestoAvalonia.WarmUpCompositor` does. `WarmUpFilters()` removes most of the first
`Distort` frame's stall, and `WarmUpShaders()` the first `ShaderEffect`'s member-table build (measured in the distort
and shaders specs). The gallery's Desktop head turns this on with `--warm-up on`.

**Shader cache (experimental).** On Windows, Avalonia draws through ANGLE, which compiles every shader again at each
launch: 100 to 200 ms on the render thread for a page with a large one. `CacheShaders` keeps the compiled shaders in a
folder of your app's, so later launches load them:

```csharp
#pragma warning disable PRESTO001
var shaders = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyApp", "ShaderCache");
AppBuilder.Configure<App>()
    .UsePlatformDetect()
    .UsePresto(o => o.CacheShaders(shaders));
```

It covers all that Avalonia draws, not only Presto's shaders. The first launch is as slow as before, and so is the first
after a GPU driver update. With another renderer, or on another platform, it does nothing. It relies on Avalonia's internals and may
change or go away, hence the `PRESTO001` diagnostic. The gallery's Desktop head uses it; `--shader-cache off` turns it off.

#### Glass

`Glass` (in [the controls package](#the-controls-package)) is a decorator whose background is the live content behind it, bent through a rounded
slab with a beveled edge. The child is drawn on top, unbent, and not clipped to the corners. Put it over what it should show:

```xml
<Panel>
    <ListBox ItemsSource="{Binding Photos}" />
    <presto:Glass VerticalAlignment="Bottom" Margin="24" Padding="20" CornerRadius="28" Tint="#8C000000">
        <TextBlock Text="Now playing" Foreground="White" />
    </presto:Glass>
</Panel>
```

| Property | Default | What it sets |
|---|---|---|
| `CornerRadius` | 20 | the corners of the slab, each on its own |
| `Thickness` | 24 | how far the edge bends light, in DIPs |
| `Bevel` | 16 | how far in from the edge the slab curves, in DIPs; the rest is flat and bends nothing |
| `Dispersion` | 0.1 | the color fringe at the edge, 0–1 |
| `Frost` | 2 | the radius of the blur over the backdrop, in DIPs |
| `Tint` | `#30FFFFFF` | the color over the backdrop, at its own alpha |
| `Rim` | 0.7 | the strength of the light on the edge, 0–1 |
| `LightAngle` | 225 | where that light comes from, in degrees clockwise from the right; 225 is the top left |

Each animates like any other property, through the builder or by its name:

```csharp
panel.Animate(b => b.Property(Glass.FrostProperty, 12).Property(Glass.TintProperty, "#8C000000").Duration(400));
Presto.Animate(panel, new AnimationParams { ["Thickness"] = 40, ["LightAngle"] = 315, Duration = 600 });
```

In a `GlassGroup`, a decorator around any layout, panels that come close flow into one shape and part again as they move
away. `MergeDistance` (32) is the gap below which they begin to bulge toward each other; they touch at half of it.

```xml
<presto:GlassGroup MergeDistance="40" Padding="12">
    <StackPanel Orientation="Horizontal" Spacing="12">
        <presto:Glass x:Name="Back" Width="56" Height="56" CornerRadius="28" />
        <presto:Glass x:Name="Share" Width="56" Height="56" CornerRadius="28" Tint="#603080FF" />
    </StackPanel>
</presto:GlassGroup>
```

```csharp
Share.Animate(b => b.X(80).Duration(500).Ease(Eases.InOutCubic));   // lets go of Back
```

`ShaderEffect` replaces the built-in look with a [source effect](#shaders) of your own, in the same corners. Its `content`
is the backdrop, already blurred by `Frost`, and a declared `size` is the glass's size:

```csharp
Lens.ShaderEffect = new ShaderEffect(ShaderProgram.Shader("""
    uniform shader content;
    uniform float2 size;
    half4 main(float2 p) { return content.eval(size / 2 + (p - size / 2) * 0.6); }
    """));
```

- **It reads what is drawn beneath it.** The glass shows whatever its window has drawn before it, within its own bounds, and
  follows it as it changes or moves. Where two glasses overlap outside a group, the upper one bends what lies under it, the
  lower glass included, and nothing more is promised.
- **Opacity is fine, an effect or a mask is not.** Under `Opacity`, its own or an ancestor's, the glass still bends. An
  `Effect` or an `OpacityMask` on it or on an ancestor draws it into a layer that lacks the window behind, so it falls back.
- **Fallback.** There, and where shaders do not draw, the glass is a frosted panel: `Tint` over a blur of `Frost`, with no
  bend, fringe or rim. In a layer the blur shows only what that layer holds. Where a backdrop blur does not draw either,
  it is `Tint` alone.
- **Text needs a stronger tint.** The default is faint. White text stays legible over any backdrop from a black tint of
  about 55% (`#8C000000`), and black text from a white one of about 46%.
- **Groups have limits.** Eight panels merge; any past them, and a panel with a `ShaderEffect`, draw alone. Each panel keeps
  its look, blended where they join, but the group has one frost, their average. It draws the glass beneath its whole
  layout, so a `Background` on a panel inside it covers the glass, and cuts it off at its own bounds, which `Padding`
  widens. While a panel moves on the [render thread](#render-thread), its glass trails the child a little.
- **Cost.** Every change beneath a glass redraws all that lies under it and copies that area once, and `Frost` adds a
  blur. On Desktop, a panel without frost cost less than half of what `BackdropBlur` does, and an equally frosted one a
  little less (see [Platforms and status](#platforms-and-status)). A group copies, and blurs, its whole bounds, so put one around a
  toolbar, not a window.

### Recipes

`Recipes` is a catalog of everyday motion. Each recipe is a factory that returns a new `AnimationBuilder`, so chaining
on one never touches another caller's copy, and it goes wherever a builder goes: `Animate`, `Presence.*`, `Motion.*`,
`Animate.OnAttached`, and the render thread where the table's Compositor column allows: `AnimateOnCompositor` or
`AnimationThread.Compositor` throws for a "no", and `AnimationThread.PreferCompositor` plays it on the UI thread instead.

```csharp
card.Animate(Recipes.FadeUp());
Recipes.SlideIn(Edge.Left, stagger: true).Animate(panel.Children);
using var hover = card.WhileHover(Recipes.Lift());
badge.Animate(Recipes.Shake(intensity: 1.5));
var spinner = icon.Animate(Recipes.Spinner());     // loops until canceled
```

Every recipe also takes `duration`, `delay` and `ease`, defaulting to the [tokens](#motion-tokens), and all but the
interactions, `Dots` and those the table marks take `stagger: true`, which starts each element of a batch `Tokens.StaggerStep` ms after the one
before, from `delay`. The families are classes in `MonacoLabs.Presto.Prebuilt`; `Recipes` forwards to them,
so `using MonacoLabs.Presto;` is enough.

Recipes also stack on one timeline. The gallery's Stickers page is the example: a sticker falls in with `PopIn`, and
`Pulse`, `DrawIn` and `Shake` all start on the label where it lands.

Entrances state only where the element starts (`.Opacity(from: 0)`), so they land on its own resting values: a card at
`Opacity` 0.6 fades up to 0.6. Every entrance and exit fades as well as moving. Exits, attention, loops and interactions
use to-values; attention recipes end back at identity, and loops and loaders run until canceled.

| Family | Recipe | Own arguments | Compositor | Reduced form |
|---|---|---|---|---|
| `Entrances` | `Fade` | | yes | fade in over `Short` |
| | `FadeUp`, `FadeDown`, `FadeLeft`, `FadeRight` | `distance` | yes | 〃 |
| | `ScaleIn`, `PopIn` (overshoots) | `scale` | yes | 〃 |
| | `BlurIn` | `radius` | no | 〃 |
| | `SlideIn` | `edge`, `distance` (default 4 × `Distance`) | yes | 〃 |
| | `Fold`: unfolds from `edge`, which stays still whatever the `RenderTransformOrigin` | `edge` (`Top`) | yes | 〃 |
| | `Gather`: in from where `Scatter` with the same arguments sends it | `distance`, `spin`, `seed` | yes | 〃 |
| | `DepthIn`, for a layer of a `Parallax` scene: settles from its `Parallax.Depth` × `distance` lower and enlarged to `scale`, while the scene goes on moving it; an element at depth 0 only fades | `distance`, `scale` (1.1), both per unit of depth | no | 〃 |
| | `FlipIn` | `angle` (90°) | no | 〃 |
| | `Develop`, for an [image](#image-filters): settles from `Sepia` 0.8, `Brightness` 1.6 and a `BlurRadius` blur over `Long` | | no | 〃 |
| `Exits` | `FadeOut`, `FadeOutUp`, `FadeOutDown`, `FadeOutLeft`, `FadeOutRight`, `ScaleOut`, `PopOut`, `BlurOut`, `SlideOut`, `FlipOut` | as the entrance; `FlipOut`'s `angle` is −90° | all but `BlurOut` and `FlipOut` | fade out over `Short` |
| | `Scatter` (random offset within `distance`, spin within ±`spin`°, `Scale` 0.6), `Fall` (drops `distance`, drifts and spins) | `distance`, `spin`, `seed` | yes | 〃 |
| | `FoldOut`: folds into `edge` over `Medium`, in step with `Reflow` | `edge` (`Top`) | yes | 〃 |
| | `DepthOut`: back to where `DepthIn` with the same arguments starts | `distance`, `scale` | yes | 〃 |
| `Reveals` | `CircularReveal`: grows in a circle from a `RelativePoint` or from a control | `origin` or `from`; no `stagger` | no (clip) | fade in over `Short` |
| `Draws` | `DrawIn`, `DrawOut`, for a `Shape`'s stroke, such as `Draws.Check` | | no | lands at once |
| `Tints` | `Recolor`: a color property to `to`, mixed in the tokens' `ColorSpace` | `to` (required), `property` (`Background`), `space`, `hue` | yes, for a brush | unchanged |
| `Attention` | `Shake`, `Pulse`, `Wobble`, `Jelly`, `Heartbeat`, `Tada`, `Bounce` | `intensity` | yes | an Opacity blink, 1 → 0.6 → 1 over `Short` |
| | `FlashTint`, for an [image](#image-filters): `Tint` up to `intensity` and back | `color` (`DodgerBlue`), `intensity` | no (filter) | 〃 |
| `Loops` | `Float` | `distance` | yes | static: nothing moves |
| | `Spin` | | yes | 〃 |
| | `Breathe`, `Blink` | `intensity` | yes | 〃 |
| | `Wave` (each element bobs `step` ms after the one before; no `stagger`) | `distance`, `step` | yes | 〃 |
| | `KenBurns`, for a still image in a clipped frame: pans and zooms to 1.15 over 20 × `Long` and back, never showing an edge | `intensity` | no | 〃 |
| `Interactions` | `Lift` | `distance`, `intensity` | no (shadow) | the shadow alone |
| | `Grow` | `intensity` | yes | nothing |
| | `PressIn` | `intensity` | yes | Opacity to 0.8 |
| | `Glow` | `color` (`DodgerBlue`), `intensity` | no (shadow) | unchanged |
| | `Dim` | `intensity` | yes | unchanged |
| | `Colorize`, for an [image](#image-filters) at rest in grayscale: `Grayscale` 0, `Saturate` 1 | | no (filter) | unchanged |
| `Loading` | `Shimmer` (a `MaskSweep` skeleton) | | no (mask) | a slow Opacity pulse |
| | `Sheen`, for a solid [skeleton](#skeletons) bone: a band of light across its `Background` or `Fill` | `highlight` (its own color, lighter), `band` (2 × `Distance`), `angle` (20°) | yes | 〃 |
| | `Spinner` | | yes | 〃 |
| | `Dots` (staggers a panel's children itself) | `distance` | yes | 〃, still staggered |
| | `Indeterminate` | `distance`, the track width (required) | yes | 〃 |
| `Sprites` | `PlayFrames`, for a [`SpriteSheet` or `ImageSequence`](#sprite-sheets-and-image-sequences) | `fps` (24), `loop`, `reverse` | no | frame 0, still |
| `LottieRecipes` ([Lottie package](#lottie)) | `PlayLottie`, for a `LottieView` | `segment` (the whole composition), `loop`, `reverse`, `speed` (1) | no | the segment's end frame, still |
| `TextReveals` | `LineRise`, `LineMask`, `LineWipe`, `WordFade`, `WordBlur`, `CharCascade`, for a [text reveal](#text-reveals) | `lineStep` (3 × `StaggerStep`), `pieceStep`; no `stagger`. Each has an exit, such as `LineRiseOut` | no | whole block fades, no split |
| `Layouts` | `Reflow`, for [`Animate.Layout`](#layout-animation-from-xaml), `AnimateLayout` and [`Animate.ContentSize`](#content-size); `ArcFlight`, the same over `Long` with Y eased apart by `arc` (`InOutCubic`), for [connected flights](#connected-animations-from-xaml) | | layout only | an instant move |
| `Pages` ([`IPageTransition`](#page-transitions)) | `PageFade`, `PageFadeThrough` | none; of the shared ones a page recipe takes `duration` and `ease` only, no `delay` or `stagger` | yes | a crossfade over `Short` |
| | `PageSharedAxis` | `axis` (`X`, `Y`, `Z`), `distance` | yes | 〃 |
| | `PageSlide`, `PagePush` | `edge` | yes | 〃 |
| | `PageCover` | `edge` (`Bottom`) | yes | 〃 |
| | `PageBloom` | none, nor `duration` or `ease` | no (clip) | the incoming page fades in over `Short` |

The interactions are meant for [`Motion` states](#state-motion); they take no `stagger`, since a state belongs to one
element. `Scatter`, `Gather` and `Fall` draw their offsets at random; a `seed` gives each index the same offsets on
every play, which keeps a scrubbed timeline and a test repeatable:

```csharp
Recipes.Scatter(seed: 5).Animate(split.Chars);   // letters burst apart
Recipes.Fall(seed: 4).Animate(split.Chars);      // and drop away
Recipes.Wave(step: 60).Animate(split.Chars);     // or ripple until canceled
```

`Recipes.ThemeReveal(surface, change, from: button)` runs `change`, such as a theme switch, and reveals the new look over the
old one in a circle from the button.

#### Skeletons

`Skeleton.IsActive` (in [the controls package](#the-controls-package)) on a container sweeps one band of light across
every control below it marked `Skeleton.IsBone`:

```xml
<Style Selector="Border.bone">
    <Setter Property="Background" Value="#2a3140" />
    <Setter Property="CornerRadius" Value="6" />
    <Setter Property="HorizontalAlignment" Value="Left" />
    <Setter Property="presto:Skeleton.IsBone" Value="True" />
    <Setter Property="presto:Presence.Exit" Value="{presto:Fade Out=True}" />
</Style>

<Panel presto:PrestoAvalonia.Thread="PreferCompositor">
    <StackPanel IsVisible="{Binding IsLoading}" presto:Skeleton.IsActive="{Binding IsLoading}"
                presto:Presence.ExitOnHide="True">
        <Border Classes="bone" Width="48" Height="48" />
        <Border Classes="bone" Width="180" Height="14" />
    </StackPanel>
    <StackPanel IsVisible="{Binding !IsLoading}" presto:Presence.EnterOnShow="True">
        <Image Source="{Binding Avatar}" presto:Presence.Enter="{presto:Fade Direction=Up, Stagger=50}" />
        <TextBlock Text="{Binding Name}" presto:Presence.Enter="{presto:Fade Direction=Up, Stagger=50}" />
    </StackPanel>
</Panel>
```

One flag drives the swap: the bones stop sweeping and [fade out](#showing-and-hiding) as the content enters.

The sweep always runs on the [render thread](#render-thread), because the UI thread is busiest just as the response lands:
parsing it, building view models and laying out the content would freeze a UI-thread skeleton. The Browser is the
exception, as its render loop is the UI thread ([Platforms and status](#platforms-and-status)).

- A bone needs a solid `Background`, or `Fill` for a shape. Any other fill sweeps from gray and logs a warning.
- The band is each bone's own color, slightly lighter. `Skeleton.Highlight="#3d4760"` on the container sets it instead.
- Bones that arrive late, such as realized rows, join in phase, and so does everything after a resize. A bone belongs to
  the nearest active container above it.
- When bones scroll, put `IsActive` on the scrolled content rather than around the `ScrollViewer`, or the sweep is rebuilt
  every frame.
- Under [reduced motion](#reduced-motion) the bones pulse in opacity together, and they follow the flag as it changes.

`Recipes.Sheen` is the same sweep for a single element, sized to that element:

```csharp
bone.AnimateOnCompositor(Recipes.Sheen());   // once it is laid out; {presto:Sheen} on Animate.OnAttached follows its size
```

Use `Shimmer`, which runs on the UI thread, for content that is not a solid bone, such as text or an image.

#### Motion tokens

`Recipes.Tokens` is a `MotionTokens` record read on every call, so replacing it restyles later calls but not builders
already made. Entrances last `Medium` (`Develop` `Long`), exits (`FoldOut` `Medium`) and interactions `Short`, attention `Long`, and loops and loaders twice `Long` (`KenBurns` twenty times);
pops and flips use `EmphasizedEase`. A page crosses its whole host, so [page transitions](#page-transitions) have a
duration and an ease of their own: every page recipe lasts `PageDuration` on `PageEase`, except `PageFade` (`Short`,
linear), `PageBloom` (`Long`, `InOutQuart`) and the reduced forms (`Short` on `Ease`).

```csharp
Recipes.Tokens = MotionTokens.Expressive;
Recipes.Tokens = MotionTokens.Standard with { Distance = 32, StaggerStep = 40 };
Recipes.Tokens = new() { PageDuration = 300, PageEase = Eases.OutCubic };   // the rest is Standard's
```

| Preset | `Short` / `Medium` / `Long` | `Ease` / `EmphasizedEase` | `Distance` | `Scale` | `BlurRadius` | `StaggerStep` | `PageDuration` / `PageEase` |
|---|---|---|---|---|---|---|---|
| `Standard` (default) | 200 / 450 / 650 | `OutCubic` / `OutBack()` | 24 | 0.9 | 12 | 50 | 350 / `OutQuart` |
| `Expressive` | 450 / 900 / 1200 | `OutBack(2.2)` / `OutElastic(1, .5)` | 64 | 0.6 | 24 | 90 | 500 / `OutQuint` |
| `Reduced` | 120 / 150 / 200 | `None` / `None` | 0 | 1 | 0 | 0 | 150 / `None` |

No preset's `PageEase` overshoots, since an overshoot on full-size travel carries the page past its host and shows the
backdrop at its trailing edge.

The `Reduced` preset tones motion down by its numbers alone; it is not the [reduced-motion](#reduced-motion) flag.
Every preset also has `ColorSpace` `Oklab` and `Hue` `Shorter`, the space and hue arc to pass to `k.Color(...)` for
color states.

#### Recipes from XAML

Each markup extension provides a new builder per element from its recipe:

```xml
<Border presto:Presence.Initial="{presto:Fade Direction=Up, Stagger=60}"
        presto:Presence.Exit="{presto:Fade Direction=Up}"
        presto:Motion.Hover="{presto:Lift}"
        presto:Motion.Press="{presto:PressIn}" />

<Style Selector="Border.toast">
    <Setter Property="presto:Presence.Exit" Value="{presto:Slide Edge=Right, Out=True}" />
</Style>
```

| Extension | Recipe | Own properties | Exit form |
|---|---|---|---|
| `{presto:Fade}` | `Fade`, `FadeUp`… | `Direction` (`None`, `Up`, `Down`, `Left`, `Right`), `Distance` | `FadeOut`, `FadeOutUp`… |
| `{presto:Scale}` | `ScaleIn` | `From` | `ScaleOut` |
| `{presto:Pop}` | `PopIn` | `Scale` | `PopOut` |
| `{presto:Blur}` | `BlurIn` | `Radius` | `BlurOut` |
| `{presto:Slide}` | `SlideIn` | `Edge`, `Distance` | `SlideOut` |
| `{presto:Fold}` | `Fold` | `Edge` | `FoldOut` |
| `{presto:Depth}` | `DepthIn` | `Distance`, `Scale` | `DepthOut` |
| `{presto:Scatter}` | `Gather` | `Distance`, `Spin`, `Seed` | `Scatter` |
| `{presto:Popover}` | `PopoverIn`, for [`Popover.Open`](#controls-and-behaviors) | `Distance`, `Scale` | `PopoverOut` |
| `{presto:Recolor}` | `Recolor` | `To`, `Property`, `Space`, `Hue` | |
| `{presto:Shake}` | `Shake` | `Intensity` | |
| `{presto:Lift}`, `{presto:PressIn}`, `{presto:Glow}` | the same | `Intensity` | |
| `{presto:Shimmer}` | `Shimmer` | | |
| `{presto:Sheen}` | `Sheen` | `Highlight`, `Band`, `Angle` | |
| `{presto:PlayFrames}` | `PlayFrames` | `Fps`, `Loop`, `Reverse` | |
| `{presto:PlayLottie}` ([Lottie package](#lottie)) | `PlayLottie` | `Segment`, `Loop`, `Reverse`, `Speed` | |
| `{presto:LineRise}`, `{presto:LineMask}`, `{presto:LineWipe}`, `{presto:WordFade}`, `{presto:WordBlur}`, `{presto:CharCascade}` | the same | `LineStep`, `PieceStep` | |
| `{presto:Reflow}` | `Reflow` | `Duration` also positional: `{presto:Reflow 320}`; no `Stagger` | |
| `{presto:ArcFlight}` | `ArcFlight` | `Arc` (an ease string); `Duration` also positional: `{presto:ArcFlight 620}`; no `Stagger` | |
| `{presto:Reorder}` | `ReorderLift` | `Intensity` | |

All of them take `Duration`, `Delay`, `Ease` (a string such as `outBack`), `Stagger` (the step in ms) and `Out`. Set
on `Presence.Exit`, an extension with an exit form provides it, and one without throws. A style `Setter` is not the property it sets, so there
`Out=True` asks for the exit form; `Out=False` forces the entrance form anywhere. Arguments are separated by commas.

Beside `Stagger`, `StaggerFrom` says where it starts (`First`, `Center`, `Last`, `Random`, an index, or a position in the grid
such as `'1,1'`, its last corner), `Grid` the columns and rows it runs over, and `AutoGrid=True` measures the grid from the
layout as `PrestoAvalonia.Stagger` does. A value with a comma needs quotes. `FromOrigin=True`, in place of
`StaggerFrom`, starts at the element of the batch marked with [`Presence.IsOrigin`](#rows-that-come-and-go). Any of the four without
`Stagger`, or `FromOrigin` together with `StaggerFrom`, throws `InvalidOperationException`. Another element or a point cannot be
written here; build that [stagger](#stagger) in C#.

```xml
<Border presto:Presence.Exit="{presto:Scale From=.8, Stagger=25, StaggerFrom=Last, Grid='7,5'}" />
```

Set on a `TextBlock` or an [`AnimatedText`](#animatedtext), the text reveal extensions also set the `TextReveal.Pieces` (and
for `LineMask`, `Mask`) their recipe needs, unless the text sets them itself. From a style `Setter` they cannot reach the text, so set
`TextReveal.Pieces` there too.

#### Page transitions

`PrestoPageTransition` is an Avalonia `IPageTransition` (and `IProgressPageTransition`) for any host that takes one:
`TransitioningContentControl`, `Carousel`, `NavigationPage`, `TabControl`. The page recipes return one ready-made, each
shaped for one way two pages relate, so choose by the navigation:

| Navigation | Recipe | Motion |
|---|---|---|
| Peers with no order (top-level destinations) | `PageFadeThrough()` | The outgoing page fades out in the first 30%, then the incoming one fades in while it grows from 0.92. |
| Peers in an order (tabs, steps), parent to child on desktop | `PageSharedAxis(axis)` | Both pages move as one for the whole duration: `distance` DIPs (default `Distance`) along `X` or `Y`, or in scale along `Z`, the incoming one from `Scale`. The outgoing page is gone by 30% and the incoming one fades in from there. |
| Parent to child (list to detail) | `PagePush(edge)` | The incoming page slides over from `edge`; the covered page shifts a third of the way the other way under a scrim of 0.2. |
| A modal task (compose, settings) | `PageCover(edge)` | The incoming page slides over from `edge` (default `Bottom`); the covered page stays still under a scrim of 0.32. |
| A continuous strip (carousel, pager) | `PageSlide(edge)` | Both pages travel the full width or height of the host, the incoming one in from `edge`. |
| Pictures, or pages that share a layout | `PageFade()` | A linear crossfade over `Short`. |
| A brand moment | `PageBloom()` | Over `Long`, the incoming page grows in a circle from the last pointer press, or from its center after a key press, then the children of its first `Panel` rise in. |

```xml
<TransitioningContentControl Content="{Binding CurrentPage}" ClipToBounds="True"
                             IsTransitionReversed="{Binding IsBack}"
                             PageTransition="{presto:PagePush Edge=Right}" />

<NavigationPage PageTransition="{presto:PagePush}" ModalTransition="{presto:PageCover Duration=280, Ease=outQuint}" />
```

```csharp
host.PageTransition = Recipes.PageSharedAxis(PageAxis.X);
host.PageTransition = Recipes.PagePush(Edge.Right, duration: 280, ease: Eases.OutQuint);
```

Every recipe but `PageBloom` ends with `duration` and `ease`, which default to the page [tokens](#motion-tokens)
(`PageFade` to `Short`, linear), and they share these rules:

- **Going back is mirrored.** `PageSharedAxis`, `PageSlide`, `PagePush` and `PageCover` go back with the direction
  flipped and the eases, durations and staging kept, so no ease plays backwards and the page returned to still
  decelerates into place. The others play the same pair both ways.
- **Fades are staged** and linear, so two readable pages never lie over each other; travel and scale take the ease for
  the whole duration. `PageFade` alone overlaps its fades.
- **Depth is a scrim.** `PagePush` and `PageCover` darken the covered page with [`Scrim`](#effects), on the travel's
  ease. A `NavigationPage` hands its `ModalTransition` the modal page alone, which then slides in and away with nothing
  scrimmed beneath it.
- **A drag is linear.** A host that seeks a transition through `Update`, as a `Carousel` does under a swipe, gets the
  pair, a hand-built one too, with every ease replaced by a linear one, so the page stays under the finger, and staged
  fades stay staged.
- **Reduced, each side is a fade** over `Short` on `Ease`, with no scrim, whatever `duration` and `ease` were given.

A pair of your own is two builders: `Enter` plays on the incoming page and `Exit` on the outgoing one. Going back
plays that pair reversed, eases included, unless `BackEnter`/`BackExit` are set; a pair that should go back mirrored,
as the recipes do, sets them.

```xml
<TransitioningContentControl.PageTransition>
    <presto:PrestoPageTransition Enter="{presto:Fade Direction=Up, Delay=90}" Exit="{presto:Fade Duration=90}" />
</TransitioningContentControl.PageTransition>
```

```csharp
host.PageTransition = new PrestoPageTransition { Enter = Recipes.SlideIn(Edge.Right), Exit = Recipes.FadeOut() };
```

A transition runs on the render thread whenever every property allows (`Thread`, `AnimationThread.PreferCompositor` by
default; `UIThread` keeps it on the engine, `Compositor` throws for a builder that doesn't fit). Seeks driven by a swipe
always run on the UI thread.

The extensions are `{presto:PageFade}`, `{presto:PageFadeThrough}`, `{presto:PageSharedAxis}` (`Axis`, `Distance`),
`{presto:PageSlide}`, `{presto:PagePush}` and `{presto:PageCover}` (`Edge`), each also taking `Duration` and `Ease` (a
string such as `outQuint`) but no `Delay`, `Stagger` or `Out`, and `{presto:PageBloom}`, which takes nothing. An unset
`Edge` is `Right`, or `Bottom` on `{presto:PageCover}`, and an unset `Axis` is `X`. A recipe extension set on `Exit` or
`BackExit` provides its exit form without `Out=True`. The slides travel the full size of the host's panel and would
otherwise show outside it, so give the host `ClipToBounds="True"`.

#### Tilt, typewriter and count-up

These need the pointer or the text, so they are not builders. `Tilt` turns an element towards the pointer, up to
`Strength` degrees (default 10) at its edges, through the `RotateX`, `RotateY` and `Perspective` shorthands, and springs
flat when the pointer leaves; detaching or disabling it reverts them. It runs on the UI thread, and nothing tilts under
reduced motion.

```xml
<Image Source="{Binding Photo}" presto:Tilt.Enabled="True" presto:Tilt.Strength="8" />
```

A tilt lasts until the pointer has left the element's layout slot, so an edge that turns away does not end it. For a card
its own transform moves, such as one in a fanned hand, set `Tilt.Over` to a still wrapper with a background.
`PrestoAvalonia.TiltValue(card, axis, relative: true)` is the lean as a `MotionValue`, −1 to 1, for anything that should
move with it.

`Shine` lays a band of light over other content. `TiltOf` has a tilted control move it:

```xml
<Panel x:Name="Card" presto:Tilt.Enabled="True">
    <Image Source="{Binding Art}" />
    <presto:Shine TiltOf="{Binding #Card}" Stops="{StaticResource Rainbow}" SpreadMethod="Repeat" RestOpacity="1" />   <!-- a foil -->
    <presto:Shine TiltOf="{Binding #Card}" CornerRadius="12" />                                                         <!-- a glint -->
</Panel>
```

With no `Stops` it is a soft white glint that shows only while the card leans. A foil repeats translucent stops and sets
`RestOpacity`, how much of it shows on a flat card, to 1. `Data` fills a shape instead of the bounds: opaque gold stops
over line art read as metal ink. Without a tilt, drive `Position` (0 and 1 are just outside the edges) with a tween or
`Follow.Bind`. The gallery's Foil cards page stacks all three.

`Blend` (`Normal` by default) draws the band with `Screen`, `Add` or `Multiply` over the content beneath it, so a
`Screen` foil lightens the art instead of laying color over it. Where the renderer cannot blend, it draws with plain
alpha, as `Normal` does. `ShaderEffect` replaces the gradient band with a `Shader` program (see
[Shaders](#shaders)), filled over the same shape with `Blend` and faded by `RestOpacity` as the band is. The shine sets
the uniforms the program declares among `float position` (`Position`), `float2 tilt` (the lean of `TiltOf`, each axis
−1 to 1, or (0, 0) without one) and `float2 size`, on a copy of the effect's values, so one effect can serve several
shines. Where the program cannot draw, the gradient band is drawn instead.

```csharp
Recipes.Typewriter(headline);                    // each character fades in StaggerStep ms after the last
Recipes.CountUp(total, 1280, format: "C0");      // from the number shown, or 0, over Long
Recipes.RollDigits(score, 1290);                 // odometer: only the changed digits roll, right to left
```

Both play at once and return the `Animation`. `Typewriter(textBlock, charDelay, …)` splits a laid-out `TextBlock` into
characters and puts it back together at the end; reduced, the whole block fades in. `CharCascade` is its trigger form,
which waits for layout. `CountUp(textBlock, to, format, …)`
formats each value in the current culture (default `"N0"`); reduced, the text is set to the end value on the first frame.
`RollDigits(textBlock, to, format, …)`, after SwiftUI's `numericText`, formats the same way and lines the old and new
text up from the right. Each changed character rolls out upwards under a clip as its replacement rolls in from below,
or the other way when counting down, staggered right to left by `StaggerStep`. The plain text comes back at the end,
and calling it again mid-roll finishes the running roll first. Reduced, it sets the text as `CountUp` does. Canceled,
`Typewriter` and `RollDigits` show the end text at once; reverted, the text from before.

Content that draws its own digits rolls a `DigitRoll` instead: `RollDigits(roll, 1290)` plays it, `Changed` says when to
redraw, and each of its `Columns` has the `Leaving` and `Entering` characters, their offsets in line heights and the
eased `Progress` to fade by.

#### Ripple

`Ripple` is Material's press ink, attached to any `Control`. A held press grows a circle from the press point until it
covers the element, and releasing fades it over `Tokens.Short` while it keeps growing over `Tokens.Medium`. Enter or
Space on the focused element ripples from its center.

```xml
<Style Selector="Button.primary">
    <Setter Property="presto:Ripple.Enabled" Value="True" />
    <Setter Property="presto:Ripple.Color" Value="#47FFFFFF" />
</Style>
<ListBoxItem presto:Ripple.Enabled="True" presto:Ripple.StateLayer="True" />
```

- `Enabled` (default false) turns it on, so a style can add ripples without picking a color.
- `Color` (default null) is the theme accent at 24 % alpha, `SystemAccentColor` in light themes and
  `SystemAccentColorLight2` in dark ones, read at each press. An explicit color keeps its own alpha.
- `Bounded` (default true) clips the ink to the element's rounded corners. Set false and it grows from the center to
  an unclipped circle around the element.
- `StateLayer` (default false) adds Material's tint in the ink's hue: 8 % on hover, 10 % on keyboard focus or press.

The ink draws over the content, as Compose's indication does. It is drawn on the render thread by a composition visual
of the element's own, so it never lays the element out or takes its input; that visual uses the element's child-visual
slot. Dragging out of the element, losing the pointer capture or scrolling an ancestor `ScrollViewer` cancels the press.
Inside a scroller a touch press waits 100 ms (Android's tap timeout) before it shows, so a fling never ripples, and a tap
released sooner still gets a short ripple. Under reduced motion there is no ink: a press shows only the pressed tint,
at once, even with `StateLayer` off.

#### Confetti, sparkles and bursts

By default particle recipes emit into one render-thread overlay per window, laid over the anchor in the window's
`OverlayLayer`, ignoring hit tests, and removed once it has drawn nothing for a second. `Confetti`, `Sparkles` and `Burst`
can also play in [a canvas of your own](#particles-in-your-own-canvas).

```csharp
await Recipes.Confetti(submit);                           // 120 rects and streaks from the button's center
Recipes.Confetti(submit, from: Edge.Bottom);              // or launched along a window edge
var sparkles = Recipes.Sparkles(badge, rate: 30);         // twinkles over its bounds until stopped
sparkles.Stop();                                          // stop emitting; live particles finish
Recipes.Burst(like, count: 24, color: Colors.HotPink);    // a ring of circles from its edge, for a press or a like
Recipes.Burst(card, distance: 120);                       // each travels about 120 DIPs beyond the edge (default 58)
await Recipes.Disintegrate(title);                        // the letters blow away as particles; the block ends hidden
await Recipes.Assemble(title);                            // particles gather into the letters; the block ends shown
await Recipes.Assemble(title, duration: 1200);            // ... in exactly 1200 ms
```

`Disintegrate` takes a `duration` too (default twice `Tokens.Long`), which changes its pace, not how far the particles
fly. `Assemble` given a `duration` scales its springs to land 300 ms before the end, snaps any particle still moving
then, and closes with its 300 ms fade, so it lasts exactly that long; a `duration` of 300 or less throws. Without one it
ends when the particles come to rest. In XAML, `{presto:Burst Distance=120}` sets the distance.

Each returns a `ParticleEffect`: `Stop`, `Cancel` (clears at once; also `Revert`), `Complete` (clears at once and leaves the
block as the effect would) and `Pause`/`Resume` for its own particles, each returning the effect, and `Then()`/`await`,
which completes with it on the UI thread when the last particle dies, and at once on a cancel; a callback given to `Then`
runs on both. `ThenOrCancel()` completes as `Then()` does when the particles die,
on `Complete` or when the anchor ends the effect, but is canceled by `Cancel`, `Revert`, a later `Disintegrate` or
`Assemble` on the same block, or the canvas leaving, so code can tell the two apart. An effect reverts with the [scope](#scope) it was created in. Under reduced motion nothing
is emitted and the effect is complete at once: `reduced` plays on the anchor instead (default `Recipes.Pulse()`, an
opacity blink when reduced), and `Disintegrate` and `Assemble` fade the block.

**An effect ends with its anchor.** When the control it was launched from leaves the visual tree or is hidden, itself or with
a page around it, the particles are cleared at once and the effect completes as by `Complete`, so none are left over the
next page. A control moved to another parent, or hidden and shown again, in one turn keeps its effect. Fading, clipping,
scrolling away and being covered end nothing.

- **To outlive a control**, such as a row being deleted or a button in a dialog that closes, launch from something that stays:
  a parent, the page or the window, or a `Rect` in [a canvas of your own](#particles-in-your-own-canvas).
- **With the window as the anchor, pass `reduced`**: the default would pulse the whole window under reduced motion.
- **Nothing starts again by itself.** When a page comes back, call `Sparkles` again.

The window's overlay is above everything in the window, sheets included. To have a control cover the particles, pass
[`into`](#particles-in-your-own-canvas) a canvas that lies under it.

`AddEffect` plays an effect as part of a timeline. It takes a factory, since an effect starts when it is created:

```csharp
var intro = Presto.CreateTimeline()
    .Add(ring, b => b.Opacity(from: 0))
    .AddEffect(() => Recipes.Assemble(title, 1200), 500, duration: 1200) // what follows starts as it ends
    .Add(tagline, b => b.Opacity(from: 0))
    .AddEffect(() => Recipes.Confetti(title));                         // takes no room without a duration

intro.Complete();                                                      // a skip: the title shows, no particle is left
```

The effect starts as the timeline plays past its position and is paused, resumed and completed with it. Particles cannot be
sought, so a seek past the position shows the effect's end state, and one back before it undoes the effect, ready to play
again. Add it to the outermost timeline: one joined with `Sync` is sought every frame, so its effects never play.

##### Particles in your own canvas

The overlay does not move with a board that pans and zooms. Put a `CompositorCanvas` inside the board, and its particles
pan, scale and clip with everything else there:

```xml
<Border ClipToBounds="True">
    <Canvas x:Name="Board" Width="1200" Height="800" Background="#101418">
        <presto:CompositorCanvas x:Name="Effects" Width="1200" Height="800" ZIndex="1" IsHitTestVisible="False" />
    </Canvas>
</Border>
```

```csharp
Board.CreateTransformable();                                              // pan and zoom

var smoke = new EmitterParams { Rate = 40, Lifetime = (600, 900), Speed = (0.02, 0.05), Size = new(6, 18) };
var trail = Effects.Emit(smoke, new Point(320, 200));                     // your own emitter, until trail.Stop()
Recipes.Burst(turret, into: Effects);                                     // from a control on the board
Recipes.Sparkles(Effects, new Rect(600, 300, 120, 80));                   // over an area of the board
Recipes.Burst(Effects, new Rect(new Point(400, 240), default(Size)));     // from a point: a Rect with no size
Recipes.Confetti(Effects, default, from: Edge.Bottom);                    // along the canvas's bottom edge
```

- **Points, `Rect`s and distances are in canvas coordinates**, whatever the zoom. `Emit` also takes a list of
  `(EmitterParams, Point)` pairs, which play as one effect.
- **`into` reads the anchor's place when it is called.** To have your own emitter follow a control that
  moves, call [`MoveTo`](#moving-emitters).
- **The canvas's `Scene` is a `ParticleScene`.** One without a scene is given one, and one holding another scene throws
  `InvalidOperationException`.
- **An effect ends with its canvas.** When the canvas leaves the visual tree or gets another `Scene`, its effects are
  canceled and their `Then()` completes. One started before the canvas is shown plays when it attaches.
- **Reduced motion** does not affect `Emit`, which is your own drawing. With `into`, `reduced` plays on the anchor as usual.
  The `Rect` recipes have no anchor, so they emit nothing and are complete at once: check
  `Presto.Defaults.ReducedMotion` and play a form of your own.

Size, opacity and color can run through several stops over a particle's life, each an age from 0 (birth) to 1 (death), a
value and, optionally, the ease into it. One emitter makes a whole flame:

```csharp
static PrestoColor Hex(string color) => PrestoColor.Parse(color);

var flame = new EmitterParams
{
    Rate = 90, Lifetime = (500, 900), Speed = (0.05, 0.12), Spread = 14, Area = (10, 0),
    Size = ParticleCurve.Through((0, 4), (0.25, 14), (1, 3)),             // swells, then shrinks
    Opacity = ParticleCurve.Through((0, 0), (0.1, 0.9, Eases.OutQuad), (1, 0, Eases.InQuad)),
    ColorOverLife = new ParticleGradient(
        (0, Hex("#FFF8E0")), (0.15, Hex("#FFC04A")), (0.45, Hex("#F0601E")), (0.75, Hex("#7A2A18")), (1, Hex("#7A2A1800"))),
};
Effects.Emit(flame, new Point(320, 200));
```

- **`ColorOverLife` is multiplied by the particle's color from `Colors`.** The default white palette shows the ramp as it
  is; a palette of near-whites varies it per particle.
- **To fade out without a change of hue**, end in the same color at alpha 0, as above. Ending in `#00000000` darkens it too.
- **It replaces `ColorMix` and `EndColor`**, the two-color form. Setting it together with either throws `ArgumentException`.
- **Two stops at the same age make a step.**
- **`SpinOverLife` scales each particle's `Spin` rate** by a curve over its life, so the variety drawn from `Spin` stays:
  `new(1, 0, Eases.OutQuad)` spins down to a stop, as settling confetti or leaves do, and `new(1, -1)` turns back the other way.

Fire is light. `ParticleShape.Glow()` is a circle that fades out towards its edge, and with `Blend.Add` its particles add
up, so the same flame turns soft and burns brightest where it is dense:

```csharp
using MonacoLabs.Presto.Compositor;                                       // ParticleShape, Blend

var fire = flame with
{
    Shape = ParticleShape.Glow() with { Blend = Blend.Add },
    Size = ParticleCurve.Through((0, 12), (0.25, 40), (1, 10)),           // larger, since the edge is faint
    Opacity = ParticleCurve.Through((0, 0), (0.1, 0.35), (1, 0)),         // lower, since the particles add up
};
Effects.Emit(fire, new Point(320, 200));
```

- **`Glow(falloff)`** takes how much of the radius fades: 1, the default, from the center out, and 0 not at all. Without a
  blend it is a soft circle, for smoke or haze. Avalonia then builds a gradient for every particle in every frame, which a blended glow avoids.
- **`Blend` works with every shape.** `Add` is for light, such as fire, sparks and lasers, and clamps at white. `Screen`
  brightens more gently. `Multiply` darkens, for soot and shadows. `Normal`, the default, covers.
- **A glow lights up the controls beneath the canvas**, not only itself. It shows nothing over white, and where an
  ancestor has an `Effect` or an `OpacityMask`, it blends only with what is inside that ancestor.
- **Where the renderer cannot blend, everything draws as `Normal`**, and the scene's `SupportsBlending` turns false once
  a blended system has drawn. Read it on the render thread, in an `Invoke<ParticleScene>` callback, to pick another look.

For a one-shot effect, build a timeline inside a scope rooted on the board. Here a shell flies, bursts where it lands and is
removed, with no list of live shells or effects to keep:

```csharp
_shots = PrestoAvalonia.CreateScope(Board);                               // once; reverts when the board leaves the tree

void Fire(Point from, Point to) => _shots.Execute(_ =>
{
    var shell = new Ellipse { Width = 8, Height = 8, Fill = Brushes.Orange };
    Board.Children.Add(shell);
    Presto.CreateTimeline()
        .Add(shell, b => b.X(from: from.X - 4, to: to.X - 4).Y(from: from.Y - 4, to: to.Y - 4).Duration(350).Ease(Eases.None))
        .AddEffect(() => Recipes.Burst(Effects, new Rect(to, default(Size))))
        .Call(_ => Board.Children.Remove(shell));
});
```

Root the scope on the board, not the shell: removing the shell would revert the timeline and its burst. The scope keeps
finished timelines until it reverts, so where shots never stop, revert it and create a new one now and then, such as
between waves.

##### Moving emitters

An emitter can ride a [`MotionPath`](#shapes). This comet crosses the board in two seconds and throws its sparks backwards:

```csharp
var path = MotionPath.Through([(80, 400), (420, 160), (900, 320)]);
var comet = new EmitterParams
{
    Rate = 300, Lifetime = (400, 900), Speed = (0.02, 0.08), Spread = 12, Size = new(5, 0),
    Along = new() { Path = path, Duration = 2000, Ease = Eases.InOutSine, AlignAngle = true },
    Angle = 180,                                                          // from the path's heading: backwards
};
await Effects.Emit(comet, default(Point));                                // the path sets the origin
```

To follow something the UI thread moves, such as a dragged card, call `MoveTo` on the effect:

```csharp
var sparks = Effects.Emit(new EmitterParams { Rate = 200, Lifetime = (300, 600), Size = new(3, 0) }, new Point(100, 100));
card.PointerMoved += (_, e) => sparks.MoveTo(e.GetPosition(Effects));
card.PointerReleased += (_, _) => sparks.Stop();
```

- **The particles spread over the way moved**, not only at its end, so the trail has no gaps however fast the emitter goes.
- **With `Along` and no `Duration`, emission lasts as long as the path.** The path moves at constant speed, shaped by its ease.
- **`AlignAngle`** measures `Angle` from the path's heading. Without it, `Angle` stays fixed to the canvas.
- **`Attached`** moves the live particles with the emitter instead of leaving them behind, such as a glow around it. With
  `AlignAngle` they turn with the path too.
- **`MoveTo` takes canvas coordinates** and is one frame behind the UI thread. It moves every emitter of the effect to the same
  point, except those that ride `Along`.

A path can lap: `Loop` counts the laps after the first, as a timer's does, and `true` laps forever, each lap shaped by the
ease. `Offset` starts the path's clock that many ms in. To restart an emitter with new parameters where another one is on
its path, pass that effect as `inStepWith`:

```csharp
var track = MotionPath.Through([(80, 200), (240, 80), (400, 200), (240, 320)], closed: true);
var lap = new EmitterPath { Path = track, Duration = 3000, Loop = true };
var aqua = Effects.Emit(comet with { Along = lap }, default(Point));
var amber = Effects.Emit(comet with { Along = lap with { Offset = 750 } }, default(Point), aqua);   // a quarter lap ahead

amber.Stop();                                                             // later, with a new Rate
amber = Effects.Emit(comet with { Along = lap with { Offset = 750 }, Rate = 600 }, default(Point), aqua);
```

- **With `Loop` and no `Duration`, emission lasts until the last lap ends**, or until `Stop` when the path laps forever. An
  `Offset` shortens it by as much.
- **On an open path, the emitter jumps back to the start** at each lap's end, `Attached` particles with it; spawns inherit
  only the move along the path. A closed path has no seam.
- **`inStepWith` starts each emitter that rides a path** at the clock of that effect's first emitter on a path, read on the
  render thread, plus its own `Offset`, so the two stay in step however long the first has flown. Given a complete effect,
  or one with nothing on a path, the clock starts at `Offset`; an effect of another canvas throws `ArgumentException`.
- **`ParticleSystem.PathTime`** is the path's clock, counting on through the laps; read it on the render thread.

##### Inheriting velocity

Sparks from a moving emitter leave as if it stood still. `InheritVelocity` adds a share of its velocity to theirs: at 1 they
carry on with it, then fall behind as `Drag` and `Gravity` act.

```csharp
var sparkler = comet with { InheritVelocity = 0.6, Drag = 2, Gravity = 0.0004, Spread = 180 };
Effects.Emit(sparkler, default(Point));
```

It works with `Along` and `MoveTo` alike, but not for the `Burst` an emitter starts with, and it throws together with
`Attached`, whose particles already move with their emitter.

##### Projectiles

`Launch` fires a head along a path, with an optional trail behind it and an optional impact where it lands:

```csharp
var smoke = new EmitterParams { Rate = 120, Lifetime = (400, 700), Speed = (0, 0.02), Spread = 180, Size = new(3, 10), Opacity = new(0.5, 0) };
var dust = new EmitterParams { Burst = 14, Lifetime = (200, 450), Speed = (0.05, 0.15), Spread = 180, Size = new(4, 1) };

var salvo = Enumerable.Range(0, 10).Select(i => new ProjectileParams
{
    From = new Point(80, 500), To = new Point(700 + 12 * i, 420), Arc = 120,
    Duration = 520, Delay = i * 35, Ease = Eases.None,
    Head = new() { Shape = ParticleShape.Circle, Size = 3, Color = Colors.White },
    Trail = smoke, Impact = dust,
});
await Effects.Launch(salvo, arrived: shot => ShowDamage(shot.To!.Value)); // on the UI thread, as each head lands
```

- **`Arc`** is how far above the middle of the line the shot passes, whichever way it goes; a negative one passes below. For
  another curve, set `Path` instead of `From` and `To`.
- **Head, trail and impact share the render thread's clock**, so they stay together while the UI thread is busy.
- **The trail's `Angle` is measured from the heading**, so 180 points backwards. `Launch` gives it the path, so a trail that
  sets `Along` or `Attached` throws.
- **It is one effect**, complete once the last trail or impact particle dies. `Stop` drops the shots still in their `Delay` and
  ends the trails, while the heads in flight go on to land. `Cancel` clears everything, and nothing arrives after it.
- **The head turns with the path**, so a `Bitmap` or `FromGeometry` missile should point right. A `Streak` head shows as a dot.
- **Reduced motion** does not affect `Launch`, as it does not affect `Emit`.

#### Sprite sheets and image sequences

`SpriteSheet` shows one cell of a grid `Source` (`Columns`, `Rows`, and `FrameCount` when the last row is partial), and
`ImageSequence` one image of `Frames`. Both show the frame their `double` `Frame` selects, and `Play` tweens it linearly
from 0 to the frame count, so every frame gets 1000 / fps ms. Both derive from `PrestoImageBase`, so they inherit the
[image filters](#image-filters):

```csharp
var run = sheet.Play(fps: 12);                            // loops; Play(fps, loop: false, reverse: true) plays once backwards
```

```xml
<presto:SpriteSheet Source="/Assets/Sprites/run.png" Columns="8" Rows="2"
                    presto:Animate.OnAttached="{presto:PlayFrames Fps=12}" />
```

`Recipes.PlayFrames(fps, loop, reverse)` is the same as a builder, reading each target's frame count, and
`{presto:PlayFrames}` adds `Fps`, `Loop` and `Reverse`; an explicit `Duration` or `Ease` replaces the frame timing.
Reduced, it holds frame 0.

#### Lottie

Lottie files play through a separate package, so the bridge itself takes no Skottie dependency:

```powershell
dotnet add package MonacoLabs.Presto.Avalonia.Lottie
```

A `net11.0-browser` app also has to reference `SkiaSharp.Skottie` 4.151.2 itself: Avalonia uses SkiaSharp 4 there and
SkiaSharp 3 everywhere else, and the Lottie package brings the Skottie for SkiaSharp 3.

`LottieView` shows a `Composition`, drawn by SkiaSharp.Skottie; Presto drives its frame and does not interpret Lottie
itself. The view sizes and stretches like an image and inherits the [image filters](#image-filters). `Playback` says what
it plays by itself:

```xml
<presto:LottieView Composition="avares://MyApp/Assets/Lottie/spinner.json" Width="120" Height="120"
                   Playback="{presto:LottiePlayback}" />
<presto:LottieView Composition="{Binding Icon}" Width="120" Height="120"
                   Playback="{presto:LottiePlayback Segment=on, Loop=False}" />
```

| `LottiePlayback` | Default | |
|---|---|---|
| `Segment` | null | the marker to play, ignoring case; null is the whole composition |
| `Loop` | true | repeats forever |
| `Reverse` | false | plays from the segment's end to its start |
| `Speed` | 1 | a multiple of the composition's frame rate; must be above 0 |
| `Thread` | `PreferCompositor` | the render thread, or a tween of `Frame` with `UIThread` |

```csharp
view.Playback = new LottiePlayback { Segment = "on", Loop = false };
view.PlaybackCompleted += (_, _) => Log("done");
view.RestartPlayback();   // again from its start
view.Playback = null;     // stops and holds the frame reached
```

**Playback.** It starts over when the view attaches and when `Playback` or `Composition` changes, so the two can be set in
any order and a composition that arrives late plays. `LottiePlayback` is an immutable record, so assigning an equal one
changes nothing; `RestartPlayback()` replays a one-shot. `PlaybackCompleted` is raised on the UI thread when a playback
reaches its end, not when it is stopped, replaced or detached. A `Segment` the composition has no marker for logs a warning
listing the markers there are and holds `InPoint`. Playback pauses while the view or the app is hidden, then resumes where
it was. Under [reduced motion](#reduced-motion) it jumps to the segment's end frame and completes, a loop too.

**Threads.** On the render thread, the default, a spinner keeps moving while the UI thread is blocked, except in the
Browser, where the render loop is the UI thread ([Platforms and status](#platforms-and-status)). The one difference between
the threads is `Frame` and `Progress`: during render-thread playback they stand still, and are set to the frame reached when
it ends or stops, so a view with a scrub bar or a frame readout asks for `Thread=UIThread`. Writing either during
render-thread playback stops it at the frame written; on the UI thread the next tick overwrites the write.

**Driving the frame.** For a timeline, a trigger, scroll sync or seeking, drive `Frame` yourself instead. It is a `double`
drawn as given, not floored, since Lottie is vector, and is clamped to `InPoint`..`OutPoint`. `Progress` follows it from 0
to 1 and can be written instead. Both are ordinary styled properties, so a tween, a timeline child, `Seek`, `Reverse`, a
scroll-synced animation, a binding or a `MotionValue` (through `Follow.Bind`) drives them like any other.

```csharp
toggle.Composition = LottieComposition.Load(new Uri("avares://MyApp/Assets/Lottie/toggle.json"));
toggle.Play();                                    // the whole composition once, at its frame rate
toggle.Play("on");                                // a segment, ignoring case
toggle.PlaySegment(60, 0, loop: true, speed: 2);  // a frame range, backwards when to is the lower
toggle.Animate(b => b.Property("Progress", to: 0.5).Duration(400));
timeline.Add(toggle, Recipes.PlayLottie("on", loop: false), 0);
```

`LottieComposition` is immutable and can be shared between views. `FromJson`, `FromStream`, `FromDotLottie` and
`Load(Uri)` (`avares://`, `file://` or a path) read it, a new one per call, and in XAML a URI string converts to one.
`LoadAsync(Uri, CancellationToken)` is `Load` on a thread pool thread; in the browser, which has one thread, it still
blocks while it parses. A composition exposes `Width`, `Height`, `FrameRate`, `InPoint`, `OutPoint`, `Duration` (ms) and
`Segments`; input Skottie cannot play, or an archive that cannot be read, throws `FormatException`.

**In a list.** An item template can name the file, or bind a composition loaded ahead of time:

```xml
<presto:LottieView Composition="avares://MyApp/Assets/Lottie/badge.json" Width="40" Height="40" />
<presto:LottieView Composition="{Binding Badge}" Width="40" Height="40" />
```

```csharp
var badge = await LottieComposition.LoadAsync(new Uri("avares://MyApp/Assets/Lottie/badge.json"));
Rows = [.. names.Select(name => new Row(name, badge))];
```

- **By URI**, rows naming one `avares://` asset share one composition, loaded on the UI thread as the first row is
  realized. The sharing lasts only while something holds the composition, so a list scrolled until no row shows the asset
  may load it again; keep the composition in a resource or a field to avoid that. Files and paths are not shared.
- **With `LoadAsync`**, the load stays off the UI thread, and the rows share the composition they are given.

**Segments.** Each JSON marker (`cm` name, `tm` start, `dr` length) is a named segment in `Segments`; a marker of length
0 runs to the next marker or to `OutPoint`. `Play()`, `Play(segment)` and `PlaySegment(from, to)` tween `Frame` linearly
on the UI thread over |to − from| / `FrameRate` × 1000 / `speed` ms and return the `Animation`; a new play replaces a
running one, or the view's `Playback`. An unknown marker throws `ArgumentException` listing the markers there are.
`Play` plays once while `Recipes.PlayLottie` loops, since a call plays a clip and a recipe decorates.

**Recipe.** `Recipes.PlayLottie(segment, loop, reverse, speed, delay)` is the same as a builder, reading each target's
composition; with `using MonacoLabs.Presto.Lottie;` it is an extension member of `Recipes`, and otherwise
`LottieRecipes.PlayLottie` in `MonacoLabs.Presto.Lottie.Prebuilt`. It loops by default, and a target that is
not a `LottieView`, or has no composition, plays nothing. `{presto:PlayLottie}` adds `Segment`, `Loop`, `Reverse` and
`Speed`, and an explicit `Duration` or `Ease` replaces the frame timing. On `Animate.OnAttached` it replays when
`Composition` changes; played by any other trigger, it reads the composition when it plays. Reduced, it jumps to the
segment's end frame and holds it, unlike `PlayFrames`' frame 0: a segment ends on the state it plays into, such as a
toggle's "on".

**dotLottie.** `FromStream`, `Load` and the XAML converter recognize a `.lottie` archive and read its default animation:
the manifest's initial or active one, otherwise the first. `FromDotLottie(stream, animationId)` picks another, and
`AnimationIds` lists them. Images the animation references in the archive are embedded, so they draw. What is read from one
archive may unpack to at most 64 MB, an image counting once per asset that uses it; more throws `FormatException`. One
composition holds one animation.

**Out of scope:** recoloring single layers (Skottie's property observers are not in SkiaSharp's public API; the
filters recolor the whole view), expressions (Skottie does not run them), dotLottie themes and state machines, and text
and effects beyond what Skottie draws.

### Reduced motion

Reduced motion is a flag the app sets, and each builder says what it becomes under it:

```csharp
Presto.Defaults.ReducedMotion = settings.ReduceMotion;

var intro = Presto.Build().Y(from: 80).Scale(from: .8).Opacity(from: 0).Duration(900).Ease(Eases.OutBack())
    .WhenReduced(b => b.Opacity(from: 0).Duration(150));
```

While `PrestoDefaults.ReducedMotion` is set, `ToParams()` builds the `WhenReduced` alternative instead: a new builder
with this one's settings (duration, delay, ease, loop, callbacks), including those chained after `WhenReduced`, but none
of its properties or keyframes. So `Recipes.FadeUp().Delay(Presto.Stagger(60))` keeps its stagger when reduced. The
flag is read when the builder becomes params, so an animation you started keeps its form. Every recipe supplies an
alternative (the [Recipes](#recipes) table).

`PrestoDefaults.ReduceAll` handles everything without one: each other animation, from a builder or from params, becomes
an instant, one-iteration set of its end values, keyframes and springs included, and so do timeline children. Plain
timers keep their durations, and animations built from a `WhenReduced` alternative play as written. Set both to reduce
the whole app.

Both flags are ordinary defaults, so each engine has its own and a `Scope` copies them. Presto never sets them on its
own. A settings screen offering "OS preference", "full" and "reduced" sets one property, or binds it from XAML:

```csharp
PrestoAvalonia.MotionPreference = MotionPreference.System;   // or Full, Reduced; null (the default) leaves the flag alone
```

```xml
<Window presto:Motion.Preference="{Binding Motion}" />
```

`Full` and `Reduced` write `ReducedMotion` on `Presto.Engine`; `System` follows the OS setting (Motion's
`reducedMotion="user"`) as `FollowSystemReducedMotion` below does. `ReduceAll` is never written. The view model holds the
core `MotionPreference` enum, so it needs no Avalonia reference. A plain value (`presto:Motion.Preference="System"`)
works as well. Only `x:Static` on a core enum needs a prefix of its own, `xmlns:core="using:MonacoLabs.Presto"`, because
`presto:` maps only namespaces of the assembly that declares it.

To show something else under reduced motion, rather than the same thing animated differently, bind to the signal.
`{presto:ReducedMotion}` is a one-way `bool` binding that is true while `ReducedMotion` or `ReduceAll` is set on
`Presto.Engine`, and follows every change; `Invert=True` flips it. It works on a control, in templates and in style
setters:

```xml
<Image Source="{Binding Poster}" IsVisible="{presto:ReducedMotion}" />
```

```csharp
poster.Bind(Visual.IsVisibleProperty, PrestoAvalonia.ReducedMotionBinding());   // invert: true flips it
```

When either flag of an engine's own defaults changes, the engine raises `ReducedMotionChanged`. The bridge's own triggers
(`Animate.OnAttached`, a running `OnTapped`/`OnChanged`), `Motion` states and a `LottieView`'s `Playback` replay in their
new form when it differs and either form loops forever, so an endless loop on screen switches at once; `PullToRefresh`,
`Distort`, a `Connector`'s `Flow`, a `ShaderCanvas`'s `time` and the layers of a `Parallax` scene follow it too. A `MorphSurface` reads the flag as each morph starts. Animations you start yourself, timelines and compositor scenes keep their form; subscribe to
the event to restart them:

```csharp
Presto.Engine.ReducedMotionChanged += _ => StartDrift();
```

To follow the OS setting yourself, on any engine:

```csharp
var following = PrestoAvalonia.FollowSystemReducedMotion(changed: reduced => Log($"reduce motion: {reduced}"));
// ...
following.Dispose();   // stops following and leaves the flag as it is
```

It sets `ReducedMotion` on the current engine straight away, and again whenever a window or the app is activated, the
browser reports a change, or you call `PrestoAvalonia.RefreshSystemReducedMotion()`. It keeps writing to the engine that
was current when you called it: called inside a scope or on a secondary engine, it sets that engine's flag, not
`Presto.Engine`'s. The built-in probe reads
Windows (client-area animation), macOS and iOS (reduce motion) and the browser (`prefers-reduced-motion`). On Android,
Linux and elsewhere it reads unknown, which leaves the flag alone. There, pass your own `probe: () => …`, or set it once
as `PrestoAvalonia.SystemReducedMotionProbe` for `MotionPreference.System`, and call `RefreshSystemReducedMotion` when it
changes. On Android, set it in the head's `CustomizeAppBuilder`, with `using Android.Animation;`:

```csharp
PrestoAvalonia.SystemReducedMotionProbe = static () =>
    OperatingSystem.IsAndroidVersionAtLeast(26) ? !ValueAnimator.AreAnimatorsEnabled() : null;
```

It reads reduced when the user removed animations or set the animator duration scale to 0, and in Battery Saver.

To show the OS preference without following it, as a settings screen offering "full", "reduced" and "OS preference" does,
`PrestoAvalonia.WatchSystemReducedMotion(reduced => …)` reports it now and on each change at the same moments, with
`null` where it cannot be read, and never touches the flag.

### Accessibility

The controls tell assistive technology, such as a screen reader, what they are and what they show, through Avalonia's
automation peers:

| Control | Role | Value and state |
|---|---|---|
| `Modal` | Window | In the automation tree only while open |
| `Sheet`, `Drawer` | Window while open at its edge with a `Scrim`, otherwise Pane | In the tree only while open. One that peeks, closed at a first detent above 0, stays in it; an anchored one leaves it to its flyout. |
| `ToastHost` | List, a polite live region | Announces the text of each toast as it arrives, and nothing as one leaves |
| `ProgressRing` | Progress bar | A read-only range from 0 to 1, whose changes are reported at most once a second |
| `ProgressRing` with a `HoldDuration` | Button | No value and no Invoke |
| `Pager` | Pane | A range from 1 to the number of slides, which a client can set. Only the selected slide is in the tree. |
| `FilteredImage`, `SpriteSheet`, `ImageSequence`, `LottieView` | Image | In the tree only while named |
| `Flip` | None | Only the face that shows is in the tree |
| `PagerIndicator`, `Shine`, `ShaderCanvas`, `Connector` | None | Decoration, left out |

The tree follows the state and not the motion: a modal, a sheet, the body of an `Accordion` item, the content of a
collapsed `Pane` and the actions of a `Swipe` row leave it as they start to close. The controls that `Accordion`,
`Selection`, `SubmitButton` and `Skeleton` are attached to keep the roles they have without them.

**Names come from the app.** Presto adds no text of its own, so give each modal, sheet, drawer, ring and pager an
`AutomationProperties.Name`, and each image that means something. An image without a name is taken for decoration and left
out.

**A ring held to confirm is confirmed by holding Space or Enter**, or a pointer. A screen reader's own "press" does not
confirm it, since the hold is there to prevent accidents, so say how in `AutomationProperties.HelpText`:

```xml
<presto:ProgressRing HoldDuration="600" Command="{Binding ClearAllCommand}"
                     AutomationProperties.Name="Clear all data"
                     AutomationProperties.HelpText="Hold Space or Enter to confirm" />
```

**A toast's text** is the texts its template shows, without its buttons, where an element with an
`AutomationProperties.Name` gives that name for all it holds. Name the template's root when the texts do not read well on
their own:

```xml
<DataTemplate>
    <Border AutomationProperties.Name="{Binding Title, StringFormat='Deleted {0}'}">…</Border>
</DataTemplate>
```

Two things are left to the app:

- What is behind an open modal or sheet stays in the tree, because hiding it would mean writing to your elements.
- Tab still reaches the controls on the slides of a `Pager` that are not selected, though the tree leaves them out.

Headless tests check the roles, the values and what is in the tree at Avalonia's automation peers. On Windows, a UI
Automation client also received the live region event with the text of each toast on the gallery's Toast stack page, and
saw the bodies of an `Accordion`, the content of a collapsed `Pane` and the action of a `Swipe` row leave the tree and come
back. In Avalonia 12.2 only the Windows backend has live regions, so a toast is announced on Windows alone, and only once
the screen reader has met its `ToastHost`. Nothing has been checked with a screen reader yet, nor on another platform.

## anime.js → Presto

Every entry point of anime.js 4.5.0's `src/index.js`:

| anime.js | Presto |
|---|---|
| `animate(targets, params)` | `control.Animate(b => b.X(…).Duration(…))`, or `Presto.Build().X(…).Duration(…).Animate(targets)`<br>Parameter object: `Presto.Animate(targets, new AnimationParams { … })`, or `control.Animate(new() { … })` |
| `createTimer(params)` | `Presto.CreateTimer(new TimerParams { … })` |
| `createTimeline(params)` | `Presto.CreateTimeline(new TimelineParams { … })`, then `.Add` / `.Set` / `.Sync` / `.Label` / `.Call` / `.Remove` / `.Refresh`; children take a builder (`.Add(targets, b => …, position)`) or a parameter object |
| `createAnimatable(targets, params)` | `Presto.CreateAnimatable(targets, new AnimatableParams { … })`, or `control.CreateAnimatable(new() { … })` |
| `createScope(params)` | `Presto.CreateScope(new ScopeParams { … })`; `PrestoAvalonia.CreateScope(control)` reverts when the control detaches |
| `createDraggable(target, params)` | `PrestoAvalonia.CreateDraggable(control, new DraggableParams { … })` |
| `onScroll(params)` | `PrestoAvalonia.OnScroll(new ScrollObserverParams { … })`, over a `ScrollViewer` instead of the window; `Pin`, `Snap` and `Scroll.Speed` / `Scroll.Smooth` are Presto's own (GSAP-shaped), upstream has none |
| `svg.createDrawable(shape)` | `PrestoAvalonia.CreateDrawable(shape, start, end)`, animated through `.Draw("0 1")` |
| `svg.createMotionPath(path)` | `PrestoAvalonia.CreateMotionPath(path, offset, autoRotate)` → the `X` / `Y` / `Rotate` tweens; `CreateMotionPath(points, curviness, …)` through a point list is GSAP-shaped, upstream has none |
| `svg.morphTo(path, precision)` | `PrestoAvalonia.MorphTo(geometry, precision)`, animated through `.Data(…)` on a `Path` |
| `text.split(target, params)` / `splitText` | `PrestoAvalonia.SplitText(textBlock, new SplitTextParams { … })` → `TextSplitter` with `Lines` / `Words` / `Chars` |
| `text.scramble(params)` / `scrambleText` | `Presto.ScrambleText(new ScrambleTextParams { … })`, animated through `.Text(…)` |
| `stagger(value, params)` | `Presto.Stagger(value, new StaggerParams { … })`; `PrestoAvalonia.Stagger(…)` measures the auto grid from the layout; `StaggerFrom.Target(element)` and `StaggerFrom.Point(x, y)` are Presto's own, upstream has none |
| `utils.*` | `Utils.*` in PascalCase; the value-less overloads return a chainable `ChainedUtil` (`Utils.MapRange(0, 100, 0, 1000).Clamp(0, 100)`), usable wherever a `Func<double, double>` modifier is; `utils.get` / `set` / `remove` are `Presto.Get` / `Set` / `Remove`, with `PrestoAvalonia` overloads that take an `AvaloniaProperty`; `padStart` / `padEnd` are not ported (`string.PadLeft` / `PadRight` already do this) |
| `eases` / `easings` | `Eases.*`, the `Ease` delegate (`double → double`), `Spring`, `EaseParser.Parse("inOutQuint")` |
| `engine` | `Presto.Engine` (`Speed`, `Fps`, `Precision`, `TimeUnit`, `Pause()`, `Resume()`, `FrameSource`) |
| `globals` / per-call defaults | `Presto.Defaults`, or `ScopeParams.Defaults` / `TimelineParams.Defaults` for a subtree |
| `registerAdapter` (`adapters/`) | `Presto.Adapters` (an `ITargetAdapter` list) and `Presto.Codecs` (per property type). `adapters/three.js` itself is **not ported** — the interfaces are there if you want to write one. |
| `waapi.*` | Partly: `waapi.animate` is `control.AnimateOnCompositor(…)`, a reduced model compiled into composition key frames on the render thread. `AnimationThread.PreferCompositor` falls back to the UI thread for the rest, which upstream does not. See [Render thread](#render-thread). |
| `createLayout` / `AutoLayout` (`layout/`) | Partly. Moves are `control.AnimateLayout(…)`, `AnimateSharedElement(source, target, …)`, or `Animate.Layout` / `Animate.ItemLayout` in [XAML](#layout-animation-from-xaml); real width and height animation is [`Animate.ContentSize`](#content-size). The enter and leave states (`enterFrom` / `leaveTo` / `swapAt`) are [`Presence`](#lifecycle-animations)'s entrances and exits. |
| `utils.$` (`registerTargets`) | **Not ported.** There are no selector strings: pass an object, an `IEnumerable`, or an Avalonia `Controls` collection straight to `Animate`. |
| `utils.cleanInlineStyles` | **Not ported.** The bridge writes at `BindingPriority.Animation`, so `Revert()` clears the animated values and the control's own values reappear; there is nothing inline to clean. |
| `core/units.js`, `core/styles.js` | Partly. Numbers, `deg` / `rad` / `turn`, and `%` against the current value are ported; `px` / `em` / `rem`, CSS variables and DOM attribute animation are **not** — Avalonia has no CSS box model. |
| `core/*`, `types/*` | Internal (`Clock`, `Renderer`, `Composer`, value parsing) or TypeScript declarations with no C# counterpart. |
| *Framer Motion, not anime.js:* `whileHover` / `whileTap` / `whileFocus` | `Motion.Hover` / `Motion.Press` / `Motion.Focus`, or `control.WhileHover` / `WhilePressed` / `WhileFocused` in code; see [State motion](#state-motion) |
| *Framer Motion, not anime.js:* `variants` with `animate="name"` | `Motion.States` entries whose `When` names a state, chosen by binding `Motion.State`; `control.While(when, …)` in code |
| *Framer Motion, not anime.js:* `inertia` transition; GSAP `InertiaPlugin` | `Inertia` as a to-value, `Animatable.Fling`, `DraggableParams.ReleaseInertia`; see [Inertia](#inertia) |
| *Framer Motion, not anime.js:* `useVelocity`, velocity tracking | `VelocityTracker` (`Add(value, time)`, `Velocity`, `Reset()`) |
| *Not anime.js:* pan, pinch and rotate, the `usePinch` / `useGesture` hooks Framer Motion apps pair with | `control.CreateTransformable(new TransformableParams { … })`; see [Transformable](#transformable) |
| *CSS, not anime.js:* `filter: blur()` | `Blur`; see [Effects](#effects) |
| *CSS, not anime.js:* `filter: 'grayscale(1)'` (and `brightness`, `contrast`, `saturate`, `sepia`, `hue-rotate`, `invert`) | `Grayscale` and the others on a `FilteredImage`: `b.Grayscale(1)`; see [Image filters](#image-filters) |
| *CSS/GSAP, not anime.js:* crossfading or dissolving an `<img>` into the next (two stacked images, opacity or a noise mask) | `SourceTransition="Dissolve"` on a `FilteredImage`, or `image.TransitionTo(next, ImageTransitionKind.Dissolve)`; see [Pixel transitions](#pixel-transitions) |
| *CSS, not anime.js:* `image-rendering: pixelated` on a scaled-down copy; an SVG `feTurbulence` + `feDisplacementMap` ripple | `Pixelate`, `Ripple` on a `FilteredImage`, or the `Pixelate` and `Ripple` transition kinds |
| *CSS, not anime.js:* `filter: drop-shadow()` | `ShadowX` / `ShadowY` / `ShadowBlur` / `ShadowColor` / `ShadowOpacity`, or `.Shadow(x, y, blur, color)`; `box-shadow` is `BoxShadow` on a `Border` |
| *CSS, not anime.js:* `rotateX()` / `rotateY()`, `perspective()` | `RotateX` / `RotateY`, `Perspective` |
| *CSS, not anime.js:* `clip-path: inset()` / `circle()` | `ClipInset`, `ClipCircle` with `ClipCircleCenter` |
| *CSS, not anime.js:* a `mask-image` linear-gradient sweep | `MaskSweep` with `MaskSweepAngle` and `MaskSweepFeather` |
| *Framer Motion, not anime.js:* `useReducedMotion()`, `<MotionConfig reducedMotion="always">` | `Presto.Defaults.ReducedMotion`, with `WhenReduced` for each builder's alternative and `ReduceAll` for the rest; for `reducedMotion="user"`, `Motion.Preference="System"` (or `PrestoAvalonia.MotionPreference`). To read it in a view, `{presto:ReducedMotion}` (or `PrestoAvalonia.ReducedMotionBinding`). See [Reduced motion](#reduced-motion) |

### Parameter names

anime.js parameter objects become `init`-only records with the same names in PascalCase.

| anime.js | Presto |
|---|---|
| `duration` | `Duration` |
| `delay` | `Delay` |
| `loop` | `Loop` (`LoopCount`: `true` or a count) |
| `loopDelay` | `LoopDelay` |
| `alternate` | `Alternate` |
| `reversed` | `Reversed` |
| `autoplay` | `Autoplay` |
| `frameRate` | `FrameRate` |
| `playbackRate` | `PlaybackRate` |
| `ease` | `Ease` |
| `playbackEase` | `PlaybackEase` |
| `composition` | `Composition` (`Replace` / `Overlap` / `Additive`, plus `Offset`, which upstream has no counterpart for) |
| `modifier` | `Modifier` |
| `keyframes` | `Keyframes` |
| `id` | `Id` |
| `from`, `to` | `TweenParams.From`, `TweenParams.To` |
| `onBegin`, `onBeforeUpdate`, `onUpdate`, `onLoop`, `onPause`, `onComplete`, `onRender` | `OnBegin`, `OnBeforeUpdate`, `OnUpdate`, `OnLoop`, `OnPause`, `OnComplete`, `OnRender` |
| stagger `from`, `reversed`, `ease`, `grid`, `axis`, `start`, `total`, `use`, `modifier`, `jitter` | `StaggerParams.From`, `.Reversed`, `.Ease`, `.Grid`, `.Axis`, `.Start`, `.Total`, `.Use`, `.Modifier`, `.Jitter` |
| spring `mass`, `stiffness`, `damping`, `velocity`, `bounce`, `duration` | `Eases.Spring(mass:, stiffness:, damping:, velocity:, bounce:, duration:)` |
| `persist` | Not ported — it only exists on anime.js's WAAPI path. |

`ImmediateRender` is Presto's own, with no anime.js equivalent; the name is GSAP's (see [Playback control](#playback-control)).

## C# differences

A handful of places where the JS shape does not survive the type system:

- **Properties are builder methods**, `b.X(320).Duration(1250)`, so a typo fails to compile. The anime.js object literal
  survives as the parameter object, where an indexer is the only C# syntax that mixes named settings and arbitrary keys
  in one initializer: `new() { ["X"] = 320, Duration = 1250 }`. Its keys are `PropertyKey`s, which strings convert
  to implicitly; the bridge's `PrestoKeys` names the shorthands (`[X] = 320`) and its `AvaloniaProperty` indexer takes
  real properties (`[Visual.OpacityProperty] = 0.4`).
- **A lambda literal needs its delegate type named.** C# does not apply user-defined implicit conversions to lambdas, so
  write `.Ease((Ease)(t => t))` and `["X"] = new FunctionValue((target, i, total) => i * 10)`; the builder's property
  methods take a `FunctionValue` directly, so `.X((target, i, total) => i * 10)` needs no cast. Values that already carry
  their type (`Eases.OutQuad`, `Presto.Stagger(…)`, `Utils.Snap(40)`) convert on their own.
- **A positioned timer child names its type.** `Add(targets, parameters, position)` and `Add(parameters, position)` are
  ambiguous when the first argument is a target-typed `new() { … }`, so write
  `tl.Add(new TimerParams { Duration = 400 }, 20)`.
- **`Loop` is a `LoopCount`**, with implicit conversions from `bool` and `int`: `Loop = true` is infinite, `Loop = 2` runs
  three iterations, and `LoopCount.Infinite` is the explicit form.
- **`.then()` is `Then()` or `await`.** `await animation` works directly and yields the animation itself; `Then(callback)`
  returns a `Task` for callback-style chaining.

## Presto DevTools

`MonacoLabs.Presto.Avalonia.DevTools` is an in-app inspector: a panel docked in the window that lists every live timer,
animation and timeline of `Presto.Engine` with its tweens, and can freeze, step, slow and scrub them. It is meant for
Debug builds:

```csharp
using MonacoLabs.Presto.DevTools;

builder.UsePresto().UsePrestoDevTools();   // Ctrl+Shift+F12 toggles it; pass a KeyGesture for another
```

`UsePrestoDevTools` also records animations from the start, so the panel lists paused and not yet played ones made before
it opened. `PrestoDevTools.Open`, `Close`, `Toggle` and `Attach` do the same for one window, without the recording: set
`Presto.Engine.Diagnostics.Enabled = true` at startup to have it too. On the desktop the panel can have a
window of its own: use the button at its top right, or set `PrestoDevTools.Mode = DevToolsMode.Window` to open it there.

Compositor scenes, a `ShaderCanvas` and a `LottieView`'s `Playback` on the [render thread](#render-thread) run on engines
of their own, so freeze, step and speed do not reach them. A line under the list counts the ones in the inspected window,
as in "On the render thread, not affected by freeze or speed: 2 scenes, 1 Lottie", where a `ShaderCanvas` counts as a
scene. Click the line to see each one with the control that hosts it, and hover an entry to outline that control. A scene
is listed while it is attached, whether or not it is moving, and a `LottieView` while its render-thread playback runs.

The layers button in the bar shows Avalonia's own overlays on the app (frame rate, dirty rects, layout and render time
graphs), and the arrow beside it chooses which. Docked in the app's window, the panel's own repaints count in them, so
give it its own window for clean readings.

## Trimming and NativeAOT

The five packages are marked `IsTrimmable` and `IsAotCompatible` and build with no trim or AOT warnings. Avalonia
controls, `AvaloniaProperty` keys, dictionaries and the library's own objects (timers, draggables, the pieces of an
`AnimatedText`, the compositor mirror) never go through reflection, so they need nothing.

A plain object animated by member name does: its members are found by reflection, and in a trimmed or NativeAOT app
they may have been removed even when the app uses them. Register the type once, before its first animation:

```csharp
Presto.RegisterTarget<Ship>();   // keeps Ship's public properties and fields
Presto.Animate(ship, new AnimationParams { ["X"] = 320 });
```

The call does nothing at run time; its generic parameter's annotation tells the trimmer and the AOT compiler what to
keep. An unregistered type that lost its members throws `ArgumentException` naming `RegisterTarget<T>()`. The usual
case is a `CompositorScene`, whose dots and particles are plain objects (the `Dot` in the [render-thread](#render-thread)
example needs `Presto.RegisterTarget<Dot>()`); the gallery's scenes show the pattern.

Under NativeAOT a registered type's accessors run as interpreted expression trees: correct, but slower, and they may
allocate per frame. A type that needs allocation-free frames there registers an `ITargetAdapter` in `Presto.Adapters`
instead, which involves no reflection.

NativeAOT buys startup time and no JIT, not size: the gallery's Windows x64 NativeAOT publish is 52.0 MB, against
53.3 MB for a trimmed self-contained publish (MiB, symbols and XML docs excluded).

## Platforms and status

Presto is in preview: the API is settled enough to build against but not frozen, and a pass over it is planned before 1.0.
The timing model is pinned by regression suites ported from anime.js 4.5.0.

The packages target net10.0. The core runs anywhere .NET does, and the bridge uses no desktop-only API. The table says what
has actually been *run*, through the sample gallery; open checks are in [docs/BACKLOG.md](docs/BACKLOG.md).

| Head | Verified |
|------|----------|
| **Desktop** | Windows is the development target, and every gallery page is driven there. A NativeAOT build of the gallery opened every page without an exception or a binding error, and CI publishes and runs a NativeAOT probe. macOS and Linux are expected to work but have not been run. |
| **Browser** (WebAssembly) | A trimmed WASM AOT build ran in Chrome without console errors, holding 60 frames a second on the 16 pages stepped through, which include Lottie, particles, blur, image effects and the compositor. The exception is a Dissolve or Ripple transition of a full-width photo, at about 54. Not checked there: the remaining showcase pages, the engine pausing in a hidden tab, and the finished `Glass`, of which only the prototype ran there. |
| **Android** | The Release build was checked by hand on a phone (Android 16, 120 Hz): drags, holds, swipes, pinch and rotate, filtered images, pixel transitions, and pausing in the background. A `Pager` swipe needs a long drag. The remaining showcase pages and `Glass` are unchecked. |
| **iOS** | Compiles for the simulator only; nothing has been run. |

Platform notes:

- **On WebAssembly the render loop is not a thread.** `BrowserRenderTimer` drives the compositor from the single WASM
  thread that also runs the UI, so a `CompositorScene` or a `LottieView`'s render-thread `Playback`, the default, runs
  and draws there but does **not** survive a blocked UI thread — the busy-indicator guarantee is a desktop and mobile one. The same
  goes for any platform that opts into `ShouldRenderOnUIThread` (a Win32 and X11 option). Everywhere else the render loop has a thread of its own.
- **Hot reload does not work on WebAssembly.** The file watcher cannot start there, and the browser head logs that at
  startup; `.axaml` edits need a rebuild.
- **On Android the frame pump starts on a dispatcher timer.** Avalonia's Android lifetime exposes only a factory for its
  main view, so the bridge cannot ask it for a `TopLevel`; it uses the first visual it animates instead and moves onto
  that top level's frame callback. Until then a 60 Hz render-priority timer pumps, so animations run either way.
- **Effects render through Skia on every head.** `Blur` and the shadow shorthands cost an offscreen pass wherever they
  run. On the Windows Desktop gallery (Debug, the Effects page's backdrop stage over drifting content, render time from
  Avalonia's overlay) the page rendered in 0.70 ms a frame with no blur, 0.81 ms with a radius-16 `Blur` on the 400×220
  scene, and 1.24 ms (4.5 ms at worst) with a radius-16 `BackdropBlur` on the 420×132 card; the retained backdrop cache
  made it worse over moving content (2.0 ms, 7.3 ms at worst), so leave `BackdropEffectCache` to the compositor there.
- **`Glass` costs a copy of what is behind each panel.** The prototype it was built from was timed over a list that moves every
  frame, with 420×132 panels at scale 1 (Release, Ryzen 9 9950X, Intel Arc B580). The times are medians in ms, and include the
  measuring itself, which took 0.27 on Desktop and 0.8 in the Browser (WASM AOT, headless Edge with WebGL):

  | Drawn | Desktop, 1 panel | Desktop, 4 panels | Browser, 4 panels |
  |---|---|---|---|
  | `BackdropBlur` 16 | 0.73 to 0.91 | 1.78 to 1.89 | 1.5 to 1.6 |
  | Glass, no frost | 0.39 to 0.42 | 0.56 to 0.62 | 1.0 |
  | Glass, frost 16 | 0.73 to 0.80 | 1.29 to 1.54 | 1.6 |

  Redrawing the content under a panel is not in them. A `GlassGroup`, phones, higher scalings and a browser without WebGL
  were not measured.
- **A trackpad pinch reaches `Transformable` differently on each platform.** On Windows and in the Browser it arrives
  as Ctrl+wheel, which the default `WheelZoom` handles. On macOS, `Avalonia.Native` raises magnify and rotate gestures,
  which zoom and (with `Rotate` on) turn about the pointer. X11 raises no touchpad gestures, so a trackpad pinch on Linux
  is unsupported; Ctrl+wheel still zooms there.

## Running the sample and the tests

The sample gallery has a Reference page per feature, plus Builder and Showcase demos, and doubles as the
manual acceptance surface. Building it needs the .NET 11 SDK (`global.json`).

```powershell
dotnet build MonacoLabs.Presto.slnx
dotnet run --project samples/PrestoGallery/PrestoGallery.Desktop
dotnet watch --project samples/PrestoGallery/PrestoGallery.Desktop        # hot reload

dotnet test --project tests/MonacoLabs.Presto.Tests            # note --project, not a bare path
dotnet test --project tests/MonacoLabs.Presto.Avalonia.Tests
dotnet test --project tests/PrestoGallery.Tests
dotnet test --project tests/Tempo.Tests
```

Below 720 DIP the gallery switches to a compact layout: the nav fills the window as Home, and a page opens over it with
a back button (`dotnet run --project samples/PrestoGallery/PrestoGallery.Desktop -- --size 400x850` to try it). Alt+Left, the mouse
back button and the platform back request (Android's back button, compact layout only) go back.

Tests use xunit v3 on Microsoft.Testing.Platform, hence `--project`. Run the suites one by one: `dotnet test --solution` also tries the Android heads, and stops to ask for a device when several are available.

The architecture and the anime.js provenance map live in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), each feature's behavior and design decisions in the [feature specs](docs/specs/README.md), and open work in [docs/BACKLOG.md](docs/BACKLOG.md).
