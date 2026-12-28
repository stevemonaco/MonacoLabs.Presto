using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Draggables;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Covers <c>PrestoAvalonia.CreateDraggable</c>, porting the pointer half of tests/suites/draggables.test.js — where
/// upstream drives the DOM with synthetic mouse events, these drive a headless window.
/// </summary>
public sealed class DraggableTests : BridgeTestBase
{
    private const double ContainerSize = 200;
    private const double TargetSize = 50;
    private static readonly Point OnTarget = new(85, 85);

    private static (Window Window, Canvas Container, Border Target) Show()
    {
        var target = new Border { Width = TargetSize, Height = TargetSize, Background = Brushes.Red };
        var container = new Canvas
        {
            Width = ContainerSize,
            Height = ContainerSize,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Children = { target },
        };
        var window = new Window { Content = container, Width = 300, Height = 300 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, container, target);
    }

    private static (Window Window, ScrollViewer Scroller, Border Target, Draggable Draggable) ShowInScroller(DraggableParams? parameters = null)
    {
        var target = new Border { Width = TargetSize, Height = TargetSize, Background = Brushes.Red };
        var scroller = new ScrollViewer
        {
            Width = ContainerSize,
            Height = ContainerSize,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Content = new Canvas { Width = ContainerSize, Height = 1000, Children = { target } },
        };
        var window = new Window { Content = scroller, Width = 300, Height = 300 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, scroller, target, PrestoAvalonia.CreateDraggable(target, parameters));
    }

    private void Drag(Window window, double step, int steps)
    {
        window.MouseDown(new Point(25, 25), MouseButton.Left);
        for (var i = 1; i <= steps; i++)
        {
            window.MouseMove(new Point(25 + (i * step), 25));
            Frames.Advance(20);
        }
    }

    private static double At(Control target, string axis) => Convert.ToDouble(Presto.Get(target, axis, withUnit: false));

    [AvaloniaFact]
    public void AnEntranceMovingTheTargetPlaysOnWhenADraggableIsCreatedOnIt()
    {
        var (window, container, target) = Show();
        target.Animate(b => b.X(from: -40, to: 0).Y(from: 30, to: 0).Duration(400).Ease("linear"));
        Frames.Advance(100);

        var draggable = PrestoAvalonia.CreateDraggable(target, new() { Container = container });
        Frames.Advance(100);
        Assert.Equal(-20, At(target, "X"), 2d);
        Frames.Advance(300);
        Assert.Equal((0, 0), (At(target, "X"), At(target, "Y")));

        draggable.Revert();
        Assert.Equal((0, 0), (At(target, "X"), At(target, "Y")));
        window.Close();
    }

    [AvaloniaFact]
    public void AnEntrancePlaysOnWhenItsDraggableIsRevertedOrRefreshed()
    {
        var (window, container, target) = Show();
        target.Animate(b => b.X(from: -40, to: 0).Duration(400).Ease("linear"));
        Frames.Advance(100);
        var draggable = PrestoAvalonia.CreateDraggable(target, new() { Container = container });

        draggable.Refresh();
        Frames.Advance(100);
        Assert.Equal(-20, At(target, "X"), 2d);
        draggable.Revert();
        Frames.Advance(100);
        Assert.Equal(-10, At(target, "X"), 2d);
        Frames.Advance(200);
        Assert.Equal(0, At(target, "X"));
        window.Close();
    }

    [AvaloniaFact]
    public void AClickOnATargetStillEnteringLeavesTheEntranceToFinish()
    {
        var (window, _, target) = Show();
        PrestoAvalonia.CreateDraggable(target);
        target.Animate(b => b.X(from: -10, to: 0).Duration(400).Ease("linear"));
        Frames.Advance(200);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        Frames.Advance(20);
        window.MouseUp(new Point(25, 25), MouseButton.Left);
        Frames.Advance(400);

        Assert.Equal(0, At(target, "X"));
        window.Close();
    }

    [AvaloniaFact]
    public void ADragTakesATargetStillEnteringFromWhereItIsDrawn()
    {
        var (window, _, target) = Show();
        PrestoAvalonia.CreateDraggable(target, new() { MaxVelocity = 0 });
        target.Animate(b => b.X(from: -20, to: 0).Duration(400).Ease("linear"));
        Frames.Advance(200);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(65, 25));
        Frames.Advance(20);
        Assert.Equal(30, At(target, "X"), 2d);
        Frames.Advance(400);
        Assert.Equal(30, At(target, "X"), 2d);
        window.MouseUp(new Point(65, 25), MouseButton.Left);
        window.Close();
    }

    [AvaloniaFact]
    public void AGrabStartsFromWhereAnotherAnimationLeftTheTarget()
    {
        var (window, _, target) = Show();
        PrestoAvalonia.CreateDraggable(target, new() { MaxVelocity = 0 });
        target.Animate(b => b.X(to: 60).Duration(100));
        Frames.Advance(200);

        window.MouseDown(new Point(85, 25), MouseButton.Left);
        window.MouseMove(new Point(95, 25));
        Frames.Advance(20);

        Assert.Equal(70, At(target, "X"), 1d);
        window.MouseUp(new Point(95, 25), MouseButton.Left);
        window.Close();
    }

    [AvaloniaFact]
    public void ADraggableCreatedBeforeItsTargetIsLaidOutIsNotShiftedByThePadding()
    {
        var (window, container, _) = Show();
        var late = new Border { Width = TargetSize, Height = TargetSize, Background = Brushes.Blue };
        Canvas.SetLeft(late, 100);
        Canvas.SetTop(late, 100);
        container.Children.Add(late);

        PrestoAvalonia.CreateDraggable(late, new() { Container = container, ContainerPadding = new Thickness(40) });
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(400);

        Assert.Equal((0, 0), (At(late, "X"), At(late, "Y")));
        window.Close();
    }

    [AvaloniaFact]
    public void ATargetLaidOutPastTheBoundsAfterItsDraggableIsCreatedIsClampedIntoThem()
    {
        var (window, container, _) = Show();
        var late = new Border { Width = TargetSize, Height = TargetSize, Background = Brushes.Blue };
        container.Children.Add(late);

        PrestoAvalonia.CreateDraggable(late, new() { Container = container, ContainerPadding = new Thickness(40) });
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(400);

        Assert.Equal((40, 40), (At(late, "X"), At(late, "Y")));
        window.Close();
    }

    [AvaloniaFact]
    public void EscapeMidDragSpringsTheTargetBackToWhereItWasGrabbed()
    {
        var (window, _, target) = Show();
        var released = 0;
        var settled = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            OnRelease = _ => released++,
            OnSettle = _ => settled++,
        });
        draggable.X = 10;

        Drag(window, 20, 3);
        Assert.Equal(70d, draggable.X);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Frames.Advance(2000, 16);
        window.MouseMove(new Point(150, 25));
        window.MouseUp(new Point(150, 25), MouseButton.Left);
        Frames.Advance(100, 16);

        Assert.Equal(10d, draggable.X);
        Assert.Equal(0d, draggable.Y);
        Assert.Equal(1, released);
        Assert.Equal(1, settled);
    }

    [AvaloniaFact]
    public void AReleaseThatOnlyMovesOneAxisSettlesOnceBothAreWritten()
    {
        var (window, _, target) = Show();
        var settles = new List<double>();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Snap = Utils.Snap(40),
            OnSettle = d =>
            {
                settles.Add(d.Y);
                d.Reset();
            },
        });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        for (var i = 1; i <= 3; i++)
        {
            window.MouseMove(new Point(25, 25 + (i * 15)));
            Frames.Advance(16);
        }
        window.MouseUp(new Point(25, 70), MouseButton.Left);
        Frames.Advance(2000, 16);

        Assert.Single(settles);
        Assert.NotEqual(0d, settles[0]);
        Assert.Equal(0d, draggable.Y);
    }

    [AvaloniaFact]
    public void EscapeIsIgnoredWithoutCancelOnEscape()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { CancelOnEscape = false });

        Drag(window, 20, 3);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.MouseMove(new Point(105, 25));
        Frames.Advance(16);

        Assert.Equal(80d, draggable.X);
    }

    [AvaloniaFact]
    public void DraggingMovesTheTargetByThePointerDelta()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(55, 45));
        Frames.Advance(16);

        Assert.Equal(30d, draggable.X);
        Assert.Equal(20d, draggable.Y);
        Assert.Equal(30d, PrestoAvalonia.Get(target, "X"));
        Assert.Equal(20d, PrestoAvalonia.Get(target, "Y"));
    }

    [AvaloniaFact]
    public void MovementBelowTheDragThresholdIsSuppressed()
    {
        var (window, _, target) = Show();
        var drags = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { OnDrag = _ => drags++ });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(28, 27));
        Frames.Advance(48, 16);

        Assert.Equal(0, drags);
        Assert.Equal(0d, draggable.X);
        Assert.Equal(0d, draggable.Y);

        window.MouseMove(new Point(35, 25));
        Frames.Advance(16);

        Assert.Equal(1, drags);
        Assert.Equal(10d, draggable.X);
        Assert.Equal(0d, draggable.Y);
    }

    /// <summary>A target at the top left of a 400x400 canvas drawn under <paramref name="transform"/>, applied about the canvas's top left.</summary>
    private static (Window Window, Border Target) ShowUnder(Transform transform)
    {
        var target = Box();
        var board = new Canvas
        {
            Width = 400,
            Height = 400,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            RenderTransformOrigin = RelativePoint.TopLeft,
            RenderTransform = transform,
            Children = { target },
        };
        var window = new Window { Content = board, Width = 600, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, target);
    }

    [AvaloniaFact]
    public void ADragUnderAScaledAncestorFollowsThePointer()
    {
        var (window, target) = ShowUnder(new ScaleTransform(2, 2));
        var draggable = PrestoAvalonia.CreateDraggable(target);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(65, 45));
        Frames.Advance(16);

        Assert.Equal(20d, draggable.X);
        Assert.Equal(10d, draggable.Y);
        Assert.Equal(new Point(65, 45), target.TranslatePoint(new Point(12.5, 12.5), window));
    }

    [AvaloniaFact]
    public void ADragUnderARotatedAncestorFollowsThePointer()
    {
        // Turned a quarter clockwise and moved back into the window, so the canvas's X runs down the screen and its Y leftwards.
        var (window, target) = ShowUnder(new TransformGroup { Children = { new RotateTransform(90), new TranslateTransform(400, 0) } });
        var draggable = PrestoAvalonia.CreateDraggable(target);

        window.MouseDown(new Point(375, 25), MouseButton.Left);
        window.MouseMove(new Point(395, 25));
        Frames.Advance(16);

        Assert.Equal(0, draggable.X, 3);
        Assert.Equal(-20, draggable.Y, 3);
        var under = target.TranslatePoint(new Point(25, 25), window)!.Value;
        Assert.Equal(395, under.X, 3);
        Assert.Equal(25, under.Y, 3);
    }

    [AvaloniaFact]
    public void AnAncestorZoomedMidDragMovesTheTargetInItsNewUnitsFromThen()
    {
        var zoom = new ScaleTransform(1, 1);
        var (window, target) = ShowUnder(zoom);
        var draggable = PrestoAvalonia.CreateDraggable(target);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(45, 25));
        Frames.Advance(16);
        Assert.Equal(20d, draggable.X);

        (zoom.ScaleX, zoom.ScaleY) = (2, 2);
        window.MouseMove(new Point(65, 25));
        Frames.Advance(16);

        Assert.Equal(30d, draggable.X);
    }

    [AvaloniaFact]
    public void TheDragThresholdIsMeasuredInWindowUnitsUnderAScaledAncestor()
    {
        var (window, target) = ShowUnder(new ScaleTransform(2, 2));
        var drags = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { OnDrag = _ => drags++ });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(28, 25));
        Frames.Advance(16);
        Assert.Equal(0, drags);

        // 5 DIPs in the window pass the 3-DIP threshold, though they are only 2.5 of the canvas's units.
        window.MouseMove(new Point(30, 25));
        Frames.Advance(16);

        Assert.Equal(1, drags);
        Assert.Equal(2.5, draggable.X);
    }

    [AvaloniaFact]
    public void AThrowUnderAScaledAncestorCoversTheSameDistanceOnScreen()
    {
        var (window, target) = ShowUnder(new ScaleTransform(2, 2));
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { Y = new DraggableAxisParams { Enabled = false } });

        Drag(window, 20, 4);
        window.MouseUp(new Point(105, 25), MouseButton.Left);
        Assert.Equal(.5, draggable.Velocity);
        Frames.Advance(3000, 20);

        // Half of the 230 an unscaled throw lands at (ReleasingWithVelocityThrowsTheTargetOnAndSettles), drawn twice as far.
        Assert.Equal(115d, draggable.X);
    }

    [AvaloniaFact]
    public void AnInertiaReleaseUnderAScaledAncestorCoastsTheSameDistanceOnScreen()
    {
        var plain = Coast(1);
        var zoomed = Coast(2);

        Assert.Equal(plain.X, zoomed.X * 2, 1);
        Assert.Equal(plain.Y, zoomed.Y * 2, 1);
        Assert.True(plain.X > 80 && plain.Y > 40, $"the flick coasted only to {plain}");

        Point Coast(double scale)
        {
            var (window, target) = ShowUnder(new ScaleTransform(scale, scale));
            var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { ReleaseInertia = new Inertia() });
            Flick(window, 20, 10, 4);
            Frames.Advance(5000, 20);
            return new Point(draggable.X, draggable.Y);
        }
    }

    private static (Window Window, ScrollViewer Scroller, Border Target) ShowInScaledScroller()
    {
        var target = Box();
        var scroller = new ScrollViewer
        {
            Width = ContainerSize,
            Height = ContainerSize,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Content = new LayoutTransformControl
            {
                LayoutTransform = new ScaleTransform(2, 2),
                Child = new Canvas { Width = 100, Height = 500, Children = { target } },
            },
        };
        var window = new Window { Content = scroller, Width = 300, Height = 300 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, scroller, target);
    }

    [AvaloniaFact]
    public void AutoScrollInsideScaledContentKeepsTheTargetUnderThePointer()
    {
        var (window, scroller, target) = ShowInScaledScroller();
        PrestoAvalonia.CreateDraggable(target);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(25, ContainerSize - 4));
        Frames.Advance(100, 20);
        window.UpdateLayout();

        Assert.True(scroller.Offset.Y > 0, "the pointer sat in the bottom band but nothing scrolled");
        var under = target.TranslatePoint(new Point(12.5, 12.5), window)!.Value;
        Assert.Equal(25, under.X, 3);
        Assert.Equal(ContainerSize - 4, under.Y, 3);
    }

    [AvaloniaFact]
    public void AnimateInViewUnderScaledContentBringsTheTargetGapInsideTheViewport()
    {
        var (_, scroller, target) = ShowInScaledScroller();
        Canvas.SetLeft(target, 20);
        Canvas.SetTop(target, 60);
        Dispatcher.UIThread.RunJobs();
        var draggable = PrestoAvalonia.CreateDraggable(target);

        // Drawn 20 past the bottom: 40 of the scroller's units with the gap, but only 20 of the canvas's.
        draggable.AnimateInView(200, 20);
        Frames.Advance(400, 20);
        scroller.UpdateLayout();

        Assert.Equal((0d, -20d), (draggable.X, draggable.Y));
        Assert.Equal(scroller.Viewport.Height - 20, target.TranslatePoint(new Point(0, 50), scroller)!.Value.Y, 3);
    }

    [AvaloniaFact]
    public void ANonInvertibleAncestorMovesNothing()
    {
        var zoom = new ScaleTransform(1, 1);
        var (window, target) = ShowUnder(zoom);
        var draggable = PrestoAvalonia.CreateDraggable(target);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(45, 25));
        Frames.Advance(16);

        zoom.ScaleX = 0;
        window.MouseMove(new Point(65, 35));
        Frames.Advance(16);
        Assert.Equal(20d, draggable.X);
        Assert.Equal(0d, draggable.Y);

        zoom.ScaleX = 1;
        window.MouseMove(new Point(75, 35));
        Frames.Advance(16);
        Assert.Equal(30d, draggable.X);
        Assert.Equal(0d, draggable.Y);
    }

    [AvaloniaTheory]
    [InlineData(10, 4, Orientation.Horizontal)]
    [InlineData(4, 10, Orientation.Vertical)]
    [InlineData(6, 6, Orientation.Horizontal)]
    public void ADirectionLockCommitsToTheAxisTheDragFirstMovesAlong(double dx, double dy, Orientation locked)
    {
        var (window, _, target) = Show();
        var atFirstDrag = new List<Orientation?>();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { DirectionLock = true, OnDrag = d => atFirstDrag.Add(d.LockedAxis) });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(27, 26));
        Frames.Advance(16);
        Assert.Null(draggable.LockedAxis);
        window.MouseMove(new Point(25 + dx, 25 + dy));
        Frames.Advance(16);
        window.MouseMove(new Point(55, 55));
        Frames.Advance(16);

        Assert.Equal(locked, atFirstDrag[0]);
        Assert.Equal(locked, draggable.LockedAxis);
        Assert.Equal(locked == Orientation.Horizontal ? (30d, 0d) : (0d, 30d), (draggable.X, draggable.Y));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALockedDragThrowsOnlyAlongItsAxis(bool inertia)
    {
        var (window, _, target) = Show();
        var atRelease = (Velocity: 0d, Angle: 1d);
        var snaps = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            DirectionLock = true,
            // Y sits off its snap, which a release that took Y in would land on and report.
            Y = new DraggableAxisParams { Snap = Utils.Snap(25) },
            ReleaseInertia = inertia ? new Inertia() : null,
            OnRelease = d => atRelease = (d.Velocity, d.Angle),
            OnSnap = _ => snaps++,
        });
        draggable.Y = 10;

        Flick(window, -20, 10, 4);
        Frames.Advance(5000, 20);

        // 20 units per 20 ms along X alone, where the diagonal would measure 1.118, and leftwards.
        Assert.Equal((1d, Math.PI), atRelease);
        Assert.Equal(10d, draggable.Y);
        Assert.Equal(0, snaps);
        if (inertia)
            Assert.True(draggable.X < -80, $"the inertia release stopped at {draggable.X}");
        else
            Assert.Equal(-230d, draggable.X);
    }

    [AvaloniaFact]
    public void ALockIsJudgedInTheParentsUnitsUnderARotatedAncestor()
    {
        // As ADragUnderARotatedAncestorFollowsThePointer: rightward on screen is the canvas's -Y, downward its +X.
        var (window, target) = ShowUnder(new TransformGroup { Children = { new RotateTransform(90), new TranslateTransform(400, 0) } });
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { DirectionLock = true });

        window.MouseDown(new Point(375, 25), MouseButton.Left);
        window.MouseMove(new Point(385, 27));
        Frames.Advance(16);
        window.MouseMove(new Point(405, 55));
        Frames.Advance(16);

        Assert.Equal(Orientation.Vertical, draggable.LockedAxis);
        Assert.Equal(0, draggable.X, 3);
        Assert.Equal(-30, draggable.Y, 3);
    }

    [AvaloniaFact]
    public void WithOneAxisDisabledADirectionLockChangesNothing()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { DirectionLock = true, Y = new DraggableAxisParams { Enabled = false } });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(30, 45));
        Frames.Advance(16);
        window.MouseMove(new Point(55, 55));
        Frames.Advance(16);

        Assert.Null(draggable.LockedAxis);
        Assert.Equal((30d, 0d), (draggable.X, draggable.Y));
    }

    [AvaloniaTheory]
    [InlineData("Reset")]
    [InlineData("Disable")]
    public void TheLockedAxisStaysThroughTheReleaseAndClearsAtTheNextGrabAndOnReset(string how)
    {
        var (window, _, target) = Show();
        var log = new List<string>();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            DirectionLock = true,
            // The throw lands back on the right bound, under the second press.
            ContainerBounds = _ => new Rect(0, 0, 30, 100),
            OnGrab = d => log.Add($"grab {d.LockedAxis}"),
            OnRelease = d => log.Add($"release {d.LockedAxis}"),
            OnSettle = d => log.Add($"settle {d.LockedAxis}"),
        });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(35, 27));
        Frames.Advance(20);
        window.MouseMove(new Point(45, 30));
        Frames.Advance(20);
        window.MouseUp(new Point(45, 30), MouseButton.Left);
        Frames.Advance(3000, 20);
        Assert.Equal((30d, 0d), (draggable.X, draggable.Y));
        Assert.Equal(Orientation.Horizontal, draggable.LockedAxis);

        window.MouseDown(new Point(55, 25), MouseButton.Left);
        window.MouseMove(new Point(60, 45));
        Frames.Advance(16);
        Assert.Equal(["grab ", "release Horizontal", "settle Horizontal", "grab "], log);
        Assert.Equal(Orientation.Vertical, draggable.LockedAxis);

        if (how == "Reset")
            draggable.Reset();
        else
            draggable.Disable();

        Assert.Null(draggable.LockedAxis);
    }

    [AvaloniaFact]
    public void ALockedEdgeScrollScrollsOnlyAlongTheLockedAxis()
    {
        var target = Box();
        var scroller = new ScrollViewer
        {
            Width = ContainerSize,
            Height = ContainerSize,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Canvas { Width = 1000, Height = 1000, Children = { target } },
        };
        var window = new Window { Content = scroller, Width = 300, Height = 300 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { DirectionLock = true });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(27, 35));
        Frames.Advance(20);
        window.MouseMove(new Point(ContainerSize - 4, ContainerSize - 4));
        Frames.Advance(100, 20);

        Assert.True(scroller.Offset.Y > 0, "the pointer sat in the bottom band but nothing scrolled");
        Assert.Equal(0d, scroller.Offset.X);
        Assert.Equal(0d, draggable.X);
    }

    [AvaloniaFact]
    public void AContainerClampsToItsBoundsMinusPadding()
    {
        var (window, container, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            ContainerPadding = new Thickness(10),
            ContainerFriction = 1,
        });

        Assert.Equal(10d, draggable.X);
        Assert.Equal(10d, draggable.Y);

        window.MouseDown(new Point(35, 35), MouseButton.Left);
        window.MouseMove(new Point(500, 500));
        Frames.Advance(16);

        Assert.Equal(ContainerSize - 10 - TargetSize, draggable.X);
        Assert.Equal(ContainerSize - 10 - TargetSize, draggable.Y);

        window.MouseMove(new Point(-500, -500));
        Frames.Advance(16);

        Assert.Equal(10d, draggable.X);
        Assert.Equal(10d, draggable.Y);
    }

    [AvaloniaFact]
    public void PositionAnimatesByNameThroughItsTable()
    {
        var (_, container, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { Container = container });

        Presto.Animate(draggable, new AnimationParams { ["X"] = 30, ["Y"] = 40, Duration = 100 });
        Frames.Advance(120);

        Assert.Equal(30d, draggable.X);
        Assert.Equal(40d, draggable.Y);

        Presto.Set(draggable, new AnimationParams { ["ProgressX"] = 0.5, ["ProgressY"] = 1 });

        Assert.Equal((ContainerSize - TargetSize) / 2, draggable.X);
        Assert.Equal(ContainerSize - TargetSize, draggable.Y);
        Assert.Throws<ArgumentException>(() => Presto.Set(draggable, new AnimationParams { ["Velocity"] = 1 }));
    }

    [AvaloniaFact]
    public void ADisabledAxisStaysPut()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Y = new DraggableAxisParams { Enabled = false },
        });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(55, 55));
        Frames.Advance(16);

        Assert.Equal(30d, draggable.X);
        Assert.Equal(0d, draggable.Y);
        Assert.Equal(0d, PrestoAvalonia.Get(target, "Y"));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAxisCanBeMappedToALayoutProperty(bool byProperty)
    {
        var (window, container, target) = Show();
        Canvas.SetLeft(target, 20);
        Canvas.SetTop(target, 10);
        Dispatcher.UIThread.RunJobs();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            X = new DraggableAxisParams { MapTo = byProperty ? PrestoKeys.Of(Canvas.LeftProperty) : "Canvas.Left" },
            Y = new DraggableAxisParams { MapTo = "Canvas.Top" },
            Container = container,
        });

        Assert.Equal(20d, draggable.X);

        window.MouseDown(new Point(45, 35), MouseButton.Left);
        window.MouseMove(new Point(75, 35));
        Frames.Advance(16);

        Assert.Equal(50d, draggable.X);
        Assert.Equal(50d, Canvas.GetLeft(target));
        Assert.Equal(10d, Canvas.GetTop(target));
    }

    [AvaloniaFact]
    public void SnapQuantizesTheReleaseAndReportsEveryStep()
    {
        var (window, _, target) = Show();
        var snaps = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Y = new DraggableAxisParams { Enabled = false },
            Snap = Utils.Snap(25),
            OnSnap = _ => snaps++,
            MaxVelocity = 0, // No release throw, so the settle is the snap alone.
        });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(35, 25));
        Frames.Advance(16);
        Assert.Equal(0, snaps);

        window.MouseMove(new Point(45, 25));
        Frames.Advance(16);
        Assert.Equal(1, snaps);

        window.MouseMove(new Point(85, 25));
        Frames.Advance(16);
        Assert.Equal(2, snaps);
        Assert.Equal(60d, draggable.X);

        window.MouseUp(new Point(85, 25), MouseButton.Left);
        Frames.Advance(2000, 20);

        Assert.Equal(50d, draggable.X);
        Assert.Equal(2, snaps);
    }

    [AvaloniaFact]
    public void ReleasingWithVelocityThrowsTheTargetOnAndSettles()
    {
        var (window, _, target) = Show();
        var log = new List<string>();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Y = new DraggableAxisParams { Enabled = false },
            OnRelease = _ => log.Add("release"),
            OnSettle = _ => log.Add("settle"),
        });

        Drag(window, 20, 4);
        window.MouseUp(new Point(105, 25), MouseButton.Left);

        // 20 units per 20 ms frame is a velocity of 1, and the throw carries 150 units of it.
        Assert.Equal(80d, draggable.X);
        Assert.Equal(1d, draggable.Velocity);
        Assert.Equal(["release"], log);

        Frames.Advance(100, 20);
        Assert.InRange(draggable.X, 81, 229);

        Frames.Advance(3000, 20);
        Assert.Equal(230d, draggable.X);
        Assert.Equal(["release", "settle"], log);
    }

    [AvaloniaFact]
    public void VelocityIsMeasuredInDilatedEngineTime()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { Y = new DraggableAxisParams { Enabled = false } });
        Presto.Engine.TimeDilation = .5;

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        for (var i = 1; i <= 4; i++)
        {
            window.MouseMove(new Point(25 + (i * 20), 25));
            Frames.Advance(40);
        }

        // 20 units per 40 ms frame, which is 20 ms of engine time.
        Assert.Equal(1d, draggable.Velocity);
    }

    [AvaloniaFact]
    public void VelocityAt120HzKeepsTheMotionOfTheFramesBetweenSamples()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { Y = new DraggableAxisParams { Enabled = false } });
        const double frame = 1000.0 / 120;

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        for (var i = 1; i <= 12; i++)
        {
            window.MouseMove(new Point(25 + (i * frame), 25));
            Frames.Advance(frame);
        }

        Assert.Equal(1, draggable.Velocity, 2);
    }

    [AvaloniaFact]
    public void ANegativeMultiplierReportsANegativeVelocityAtOnce()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { VelocityMultiplier = -1, MinVelocity = -50 });

        Drag(window, 20, 2);

        Assert.True(draggable.Velocity < 0, $"velocity {draggable.Velocity}");
    }

    [AvaloniaFact]
    public void AnOutOfBoundsReleaseEasesBackIntoTheContainer()
    {
        var (window, container, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            Y = new DraggableAxisParams { Enabled = false },
        });

        Drag(window, 20, 10);

        // 200 dragged past a 150 bound, of which the .8 container friction swallows four fifths.
        Assert.Equal(160d, draggable.X);

        window.MouseUp(new Point(225, 25), MouseButton.Left);
        Assert.Equal(160d, draggable.X);

        Frames.Advance(300, 20);
        Assert.InRange(draggable.X, 151, 159);

        Frames.Advance(3000, 20);
        Assert.Equal(150d, draggable.X);
    }

    [AvaloniaFact]
    public void AReleaseEaseAndAReleaseSpringSettleAtTheSameCoordinates()
    {
        var (window, _, target) = Show();
        var eased = PrestoAvalonia.CreateDraggable(target, new DraggableParams { ReleaseEase = Eases.OutQuad });

        Drag(window, 20, 4);
        window.MouseUp(new Point(105, 25), MouseButton.Left);
        Frames.Advance(3000, 20);
        var easedX = eased.X;
        eased.Revert();

        var sprung = PrestoAvalonia.CreateDraggable(target, new DraggableParams { ReleaseEase = new Spring(stiffness: 120, damping: 14) });

        Drag(window, 20, 4);
        window.MouseUp(new Point(105, 25), MouseButton.Left);
        Frames.Advance(3000, 20);

        Assert.Equal(230d, easedX);
        Assert.Equal(easedX, sprung.X);
    }

    [AvaloniaFact]
    public void AnimateInViewMovesTheTargetBackIntoTheScrollViewersViewport()
    {
        var (_, _, target, draggable) = ShowInScroller();
        Canvas.SetTop(target, 600);
        Dispatcher.UIThread.RunJobs();

        draggable.AnimateInView(200);
        Frames.Advance(400, 20);

        Assert.Equal(-450d, draggable.Y);
    }

    [AvaloniaFact]
    public void AutoScrollAdvancesTheScrollViewerWhileThePointerSitsInTheEdgeBand()
    {
        var (window, scroller, _, _) = ShowInScroller();

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(25, ContainerSize - 5));
        Frames.Advance(20);
        var firstFrame = scroller.Offset.Y;

        Assert.True(firstFrame > 0, $"the pointer sat in the bottom band but the offset stayed at {firstFrame}");

        Frames.Advance(60, 20);
        Assert.True(scroller.Offset.Y > firstFrame, "a still pointer inside the band should keep scrolling");

        window.MouseUp(new Point(25, ContainerSize - 5), MouseButton.Left);
        Frames.Advance(2000, 20);
        var settled = scroller.Offset.Y;
        Frames.Advance(2000, 20);

        Assert.Equal(settled, scroller.Offset.Y);
        Assert.True(settled < 800, $"auto-scroll should have stopped on release, not run to the end at {settled}");
    }

    [AvaloniaFact]
    public void TheCursorFollowsTheDragAndRevertPutsItBack()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target);

        Assert.Null(target.Cursor);

        window.MouseMove(new Point(25, 25));
        var hover = target.Cursor;
        Assert.NotNull(hover);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        Assert.NotEqual(hover, target.Cursor);

        window.MouseUp(new Point(25, 25), MouseButton.Left);
        Assert.Equal(hover, target.Cursor);

        draggable.Revert();
        Assert.Null(target.Cursor);
    }

    /// <summary>Upstream "onUpdate should only trigger when the dragged element actually moves".</summary>
    [AvaloniaFact]
    public void OnUpdateOnlyFiresWhenTheTargetMoves()
    {
        var (window, container, target) = Show();
        var updates = 0;
        var grabs = 0;
        var drags = 0;
        var releases = 0;
        PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            OnUpdate = _ => updates++,
            OnGrab = _ => grabs++,
            OnDrag = _ => drags++,
            OnRelease = _ => releases++,
        });

        Assert.Equal(0, updates);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        for (var i = 0; i < 3; i++)
        {
            window.MouseMove(new Point(35, 35));
            Frames.Advance(16);
        }
        window.MouseUp(new Point(35, 35), MouseButton.Left);
        // Counted at the release, as upstream does: the throw the drag's speed starts moves the target on.
        var updatesAtRelease = updates;
        Frames.Advance(48, 16);

        Assert.Equal(1, grabs);
        Assert.Equal(3, drags);
        Assert.Equal(1, releases);
        // One per axis write of the only frame that moved, as upstream's two updates for a single diagonal move.
        Assert.Equal(2, updatesAtRelease);
    }

    /// <summary>Upstream "onUpdate should properly trigger when the dragged element only moves horizontally".</summary>
    [AvaloniaFact]
    public void OnUpdateFiresForEveryHorizontalStep()
    {
        var (window, container, target) = Show();
        var updates = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            OnUpdate = _ => updates++,
        });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        for (var i = 1; i <= 4; i++)
        {
            window.MouseMove(new Point(25 + (i * 4), 25));
            Frames.Advance(16);
        }

        Assert.Equal(4, updates);
        Assert.Equal(16d, draggable.X);
        Assert.Equal(0d, draggable.Y);
    }

    /// <summary>Upstream "Triggering a reset in the onSettle callback should correctly set the values".</summary>
    [AvaloniaFact]
    public void ResettingInsideOnSettleLeavesBothAxesAtZero()
    {
        var (_, _, target) = Show();
        double? settledX = null;
        double? settledY = null;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            OnSettle = self =>
            {
                if (settledX != null)
                    return;
                self.Reset();
                settledX = self.X;
                settledY = self.Y;
            },
        });

        draggable.Animate.Set("X", 100, 10);
        draggable.Animate.Set("Y", 100, 10);
        RunUntil(() => settledX != null);

        Assert.Equal(0d, settledX);
        Assert.Equal(0d, settledY);
    }

    [AvaloniaTheory]
    [InlineData(10)] // lands inside the old bounds
    [InlineData(20)] // thrown past them, so the additive overshoot is in flight
    public void AContainerResizedMidThrowRetargetsTheReleaseAndSettlesOnce(double step)
    {
        var (window, container, target) = Show();
        var settles = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            Y = new DraggableAxisParams { Enabled = false },
            OnSettle = _ => settles++,
        });

        Drag(window, step, 4);
        window.MouseUp(new Point(25 + (4 * step), 25), MouseButton.Left);
        Frames.Advance(60, 20);

        container.Width = 100;
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(3000, 20);

        Assert.Equal(50d, draggable.X);
        Assert.Equal(1, settles);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)] // mid-frame, with the additive overshoot tweens next in the engine's list
    public void ResetMidOvershootLeavesAnAnimationOnAnotherControlRunning(bool fromItsCallback)
    {
        var (window, container, target) = Show();
        var other = new Border { Width = 10, Height = 10 };
        container.Children.Add(other);
        Dispatcher.UIThread.RunJobs();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            Y = new DraggableAxisParams { Enabled = false },
        });
        var completed = 0;
        var reset = false;

        Drag(window, 20, 10);
        other.Animate(new AvaloniaAnimationParams
        {
            ["Opacity"] = 0,
            Duration = 1000,
            OnUpdate = _ =>
            {
                if (!fromItsCallback || reset)
                    return;
                reset = true;
                draggable.Reset();
            },
            OnComplete = _ => completed++,
        });
        window.MouseUp(new Point(225, 25), MouseButton.Left);
        Frames.Advance(100, 20);
        if (!fromItsCallback)
            draggable.Reset();
        Frames.Advance(3000, 20);

        Assert.Equal(0d, draggable.X);
        Assert.Equal(0d, other.Opacity);
        Assert.Equal(1, completed);
    }

    /// <summary>PLAN Phase 51: a grab canceling an overshoot whose out leg had completed corrupted the additive lists into a cycle.</summary>
    [AvaloniaFact]
    public void RegrabbingAnOvershootingThrowRepeatedlyKeepsTheTweenListsAcyclic()
    {
        var (window, container, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            Y = new DraggableAxisParams { Enabled = false },
        });
        var timers = new List<Timer>();

        // Some grabs land after the out leg completed, so canceling it removes its tweens from their siblings a second time.
        for (var wait = 100; wait <= 2000; wait += 150)
        {
            var x = draggable.X + 25;
            window.MouseDown(new Point(x, 25), MouseButton.Left);
            for (var step = 1; step <= 4; step++)
            {
                window.MouseMove(new Point(x + (step * 20), 25));
                Frames.Advance(20);
            }
            window.MouseUp(new Point(x + 80, 25), MouseButton.Left);
            Frames.Advance(wait, 20);
        }
        Assert.NotNull(Presto.Engine.Additive.Animation);
        for (var (timer, steps) = (Presto.Engine._head, 0); timer != null; timer = timer._next, steps++)
        {
            Assert.True(steps < 10_000, "The engine's timer list has a cycle.");
            timers.Add(timer);
        }
        Presto.Remove(target);
        Presto.Remove(draggable);

        timers.Add(Presto.Engine.Additive.Animation!);
        foreach (var timer in timers)
            TweenList.CheckIntact(timer);
        foreach (var properties in Presto.Engine.Additive.Lookups.Values)
        {
            foreach (var siblings in properties.Values)
                TweenList.CheckIntact(siblings);
        }
    }

    /// <summary>Upstream "Removing the parent should not throw an error".</summary>
    [AvaloniaFact]
    public void RemovingTheParentMidDragDoesNotThrow()
    {
        var (window, container, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { Container = container });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(60, 60));
        Frames.Advance(16);

        window.Content = null;
        Dispatcher.UIThread.RunJobs();

        window.MouseMove(new Point(80, 80));
        Frames.Advance(48, 16);
        window.MouseUp(new Point(80, 80), MouseButton.Left);

        draggable.Refresh().Revert();
    }

    [AvaloniaFact]
    public void ResizeRaisesOnResizeWithinTheDebounceInSecondsMode()
    {
        Presto.Engine.TimeUnit = TimeUnit.Seconds;
        var (_, container, target) = Show();
        var resizes = 0;
        PrestoAvalonia.CreateDraggable(target, new DraggableParams { Container = container, OnResize = _ => resizes++ });

        container.Width = 150;
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(200, 16);

        Assert.Equal(1, resizes);
    }

    /// <summary>Upstream "Reverting a draggable should properly disconect the ResizeObserver attached to it".</summary>
    [AvaloniaFact]
    public void RevertingDetachesTheResizeAndPointerHandlers()
    {
        var (window, container, target) = Show();
        var resizes = 0;
        var afterResizes = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            OnResize = _ => resizes++,
            OnAfterResize = _ => afterResizes++,
        });

        container.Width = 150;
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(200, 16);

        Assert.Equal(1, resizes);
        Assert.Equal(1, afterResizes);

        draggable.Revert();
        container.Width = 100;
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(200, 16);

        Assert.Equal(1, resizes);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(55, 55));
        Frames.Advance(48, 16);

        Assert.Equal(0d, PrestoAvalonia.Get(target, "X"));
        Assert.Equal(0d, PrestoAvalonia.Get(target, "Y"));
    }

    [AvaloniaFact]
    public void ADraggableCreatedInAScopeIsRevertedWithIt()
    {
        var (window, _, target) = Show();
        var scope = Presto.CreateScope();
        scope.Add(_ => { PrestoAvalonia.CreateDraggable(target); });
        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(55, 25));
        Frames.Advance(16);
        window.MouseUp(new Point(55, 25), MouseButton.Left);
        Assert.Equal(30d, PrestoAvalonia.Get(target, "X"));

        scope.Revert();

        Assert.Equal(0d, PrestoAvalonia.Get(target, "X"));
        PrestoAvalonia.CreateDraggable(target).Revert();
    }

    [AvaloniaFact]
    public void ASecondPointerIsIgnoredMidDrag()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target);
        var touch = new Touch(window);

        touch.Press(1, new Point(25, 25));
        touch.Move(1, new Point(55, 25));
        Frames.Advance(16);
        var second = touch.Down(2, new Point(60, 30));
        second.Pointer.Capture(target);
        touch.Move(2, new Point(150, 150));
        Frames.Advance(16);

        Assert.False(second.Handled);
        Assert.Equal(30d, draggable.X);
        Assert.Equal(0d, draggable.Y);
    }

    [AvaloniaFact]
    public void DisabledCursorsLeaveTheTriggersCursorAlone()
    {
        var (window, _, target) = Show();
        var own = new Cursor(StandardCursorType.Cross);
        target.Cursor = own;
        PrestoAvalonia.CreateDraggable(target, new DraggableParams { Cursor = new() { Enabled = false } });

        window.MouseMove(new Point(25, 25));
        Assert.Same(own, target.Cursor);
        window.MouseDown(new Point(25, 25), MouseButton.Left);
        Assert.Same(own, target.Cursor);
        window.MouseUp(new Point(25, 25), MouseButton.Left);
        Assert.Same(own, target.Cursor);
    }

    [AvaloniaFact]
    public void TheDefaultCursorsAreHandOnHoverAndSizeAllWhileGrabbed()
    {
        var (window, _, target) = Show();
        PrestoAvalonia.CreateDraggable(target);

        window.MouseMove(new Point(25, 25));
        Assert.Equal(nameof(StandardCursorType.Hand), target.Cursor!.ToString());
        window.MouseDown(new Point(25, 25), MouseButton.Left);
        Assert.Equal(nameof(StandardCursorType.SizeAll), target.Cursor!.ToString());
    }

    [AvaloniaFact]
    public void AGrabScrollsTheTargetIntoViewOverAHundredMilliseconds()
    {
        var (window, scroller, target, _) = ShowInScroller();
        Canvas.SetTop(target, 180);
        Dispatcher.UIThread.RunJobs();

        window.MouseDown(new Point(25, 190), MouseButton.Left);
        Frames.Advance(60, 20);
        Assert.InRange(scroller.Offset.Y, 21, 29.9);
        Frames.Advance(100, 20);

        Assert.Equal(30, scroller.Offset.Y, 3);
    }

    [AvaloniaFact]
    public void ContainerBoundsAreInsetByThePaddingReReadOnRefreshAndOutrankTheContainer()
    {
        var (_, container, target) = Show();
        var bounds = new Rect(0, 0, 100, 40);
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            ContainerBounds = _ => bounds,
            ContainerPadding = new Thickness(10),
        });
        Assert.Equal(10d, draggable.Y);

        draggable.X = 500;
        draggable.Refresh();
        Assert.Equal(90d, draggable.X);

        bounds = new Rect(-50, 0, 300, 100);
        draggable.X = -500;
        draggable.Refresh();
        Assert.Equal(-40d, draggable.X);
    }

    [AvaloniaFact]
    public void NoPaddingBoundsTheTargetByTheContainersBox()
    {
        var (_, container, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { Container = container });

        draggable.X = 500;
        draggable.Y = -500;
        draggable.Refresh();

        Assert.Equal(ContainerSize - TargetSize, draggable.X);
        Assert.Equal(0d, draggable.Y);
    }

    [AvaloniaFact]
    public void AGrabPastABoundPicksUpFromTheCushionedPosition()
    {
        var (window, container, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            Y = new DraggableAxisParams { Enabled = false },
        });
        draggable.X = 160;

        window.MouseDown(new Point(185, 25), MouseButton.Left);
        window.MouseMove(new Point(195, 25));
        Frames.Advance(16);

        Assert.Equal(162d, draggable.X);
    }

    [AvaloniaFact]
    public void AnAxisModifierReplacesTheSharedOne()
    {
        var (window, _, target) = Show();
        PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            X = new DraggableAxisParams { Modifier = v => Math.Round(v / 10) * 10 },
            Modifier = v => Math.Floor(v / 25) * 25,
        });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(59, 52));
        Frames.Advance(16);

        Assert.Equal(30d, PrestoAvalonia.Get(target, "X"));
        Assert.Equal(25d, PrestoAvalonia.Get(target, "Y"));
    }

    [AvaloniaFact]
    public void AnAxisComposesByReplaceByDefault()
    {
        double WrittenOverAnotherAnimation(Composition? composition)
        {
            var (_, _, target) = Show();
            var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { X = new DraggableAxisParams { Composition = composition } });
            Presto.Animate(target, new AvaloniaAnimationParams { ["X"] = 100, Duration = 1000, Ease = "linear" });
            Frames.Advance(100, 20);
            draggable.X = 30;
            Frames.Advance(500, 20);
            var x = Convert.ToDouble(PrestoAvalonia.Get(target, "X"));
            draggable.Revert();
            return x;
        }

        var unset = WrittenOverAnotherAnimation(null);

        Assert.Equal(WrittenOverAnotherAnimation(Composition.Replace), unset);
        Assert.NotEqual(WrittenOverAnotherAnimation(Composition.Additive), unset);
        Assert.NotEqual(WrittenOverAnotherAnimation(Composition.Overlap), unset);
    }

    [AvaloniaTheory]
    [InlineData("speed")]
    [InlineData("threshold")]
    public void AZeroScrollSpeedOrThresholdTurnsAutoScrollOff(string zero)
    {
        var (window, scroller, _, draggable) = ShowInScroller(new DraggableParams
        {
            ScrollSpeed = zero == "speed" ? 0 : null,
            ScrollThreshold = zero == "threshold" ? 0 : null,
        });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(25, ContainerSize - 5));
        Frames.Advance(200, 20);

        Assert.Equal(0, scroller.Offset.Y);
        Assert.Equal(ContainerSize - 30, draggable.Y);
    }

    [AvaloniaFact]
    public void AutoScrollWaitsForTheGrabsScrollIntoView()
    {
        var (window, scroller, target, draggable) = ShowInScroller();
        Canvas.SetTop(target, 180);
        Dispatcher.UIThread.RunJobs();

        window.MouseDown(new Point(25, 190), MouseButton.Left);
        window.MouseMove(new Point(25, 195));
        Frames.Advance(60, 20);

        Assert.Equal(5d, draggable.Y);
        Assert.True(scroller.Offset.Y <= 30, $"auto-scroll ran past the scroll into view to {scroller.Offset.Y}");
    }

    [AvaloniaTheory]
    [InlineData(195, 11.25)]
    [InlineData(185, 3.75)]
    [InlineData(175, 0)]
    public void AutoScrollDefaultsToSpeedOnePointFiveInATwentyWideBand(double pointerY, double perFrame)
    {
        var (window, scroller, _, _) = ShowInScroller();

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(25, pointerY));
        Frames.Advance(20);
        var first = scroller.Offset.Y;
        Frames.Advance(20);

        Assert.Equal(perFrame, scroller.Offset.Y - first, 6);
    }

    [AvaloniaTheory]
    [InlineData(600, 0, 450)]
    [InlineData(600, 20, 470)]
    [InlineData(960, 0, 800)]
    [InlineData(100, 0, 0)]
    [InlineData(100, 60, 10)]
    public void ScrollInViewScrollsOnlyWhenTheTargetIsLessThanTheGapInside(double top, double gap, double offset)
    {
        var (_, scroller, target, draggable) = ShowInScroller();
        Canvas.SetTop(target, top);
        Dispatcher.UIThread.RunJobs();

        draggable.ScrollInView(200, gap);
        Frames.Advance(400, 20);

        Assert.Equal(offset, scroller.Offset.Y, 3);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BringingIntoViewDefaultsToThreeHundredFiftyMillisecondsOfInOutQuadWithNoGap(bool moveTarget)
    {
        var (_, scroller, target, draggable) = ShowInScroller();
        Canvas.SetTop(target, 600);
        Dispatcher.UIThread.RunJobs();
        double Travel() => moveTarget ? -draggable.Y : scroller.Offset.Y;

        if (moveTarget)
            draggable.AnimateInView();
        else
            draggable.ScrollInView();
        Frames.Advance(100, 20);
        Assert.InRange(Travel(), 30, 100);
        Frames.Advance(200, 20);
        Assert.InRange(Travel(), 400, 449);
        Frames.Advance(100, 20);

        Assert.Equal(450, Travel(), 3);
    }

    [AvaloniaFact]
    public void ProgressMapsEachAxisAcrossItsBounds()
    {
        var (_, container, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            ContainerPadding = new Thickness(10, 0, 0, 0),
        });

        draggable.X = 80;
        Assert.Equal(.5, draggable.ProgressX, 6);

        draggable.ProgressY = .2;
        Assert.Equal(30d, draggable.Y);
    }

    [AvaloniaFact]
    public void ResetMidDragLetsGoOfThePointer()
    {
        var (window, _, target) = Show();
        IPointer? pointer = null;
        target.PointerPressed += (_, e) => pointer = e.Pointer;
        var draggable = PrestoAvalonia.CreateDraggable(target);

        Drag(window, 20, 2);
        Assert.Same(target, pointer!.Captured);
        draggable.Reset();

        Assert.Null(pointer.Captured);
    }

    [AvaloniaFact]
    public void DisableMidDragStopsWritingAndScrolling()
    {
        var (window, scroller, target, draggable) = ShowInScroller();
        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(25, ContainerSize - 5));
        Frames.Advance(60, 20);
        var (offset, y) = (scroller.Offset.Y, draggable.Y);
        Assert.True(offset > 0);

        draggable.Disable();
        Frames.Advance(200, 20);
        Assert.Equal((offset, y), (scroller.Offset.Y, draggable.Y));

        Presto.Animate(target, new AnimationParams { ["X"] = 150, Duration = 200 });
        Frames.Advance(400, 20);
        Assert.Equal(150d, At(target, "X"));
    }

    [AvaloniaFact]
    public void DisableStopsTheGrabsScrollIntoView()
    {
        var (window, scroller, target, draggable) = ShowInScroller();
        Canvas.SetTop(target, 180);
        Dispatcher.UIThread.RunJobs();
        window.MouseDown(new Point(25, 190), MouseButton.Left);
        Frames.Advance(40, 20);
        var offset = scroller.Offset.Y;
        Assert.InRange(offset, 1, 29);

        draggable.Disable();
        Frames.Advance(200, 20);

        Assert.Equal(offset, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void DisableLeavesAThrowRunningToItsSettle()
    {
        var (window, _, target) = Show();
        var settled = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { OnSettle = _ => settled++ });
        Drag(window, 10, 3);
        window.MouseUp(new Point(55, 25), MouseButton.Left);
        Frames.Advance(40, 20);
        var x = draggable.X;

        draggable.Disable();
        Assert.Equal(0, settled);
        Frames.Advance(2000, 20);

        Assert.Equal(1, settled);
        Assert.True(draggable.X > x, $"the throw stopped at {draggable.X}");
    }
    [AvaloniaFact]
    public void DisablingDropsTheDragUntilEnabledAgain()
    {
        var (window, _, target) = Show();
        IPointer? pointer = null;
        target.PointerPressed += (_, e) => pointer = e.Pointer;
        var drags = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { OnDrag = _ => drags++ });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(55, 25));
        Frames.Advance(16);
        draggable.Disable();
        window.MouseMove(new Point(95, 25));
        Frames.Advance(16);
        window.MouseUp(new Point(95, 25), MouseButton.Left);

        Assert.Equal(30d, draggable.X);
        Assert.Null(pointer!.Captured);
        Assert.Null(target.Cursor);

        draggable.Enable().Enable();
        drags = 0;
        window.MouseDown(new Point(55, 25), MouseButton.Left);
        window.MouseMove(new Point(75, 25));
        Frames.Advance(16);

        Assert.Equal(50d, draggable.X);
        Assert.Equal(1, drags);
    }

    [AvaloniaFact]
    public void TheReleaseCushionsPastABoundWithTheDragFrictionByDefault()
    {
        var (window, container, target) = Show();
        var parameters = new DraggableParams { Container = container, ContainerFriction = .5, Y = new DraggableAxisParams { Enabled = false } };

        var unset = Release(window, target, parameters);

        Assert.Contains(unset, x => x > 150);
        Assert.Equal(Release(window, target, parameters with { ReleaseContainerFriction = .5 }), unset);
        Assert.NotEqual(Release(window, target, parameters with { ReleaseContainerFriction = .8 }), unset);
        Assert.DoesNotContain(Release(window, target, parameters with { ContainerFriction = 1 }), x => x > 150);
    }

    [AvaloniaFact]
    public void TheDefaultReleaseEasesOutQuintOverAMassOneStiffnessEightyDampingTwentySpring()
    {
        var (window, _, target) = Show();
        var defaults = Release(window, target, new DraggableParams { Y = new DraggableAxisParams { Enabled = false } });
        var spelled = Release(window, target, new DraggableParams
        {
            Y = new DraggableAxisParams { Enabled = false },
            ReleaseEase = Eases.OutQuint,
            ReleaseMass = 1,
            ReleaseStiffness = 80,
            ReleaseDamping = 20,
        });
        var stiffer = Release(window, target, new DraggableParams { Y = new DraggableAxisParams { Enabled = false }, ReleaseStiffness = 200 });

        Assert.Equal(spelled, defaults);
        Assert.NotEqual(spelled, stiffer);
    }

    [AvaloniaTheory]
    [InlineData(4, .2)]
    [InlineData(20, 1)]
    [InlineData(1500, 50)]
    public void VelocityDefaultsToUnscaledAndAtMostFifty(double step, double velocity)
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { Y = new DraggableAxisParams { Enabled = false } });

        Drag(window, step, 3);

        Assert.Equal(velocity, draggable.Velocity, 6);
    }

    private List<double> Release(Window window, Border target, DraggableParams parameters)
    {
        var draggable = PrestoAvalonia.CreateDraggable(target, parameters);
        Drag(window, 20, 4);
        window.MouseUp(new Point(105, 25), MouseButton.Left);
        var path = new List<double>();
        for (var t = 0; t < 1000; t += 20)
        {
            Frames.Advance(20);
            path.Add(draggable.X);
        }
        draggable.Revert();
        return path;
    }

    // ReleaseInertia is not upstream, so these pin the opt-in release on its own.

    private void Flick(Window window, double stepX, double stepY, int steps)
    {
        window.MouseDown(new Point(25, 25), MouseButton.Left);
        for (var i = 1; i <= steps; i++)
        {
            window.MouseMove(new Point(25 + (i * stepX), 25 + (i * stepY)));
            Frames.Advance(20);
        }
        window.MouseUp(new Point(25 + (steps * stepX), 25 + (steps * stepY)), MouseButton.Left);
    }

    [AvaloniaFact]
    public void AnInertiaReleaseDecaysOntoEachAxisSnap()
    {
        var (window, _, target) = Show();
        var settles = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            X = new DraggableAxisParams { Snap = Utils.Snap(100) },
            Y = new DraggableAxisParams { Snap = Utils.Snap(30) },
            ReleaseInertia = new Inertia(),
            OnSettle = _ => settles++,
        });

        // 20 and 10 units per 20 ms frame: velocities of 1 and .5, coasting 350 and 175 on the default time constant.
        Flick(window, 20, 10, 4);
        Frames.Advance(100, 20);
        Assert.InRange(draggable.X, 81, 399);
        Assert.InRange(draggable.Y, 41, 209);

        Frames.Advance(5000, 20);
        Assert.Equal(400d, draggable.X);
        Assert.Equal(210d, draggable.Y);
        Assert.Equal(1, settles);
    }

    [AvaloniaFact]
    public void AnInertiaReleaseBouncesOffTheContainerAndSettlesOnItsBound()
    {
        var (window, container, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            Y = new DraggableAxisParams { Enabled = false },
            ReleaseInertia = new Inertia(),
        });
        var peak = 0d;

        Flick(window, 20, 0, 4);
        for (var t = 0; t < 5000; t += 20)
        {
            Frames.Advance(20);
            peak = Math.Max(peak, draggable.X);
        }

        Assert.True(peak > 150, $"the release never bounced past the bound, peaking at {peak}");
        Assert.Equal(150d, draggable.X);
    }

    [AvaloniaFact]
    public void ARefreshMidInertiaReleaseResolvesItAgainAndSettlesOnce()
    {
        var (window, container, target) = Show();
        var settles = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            Y = new DraggableAxisParams { Enabled = false },
            ReleaseInertia = new Inertia() { TimeConstant = 200 },
            OnSettle = _ => settles++,
        });

        // Released at 40 with a velocity of .5, bound for 140 inside the 150 bound.
        Flick(window, 10, 0, 4);
        Frames.Advance(60, 20);
        container.Width = 100;
        Dispatcher.UIThread.RunJobs();
        draggable.Refresh();
        var refreshed = draggable.X;
        var peak = refreshed;
        for (var t = 0; t < 5000; t += 20)
        {
            Frames.Advance(20);
            peak = Math.Max(peak, draggable.X);
        }

        Assert.True(refreshed > 50, $"the release was already inside the new bound at {refreshed}");
        Assert.True(peak > refreshed, "the resolved release did not carry the measured velocity on");
        Assert.Equal(50d, draggable.X);
        Assert.Equal(1, settles);
    }

    [AvaloniaFact]
    public void AnInertiaReleaseOfATargetWiderThanItsContainerSettlesBetweenItsBounds()
    {
        var (window, container, target) = Show();
        target.Width = ContainerSize + 100;
        Dispatcher.UIThread.RunJobs();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Container = container,
            Y = new DraggableAxisParams { Enabled = false },
            ReleaseInertia = new Inertia(),
        });

        Flick(window, 20, 0, 4);
        Frames.Advance(5000, 20);

        Assert.InRange(draggable.X, -100, 0);
    }

    [AvaloniaFact]
    public void AnInertiaReleaseLeavesADisabledAxisAlone()
    {
        var (window, _, target) = Show();
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams
        {
            Y = new DraggableAxisParams { Enabled = false },
            ReleaseInertia = new Inertia(),
        });

        Flick(window, 20, 20, 4);
        Frames.Advance(5000, 20);

        Assert.True(draggable.X > 80, $"the enabled axis did not coast on from 80, resting at {draggable.X}");
        Assert.Equal(0d, draggable.Y);
        Assert.Equal(0d, PrestoAvalonia.Get(target, "Y"));
    }

    [AvaloniaFact]
    public void SecondFingerReleaseDoesNotAbortActiveDrag()
    {
        var (window, _, target) = Show();
        var releases = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { OnRelease = _ => releases++ });
        var touch = new Touch(window);

        touch.Press(1, new Point(25, 25));
        touch.Move(1, new Point(55, 25));
        Frames.Advance(16);
        Assert.Equal(30d, draggable.X);

        touch.Press(2, new Point(55, 25));
        touch.Up(2, new Point(55, 25));

        touch.Move(1, new Point(85, 25));
        Frames.Advance(16);

        Assert.Equal(0, releases);
        Assert.Equal(60d, draggable.X);

        touch.Up(1, new Point(85, 25));
        Assert.Equal(1, releases);
    }

    /// <summary>A draggable along X only, 60 in from the top left of a 200x200 scroller over content of <paramref name="extent"/>.</summary>
    private static ContestedStage Contested(DraggableParams? parameters = null, Size? extent = null, ScrollBarVisibility vertical = ScrollBarVisibility.Auto)
    {
        var target = Box();
        Canvas.SetLeft(target, 60);
        Canvas.SetTop(target, 60);
        var size = extent ?? new Size(200, 1000);
        var scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = vertical,
            Content = new Canvas
            {
                Width = size.Width,
                Height = size.Height,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Children = { target },
            },
        };
        var window = Show(scroller);
        var log = new List<string>();
        var draggable = PrestoAvalonia.CreateDraggable(target, (parameters ?? new()) with
        {
            Y = parameters?.Y ?? new DraggableAxisParams { Enabled = false },
            OnGrab = _ => log.Add("grab"),
            OnDrag = _ => log.Add("drag"),
            OnRelease = _ => log.Add("release"),
        });
        return new(window, scroller, target, draggable, new Touch(window), log);
    }

    [AvaloniaTheory]
    [InlineData(PointerType.Touch, 200, 0, -1)]
    [InlineData(PointerType.Pen, 200, 0, -1)]
    [InlineData(PointerType.Touch, 1000, 0, -1)]
    [InlineData(PointerType.Touch, 1000, -1, 0)]
    public void ATouchTheScrollerTakesFirstScrollsAndRaisesNothing(PointerType type, double width, int dx, int dy)
    {
        var stage = Contested(extent: new Size(width, 1000));

        stage.Touch.Press(1, OnTarget, type);
        for (var i = 3; i <= 24; i += 3)
        {
            Frames.Advance(16);
            stage.Touch.Move(1, OnTarget + new Point(i * dx, i * dy));
        }
        stage.Touch.Up(1, OnTarget + new Point(24 * dx, 24 * dy));
        Frames.Advance(1000, 16);

        Assert.NotEqual(default, stage.Scroller.Offset);
        Assert.Empty(stage.Log);
        Assert.Equal(0d, stage.Draggable.X);
    }

    [AvaloniaFact]
    public void AContestedTouchGrabsWhereItWinsAndDragsFromThereWithoutAJump()
    {
        var stage = Contested();

        var pointer = stage.Touch.Press(1, OnTarget);
        stage.Touch.Move(1, OnTarget + new Point(8, 0));
        Assert.Empty(stage.Log);

        stage.Touch.Move(1, OnTarget + new Point(12, 2));
        Frames.Advance(16);
        Assert.Equal(["grab", "drag"], stage.Log);
        Assert.Same(stage.Target, pointer.Captured);
        Assert.Equal(0d, stage.Draggable.X);

        stage.Touch.Move(1, OnTarget + new Point(13, 2));
        Frames.Advance(16);
        Assert.Equal(1d, stage.Draggable.X);

        stage.Touch.Move(1, OnTarget + new Point(30, -40));
        Frames.Advance(16);
        Assert.Equal(18d, stage.Draggable.X);
        Assert.Equal(default, stage.Scroller.Offset);
        Assert.Equal(["grab", "drag", "drag", "drag"], stage.Log);
    }

    [AvaloniaFact]
    public void AContestedTapRaisesNothingAndLeavesAnAnimationOfTheTargetRunning()
    {
        var stage = Contested();
        Presto.Animate(stage.Draggable, new AnimationParams { ["X"] = 40, Duration = 200 });

        Assert.False(stage.Touch.Down(1, OnTarget).Handled);
        Frames.Advance(50);
        stage.Touch.Up(1, OnTarget);
        Frames.Advance(500, 16);

        Assert.Empty(stage.Log);
        Assert.Equal(40d, stage.Draggable.X);
    }

    [AvaloniaFact]
    public void AMousePressGrabsAtOnceWhereATouchWouldWait()
    {
        var stage = Contested(new() { TouchHold = 350 });

        stage.Window.MouseDown(OnTarget, MouseButton.Left);

        Assert.Equal(["grab"], stage.Log);
    }

    [AvaloniaTheory]
    [InlineData(200, 200, true, ScrollBarVisibility.Auto)]
    [InlineData(1000, 200, true, ScrollBarVisibility.Auto)]
    [InlineData(200, 1000, true, ScrollBarVisibility.Disabled)]
    [InlineData(1000, 1000, false, ScrollBarVisibility.Auto)]
    public void ATouchNoScrollerContestsGrabsOnThePress(double width, double height, bool xOnly, ScrollBarVisibility vertical)
    {
        var stage = Contested(new() { Y = new() { Enabled = !xOnly } }, new Size(width, height), vertical);

        Assert.True(stage.Touch.Down(1, OnTarget).Handled);

        Assert.Equal(["grab"], stage.Log);
    }

    [AvaloniaFact]
    public void AScrollerNeverTakesAGrabbedTouch()
    {
        var stage = Contested(new() { Y = new() }, new Size(1000, 1000));

        stage.Touch.Press(1, OnTarget);
        for (var i = 3; i <= 24; i += 3)
        {
            stage.Touch.Move(1, OnTarget - new Point(i, i));
            Frames.Advance(16);
        }

        Assert.Equal(default, stage.Scroller.Offset);
        Assert.Equal((-24d, -24d), (stage.Draggable.X, stage.Draggable.Y));
        Assert.DoesNotContain("release", stage.Log);
    }

    [AvaloniaFact]
    public void AScrollerFurtherUpThanTheNearestContestsTheTouch()
    {
        var target = Box();
        var grabs = 0;
        var window = Show(new ScrollViewer
        {
            Content = new Border
            {
                Height = 1000,
                Child = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new Canvas { Width = 1000, Children = { target } } },
            },
        });
        PrestoAvalonia.CreateDraggable(target, new() { Y = new() { Enabled = false }, OnGrab = _ => grabs++ });

        new Touch(window).Down(1, new Point(25, 25));

        Assert.Equal(0, grabs);
    }

    [AvaloniaTheory]
    [InlineData("Draggable", 1, 0)]
    [InlineData("Draggable", 0, -1)]
    [InlineData("Transformable", 1, 0)]
    [InlineData("Transformable", 0, -1)]
    public void AGestureAroundAPendingDraggableLeavesItTheTouch(string around, int dx, int dy)
    {
        var knob = new Border { Width = 30, Height = 30, Background = Brushes.Red };
        var card = new Canvas { Width = 100, Height = 100, Background = Brushes.Blue, Children = { knob } };
        var scroller = new ScrollViewer { Content = new Canvas { Width = 200, Height = 1000, Children = { card } } };
        var touch = new Touch(Show(scroller));
        var inner = PrestoAvalonia.CreateDraggable(knob, new() { Y = new() { Enabled = false } });
        if (around == "Draggable")
            PrestoAvalonia.CreateDraggable(card);
        else
            PrestoAvalonia.CreateTransformable(card, new() { PanAtRest = true });

        touch.Drag(Frames, new Point(15, 15), new Vector(dx * 40, dy * 40));

        Assert.Equal(dx > 0, inner.X > 0);
        Assert.Equal(dy < 0, scroller.Offset.Y > 0);
        Assert.Equal((0d, 0d), (Presto.Get(card, "X"), Presto.Get(card, "Y")));
    }

    [AvaloniaFact]
    public void ASecondPressWhileOneIsPendingIsIgnored()
    {
        var stage = Contested();

        stage.Touch.Press(1, OnTarget);
        stage.Touch.Press(2, OnTarget);
        stage.Window.MouseDown(OnTarget, MouseButton.Left);
        stage.Touch.Move(2, OnTarget + new Point(30, 0));
        Assert.Empty(stage.Log);

        stage.Touch.Move(1, OnTarget + new Point(12, 0));
        Assert.Equal(["grab", "drag"], stage.Log);
    }

    [AvaloniaTheory]
    [InlineData("Disable")]
    [InlineData("Reset")]
    [InlineData("Revert")]
    [InlineData("Detach")]
    public void EndingAPendingTouchLeavesNothingBehindAndALaterOneWorks(string how)
    {
        var stage = Contested(new() { TouchHold = 350 });
        var canvas = (Canvas)stage.Scroller.Content!;

        stage.Touch.Press(1, OnTarget);
        if (how == "Disable")
            stage.Draggable.Disable();
        else if (how == "Reset")
            stage.Draggable.Reset();
        else if (how == "Revert")
            stage.Draggable.Revert();
        else
            canvas.Children.Remove(stage.Target);
        Frames.Advance(500);
        stage.Touch.Move(1, OnTarget + new Point(30, 0));
        stage.Touch.Up(1, OnTarget + new Point(30, 0));
        Assert.Empty(stage.Log);

        if (how == "Detach")
            canvas.Children.Add(stage.Target);
        stage.Draggable.Enable();
        stage.Touch.Press(1, OnTarget);
        stage.Touch.Move(1, OnTarget + new Point(12, 0));
        Assert.Equal(["grab", "drag"], stage.Log);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATargetRemovedFromUnderItsTriggerEndsTheDragAndForgetsAPendingTouch(bool held)
    {
        var handle = Box();
        var target = Box();
        Canvas.SetLeft(target, 100);
        var canvas = new Canvas { Height = 1000, Children = { handle, target } };
        var touch = new Touch(Show(new ScrollViewer { Content = canvas }));
        var log = new List<string>();
        var draggable = PrestoAvalonia.CreateDraggable(target, new()
        {
            Trigger = handle,
            TouchHold = 350,
            Y = new() { Enabled = false },
            OnGrab = _ => log.Add("grab"),
            OnRelease = _ => log.Add("release"),
        });
        var pointer = touch.Press(1, new Point(25, 25));
        if (held)
        {
            touch.Move(1, new Point(37, 25));
            touch.Move(1, new Point(57, 25));
            Frames.Advance(20);
        }
        var x = draggable.X;
        Assert.Equal(held ? 20d : 0d, x);

        canvas.Children.Remove(target);
        Assert.Equal(held ? ["grab", "release"] : [], log);
        if (held)
            Assert.Null(pointer.Captured);
        touch.Move(1, new Point(77, 25));
        Frames.Advance(500, 20);
        touch.Up(1, new Point(77, 25));

        Assert.Equal(held ? ["grab", "release"] : [], log);
        Assert.Equal(x, draggable.X);
    }
    [AvaloniaFact]
    public void DisablingInsideTheGrabOfAContestedTouchLetsGoOfThePointer()
    {
        var target = Box();
        var window = Show(new ScrollViewer { Content = new Canvas { Height = 1000, Children = { target } } });
        var draggable = PrestoAvalonia.CreateDraggable(target, new() { Y = new() { Enabled = false }, OnGrab = d => d.Disable() });
        var touch = new Touch(window);

        var pointer = touch.Press(1, new Point(25, 25));
        touch.Move(1, new Point(40, 25));
        Frames.Advance(16);

        Assert.Null(pointer.Captured);
        Assert.Equal(0d, draggable.X);
    }

    [AvaloniaFact]
    public void ATouchOnATargetStillInFlightGrabsAtOnce()
    {
        var stage = Contested();
        stage.Window.MouseDown(OnTarget, MouseButton.Left);
        for (var i = 1; i <= 3; i++)
        {
            stage.Window.MouseMove(OnTarget + new Point(i * 5, 0));
            Frames.Advance(20);
        }
        stage.Window.MouseUp(OnTarget + new Point(15, 0), MouseButton.Left);
        Frames.Advance(40, 20);
        stage.Log.Clear();

        Assert.True(stage.Touch.Down(1, OnTarget + new Point(30, 0)).Handled);

        Assert.Equal(["grab"], stage.Log);
    }

    [AvaloniaTheory]
    [InlineData(1d, 10, 11)]
    [InlineData(20d, 20, 21)]
    public void ADragThresholdRaisesTheContestedSlopButNeverLowersIt(double threshold, double within, double past)
    {
        var stage = Contested(new() { DragThreshold = threshold });

        stage.Touch.Press(1, OnTarget);
        stage.Touch.Move(1, OnTarget + new Point(within, 0));
        Assert.Empty(stage.Log);
        stage.Touch.Move(1, OnTarget + new Point(past, 0));

        Assert.Equal(["grab", "drag"], stage.Log);
    }

    [AvaloniaFact]
    public void ATouchHeldForTheTouchHoldGrabsAndThenDragsOnBothAxes()
    {
        var stage = Contested(new() { Y = new(), TouchHold = 350 });

        stage.Touch.Press(1, OnTarget);
        stage.Touch.Move(1, OnTarget + new Point(2, 1));
        Frames.Advance(300);
        Assert.Empty(stage.Log);
        Frames.Advance(100);
        Assert.Equal(["grab"], stage.Log);

        stage.Touch.Move(1, OnTarget + new Point(4, 3));
        Assert.Equal(["grab"], stage.Log);
        for (var i = 1; i <= 3; i++)
        {
            stage.Touch.Move(1, OnTarget + new Point(2 - (10 * i), 1 - (10 * i)));
            Frames.Advance(16);
        }

        Assert.Equal((-30d, -30d), (stage.Draggable.X, stage.Draggable.Y));
        Assert.Equal(default, stage.Scroller.Offset);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALiftPlaysWhenTheHoldWinsAndIsRevertedWhenTheReleaseSettles(bool lift)
    {
        var stage = Contested(new() { Y = new(), TouchHold = 350, Lift = lift ? Recipes.ReorderLift() : null });
        double Scale() => Convert.ToDouble(Presto.Get(stage.Target, "Scale", withUnit: false));

        stage.Touch.Press(1, OnTarget);
        Frames.Advance(300, 20);
        Assert.Equal(1, Scale());
        Frames.Advance(300, 20);
        Assert.Equal(["grab"], stage.Log);
        if (lift)
        {
            Assert.True(Scale() > 1, $"scale {Scale()}");
            Assert.True(Convert.ToDouble(Presto.Get(stage.Target, "ShadowOpacity", withUnit: false)) > 0);
        }
        else
        {
            Assert.Equal(1, Scale());
        }

        stage.Touch.Up(1, OnTarget);
        Frames.Advance(2000, 20);
        Assert.Equal(1, Scale());
    }

    [AvaloniaFact]
    public void ALiftPlaysAgainWhenTheSettlingTargetIsGrabbedOnceMore()
    {
        var stage = Contested(new() { Y = new(), TouchHold = 350, Lift = Recipes.ReorderLift() });
        double Scale() => Convert.ToDouble(Presto.Get(stage.Target, "Scale", withUnit: false));

        double Y() => Convert.ToDouble(Presto.Get(stage.Target, "Y", withUnit: false));
        stage.Touch.Press(1, OnTarget);
        Frames.Advance(600, 20);
        for (var i = 1; i <= 5; i++)
        {
            Frames.Advance(20);
            stage.Touch.Move(1, OnTarget + new Vector(0, 12 * i));
        }
        stage.Touch.Up(1, OnTarget + new Vector(0, 60));
        Frames.Advance(40, 20);
        var inFlight = OnTarget + new Vector(0, Y());

        stage.Touch.Press(1, inFlight);
        Frames.Advance(600, 20);
        Assert.True(Scale() > 1, $"scale {Scale()} after the second hold");

        stage.Touch.Up(1, inFlight);
        Frames.Advance(2000, 20);
        Assert.Equal(1, Scale());
    }

    [AvaloniaFact]
    public void WithATouchHoldATouchThatMovesFirstScrolls()
    {
        var stage = Contested(new() { Y = new(), TouchHold = 350 });

        stage.Touch.Press(1, OnTarget);
        for (var i = 3; i <= 24; i += 3)
            stage.Touch.Move(1, OnTarget - new Point(0, i));
        Frames.Advance(500);

        Assert.True(stage.Scroller.Offset.Y > 0);
        Assert.Empty(stage.Log);
    }

    [AvaloniaFact]
    public void WithBothAxesDisabledATouchHoldNeverGrabs()
    {
        var stage = Contested(new() { X = new() { Enabled = false }, TouchHold = 350 });

        stage.Touch.Press(1, OnTarget);
        Frames.Advance(500);
        stage.Touch.Up(1, OnTarget);

        Assert.Empty(stage.Log);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void InAListALockedTouchAcrossItDragsAndOneAlongItScrolls(bool across)
    {
        var stage = Contested(new() { Y = new(), DirectionLock = true });

        stage.Touch.Press(1, OnTarget);
        Assert.Empty(stage.Log);
        for (var i = 3; i <= 24; i += 3)
        {
            Frames.Advance(16);
            stage.Touch.Move(1, OnTarget + (across ? new Point(i, i / 6.0) : new Point(i / 6.0, -i)));
        }
        Frames.Advance(16);

        if (across)
        {
            Assert.Equal(["grab", "drag", "drag", "drag", "drag", "drag"], stage.Log);
            Assert.Equal(Orientation.Horizontal, stage.Draggable.LockedAxis);
            Assert.Equal((12d, 0d), (stage.Draggable.X, stage.Draggable.Y));
            Assert.Equal(default, stage.Scroller.Offset);
        }
        else
        {
            Assert.Empty(stage.Log);
            Assert.True(stage.Scroller.Offset.Y > 0, "a touch along the list did not scroll it");
            Assert.Equal((0d, 0d), (stage.Draggable.X, stage.Draggable.Y));
        }
    }

    [AvaloniaFact]
    public void ALockedTouchHeldInAListLocksToTheAxisItThenMovesAlong()
    {
        var stage = Contested(new() { Y = new(), DirectionLock = true, TouchHold = 350 });

        stage.Touch.Press(1, OnTarget);
        stage.Touch.Move(1, OnTarget + new Point(2, 1));
        Frames.Advance(400);
        Assert.Equal(["grab"], stage.Log);
        Assert.Null(stage.Draggable.LockedAxis);

        for (var i = 1; i <= 3; i++)
        {
            stage.Touch.Move(1, OnTarget + new Point(2 + (10 * (i - 1)), 1 - (10 * i)));
            Frames.Advance(16);
        }

        Assert.Equal(Orientation.Vertical, stage.Draggable.LockedAxis);
        Assert.Equal((0d, -30d), (stage.Draggable.X, stage.Draggable.Y));
        Assert.Equal(default, stage.Scroller.Offset);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(350)]
    public void WithScrollersOnBothAxesALockedTouchIsContestedAsAnyTwoAxisOne(double hold)
    {
        var stage = Contested(new() { Y = new(), DirectionLock = true, TouchHold = hold }, new Size(1000, 1000));

        if (hold == 0)
        {
            Assert.True(stage.Touch.Down(1, OnTarget).Handled);
            Assert.Equal(["grab"], stage.Log);
            return;
        }
        stage.Touch.Press(1, OnTarget);
        for (var i = 3; i <= 24; i += 3)
            stage.Touch.Move(1, OnTarget - new Point(i, 0));
        Frames.Advance(500);

        Assert.Empty(stage.Log);
        Assert.True(stage.Scroller.Offset.X > 0, "a moving touch did not scroll the list across");
    }

    [AvaloniaFact]
    public void RightClickDoesNotStartDrag()
    {
        var (window, _, target) = Show();
        var grabs = 0;
        var draggable = PrestoAvalonia.CreateDraggable(target, new DraggableParams { OnGrab = _ => grabs++ });

        foreach (var button in new[] { MouseButton.Right, MouseButton.Middle })
        {
            window.MouseDown(new Point(25, 25), button);
            window.MouseMove(new Point(75, 55));
            Frames.Advance(16);
            window.MouseUp(new Point(75, 55), button);

            Assert.Equal(0, grabs);
            Assert.Equal(0d, draggable.X);
            Assert.Equal(0d, draggable.Y);
        }
    }

#if DEBUG
    /// <summary>The scope reverts the axis animations first, so neither the animatable nor the draggable may write the axes after them.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void RevertingAnUndraggedTargetBesideALayoutMoveLogsNoMix(bool throughScope)
    {
        var (_, _, target) = Show();
        using var warnings = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var (scope, draggable) = DraggableWithLayout(target);

        MoveLayout(target);
        if (throughScope)
            scope.Revert();
        else
            draggable.Revert();

        Assert.Null(target.RenderTransform);
        Assert.Empty(warnings.Entries);
    }

    [AvaloniaFact]
    public void ResettingAnUndraggedTargetWhoseShorthandsWereReleasedLogsNoMix()
    {
        var (_, _, target) = Show();
        using var warnings = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var (_, draggable) = DraggableWithLayout(target);
        target.Animate(new AvaloniaAnimationParams { ["X"] = 0, ["Y"] = 0, Duration = 100 }).Revert();

        MoveLayout(target);
        draggable.Reset();

        Assert.Null(target.RenderTransform);
        Assert.Empty(warnings.Entries);
    }

    [AvaloniaFact]
    public void ALayoutMoveDuringADragReleaseStillWarnsOnce()
    {
        var (window, _, target) = Show();
        using var warnings = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var (scope, _) = DraggableWithLayout(target);

        Drag(window, 10, 4);
        window.MouseUp(new Point(65, 25), MouseButton.Left);
        MoveLayout(target);
        scope.Revert();

        Assert.Single(warnings.Entries);
    }

    private static (Scope Scope, Draggable Draggable) DraggableWithLayout(Border target)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var scope = new Scope();
        var draggable = scope.Execute(_ =>
        {
            target.AnimateLayout(2000, Eases.None);
            return PrestoAvalonia.CreateDraggable(target);
        });
        return (scope, draggable);
    }

    private void MoveLayout(Border target)
    {
        Canvas.SetTop(target, 60);
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Frames.Advance(16);
        Assert.IsType<LayoutTransition>(CompositorRegistry.Holder(target, CompositorTrackKind.Translation));
    }
#endif

    private sealed record ContestedStage(
        Window Window, ScrollViewer Scroller, Border Target, Draggable Draggable, Touch Touch, List<string> Log);
}
