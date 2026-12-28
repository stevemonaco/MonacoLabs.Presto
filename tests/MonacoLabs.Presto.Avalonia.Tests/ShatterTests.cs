using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Text;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Recipes.Shatter"/>: the shards it puts on the overlay, how they fly, re-form and leave, and its reduced form.</summary>
public sealed class ShatterTests : BridgeTestBase
{
    [AvaloniaFact]
    public void ShardsCoverTheLettersOnTheOverlayInTheBlocksForeground()
    {
        var block = Shown("OB");
        var overlay = OverlayLayer.GetOverlayLayer(block)!;
        var letters = InWindow(block, Letters(block));

        var shatter = Recipes.Shatter(block, count: 6);
        var shards = Shards(block);
        overlay.UpdateLayout();

        Assert.Equal(12, shards.Length);
        Assert.All(shards, s => Assert.Same(block.Foreground, s.Fill));
        AssertCovers(letters, shards, 0.5);
        Frames.Advance(16, 1);
        Assert.Equal(0, block.Opacity);
        RunUntil(() => shatter.Completed);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShardsCoverTheLettersInTheNearestOverlayLayer(bool zoomed)
    {
        var block = new TextBlock { Text = "OB", FontSize = 40 };
        var (window, _, manager) = ShowNested(block, zoomed);
        var letters = InWindow(block, Letters(block));

        Recipes.Shatter(block).Pause();
        window.UpdateLayout();

        var shards = Shards(block);
        Assert.All(shards, s => Assert.Contains(manager, s.GetVisualAncestors()));
        AssertCovers(letters, shards, 1);
        Assert.Empty(OverlayLayer.GetOverlayLayer(window)!.Children);
    }

    [AvaloniaFact]
    public void ShardsFlyApartSpinningAndCompletingRemovesThemLeavingTheBlockHidden()
    {
        var block = Shown("O");
        var shatter = Recipes.Shatter(block, seed: 3);
        var shards = Shards(block);
        Frames.Advance(Recipes.Tokens.Medium / 2, 5);

        Assert.All(shards, s => Assert.NotEqual(0, Value(s, "Rotate")));
        RunUntil(() => shatter.Completed);
        Assert.Empty(OverlayLayer.GetOverlayLayer(block)!.Children);
        Assert.Equal(0, block.Opacity);
    }

    [AvaloniaFact]
    public void ReversedTheShardsReformOnTheirSlotsAndTheBlockComesBack()
    {
        var block = Shown("O");
        var shatter = Recipes.Shatter(block);
        var shards = Shards(block);
        Frames.Advance(Recipes.Tokens.Medium / 2, 5);
        Assert.Contains(shards, s => Value(s, "X") != 0);

        shatter.Reverse();
        RunUntil(() => shatter.Completed);
        Assert.All(shards, s =>
        {
            Assert.Equal(0, Value(s, "X"), 0.01);
            Assert.Equal(0, Value(s, "Y"), 0.01);
            Assert.Equal(0, Value(s, "Rotate"), 0.01);
            Assert.Equal(1, Value(s, "Scale"), 0.01);
            Assert.Equal(1, s.Opacity, 0.01);
        });
        Assert.Empty(OverlayLayer.GetOverlayLayer(block)!.Children);
        Assert.Equal(1, block.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(1200d)]
    public void TheShardsFlyOverTheDurationAndStayVisibleLateInTheFlight(double? duration)
    {
        var block = Shown("O");
        var shatter = Recipes.Shatter(block, duration: duration);
        var shards = Shards(block);
        var span = duration ?? Recipes.Tokens.Medium;

        Assert.Equal(span, shatter.Duration, 1);
        Frames.Advance(span * 0.8, 10);
        Assert.All(shards, s => Assert.True(s.Opacity > 0));
        RunUntil(() => shatter.Completed);
    }

    [AvaloniaFact]
    public void ShatteringAgainMidShatterCompletesTheFirst()
    {
        var block = Shown("O");
        var first = Recipes.Shatter(block);
        Frames.Advance(100, 10);
        var second = Recipes.Shatter(block);

        Assert.True(first.Completed);
        Assert.Single(OverlayLayer.GetOverlayLayer(block)!.Children);
        RunUntil(() => second.Completed);
        Assert.Empty(OverlayLayer.GetOverlayLayer(block)!.Children);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShatteringMidTypewriterOrRollDigitsCompletesItFirst(bool roll)
    {
        var block = Shown("12");
        var first = roll ? Recipes.RollDigits(block, 34) : Recipes.Typewriter(block, charDelay: 200);
        Frames.Advance(100, 10);
        Assert.False(first.Completed);

        var shatter = Recipes.Shatter(block);

        Assert.True(first.Completed);
        Assert.Equal(roll ? "34" : "12", block.Text);
        Assert.NotEmpty(Shards(block));
        RunUntil(() => shatter.Completed);
        Assert.Empty(OverlayLayer.GetOverlayLayer(block)!.Children);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelingRemovesTheShards(bool revert)
    {
        var block = Shown("O😀");
        block.Opacity = 0.8;
        var shatter = Recipes.Shatter(block);
        var snapshot = (Bitmap)Assert.Single(GhostImages(block)).Source!;
        Frames.Advance(100, 10);

        if (revert)
            shatter.Revert();
        else
            shatter.Cancel();

        Assert.Empty(OverlayLayer.GetOverlayLayer(block)!.Children);
        Assert.Throws<ObjectDisposedException>(() => snapshot.PixelSize);
        Assert.Equal(revert ? 0.8 : 0, block.Opacity);
    }

    [AvaloniaFact]
    public void ReducedFadesTheBlockWithoutShards()
    {
        var block = Shown("O");
        Presto.Defaults.ReducedMotion = true;
        var shatter = Recipes.Shatter(block);

        Assert.Empty(OverlayLayer.GetOverlayLayer(block)!.Children);
        Assert.Equal(Recipes.Tokens.Short, shatter.Duration, 1);
        RunUntil(() => shatter.Completed);
        Assert.Equal(0, block.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AHeldShatterDrawsWhateverItIsSoughtToAfterItCompletes(bool synced, bool reduced)
    {
        var block = Shown("O😀");
        Presto.Defaults.ReducedMotion = reduced;
        var shatter = Recipes.Shatter(block, seed: 3, hold: true);
        var player = synced ? Presto.CreateTimeline().Sync(shatter, 100) : shatter;

        AssertSeekable(player, synced ? 50 : 0, () => $"{block.Opacity:F3} {Host(block)?.Opacity:F3} " + string.Join(" | ",
            Host(block)?.Children.Select(s => $"{Value(s, "X"):F1},{Value(s, "Y"):F1} {Value(s, "Rotate"):F1} {Value(s, "Scale"):F2} {s.Opacity:F2}") ?? []));

        Assert.Equal(reduced, Host(block) is null);
        Assert.Equal(1, block.Opacity);
        if (!reduced)
            Assert.Equal(0, Host(block)!.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldShatterLeavesTheBlockToItsSequenceUntilItStarts(bool reduced)
    {
        var block = Shown("O");
        block.Opacity = 0;
        Presto.Defaults.ReducedMotion = reduced;
        var shatter = Recipes.Shatter(block, hold: true);
        var outer = Presto.CreateTimeline()
            .Add(block, b => b.Opacity(from: 0, to: 1).Duration(400).Ease("linear"), 100)
            .Sync(shatter, 1000);
        outer.Pause();

        for (var i = 0; i < 2; i++)
        {
            outer.Seek(0);
            Assert.Equal(0, block.Opacity);
            outer.Seek(300);
            Assert.Equal(0.5, block.Opacity, 0.01);
            outer.Seek(900);
            Assert.Equal(1, block.Opacity);
            outer.Seek(outer.Duration);
            Assert.Equal(0, block.Opacity);
        }
        outer.Seek(900);
        Assert.Equal(1, block.Opacity);
    }

    [AvaloniaFact]
    public void AHeldShattersShardsStayOnTheLettersInAScaledViewboxThatIsResized()
    {
        var block = new TextBlock { Text = "OB", FontSize = 40 };
        var box = new Viewbox { Child = block, Width = 190 };
        Show(box);
        var shatter = Recipes.Shatter(block, hold: true);
        shatter.Pause();
        shatter.Seek(shatter.Duration);

        box.Width = 100;
        Dispatcher.UIThread.RunJobs();
        shatter.Seek(0);

        // Avalonia translates a point between two scaled branches wrongly, so both are measured in the window.
        var slots = Letters(block);
        var letters = InWindow(block, slots);
        Assert.True(letters.Width > 1.5 * slots.Width);
        AssertCovers(letters, Host(block)!.Children.OfType<Path>(), 0.1);
    }

    [AvaloniaFact]
    public void AHeldShattersShardsFlyOutOfTheBlock()
    {
        var block = new TextBlock { Text = "O", FontSize = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var window = Show(block);
        window.Background = Brushes.White;
        var shatter = Recipes.Shatter(block, seed: 3, hold: true);
        shatter.Pause();
        shatter.Seek(shatter.Duration / 8);
        window.UpdateLayout();

        var ink = Ink(window);
        Assert.True(ink.Width > 0);
        Assert.False(new Rect(block.TranslatePoint(default, window)!.Value, block.Bounds.Size).Inflate(1).Contains(ink.ToRect(1)));
    }

    [AvaloniaFact]
    public void AHeldShatterOfABlockInNoWindowCompletesAtOnce()
    {
        var block = new TextBlock { Text = "O", FontSize = 40 };

        var shatter = Recipes.Shatter(block, hold: true);

        Assert.True(shatter.Completed);
        Assert.Equal(0, block.Opacity);
        shatter.Revert();
        Assert.Equal(1, block.Opacity);
    }

    private static Canvas? Host(TextBlock block) => AdornerLayer.GetAdornerLayer(block)!.Children.OfType<Canvas>().SingleOrDefault(c => AdornerLayer.GetAdornedElement(c) == block);

    private static TextBlock Shown(string text)
    {
        var block = new TextBlock { Text = text, FontSize = 40, Foreground = Brushes.Teal };
        Show(block);
        return block;
    }

    private static Path[] Shards(TextBlock block) =>
        OverlayLayer.GetOverlayLayer(block)!.Children.SelectMany(c => c.GetVisualDescendants()).OfType<Path>().ToArray();

    private static Rect InWindow(Visual visual, Rect bounds)
    {
        var window = TopLevel.GetTopLevel(visual)!;
        return new(visual.TranslatePoint(bounds.TopLeft, window)!.Value, visual.TranslatePoint(bounds.BottomRight, window)!.Value);
    }

    private static void AssertCovers(Rect letters, IEnumerable<Path> shards, double precision)
    {
        var covered = shards.Select(s => InWindow(s, s.Data!.Bounds)).Aggregate((a, b) => a.Union(b));
        Assert.Equal(letters.X, covered.X, precision);
        Assert.Equal(letters.Y, covered.Y, precision);
        Assert.Equal(letters.Right, covered.Right, precision);
        Assert.Equal(letters.Bottom, covered.Bottom, precision);
    }

    /// <summary>The union of the block's glyph outlines, each on its character's slot, in the block's coordinates.</summary>
    private static Rect Letters(TextBlock block)
    {
        var split = PrestoAvalonia.SplitText(block, new() { Words = null, Chars = new() });
        try
        {
            return split.Chars.Select((c, i) => PrestoAvalonia.GlyphOutline(block, i).Bounds.Translate(split.SlotOf(c).Position)).Aggregate((a, b) => a.Union(b));
        }
        finally
        {
            split.Revert();
        }
    }

    private static double Value(Control control, string property) => Convert.ToDouble(Presto.Get(control, property, withUnit: false));
}
