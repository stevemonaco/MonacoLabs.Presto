using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Events;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="Scroll.SmoothProperty"/>: a 200 by 200 scroller over 1000 units of content, so the offset runs 0 to 800.</summary>
public sealed class ScrollSmoothTests : BridgeTestBase
{
    private const double Ease = 300;
    private static readonly Point Inside = new(100, 100);
    private static readonly Point OverInner = new(100, 50);

    private static ScrollStage Show(double trail = 600)
    {
        var stage = ScrollStage.Show(trail: trail);
        Scroll.SetSmooth(stage.Scroller, true);
        return stage;
    }

    [AvaloniaFact]
    public void ANotchEasesToItsStepAndLandsExactly()
    {
        var (window, scroller, _, _) = Show();

        window.MouseWheel(Inside, new Vector(0, -1));
        Assert.Equal(0, scroller.Offset.Y);

        Frames.Advance(100, 16);
        Assert.InRange(scroller.Offset.Y, 1, 49);

        Frames.Advance(Ease, 16);
        Assert.Equal(50, scroller.Offset.Y);
        Assert.False(Presto.Engine.IsRunning);
    }

    [AvaloniaFact]
    public void QuickNotchesAccumulateIntoOneTarget()
    {
        var (window, scroller, _, _) = Show();

        for (var i = 0; i < 3; i++)
        {
            window.MouseWheel(Inside, new Vector(0, -1));
            Frames.Advance(32, 16);
        }
        Assert.InRange(scroller.Offset.Y, 1, 149);

        Frames.Advance(Ease, 16);
        Assert.Equal(150, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void ANotchEasesFromItsOwnTimeWithoutAHeadStart()
    {
        var (window, scroller, _, _) = Show();
        Frames.Advance(48, 16);

        window.MouseWheel(Inside, new Vector(0, -1));
        Frames.Advance(16);

        Assert.Equal(50 * Eases.OutQuad(16 / Ease), scroller.Offset.Y, 6);
    }

    [AvaloniaFact]
    public void ANotchMidEaseCarriesOnFromTheLastFrameWithoutAStall()
    {
        var (window, scroller, _, _) = Show();
        window.MouseWheel(Inside, new Vector(0, -1));
        Frames.Advance(64, 16);
        var from = scroller.Offset.Y;

        Presto.Engine._timeOffset += 10;
        window.MouseWheel(Inside, new Vector(0, -1));
        Frames.Advance(6);

        Assert.Equal(from + (100 - from) * Eases.OutQuad(16 / Ease), scroller.Offset.Y, 6);
    }

    [AvaloniaFact]
    public void ANotchPastTheEndWhileEasingIsSwallowedInsteadOfJumping()
    {
        var (window, scroller, _, _) = Show();
        scroller.Offset = new Vector(0, 780);
        Dispatcher.UIThread.RunJobs();
        window.MouseWheel(Inside, new Vector(0, -1));
        Frames.Advance(16);
        var easing = scroller.Offset.Y;

        window.MouseWheel(Inside, new Vector(0, -1));

        Assert.Equal(easing, scroller.Offset.Y);
        Frames.Advance(Ease, 16);
        Assert.Equal(800, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void TheTargetClampsAtTheEnd()
    {
        var (window, scroller, _, _) = Show();
        scroller.Offset = new Vector(0, 780);
        Dispatcher.UIThread.RunJobs();

        window.MouseWheel(Inside, new Vector(0, -3));
        Frames.Advance(Ease + 100, 16);

        Assert.Equal(800, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void APreciseDeltaScrollsAtOnceUnsmoothed()
    {
        var (window, scroller, _, _) = Show();

        window.MouseWheel(Inside, new Vector(0, -.3));

        Assert.Equal(15, scroller.Offset.Y);
    }

    private static void Wheel(ScrollStage stage, string format, PointerWheelPlatformDeltaUnit unit, double delta) =>
        stage.Panel.RaiseEvent(new PointerWheelEventArgs(stage.Panel, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), stage.Window,
            Inside, 0, PointerPointProperties.None, KeyModifiers.None, new Vector(0, delta))
        {
            PlatformDeltaInfo = new PointerWheelPlatformDeltaInfo(format, new Vector(0, delta), unit),
        });

    [AvaloniaTheory]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.MacOS, PointerWheelPlatformDeltaUnit.Lines, -.2)]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.Browser, PointerWheelPlatformDeltaUnit.Lines, -1.2)]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.Browser, PointerWheelPlatformDeltaUnit.Pages, -4.5)]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.X11, PointerWheelPlatformDeltaUnit.Detents, -1)]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.X11, PointerWheelPlatformDeltaUnit.DeviceUnits, -1)]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.Wayland, PointerWheelPlatformDeltaUnit.Value120, -1)]
    public void AWheelReportedInLinesPagesOrWholeDetentsEases(string format, PointerWheelPlatformDeltaUnit unit, double delta)
    {
        var stage = Show();

        Wheel(stage, format, unit, delta);
        Assert.Equal(0, stage.Scroller.Offset.Y);

        Frames.Advance(Ease + 100, 16);
        Assert.Equal(-delta * 50, stage.Scroller.Offset.Y, 6);
    }

    [AvaloniaTheory]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.MacOS, PointerWheelPlatformDeltaUnit.Pixels, -1)]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.Browser, PointerWheelPlatformDeltaUnit.Pixels, -2)]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.iOS, PointerWheelPlatformDeltaUnit.Detents, -1)]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.X11, PointerWheelPlatformDeltaUnit.DeviceUnits, -.3)]
    [InlineData(KnownPointerWheelPlatformDeltaFormats.Win32, PointerWheelPlatformDeltaUnit.Value120, -.3)]
    public void AWheelReportedInPixelsPartDetentsOrIosInertiaScrollsAtOnce(string format, PointerWheelPlatformDeltaUnit unit, double delta)
    {
        var stage = Show();

        Wheel(stage, format, unit, delta);

        Assert.Equal(-delta * 50, stage.Scroller.Offset.Y, 6);
    }

    [AvaloniaFact]
    public void ADirectOffsetSetCancelsTheEase()
    {
        var (window, scroller, _, _) = Show();
        window.MouseWheel(Inside, new Vector(0, -2));
        Frames.Advance(100, 16);

        scroller.Offset = new Vector(0, 400);
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(Ease, 16);

        Assert.Equal(400, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void ASnapWaitsForTheSmoothScrollToSettle()
    {
        var (window, scroller, target, _) = Show(300);
        PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target, Snap = .25 });
        Frames.Advance(16);
        scroller.Offset = new Vector(0, 100);
        Dispatcher.UIThread.RunJobs();

        window.MouseWheel(Inside, new Vector(0, -2));
        Frames.Advance(Ease, 16);
        Assert.Equal(200, scroller.Offset.Y);

        Frames.Advance(600, 16);
        Assert.Equal(175, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void UnderReducedMotionANotchTakesItsNativeStepAtOnce()
    {
        var (window, scroller, _, _) = Show();
        Presto.Defaults.ReducedMotion = true;

        window.MouseWheel(Inside, new Vector(0, -1));

        Assert.Equal(50, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void AControlOrCommandNotchIsLeftForZoomableContent()
    {
        var stage = Show();
        var (window, scroller, _, _) = stage;
        stage.Panel.Background = Brushes.Transparent;
        var zooms = 0;
        stage.Panel.PointerWheelChanged += (_, e) =>
        {
            zooms++;
            e.Handled = true;
        };

        window.MouseWheel(Inside, new Vector(0, -1), RawInputModifiers.Control);
        window.MouseWheel(Inside, new Vector(0, -1), RawInputModifiers.Meta);
        Frames.Advance(Ease + 100, 16);

        Assert.Equal(2, zooms);
        Assert.Equal(0, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void TurningSmoothOffRestoresNativeNotches()
    {
        var (window, scroller, _, _) = Show();
        Scroll.SetSmooth(scroller, false);

        window.MouseWheel(Inside, new Vector(0, -1));

        Assert.Equal(50, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void AShiftedVerticalNotchEasesTheHorizontalTarget()
    {
        var scroller = new ScrollViewer
        {
            Width = 200,
            Height = 200,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Width = 1000, Height = 1000 },
        };
        var window = new Window { Content = scroller, Width = 300, Height = 300 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Scroll.SetSmooth(scroller, true);

        window.MouseWheel(Inside, new Vector(0, -1), RawInputModifiers.Shift);
        Assert.Equal(default, scroller.Offset);

        Frames.Advance(Ease + 100, 16);
        Assert.Equal(new Vector(50, 0), scroller.Offset);
    }

    private static (Window Window, ScrollViewer Outer) ShowAround(ScrollViewer inner)
    {
        inner.Width = 200;
        inner.Height = 100;
        inner.HorizontalAlignment = HorizontalAlignment.Left;
        var outer = new ScrollViewer
        {
            Width = 200,
            Height = 200,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new StackPanel { Width = 1000, Children = { inner, new Border { Height = 900 } } },
        };
        var window = new Window { Content = outer, Width = 300, Height = 300 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Scroll.SetSmooth(outer, true);
        return (window, outer);
    }

    private static ScrollViewer VerticalInner() => new() { Content = new Border { Height = 1000, Background = Brushes.Transparent } };

    private static ScrollViewer HorizontalInner() => new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Content = new Border { Width = 1000, Background = Brushes.Transparent },
    };

    [AvaloniaFact]
    public void ANotchOverAnInnerScrollerThatCanMoveScrollsItAndLeavesTheOuterAlone()
    {
        var inner = VerticalInner();
        var (window, outer) = ShowAround(inner);

        window.MouseWheel(OverInner, new Vector(0, -1));
        Frames.Advance(Ease + 100, 16);

        Assert.Equal(50, inner.Offset.Y);
        Assert.Equal(default, outer.Offset);
    }

    [AvaloniaFact]
    public void AtTheInnerScrollersEndTheNextNotchIsSmoothedByTheOuter()
    {
        var inner = VerticalInner();
        var (window, outer) = ShowAround(inner);
        inner.Offset = new Vector(0, 900);
        Dispatcher.UIThread.RunJobs();

        window.MouseWheel(OverInner, new Vector(0, -1));
        Assert.Equal(0, outer.Offset.Y);

        Frames.Advance(Ease + 100, 16);
        Assert.Equal(50, outer.Offset.Y);
        Assert.Equal(900, inner.Offset.Y);
    }

    [AvaloniaFact]
    public void AShiftNotchOverAHorizontallyScrollableInnerScrollerIsYielded()
    {
        var inner = HorizontalInner();
        var (window, outer) = ShowAround(inner);

        window.MouseWheel(OverInner, new Vector(0, -1), RawInputModifiers.Shift);
        Frames.Advance(Ease + 100, 16);

        Assert.Equal(50, inner.Offset.X);
        Assert.Equal(default, outer.Offset);
    }

    [AvaloniaFact]
    public void AVerticalNotchOverAHorizontalOnlyInnerScrollerIsSmoothedByTheOuter()
    {
        var inner = HorizontalInner();
        var (window, outer) = ShowAround(inner);

        window.MouseWheel(OverInner, new Vector(0, -1));
        Assert.Equal(0, outer.Offset.Y);

        Frames.Advance(Ease + 100, 16);
        Assert.Equal(new Vector(0, 50), outer.Offset);
        Assert.Equal(default, inner.Offset);
    }

    [AvaloniaFact]
    public void AnInnerScrollerWithoutScrollChainingKeepsTheNotchAtItsEnd()
    {
        var inner = VerticalInner();
        inner.IsScrollChainingEnabled = false;
        var (window, outer) = ShowAround(inner);
        inner.Offset = new Vector(0, 900);
        Dispatcher.UIThread.RunJobs();

        window.MouseWheel(OverInner, new Vector(0, -1));
        Frames.Advance(Ease + 100, 16);

        Assert.Equal(900, inner.Offset.Y);
        Assert.Equal(default, outer.Offset);
    }

    [AvaloniaFact]
    public void WithoutSmoothANotchTakesItsNativeStepAtOnce()
    {
        var (window, scroller, _, _) = ScrollStage.Show(trail: 600);

        window.MouseWheel(Inside, new Vector(0, -1));

        Assert.False(Scroll.GetSmooth(scroller));
        Assert.Equal(50, scroller.Offset.Y);
        Assert.False(Presto.Engine.IsRunning);
    }
}
