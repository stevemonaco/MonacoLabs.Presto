using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="ContentSizeTransition"/> and <see cref="Animate.ContentSizeProperty"/> (GAPS-PLAN §3.2, 43a): the host's real
/// layout size eases on the UI thread, so <see cref="Visual.Bounds"/> and the rendered frame move together, frame by frame
/// as <c>Frames.Advance</c> ticks the engine.
/// </summary>
public sealed class ContentSizeTests : CompositorTestBase
{
    private const double Duration = 100;
    private const double Small = 20;
    private const double Large = 60;

    // How far back Resume dates a timer's start (CORE-TIMER-037), which its first frame covers too.
    private const double HeadStart = 12;

    [AvaloniaTheory]
    [InlineData(Small, Large)]
    [InlineData(Large, Small)]
    public void TheHostEasesToItsNewSizeAndLandsOnItExactly(double from, double to)
    {
        var (host, inner) = ShowHost(from);
        _ = host.AnimateContentSize(Duration, "linear");

        inner.Height = to;
        Tick();
        Frames.Advance(Duration / 2);
        Tick();
        var halfway = Box(host).Height;
        Assert.InRange(halfway, Math.Min(from, to) + 5, Math.Max(from, to) - 5);
        Assert.Equal(halfway, host.Bounds.Height);

        Frames.Advance(Duration);
        Tick();
        Assert.Equal(to, Box(host).Height);
        Assert.Equal(to, host.Bounds.Height);
        Assert.False(inner.Parent!.IsSet(Layoutable.MarginProperty));
        Assert.False(inner.Parent!.IsSet(Visual.ClipProperty));
    }

    /// <summary>The guard on the first frame: the size has to be held in the layout pass the content change triggers.</summary>
    [AvaloniaFact]
    public void TheFrameAfterTheContentChangesStillShowsTheOldSize()
    {
        var (host, inner) = ShowHost(Small);
        _ = host.AnimateContentSize(Duration, "linear");

        inner.Height = Large;
        Tick();

        Assert.Equal(Small, Box(host).Height);
        Assert.Equal(Small, host.Bounds.Height);
    }

    /// <remarks>
    /// The content is laid out at its final 160 wide from the first frame, so a host drawn about 110 wide would show text
    /// past its right edge if nothing clipped it, and the text would rewrap every frame if the content followed the host.
    /// </remarks>
    [AvaloniaFact]
    public void WrappingTextKeepsItsFinalLayoutAndIsClippedToTheHost()
    {
        var text = new TextBlock { Text = string.Join(' ', Enumerable.Repeat("wrap", 40)), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Black };
        var content = new StackPanel { Width = 60, Children = { text } };
        var host = new Border { Child = content, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        ShowWhite(host);
        _ = host.AnimateContentSize(Duration, "linear");

        content.Width = 160;
        Tick();
        var lines = text.TextLayout.TextLines.Count;
        var width = text.Bounds.Width;
        var glyphs = text.TextLayout.Width;
        Assert.Equal(60, host.Bounds.Width);
        Assert.Equal(160, width);

        for (var frame = 0; frame < 8; frame++)
        {
            Frames.Advance(Duration / 8);
            Tick();
            Assert.Equal(lines, text.TextLayout.TextLines.Count);
            Assert.Equal(width, text.Bounds.Width);
            Assert.Equal(glyphs, text.TextLayout.Width);
            var right = host.Bounds.Right;
            Assert.Equal(0, CountPixels(host, new Rect(right, 0, 200 - right, 200), Colors.White));
            if (frame == 3)
                Assert.InRange(right, 70, 150);
        }
        Assert.Equal(160, host.Bounds.Width);
    }

    [AvaloniaFact]
    public void TheHostKeepsItsShadowAndRoundedCornersWhileItsContentIsClipped()
    {
        var inner = new Border { Height = Small };
        var host = new Border
        {
            Child = new StackPanel { Background = Brushes.Red, Width = 60, Children = { inner } },
            CornerRadius = new CornerRadius(10),
            BoxShadow = BoxShadows.Parse("0 0 0 8 Blue"),
            Margin = new Thickness(20),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        ShowWhite(host);
        _ = host.AnimateContentSize(Duration, "linear");

        inner.Height = Large;
        Tick();
        Frames.Advance(Duration / 2);
        Tick();

        var slot = SlotOf(host);
        Assert.InRange(slot.Height, Small + 5, Large - 5);
        Assert.True(Extent(host, Colors.Blue) is { } shadow && shadow.Bottom >= slot.Bottom + 6 && shadow.Top <= slot.Top - 6);
        Assert.True(Extent(host, Colors.Red) is { } content && content.Bottom <= slot.Bottom);
        var corner = new Rect(slot.Left, slot.Bottom - 3, 2, 2);
        Assert.Equal(4, CountPixels(TopLevel.GetTopLevel(host)!, corner, Colors.Red));
    }

    [AvaloniaFact]
    public void AChangeMidFlightRetargetsFromTheCurrentSize()
    {
        var (host, inner) = ShowHost(Small);
        _ = host.AnimateContentSize(Duration, "linear");
        inner.Height = Large;
        Tick();
        Frames.Advance(Duration / 2);
        Tick();
        var halfway = Box(host).Height;

        inner.Height = Small;
        Tick();
        Assert.Equal(halfway, Box(host).Height);
        Frames.Advance(Duration / 2);
        Tick();
        Assert.InRange(Box(host).Height, Small + 2, halfway - 2);
        Frames.Advance(Duration);
        Tick();
        Assert.Equal(Small, Box(host).Height);
    }

    [AvaloniaTheory]
    [InlineData(150)]
    [InlineData(20)]
    public async Task ASpringRetargetedMidFlightKeepsItsSpeedAndLandsExactly(double to)
    {
        var (host, inner) = ShowBox(20, 20);
        var transition = host.AnimateContentSize(Duration, Eases.Spring(bounce: .25, duration: 500));
        inner.Height = 100;
        Tick();
        Step(host, 95);
        var interrupted = transition.ThenOrCancel();

        var before = Step(host).Height;
        var drawn = host.Bounds.Height;
        inner.Height = to;
        Tick();
        Assert.Equal(drawn, host.Bounds.Height, 6);
        var after = StepAfterRetarget(host).Height;

        Assert.True(before > 1, $"moved {before} in the frame before the retarget");
        Assert.Equal(before, after, before * .3);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => interrupted);
        AssertLands(host, inner, transition);
    }

    [AvaloniaFact]
    public void ASpringRetargetKeepsEachAxisAtItsOwnSpeed()
    {
        var (host, inner) = ShowBox(20, 100);
        var transition = host.AnimateContentSize(Duration, Eases.Spring(bounce: .25, duration: 500));
        (inner.Width, inner.Height) = (120, 50);
        Tick();
        Step(host, 95);

        var before = Step(host);
        inner.Height = 150;
        Tick();
        var after = StepAfterRetarget(host);

        Assert.True(before is { Width: > 1, Height: < -.5 }, $"moved {before} in the frame before the retarget");
        Assert.Equal(before.Width, after.Width, before.Width * .1);
        Assert.Equal(before.Height, after.Height, before.Width * .3);
        AssertLands(host, inner, transition);
    }

    /// <remarks>Retargeted twice in the frame, the second time to the size drawn, which leaves the spring no distance to travel.</remarks>
    [AvaloniaFact]
    public void ASpringRetargetedToTheSizeDrawnRunsPastItAndReturns()
    {
        var (host, inner) = ShowBox(20, 20);
        var transition = host.AnimateContentSize(Duration, Eases.Spring(bounce: .25, duration: 500));
        inner.Height = 100;
        Tick();
        Step(host, 95);
        var before = Step(host).Height;
        var drawn = host.Bounds.Height;

        inner.Height = 150;
        Tick();
        inner.Height = drawn;
        Tick();
        Assert.Equal(drawn, host.Bounds.Height, .1);

        Assert.Equal(before, StepAfterRetarget(host).Height, before * .3);
        Step(host, 50);
        Assert.True(host.Bounds.Height > drawn + 5, $"{host.Bounds.Height} is not past {drawn}");
        AssertLands(host, inner, transition);
    }

    [AvaloniaTheory]
    [InlineData(150)]
    [InlineData(60)]
    public void ASpringRetargetedPastItsTargetKeepsItsSpeed(double to)
    {
        var (host, inner) = ShowBox(20, 20);
        var transition = host.AnimateContentSize(Duration, Eases.Spring(bounce: .6, duration: 500));
        inner.Height = 100;
        Tick();
        while (host.Bounds.Height < 104)
            Step(host);

        var before = Step(host).Height;
        inner.Height = to;
        Tick();

        Assert.True(before > .5, $"moved {before} in the frame before the retarget");
        Assert.Equal(before, StepAfterRetarget(host).Height, .6);
        AssertLands(host, inner, transition);
    }

    [AvaloniaFact]
    public void ATimedEaseRetargetedMidFlightPlaysInFull()
    {
        var (host, inner) = ShowBox(20, 20);
        _ = host.AnimateContentSize(Duration, "linear");
        inner.Height = 100;
        Tick();
        Step(host, 50);
        var drawn = host.Bounds.Height;

        inner.Height = 160;
        Tick();
        Step(host, 50);
        Assert.Equal(drawn + (160 - drawn) * (50 + HeadStart) / Duration, host.Bounds.Height, 1);
        Step(host, 50);
        Assert.Equal(160, host.Bounds.Height);
    }

    [AvaloniaFact]
    public void ASpringRetargetWaitsForTheDelayOnlyUntilTheResizeMoves()
    {
        var (host, inner) = ShowBox(20, 20);
        Animate.SetContentSize(host, Presto.Build().Delay(100).Ease(Eases.Spring(bounce: .25, duration: 500)));
        inner.Height = 60;
        Tick();
        Step(host, 80);
        inner.Height = 100;
        Tick();
        Step(host, 80);
        Assert.Equal(20, host.Bounds.Height);

        Step(host, 100);
        var before = Step(host).Height;
        inner.Height = 150;
        Tick();

        Assert.True(before > 1, $"moved {before} in the frame before the retarget");
        Assert.Equal(before, StepAfterRetarget(host).Height, before * .3);
    }

    [AvaloniaFact]
    public void AnAxisThatLandsAtOnceDropsItsSpeedWhileTheOtherKeepsIts()
    {
        const double Space = 40;
        var (host, inner) = ShowBox(20, 20, Space);
        _ = host.AnimateContentSize(Duration, Eases.Spring(bounce: .25, duration: 500));
        (inner.Width, inner.Height) = (120, 35);
        Tick();
        Step(host, 95);

        var before = Step(host).Width;
        inner.Height = Large;
        Tick();
        Assert.Equal(Space, host.Bounds.Height);
        var after = StepAfterRetarget(host);

        Assert.Equal(before, after.Width, before * .1);
        Assert.Equal(0, after.Height);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelOrRevertRestoresTheUsersOwnValues(bool revert)
    {
        var (host, inner) = ShowHost(Small);
        var content = (Layoutable)inner.Parent!;
        content.Margin = new Thickness(2);
        var clip = new RectangleGeometry(new Rect(0, 0, 500, 500));
        content.Clip = clip;
        Tick();
        var transition = host.AnimateContentSize(Duration, "linear");
        inner.Height = Large;
        Tick();
        Assert.NotSame(clip, content.Clip);

        if (revert)
            transition.Revert();
        else
            transition.Cancel();
        Tick();

        Assert.Equal(new Thickness(2), content.Margin);
        Assert.Same(clip, content.Clip);
        Assert.False(host.ClipToBounds);
        Assert.Equal(Large + 4, host.Bounds.Height);
    }

    [AvaloniaFact]
    public void AttachingRecordsTheSizeAndDetachingReverts()
    {
        var (host, inner) = ShowHost(Small);
        var panel = (Panel)host.Parent!;
        panel.Children.Remove(host);
        Animate.SetContentSize(host, Presto.Build().Duration(Duration).Ease("linear"));
        inner.Height = Large;
        panel.Children.Add(host);
        Tick();
        Assert.Equal(Large, Box(host).Height);

        inner.Height = Small;
        Tick();
        Assert.Equal(Large, Box(host).Height);
        Assert.True(inner.Parent!.IsSet(Layoutable.MarginProperty));
        Assert.True(inner.Parent!.IsSet(Visual.ClipProperty));

        panel.Children.Remove(host);
        Assert.False(inner.Parent!.IsSet(Layoutable.MarginProperty));
        Assert.False(inner.Parent!.IsSet(Visual.ClipProperty));
    }

    public static TheoryData<AnimationBuilder> Unsupported => new() { Presto.Build().Opacity(0), Presto.Build().Loop(2) };

    [AvaloniaTheory]
    [MemberData(nameof(Unsupported))]
    public void ABuilderAContentSizeTransitionCannotHonorThrowsWhenApplied(AnimationBuilder builder) =>
        Assert.Throws<NotSupportedException>(() => Animate.SetContentSize(new Border(), builder));

    /// <remarks><see cref="MonacoLabs.Presto.Tests.EngineTestBase"/> gives every test fresh defaults, which resets both flags.</remarks>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReducedResizeIsInstant(bool reduceAll)
    {
        var (host, inner) = ShowHost(Small);
        if (reduceAll)
            Presto.Defaults.ReduceAll = true;
        else
            Presto.Defaults.ReducedMotion = true;
        Animate.SetContentSize(host, Presto.Build().Duration(Held).WhenReduced(reduced => reduced.Duration(0)));

        inner.Height = Large;
        Tick();

        Assert.Equal(Large, Box(host).Height);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADurationResizeLandsInOneFrameOnlyUnderReducedMotion(bool reduced)
    {
        var (host, inner) = ShowHost(Small);
        var transition = host.AnimateContentSize(Held, "linear");
        Presto.Defaults.ReducedMotion = reduced;

        inner.Height = Large;
        Tick();

        Assert.Equal(reduced ? Large : Small, Box(host).Height);
        Assert.Equal(reduced, transition.Completed);
    }

    [AvaloniaFact]
    public void ThenCompletesWhenTheResizeLands()
    {
        var (host, inner) = ShowHost(Small);
        var transition = host.AnimateContentSize(Duration, "linear");
        inner.Height = Large;
        Tick();

        var landed = transition.Then();
        Assert.False(landed.IsCompleted);
        Settle(() => landed.IsCompleted);

        Assert.True(landed.IsCompleted);
        Assert.True(transition.Completed);
    }

    [AvaloniaTheory]
    [InlineData("cancel")]
    [InlineData("revert")]
    [InlineData("replace")]
    public async Task ThenOrCancelCompletesWhenTheResizeLandsAndIsCanceledByCancel(string ending)
    {
        var (host, inner) = ShowHost(Small);
        var transition = host.AnimateContentSize(Duration, "linear");
        Assert.True(transition.ThenOrCancel().IsCompletedSuccessfully, "a transition with no resize in flight left its wait pending");
        inner.Height = Large;
        Tick();

        var landed = transition.ThenOrCancel();
        Settle(() => landed.IsCompleted);
        Assert.Same(transition, await landed);

        inner.Height = Small;
        Tick();
        var interrupted = transition.ThenOrCancel();
        _ = ending switch
        {
            "cancel" => transition.Cancel(),
            "revert" => transition.Revert(),
            _ => host.AnimateContentSize(Duration, "linear"),
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => interrupted);
    }

    [AvaloniaFact]
    public void AHostNotYetArrangedOnlyRecordsOnItsFirstPass()
    {
        var inner = new Border { Height = Small };
        var host = new Border { Background = Brushes.Red, Child = new StackPanel { Children = { inner } }, VerticalAlignment = VerticalAlignment.Top };
        var transition = host.AnimateContentSize(Duration, "linear");
        inner.Height = Large;

        ShowWhite(host);
        Assert.Equal(Large, Box(host).Height);
        Assert.True(transition.Completed);

        inner.Height = Small;
        Tick();
        Assert.Equal(Large, Box(host).Height);
        Assert.False(transition.Completed);
    }

    [AvaloniaFact]
    public void AStretchedAxisMovesInOneFrameWhileAFollowingAxisEases()
    {
        var (host, inner) = ShowHost(Small);
        var transition = host.AnimateContentSize(Duration, "linear");

        WindowOf(host).Width = 150;
        Tick();
        Assert.Equal(150, host.Bounds.Width);
        Assert.True(transition.Completed);

        inner.Height = Large;
        Tick();
        Frames.Advance(Duration / 2);
        Tick();
        Assert.False(transition.Completed);
        Assert.InRange(host.Bounds.Height, Small + 5, Large - 5);
    }

    /// <summary>Avalonia caps the content's desired size at the 40 it is given, which once read back the transition's own margin.</summary>
    [AvaloniaFact]
    public void AnAxisWhoseContentFillsItsSpaceLandsAtOnceAndShrinkingStillEases()
    {
        const double Space = 40;
        var inner = new Border { Height = Small };
        var content = new StackPanel { Children = { inner } };
        var host = new Border { Background = Brushes.Red, Child = content, VerticalAlignment = VerticalAlignment.Top };
        ShowWhite(new Border { Height = Space, Child = host });
        var transition = host.AnimateContentSize(Duration, "linear");

        inner.Height = Large;
        Tick();
        Assert.Equal(Space, host.Bounds.Height);
        Assert.False(content.IsSet(Layoutable.MarginProperty));
        Assert.True(transition.Completed);
        Frames.Advance(Duration);
        Tick();
        Assert.Equal(Space, host.Bounds.Height);

        inner.Height = Small;
        Tick();
        Frames.Advance(Duration / 2);
        Tick();
        Assert.InRange(host.Bounds.Height, Small + 5, Space - 5);
        Frames.Advance(Duration);
        Tick();
        Assert.Equal(Small, host.Bounds.Height);
    }

    [AvaloniaFact]
    public void ContentThatTrimsToItsSpaceSettlesWhenTheSpaceNarrows()
    {
        var content = new TrimmingContent();
        var host = new Border { Child = content, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var space = new Border { Width = 165, Child = host };
        ShowWhite(space);
        _ = host.AnimateContentSize(Duration, "linear");
        Assert.Equal(160, host.Bounds.Width);

        space.Width = 155;
        Tick();
        Frames.Advance(Duration);
        Tick();

        Assert.Equal(150, host.Bounds.Width);
        Assert.False(content.IsSet(Layoutable.MarginProperty));
    }

    [AvaloniaFact]
    public void AHostWithSeveralChildrenNeverEases()
    {
        var inner = new Border { Height = Small };
        var host = new Panel { Children = { inner, new Border { Height = 5 } }, VerticalAlignment = VerticalAlignment.Top };
        ShowWhite(host);
        var transition = host.AnimateContentSize(Duration, "linear");

        inner.Height = Large;
        Tick();

        Assert.Equal(Large, host.Bounds.Height);
        Assert.True(transition.Completed);
    }

    [AvaloniaFact]
    public void LosingItsSoleChildCancelsTheResizeInFlight()
    {
        var (host, inner) = ShowHost(Small);
        var content = (Layoutable)inner.Parent!;
        var transition = host.AnimateContentSize(Duration, "linear");
        inner.Height = Large;
        Tick();
        Frames.Advance(Duration / 2);
        Tick();
        Assert.False(transition.Completed);

        host.Child = null;
        Tick();

        Assert.True(transition.Completed);
        Assert.False(content.IsSet(Layoutable.MarginProperty));
        Assert.False(content.IsSet(Visual.ClipProperty));
    }

    [AvaloniaFact]
    public void ANewTransitionOnTheHostRevertsTheLiveOne()
    {
        var (host, inner) = ShowHost(Small);
        var first = host.AnimateContentSize(Held, "linear");

        var second = host.AnimateContentSize(Duration, "linear");
        inner.Height = Large;
        Tick();
        Frames.Advance(Duration / 2);
        Tick();

        Assert.True(((IReleasable)first).IsReleased);
        Assert.True(first.Completed);
        Assert.InRange(second.Progress, .3, .7);
    }

    [AvaloniaFact]
    public void AnimateContentSizeRegistersWithTheAmbientScope()
    {
        var (host, inner) = ShowHost(Small);
        var scope = new Scope();
        ContentSizeTransition? transition = null;
        scope.Execute(_ => transition = host.AnimateContentSize(Duration, "linear"));
        inner.Height = Large;
        Tick();

        scope.Revert();
        Tick();

        Assert.True(((IReleasable)transition!).IsReleased);
        Assert.Equal(Large, host.Bounds.Height);
        inner.Height = Small;
        Tick();
        Assert.Equal(Small, host.Bounds.Height);
    }

    [AvaloniaFact]
    public void TheAttachedFormStaysOutOfTheAmbientScope()
    {
        var (host, inner) = ShowHost(Small);
        var scope = new Scope();
        scope.Execute(_ => Animate.SetContentSize(host, Presto.Build().Duration(Duration).Ease("linear")));

        scope.Revert();
        inner.Height = Large;
        Tick();

        Assert.Equal(Small, Box(host).Height);
    }

    [AvaloniaFact]
    public void TheAttachedFormDoesNothingInDesignMode()
    {
        var (host, inner) = ShowHost(Small);
        var isDesignMode = typeof(Design).GetProperty(nameof(Design.IsDesignMode))!; // The setter is internal.
        isDesignMode.SetValue(null, true);
        try
        {
            Animate.SetContentSize(host, Presto.Build().Duration(Duration).Ease("linear"));
        }
        finally
        {
            isDesignMode.SetValue(null, false);
        }

        inner.Height = Large;
        Tick();

        Assert.Equal(Large, Box(host).Height);
    }

    [AvaloniaFact]
    public void BeforeAnyResizeProgressIsZeroAndItIsCompleted()
    {
        var (host, _) = ShowHost(Small);

        var transition = host.AnimateContentSize(Duration, "linear");

        Assert.Equal(0, transition.Progress);
        Assert.True(transition.Completed);
    }

    /// <summary>A red host whose content is a bar <paramref name="height"/> tall, at the top of a white window.</summary>
    // As wide as the whole 10 px characters that fit, as trimmed text is.
    private sealed class TrimmingContent : Control
    {
        protected override Size MeasureOverride(Size availableSize) => new(Math.Min(Math.Floor(availableSize.Width / 10) * 10, 300), Small);
    }

    private static (Border Host, Border Inner) ShowHost(double height)
    {
        var inner = new Border { Height = height };
        var host = new Border { Background = Brushes.Red, Child = new StackPanel { Children = { inner } }, VerticalAlignment = VerticalAlignment.Top };
        ShowWhite(host);
        return (host, inner);
    }

    private static (Border Host, Border Inner) ShowBox(double width, double height, double space = double.NaN)
    {
        var inner = new Border { Width = width, Height = height };
        var host = new Border
        {
            Child = new StackPanel { Children = { inner } },
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        ShowWhite(new Border { Height = space, Child = host, UseLayoutRounding = false });
        return (host, inner);
    }

    private (double Width, double Height) Step(Border host, double ms = 5)
    {
        var last = host.Bounds.Size;
        for (var elapsed = 0d; elapsed < ms; elapsed += 5)
        {
            last = host.Bounds.Size;
            Frames.Advance(5);
            Tick();
        }
        return (host.Bounds.Width - last.Width, host.Bounds.Height - last.Height);
    }

    private (double Width, double Height) StepAfterRetarget(Border host)
    {
        var (width, height) = Step(host);
        return (width * 5 / (5 + HeadStart), height * 5 / (5 + HeadStart));
    }

    private void AssertLands(Border host, Border inner, ContentSizeTransition transition)
    {
        Settle(() => transition.Completed);
        Tick();
        Assert.Equal(new Size(inner.Width, inner.Height), host.Bounds.Size);
        Assert.False(inner.Parent!.IsSet(Layoutable.MarginProperty));
    }
}
