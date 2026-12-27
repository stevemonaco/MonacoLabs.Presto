using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="Composition.Additive"/> and <see cref="Composition.Offset"/> brush values composing onto the group's base brush.</summary>
public sealed class BrushCompositionTests : BridgeTestBase
{
    private static readonly Color Amber = Color.FromRgb(255, 176, 0);
    private static readonly Color Coral = Color.FromRgb(240, 112, 80);

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AColorOffsetBrightensEveryStopOfAGradientAndReturnsExactlyToIt(bool radial)
    {
        GradientBrush original = radial
            ? new RadialGradientBrush { Center = new(.4, .6, RelativeUnit.Relative), RadiusX = new(.7, RelativeUnit.Relative), Opacity = .9 }
            : Linear(new(0, 0), new(0, 1));
        original.GradientStops.Add(new GradientStop(Amber, 0));
        original.GradientStops.Add(new GradientStop(Coral, 1));
        var border = new Border { Background = original };
        var glow = Animate(border, new TweenValue[] { "#FFFFFF", "rgba(0,0,0,0)" }, Composition.Offset, duration: 200);

        glow.Seek(150);
        var mid = Assert.IsAssignableFrom<GradientBrush>(border.Background);
        var (midGeometry, midOpacity) = (Geometry(mid), mid.Opacity);
        var midStops = mid.GradientStops.Select(stop => (stop.Offset, stop.Color)).ToArray();
        glow.Seek(200);
        var end = Assert.IsAssignableFrom<GradientBrush>(border.Background);

        Assert.Equal(original.GetType(), mid.GetType());
        Assert.Equal(Geometry(original), midGeometry);
        Assert.Equal(original.Opacity, midOpacity, 6);
        Assert.Equal([(0, Color.FromRgb(255, 240, 64)), (1, Color.FromRgb(255, 176, 144))], midStops);
        Assert.Same(mid, end);
        Assert.Equal(Geometry(original), Geometry(end));
        Assert.Equal(original.Opacity, end.Opacity, 6);
        Assert.Equal(original.GradientStops.Select(stop => (stop.Offset, stop.Color)), end.GradientStops.Select(stop => (stop.Offset, stop.Color)));
    }

    [AvaloniaFact]
    public void AnAdditiveColorBlendsEveryStopOfAGradientTowardItAndEndsAsThatGradient()
    {
        var original = Linear(new(0, 0), new(1, 0), (0, Color.FromRgb(0, 0, 200)), (.4, Color.FromRgb(0, 200, 0)), (1, Color.FromRgb(200, 200, 200)));
        original.Opacity = .5;
        var border = new Border { Background = original };
        Animate(border, "rgba(0,0,0,0)", Composition.Offset, duration: 1000);
        var tint = Animate(border, "#c80000", Composition.Additive);

        tint.Seek(50);
        var mid = Assert.IsType<LinearGradientBrush>(border.Background);
        var midStops = mid.GradientStops.Select(stop => (stop.Offset, stop.Color)).ToArray();
        var midOpacity = mid.Opacity;
        tint.Seek(100);
        var end = Assert.IsType<LinearGradientBrush>(border.Background);

        Assert.Equal([(0, Color.FromRgb(100, 0, 100)), (.4, Color.FromRgb(100, 100, 0)), (1, Color.FromRgb(200, 100, 100))], midStops);
        Assert.Equal(.75, midOpacity, 6);
        Assert.Equal(Geometry(original), Geometry(end));
        Assert.Equal(1, end.Opacity);
        Assert.Equal([(0, Color.FromRgb(200, 0, 0)), (.4, Color.FromRgb(200, 0, 0)), (1, Color.FromRgb(200, 0, 0))], end.GradientStops.Select(stop => (stop.Offset, stop.Color)));
    }

    [AvaloniaFact]
    public void AGradientOffsetIsResampledOntoTheBasesStopsAndAddedStopByStop()
    {
        var gray = Color.FromRgb(32, 32, 32);
        var border = new Border { Background = Linear(new(0, 0), new(1, 0), (0, gray), (.5, gray), (1, gray)) };
        var amount = Linear(new(0, 0), new(0, 0), (.2, Color.FromArgb(0, 0, 0, 0)), (.8, Color.FromArgb(0, 120, 0, 60)));
        amount.Opacity = 0;

        Animate(border, TweenValue.Of(amount), Composition.Offset).Seek(100);
        var end = Assert.IsType<LinearGradientBrush>(border.Background);

        Assert.Equal(new RelativePoint(1, 0, RelativeUnit.Relative), end.EndPoint);
        Assert.Equal(1, end.Opacity);
        Assert.Equal([(0, gray), (.5, Color.FromRgb(92, 32, 62)), (1, Color.FromRgb(152, 32, 92))], end.GradientStops.Select(stop => (stop.Offset, stop.Color)));
    }

    [AvaloniaTheory]
    [InlineData(2)]
    [InlineData(3)]
    public void AnAmountsHardEdgeStaysOnABaseWithTheSameEdge(int stopsAtTheEdge)
    {
        var gray = Color.FromRgb(32, 32, 32);
        var border = new Border { Background = Linear(new(0, 0), new(1, 0), [(0, gray), .. Enumerable.Repeat((.5, gray), stopsAtTheEdge), (1, gray)]) };
        var amount = Linear(new(0, 0), new(0, 0), (.5, Color.FromArgb(0, 100, 0, 0)), (.5, Color.FromArgb(0, 0, 0, 100)));
        amount.Opacity = 0;

        Animate(border, TweenValue.Of(amount), Composition.Offset).Seek(100);
        var end = Assert.IsType<LinearGradientBrush>(border.Background);

        var (red, blue) = (Color.FromRgb(132, 32, 32), Color.FromRgb(32, 32, 132));
        Assert.Equal([(0, red), (.5, red), .. Enumerable.Repeat((.5, blue), stopsAtTheEdge - 1), (1, blue)], end.GradientStops.Select(stop => (stop.Offset, stop.Color)));
    }

    [AvaloniaFact]
    public void AColorOffsetOntoASolidBrushIsAColorSum()
    {
        var border = new Border { Background = new SolidColorBrush(Color.FromRgb(100, 50, 0)) };
        var glow = Animate(border, "rgba(32,64,96,0)", Composition.Offset);

        glow.Seek(50);
        var mid = Assert.IsType<SolidColorBrush>(border.Background);
        glow.Seek(100);

        Assert.Same(mid, border.Background);
        Assert.Equal((Color.FromRgb(132, 114, 96), 1d), (mid.Color, mid.Opacity));
    }

    [AvaloniaFact]
    public void AGradientOffsetOntoASolidBrushGivesItTheGradientsShapeAndAddsItsStops()
    {
        var border = new Border { Background = new SolidColorBrush(Color.FromRgb(100, 0, 0)) };
        var amount = Linear(new(0, 0), new(1, 0), (0, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(0, 0, 0, 100)));
        var glow = Animate(border, TweenValue.Of(amount), Composition.Offset);

        glow.Seek(50);
        var mid = Assert.IsType<LinearGradientBrush>(border.Background);
        var midEnd = mid.EndPoint;
        glow.Seek(100);
        var end = Assert.IsType<LinearGradientBrush>(border.Background);

        Assert.Equal(new RelativePoint(.5, 0, RelativeUnit.Relative), midEnd);
        Assert.Equal((new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(1, 0, RelativeUnit.Relative)), (end.StartPoint, end.EndPoint));
        Assert.Equal(1, end.Opacity);
        Assert.Equal([(0, Color.FromRgb(100, 0, 0)), (1, Color.FromRgb(100, 0, 100))], end.GradientStops.Select(stop => (stop.Offset, stop.Color)));
    }

    [AvaloniaFact]
    public void AnAdditiveGradientOntoASolidBrushGivesTheBaseItsShapeAndEndsWithTheLiveAmountOnTop()
    {
        var border = new Border { Background = new SolidColorBrush(Color.FromRgb(100, 0, 0)) };
        Animate(border, new TweenValue[] { "rgba(20,20,20,0)", "rgba(20,20,20,0)" }, Composition.Offset, duration: 200).Seek(100);
        var to = Linear(new(0, 0), new(1, 0), (0, Color.FromRgb(0, 100, 200)), (1, Color.FromRgb(200, 100, 0)));
        var tint = Animate(border, TweenValue.Of(to), Composition.Additive);

        tint.Seek(50);
        var mid = Assert.IsType<LinearGradientBrush>(border.Background);
        var midStops = mid.GradientStops.Select(stop => (stop.Offset, stop.Color)).ToArray();
        tint.Seek(100);
        var end = Assert.IsType<LinearGradientBrush>(border.Background);

        Assert.Equal([(0, Color.FromRgb(70, 70, 120)), (1, Color.FromRgb(170, 70, 20))], midStops);
        Assert.Equal(Geometry(to), Geometry(end));
        Assert.Equal(1, end.Opacity);
        Assert.Equal([(0, Color.FromRgb(20, 120, 220)), (1, Color.FromRgb(220, 120, 20))], end.GradientStops.Select(stop => (stop.Offset, stop.Color)));
    }

    [AvaloniaFact]
    public void ARetargetDuringAGradientOffsetEndsWithTheAmountOnTop()
    {
        var border = new Border { Background = Linear(new(0, 0), new(1, 0), (0, Colors.Black), (1, Colors.Black)) };
        var lift = Color.FromArgb(0, 20, 20, 20);
        var amount = Linear(new(0, 0), new(0, 0), (0, lift), (1, lift));
        amount.Opacity = 0;
        border.Animate(new() { ["Background"] = TweenValue.Of(amount), Duration = 400, Ease = "linear", Composition = Composition.Offset });
        Frames.Advance(100, 16);

        var to = Linear(new(0, 0), new(1, 0), (0, Color.FromRgb(100, 100, 100)), (1, Color.FromRgb(200, 200, 200)));
        border.Animate(new() { ["Background"] = TweenValue.Of(to), Duration = 200, Ease = "linear", Composition = Composition.Additive });
        RunUntil(() => Presto.Engine._head == null);

        var end = Assert.IsType<LinearGradientBrush>(border.Background);
        Assert.Equal([Color.FromRgb(120, 120, 120), Color.FromRgb(220, 220, 220)], end.GradientStops.Select(stop => stop.Color));
    }

    private static Animation Animate(Border border, TweenValue value, Composition composition, double duration = 100) =>
        border.Animate(new() { ["Background"] = value, Duration = duration, Ease = "linear", Composition = composition, Autoplay = false });

    private static object Geometry(IBrush brush) => brush switch
    {
        LinearGradientBrush linear => (linear.StartPoint, linear.EndPoint),
        RadialGradientBrush radial => (radial.Center, radial.GradientOrigin, radial.RadiusX, radial.RadiusY),
        _ => throw new ArgumentException(null, nameof(brush)),
    };

    private static LinearGradientBrush Linear(Point start, Point end, params (double Offset, Color Color)[] stops)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(start, RelativeUnit.Relative),
            EndPoint = new RelativePoint(end, RelativeUnit.Relative),
        };
        foreach (var (offset, color) in stops)
            brush.GradientStops.Add(new GradientStop(color, offset));
        return brush;
    }
}
