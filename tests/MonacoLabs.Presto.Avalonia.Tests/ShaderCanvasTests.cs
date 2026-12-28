using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Platform;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="ShaderCanvas"/> under the frozen compositor clock, where only the compositor moves unless a test advances the main engine.</summary>
public sealed class ShaderCanvasTests : CompositorTestBase
{
    private const string Field = "uniform float level; uniform float time; uniform float2 size; half4 main(float2 p) { return half4(level, fract(time), size.x / 1000, 1); }";
    private const string Still = "uniform float level; half4 main(float2 p) { return half4(level, 0, 0, 1); }";
    private const string Spot = "uniform float level; uniform float2 spot; half4 main(float2 p) { return half4(level, spot.x / 64, 0, 1); }";
    private const string Pointer = "uniform float2 pointer; half4 main(float2 p) { return half4(pointer.x / 64, pointer.y / 64, 0, 1); }";

    private readonly Func<IReadOnlyList<Window>?> _lifetimeWindows = HiddenSignal.Windows;
    private readonly List<Window> _windows = [];

    public ShaderCanvasTests() => HiddenSignal.Windows = () => _windows;

    public override void Dispose()
    {
        HiddenSignal.Windows = _lifetimeWindows;
        HiddenSignal.Update();
        base.Dispose();
    }

    [AvaloniaFact]
    public void AUniformSetOnTheUIThreadReachesTheSceneOnTheNextFrameWithItsLatestValue()
    {
        var canvas = ShowCanvas(Still);
        var effect = canvas.ShaderEffect!;

        effect["level"] = .25;
        effect["level"] = .5;
        var before = Level(canvas);
        Tick();
        var next = Level(canvas);
        Tick();

        Assert.Equal(0, before);
        Assert.Equal(.5, next, 5);
        AssertNear(Color.FromRgb(128, 0, 0), Row(canvas, 32)[32]);
    }

    [AvaloniaFact]
    public void TheFillCombinesWithWhatIsUnderItByItsBlendAndAChangedBlendShowsOnTheNextFrames()
    {
        var canvas = new ShaderCanvas
        {
            ShaderEffect = new ShaderEffect(ShaderProgram.Shader("half4 main(float2 p) { return half4(0.5, 0.5, 0.5, 1); }")),
            Blend = Blend.Multiply,
            Width = 64,
            Height = 64,
        };
        var window = new Window { Content = canvas, Background = new SolidColorBrush(Color.FromRgb(64, 128, 255)), Width = 64, Height = 64 };
        _windows.Add(window);
        window.Show();
        Tick();
        Tick();
        var multiplied = Row(canvas, 32)[32];

        canvas.Blend = Blend.Screen;
        Tick();
        Tick();

        AssertNear(Color.FromRgb(32, 64, 128), multiplied);
        AssertNear(Color.FromRgb(160, 192, 255), Row(canvas, 32)[32]);
    }

    [AvaloniaFact]
    public void TimeFollowsTheCompositorClockInSecondsAndWrapsAtTimeWrap()
    {
        var canvas = ShowCanvas(Field);
        var start = Time(canvas);

        TickFor(480);
        var elapsed = Time(canvas) - start;
        canvas.TimeWrap = .25;
        List<double> times = [];
        for (var i = 0; i < 40; i++)
        {
            Tick(Frame);
            times.Add(Time(canvas));
        }

        Assert.InRange(elapsed, .48 - (Frame / 1000), .48 + (Frame / 1000));
        Assert.All(times, time => Assert.InRange(time, 0, .25));
        Assert.Contains(times.Zip(times.Skip(1)), pair => pair.Second < pair.First);
    }

    [AvaloniaFact]
    public void SizeFollowsTheBounds()
    {
        var canvas = ShowCanvas(Field);
        var shown = SizeOf(canvas);

        canvas.Width = 32;
        Tick();
        Tick();

        Assert.Equal(new Size(64, 64), shown);
        Assert.Equal(new Size(32, 64), SizeOf(canvas));
    }

    [AvaloniaFact]
    public void AnAnimationAdvancesWhileTheMainEngineNeverTicks()
    {
        var canvas = ShowCanvas(Still);

        canvas.Animate(Presto.Build().Property("level", to: 1).Duration(1000).Ease("linear"));

        Assert.True(Pump(() => Level(canvas) > 0), "the animation never advanced");
        var advanced = Level(canvas);
        Assert.True(Pump(() => Level(canvas) > advanced), "the animation stopped advancing");
        Assert.Equal(0, canvas.ShaderEffect!["level"]);
        Assert.Null(Presto.Engine._head);
    }

    [AvaloniaFact]
    public void AnAnimationStartedBeforeTheCanvasIsShownPlaysOnceItIs()
    {
        var canvas = new ShaderCanvas { ShaderEffect = new ShaderEffect(ShaderProgram.Shader(Still)), Width = 64, Height = 64 };

        var handle = canvas.Animate(b => b.Property("level", to: .4).Duration(100));
        ShowCanvas(canvas);

        Assert.True(Pump(() => handle.Then().IsCompleted), "the animation never completed");
        Assert.Equal(.4, Level(canvas), 3);
    }

    [AvaloniaFact]
    public void TheHandlePausesSeeksCancelsAndResolvesThenOnTheUIThread()
    {
        var canvas = ShowCanvas(Still);
        var handle = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(1000).Ease("linear"));
        Assert.True(Pump(() => Level(canvas) > 0), "the animation never advanced");

        handle.Pause();
        Tick();
        var paused = Level(canvas);
        TickFor(160);
        Assert.Equal(paused, Level(canvas));

        handle.Seek(500);
        Tick();
        Assert.Equal(.5, Level(canvas), 3);

        handle.Resume();
        Assert.True(Pump(() => Level(canvas) > .5), "the animation never resumed");

        handle.Cancel();
        Tick();
        var canceled = Level(canvas);
        TickFor(160);
        Assert.Equal(canceled, Level(canvas));
        Assert.False(handle.Then().IsCompleted);

        var done = canvas.Animate(Presto.Build().Property("level", to: .2).Duration(100));
        bool? onUIThread = null;
        _ = Await();
        Assert.True(Pump(() => onUIThread is not null), "the await never resumed");
        Assert.True(onUIThread);
        Assert.Equal(.2, Level(canvas), 3);

        async Task Await()
        {
            await done;
            onUIThread = Dispatcher.UIThread.CheckAccess();
        }
    }

    [AvaloniaFact]
    public async Task ThenNeverResumesInline()
    {
        var canvas = ShowCanvas(Still);
        var handle = canvas.Animate(Presto.Build().Property("level", to: .2).Duration(100));
        var uiThread = Environment.CurrentManagedThreadId;
        var inline = handle.Then().ContinueWith(_ => Environment.CurrentManagedThreadId == uiThread, TaskContinuationOptions.ExecuteSynchronously);

        Assert.True(Pump(() => handle.Then().IsCompleted), "the animation never completed");

        Assert.False(await inline);
    }

    [AvaloniaFact]
    public async Task ThenRunsItsCallbackAndGivesTheHandle()
    {
        var canvas = ShowCanvas(Still);
        var canceled = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(100));
        List<ShaderAnimation> calls = [];
        _ = canceled.Then(calls.Add);
        _ = canceled.Cancel();
        var handle = canvas.Animate(Presto.Build().Property("level", to: .2).Duration(100));
        Task<ShaderAnimation>? then = null;
        then = handle.Then(ended =>
        {
            Assert.False(then!.IsCompleted, "the task completed before the callback ran");
            calls.Add(ended.Cancel());
        });
        var orCancel = handle.ThenOrCancel();

        Assert.True(Pump(() => then.IsCompleted), "the animation never completed");

        Assert.Equal([handle], calls);
        Assert.Same(handle, await then);
        Assert.Same(handle, await orCancel);
        Assert.Same(handle, await handle);
        Assert.Same(handle, await handle.ThenOrCancel());
        _ = handle.Then(calls.Add);
        Assert.Equal([handle, handle], calls);
    }

    [AvaloniaTheory]
    [InlineData("running")]
    [InlineData("completed")]
    [InlineData("canceled")]
    public void RevertPutsTheUniformsBackAndEndsTheHandle(string when)
    {
        var canvas = ShowCanvas(Still, canvas => canvas.ShaderEffect!["level"] = .3);
        var handle = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(when == "completed" ? 100 : 1000));
        var wait = handle.ThenOrCancel();
        Assert.True(Pump(() => when == "completed" ? handle.Then().IsCompleted : Level(canvas) > .3), "the animation never got there");
        if (when == "canceled")
            handle.Cancel();

        handle.Revert();
        Tick();
        Assert.Equal(.3, Level(canvas), 5);
        handle.Resume();
        handle.Seek(50);
        TickFor(160);

        Assert.Equal(.3, Level(canvas), 5);
        Assert.Equal(when != "completed", wait.IsCanceled);
        Assert.Equal(when == "completed", handle.Then().IsCompleted);
    }

    [AvaloniaFact]
    public void RevertBeforeTheCanvasIsShownLeavesTheUniforms()
    {
        var canvas = new ShaderCanvas { ShaderEffect = new ShaderEffect(ShaderProgram.Shader(Still)), Width = 64, Height = 64 };
        var handle = canvas.Animate(b => b.Property("level", from: .5, to: 1).Duration(1000));

        handle.Revert();
        ShowCanvas(canvas);
        TickFor(160);

        Assert.Equal(0, Level(canvas));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RevertAfterADetachOrAnEffectSwapDoesNothing(bool swaps)
    {
        var canvas = ShowCanvas(Still);
        var window = WindowOf(canvas);
        var handle = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(1000));
        Assert.True(Pump(() => Level(canvas) > 0), "the animation never advanced");
        if (!swaps)
            window.Content = null;
        canvas.ShaderEffect = new ShaderEffect(ShaderProgram.Shader(Still)) { ["level"] = .3 };
        window.Content = canvas;
        Tick();

        handle.Revert();
        TickFor(160);

        Assert.Equal(.3, Level(canvas), 5);
    }

    [AvaloniaFact]
    public void RevertingTheScopeRevertsItsShaderAnimation()
    {
        var canvas = ShowCanvas(Spot);
        var scope = new Scope();
        ShaderAnimation replaced = null!;
        scope.Execute(_ =>
        {
            replaced = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(1000));
            canvas.Animate(Presto.Build().Property("spot", to: TweenValue.Of(new Point(32, 0))).Duration(1000));
        });
        Assert.True(Pump(() => Level(canvas) > 0), "the animation never advanced");
        scope.Execute(_ => canvas.Animate(Presto.Build().Property("level", to: .5).Duration(1000)));
        Assert.True(Pump(() => replaced.Animation!.Canceled), "the first animation was never replaced");

        scope.Revert();
        TickFor(160);

        Assert.Equal(0, Level(canvas));
        Assert.Equal(default, Float2(canvas, 1));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AScopeDropsRevertedAndDetachedShaderAnimations(bool detaches)
    {
        var canvas = ShowCanvas(Still);
        var scope = new Scope();
        for (var i = 0; i < 64; i++)
        {
            ShaderAnimation handle = null!;
            scope.Execute(_ => handle = canvas.Animate(b => b.Property("level", to: 1)));
            if (!detaches)
                handle.Revert();
            else if (i == 30)
                WindowOf(canvas).Content = null;
        }

        Assert.True(scope.RevertibleCount < 64, $"{scope.RevertibleCount} handles held");
    }

    [AvaloniaFact]
    public async Task ThenOrCancelCompletesWhenTheAnimationCompletes()
    {
        var canvas = ShowCanvas(Still);
        var handle = canvas.Animate(Presto.Build().Property("level", to: .2).Duration(100));
        using var source = new CancellationTokenSource();
        var tokened = handle.ThenOrCancel(source.Token);
        var task = handle.ThenOrCancel();

        source.Cancel();
        Assert.True(Pump(() => task.IsCompleted), "the animation never completed");

        await task;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tokened);
        Assert.True(handle.ThenOrCancel().IsCompletedSuccessfully);
    }

    [AvaloniaTheory]
    [InlineData("cancel")]
    [InlineData("detach")]
    [InlineData("swap")]
    [InlineData("replace")]
    public async Task ThenOrCancelIsCanceledByCancelADetachOrAnEffectSwap(string how)
    {
        var canvas = ShowCanvas(Still);
        var handle = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(1000));
        var task = handle.ThenOrCancel();
        Assert.True(Pump(() => Level(canvas) > 0), "the animation never advanced");

        switch (how)
        {
            case "cancel":
                _ = handle.Cancel();
                break;
            case "detach":
                WindowOf(canvas).Content = null;
                break;
            case "swap":
                canvas.ShaderEffect = new ShaderEffect(ShaderProgram.Shader(Still));
                break;
            case "replace":
                _ = canvas.Animate(Presto.Build().Property("level", to: 0).Duration(1000));
                Pump(() => task.IsCompleted);
                break;
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(handle.ThenOrCancel().IsCanceled);
        Assert.False(handle.Then().IsCompleted);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASwapBeforeTheAttachCancelsAQueuedAnimation(bool swapsBack)
    {
        var effect = new ShaderEffect(ShaderProgram.Shader(Still));
        var canvas = new ShaderCanvas { ShaderEffect = effect, Width = 64, Height = 64 };
        var handle = canvas.Animate(b => b.Property("level", to: 1).Duration(100));
        var task = handle.ThenOrCancel();

        canvas.ShaderEffect = new ShaderEffect(ShaderProgram.Shader(Still));
        if (swapsBack)
            canvas.ShaderEffect = effect;
        var canceled = task.IsCanceled;
        ShowCanvas(canvas);
        TickFor(160);

        Assert.True(canceled);
        Assert.Equal(0, Level(canvas));
        Assert.False(handle.Then().IsCompleted);
    }

    [AvaloniaTheory]
    [InlineData("cancel")]
    [InlineData("swap")]
    [InlineData("detach")]
    public void ACompletionThatArrivesAfterTheEndIsIgnored(string how)
    {
        var canvas = ShowCanvas(Still);
        var handle = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(100));
        // The frame that completes the animation posts the completion, which waits for the next tick's dispatcher jobs.
        Assert.True(Pump(() => Level(canvas) == 1), "the animation never completed");
        Assert.False(handle.Then().IsCompleted);

        switch (how)
        {
            case "cancel":
                handle.Cancel();
                break;
            case "swap":
                canvas.ShaderEffect = new ShaderEffect(ShaderProgram.Shader(Still));
                break;
            case "detach":
                WindowOf(canvas).Content = null;
                break;
        }
        Tick();

        Assert.False(handle.Then().IsCompleted);
        Assert.True(handle.ThenOrCancel().IsCanceled);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResumingAReplacedAnimationDoesNotReviveIt(bool seeks)
    {
        var canvas = ShowCanvas(Still);
        var replaced = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(1000));
        Assert.True(Pump(() => Level(canvas) > 0), "the animation never advanced");
        canvas.Animate(Presto.Build().Property("level", to: 1).Duration(1000));
        // The frame that starts the second cancels the first, whose handle hears of it in the next tick's dispatcher jobs.
        Assert.True(Pump(() => replaced.Animation!.Canceled), "the first animation was never replaced");
        var level = Level(canvas);

        if (seeks)
            replaced.Seek(0);
        else
            replaced.Resume();
        Tick(Frame);

        Assert.True(replaced.Animation!.Canceled);
        Assert.True(Level(canvas) > level, "the second animation lost the uniform");
    }

    [AvaloniaFact]
    public void SwappingTheEffectSendsItsProgramAndValuesAndEndsTheAnimation()
    {
        var canvas = ShowCanvas(Still);
        var handle = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(1000));
        Assert.True(Pump(() => Level(canvas) > 0), "the animation never advanced");
        var swapped = new ShaderEffect(ShaderProgram.Shader(Still)) { ["level"] = .3 };

        canvas.ShaderEffect = swapped;
        handle.Seek(1000);
        TickFor(160);

        Assert.Same(swapped.Program, canvas.Scene!.Effect!.Program);
        Assert.Equal(.3, Level(canvas), 5);
    }

    [AvaloniaFact]
    public void AHiddenAppStopsTimeAndResumesItWhereItWas()
    {
        var canvas = ShowCanvas(Field);
        TickFor(160);
        var window = WindowOf(canvas);

        window.WindowState = WindowState.Minimized;
        Tick();
        var hidden = Time(canvas);
        TickFor(500);
        var whileHidden = Time(canvas);
        window.WindowState = WindowState.Normal;
        Tick(Frame);

        Assert.Equal(hidden, whileHidden);
        Assert.True(Pump(() => Time(canvas) > hidden), "time never resumed");
        Assert.InRange(Time(canvas), hidden, hidden + (3 * Frame / 1000));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReducedMotionHoldsTimeAtReducedTimeAndResumesFromWhereItStopped(bool reduceAll)
    {
        var canvas = ShowCanvas(Field, canvas => canvas.ReducedTime = 2.5);
        TickFor(160);
        var before = Time(canvas);

        Reduce(reduceAll, true);
        Tick();
        Tick();
        var held = Time(canvas);
        TickFor(320);
        var stillHeld = Time(canvas);
        Reduce(reduceAll, false);
        Tick(Frame);

        Assert.Equal(2.5, held, 5);
        Assert.Equal(2.5, stillHeld, 5);
        Assert.True(Pump(() => Time(canvas) != 2.5 && Time(canvas) > before), "time never resumed");
        Assert.InRange(Time(canvas), before, before + (4 * Frame / 1000));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnimatePlaysTheReducedFormByTheFlagWhenItIsCalled(bool reduced)
    {
        var canvas = ShowCanvas(Still);
        Presto.Engine.Defaults.ReducedMotion = reduced;

        var handle = canvas.Animate(Presto.Build().Property("level", to: 1).Duration(200).WhenReduced(r => r.Property("level", to: .5)));
        Presto.Engine.Defaults.ReducedMotion = !reduced;

        Assert.True(Pump(() => handle.Then().IsCompleted), "the animation never completed");
        Assert.Equal(reduced ? .5 : 1, Level(canvas), 3);
    }

    [AvaloniaFact]
    public void WithoutShaderSupportTheCanvasDrawsItsBackground()
    {
        var program = ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader(Still));
        var canvas = ShowCanvas(new ShaderCanvas { ShaderEffect = new ShaderEffect(program), Background = Brushes.Red, Width = 64, Height = 64 });
        var drawn = Row(canvas, 32)[32];

        canvas.Background = Brushes.Blue;
        Tick();
        Tick();

        AssertNear(Colors.Red, drawn);
        AssertNear(Colors.Blue, Row(canvas, 32)[32]);
    }

    [AvaloniaFact]
    public void AnEffectOfAnotherKindThrowsArgumentExceptionAndLeavesThePropertyUnchanged()
    {
        var canvas = new ShaderCanvas();

        Assert.Throws<ArgumentException>(() => canvas.ShaderEffect = new ShaderEffect(ShaderProgram.ColorFilter(ShaderProgramTests.Invert)));
        Assert.Null(canvas.ShaderEffect);
    }

    [AvaloniaFact]
    public void ACanvasWhoseProgramHasNoTimeStopsRequestingFramesOnceIdle()
    {
        var canvas = ShowCanvas(Still);
        var scene = canvas.Scene!;

        canvas.Animate(Presto.Build().Property("level", to: 1).Duration(80));
        Assert.True(Pump(() => Level(canvas) == 1 && scene.Engine._head is null), "the animation never completed");
        Pump(static () => false, 3);
        var idle = scene.Engine._lastTickTime;
        Pump(static () => false, 5);

        Assert.Equal(idle, scene.Engine._lastTickTime);
    }

    [AvaloniaFact]
    public void ARedrawWhoseUniformsDidNotChangeKeepsTheSnapshotTheShaderWasBuiltFrom()
    {
        var canvas = ShowCanvas("uniform float2 size; uniform float2 pointer; half4 main(float2 p) { return half4(size.x / 64, 0, 0, 1); }");
        var drawn = Copy(canvas).Snapshot;

        canvas.Background = Brushes.Blue;
        Tick();
        Tick();

        Assert.Equal(new Point(64, 64), Float2(canvas, 0));
        Assert.True(drawn == Copy(canvas).Snapshot, "the redraw rebuilt the snapshot");
    }

    [AvaloniaFact]
    public void AFollowedUniformTracksItsMotionValueOnTheNextCompositorFrame()
    {
        var canvas = ShowCanvas(Spot);
        var level = Presto.CreateMotionValue(.25);
        var (x, y) = (Presto.CreateMotionValue(), Presto.CreateMotionValue());

        canvas.Follow("level", level);
        canvas.Follow("spot", x, y);
        Tick();
        var started = Level(canvas);
        level.Set(.75);
        x.Set(10);
        y.Set(20);
        Frames.Advance(Frame);
        Tick();

        Assert.Equal(.25, started, 5);
        Assert.Equal(.75, Level(canvas), 5);
        Assert.Equal(new Point(10, 20), Float2(canvas, 1));
        Assert.Equal(.75, canvas.ShaderEffect!["level"], 5);
    }

    [AvaloniaFact]
    public void DisposingStopsFollowingAndDetachingSuspendsItUntilTheCanvasReattaches()
    {
        var canvas = ShowCanvas(Still);
        var window = WindowOf(canvas);
        var level = Presto.CreateMotionValue(.25);
        var follower = canvas.Follow("level", level);
        Tick();

        window.Content = null;
        level.Set(.5);
        Frames.Advance(Frame);
        var whileDetached = canvas.ShaderEffect!["level"];
        window.Content = canvas;
        Tick();
        Tick();
        var reattached = Level(canvas);
        follower.Dispose();
        level.Set(.75);
        Frames.Advance(Frame);
        Tick();

        Assert.Equal(.25, whileDetached, 5);
        Assert.Equal(.5, reattached, 5);
        Assert.Equal(.5, Level(canvas), 5);
    }

    [AvaloniaFact]
    public void FollowingAnUndeclaredNameOrTheWrongNumberOfComponentsThrowsArgumentException()
    {
        var canvas = ShowCanvas(Spot);
        var value = Presto.CreateMotionValue();

        Assert.Throws<ArgumentException>(() => canvas.Follow("missing", value));
        Assert.Throws<ArgumentException>(() => canvas.Follow("spot", value));
        Assert.Throws<ArgumentException>(() => canvas.Follow("level", value, value));
        Assert.Throws<InvalidOperationException>(() => new ShaderCanvas().Follow("level", value));
    }

    [AvaloniaFact]
    public void PointerReadsThePositionOverTheCanvasUnderAControlLaidOverItAndMinusOneOutside()
    {
        var canvas = new ShaderCanvas
        {
            ShaderEffect = new ShaderEffect(ShaderProgram.Shader(Pointer)),
            Width = 64,
            Height = 64,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var cover = new Border { Background = Brushes.Transparent };
        cover.PointerMoved += (_, e) => e.Handled = true;
        var window = new Window { Content = new Grid { Children = { canvas, cover } }, Width = 100, Height = 100 };
        _windows.Add(window);
        IPointer? mouse = null;
        window.PointerMoved += (_, e) => mouse = e.Pointer;
        window.Show();
        Tick();
        var unmoved = Float2(canvas, 0);

        window.MouseMove(new Point(20, 30));
        Tick();
        var over = Float2(canvas, 0);
        window.MouseMove(new Point(90, 30));
        Tick();
        var beside = Float2(canvas, 0);
        window.MouseMove(new Point(40, 10));
        Tick();
        window.RaiseEvent(new PointerEventArgs(InputElement.PointerExitedEvent, window, mouse!, window, new Point(-1, 10), 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other), KeyModifiers.None));
        // Nothing else redraws the window here, so the copy takes the pointer in the draw a frame after the message.
        Tick();
        Tick();

        Assert.Equal(new Point(-1, -1), unmoved);
        Assert.Equal(new Point(20, 30), over);
        Assert.Equal(new Point(-1, -1), beside);
        Assert.Equal(new Point(-1, -1), Float2(canvas, 0));
    }

    [AvaloniaFact]
    public void AProgramWhosePointerIsNotAFloat2IsNotGivenOne()
    {
        var canvas = ShowCanvas("uniform float pointer; half4 main(float2 p) { return half4(pointer, 0, 0, 1); }");

        WindowOf(canvas).MouseMove(new Point(20, 30));
        Tick();
        Tick();

        Assert.Equal(0, Copy(canvas)["pointer"]);
    }

    [AvaloniaFact]
    public void NeitherItNorItsInnerCanvasIsAnAutomationElement()
    {
        var peer = AutomationTree.Peer(ShowCanvas(Field));

        Assert.False(peer.IsControlElement());
        Assert.False(Assert.Single(peer.GetChildren()).IsControlElement());
    }

    private ShaderCanvas ShowCanvas(string sksl, Action<ShaderCanvas>? configure = null)
    {
        var canvas = new ShaderCanvas { ShaderEffect = new ShaderEffect(ShaderProgram.Shader(sksl)), Width = 64, Height = 64 };
        configure?.Invoke(canvas);
        return ShowCanvas(canvas);
    }

    private ShaderCanvas ShowCanvas(ShaderCanvas canvas)
    {
        var window = new Window { Content = canvas, Background = Brushes.White, Width = 64, Height = 64 };
        _windows.Add(window);
        window.Show();
        Tick();
        Tick();
        return canvas;
    }

    private static void Reduce(bool reduceAll, bool on)
    {
        if (reduceAll)
            Presto.Engine.Defaults.ReduceAll = on;
        else
            Presto.Engine.Defaults.ReducedMotion = on;
    }

    private static ShaderEffect Copy(ShaderCanvas canvas) => canvas.Scene!.Effect!;

    private static double Level(ShaderCanvas canvas) => Copy(canvas)["level"];

    private static double Time(ShaderCanvas canvas) => Copy(canvas)["time"];

    private static Size SizeOf(ShaderCanvas canvas) => new(Copy(canvas).Snapshot[2], Copy(canvas).Snapshot[3]);

    private static Point Float2(ShaderCanvas canvas, int offset) => new(Copy(canvas).Snapshot[offset], Copy(canvas).Snapshot[offset + 1]);
}
