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
}
