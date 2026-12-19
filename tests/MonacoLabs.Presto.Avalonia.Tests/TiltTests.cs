using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Tilt"/>: the pointer-follow tilt over <c>RotateX</c>/<c>RotateY</c>.</summary>
public sealed class TiltTests : BridgeTestBase
{
    [AvaloniaFact]
    public void PointerMovesTurnTheElementTowardsThePointerWithinTheStrength()
    {
        var box = Box();
        Tilt.SetEnabled(box, true);
        var window = Show(box);

        window.MouseMove(new Point(45, 25));
        Frames.Advance(2000, 16);
        Assert.Equal(8, Value(box, "RotateY"), 6);
        Assert.Equal(0, Value(box, "RotateX"), 6);

        window.MouseMove(new Point(15, 40));
        Frames.Advance(2000, 16);
        Assert.Equal(-4, Value(box, "RotateY"), 6);
        Assert.Equal(-6, Value(box, "RotateX"), 6);

        Tilt.SetStrength(box, 20);
        window.MouseMove(new Point(25, 10));
        Frames.Advance(2000, 16);
        Assert.Equal(0, Value(box, "RotateY"), 6);
        Assert.Equal(12, Value(box, "RotateX"), 6);
    }

    [AvaloniaFact]
    public void LeavingSpringsBothAxesBackToZero()
    {
        var box = Box();
        Tilt.SetEnabled(box, true);
        var window = Show(box);
        window.MouseMove(new Point(40, 10));
        Frames.Advance(2000, 16);

        window.MouseMove(new Point(150, 150));
        Frames.Advance(100, 16);
        Assert.NotEqual(0, Value(box, "RotateY"));
        Frames.Advance(2000, 16);

        Assert.Equal(0, Value(box, "RotateX"), 6);
        Assert.Equal(0, Value(box, "RotateY"), 6);
    }

    [AvaloniaFact]
    public void DetachingOrDisablingRevertsToTheElementsOwnRenderTransform()
    {
        var own = new RotateTransform(5);
        var box = Box();
        box.RenderTransform = own;
        Tilt.SetEnabled(box, true);
        var window = Show(box);
        window.MouseMove(new Point(40, 10));
        Frames.Advance(2000, 16);
        Assert.NotSame(own, box.RenderTransform);

        window.Content = null;
        Assert.Same(own, box.RenderTransform);

        window.Content = box;
        window.MouseMove(new Point(150, 150));
        window.MouseMove(new Point(40, 10));
        Frames.Advance(2000, 16);
        Assert.NotSame(own, box.RenderTransform);

        Tilt.SetEnabled(box, false);
        Assert.Same(own, box.RenderTransform);
    }

    [AvaloniaFact]
    public void ReducedMotionLeavesTheElementFlat()
    {
        var box = Box();
        Tilt.SetEnabled(box, true);
        var window = Show(box);
        Presto.Defaults.ReducedMotion = true;

        window.MouseMove(new Point(45, 10));
        Frames.Advance(2000, 16);

        Assert.Equal(0, Value(box, "RotateX"));
        Assert.Equal(0, Value(box, "RotateY"));
    }

    [AvaloniaFact]
    public void ANeverEnabledElementDoesNotTilt()
    {
        var box = Box();
        var window = Show(box);

        window.MouseMove(new Point(45, 10));
        Frames.Advance(2000, 16);

        Assert.False(Tilt.GetEnabled(box));
        Assert.Null(box.RenderTransform);
    }

    [AvaloniaFact]
    public void DoesNothingInDesignMode()
    {
        var isDesignMode = typeof(Avalonia.Controls.Design).GetProperty(nameof(Avalonia.Controls.Design.IsDesignMode))!; // The setter is internal.
        var box = Box();
        var window = Show(box);
        isDesignMode.SetValue(null, true);
        try
        {
            Tilt.SetEnabled(box, true);
        }
        finally
        {
            isDesignMode.SetValue(null, false);
        }

        window.MouseMove(new Point(45, 10));
        Frames.Advance(2000, 16);

        Assert.Null(box.RenderTransform);
    }

    [AvaloniaFact]
    public void TiltIgnoresPointerMoveOnZeroSizedControl()
    {
        var box = Box();
        box.Width = 0;
        box.Height = 0;
        Tilt.SetEnabled(box, true);
        var window = Show(box);

        box.RaiseEvent(new PointerEventArgs(
            InputElement.PointerMovedEvent, box, new Pointer(1, PointerType.Mouse, true), window,
            new Point(0, 0), 0, new PointerPointProperties(), KeyModifiers.None));
        Frames.Advance(2000, 16);

        Assert.Equal(0, Value(box, "RotateX"));
        Assert.Equal(0, Value(box, "RotateY"));
    }

    [AvaloniaTheory]
    [InlineData(101, 200, 10)]
    [InlineData(299, 200, 10)]
    [InlineData(200, 101, 10)]
    [InlineData(200, 299, 10)]
    [InlineData(298, 298, 10)]
    [InlineData(101, 200, 20)]
    [InlineData(299, 200, 20)]
    [InlineData(200, 101, 20)]
    [InlineData(200, 299, 20)]
    [InlineData(298, 298, 20)]
    public void APointerAtTheEdgeHoldsTheTiltWhileTheEdgeTurnsAway(double x, double y, double strength)
    {
        var card = Card();
        Tilt.SetStrength(card, strength);
        Tilt.SetEnabled(card, true);
        var window = ShowLarge(card);
        Move(window, x, y);

        Assert.NotSame(card, window.InputHitTest(new Point(x, y)));
        for (var i = 1; i <= 8; i++)
        {
            Move(window, x, y + (i % 2 * .2));
            var lean = Math.Max(Math.Abs(Value(card, "RotateX")), Math.Abs(Value(card, "RotateY")));
            Assert.InRange(lean, strength * .9, strength * 1.1);
        }
    }

    [AvaloniaFact]
    public void LeavingTheSlotAfterTheEdgeTurnedAwaySpringsFlat()
    {
        var card = Card();
        Tilt.SetEnabled(card, true);
        var window = ShowLarge(card);
        Move(window, 299, 200);
        Move(window, 302, 200);

        Assert.Equal(0, Value(card, "RotateY"), 6);
    }

    [AvaloniaFact]
    public void LeavingTheWindowFromTheSlotSpringsFlat()
    {
        var card = Card();
        Tilt.SetEnabled(card, true);
        var window = ShowLarge(card);
        Move(window, 299, 200);
        Assert.NotEqual(0, Value(card, "RotateY"));

        Move(window, 900, 200);

        Assert.Equal(0, Value(card, "RotateY"), 6);
    }

    [AvaloniaFact]
    public void ACoveredElementDoesNotStartToTilt()
    {
        var card = Card();
        var cover = new Border { Background = Brushes.Blue };
        Tilt.SetEnabled(card, true);
        var window = ShowLarge(new Panel { Children = { card, cover } });

        Move(window, 250, 200);

        Assert.Equal(0, Value(card, "RotateY"));
    }

    [AvaloniaFact]
    public void OverFollowsThePointerOnAnotherElementMeasuredFromTheCard()
    {
        var card = Card();
        var host = new Panel { Background = Brushes.Transparent, Children = { card } };
        Tilt.SetOver(card, host);
        Tilt.SetEnabled(card, true);
        var window = ShowLarge(host);

        Move(window, 250, 200);
        Assert.Equal(5, Value(card, "RotateY"), 1);
        Move(window, 390, 200);
        Assert.Equal(10, Value(card, "RotateY"), 1);
        Move(window, 900, 200);
        Assert.Equal(0, Value(card, "RotateY"), 6);
    }

    [AvaloniaFact]
    public void ChangingOrClearingOverMovesTheListeners()
    {
        var card = Card();
        var host = new Panel { Background = Brushes.Transparent, Children = { card } };
        Tilt.SetOver(card, host);
        Tilt.SetEnabled(card, true);
        var window = ShowLarge(host);
        Move(window, 390, 200);
        Assert.NotEqual(0, Value(card, "RotateY"));

        Tilt.SetOver(card, null);
        Frames.Advance(2000, 16);
        Assert.Equal(0, Value(card, "RotateY"), 6);
        Move(window, 380, 200);
        Assert.Equal(0, Value(card, "RotateY"), 6);
        Move(window, 250, 200);
        Assert.NotEqual(0, Value(card, "RotateY"));
    }

    [AvaloniaFact]
    public void DetachingTheOverElementSpringsTheCardFlat()
    {
        var card = Card();
        var pad = new Border { Background = Brushes.Blue, Width = 80, HorizontalAlignment = HorizontalAlignment.Left };
        var root = new Panel { Children = { card, pad } };
        Tilt.SetOver(card, pad);
        Tilt.SetEnabled(card, true);
        var window = ShowLarge(root);
        Move(window, 40, 200);
        Assert.Equal(-10, Value(card, "RotateY"), 1);

        root.Children.Remove(pad);
        Frames.Advance(2000, 16);

        Assert.Equal(0, Value(card, "RotateY"), 6);
    }

    [AvaloniaFact]
    public void TiltValueFollowsTheDrawnLeanTowardsThePointer()
    {
        var card = Card();
        Tilt.SetStrength(card, 20);
        Tilt.SetEnabled(card, true);
        var window = ShowLarge(card);
        var (across, down) = (PrestoAvalonia.TiltValue(card, Orientation.Horizontal), PrestoAvalonia.TiltValue(card, Orientation.Vertical, relative: true));
        var seen = new List<double>();
        across.Changed += value => seen.Add(value.Value);

        window.MouseMove(new Point(250, 250));
        Frames.Advance(64, 16);
        Assert.InRange(across.Value, .01, 9.99);
        Assert.Equal(Value(card, "RotateY"), across.Value, 6);
        Frames.Advance(2000, 16);

        Assert.Equal(10, across.Value, 6);
        Assert.Equal(-10, Value(card, "RotateX"), 6);
        Assert.Equal(.5, down.Value, 6);
        Assert.Equal(across.Value, seen[^1], 6);
        Tilt.SetStrength(card, 40);
        Assert.Equal(.25, down.Value, 6);
        Tilt.SetStrength(card, 0);
        Assert.Equal(0, down.Value);
    }

    [AvaloniaFact]
    public void TiltValueReadsZeroWhenDisabledOrReduced()
    {
        var card = Card();
        var window = ShowLarge(card);
        var value = PrestoAvalonia.TiltValue(card, Orientation.Horizontal);
        Move(window, 250, 200);
        Assert.Equal(0, value.Value);

        Tilt.SetEnabled(card, true);
        Move(window, 260, 200);
        Assert.NotEqual(0, value.Value);
        Tilt.SetEnabled(card, false);
        Assert.Equal(0, value.Value);

        Presto.Defaults.ReducedMotion = true;
        Tilt.SetEnabled(card, true);
        Move(window, 250, 200);
        Assert.Equal(0, value.Value);
    }

    [AvaloniaFact]
    public void TiltValueStopsWithItsScope()
    {
        var card = Card();
        Tilt.SetEnabled(card, true);
        var window = ShowLarge(card);
        var scope = Presto.CreateScope();
        MotionValue value = null!;
        scope.Add(_ => value = PrestoAvalonia.TiltValue(card, Orientation.Horizontal));
        Move(window, 250, 200);
        var before = value.Value;
        Assert.NotEqual(0, before);

        scope.Revert();
        Move(window, 290, 200);

        Assert.Equal(before, value.Value);
    }

    private static Border Card() => new()
    {
        Width = 200, Height = 200, Margin = new(100, 100, 0, 0), Background = Brushes.Red,
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
    };

    private static Window ShowLarge(Control content)
    {
        var window = new Window { Content = content, Width = 400, Height = 400 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    /// <summary>Moves the pointer, lets the springs settle and renders, so the next move is hit tested against the turned element.</summary>
    private void Move(Window window, double x, double y)
    {
        window.MouseMove(new Point(x, y));
        Frames.Advance(2000, 16);
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame()?.Dispose();
    }

    private static double Value(Visual visual, string property) => Convert.ToDouble(Presto.Get(visual, property, withUnit: false));
}
