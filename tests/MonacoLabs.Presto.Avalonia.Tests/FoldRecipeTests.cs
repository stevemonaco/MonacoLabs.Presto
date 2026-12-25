using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Recipes.Fold"/> and <see cref="Recipes.FoldOut"/>: the chosen edge stays still, whenever and wherever the element is measured.</summary>
public sealed class FoldRecipeTests : CompositorTestBase
{
    private static readonly RelativePoint[] Origins = [RelativePoint.Center, new(.5, 0, RelativeUnit.Relative), new(10, 5, RelativeUnit.Absolute)];

    public static TheoryData<Edge, AnimationThread, int> Cases =>
    [
        .. from edge in Enum.GetValues<Edge>()
           from thread in new[] { AnimationThread.UIThread, AnimationThread.PreferCompositor }
           from origin in Enumerable.Range(0, Origins.Length)
           select (edge, thread, origin),
    ];

    private static Border Card(int origin, double height = 40) =>
        new() { Width = 60, Height = height, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left, RenderTransformOrigin = Origins[origin] };

    /// <summary>Plays until <paramref name="visual"/> is <paramref name="open"/> or folded, asserting that <paramref name="edge"/> never moves and that it does fold.</summary>
    private void AssertHolds(Visual visual, Edge edge, bool open)
    {
        var size = visual.Bounds.Size;
        var origin = visual.RenderTransformOrigin.ToPixels(size);
        var at = edge switch { Edge.Left => 0, Edge.Right => size.Width, Edge.Top => 0, _ => size.Height };
        var sideways = edge is Edge.Left or Edge.Right;
        var scales = new List<double>();
        for (var frame = 0; frame < 30 && visual.IsAttachedToVisualTree(); frame++)
        {
            var drawn = MirrorOf(visual);
            var (scale, moved, pivot) = sideways ? (drawn.ScaleX, drawn.X, origin.X) : (drawn.ScaleY, drawn.Y, origin.Y);
            Assert.Equal(at, pivot + (scale * (at - pivot)) + moved, .1);
            scales.Add(scale);
            Run(1);
        }
        var middle = scales.Count(scale => scale is > .01 and < .99);
        Assert.True(middle > 5, $"Only {middle} frames fold.");
        Assert.Equal(open ? 0 : 1, scales[0], .5);
        Assert.Equal(open ? 1 : 0, scales[^1], .05);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Cases))]
    public void TheEdgeStaysStillWhateverTheOrigin(Edge edge, AnimationThread thread, int origin)
    {
        var card = Card(origin);
        ShowWhite(card);

        var fold = PrestoAvalonia.Animate(card, Recipes.Fold(edge), thread);
        AssertHolds(card, edge, open: true);
        fold.Revert();

        PrestoAvalonia.Animate(card, Recipes.FoldOut(edge), thread);
        AssertHolds(card, edge, open: false);
    }

    [AvaloniaTheory]
    [InlineData(Edge.Top)]
    [InlineData(Edge.Bottom)]
    public void TheCompositorDrawsTheEdgeStill(Edge edge)
    {
        var card = Card(0);
        ShowWhite(card);
        var slot = SlotOf(card);

        PrestoAvalonia.Animate(card, Recipes.FoldOut(edge), AnimationThread.Compositor);

        for (var frame = 0; frame < 10; frame++)
        {
            Run(1);
            var box = Extent(card, pixel => pixel != Colors.White)!.Value;
            Assert.Equal(edge == Edge.Top ? slot.Top : slot.Bottom, edge == Edge.Top ? box.Top : box.Bottom, 1d);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Cases))]
    public void AnInsertedElementFoldsAboutItsEdgeAndAgainAtAnotherSize(Edge edge, AnimationThread thread, int origin)
    {
        var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = thread };
        ShowWhite(panel);
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var card = Card(origin);
        Presence.SetEnter(card, Recipes.Fold(edge, delay: 32));

        panel.Children.Add(card);
        Tick();
        AssertHolds(card, edge, open: true);

        panel.Children.Remove(card);
        (card.Width, card.Height) = (90, 70);
        panel.Children.Add(card);
        Tick();
        AssertHolds(card, edge, open: true);
        Assert.Empty(log.Entries);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Cases))]
    public void AGhostFoldsAboutItsEdge(Edge edge, AnimationThread thread, int origin)
    {
        var card = Card(origin);
        Presence.SetExit(card, Recipes.FoldOut(edge));
        var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = thread, Children = { card } };
        ShowWhite(panel);

        panel.Children.Remove(card);
        Tick();

        AssertHolds(Assert.Single(GhostImages(panel)), edge, open: false);
    }

    [AvaloniaFact]
    public void AGhostInNoBatchFoldsAboutItsEdge()
    {
        var card = Card(0);
        ShowWhite(card);

        PrestoAvalonia.AnimateExit(card, Recipes.FoldOut(Edge.Bottom));

        AssertHolds(Assert.Single(GhostImages(card)), Edge.Bottom, open: false);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextPiecesFoldAboutTheirOwnEdge(bool glyphs)
    {
        Control text = glyphs ? new AnimatedText { Text = "OB", FontSize = 40 } : new TextBlock { Text = "OB", FontSize = 40 };
        TextReveal.SetPieces(text, TextPieces.Chars);
        Presence.SetEnter(text, Recipes.Fold(Edge.Bottom));
        var panel = new StackPanel();
        ShowWhite(panel);

        panel.Children.Add(text);
        Tick();

        object piece = glyphs ? ((AnimatedText)text).Glyphs[0] : panel.GetVisualDescendants().OfType<TextPiece>().First();
        var height = piece is GlyphPiece glyph ? glyph.Slot.Height : ((Visual)piece).Bounds.Height;
        Assert.True(height > 0);
        Assert.Equal(height / 2, Value("Y") / (1 - Value("ScaleY")), 3);

        double Value(string property) => Convert.ToDouble(Presto.Get(piece, property, withUnit: false));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false, true)]
    [InlineData(AnimationThread.UIThread, true, true)]
    [InlineData(AnimationThread.PreferCompositor, false, true)]
    [InlineData(AnimationThread.PreferCompositor, true, true)]
    [InlineData(AnimationThread.PreferCompositor, false, false)]
    public void TheRowsBelowFollowTheFoldingEdge(AnimationThread thread, bool insert, bool align)
    {
        var items = new ObservableCollection<string>(insert ? ["blue"] : ["red", "blue"]);
        var list = new ItemsControl
        {
            Height = 200,
            [PrestoAvalonia.ThreadProperty] = thread,
            ItemsSource = items,
            ItemTemplate = new FuncDataTemplate<string>((item, _) =>
            {
                var row = new Border { Width = 40, Height = 80, Background = item == "red" ? Brushes.Red : Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Left };
                if (item != "red")
                    return row;
                Presence.SetEnter(row, Recipes.Fold());
                Presence.SetExit(row, Recipes.FoldOut());
                return row;
            }),
        };
        Animate.SetItemLayout(list, Recipes.Reflow());
        ShowWhite(list);

        if (insert)
            items.Insert(0, "red");
        else
            items.RemoveAt(0);
        Tick();
        if (align)
            Commit(insert ? Row(list, Brushes.Red) : Assert.Single(GhostImages(list)));

        var sampled = 0;
        for (var frame = 0; frame < 30; frame++)
        {
            var next = Extent(list, Colors.Blue)!.Value.Top;
            if (Extent(list, pixel => pixel != Colors.White && pixel.R > pixel.B) is { } folding)
            {
                Assert.True(Math.Abs(next - folding.Bottom) <= 1, $"Frame {frame} draws the folding row to {folding.Bottom} and the next from {next}.");
                if (next is > 4 and < 76)
                    sampled++;
            }
            Run(1);
        }
        Assert.True(sampled > 5, $"Only {sampled} frames show both rows on their way.");
    }
}
