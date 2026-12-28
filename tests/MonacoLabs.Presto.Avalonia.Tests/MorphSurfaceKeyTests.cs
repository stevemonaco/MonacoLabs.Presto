using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>A 40x40 piece at (10, 10) of a 200x60 content and an 80x80 one at (20, 20) of a 300x160 content, in a centered surface.</summary>
public sealed class MorphSurfaceKeyTests : MorphSurfaceTestBase
{
    private static readonly Rect s_small = new(110, 10, 40, 40);
    private static readonly Rect s_large = new(70, 20, 80, 80);

    [AvaloniaFact]
    public void APieceWithAKeyInBothContentsGlidesOnTheShapesSpringAndLandsExactly()
    {
        var (from, to) = (Piece(10, 40), Piece(20, 80));
        var surface = ShowSurface(Small(from));
        surface.Content = Large(to);
        Tick();
        AssertClose(s_small, Drawn(surface));

        for (var i = 0; i < 20; i++)
        {
            Run(1);
            var drawn = Drawn(surface);
            var share = (Shape(surface).Bounds.Width - 200) / 100;
            AssertClose(new Rect(110 - (40 * share), 10 + (10 * share), 40 + (40 * share), 40 + (40 * share)), drawn);
            Assert.Equal(1, ViewOf(surface).Opacity);
            Assert.Null(ViewOf(surface).Effect);
            Assert.Equal(0, to.Opacity);
            Assert.True(from.Opacity == 0 || !from.IsAttachedToVisualTree());
        }
        Land(surface);

        AssertClose(s_large, WindowRect(to, WindowOf(surface)));
        AssertReleased(from, to);
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight, FlowDirection.RightToLeft)]
    [InlineData(FlowDirection.RightToLeft, FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft, FlowDirection.RightToLeft)]
    public void APieceStandsWhereItsElementWasDrawnUnderEitherFlowDirection(FlowDirection direction, FlowDirection contentDirection)
    {
        var (from, to) = (Edged(Piece(10, 40)), Edged(Piece(20, 80)));
        var surface = ShowSurface(Small(from), HorizontalAlignment.Left);
        var window = WindowOf(surface);
        (window.FlowDirection, ((Panel)surface.Content!).FlowDirection) = (direction, contentDirection);
        Tick();
        var stood = (Extent(window, Colors.Red), Extent(window, Colors.Blue));

        var next = Large(to);
        next.FlowDirection = contentDirection;
        surface.Content = next;
        Tick();

        Assert.NotNull(stood.Item1);
        Assert.Equal(stood, (Extent(window, Colors.Red), Extent(window, Colors.Blue)));

        // The left half in blue tells a mirrored picture from a right one.
        static Border Edged(Border piece)
        {
            piece.Child = new Border { Width = piece.Width / 2, Background = Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Left };
            piece.Background = Brushes.Red;
            return piece;
        }
    }

    [AvaloniaFact]
    public void AKeySetInATemplateGlides()
    {
        var view = new MorphSurfaceXamlView();
        view.Surface.Content = "pill";
        Show(view);
        Tick();

        view.Surface.Content = 1;
        Tick();
        Run(4);

        Assert.InRange(ViewOf(view.Surface).Bounds.Height, 1, 59);
        Land(view.Surface);
    }

    [AvaloniaFact]
    public void TheArrivingPieceIsWhatIsDrawnAndItsContentFadesAroundIt()
    {
        var surface = ShowSurface(Small(Piece(10, 40, Brushes.Blue)));
        surface.Content = Large(Piece(20, 80, Brushes.Red));
        Tick();
        var red = (byte[] pixels) => Enumerable.Range(0, pixels.Length / 4).Count(i => pixels[i * 4] > 250 && pixels[(i * 4) + 1] < 5 && pixels[(i * 4) + 2] < 5);
        Assert.InRange(red(Capture(surface)), 1500, 1700);

        Run(4);
        var half = Drawn(surface);
        Assert.InRange(Slots(surface)[1].Opacity, .01, .99);
        Assert.InRange(red(Capture(surface)), .9 * half.Width * half.Height, 1.1 * half.Width * half.Height);
    }

    [AvaloniaFact]
    public void PiecesOfDifferentShapesGrowByTheirHeightFromTheTopLeftCorner()
    {
        var surface = ShowSurface(Small(Piece(10, 40)));
        var wide = Piece(20, 80);
        wide.Width = 160;

        surface.Content = Large(wide);
        Tick();
        AssertClose(new Rect(110, 10, 80, 40), Drawn(surface));
        Land(surface);
        AssertClose(new Rect(70, 20, 160, 80), WindowRect(wide, WindowOf(surface)));
    }

    [AvaloniaFact]
    public void AKeyOnOneSideOnlyFadesWithItsContent()
    {
        var (from, to) = (Piece(10, 40, key: "old"), Piece(20, 80, key: "new"));
        var surface = ShowSurface(Small(from));
        surface.Content = Large(to);
        Tick();
        Run(4);

        Assert.Empty(Views(surface));
        Assert.Equal((1d, 1d), (from.Opacity, to.Opacity));
        Assert.All(Slots(surface), slot => Assert.InRange(slot.Opacity, .01, .99));
        Land(surface);
        AssertReleased(from, to);
    }

    [AvaloniaFact]
    public void TheFirstOfTwoPiecesWithOneKeyGlidesAndTheOtherFades()
    {
        var (first, second) = (Piece(20, 80), Piece(120, 80));
        var from = Piece(10, 40);
        var surface = ShowSurface(Small(from, Piece(100, 40)));
        surface.Content = Large(first, second);
        Tick();
        AssertClose(s_small, Drawn(surface));
        Run(4);

        Assert.Equal((0d, 1d), (first.Opacity, second.Opacity));
        Land(surface);
        AssertReleased(first, second);
    }

    [AvaloniaFact]
    public void KeysInsideAKeyedElementOrANestedSurfaceAreNotLookedFor()
    {
        var inside = Piece(0, 20, key: "inside");
        var keyed = Piece(10, 40, key: "outside");
        keyed.Child = inside;
        var nested = new MorphSurface { Content = Small(Piece(10, 40, key: "nested")) };
        var surface = ShowSurface(Small(keyed, nested));

        surface.Content = Large(Piece(20, 80, key: "inside"), Piece(120, 80, key: "nested"));
        Tick();

        Assert.Empty(Views(surface));
    }

    [AvaloniaFact]
    public void AnInterruptedGlideGoesOnFromWhereThePieceIsDrawnAtItsSpeed()
    {
        var surface = ShowSurface(Small(Piece(10, 40)));
        surface.Content = Large(Piece(20, 80));
        Tick();
        Run(4);
        var before = Drawn(surface);
        Run(1);
        var last = Drawn(surface);

        var third = Piece(30, 120);
        surface.Content = Content(380, 200, third);
        Tick();
        AssertClose(last, Drawn(surface));
        Run(1);
        var after = Drawn(surface);

        // The first frame of a retarget covers 28 ms (CORE-TIMER-037).
        Assert.InRange((after.Height - last.Height) / (last.Height - before.Height), 28d / 16, 3);
        Assert.InRange((after.X - last.X) / (last.X - before.X), 28d / 16, 3);
        Land(surface);
        AssertClose(new Rect(40, 30, 120, 120), WindowRect(third, WindowOf(surface)));
        AssertReleased(third);
    }

    [AvaloniaFact]
    public void AnInterruptionByAContentWithoutTheKeyFadesThePieceFromWhereItIsDrawn()
    {
        var to = Piece(20, 80);
        var surface = ShowSurface(Small(Piece(10, 40)));
        surface.Content = Large(to);
        Tick();
        Run(5);
        var last = Drawn(surface);

        surface.Content = Content(240, 60);
        Tick();
        AssertClose(last, Drawn(surface));
        Assert.Equal(1, ViewOf(surface).Opacity);
        Run(4);
        Assert.InRange(ViewOf(surface).Opacity, .01, .99);
        Assert.Equal(0, to.Opacity);

        var opacity = ViewOf(surface).Opacity;
        last = Drawn(surface);
        var back = Piece(10, 40);
        surface.Content = Small(back);
        Tick();
        AssertClose(last, Drawn(surface));
        Assert.Equal(opacity, ViewOf(surface).Opacity, .01);
        Land(surface);
        AssertClose(s_small, WindowRect(back, WindowOf(surface)));
        AssertReleased(to, back);
    }

    [AvaloniaFact]
    public void ThePieceOfAContentWithoutACounterpartIsGoneWhenItsFadeEnds()
    {
        var to = Piece(20, 80);
        var surface = ShowSurface(Small(Piece(10, 40)));
        surface.Content = Large(to);
        Tick();
        Run(5);

        surface.Content = Content(240, 60);
        Land(surface);
        AssertReleased(to);
    }

    [AvaloniaFact]
    public void AnElementWithoutASizeIsNoCounterpart()
    {
        var surface = ShowSurface(Small(Piece(10, 40)));
        surface.Content = Large(Piece(20, 80));
        Tick();
        Run(5);

        surface.Content = Small(Piece(10, 0));
        Tick();
        Run(4);
        Assert.InRange(ViewOf(surface).Opacity, .01, .99);
        Land(surface);
    }

    [AvaloniaFact]
    public void GoingBackToTheFirstContentMidGlideTurnsThePieceAround()
    {
        var (from, to) = (Piece(10, 40), Piece(20, 80));
        var first = Small(from);
        var surface = ShowSurface(first);
        surface.Content = Large(to);
        Tick();
        Run(5);
        var last = Drawn(surface);

        surface.Content = first;
        Tick();
        AssertClose(last, Drawn(surface));
        Assert.Equal((0d, 0d), (from.Opacity, to.Opacity));
        Land(surface);
        AssertClose(s_small, WindowRect(from, WindowOf(surface)));
        AssertReleased(from, to);
    }

    [AvaloniaFact]
    public void AContentReplacedBeforeItIsLaidOutLeavesTheGlideToTheNext()
    {
        var surface = ShowSurface(Small(Piece(10, 40)));
        surface.Content = Content(100, 100);
        surface.Content = Large(Piece(20, 80));
        Tick();

        AssertClose(s_small, Drawn(surface));
    }

    [AvaloniaFact]
    public void APieceThatArrivesBeforeItsContentWaitsForItAtFullOpacity()
    {
        var to = Piece(20, 80);
        var surface = ShowSurface(Small(Piece(10, 40)));
        surface.Motion = Presto.Build().Duration(50);
        surface.Content = Large(to);
        Tick();
        Run(6);

        Assert.InRange(Slots(surface)[^1].Opacity, .01, .99);
        AssertClose(s_large, Drawn(surface));
        Assert.Equal(1, ViewOf(surface).Opacity);
        Land(surface);
        AssertReleased(to);
    }

    [AvaloniaFact]
    public void AGlideReplacesTheEntranceOfThePiece()
    {
        var to = Piece(20, 80);
        Presence.SetArrive(to, Presto.Build().Opacity(from: 0, to: 1).X(from: 50, to: 0).Duration(5000));
        var surface = ShowSurface(Small(Piece(10, 40)));
        surface.Content = Large(to);
        Land(surface);

        AssertReleased(to);
        Assert.Equal(Matrix.Identity, to.RenderTransform?.Value ?? Matrix.Identity);
    }

    [AvaloniaFact]
    public void UnderReducedMotionPiecesCrossFadeWithTheirContents()
    {
        Presto.Defaults.ReducedMotion = true;
        var (from, to) = (Piece(10, 40), Piece(20, 80));
        var surface = ShowSurface(Small(from));
        surface.Content = Large(to);
        Tick();
        Run(3);

        Assert.Empty(Views(surface));
        Assert.Equal((1d, 1d), (from.Opacity, to.Opacity));
        Assert.All(Slots(surface), slot => Assert.InRange(slot.Opacity, .01, .99));
    }

    [AvaloniaFact]
    public void DetachingMidGlideShowsThePieceAtRest()
    {
        var (from, to) = (Piece(10, 40), Piece(20, 80));
        var surface = ShowSurface(Small(from));
        surface.Content = Large(to);
        Tick();
        Run(4);

        ((Panel)surface.Parent!).Children.Clear();
        Frames.Advance(Frame);
        Assert.Empty(Views(surface));
        AssertReleased(from, to);
    }

    private void AssertReleased(params Control[] pieces)
    {
        Frames.Advance(Frame);
        Assert.False(Presto.Engine._hasChildren);
        Assert.All(pieces, piece => Assert.Equal(1, piece.Opacity));
        Assert.All(pieces, piece => Assert.False(piece.IsAnimating(Visual.OpacityProperty)));
    }

    private static void AssertClose(Rect expected, Rect actual)
    {
        Assert.Equal(expected.X, actual.X, .01);
        Assert.Equal(expected.Y, actual.Y, .01);
        Assert.Equal(expected.Width, actual.Width, .01);
        Assert.Equal(expected.Height, actual.Height, .01);
    }

    private static Panel Small(params Control[] pieces) => Content(200, 60, pieces);

    private static Panel Large(params Control[] pieces) => Content(300, 160, pieces);

    private static Panel Content(double width, double height, params Control[] pieces)
    {
        var content = new Panel { Width = width, Height = height };
        content.Children.AddRange(pieces);
        return content;
    }

    /// <summary>A square <paramref name="size"/> wide, as far from the top as from the left.</summary>
    private static Border Piece(double left, double size, IBrush? background = null, string key = "cover")
    {
        var piece = new Border
        {
            Width = size,
            Height = size,
            Margin = new Thickness(left, left is 100 or 120 ? 10 : left, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Background = background,
        };
        MorphSurface.SetKey(piece, key);
        return piece;
    }

    private static List<Image> Views(MorphSurface surface) => Shape(surface).Child!.GetVisualChildren().OfType<Image>().ToList();

    private static Image ViewOf(MorphSurface surface) => Assert.Single(Views(surface));

    private static Rect Drawn(MorphSurface surface) => WindowRect(ViewOf(surface), WindowOf(surface));

    protected override void Land(MorphSurface surface)
    {
        base.Land(surface);
        Assert.Empty(Views(surface));
    }
}
