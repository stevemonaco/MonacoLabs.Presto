using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Shine"/>: where the band is drawn, what clips it, and how a tilted control moves and fades it.</summary>
public sealed class ShineTests : BridgeTestBase
{
    // An opaque white band with hard transparent ends, 40 of the 200 DIPs wide.
    private static Shine Band() => new()
    {
        Width = 200, Height = 100, Angle = 0, Band = .2,
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        Stops = [new(Color.FromArgb(0, 255, 255, 255), 0), new(Colors.White, 0), new(Colors.White, 1), new(Color.FromArgb(0, 255, 255, 255), 1)],
    };

    [AvaloniaTheory]
    [InlineData(0, 0, 0)]
    [InlineData(.5, 80, 120)]
    [InlineData(.25, 20, 60)]
    [InlineData(1, 0, 0)]
    public void PositionMovesTheBandFromOutsideOneEdgeToOutsideTheOther(double position, int left, int right)
    {
        var shine = Band();
        var window = ShowOnBlack(shine);
        shine.Position = position;

        AssertLit(window, 50, left, right);
    }

    [AvaloniaFact]
    public void TheAngleTurnsTheBand()
    {
        var shine = Band();
        shine.Angle = 90;
        var window = ShowOnBlack(shine);

        using var frame = window.CaptureRenderedFrame()!;
        Assert.True(Lightness(frame, 10, 50) > 200 && Lightness(frame, 190, 50) > 200);
        Assert.True(Lightness(frame, 100, 30) < 20 && Lightness(frame, 100, 70) < 20);
    }

    [AvaloniaFact]
    public void ARepeatedBandCoversTheWholeShine()
    {
        var shine = Band();
        shine.SpreadMethod = GradientSpreadMethod.Repeat;
        shine.Stops = [new(Colors.White, 0), new(Colors.White, 1)];
        var window = ShowOnBlack(shine);

        AssertLit(window, 50, 0, 200);
    }

    [AvaloniaFact]
    public void CornersAndDataClipTheShine()
    {
        var shine = Band();
        shine.Stops = [new(Colors.White, 0), new(Colors.White, 1)];
        shine.CornerRadius = new CornerRadius(40);
        var window = ShowOnBlack(shine);
        using (var rounded = window.CaptureRenderedFrame()!)
        {
            Assert.True(Lightness(rounded, 3, 3) < 20);
            Assert.True(Lightness(rounded, 100, 50) > 200);
        }

        shine.Data = new EllipseGeometry(new Rect(50, 25, 100, 50));
        Dispatcher.UIThread.RunJobs();
        using var shaped = window.CaptureRenderedFrame()!;

        Assert.True(Lightness(shaped, 45, 50) < 20 && Lightness(shaped, 100, 50) > 200 && Lightness(shaped, 100, 20) < 20);
    }

    [AvaloniaFact]
    public void TheBandStandsWhereItDoesWithoutDataWhateverTheShape()
    {
        var shine = Band();
        shine.Data = new RectangleGeometry(new Rect(90, 20, 110, 60));
        var window = ShowOnBlack(shine);

        AssertLit(window, 50, 90, 120);
    }

    [AvaloniaFact]
    public void TiltOfMovesTheBandWithTheLeanAndRestsItInTheCenter()
    {
        var (window, card, shine) = Tilted(angle: 0);
        Assert.Equal(.5, shine.Position);

        window.MouseMove(new Point(199, 50));
        Frames.Advance(2000, 16);
        // Full tilt rests the band's center on the edge.
        Assert.Equal(.5 + (.99 / 2.4), shine.Position, 3);

        shine.Angle = 90;
        Assert.Equal(.5, shine.Position, 3);
        window.MouseMove(new Point(100, 99));
        Frames.Advance(2000, 16);
        Assert.Equal(.5 + (.98 / 2.4), shine.Position, 3);

        shine.TiltOf = null;
        var before = shine.Position;
        window.MouseMove(new Point(100, 1));
        Frames.Advance(2000, 16);
        Assert.Equal(before, shine.Position);
    }

    [AvaloniaTheory]
    [InlineData(0, 0, 127)]
    [InlineData(.5, 127, 191)]
    [InlineData(1, 255, 255)]
    public void RestOpacityFadesTheShineInWithTheLean(double rest, int flat, int half)
    {
        var (window, _, shine) = Tilted(angle: 90);
        shine.RestOpacity = rest;
        Assert.Equal(flat, LitAt(window, 10, 50), 6.0);

        window.MouseMove(new Point(150, 50));
        Frames.Advance(2000, 16);
        Assert.Equal(half, LitAt(window, 10, 50), 6.0);

        window.MouseMove(new Point(199.9, 50));
        Frames.Advance(2000, 16);
        Assert.Equal(255, LitAt(window, 10, 50), 6.0);
    }

    [AvaloniaFact]
    public void WithoutTiltOfTheShineAlwaysShows()
    {
        var shine = Band();
        shine.RestOpacity = 0;
        var window = ShowOnBlack(shine);

        AssertLit(window, 50, 80, 120);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTiltOfLeavesTheShineAtRest()
    {
        Presto.Defaults.ReducedMotion = true;
        var (window, _, shine) = Tilted(angle: 0);
        shine.RestOpacity = 1;
        window.MouseMove(new Point(199, 50));
        Frames.Advance(2000, 16);

        Assert.Equal(.5, shine.Position);
        AssertLit(window, 50, 80, 120);
    }

    [AvaloniaFact]
    public void TiltOfIsFollowedAgainAfterAReattach()
    {
        var (window, card, shine) = Tilted(angle: 0);
        var root = window.Content;
        window.Content = null;
        window.Content = root;
        Dispatcher.UIThread.RunJobs();

        window.MouseMove(new Point(150, 50));
        Frames.Advance(2000, 16);

        Assert.NotEqual(.5, shine.Position, 3);
    }

    [AvaloniaFact]
    public void ItTakesNoInputAndIsNoAutomationElement()
    {
        var card = new Border { Background = Brushes.Black };
        var shine = Band();
        var window = ShowOnBlack(new Panel { Children = { card, shine } });

        window.CaptureRenderedFrame()?.Dispose();

        Assert.Same(card, window.InputHitTest(new Point(100, 50)));
        Assert.False(ControlAutomationPeer.CreatePeerForElement(shine).IsControlElement());
    }

    [AvaloniaFact]
    public void TheDefaultIsAWhiteGlintInTheCenter()
    {
        var shine = new Shine { Width = 200, Height = 100, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var window = ShowOnBlack(shine);

        Assert.Null(shine.Stops);
        Assert.Equal((.5, .4, 20d, 0d), (shine.Position, shine.Band, shine.Angle, shine.RestOpacity));
        Assert.InRange(LitAt(window, 100, 50), 120, 160);
        Assert.InRange(LitAt(window, 5, 50), 0, 10);
    }

    [AvaloniaFact]
    public void InXamlItFollowsACardTiltedOverItsHost()
    {
        var view = new TiltShineXamlView();
        var window = ShowOnBlack(view);
        var foil = view.FindControl<Shine>("Foil")!;

        window.MouseMove(new Point(280, 100));
        Frames.Advance(2000, 16);

        Assert.Same(view.FindControl<Panel>("Card"), foil.TiltOf);
        Assert.Equal(2, foil.Stops!.Count);
        Assert.InRange(foil.Position, .6, 1);
    }

    [AvaloniaTheory]
    [InlineData(Blend.Normal, 128)]
    [InlineData(Blend.Screen, 191)]
    public void AScreenBandBrightensTheArtBeneathMoreThanANormalOne(Blend blend, int expected)
    {
        var gray = Color.FromRgb(128, 128, 128);
        var shine = Band();
        shine.Stops = [new(gray, 0), new(gray, 1)];
        shine.Blend = blend;
        var art = new Border { Width = 200, Height = 100, Background = new SolidColorBrush(gray), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var window = ShowOnBlack(new Panel { Children = { art, shine } });

        Assert.Equal(expected, LitAt(window, 100, 50), 3.0);
    }

    [AvaloniaFact]
    public void WithoutBlendingSupportABlendedBandDrawsAsNormal()
    {
        List<string> calls = [];
        var shape = new RoundedRect(new Rect(0, 0, 200, 100));

        new ShineDrawOperation(new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Colors.White), null, shape, Blend.Screen, null, default)
            .Render(DistortTests.NoLease.Create(calls));

        Assert.Equal(["DrawRectangle"], calls.Where(call => call != "GetFeature" && !call.StartsWith("get_", StringComparison.Ordinal)));
    }

    [AvaloniaFact]
    public void AShapeNothingDrewBeforeIsDrawnOffTheUIThread()
    {
        var shine = Band();
        shine.Blend = Blend.Screen;
        shine.Data = new GeometryGroup { Children = { new EllipseGeometry(new Rect(50, 25, 100, 50)) } };
        List<string> calls = [];
        var context = DistortTests.NoLease.Create(calls);
        Exception? failed = null;

        var operation = shine.Snapshot(new RoundedRect(new Rect(0, 0, 200, 100)))!;
        var renderThread = new Thread(() => failed = Record.Exception(() => operation.Render(context)));
        renderThread.Start();
        renderThread.Join();

        Assert.Null(failed);
        Assert.Contains("DrawGeometry", calls);
    }

    [AvaloniaFact]
    public void AProgramBandReadsTheLeanOfTiltOfAndFadesWithIt()
    {
        var (window, _, shine) = Tilted(angle: 0);
        shine.ShaderEffect = new ShaderEffect(ShaderProgram.Shader("uniform float2 tilt; half4 main(float2 p) { return half4(0, 0.5 + tilt.x / 2, 0, 1); }"));
        Assert.InRange(LitAt(window, 100, 50), 0, 3);

        shine.RestOpacity = 1;
        Assert.Equal(128, LitAt(window, 100, 50), 3.0);

        window.MouseMove(new Point(199, 50));
        Frames.Advance(2000, 16);
        Assert.InRange(LitAt(window, 100, 50), 245, 255);

        window.MouseMove(new Point(1, 50));
        Frames.Advance(2000, 16);
        Assert.InRange(LitAt(window, 100, 50), 0, 10);
    }

    [AvaloniaFact]
    public void PositionSizeAndTheEffectsOwnUniformsReachTheProgram()
    {
        var shine = Band();
        shine.Position = .25;
        var effect = new ShaderEffect(ShaderProgram.Shader(
            "uniform float level; uniform float position; uniform float2 size; half4 main(float2 p) { return half4(level, position, size.x / 400, 1); }"));
        effect["level"] = .25;
        shine.ShaderEffect = effect;
        var window = ShowOnBlack(shine);
        AssertNear(Color.FromRgb(64, 64, 128), PixelAt(window, 100, 50));

        effect["level"] = .75;
        AssertNear(Color.FromRgb(191, 64, 128), PixelAt(window, 100, 50));

        shine.Position = .5;
        AssertNear(Color.FromRgb(191, 128, 128), PixelAt(window, 100, 50));
        Assert.Equal(0, effect["position"]);
    }

    [AvaloniaFact]
    public void AnUncompiledProgramFallsBackToTheGradientBand()
    {
        var shine = Band();
        shine.ShaderEffect = new ShaderEffect(ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader("half4 main(float2 p) { return half4(0, 0, 1, 1); }")));
        var window = ShowOnBlack(shine);

        AssertLit(window, 50, 80, 120);
    }

    [AvaloniaFact]
    public void AProgramOfAnotherKindIsRejected()
    {
        var shine = Band();

        Assert.Throws<ArgumentException>(() => shine.ShaderEffect = new ShaderEffect(ShaderProgram.ColorFilter(ShaderProgramTests.Invert)));
        Assert.Null(shine.ShaderEffect);
    }

    private static (Window Window, Border Card, Shine Shine) Tilted(double angle)
    {
        var shine = Band();
        shine.Angle = angle;
        // Beside the tilt rather than in it, so the pixels are not turned.
        var card = new Border { Width = 200, Height = 100, Background = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        Tilt.SetEnabled(card, true);
        shine.TiltOf = card;
        return (ShowOnBlack(new Panel { Children = { card, shine } }), card, shine);
    }

    private static Window ShowOnBlack(Control content)
    {
        var window = new Window { Content = content, Width = 300, Height = 200, Background = Brushes.Black };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static double LitAt(Window window, int x, int y) => PixelAt(window, x, y).G;

    private static void AssertLit(Window window, int y, int left, int right)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()!;
        for (var x = 2; x < 200; x += 4)
        {
            if (Math.Abs(x - left) < 3 || Math.Abs(x - right) < 3)
                continue;
            var lit = x > left && x < right;
            Assert.True(lit == Lightness(frame, x, y) > 127, $"at {x} the shine is {(lit ? "missing" : "drawn")}");
        }
    }

    private static int Lightness(Avalonia.Media.Imaging.WriteableBitmap frame, int x, int y)
    {
        using var locked = frame.Lock();
        return System.Runtime.InteropServices.Marshal.ReadByte(locked.Address, (y * locked.RowBytes) + (x * 4) + 1);
    }

    private static Color PixelAt(Window window, int x, int y)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()!;
        using var locked = frame.Lock();
        var at = (y * locked.RowBytes) + (x * 4);
        byte Channel(int i) => System.Runtime.InteropServices.Marshal.ReadByte(locked.Address, at + i);
        return Color.FromRgb(Channel(0), Channel(1), Channel(2));
    }

    private static void AssertNear(Color expected, Color actual) =>
        Assert.True(Math.Abs(expected.R - actual.R) <= 3 && Math.Abs(expected.G - actual.G) <= 3 && Math.Abs(expected.B - actual.B) <= 3,
            $"expected {expected}, got {actual}");
}
