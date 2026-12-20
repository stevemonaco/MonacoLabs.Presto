using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>Snapshots shown in place of live content draw at their real size on a scaled display.</summary>
public sealed class SnapshotScalingTests : BridgeTestBase
{
    private const double Scaling = 1.25;

    private static void AssertSameInk(PixelRect expected, PixelRect actual)
    {
        Assert.InRange(actual.X, expected.X - 1, expected.X + 1);
        Assert.InRange(actual.Y, expected.Y - 1, expected.Y + 1);
        Assert.InRange(actual.Right, expected.Right - 1, expected.Right + 1);
        Assert.InRange(actual.Bottom, expected.Bottom - 1, expected.Bottom + 1);
    }

    private static Window ShowScaled(Control content)
    {
        var window = new Window { Content = content, Width = 300, Height = 120, Background = Brushes.White };
        window.SetRenderScaling(Scaling);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [AvaloniaTheory]
    [InlineData(TextPieces.None, false)]
    [InlineData(TextPieces.Chars, false)]
    [InlineData(TextPieces.Chars, true)]
    public void AnExitGhostDrawsWhereAndAsLargeAsTheElementDid(TextPieces pieces, bool glyphs)
    {
        Control block = glyphs
            ? new AnimatedText { Text = "layouts", FontSize = 40, Foreground = Brushes.Black, [TextReveal.PiecesProperty] = pieces }
            : new TextBlock { Text = "layouts", FontSize = 40, Foreground = Brushes.Black, [TextReveal.PiecesProperty] = pieces };
        Presence.SetExit(block, Presto.Build().Opacity(to: 0).Duration(100000).Ease("linear"));
        var window = ShowScaled(new StackPanel { Children = { block } });
        var live = Ink(window);

        ((Panel)window.Content!).Children.Remove(block);
        Dispatcher.UIThread.RunJobs();

        AssertSameInk(live, Ink(window));
    }

    [AvaloniaFact]
    public void AThemeRevealStartsFromThePictureThatWasOnScreen()
    {
        var content = new Border { Background = Brushes.White, Child = new TextBlock { Text = "theme", FontSize = 40, Foreground = Brushes.Black } };
        var window = ShowScaled(content);
        var live = Ink(window);

        Recipes.ThemeReveal(window, () => ((TextBlock)content.Child!).Foreground = Brushes.White, duration: 100000);
        Dispatcher.UIThread.RunJobs();

        AssertSameInk(live, Ink(window));
    }

    [AvaloniaFact]
    public void AFilteredDrawingDrawsWhereAndAsLargeAsItsPlainDraw()
    {
        var image = new FilteredImage { Source = InsetDrawing(Brushes.Black), Stretch = Stretch.UniformToFill };
        var window = ShowScaled(new Border { Width = 160, Height = 100, ClipToBounds = true, Child = image });
        var plain = Ink(window);

        image.Grayscale = 1;
        Dispatcher.UIThread.RunJobs();

        AssertSameInk(plain, Ink(window));
    }

    [AvaloniaFact]
    public void AnInterruptedTransitionStartsFromThePictureThatWasOnScreen()
    {
        var image = new FilteredImage { Source = InsetDrawing(Brushes.Black), Stretch = Stretch.UniformToFill };
        var window = ShowScaled(new Border { Width = 160, Height = 100, ClipToBounds = true, Child = image });
        var live = Ink(window);
        var slow = Presto.Build().Duration(100000).Ease("linear");

        image.TransitionTo(InsetDrawing(Brushes.Transparent), ImageTransitionKind.Wipe, slow);
        Dispatcher.UIThread.RunJobs();
        image.TransitionTo(InsetDrawing(Brushes.Transparent), ImageTransitionKind.Wipe, slow);
        Dispatcher.UIThread.RunJobs();

        AssertSameInk(live, Ink(window));
    }

    // A transparent frame around the ink makes UniformToFill crop the drawing, so its raster has a source rect of its own.
    private static DrawingImage InsetDrawing(IBrush ink) => new(new DrawingGroup
    {
        Children =
        {
            new GeometryDrawing { Brush = Brushes.Transparent, Geometry = new RectangleGeometry(new Rect(0, 0, 100, 50)) },
            new GeometryDrawing { Brush = ink, Geometry = new RectangleGeometry(new Rect(20, 10, 60, 30)) },
        },
    });
}
