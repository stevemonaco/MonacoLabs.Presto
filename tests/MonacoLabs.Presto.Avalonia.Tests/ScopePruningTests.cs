using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Events;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary>Bridge revertibles and Presence exit ghosts leave a long-lived scope once reverting them would restore nothing (CORE-SCOPE).</summary>
public sealed class ScopePruningTests : BridgeTestBase
{
    private const int Swaps = 100;

    private static readonly AnimationBuilder RiseIn = Presto.Build().Y(from: 20).Opacity(from: 0).Duration(200).Delay(Presto.Stagger(10));
    private static readonly AnimationBuilder DropOut = Presto.Build().Y(20).Opacity(0).Duration(150).Delay(Presto.Stagger(10));

    // Split text always plays on the UI thread, so a compositor headline is whole.
    private static TextBlock Headline(int i, AnimationThread thread)
    {
        var block = new TextBlock
        {
            Text = $"word {i}",
            FontSize = 20,
            [TextReveal.PiecesProperty] = thread == AnimationThread.UIThread ? TextPieces.Chars : TextPieces.None,
            [PrestoAvalonia.ThreadProperty] = thread,
        };
        Presence.SetArrive(block, RiseIn);
        Presence.SetExit(block, DropOut);
        return block;
    }

    private static AnimatedText GlyphHeadline(int i, AnimationThread thread)
    {
        var text = new AnimatedText { Text = $"word {i}", FontSize = 20, [TextReveal.PiecesProperty] = TextPieces.Chars, [PrestoAvalonia.ThreadProperty] = thread };
        Presence.SetArrive(text, RiseIn);
        Presence.SetExit(text, DropOut);
        return text;
    }

    private void Swap(Scope scope, Decorator slot, Func<Control> headline)
    {
        scope.Execute(_ => { slot.Child = headline(); });
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(400, 16);
    }

    [AvaloniaFact]
    public void ARevertedSplitIsPrunedFromItsScope()
    {
        var block = TextRevealTests.Block(TextPieces.Chars);
        TextRevealTests.Show(block);
        var scope = new Scope();
        var split = scope.Execute(_ => PrestoAvalonia.SplitText(block, new SplitTextParams { Words = null, Chars = new() }));
        split.Revert();

        for (var count = scope.RevertibleCount; count < 32; count++)
            scope.Register(new Scope().Revert());

        Assert.Equal(0, scope.RevertibleCount);
    }

    [AvaloniaFact]
    public void RevertedBridgeRevertiblesArePrunedFromTheirScope()
    {
        var boxes = Enumerable.Range(0, 5).Select(_ => Box()).ToArray();
        var content = new Border { Height = 600 };
        var scroller = new ScrollViewer { Content = content };
        var text = new AnimatedText { Text = "abc" };
        var panel = new StackPanel { Children = { text, scroller } };
        panel.Children.AddRange(boxes);
        Show(panel);
        var scope = new Scope();
        var revertibles = scope.Execute(_ =>
        {
            PrestoAvalonia.PointerValue(boxes[4], Orientation.Horizontal);
            return new IRevertible[]
            {
                PrestoAvalonia.CreateDraggable(boxes[0]),
                PrestoAvalonia.CreateTransformable(boxes[1]),
                PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = content, Container = scroller }),
                boxes[2].AnimateLayout(100, Eases.None),
                PrestoAvalonia.AnimateContentSize(panel, 100),
                boxes[3].AnimateOnCompositor(new() { ["Opacity"] = 0, Duration = 100 }),
                PrestoAvalonia.AnimateOnCompositor(text.Glyphs, new CompositorAnimationParams { ["Y"] = 20, ["Opacity"] = 0, Duration = 100 }),
            };
        });
        Frames.Advance(50, 16);

        foreach (var revertible in revertibles)
            revertible.Revert();
        panel.Children.Remove(boxes[4]);
        for (var count = scope.RevertibleCount; count < 32; count++)
            scope.Register(new Scope().Revert());

        Assert.Equal(0, scope.RevertibleCount);
    }

    [AvaloniaTheory]
    [InlineData("split")]
    [InlineData("draggable")]
    [InlineData("transformable")]
    [InlineData("glyphs")]
    public void ABridgeRevertibleRevivedAfterAPruneIsRevertedByItsScope(string kind)
    {
        var scope = new Scope();
        var (revertible, revive) = Revivable(scope, kind);
        revertible.Revert();
        Prune(scope);

        revive();
        Assert.False(((IReleasable)revertible).IsReleased);
        scope.Revert();

        Assert.True(((IReleasable)revertible).IsReleased);
    }

    [AvaloniaFact]
    public void ABridgeRevertibleRevivedAfterItsScopeRevertedIsNotTakenBack()
    {
        var scope = new Scope();
        var (revertible, revive) = Revivable(scope, "split");
        revertible.Revert();
        Prune(scope);
        scope.Revert();

        revive();

        Assert.Equal(0, scope.RevertibleCount);
        Assert.False(((IReleasable)revertible).IsReleased);
    }

    private static (IRevertible Revertible, Action Revive) Revivable(Scope scope, string kind)
    {
        var block = TextRevealTests.Block(TextPieces.Chars);
        var box = Box();
        var text = new AnimatedText { Text = "abc" };
        Show(new StackPanel { Children = { block, box, text } });
        return scope.Execute<(IRevertible, Action)>(_ =>
        {
            switch (kind)
            {
                case "split":
                    var split = PrestoAvalonia.SplitText(block, new SplitTextParams { Words = null, Chars = new() });
                    return (split, () => split.Refresh());
                case "draggable":
                    var draggable = PrestoAvalonia.CreateDraggable(box);
                    return (draggable, () => draggable.Enable());
                case "transformable":
                    var transformable = PrestoAvalonia.CreateTransformable(box);
                    return (transformable, () => transformable.Enable());
                default:
                    var glyphs = PrestoAvalonia.AnimateOnCompositor(text.Glyphs, new CompositorAnimationParams { ["Y"] = 20, Duration = 100, Autoplay = false });
                    return (glyphs, () => glyphs.Resume());
            }
        });
    }

    [AvaloniaFact]
    public void AnAfterArrangeThatRanIsDroppedFromItsScope()
    {
        var box = Box();
        var window = Show(new StackPanel { Children = { box } });
        var scope = new Scope();
        var runs = 0;

        scope.Execute(_ => PrestoAvalonia.AfterArrange(box, () => runs++));
        Assert.Equal(1, scope.RevertibleCount);
        window.UpdateLayout();

        Assert.Equal(1, runs);
        Prune(scope);
    }

    private static void Prune(Scope scope)
    {
        for (var count = scope.RevertibleCount; count < 32; count++)
            scope.Register(new Scope().Revert());
        Assert.Equal(0, scope.RevertibleCount);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void TextSwapsWithPresenceInsideAScopeStayBounded(AnimationThread thread)
    {
        var slot = new Border();
        var window = Show(slot);
        var scope = new Scope();

        for (var i = 0; i < Swaps; i++)
            Swap(scope, slot, () => Headline(i, thread));
        Assert.InRange(scope.RevertibleCount, 0, 63);

        scope.Execute(_ => { slot.Child = Headline(Swaps, thread); });
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(50, 16);
        var arriving = (TextBlock)slot.Child!;
        Assert.Equal(thread == AnimationThread.UIThread, arriving.Inlines is { Count: > 0 });
        ExitOf(GhostImages(window)[0], thread);

        scope.Revert();
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(GhostImages(window));
        Assert.False(arriving.Inlines is { Count: > 0 });
        Assert.Null(FadeOf(arriving));
        Assert.Equal($"word {Swaps}", arriving.Text);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AnimatedTextSwapsInsideAScopeStayBounded(AnimationThread thread)
    {
        var slot = new Border();
        var window = Show(slot);
        var scope = new Scope();

        for (var i = 0; i < Swaps; i++)
            Swap(scope, slot, () => GlyphHeadline(i, thread));
        Assert.InRange(scope.RevertibleCount, 0, 63);

        scope.Execute(_ => { slot.Child = GlyphHeadline(Swaps, thread); });
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(50, 16);
        var arriving = (AnimatedText)slot.Child!;
        Assert.Equal(thread != AnimationThread.UIThread, arriving.Glyphs[0].HolderOf(CompositorTrackKind.Opacity) is not null);

        scope.Revert();
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(GhostImages(window));
        Assert.All(arriving.Glyphs, glyph =>
        {
            Assert.Null(glyph.HolderOf(CompositorTrackKind.Opacity));
            Assert.Equal(1d, Presto.Get(glyph, "Opacity"));
        });
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void SwappedOutBlocksAreCollectableWhileTheScopeLives(AnimationThread thread)
    {
        var slot = new Border();
        var window = Show(slot);
        var scope = new Scope();

        var swappedOut = SwapOut(scope, slot, window, thread);
        Frames.Advance(400, 16);
        Dispatcher.UIThread.RunJobs();
        FlushAndCollect(window);

        Assert.All(swappedOut, reference => Assert.False(reference.IsAlive, "the scope kept a swapped-out block or ghost alive"));
        GC.KeepAlive(scope);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private List<WeakReference> SwapOut(Scope scope, Decorator slot, Window window, AnimationThread thread)
    {
        var references = new List<WeakReference>();
        for (var i = 0; i < 4; i++)
        {
            var leaving = slot.Child;
            scope.Execute(_ => { slot.Child = Headline(i, thread); });
            Dispatcher.UIThread.RunJobs();
            if (leaving != null)
                references.Add(new WeakReference(leaving));
            foreach (var ghost in GhostImages(window))
                references.Add(new WeakReference(ghost));
            Frames.Advance(400, 16);
        }
        // Released entries leave at the next prune, which runs once the list reaches its prune threshold.
        for (int i = 4, before = 0; i < 100 && scope.RevertibleCount >= before; i++)
        {
            before = scope.RevertibleCount;
            Swap(scope, slot, () => Headline(i, thread));
        }
        return references;
    }
}
