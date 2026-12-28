using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Draggables;
using MonacoLabs.Presto.Gestures;
using MonacoLabs.Presto.Platform;
using MonacoLabs.Presto.Shaders;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Transforms;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Per-frame allocation budget of the bridge write paths, the counterpart of <see cref="Tests.AllocationTests"/>. What is
/// left in each budget is Avalonia's own property system: a bare <c>border.Opacity = x</c> costs 80 bytes on its own.
/// </summary>
public sealed class BridgeAllocationTests : CompositorTestBase
{
    private static readonly string LongText = string.Join(' ', Enumerable.Repeat("The quick brown fox jumps over a very lazy dog.", 48));

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void StyledPropertyTweenTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var border = new Border { Opacity = 0 };
        border.Animate(new() { ["Opacity"] = 1, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 80, down from 104 when the double was boxed into an untyped binding: all of it is the property change Avalonia raises.
        Assert.True(bytes <= 96, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASnappedWidthTweenTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var border = new Border { Width = 168, UseLayoutRounding = true };
        border.Animate(new() { ["Width"] = 44, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        Assert.True(bytes <= 96, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData("HorizontalAlignment", false)]
    [InlineData("HorizontalAlignment", true)]
    [InlineData("IsVisible", false)]
    [InlineData("IsVisible", true)]
    public void ADiscreteTweenTicksWithinBudget(string property, bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var border = new Border { Opacity = 0 };
        border.Animate(new()
        {
            ["Opacity"] = 1,
            [property] = TweenValue.Of(property == "IsVisible" ? false : HorizontalAlignment.Right),
            Duration = 400,
            Loop = true,
            Alternate = true,
        });

        var bytes = BytesPerTick();

        // measured 80 (IsVisible) and 83 (HorizontalAlignment): the opacity's 80, plus the alignment's change args at each flip.
        Assert.True(bytes <= 96, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, 8000)]
    [InlineData(AnimationThread.PreferCompositor, 14000)]
    public void AStaggeredArrivalStaysWithinBudget(AnimationThread thread, int budget)
    {
        var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = thread };
        ShowWhite(panel);
        Arrive();

        // The median, since a weak table keyed by target that happens to double during one arrival adds thousands of bytes to it.
        long[] arrivals = [.. Enumerable.Range(0, 5).Select(_ => Arrive())];
        Array.Sort(arrivals);
        var bytes = arrivals[arrivals.Length / 2];

        // measured 6900 on the UI thread and 12200 on the compositor.
        Assert.True(bytes <= budget, $"{bytes} bytes per arrival, median of {string.Join(", ", arrivals)}");

        long Arrive()
        {
            var fade = Presto.Build().Opacity(from: 0, to: 1).Duration(100).Delay(Presto.Stagger(30));
            Border[] rows = [.. Enumerable.Range(0, 40).Select(_ => new Border { Height = 4, [Presence.ArriveProperty] = fade })];
            var before = GC.GetAllocatedBytesForCurrentThread();
            panel.Children.AddRange(rows);
            Tick();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            panel.Children.Clear();
            Tick();
            return allocated / rows.Length;
        }
    }

    /// <remarks>Without targets, so what is measured is the cancel path's own hook rather than the detaching of tracks, which allocates on its own.</remarks>
    [AvaloniaFact]
    public void CancelingACompositorAnimationWithoutAPendingThenOrCancelAllocatesNothing()
    {
        var animations = new CompositorAnimation[100];
        for (var i = 0; i < animations.Length; i++)
            animations[i] = PrestoAvalonia.AnimateOnCompositor(Array.Empty<Visual>(), new() { ["X"] = 40, Duration = 200 });
        animations[0].Cancel();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 1; i < animations.Length; i++)
            animations[i].Cancel();

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [AvaloniaFact]
    public void ASignalWithNothingLiveAllocatesNothing()
    {
        var border = new Border();
        Show(border);
        var engine = new Engine(new ManualFrameSource());
        using (engine.MakeCurrent())
            Animate.SetOnAttached(border, Presto.Build().X(100).Loop().WhenReduced(reduced => reduced.Opacity(0)));
        Animate.SetOnAttached(border, null);
        var defaults = engine.Defaults;

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            defaults.ReducedMotion = !defaults.ReducedMotion;

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFollowBoundWidthTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var model = new LevelViewModel { Level = 0 };
        var border = new Border { DataContext = model };
        Follow.Bind(border, Layoutable.WidthProperty, new Binding(nameof(LevelViewModel.Level)), new() { Duration = 100000, Ease = "linear" });
        model.Level = 100000;

        var bytes = BytesPerTick();

        // measured 104, as GAPS-PLAN §1.7 predicted: the 80 of the property change, plus the follower's boxed double.
        Assert.True(bytes <= 128, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAnimatedMarkupWidthTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var model = new LevelViewModel { Level = 0 };
        var border = new Border { DataContext = model };
        var extension = new FollowExtension(new Binding(nameof(LevelViewModel.Level))) { Duration = 100000, Ease = "linear" };
        border.Bind(Layoutable.WidthProperty, (BindingBase)extension.ProvideValue(new ProvidedTarget(border, Layoutable.WidthProperty)));
        model.Level = 100000;

        var bytes = BytesPerTick();

        // measured 160, as GAPS-PLAN §1.7 predicted for ToBinding(): 56 more than Follow.Bind's direct Bind.
        Assert.True(bytes <= 192, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMotionValueBoundWidthTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var progress = Presto.CreateTimer(new() { Duration = 100000 }).ProgressValue;
        Follow.Bind(new Border(), Layoutable.WidthProperty, progress.Map(p => p * 100000));

        var bytes = BytesPerTick();

        // measured 80, below Follow.Bind's 104 for a binding: the double is pushed unboxed, and the graph adds nothing.
        Assert.True(bytes <= 96, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMotionValueFollowedXTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var progress = Presto.CreateTimer(new() { Duration = 100000 }).ProgressValue;
        Follow.SetX(new Border(), progress.Map(p => p * 100000));

        var bytes = BytesPerTick();

        // measured 80: all of it is the change the composer's TranslateTransform raises.
        Assert.True(bytes <= 96, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextPathRePlacementTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var path = new Path { Data = Geometry.Parse("M0,150 A100,100 0 0 1 200,150") };
        var block = new TextBlock { Text = "Presto" };
        Show(new Canvas { Children = { path, block } });
        TextPath.SetPath(block, path);
        block.Animate(new() { [TextPath.OffsetProperty] = 0.5, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 1520: the offset's change plus, per character, the changes its translate and rotate raise; placing adds nothing.
        Assert.True(bytes <= 1600, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATextWarpFrameAllocatesOnlyItsGeometries(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var block = new TextBlock { Text = "Presto", FontSize = 30 };
        Show(block);
        PrestoAvalonia.SplitText(block, new() { Words = null, Chars = new(), Outlines = true });
        TextWarp.SetKind(block, TextWarpKind.Bulge);
        block.Animate(new() { ["Warp"] = new[] { 0.2, 1 }, ["WarpPhase"] = 1, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 4272 on Avalonia 12.1.4, 712 per character: its new StreamGeometry with the context and Skia path behind it, and the Data change.
        Assert.True(bytes <= 4608, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFlippingSplitFlapTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var board = new SplitFlap { Text = "AAAAAAAA", FlipDuration = 1000 };
        Show(board);
        board.Text = "ZZZZZZZZ";

        var bytes = BytesPerTick();

        // measured 743: per flipping cell the 80 of its flap angle's change, plus the texts written at each step's end.
        Assert.True(bytes <= 800, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void APlayingSpriteSheetTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        new SpriteSheet { Columns = 4, Rows = 2 }.Play(fps: 24);

        var bytes = BytesPerTick();

        // measured 104: the 80 of a double tween, plus 64 for CurrentFrame's change args on the 38% of 16 ms ticks that reach a new frame.
        Assert.True(bytes <= 112, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData("Grayscale", 1, false)]
    [InlineData("Grayscale", 1, true)]
    [InlineData("Pixelate", 8, false)]
    [InlineData("Pixelate", 8, true)]
    public void AnImageFilterTweenTicksWithinBudget(string filter, double to, bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        new FilteredImage().Animate(new() { [filter] = to, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // A drawn frame also creates native image filters and an SKPaint per render, which this managed budget does not price.
        Assert.True(bytes <= 96, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData("Rotate", false)]
    [InlineData("Rotate", true)]
    [InlineData("RotateY", false)]
    [InlineData("RotateY", true)]
    public void TransformShorthandTweenTicksWithinBudget(string rotation, bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var border = new Border();
        border.Animate(new() { ["X"] = 100, [rotation] = 90, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 160: the composer reuses its transforms, so this is 80 per shorthand for the property change each raises.
        Assert.True(bytes <= 192, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AScrollingMarqueeTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        Show(new Marquee { Content = new Border { Width = 50 } });

        var bytes = BytesPerTick();

        // measured 80: the speed channel and the timer allocate nothing, so this is the strip's one shorthand property change.
        Assert.True(bytes <= 96, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData("Blur", false)]
    [InlineData("Blur", true)]
    [InlineData("ShadowBlur", false)]
    [InlineData("ShadowBlur", true)]
    public void EffectShorthandTweenTicksWithinBudget(string shorthand, bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var border = new Border();
        border.Animate(new() { [shorthand] = new[] { 2, 8 }, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 80: the composer mutates its one effect, so all of it is the property change the effect raises.
        Assert.True(bytes <= 96, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AScrimTweenTicksWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var bar = ShowBar();
        bar.Animate(new() { ["Scrim"] = new[] { .2, .8 }, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // The composer writes the opacity of its one overlay, a composition property that raises no change on the UI thread.
        Assert.Equal(0, bytes);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MaskSweepTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var border = new Border();
        border.Animate(new() { ["MaskSweep"] = new[] { 0, 0.9 }, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 224: the composer mutates its one brush, so this is 112 each for the StartPoint and EndPoint changes, whose args carry two RelativePoints.
        Assert.True(bytes <= 256, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AScrollYTweenTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var scroller = ScrollStage.Show(trail: 600).Scroller;
        scroller.Animate(new() { ["ScrollY"] = 800, Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 800, as much as a timer writing the offset with SetCurrentValue itself: all of it is the ScrollViewer reacting to the change.
        Assert.True(bytes <= 896, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaFact]
    public void EdgeCuesAddOnlyTheirPropertyChangesToAnOffsetWrite()
    {
        var bare = BytesPerOffsetWrite(ScrollStage.Show().Scroller);
        var stage = ScrollStage.Show();
        var shadow = new Border();
        Scroll.SetCueEdge(shadow, ScrollEdge.Bottom);
        Scroll.SetCueFor(shadow, stage.Scroller);
        stage.Panel.Children.Add(shadow);
        Scroll.SetFadeEdges(stage.Scroller, 24);

        var cued = BytesPerOffsetWrite(stage.Scroller);

        // measured 200 more: 80 for the shadow's opacity change and 120 for the stop's, whose brush tracks it through INotifyPropertyChanged.
        Assert.True(cued - bare <= 224, $"{cued:0.##} bytes per offset write with the cues, {bare:0.##} without");
    }

    [AvaloniaFact]
    public void AScrollProgressBarAddsOnlyItsPropertyChangeToAnOffsetWrite()
    {
        var bare = BytesPerOffsetWrite(ScrollStage.Show().Scroller);
        var stage = ScrollStage.Show();
        var rail = new Border();
        Scroll.SetProgressFor(rail, stage.Scroller);
        stage.Panel.Children.Add(rail);

        var shown = BytesPerOffsetWrite(stage.Scroller);

        // measured 80 more: the change args Avalonia raises for the scale transform.
        Assert.True(shown - bare <= 96, $"{shown:0.##} bytes per offset write with the bar, {bare:0.##} without");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BrushTweenTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var border = new Border { Background = new SolidColorBrush(Colors.Red) };
        border.Animate(new() { ["Background"] = "#0000ff", Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 64: recoloring the brush the codec reuses; pushing that same brush again costs nothing.
        Assert.True(bytes <= 96, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaFact]
    public void AColorOffsetOntoAGradientBrushTicksWithinAGradientTweensBudget()
    {
        static Border Gradient() => new() { Background = new LinearGradientBrush { GradientStops = { new GradientStop(Colors.Orange, 0), new GradientStop(Colors.Coral, 1) } } };
        var to = new LinearGradientBrush { GradientStops = { new GradientStop(Colors.Blue, 0), new GradientStop(Colors.Red, 1) } };
        var recolor = Gradient().Animate(new() { ["Background"] = TweenValue.Of(to), Duration = 400, Loop = true, Alternate = true });
        var recolored = BytesPerTick();
        recolor.Cancel();

        Gradient().Animate(new() { ["Background"] = "#404040", Duration = 400, Loop = true, Alternate = true, Composition = Composition.Offset });
        var offset = BytesPerTick();

        // measured 210 against 231: both are the stop color changes Avalonia raises on the reused brush, and the additive pass adds nothing.
        Assert.True(offset <= recolored, $"{offset:0.##} bytes per tick for the offset, {recolored:0.##} for the gradient tween");
    }

    [AvaloniaTheory]
    [InlineData(new[] { "X", "Y", "Scale", "Rotate", "RotateY", "Opacity" }, 180)]
    [InlineData(new[] { "SkewX", "SkewY" }, 180)]
    [InlineData(new[] { "Foreground" }, 320)]
    public void AnAnimatedGlyphTicksWithinBudget(string[] members, int budget)
    {
        const int count = 400, frames = 50;
        AnimatedText text = new() { Text = new string('a', count), TextWrapping = TextWrapping.Wrap };
        ShowWhite(text);
        var parameters = new AnimationParams { Duration = 400, Loop = true, Alternate = true };
        foreach (var member in members)
            parameters.Properties[member] = member == "Foreground" ? "#ff0000" : .5;
        Presto.Animate(text.Glyphs, parameters);
        Run(frames);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Run(frames);
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)(frames * count);

        // measured 166, 163 and 296: about 160 is Avalonia redrawing a custom visual, and the rest a color's, recoloring the codec's brush and copying it.
        Assert.True(bytes <= budget, $"{bytes:0.##} bytes per glyph per frame");
    }

    [AvaloniaTheory]
    [InlineData(false, 8, 8, .42)]
    [InlineData(true, 23, 15, 1.75)]
    public void ALongTextStaysWithinBudget(bool split, double buildBudget, double heldBudget, double frameBudget)
    {
        var stage = new StackPanel();
        var window = new Window { Content = stage, Background = Brushes.White, Width = 800, Height = 900 };
        window.Show();
        Build();
        stage.Children.Clear();
        FlushAndCollect(window);

        var held = GC.GetTotalMemory(true);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var glyphs = Build();
        var built = (GC.GetAllocatedBytesForCurrentThread() - before) / 1e6;
        FlushAndCollect(window);
        var kept = (GC.GetTotalMemory(true) - held) / 1e6;

        Presto.Animate(glyphs, new() { ["Y"] = 20, ["Opacity"] = .5, Duration = 400, Loop = true, Alternate = true });
        Run(50);
        before = GC.GetAllocatedBytesForCurrentThread();
        Run(50);
        var frame = (GC.GetAllocatedBytesForCurrentThread() - before) / 50e6;

        Assert.Equal(1824, glyphs.Count);
        // measured 7.3, 7.1 and 0.36 MB on an AnimatedText, and 20.7, 13.7 and 1.54 MB on a split TextBlock.
        Assert.True(built <= buildBudget, $"{built:0.##} MB to build");
        Assert.True(kept <= heldBudget, $"{kept:0.##} MB kept");
        Assert.True(frame <= frameBudget, $"{frame:0.###} MB per frame");

        IReadOnlyList<object> Build()
        {
            if (!split)
            {
                var text = new AnimatedText { Text = LongText, FontFamily = Inter, FontSize = 20, TextWrapping = TextWrapping.Wrap };
                stage.Children.Add(text);
                stage.UpdateLayout();
                return text.Glyphs;
            }
            var block = new TextBlock { Text = LongText, FontFamily = Inter, FontSize = 20, TextWrapping = TextWrapping.Wrap };
            stage.Children.Add(block);
            stage.UpdateLayout();
            var splitter = PrestoAvalonia.SplitText(block, new() { Words = null, Chars = new() });
            stage.UpdateLayout();
            return splitter.Chars;
        }
    }

    [AvaloniaTheory]
    [InlineData("Y Opacity", "linear", 1600)]
    [InlineData("X Y Opacity", "outBack", 1800)]
    [InlineData("SkewX Foreground", "linear", 800)]
    public void AWaveOnTheRenderThreadStaysWithinBudget(string members, string ease, int budget)
    {
        AnimatedText text = new() { Text = LongText, TextWrapping = TextWrapping.Wrap };
        ShowWhite(text);
        var count = text.Glyphs.Count;
        Start(out _).Revert();

        Start(out var bytes);
        Run(2);
        var ticked = BytesPerTick();

        // measured 1370, 1460 and 655 (about 1 µs), most of it Avalonia's copy of the animation.
        Assert.True(bytes <= budget, $"{bytes} bytes per glyph to start");
        Assert.True(ticked <= 8, $"{ticked} bytes per tick of {count} glyphs");

        ThreadedAnimation Start(out long perPiece)
        {
            var parameters = new AnimationParams { Duration = 4000, Ease = ease, Delay = Presto.Stagger(1) };
            foreach (var member in members.Split(' '))
                parameters.Properties[member] = member == "Foreground" ? "#ff0000" : member == "Opacity" ? 0 : 20;
            var start = GC.GetAllocatedBytesForCurrentThread();
            var animation = PrestoAvalonia.Animate(text.Glyphs, parameters, AnimationThread.PreferCompositor);
            perPiece = (GC.GetAllocatedBytesForCurrentThread() - start) / count;
            return animation;
        }
    }

    [AvaloniaFact]
    public void GlyphsTakenAlongToTheUIThreadTickWithoutAllocating()
    {
        const int count = 400;
        AnimatedText text = new() { Text = new string('a', count), TextWrapping = TextWrapping.Wrap };
        ShowWhite(text);
        var wave = new AnimationParams { ["Y"] = 20, ["Rotate"] = 20, ["Opacity"] = .5, Duration = 4000, Delay = Presto.Stagger(1), Ease = "outBack" };
        PrestoAvalonia.Animate(text.Glyphs, wave, AnimationThread.Compositor);
        Run(2);
        Presto.Set(text.Glyphs, new() { ["X"] = 5 });
        Run(2);

        var y = text.Glyphs[0].Visual!.Translation.Y;
        var ticked = BytesPerTick();

        Assert.NotEqual(y, text.Glyphs[0].Visual!.Translation.Y);
        Assert.True(ticked <= count, $"{ticked} bytes per tick of {count} glyphs");
    }

    [AvaloniaFact]
    public void ACompileOfExactAndSampledTracksReadsOnlyTheSampledOnes()
    {
        var bar = ShowBar();
        CompositorAnimationParams Deal() => new() { ["Y"] = 100, ["Rotate"] = 20, ["Opacity"] = .9, Duration = 400, Ease = Eases.OutBack() };
        for (var i = 0; i < 20; i++)
            CompositorCompiler.Compile(0, [bar], Deal());

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            CompositorCompiler.Compile(0, [bar], Deal());
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / 100;

        // measured about 23,600, down from 31,300 when the exact Y and Rotate tracks were read at every sample too.
        Assert.True(bytes <= 27000, $"{bytes} bytes per compile");
    }

    [AvaloniaFact]
    public void ABatchOfFortyCompilesItsSampledTracksOnce()
    {
        object[] rows = [.. Enumerable.Range(0, 40).Select(_ => new Border())];
        var builder = Presto.Build().X(100).Y(50).Duration(400).Ease(Eases.OutBack()).Delay(Presto.Stagger(40));
        void Batch()
        {
            var tracks = new TrackCache();
            for (var i = 0; i < rows.Length; i++)
                CompositorCompiler.Compile(i, rows, PrestoAvalonia.ForCompositor(builder.ToParams()), tracks, builder);
        }
        for (var i = 0; i < 5; i++)
            Batch();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10; i++)
            Batch();
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / 10;

        // measured about 239,000, where compiling each member alone took 882,000.
        Assert.True(bytes <= 280000, $"{bytes} bytes per batch");
    }

    [AvaloniaFact]
    public void ThirtyLoopingGradientsWithUnchangingStopsCompileWithinBudget()
    {
        object[] bones = [.. Enumerable.Range(0, 30).Select(_ => new Border())];
        static LinearGradientBrush Band(double left) => new()
        {
            StartPoint = new(left, 0, RelativeUnit.Absolute),
            EndPoint = new(left + 100, 0, RelativeUnit.Absolute),
            GradientStops = { new GradientStop(Colors.Gray, 0), new GradientStop(Colors.White, .5), new GradientStop(Colors.Gray, 1) },
        };
        var sweep = new CompositorAnimationParams
        {
            ["Background"] = TweenValue.FromTo(TweenValue.Of(Band(-100)), TweenValue.Of(Band(300))), Duration = 1500, Loop = true, Ease = "linear",
        };
        for (var i = 0; i < 20; i++)
            CompositorCompiler.Compile(bones, sweep);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10; i++)
            CompositorCompiler.Compile(bones, sweep);
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / 10;

        // measured about 551,000, down from 2,334,000 when the stop colors that never change were sampled too.
        Assert.True(bytes <= 620000, $"{bytes} bytes for all thirty");
    }
    [AvaloniaFact]
    public void ACompositorGradientsMirrorTicksWithoutAllocating()
    {
        var bar = ShowBar();
        var to = new LinearGradientBrush
        {
            GradientStops = { new GradientStop(Colors.Blue, 0), new GradientStop(Colors.Lime, .5), new GradientStop(Colors.Yellow, 1) },
        };
        var animation = bar.AnimateOnCompositor(new() { ["Background"] = TweenValue.Of(to), Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 351 while the mirror encoded its brush every frame rather than when read.
        Assert.Equal(0, bytes);
        animation.Revert();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawTweenTicksWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var path = new Path
        {
            Data = Geometry.Parse("M 0,0 L 100,0 L 100,100"),
            Stretch = Stretch.None,
            Stroke = Brushes.Black,
            StrokeThickness = 2,
        };
        PrestoAvalonia.CreateDrawable(path).Animate(new() { ["Draw"] = "0 1", Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 288, down from 944 for a fresh list per frame: 144 per dash written into the reused
        // AvaloniaList, which is the change args and the two boxed doubles its render subscription is handed.
        Assert.True(bytes <= 320, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false, AnimationThread.UIThread)]
    [InlineData(true, AnimationThread.UIThread)]
    [InlineData(false, AnimationThread.Compositor)]
    [InlineData(true, AnimationThread.Compositor)]
    public void AHoverAllocatesOnlyAtItsTransitions(bool diagnostics, AnimationThread thread)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var box = Box();
        PrestoAvalonia.SetThread(box, thread);
        Motion.SetHover(box, Presto.Build().Scale(1.1).Duration(100));
        var window = Show(box);
        Tick();

        var idle = BytesPerTick();
        // BytesPerTick's warm-up frames play each 100 ms transition out, so only the settled frames are measured.
        window.MouseMove(new Point(25, 25));
        var hovered = BytesPerTick();
        window.MouseMove(new Point(150, 150));
        var rested = BytesPerTick();

        Assert.True(idle == 0 && hovered == 0 && rested == 0,
            $"{idle:0.##} bytes per tick idle, {hovered:0.##} hovered, {rested:0.##} at rest");
    }

    [AvaloniaTheory]
    [InlineData(false, AnimationThread.UIThread, 192)]
    [InlineData(true, AnimationThread.UIThread, 192)]
    [InlineData(false, AnimationThread.Compositor, 0)]
    [InlineData(true, AnimationThread.Compositor, 0)]
    public void ASpringyHoverInterruptedMidFlightTicksWithinBudget(bool diagnostics, AnimationThread thread, int budget)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var box = Box();
        PrestoAvalonia.SetThread(box, thread);
        // Slow enough to be in flight through every measured frame.
        Motion.SetHover(box, Presto.Build().Scale(1.1).Ease(Eases.Spring(stiffness: 1, damping: .5)));
        var window = Show(box);
        window.MouseMove(new Point(25, 25));
        Play(480, 16);
        window.MouseMove(new Point(150, 150));
        Tick();

        var returning = BytesPerTick();

        Assert.NotEmpty(PlayingOn(box));
        Assert.True(returning <= budget, $"{returning:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnIdleTiltAllocatesNothingPerFrame(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var box = Box();
        Tilt.SetEnabled(box, true);
        var window = Show(box);
        Tick();

        var idle = BytesPerTick();
        window.MouseMove(new Point(40, 10));
        Frames.Advance(2000, 16);
        var tilted = BytesPerTick();

        Assert.True(idle == 0 && tilted == 0, $"{idle:0.##} bytes per tick idle, {tilted:0.##} tilted and still");
    }

    [AvaloniaFact]
    public void ATiltValueAddsNothingToALeaningFrame()
    {
        var box = Box();
        Tilt.SetEnabled(box, true);
        var window = Show(box);
        double Leaning(double x)
        {
            window.MouseMove(new Point(x, 10));
            return BytesPerTick();
        }
        Leaning(40);
        var bare = Leaning(10);
        var value = PrestoAvalonia.TiltValue(box, Avalonia.Layout.Orientation.Horizontal);
        var read = 0d;
        value.Changed += v => read = v.Value;
        Leaning(40);
        var observed = Leaning(10);

        Assert.NotEqual(0, read);
        Assert.True(observed <= bare + 1, $"{observed:0.##} bytes per tick with a value, {bare:0.##} without");
    }

    [AvaloniaFact]
    public void AMovingShineTicksWithinBudget()
    {
        var shine = new MonacoLabs.Presto.Controls.Shine { Width = 100, Height = 50 };
        Show(shine);
        shine.Animate(new() { [MonacoLabs.Presto.Controls.Shine.PositionProperty] = TweenValue.FromTo(0, 1), Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        // measured 304: the changes Position and the brush's two ends raise.
        Assert.True(bytes <= 320, $"{bytes:0.##} bytes per tick");
    }
    [AvaloniaTheory]
    [InlineData(ConnectorShape.Straight)]
    [InlineData(ConnectorShape.Curve)]
    [InlineData(ConnectorShape.Elbow)]
    public void AConnectorWithAMovingEndDrawsWithinBudget(ConnectorShape shape)
    {
        var (from, to) = (Box(), Box());
        Canvas.SetLeft(to, 120);
        var root = new Canvas { Children = { from, to } };
        Show(root);
        from.Animate(b => b.X(60).Y(100).Duration(Held).Ease(Eases.None));
        var alone = BytesPerRun();
        root.Children.Add(new Connector { From = from, To = to, Shape = shape });

        var bytes = BytesPerRun() - alone;

        // measured 1520 whatever the shape: a new geometry each frame and Avalonia's recording of it.
        Assert.InRange(bytes, 0, 1600);
    }

    [AvaloniaTheory]
    [InlineData(ConnectorFlow.Dashes, 1250)]
    [InlineData(ConnectorFlow.Pulses, 2250)]
    public void AConnectorsFlowDrawsWithinBudget(ConnectorFlow flow, int budget)
    {
        var (from, to, busy) = (Box(), Box(), Box());
        Canvas.SetLeft(to, 120);
        Canvas.SetTop(to, 100);
        var connector = new Connector { From = from, To = to };
        Show(new Canvas { Children = { from, to, busy, connector } });
        // Something else moves, so a frame's fixed cost is not counted as the flow's.
        busy.Animate(b => b.X(60).Y(100).Duration(Held).Ease(Eases.None));
        var still = BytesPerRun();
        connector.Flow = flow;

        var bytes = BytesPerRun() - still;

        // measured 1176 for dashes, most of it Avalonia recording the line and its pen, and 1952 with the points of two comets.
        Assert.InRange(bytes, 0, budget);
    }

    private double BytesPerRun()
    {
        Run(30);
        return MedianBytes(100, () => Run(1));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void APinchMoveAllocatesOnlyItsWrites(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var target = new Border { Background = Brushes.Red };
        var bystander = new Border();
        var window = Show(new Panel { Children = { target, bystander } });
        target.CreateTransformable(new() { PanBounds = PanBounds.Free, Rotate = true });
        var touch = new Touch(window);
        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        PointerEventArgs[] moves = [touch.Move(2, new Point(100, 80)), touch.Move(2, new Point(80, 60))];

        // Raising the same args on a control nobody listens to prices Avalonia's routing, which is not the transformable's.
        var bytes = BytesPerMove(target, moves) - BytesPerMove(bystander, moves);

        // ~400 B is Avalonia's change args for X, Y, ScaleX, ScaleY and Angle; the rest is Animatable.Set composing each value (see GESTURES-PLAN §7).
        Assert.True(bytes <= 600, $"{bytes:0.##} bytes per move");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFlightFrameAllocatesOnlyItsWrites(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var target = new Border { Background = Brushes.Red };
        Show(new Panel { Children = { target } });
        var camera = target.CreateTransformable(new() { MinScale = .5, Rotate = true }).RotateTo(90, animate: false);
        camera.FlyTo(new Rect(100, 100, 20, 20)).Stretch(100000);

        var bytes = BytesPerTick();

        // The same writes as a pinch move's, which its budget explains.
        Assert.True(bytes <= 600, $"{bytes:0.##} bytes per tick");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void APointerMoveOverProximityValuesAllocatesNothing(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var boxes = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < 6; i++)
            boxes.Children.Add(new Border { Width = 20, Height = 20, Background = Brushes.Red });
        var stage = new Border { Height = 100, Background = Brushes.Blue, Child = boxes };
        var bystander = new Border();
        var window = Show(new StackPanel { Children = { stage, bystander } });
        foreach (var box in boxes.Children)
        {
            PrestoAvalonia.PointerProximityValue((Control)box, 40, stage);
            PrestoAvalonia.PointerOffsetValue((Control)box, Orientation.Horizontal, stage);
        }
        var moves = MouseMoves(boxes, window, new Point(10, 10), new Point(70, 30));

        // Bystander is outside the stage, so raising the same args on it prices Avalonia's routing without the tracker.
        // The median of alternating blocks keeps a one-off allocation in a full run from failing a zero budget.
        var differences = new double[5];
        for (var i = 0; i < differences.Length; i++)
            differences[i] = BytesPerMove(boxes, moves) - BytesPerMove(bystander, moves);
        Array.Sort(differences);
        var bytes = differences[differences.Length / 2];

        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per move, median of {string.Join(", ", differences.Select(d => d.ToString("0.##")))}");
    }

    [AvaloniaFact]
    public void ASceneOfTwentyLayersAllocatesOnlyTheirTransformWrites()
    {
        var (plain, scene) = (Stage(null), Stage(new ParallaxScene { Pointer = 20, Scroll = 20 }));
        Visual[] bare = [.. ((Panel)plain.Target.Child!).Children];
        var plainMoves = MouseMoves(plain.Target, plain.Window, new Point(50, 20), new Point(150, 80));
        var sceneMoves = MouseMoves(scene.Target, scene.Window, new Point(50, 20), new Point(150, 80));

        var moves = new double[5];
        var scrolls = new double[5];
        for (var i = 0; i < moves.Length; i++)
        {
            var write = BytesPerWrite(bare);
            // The scene's springs outlast its moves, and would be charged to the plain stage.
            Frames.Advance(3000, 16);
            var routing = BytesPerMove(plain.Target, plainMoves);
            // Both axes spring on every frame, and the scroll moves one.
            moves[i] = BytesPerMove(scene.Target, sceneMoves) - routing - (2 * write);
            scrolls[i] = BytesPerOffsetWrite(scene.Scroller) - BytesPerOffsetWrite(plain.Scroller) - write;
        }
        Array.Sort(moves);
        Array.Sort(scrolls);

        // A bare write is 80 bytes per layer, the change args Avalonia raises for its transform.
        Assert.True(moves[2] <= 0 && scrolls[2] <= 0, $"{moves[2]:0.##} bytes per move and {scrolls[2]:0.##} per offset write");

        static ScrollStage Stage(ParallaxScene? scene)
        {
            var layers = new Panel();
            for (var i = 0; i < 20; i++)
            {
                var layer = new Border();
                if (scene != null)
                    Parallax.SetDepth(layer, i + 1);
                layers.Children.Add(layer);
            }
            var host = new Border { Background = Brushes.Red, Child = layers };
            Parallax.SetScene(host, scene);
            var stage = ScrollStage.Show(target: host);
            host.Height = 300;
            ScrollStage.ScrollTo(stage.Scroller, 480);
            return stage;
        }

        static double BytesPerWrite(Visual[] visuals)
        {
            var before = 0L;
            for (var i = 0; i < 110; i++)
            {
                if (i == 10)
                    before = GC.GetAllocatedBytesForCurrentThread();
                foreach (var visual in visuals)
                    RenderTransformComposer.Follow(visual, TransformShorthand.X, i);
            }
            return (GC.GetAllocatedBytesForCurrentThread() - before) / 100d;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DropHitTestingAllocatesNothingPerFrame(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var target = Box();
        var canvas = new Canvas();
        for (var i = 0; i < 3; i++)
        {
            var zone = new Border { Width = 60, Height = 100 };
            Canvas.SetLeft(zone, i * 50);
            Drop.SetGroup(zone, "lanes");
            canvas.Children.Add(zone);
        }
        canvas.Children.Add(target);
        var window = Show(canvas);

        var plain = BytesPerDragFrame(window, target, new());
        var hovering = BytesPerDragFrame(window, target, new() { DropGroup = "lanes", DropHit = DropHit.Overlap });

        Assert.True(hovering - plain <= 0, $"{hovering:0.##} bytes per frame hovering, {plain:0.##} without a drop group");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACarriedMoveAllocatesNothingPerFrame(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var target = Box();
        var window = Show(new ScrollViewer { Content = new Panel { Height = 1000, Children = { target } } });

        var plain = BytesPerDragFrame(window, target, new());
        var carried = BytesPerDragFrame(window, target, new() { Carry = new() { SourceOpacity = .4 } });

        Assert.True(carried - plain <= 0, $"{carried:0.##} bytes per frame carried, {plain:0.##} in place");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADragUnderAScaledAncestorAllocatesNothingPerFrame(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var plainTarget = Box();
        var plainWindow = Show(new Canvas { Children = { plainTarget } });
        var target = Box();
        var window = Show(new LayoutTransformControl
        {
            LayoutTransform = new ScaleTransform(2, 2),
            Child = new Canvas { Width = 100, Height = 100, Children = { target } },
        });

        var plain = BytesPerDragFrame(plainWindow, plainTarget, new());
        var scaled = BytesPerDragFrame(window, target, new());

        // measured equal, as with the conversion to the parent's units skipped.
        Assert.True(scaled - plain <= 0, $"{scaled:0.##} bytes per frame under a scaled ancestor, {plain:0.##} without one");
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void APendingTouchOnADraggableAllocatesItsArenaAndNothingPerMove(bool diagnostics, bool locked)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var target = Box();
        var bystander = new Border();
        var window = Show(new ScrollViewer { Content = new Panel { Height = 1000, Children = { target, bystander } } });
        PrestoAvalonia.CreateDraggable(target, locked ? new() { DirectionLock = true } : new() { Y = new() { Enabled = false } });
        var touch = new Touch(window);
        touch.Press(1, new Point(20, 20));
        PointerEventArgs[] moves = [touch.Move(1, new Point(22, 20)), touch.Move(1, new Point(20, 20))];

        var pending = BytesPerMove(target, moves);
        touch.Up(1, new Point(20, 20));

        // The same events on a control nobody listens to price Avalonia's routing.
        pending -= BytesPerMove(bystander, moves);
        var press = BytesPerPress(target) - BytesPerPress(bystander);
        // measured 654: the arena, its one entry and their list, and the handlers it attaches to the TopLevel and the pressed element.
        Assert.True(pending <= 0 && press <= 720, $"{pending:0.##} bytes per pending move, {press:0.##} per press");

        double BytesPerPress(Interactive on)
        {
            const int measured = 100;
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
            var properties = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            var down = new PointerPressedEventArgs(on, pointer, window, new Point(20, 20), 0, properties, KeyModifiers.None);
            var up = new PointerReleasedEventArgs(on, pointer, window, new Point(20, 20), 0, properties, KeyModifiers.None, MouseButton.Left);
            var before = 0L;
            for (var i = 0; i < 10 + measured; i++)
            {
                if (i == 10)
                    before = GC.GetAllocatedBytesForCurrentThread();
                on.RaiseEvent(down);
                on.RaiseEvent(up);
            }
            return (GC.GetAllocatedBytesForCurrentThread() - before) / (double)measured;
        }
    }

    [AvaloniaFact]
    public void NamingAnAvaloniaPropertyAgainAllocatesNothing()
    {
        var name = AvaloniaObjectTargetAdapter.Encode(Visual.OpacityProperty);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var again = AvaloniaObjectTargetAdapter.Encode(Visual.OpacityProperty);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal("Visual.Opacity", name);
        Assert.Same(name, again);
        Assert.Equal(0, bytes);
    }

    [AvaloniaFact]
    public void PacingAFrameAllocatesNothing()
    {
        var pacer = new FramePacer();
        var now = 0.0;
        for (var i = 0; i < 100; i++)
            pacer.Frame(now += 5.56);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
            pacer.Frame(now += i % 3 == 0 ? 4.3 : 6.2);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(bytes == 0, $"{bytes} bytes over 1000 frames");
    }

    private static double BytesPerOffsetWrite(ScrollViewer scroller)
    {
        const int measured = 200;
        var before = 0L;
        for (var i = 0; i < 20 + measured; i++)
        {
            if (i == 20)
                before = GC.GetAllocatedBytesForCurrentThread();
            scroller.Offset = new Vector(0, 500 - Math.Abs((i % 46) - 23)); // sweeps the 24 units before the end of 500, inside the fade
        }
        return (GC.GetAllocatedBytesForCurrentThread() - before) / (double)measured;
    }

    // The target is held still, but the drag's update still runs every frame.
    private double BytesPerDragFrame(Window window, Control target, DraggableParams parameters)
    {
        var draggable = PrestoAvalonia.CreateDraggable(target, parameters);
        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(40, 25));
        var bytes = BytesPerTick();
        Assert.Equal(parameters.DropGroup is not null, draggable.Zone is not null);
        window.MouseUp(new Point(40, 25), MouseButton.Left);
        draggable.Revert();
        return bytes;
    }

    private static PointerEventArgs[] MouseMoves(Interactive source, Window window, params Point[] points)
    {
        var mouse = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var properties = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other);
        return [.. points.Select(point => new PointerEventArgs(InputElement.PointerMovedEvent, source, mouse, window, point, 0, properties, KeyModifiers.None))];
    }

    private double BytesPerMove(Interactive on, PointerEventArgs[] moves)
    {
        const int measured = 200;
        var before = 0L;
        for (var i = 0; i < 10 + measured; i++)
        {
            if (i == 10)
                before = GC.GetAllocatedBytesForCurrentThread();
            var move = moves[i % moves.Length];
            move.Handled = false;
            on.RaiseEvent(move);
            Frames.Advance(16);
        }
        return (GC.GetAllocatedBytesForCurrentThread() - before) / (double)measured;
    }

    /// <remarks>
    /// The scene's cost is what drawing with a tweened opacity adds to drawing the same dots opaque, measured in alternating
    /// blocks with the median difference kept: every window earlier tests left open is rendered with each frame too, which in
    /// a full run drifts the baseline of about 4.6 KB per frame by ±100 bytes, more than the budget.
    /// </remarks>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompositorSceneFramesWithinBudget(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;

        // measured a median of 0 to 6 over twelve full runs, with single blocks ±80: once the brush cache is full, tweening costs nothing.
        AssertDrawsWithin(64, new DotScene());
    }

    /// <remarks>Priced as the scene above, against the same dots drawn opaque one at a time.</remarks>
    [AvaloniaFact]
    public void ASceneThatFillsDotsDrawsWithinItsBudget() =>
        // measured 120: 88 are Avalonia's lease feature and lease, 32 the backend, whatever the number of dots.
        AssertDrawsWithin(128, new DotScene(batched: true));

    /// <remarks>Priced as the scene above, against a frame that draws none of the lines.</remarks>
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(20)]
    public void ASceneThatStrokesLinesDrawsWithinItsBudgetWhateverTheirNumber(int lines) =>
        // measured 200: 120 as for the dots above, 80 the managed wrapper of the native copy of the vertices.
        AssertDrawsWithin(208, new StrokeScene(lines));

    private static void AssertDrawsWithin(int budget, CompositorScene scene)
    {
        const int blocks = 11;
        var (_, canvas) = ShowScene(scene);
        // Two alternate cycles of a dot scene fill its brush cache.
        TickFor(1000);

        var differences = new double[blocks];
        for (var i = 0; i < blocks; i++)
        {
            var animated = BytesPerFrame(canvas, animated: true);
            differences[i] = animated - BytesPerFrame(canvas, animated: false);
        }
        Array.Sort(differences);
        var bytes = differences[blocks / 2];

        Assert.True(bytes <= budget, $"{bytes:0.##} bytes per frame, median of {string.Join(", ", differences.Select(d => d.ToString("0")))}");
    }

    /// <remarks>
    /// Priced as a frame of the canvas minus a frame of a scene that fills the same window with a cached brush, in alternating
    /// blocks with the median kept as above, so Avalonia's redraw of the window cancels out. Its program declares <c>time</c>
    /// and <c>size</c> and an animation of another uniform runs, so every frame builds a new shader.
    /// </remarks>
    [AvaloniaFact]
    public void AShaderCanvasFrameWithinBudget()
    {
        const int blocks = 11;
        var canvas = new ShaderCanvas
        {
            ShaderEffect = new ShaderEffect(ShaderProgram.Shader("uniform float level; uniform float time; uniform float2 size; half4 main(float2 p) { return half4(level, fract(time), size.x / 1000, 1); }")),
            Width = 64,
            Height = 64,
        };
        var window = new Window { Width = 64, Height = 64 };
        window.Show();

        var differences = new double[blocks + 1];
        for (var i = 0; i < differences.Length; i++)
        {
            window.Content = canvas;
            canvas.Animate(Presto.Build().Property("level", to: 1).Duration(400).Loop().Alternate());
            var drawing = BytesPerFrame();
            window.Content = new CompositorCanvas { Scene = new SolidScene(), Width = 64, Height = 64 };
            differences[i] = drawing - BytesPerFrame();
        }
        var measured = differences[1..];
        Array.Sort(measured);
        var bytes = measured[blocks / 2];

        // measured 512: 120 are the fill's backend and lease, 392 the snapshot and SkiaSharp's copied SKData and new SKShader.
        Assert.True(bytes <= 576, $"{bytes:0.##} bytes per frame, median of {string.Join(", ", measured.Select(d => d.ToString("0")))}");
    }

    /// <remarks>
    /// Drawing is priced as a frame with 500 live particles minus a frame with none, in alternating blocks with the median
    /// kept as above; each block re-adds the same seeded burst, so the brush cache is warm from the second block on.
    /// A paused system with no particles keeps the scene stepping and drawing through the frames with none.
    /// </remarks>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AParticleSceneOf500DrawsWithoutAllocating(bool diagnostics) =>
        AssertDraws500Within(64, ParticleShape.Circle, diagnostics);

    [AvaloniaFact]
    public void AnAdditiveGlowSceneOf500DrawsWithinItsBudget()
    {
        // measured 120: 88 are Avalonia's lease feature and lease, 32 the frame's backend, whatever the number of particles.
        AssertDraws500Within(128, ParticleShape.Glow() with { Blend = Blend.Add });
    }

    private static void AssertDraws500Within(int budget, ParticleShape shape, bool diagnostics = false)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        const int blocks = 11;
        var burst = new EmitterParams
        {
            Burst = 500,
            Speed = (0, 0),
            Lifetime = (20000, 20000),
            Spin = (-0.2, 0.2),
            Flutter = 2,
            Area = (64, 64),
            Colors = [new(255, 80, 80), new(80, 255, 80), new(80, 80, 255)],
            Shape = shape,
            Seed = 3,
        };
        var (_, canvas) = ShowScene(new ParticleScene());
        canvas.Invoke<ParticleScene>(scene => scene.Add(new EmitterParams(), default).Paused = true);
        ParticleSystem? system = null;

        var differences = new double[blocks + 1];
        for (var i = 0; i < differences.Length; i++)
        {
            canvas.Invoke<ParticleScene>(scene => system = scene.Add(burst, new Point(32, 32)));
            var drawing = BytesPerFrame();
            canvas.Invoke<ParticleScene>(_ => system!.Clear());
            differences[i] = drawing - BytesPerFrame();
        }
        var measured = differences[1..];
        Array.Sort(measured);
        var bytes = measured[blocks / 2];

        Assert.True(bytes <= budget, $"{bytes:0.##} bytes per frame, median of {string.Join(", ", measured.Select(d => d.ToString("0")))}");
    }

    /// <remarks>Priced as the scene above: a frame stepping and drawing a formation of 500 pushed by a repel point, minus a frame with none.</remarks>
    [AvaloniaFact]
    public void AFormationOf500StepsAndDrawsWithoutAllocating()
    {
        const int blocks = 11;
        var points = Enumerable.Range(0, 500).Select(i => new Point(i % 25 * 2.5, i / 25 * 3)).ToArray();
        var (_, canvas) = ShowScene(new ParticleScene());
        canvas.Invoke<ParticleScene>(scene => scene.Add(new EmitterParams(), default).Paused = true);
        ParticleFormation? formation = null;

        var differences = new double[blocks + 1];
        for (var i = 0; i < differences.Length; i++)
        {
            canvas.Invoke<ParticleScene>(scene =>
            {
                formation = scene.AddFormation(points, Colors.White);
                formation.Repel = new Point(32, 32);
            });
            var drawing = BytesPerFrame();
            canvas.Invoke<ParticleScene>(_ => formation!.Clear());
            differences[i] = drawing - BytesPerFrame();
        }
        var measured = differences[1..];
        Array.Sort(measured);
        var bytes = measured[blocks / 2];

        Assert.True(bytes <= 64, $"{bytes:0.##} bytes per frame, median of {string.Join(", ", measured.Select(d => d.ToString("0")))}");
    }

    /// <remarks>
    /// Each block presses 50 hosts from the keyboard and prices the frames where all 50 grow, then releases them and prices
    /// as many idle frames once they have faded; the median difference is kept, as above.
    /// </remarks>
    [AvaloniaFact]
    public void FiftyConcurrentRipplesDrawWithinTheirBudget()
    {
        const int blocks = 7;
        var grid = new UniformGrid { Columns = 10, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        for (var i = 0; i < 50; i++)
        {
            var host = new Border { Width = 36, Height = 20, CornerRadius = new CornerRadius(6), Background = Brushes.White };
            Ripple.SetEnabled(host, true);
            grid.Children.Add(host);
        }
        new Window { Content = grid, Background = Brushes.White, Width = 400, Height = 200 }.Show();
        Tick();

        var differences = new double[blocks + 1];
        for (var i = 0; i < differences.Length; i++)
        {
            foreach (var host in grid.Children)
                host.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = host });
            Tick(Frame);
            var growing = BytesPerFrame(2, 20);
            foreach (var host in grid.Children)
                host.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Enter, Source = host });
            TickFor(500);
            differences[i] = growing - BytesPerFrame(2, 20);
        }
        var measured = differences[1..];
        Array.Sort(measured);
        var bytes = measured[blocks / 2];

        // measured 16 900: about 280 per host is Avalonia redrawing an invalidated custom visual, and about 58 the rounded clip.
        Assert.True(bytes <= 20_000, $"{bytes:0.##} bytes per frame, median of {string.Join(", ", measured.Select(d => d.ToString("0")))}");
    }

    /// <summary>Bytes the render loop allocates per compositor frame, after the frames that deliver what was posted.</summary>
    private static double BytesPerFrame(int warmUp = 10, int measured = 100)
    {
        for (var i = 0; i < warmUp; i++)
            Tick(Frame);
        return MedianBytes(measured, () => Tick(Frame));
    }

    /// <summary>The bytes of the median frame, so that a frame with a one-off allocation of several KB does not count as it would in a mean.</summary>
    private static double MedianBytes(int frames, Action frame)
    {
        var bytes = new long[frames];
        for (var i = 0; i < frames; i++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            frame();
            bytes[i] = GC.GetAllocatedBytesForCurrentThread() - before;
        }
        Array.Sort(bytes);
        return bytes[frames / 2];
    }

    /// <summary>Bytes the render loop allocates per compositor frame once the scene has been told whether to draw what is priced.</summary>
    private static double BytesPerFrame(CompositorCanvas canvas, bool animated)
    {
        canvas.Post(animated);
        return BytesPerFrame();
    }

    /// <summary>
    /// A ring of dots whose opacity tweens, that opacity drawn in one <c>FillDots</c> when <paramref name="batched"/>;
    /// <see cref="OnMessage"/> switches between drawing that opacity and drawing them opaque, one at a time.
    /// </summary>
    private sealed class DotScene(bool batched = false) : CompositorScene
    {
        private readonly SceneTarget[] _dots = [.. Enumerable.Range(0, 36).Select(_ => new SceneTarget())];
        private readonly SceneDot[] _batch = new SceneDot[36];
        private bool _animated = true;

        protected override void OnMessage(object message) => _animated = (bool)message;

        protected override void OnAttached() =>
            Presto.Animate(_dots, new()
            {
                ["Opacity"] = 0.15,
                Duration = 400,
                Delay = Presto.Stagger(8),
                Ease = Eases.InOutSine,
                Loop = true,
                Alternate = true,
            });

        protected override void OnRender(ImmediateDrawingContext context, Size size)
        {
            for (var i = 0; i < _dots.Length; i++)
            {
                var angle = i * Math.Tau / _dots.Length;
                var center = new Point(size.Width / 2 + Math.Cos(angle) * 18, size.Height / 2 + Math.Sin(angle) * 18);
                if (batched && _animated)
                    _batch[i] = new(center, 3, Colors.SteelBlue, _dots[i].Opacity);
                else
                    context.DrawEllipse(Brush(Colors.SteelBlue, _animated ? _dots[i].Opacity : 1), null, center, 3, 3);
            }
            if (batched && _animated)
                FillDots(context, _batch);
        }
    }

    /// <summary>Moving lines of 48 points, drawn while <see cref="OnMessage"/> says so and redrawn every frame by a timer that never ends.</summary>
    private sealed class StrokeScene(int lines) : CompositorScene
    {
        private readonly ScenePoint[] _points = new ScenePoint[lines * 48];
        private readonly SceneLine[] _lines = [.. Enumerable.Range(0, lines).Select(i => new SceneLine(i * 48, 48, Colors.SteelBlue))];
        private bool _drawn = true;

        protected override void OnMessage(object message) => _drawn = (bool)message;

        protected override void OnAttached() => Presto.CreateTimer();

        protected override void OnRender(ImmediateDrawingContext context, Size size)
        {
            for (var i = 0; i < _points.Length; i++)
                _points[i] = new(new(i % 48, 32 + (Math.Sin((i + Now) / 10) * 20)), 3, (i % 48) / 48d);
            if (_drawn)
                StrokeLines(context, _points, _lines);
        }
    }

    /// <summary>A canvas filled with one cached brush, redrawn every frame by a timer that never ends.</summary>
    private sealed class SolidScene : CompositorScene
    {
        protected override void OnAttached() => Presto.CreateTimer();

        protected override void OnRender(ImmediateDrawingContext context, Size size) => context.DrawRectangle(Brush(Colors.Red, 1), null, new Rect(size));
    }
}
