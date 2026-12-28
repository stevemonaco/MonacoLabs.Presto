using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Tests;

/// <summary>The determinate <see cref="ProgressRing"/> and its hold-to-confirm (GAPS-2-PLAN §10.2 65b).</summary>
public sealed class ProgressRingTests : BridgeTestBase
{
    private static ProgressRing Ring() => new() { Width = 100, Height = 100, Thickness = 4 };

    private static double[] Drawn(ProgressRing ring) =>
        ring.GetVisualChildren().Cast<Path>().Skip(ring.Segments).Select(fill => ((double[])PrestoAvalonia.Get(fill, "Draw")!)[1]).ToArray();

    [AvaloniaTheory]
    [InlineData(1, .25, new[] { .25 })]
    [InlineData(4, .625, new[] { 1, 1, .5, 0 })]
    public void ItDrawsItsValueAcrossItsSegments(int segments, double value, double[] drawn)
    {
        var ring = Ring();
        ring.Segments = segments;
        ring.Value = value;
        Show(ring);

        Assert.Equal(drawn, Drawn(ring));
        var radius = (100 - 4) / 2d;
        var span = segments == 1 ? 360 : (360d / segments) - ring.Gap;
        var tracks = ring.GetVisualChildren().Cast<Path>().Take(segments).ToArray();
        Assert.All(tracks, track => Assert.Equal(radius * span * Math.PI / 180, track.RenderedGeometry!.ContourLength, .5));
    }

    [AvaloniaFact]
    public void AHoldFillsTheRingAndConfirmsAtOneThenRewindsOnRelease()
    {
        var ring = Ring();
        ring.HoldDuration = 400;
        var confirmed = 0;
        ring.Confirmed += (_, _) => confirmed++;
        var window = Show(ring);
        var center = Center(ring, window);

        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(200, 16);
        Assert.InRange(ring.Value, .4, .6);
        Assert.Equal(0, confirmed);
        Frames.Advance(240, 16);
        Assert.Equal(1, ring.Value);
        Assert.Equal(1, confirmed);

        window.MouseUp(center, MouseButton.Left);
        Frames.Advance(Recipes.Tokens.Short + 32, 16);
        Assert.Equal(0, ring.Value);
        Assert.Equal(1, confirmed);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReleasingBeforeOneRewindsWithoutConfirming(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var ring = Ring();
        ring.HoldDuration = 400;
        var confirmed = false;
        ring.Confirmed += (_, _) => confirmed = true;
        var window = Show(ring);
        var center = Center(ring, window);

        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(200, 16);
        Assert.InRange(ring.Value, .4, .6);
        window.MouseUp(center, MouseButton.Left);
        Frames.Advance(16);
        if (reduced)
            Assert.Equal(0, ring.Value);
        else
            Assert.InRange(ring.Value, .01, .6);
        Frames.Advance(Recipes.Tokens.Short + 400, 16);

        Assert.Equal(0, ring.Value);
        Assert.Equal([0d], Drawn(ring));
        Assert.False(confirmed);
    }

    [AvaloniaFact]
    public void SpaceHoldsTheRingWhileFocused()
    {
        var ring = Ring();
        ring.HoldDuration = 200;
        var confirmed = false;
        ring.Confirmed += (_, _) => confirmed = true;
        var window = Show(ring);
        ring.Focus();

        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Frames.Advance(240, 16);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);

        Assert.True(confirmed);
    }

    [AvaloniaFact]
    public void AConfirmedHoldExecutesTheCommandAfterConfirmed()
    {
        var ring = Ring();
        ring.HoldDuration = 200;
        var order = new List<object?>();
        ring.Confirmed += (_, _) => order.Add("confirmed");
        ring.Command = new TestCommand(order.Add);
        ring.CommandParameter = "abandon";
        var window = Show(ring);
        var center = Center(ring, window);

        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(240, 16);
        window.MouseUp(center, MouseButton.Left);

        Assert.Equal(["confirmed", "abandon"], order);
    }

    [AvaloniaFact]
    public void ACommandThatCannotExecuteDisablesTheRingAndFollowsCanExecuteChanged()
    {
        var ring = Ring();
        ring.HoldDuration = 200;
        var command = new TestCommand(_ => { }) { Enabled = false };
        ring.Command = command;
        var window = Show(ring);
        var center = Center(ring, window);

        Assert.False(ring.IsEffectivelyEnabled);
        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(100, 16);
        window.MouseUp(center, MouseButton.Left);
        Assert.Equal(0, ring.Value);

        command.Enabled = true;
        Assert.True(ring.IsEffectivelyEnabled);
        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(100, 16);
        Assert.InRange(ring.Value, .3, .7);
        window.MouseUp(center, MouseButton.Left);

        ring.Command = new TestCommand(_ => { }) { Enabled = false };
        Assert.False(ring.IsEffectivelyEnabled);
        ring.Command = null;
        Assert.True(ring.IsEffectivelyEnabled);
    }

    [AvaloniaFact]
    public void AHoldRaisesHoldStartedOnceByPointerAndByKey()
    {
        var ring = Ring();
        ring.HoldDuration = 200;
        var started = new List<double>();
        ring.HoldStarted += (_, _) => started.Add(ring.Value);
        var window = Show(ring);
        var center = Center(ring, window);

        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(100, 16);
        window.MouseUp(center, MouseButton.Left);
        Frames.Advance(Recipes.Tokens.Short + 32, 16);
        Assert.Equal([0d], started);

        ring.Focus();
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Frames.Advance(48, 16);
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Frames.Advance(48, 16);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);

        Assert.Equal([0d, 0d], started);
    }

    [AvaloniaFact]
    public void ReleasingShortRaisesHoldCanceledOnceAndAConfirmedReleaseRaisesNone()
    {
        var ring = Ring();
        ring.HoldDuration = 200;
        var canceled = new List<double>();
        ring.HoldCanceled += (_, _) => canceled.Add(ring.Value);
        var window = Show(ring);
        var center = Center(ring, window);

        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(100, 16);
        var held = ring.Value;
        window.MouseUp(center, MouseButton.Left);
        Frames.Advance(Recipes.Tokens.Short + 32, 16);
        Assert.Equal([held], canceled);

        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(240, 16);
        window.MouseUp(center, MouseButton.Left);
        Frames.Advance(Recipes.Tokens.Short + 32, 16);
        Assert.Single(canceled);
    }

    public static MatrixTheoryData<string, string> HoldEnds() => new(["focus", "disabled", "hidden", "detached"], ["key", "mouse", "touch"]);

    [AvaloniaTheory]
    [MemberData(nameof(HoldEnds))]
    public void AHoldEndsWhenTheRingLosesFocusIsDisabledHiddenOrDetached(string cause, string input)
    {
        var ring = Ring();
        ring.Value = .2;
        ring.HoldDuration = 400;
        var (canceled, confirmed) = (0, 0);
        ring.HoldCanceled += (_, _) => canceled++;
        ring.Confirmed += (_, _) => confirmed++;
        ring.Command = new TestCommand(_ => confirmed++);
        var other = new Button { Height = 20 };
        var panel = new StackPanel { Children = { ring, other } };
        var window = Show(panel);
        var center = Center(ring, window);
        var touch = new Touch(window);
        // A touch focuses only as it is released, so the other causes end its hold on a ring that never had the focus.
        if (input == "key" || cause == "focus")
            ring.Focus();

        switch (input)
        {
            case "key":
                window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
                break;
            case "mouse":
                window.MouseDown(center, MouseButton.Left);
                break;
            default:
                touch.Press(1, center);
                break;
        }
        Frames.Advance(100, 16);
        Assert.InRange(ring.Value, .3, .7);

        switch (cause)
        {
            case "focus":
                other.Focus();
                break;
            case "disabled":
                ring.IsEnabled = false;
                break;
            case "hidden":
                panel.IsVisible = false;
                break;
            default:
                panel.Children.Remove(ring);
                break;
        }
        Assert.Equal(1, canceled);
        if (cause is "hidden" or "detached")
            Assert.Equal(.2, ring.Value);
        Frames.Advance(Recipes.Tokens.Short + 400, 16);
        Assert.Equal(.2, ring.Value);

        ring.IsEnabled = panel.IsVisible = true;
        if (cause == "detached")
            panel.Children.Insert(0, ring);
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(600, 16);
        switch (input)
        {
            case "key":
                window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
                break;
            case "mouse":
                window.MouseUp(center, MouseButton.Left);
                break;
            default:
                touch.Up(1, center);
                break;
        }
        Frames.Advance(Recipes.Tokens.Short + 32, 16);

        Assert.Equal(.2, ring.Value);
        Assert.Equal((1, 0), (canceled, confirmed));
    }

    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ASecondInputDuringAHoldStartsNothing(bool keyFirst, bool confirmedFirst)
    {
        var ring = Ring();
        ring.HoldDuration = 400;
        var (started, canceled, confirmed) = (0, 0, 0);
        ring.HoldStarted += (_, _) => started++;
        ring.HoldCanceled += (_, _) => canceled++;
        ring.Confirmed += (_, _) => confirmed++;
        var window = Show(ring);
        var center = Center(ring, window);
        ring.Focus();
        void Press(bool key)
        {
            if (key)
                window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            else
                window.MouseDown(center, MouseButton.Left);
        }
        void Release(bool key)
        {
            if (key)
                window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            else
                window.MouseUp(center, MouseButton.Left);
        }

        Press(keyFirst);
        Frames.Advance(confirmedFirst ? 440 : 100, 16);
        var held = ring.Value;
        Press(!keyFirst);
        Frames.Advance(48, 16);
        Release(!keyFirst);
        Frames.Advance(48, 16);
        if (confirmedFirst)
            Assert.Equal(1, ring.Value);
        else
            Assert.InRange(ring.Value, held + .2, held + .3);

        Frames.Advance(440, 16);
        Assert.Equal((1, 0, 1), (started, canceled, confirmed));
        Assert.Equal(1, ring.Value);

        Release(keyFirst);
        Frames.Advance(Recipes.Tokens.Short + 32, 16);
        Assert.Equal((1, 0, 1), (started, canceled, confirmed));
        Assert.Equal(0, ring.Value);
    }

    [AvaloniaFact]
    public void AHoldStartedHandlerThatMovesFocusCancelsTheHold()
    {
        var ring = Ring();
        ring.HoldDuration = 200;
        var other = new Button { Height = 20 };
        var (canceled, confirmed) = (0, 0);
        ring.HoldStarted += (_, _) => other.Focus();
        ring.HoldCanceled += (_, _) => canceled++;
        ring.Confirmed += (_, _) => confirmed++;
        var window = Show(new StackPanel { Children = { ring, other } });

        window.MouseDown(Center(ring, window), MouseButton.Left);
        Frames.Advance(400, 16);

        Assert.Equal((1, 0), (canceled, confirmed));
        Assert.Equal(0, ring.Value);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void ACommandThatDisablesTheRingAsItConfirmsRaisesNoHoldCanceled(double value)
    {
        var ring = Ring();
        ring.Value = value;
        ring.HoldDuration = 200;
        var (canceled, executed) = (0, 0);
        ring.HoldCanceled += (_, _) => canceled++;
        TestCommand command = null!;
        ring.Command = command = new TestCommand(_ =>
        {
            executed++;
            command.Enabled = false;
        });
        var window = Show(ring);
        var center = Center(ring, window);

        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(Recipes.Tokens.Short + 440, 16);
        window.MouseUp(center, MouseButton.Left);

        Assert.False(ring.IsEffectivelyEnabled);
        Assert.Equal((0, 1), (canceled, executed));
        Assert.Equal(value, ring.Value);
    }

    private static double[] ArcLengths(ProgressRing ring) =>
        ring.GetVisualChildren().Cast<Path>().Take(ring.Segments).Select(track => track.RenderedGeometry!.ContourLength).ToArray();

    [AvaloniaFact]
    public void ChangingSegmentsOrBrushesRebuildsTheArcsAndGapOrThicknessReshapesThemOnTheNextArrange()
    {
        var ring = Ring();
        ring.Value = .5;
        Show(ring);

        ring.Segments = 3;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(6, ring.GetVisualChildren().Count());
        Assert.Equal([1, .5, 0], Drawn(ring));

        ring.Fill = Brushes.Green;
        ring.Track = Brushes.Gray;
        Dispatcher.UIThread.RunJobs();
        var arcs = ring.GetVisualChildren().Cast<Path>().ToArray();
        Assert.All(arcs.Take(3), track => Assert.Same(Brushes.Gray, track.Stroke));
        Assert.All(arcs.Skip(3), fill => Assert.Same(Brushes.Green, fill.Stroke));

        ring.Gap = 30;
        ring.Thickness = 10;
        Dispatcher.UIThread.RunJobs();
        var radius = (100 - 10) / 2d;
        Assert.All(ArcLengths(ring), length => Assert.Equal(radius * (120 - 30) * Math.PI / 180, length, .5));
        Assert.All(ring.GetVisualChildren().Cast<Path>(), arc => Assert.Equal(10, arc.StrokeThickness));
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(-2)]
    public void ANonPositiveSegmentCountThrows(int segments)
    {
        var ring = Ring();

        Assert.Throws<ArgumentException>(() => ring.Segments = segments);
        Assert.Equal(1, ring.Segments);
    }

    [AvaloniaFact]
    public void ItMeasuresToZeroAndTakesTheSizeItIsArrangedAt()
    {
        var ring = new ProgressRing();

        ring.Measure(Size.Infinity);
        ring.Arrange(new Rect(0, 0, 80, 60));

        Assert.Equal(default, ring.DesiredSize);
        Assert.Equal(new Size(80, 60), ring.Bounds.Size);
        Assert.Equal((60 - 4) / 2d * 2 * Math.PI, ArcLengths(ring).Single(), .5);
    }

    [AvaloniaFact]
    public void ByDefaultItDrawsNoFillOverOneWholeFaintTrackFourDipsWide()
    {
        var ring = new ProgressRing { Width = 100, Height = 100 };
        Show(ring);

        Assert.Equal([0d], Drawn(ring));
        Assert.Equal((100 - 4) / 2d * 2 * Math.PI, ArcLengths(ring).Single(), .5);
        var (track, fill) = (ring.GetVisualChildren().Cast<Path>().First(), ring.GetVisualChildren().Cast<Path>().Last());
        Assert.Equal(Colors.White, ((ISolidColorBrush)fill.Stroke!).Color);
        Assert.Equal(1, fill.Stroke!.Opacity);
        Assert.Equal(Color.Parse("#66FFFFFF"), ((ISolidColorBrush)track.Stroke!).Color);
        Assert.All(ring.GetVisualChildren().Cast<Path>(), arc => Assert.Equal(4, arc.StrokeThickness));

        ring.Segments = 4;
        Dispatcher.UIThread.RunJobs();
        Assert.All(ArcLengths(ring), length => Assert.Equal((100 - 4) / 2d * (90 - 6) * Math.PI / 180, length, .5));
    }

    [AvaloniaFact]
    public void WithoutAHoldDurationItTakesNoHolds()
    {
        var ring = new ProgressRing { Width = 100, Height = 100 };
        var window = Show(ring);
        var center = Center(ring, window);

        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(200, 16);
        window.MouseUp(center, MouseButton.Left);

        Assert.Equal(0, ring.HoldDuration);
        Assert.False(ring.Focusable);
        Assert.Equal(0, ring.Value);
    }

    [AvaloniaFact]
    public void WithoutACommandTheRingIsEnabledAndAHoldConfirms()
    {
        var ring = Ring();
        ring.HoldDuration = 200;
        var confirmed = false;
        ring.Confirmed += (_, _) => confirmed = true;
        var window = Show(ring);
        var center = Center(ring, window);

        window.MouseDown(center, MouseButton.Left);
        Frames.Advance(240, 16);
        window.MouseUp(center, MouseButton.Left);

        Assert.Null(ring.Command);
        Assert.Null(ring.CommandParameter);
        Assert.True(ring.IsEffectivelyEnabled);
        Assert.True(confirmed);
    }

    [AvaloniaFact]
    public void RebuildingArcsDisposesPreviousThicknessBindingsSoOldPathsAreCollectable()
    {
        var ring = Ring();
        var window = Show(ring);

        var dropped = CaptureAndRebuild(ring, window);
        Dispatcher.UIThread.RunJobs();
        FlushAndCollect(window);

        Assert.All(dropped, path => Assert.False(path.IsAlive, "a replaced ProgressRing arc stayed rooted by its Thickness binding"));

        window.Content = null;
        Dispatcher.UIThread.RunJobs();
        ring.Thickness = 9;
        window.Content = ring;
        Dispatcher.UIThread.RunJobs();
        Assert.All(ring.GetVisualChildren().Cast<Path>(), arc => Assert.Equal(9, arc.StrokeThickness));

        ring.Thickness = 12;
        Dispatcher.UIThread.RunJobs();
        Assert.All(ring.GetVisualChildren().Cast<Path>(), arc => Assert.Equal(12, arc.StrokeThickness));
        GC.KeepAlive(ring);
    }

    [AvaloniaFact]
    public void ToAutomationItIsAReadOnlyRangeFromZeroToOne()
    {
        var ring = Ring();
        ring.Value = .25;
        AutomationProperties.SetName(ring, "Download");
        Show(ring);

        var peer = ControlAutomationPeer.CreatePeerForElement(ring);
        var range = peer.GetProvider<IRangeValueProvider>()!;

        Assert.Equal(AutomationControlType.ProgressBar, peer.GetAutomationControlType());
        Assert.True(peer.IsControlElement());
        Assert.Equal("Download", peer.GetName());
        Assert.Equal((0, 1, .25), (range.Minimum, range.Maximum, range.Value));
        Assert.True(range.IsReadOnly);
        Assert.Throws<InvalidOperationException>(() => range.SetValue(.5));
        Assert.Equal(.25, ring.Value);

        ring.Value = 1.2;
        Assert.Equal(1, range.Value);
    }

    [AvaloniaFact]
    public void ToAutomationARingHeldToConfirmIsAButtonWithNeitherInvokeNorRange()
    {
        var ring = Ring();
        var peer = ControlAutomationPeer.CreatePeerForElement(ring);

        ring.HoldDuration = 400;
        Assert.Equal(AutomationControlType.Button, peer.GetAutomationControlType());
        Assert.Null(peer.GetProvider<IInvokeProvider>());
        Assert.Null(peer.GetProvider<IRangeValueProvider>());

        ring.HoldDuration = 0;
        Assert.Equal(AutomationControlType.ProgressBar, peer.GetAutomationControlType());
        Assert.NotNull(peer.GetProvider<IRangeValueProvider>());
    }

    [AvaloniaFact]
    public void AFollowedValueIsReportedToAutomationOnceAndNotPerFrame()
    {
        var ring = Ring();
        var progress = new Border();
        Follow.Bind(ring, ProgressRing.ValueProperty, progress.GetObservable(Visual.OpacityProperty).ToBinding(), new() { Duration = 400, Ease = "linear" });
        progress.Opacity = 0;
        Show(ring);
        Frames.Advance(600, 16);
        var changes = AutomationTree.Changes<double>(ring, RangeValuePatternIdentifiers.ValueProperty);
        var range = ControlAutomationPeer.CreatePeerForElement(ring).GetProvider<IRangeValueProvider>()!;

        progress.Opacity = .5;
        Frames.Advance(208, 16);
        Assert.InRange(range.Value, .2, .3);
        Assert.Empty(changes);
        Frames.Advance(3000, 16);

        Assert.Equal([(0, .5)], changes);
    }

    [AvaloniaTheory]
    [InlineData(TimeUnit.Milliseconds)]
    [InlineData(TimeUnit.Seconds)]
    public void AValueThatNeverRestsIsReportedToAutomationOnceASecond(TimeUnit unit)
    {
        Presto.Engine.TimeUnit = unit;
        try
        {
            var ring = Ring();
            Show(ring);
            var changes = AutomationTree.Changes<double>(ring, RangeValuePatternIdentifiers.ValueProperty);

            for (var frame = 1; frame <= 200; frame++)
            {
                ring.Value = frame / 200d;
                Frames.Advance(20);
            }
            Frames.Advance(3000, 20);

            Assert.InRange(changes.Count, 3, 5);
            Assert.Equal(1, changes[^1].New);
        }
        finally
        {
            Presto.Engine.TimeUnit = TimeUnit.Milliseconds;
        }
    }

    [AvaloniaFact]
    public void AHoldReportsNoValueToAutomation()
    {
        var ring = Ring();
        ring.HoldDuration = 400;
        var window = Show(ring);
        var changes = AutomationTree.Changes<double>(ring, RangeValuePatternIdentifiers.ValueProperty);

        window.MouseDown(Center(ring, window), MouseButton.Left);
        Frames.Advance(3000, 16);

        Assert.Equal(1, ring.Value);
        Assert.Empty(changes);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> CaptureAndRebuild(ProgressRing ring, Window window)
    {
        var dropped = new List<WeakReference>();
        void Record()
        {
            foreach (var child in ring.GetVisualChildren())
                dropped.Add(new WeakReference(child));
        }

        Record();
        ring.Segments = 3;
        Dispatcher.UIThread.RunJobs();

        Record();
        ring.Fill = Brushes.Green;
        Dispatcher.UIThread.RunJobs();

        Record();
        ring.Track = Brushes.Gray;
        Dispatcher.UIThread.RunJobs();

        window.CaptureRenderedFrame()?.Dispose();
        return dropped;
    }
}
