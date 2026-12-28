using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Draggables;
using MonacoLabs.Presto.Gestures;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Swipe"/> (Phase 63b): rows 200 wide with 60-wide actions on each side, swiped by synthetic touch, so an
/// action opens at 60 and a swipe commits past 100.
/// </summary>
public sealed class SwipeTests : CompositorTestBase
{
    private const double Open = 60;

    private static readonly FuncDataTemplate<object> s_action = new((_, _) => new Button { Width = Open });

    [AvaloniaFact]
    public void APartialRevealSnapsOpen()
    {
        var (window, rows) = Stage();

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(-Open, X(rows[0]), 3);
        var action = (Button)Swipe.GetTrailing(rows[0])!;
        Assert.True(action.IsEffectivelyVisible);
        Assert.Equal(200 - Open, action.TranslatePoint(default, window)!.Value.X);
    }

    [AvaloniaFact]
    public void ActionsStayPutWhileARowIsDraggedByFractionalOffsets()
    {
        var (window, rows) = Stage();
        var action = (Button)Swipe.GetTrailing(rows[0])!;
        var touch = new Touch(window);
        var from = Center(rows[0], window);

        touch.Press(1, from);
        Frames.Advance(20);
        touch.Move(1, from + new Vector(-12, 0));
        foreach (var dx in new[] { -16.0, -20.3, -20.7, -31.45, -44.5, -52.25 })
        {
            touch.Move(1, from + new Vector(dx, 0));
            Assert.Equal(dx, X(rows[0]), 6);
            Assert.Equal(200 - Open, action.TranslatePoint(default, window)!.Value.X, 6);
        }
        touch.Up(1, from + new Vector(-52.25, 0));
    }

    [AvaloniaFact]
    public void AShortDragSnapsClosed()
    {
        var (window, rows) = Stage();

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-20, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(0, X(rows[0]), 3);
        Assert.False(((Button)Swipe.GetTrailing(rows[0])!).IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void AShortReleaseIsBackAtRestWithinFourHundredMilliseconds()
    {
        var (window, rows) = Stage();

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-20, 0));
        Frames.Advance(400, 16);

        Assert.InRange(X(rows[0]), -1, 0);
    }

    [AvaloniaFact]
    public void AFlingOpens()
    {
        var (window, rows) = Stage();

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(24, 0), steps: 2, hold: false);
        Frames.Advance(3000, 20);

        Assert.Equal(Open, X(rows[0]), 3);
    }

    [AvaloniaFact]
    public void WithoutRevealAPartialDragOrAFlingSpringsClosedAndAFullSwipeStillCommits()
    {
        var command = new Recorder();
        var (window, rows) = Stage(row =>
        {
            Swipe.SetCommand(row, command);
            Swipe.SetReveal(row, false);
        });

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);
        Assert.Equal(0, X(rows[0]), 3);

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(24, 0), steps: 2, hold: false);
        Frames.Advance(3000, 20);
        Assert.Equal(0, X(rows[0]), 3);
        Assert.Empty(command.Runs);

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-130, 0));
        Frames.Advance(3000, 20);
        Assert.Equal(new object?[] { Edge.Left }, command.Runs);
    }

    [AvaloniaFact]
    public void AFullSwipeCommitsAndRunsTheCommand()
    {
        var command = new Recorder();
        var (window, rows) = Stage(row => Swipe.SetCommand(row, command));

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-130, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(new object?[] { Edge.Left }, command.Runs);
        Assert.Equal(0, X(rows[0]), 3);
    }

    [AvaloniaFact]
    public void EachSideRunsItsOwnCommandWithTheParameter()
    {
        var (leading, trailing, fallback) = (new Recorder(), new Recorder(), new Recorder());
        var (window, rows) = Stage(row =>
        {
            Swipe.SetLeadingCommand(row, leading);
            Swipe.SetTrailingCommand(row, trailing);
            Swipe.SetCommand(row, fallback);
            Swipe.SetCommandParameter(row, "item");
        });

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(130, 0));
        Frames.Advance(3000, 20);
        new Touch(window).Drag(Frames, Center(rows[1], window), new Vector(-130, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(new object?[] { "item" }, leading.Runs);
        Assert.Equal(new object?[] { "item" }, trailing.Runs);
        Assert.Empty(fallback.Runs);
    }

    [AvaloniaFact]
    public void ASideWithoutItsOwnCommandFallsBackToCommandWithTheEdge()
    {
        var (leading, fallback) = (new Recorder(), new Recorder());
        var (window, rows) = Stage(row =>
        {
            Swipe.SetLeadingCommand(row, leading);
            Swipe.SetCommand(row, fallback);
            Swipe.SetCommandParameter(row, "item");
        });

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-130, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(new object?[] { Edge.Left }, fallback.Runs);
        Assert.Empty(leading.Runs);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASideWhoseCommandCannotExecuteSpringsBackInsteadOfCommitting(bool dismiss)
    {
        var trailing = new Recorder();
        var (window, rows) = Stage(row =>
        {
            Swipe.SetTrailingCommand(row, trailing);
            Swipe.SetDismiss(row, dismiss);
        });
        var touch = new Touch(window);
        var from = Center(rows[0], window);

        touch.Press(1, from);
        Frames.Advance(20);
        touch.Move(1, from + new Vector(-12, 0));
        touch.Move(1, from + new Vector(-130, 0));
        Assert.Equal(-130, X(rows[0]), 3);
        trailing.CanRun = false;
        touch.Up(1, from + new Vector(-130, 0));
        Frames.Advance(3000, 20);

        Assert.Empty(trailing.Runs);
        Assert.Equal(-Open, X(rows[0]), 3);
        Assert.True(rows[0].IsVisible);

        from = Center(rows[1], window);
        touch.Press(1, from);
        Frames.Advance(20);
        touch.Move(1, from + new Vector(-12, 0));
        touch.Move(1, from + new Vector(-130, 0));
        Assert.Equal(-Open - 70 * .35, X(rows[1]), 3);
        touch.Up(1, from + new Vector(-130, 0));
        Frames.Advance(3000, 20);

        Assert.Empty(trailing.Runs);
        Assert.True(rows[1].IsVisible);
    }

    [AvaloniaFact]
    public void ADismissWithNoCommandStillSlidesTheRowOutAndHidesIt()
    {
        var (window, rows) = Stage(row => Swipe.SetDismiss(row, true));

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-130, 0));
        Frames.Advance(3000, 20);

        Assert.False(rows[0].IsVisible);
    }

    [AvaloniaFact]
    public void ASideWithNoCommandStopsAtItsActionsWidth()
    {
        var (window, rows) = Stage(row => Swipe.SetLeadingCommand(row, new Recorder()));
        var touch = new Touch(window);
        var from = Center(rows[0], window);

        touch.Press(1, from);
        Frames.Advance(20);
        touch.Move(1, from + new Vector(-12, 0));
        touch.Move(1, from + new Vector(-130, 0));
        Assert.Equal(-Open - 70 * .35, X(rows[0]), 3);
        touch.Move(1, from + new Vector(130, 0));
        Assert.Equal(130, X(rows[0]), 3);
        touch.Up(1, from + new Vector(130, 0));
    }

    [AvaloniaTheory]
    [InlineData(-9, 3)]
    [InlineData(-30, -16)]
    public void ATouchWithinItsSlopOrNotClearlyHorizontalNeverOpens(double dx, double dy)
    {
        var (window, rows) = Stage();

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(dx, dy));
        Frames.Advance(3000, 20);

        Assert.Equal(0, X(rows[0]), 3);
    }

    [AvaloniaFact]
    public void AVerticalDragScrollsTheParentAndNeverOpens()
    {
        var rows = Enumerable.Range(0, 10).Select(_ => SwipeRow()).ToArray();
        var scroller = new ScrollViewer { Content = Stack(rows) };
        var window = ShowWindow(scroller);
        var touch = new Touch(window);

        touch.Down(1, new Point(100, 100));
        foreach (var (x, y) in new[] { (101, 98), (104, 70), (104, 40), (104, 10) })
        {
            Frames.Advance(20);
            touch.Move(1, new Point(x, y));
        }
        touch.Up(1, new Point(104, 10));
        Frames.Advance(1000, 20);

        Assert.True(scroller.Offset.Y > 0);
        Assert.All(rows, row => Assert.Equal(0, X(row), 3));
    }

    [AvaloniaFact]
    public void ASecondRowOpeningClosesTheFirst()
    {
        var (window, rows) = Stage();
        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);

        new Touch(window).Drag(Frames, Center(rows[1], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(0, X(rows[0]), 3);
        Assert.Equal(-Open, X(rows[1]), 3);
    }

    [AvaloniaTheory]
    [InlineData("escape")]
    [InlineData("tap outside")]
    [InlineData("tap the row")]
    public void EscapeOrATapClosesTheOpenRow(string how)
    {
        var (window, rows) = Stage();
        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);

        switch (how)
        {
            case "escape":
                rows[2].RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = rows[2] });
                break;
            case "tap outside":
                Press(window, new Point(100, 160));
                break;
            default:
                Press(window, new Point(60, 20));
                break;
        }
        Frames.Advance(3000, 20);

        Assert.Equal(0, X(rows[0]), 3);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATapThatClosesTheOpenRowClicksNothingInItAndTheNextOneDoes(bool touch)
    {
        var clicks = 0;
        var (window, rows) = Stage(row =>
        {
            var button = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            button.Click += (_, _) => clicks++;
            row.Child = button;
        });
        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);

        Tap();
        Assert.Equal(0, clicks);
        Frames.Advance(3000, 20);
        Assert.Equal(0, X(rows[0]), 3);

        Tap();
        Assert.Equal(1, clicks);

        void Tap()
        {
            var at = new Point(60, 20);
            if (!touch)
            {
                Press(window, at);
                return;
            }
            var finger = new Touch(window);
            finger.Press(1, at);
            finger.Up(1, at);
        }
    }

    [AvaloniaFact]
    public void ALongPressContextRequestDuringOrJustAfterATouchLeavesTheRowClosed()
    {
        var (window, rows) = Stage();
        var touch = new Touch(window);
        var at = Center(rows[0], window);

        touch.Down(1, at);
        var during = new ContextRequestedEventArgs();
        rows[0].RaiseEvent(during);
        touch.Up(1, at);
        rows[0].RaiseEvent(new ContextRequestedEventArgs());
        Frames.Advance(3000, 20);

        Assert.False(during.Handled);
        Assert.Equal(0, X(rows[0]), 3);
    }

    [AvaloniaFact]
    public void APressAnotherGestureCapturesIsLostAndTheNextSwipeOpens()
    {
        var (window, rows) = Stage();
        var touch = new Touch(window);
        var at = Center(rows[0], window);
        var pointer = touch.Press(1, at);
        pointer.Capture(window);
        touch.Move(1, at - new Point(40, 0));
        touch.Up(1, at - new Point(40, 0));
        Assert.Equal(0, X(rows[0]), 3);

        new Touch(window).Drag(Frames, at, new Vector(-40, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(-Open, X(rows[0]), 3);
    }

    [AvaloniaFact]
    public void AContestedDraggableInsideARowWinsTheMoveBothGatesPassOnAndTheRowStaysClosed()
    {
        var (touch, from, row, draggable, _) = RowWithDraggable(new() { Y = new() { Enabled = false } });

        touch.Drag(Frames, from, new Vector(-42, 0), steps: 7);
        Frames.Advance(3000, 20);

        Assert.Equal(-30, draggable.X);
        Assert.Equal(0, X(row), 3);
    }

    [AvaloniaFact]
    public void ASwipeWinsBeforeTheTouchHoldOfADraggableInsideTheRow()
    {
        var (touch, from, row, draggable, log) = RowWithDraggable(new() { TouchHold = 350 });

        touch.Press(1, from);
        Frames.Advance(20);
        touch.Move(1, from + new Vector(-40, 0));
        Frames.Advance(500, 20);
        touch.Up(1, from + new Vector(-40, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(-Open, X(row), 3);
        Assert.Empty(log);
        Assert.Equal(0, draggable.X);
    }

    [AvaloniaTheory]
    [InlineData(PointerType.Mouse)]
    [InlineData(PointerType.Touch)]
    public void ASwipeLeavesAPressADraggableInsideTheRowGrabbed(PointerType type)
    {
        var (touch, from, row, draggable, log) = RowWithDraggable(new());

        touch.Drag(Frames, from, new Vector(-40, 0), type: type);
        Frames.Advance(3000, 20);

        Assert.Equal(-40, draggable.X, 3);
        Assert.Equal(0, X(row), 3);
        Assert.Equal(["grab", "drag", "release"], log.Distinct());
        Assert.Single(log, entry => entry == "release");
    }

    [AvaloniaFact]
    public void ASwipeLeavesAPressAZoomedInTransformableInsideTheRowTook()
    {
        var (window, rows) = Stage();
        var photo = new Border { Width = 40, Background = Brushes.Blue };
        rows[0].Child = photo;
        Tick();
        var transformable = photo.CreateTransformable(new() { PanBounds = PanBounds.Free }).ZoomTo(2, animate: false);
        var from = Center(photo, window);

        new Touch(window).Drag(Frames, from, new Vector(-40, 0));
        Frames.Advance(3000, 20);

        Assert.True(transformable.X < -30);
        Assert.Equal(0, X(rows[0]), 3);
    }

    [AvaloniaFact]
    public void OnceTheDraggableLetsGoTheNextPressSwipesTheRow()
    {
        var (_, from, row, draggable, _) = RowWithDraggable(new());

        // The headless mouse is one pointer for every press, so a grab still on record would refuse the swipe.
        var window = (Window)TopLevel.GetTopLevel(row)!;
        window.MouseDown(from, MouseButton.Left);
        Frames.Advance(20);
        window.MouseMove(from + new Point(0, 20));
        Frames.Advance(20);
        window.MouseUp(from + new Point(0, 20), MouseButton.Left);
        Frames.Advance(3000, 20);
        var elsewhere = from - new Point(60, 0);
        window.MouseDown(elsewhere, MouseButton.Left);
        window.MouseMove(elsewhere - new Point(40, 0));
        window.MouseUp(elsewhere - new Point(40, 0), MouseButton.Left);
        Frames.Advance(3000, 20);

        Assert.True(draggable.Y > 0);
        Assert.Equal(-Open, X(row), 3);
    }

    [AvaloniaTheory]
    [InlineData(PointerType.Mouse, -6, true)]
    [InlineData(PointerType.Pen, -6, false)]
    [InlineData(PointerType.Pen, -40, true)]
    public void APenSwipesWithTouchsSlop(PointerType type, double dx, bool opens)
    {
        var (window, rows) = Stage(row => Swipe.SetTrailing(row, new Button { Width = 4 }));
        var at = Center(rows[0], window);

        if (type == PointerType.Mouse)
        {
            window.MouseDown(at, MouseButton.Left);
            window.MouseMove(at + new Point(dx, 0));
            window.MouseUp(at + new Point(dx, 0), MouseButton.Left);
        }
        else
        {
            var pen = new Touch(window);
            pen.Press(1, at, type);
            pen.Move(1, at + new Point(dx, 0));
            pen.Up(1, at + new Point(dx, 0));
        }
        Frames.Advance(3000, 20);

        Assert.Equal(opens, X(rows[0]) < 0);
    }

    [AvaloniaFact]
    public void AContextRequestOpensTheTrailingThenTheLeadingActionsAndTheyRun()
    {
        var command = new Recorder();
        var (window, rows) = Stage();
        var action = (Button)Swipe.GetTrailing(rows[0])!;
        action.Command = command;

        rows[0].RaiseEvent(new ContextRequestedEventArgs());
        Assert.True(action.IsFocused);
        Frames.Advance(3000, 20);
        Assert.Equal(-Open, X(rows[0]), 3);

        Press(window, Center(action, window));
        Assert.Single(command.Runs);

        rows[0].RaiseEvent(new ContextRequestedEventArgs());
        Frames.Advance(3000, 20);
        Assert.Equal(Open, X(rows[0]), 3);

        rows[0].RaiseEvent(new ContextRequestedEventArgs());
        Frames.Advance(3000, 20);
        Assert.Equal(0, X(rows[0]), 3);
    }

    [AvaloniaFact]
    public void UnderReducedMotionAReleaseLandsAndADismissCommitsAtOnce()
    {
        var command = new Recorder();
        var (window, rows) = Stage(row =>
        {
            Swipe.SetCommand(row, command);
            Swipe.SetDismiss(row, true);
        });
        Presto.Defaults.ReducedMotion = true;

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Assert.Equal(-Open, X(rows[0]), 3);

        new Touch(window).Drag(Frames, Center(rows[1], window), new Vector(130, 0));
        Assert.Equal(new object?[] { Edge.Right }, command.Runs);
        Assert.False(rows[1].IsVisible);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADismissRunsItsCommandHoweverShortItsSlide(bool reduceAll)
    {
        var command = new Recorder();
        var (window, rows) = Stage(row =>
        {
            Swipe.SetCommand(row, command);
            Swipe.SetDismiss(row, true);
        });
        Presto.Defaults.ReduceAll = reduceAll;
        if (!reduceAll)
            Recipes.Tokens = MotionTokens.Standard with { Short = 0 };
        try
        {
            new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(130, 0));
            Frames.Advance(1000, 20);

            Assert.Equal(new object?[] { Edge.Right }, command.Runs);
            Assert.False(rows[0].IsVisible);
        }
        finally
        {
            Recipes.Tokens = MotionTokens.Standard;
        }
    }

    [AvaloniaFact]
    public void ClearingTheActionsUnderAPressLeavesItToTheScroller()
    {
        var (window, rows) = Stage(row => row.Child = new Border { Background = Brushes.Blue });
        var touch = new Touch(window);
        var from = Center(rows[0], window);

        var pointer = touch.Press(1, from);
        Swipe.SetLeading(rows[0], null);
        Swipe.SetTrailing(rows[0], null);
        var moved = touch.Move(1, from + new Vector(-40, 0));

        Assert.Same(rows[0].Child, pointer.Captured);
        Assert.False(Touch.GestureRecognitionSkipped(moved));
        touch.Up(1, from + new Vector(-40, 0));
    }

    [AvaloniaFact]
    public void ClearingTheActionsAsADraggableInsideTheRowWinsLeavesTheRowAlone()
    {
        Border row = null!;
        (var touch, var from, row, var draggable, _) = RowWithDraggable(new()
        {
            Y = new() { Enabled = false },
            OnGrab = _ =>
            {
                Swipe.SetLeading(row, null);
                Swipe.SetTrailing(row, null);
            },
        });

        touch.Drag(Frames, from, new Vector(-42, 0), steps: 7);
        Frames.Advance(3000, 20);

        Assert.Equal(-30, draggable.X);
        Assert.Equal(0, X(row), 3);
        Assert.Same(row.Child, Assert.Single(row.GetVisualChildren()));
    }

    [AvaloniaFact]
    public void ClearingEveryActionStopsTheSwipeDropsTheLayersAndRevertsX()
    {
        var (window, rows) = Stage();
        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);
        Assert.NotEmpty(rows[0].GetVisualChildren());

        Swipe.SetLeading(rows[0], null);
        Swipe.SetTrailing(rows[0], null);

        Assert.Empty(rows[0].GetVisualChildren());
        Assert.Equal(0, X(rows[0]), 3);
        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);
        Assert.Equal(0, X(rows[0]), 3);
    }

    [AvaloniaFact]
    public void SettingTheActionsInDesignModeDoesNothing()
    {
        var isDesignMode = typeof(Design).GetProperty(nameof(Design.IsDesignMode))!;
        var row = new Border { Height = 40, Background = Brushes.Red };
        var window = ShowWindow(Stack([row]));
        isDesignMode.SetValue(null, true);
        try
        {
            Swipe.SetTrailing(row, new Button { Width = Open });
        }
        finally
        {
            isDesignMode.SetValue(null, false);
        }

        new Touch(window).Drag(Frames, Center(row, window), new Vector(-40, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(0, X(row), 3);
        Assert.Empty(row.GetVisualChildren());
    }

    [AvaloniaTheory]
    [InlineData("draggable")]
    [InlineData("transformable")]
    public void MakingAGestureDrivenElementSwipeableThrows(string owner)
    {
        var row = new Border { Height = 40, Background = Brushes.Red };
        ShowWindow(Stack([row]));
        if (owner == "draggable")
            PrestoAvalonia.CreateDraggable(row);
        else
            PrestoAvalonia.CreateTransformable(row);

        Assert.Throws<InvalidOperationException>(() => Swipe.SetTrailing(row, new Button { Width = Open }));
    }

    [AvaloniaFact]
    public void TheActionsAreHostedInsideTheRowOnFirstUseAndAfterAReTemplate()
    {
        var action = new Button { Width = Open };
        var row = new ContentControl { Height = 40, Template = Plain(Brushes.Red) };
        Swipe.SetTrailing(row, action);
        var window = ShowWindow(new StackPanel { Children = { row } });
        Assert.Null(action.GetVisualParent());

        row.RaiseEvent(new ContextRequestedEventArgs());
        var layer = (Control)action.GetVisualParent()!;
        Assert.Same(row, layer.GetVisualParent());
        Assert.Same(row, layer.Parent);
        Frames.Advance(3000, 20);

        row.Template = Plain(Brushes.Blue);
        Tick();
        Assert.Null(layer.GetVisualParent());
        row.RaiseEvent(new ContextRequestedEventArgs());
        Frames.Advance(3000, 20);
        row.RaiseEvent(new ContextRequestedEventArgs());
        Frames.Advance(3000, 20);
        Tick();

        Assert.Same(row, layer.GetVisualParent());
        Assert.Same(row, layer.Parent);
        Assert.Equal(200 - Open, action.TranslatePoint(default, window)!.Value.X, 3);
    }

    [AvaloniaTheory]
    [InlineData("actions", -100, -74)]
    [InlineData("command", -100, -100)]
    [InlineData("command", -250, -217.5)]
    [InlineData("trailing only", 40, 14)]
    [InlineData("dismiss without actions", 40, 40)]
    [InlineData("dismiss without actions", -40, -40)]
    public void ADragRubberBandsPastItsRange(string setup, double dx, double expected)
    {
        var command = new Recorder();
        var (window, rows) = Stage(row =>
        {
            if (setup == "command")
                Swipe.SetCommand(row, command);
            if (setup == "trailing only")
                Swipe.SetLeading(row, null);
            if (setup != "dismiss without actions")
                return;
            Swipe.SetDismiss(row, true);
            Swipe.SetLeading(row, null);
            Swipe.SetTrailing(row, null);
        });
        var touch = new Touch(window);
        var from = Center(rows[0], window);

        touch.Press(1, from);
        Frames.Advance(20);
        touch.Move(1, from + new Vector(Math.Sign(dx) * 12, 0));
        touch.Move(1, from + new Vector(dx, 0));

        Assert.Equal(expected, X(rows[0]), 6);
        touch.Up(1, from + new Vector(dx, 0));
    }

    [AvaloniaFact]
    public void AReleasePastTheOpenWidthLandsOnIt()
    {
        var (window, rows) = Stage();

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-100, 0));
        Assert.True(X(rows[0]) < -Open);
        Frames.Advance(3000, 20);

        Assert.Equal(-Open, X(rows[0]), 3);
    }

    [AvaloniaFact]
    public void LosingTheCaptureMidDragSettlesAsAReleaseDoes()
    {
        var (window, rows) = Stage();
        var touch = new Touch(window);
        var from = Center(rows[0], window);
        var pointer = touch.Press(1, from);
        Frames.Advance(20);
        touch.Move(1, from + new Vector(-12, 0));
        for (var i = 0; i < 4; i++)
        {
            Frames.Advance(20);
            touch.Move(1, from + new Vector(-40, 0));
        }
        Assert.Same(rows[0], pointer.Captured);

        pointer.Capture(null);
        Frames.Advance(3000, 20);

        Assert.Equal(-Open, X(rows[0]), 3);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheReleaseIsHandledOnlyAfterADrag(bool drags)
    {
        var (window, rows) = Stage();
        var touch = new Touch(window);
        var from = Center(rows[0], window);
        var to = from + new Vector(drags ? -40 : 0, 0);

        touch.Press(1, from);
        Frames.Advance(20);
        touch.Move(1, to);

        Assert.Equal(drags, touch.Up(1, to).Handled);
    }

    [AvaloniaTheory]
    [InlineData("context menu")]
    [InlineData("context flyout")]
    [InlineData("no actions")]
    public void AContextRequestIsLeftAloneWithItsOwnMenuOrNoActions(string how)
    {
        var (_, rows) = Stage(row =>
        {
            if (how == "context menu")
            {
                row.ContextMenu = new ContextMenu();
            }
            else if (how == "context flyout")
            {
                row.ContextFlyout = new MenuFlyout();
            }
            else
            {
                Swipe.SetDismiss(row, true);
                Swipe.SetLeading(row, null);
                Swipe.SetTrailing(row, null);
            }
        });
        var request = new ContextRequestedEventArgs();

        rows[0].RaiseEvent(request);
        Frames.Advance(3000, 20);

        if (how == "no actions")
            Assert.False(request.Handled);
        Assert.Empty(rows[0].GetVisualChildren());
        Assert.Equal(0, X(rows[0]), 3);
    }

    [AvaloniaTheory]
    [InlineData("reattached", 0)]
    [InlineData("data context", 0)]
    [InlineData("shown again", 0)]
    [InlineData("shown by an animation", -Open)]
    public void AttachingRecyclingOrReShowingSnapsClosedAtOnce(string how, double expected)
    {
        var (window, rows) = Stage();
        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);
        var panel = (Panel)rows[0].Parent!;

        switch (how)
        {
            case "reattached":
                panel.Children.Remove(rows[0]);
                panel.Children.Insert(0, rows[0]);
                break;
            case "data context":
                rows[0].DataContext = "recycled";
                break;
            case "shown again":
                rows[0].IsVisible = false;
                rows[0].IsVisible = true;
                break;
            default:
                rows[0].IsVisible = false;
                rows[0].SetValue(Visual.IsVisibleProperty, true, BindingPriority.Animation);
                break;
        }

        Assert.Equal(expected, X(rows[0]), 3);
        Assert.Equal(expected != 0, ((Button)Swipe.GetTrailing(rows[0])!).IsEffectivelyVisible);
    }

    /// <summary>The panel keeps the container that last had focus, as a tapped row has, instead of recycling it.</summary>
    [AvaloniaTheory]
    [InlineData(false, "dragged")]
    [InlineData(false, "coasting")]
    [InlineData(false, "open")]
    [InlineData(true, "dragged")]
    [InlineData(true, "coasting")]
    [InlineData(true, "open")]
    public void AVirtualizedRowScrolledOutOfSightWhileDraggedCoastingOrOpenIsClosedWhateverItShowsNext(bool recycled, string state)
    {
        var stage = SwipeList();
        var row = stage.List.ContainerFromIndex(1)!;
        var touch = new Touch(stage.Window);
        var pointer = touch.Press(1, new Point(100, 60));
        touch.Move(1, new Point(88, 60));
        touch.Move(1, new Point(60, 60));
        if (state != "dragged")
            touch.Up(1, new Point(60, 60));
        if (state == "open")
            Frames.Advance(3000, 20);
        Assert.NotEqual(0, X(row));
        stage.List.ContainerFromIndex(recycled ? 4 : 1)!.Focus();

        var reused = false;
        for (var y = 80; y <= 400; y += 80)
        {
            ScrollTo(stage, y);
            AssertClosed(stage);
            reused |= !Equals(row.DataContext, 1);
        }
        Assert.Equal(recycled, reused);
        Assert.NotSame(row, pointer.Captured);
        Run(60);
        AssertClosed(stage);
        ScrollTo(stage, 0);
        AssertClosed(stage);
        Run(60);
        AssertClosed(stage);
        var escape = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = stage.Window };
        stage.Window.RaiseEvent(escape);
        Assert.False(escape.Handled);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ADismissedRowScrolledOutOfSightMidSlideRunsItsCommandOnceForTheSwipedItem(bool recycled, bool onContent)
    {
        VirtualListStage stage = null!;
        var command = new Recorder(item => stage.Items.Remove((int)item!));
        stage = !onContent ? SwipeList(command) : ContentSwipeList(row =>
        {
            row.Bind(Swipe.CommandParameterProperty, new Binding());
            Swipe.SetTrailingCommand(row, command);
            Swipe.SetDismiss(row, true);
        });
        new Touch(stage.Window).Drag(Frames, Center(stage.List.ContainerFromIndex(1)!, stage.Window), new Vector(-130, 0));
        Run(2);
        if (recycled)
            stage.List.ContainerFromIndex(4)!.Focus();

        stage.Scroller.Offset = new Vector(0, 80);
        stage.Window.UpdateLayout();
        // The panel is not measuring when the command changes the list.
        Assert.Empty(command.Runs);
        Run(60);
        Assert.Equal([1], command.Runs);
        AssertClosed(stage);
        ScrollTo(stage, 0);
        Run(60);

        Assert.Equal([1], command.Runs);
        AssertClosed(stage);
        Assert.Equal([0, 2, 3, 4, 5], Shown(stage));
    }

    [AvaloniaTheory]
    [InlineData("grab")]
    [InlineData("tap")]
    public void GrabbingOrTappingADismissedRowMidSlideKeepsItAndRunsNoCommand(string how)
    {
        var command = new Recorder();
        var (window, rows) = Stage(row =>
        {
            Swipe.SetTrailingCommand(row, command);
            Swipe.SetDismiss(row, true);
        });
        var touch = new Touch(window);
        touch.Drag(Frames, Center(rows[0], window), new Vector(-130, 0));
        Run(2);
        var slid = X(rows[0]);
        Assert.InRange(slid, -190, -131);

        var at = new Point(5, 20);
        touch.Press(1, at);
        if (how == "grab")
        {
            touch.Move(1, at + new Vector(12, 0));
            touch.Move(1, at += new Vector(-20 - slid, 0));
            Assert.Equal(-20, X(rows[0]), 3);
        }
        touch.Up(1, at);
        Run(60);

        Assert.Empty(command.Runs);
        Assert.True(rows[0].IsVisible);
        Assert.Equal(0, X(rows[0]), 3);
    }

    [AvaloniaTheory]
    [InlineData("remove")]
    [InlineData("scroll")]
    public void ADismissCommandThatRecyclesItsRowRunsOnceAndLeavesTheNextItemVisible(string how)
    {
        VirtualListStage stage = null!;
        var command = new Recorder(item =>
        {
            stage.List.ContainerFromIndex(4)!.Focus();
            if (how == "remove")
                stage.Items.Remove((int)item!);
            else
                stage.Scroller.Offset = new Vector(0, 80);
            stage.Window.UpdateLayout();
        });
        stage = SwipeList(command);
        var row = stage.List.ContainerFromIndex(1)!;

        new Touch(stage.Window).Drag(Frames, Center(row, stage.Window), new Vector(-130, 0));
        Run(60);

        Assert.Equal([1], command.Runs);
        Assert.NotEqual(1, row.DataContext);
        AssertClosed(stage);
        Assert.Equal(how == "remove" ? [0, 2, 3, 4, 5] : [2, 3, 4, 5, 6], Shown(stage));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ADismissedRowOfAVirtualizedListLeavesOneGhostWhereTheSwipeLeftItWhileTheRowsBelowEaseUp(AnimationThread thread)
    {
        VirtualListStage stage = null!;
        var remove = new Recorder(_ => stage.Items.RemoveAt(1));
        stage = ContentSwipeList(row =>
        {
            Swipe.SetTrailingCommand(row, remove);
            Swipe.SetDismiss(row, true);
            Presence.SetExit(row, Presto.Build().Opacity(to: 0).Duration(200).Ease("linear"));
        }, thread);
        Animate.SetItemLayout(stage.List, Presto.Build().Duration(200).Ease("linear"));
        Tick();
        var below = stage.List.ContainerFromIndex(2)!;

        new Touch(stage.Window).Drag(Frames, Center(stage.List.ContainerFromIndex(1)!, stage.Window), new Vector(-130, 0));
        for (var i = 0; i < 60 && remove.Runs.Count == 0; i++)
            Run(1);
        Run(2);

        var ghost = Assert.Single(GhostImages(stage.Window));
        Assert.Equal(new Point(-200, 40), ghost.TranslatePoint(default, stage.Window));
        ExitOf(ghost, thread);
        Assert.True(LayoutTransition.Live(below) is { Completed: false });
        Assert.InRange(LayoutTransition.MeasureDrawn(below)!.Value.Y, 41, 79);

        Run(60);
        Assert.Empty(GhostImages(stage.Window));
        Assert.Equal([0, 2, 3, 4, 5], Shown(stage));
        Assert.All(stage.List.GetRealizedContainers(), container =>
        {
            Assert.Equal(SlotOf(container), LayoutTransition.MeasureDrawn(container));
            AssertNothingLeft(Content(container));
        });
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ASwipeBegunWhileTheRowsStillArriveFollowsThePointerAndBothComeToRest(AnimationThread thread)
    {
        var stage = ContentSwipeList(
            row => Presence.SetArrive(row, Presto.Build().Y(from: 30).Opacity(from: 0).Duration(300).Ease("linear").Delay(Presto.Stagger(60))), thread);
        Run(12);
        var row = Content(stage.List.ContainerFromIndex(1)!);
        Assert.InRange(OpacityOf(row), .1, .9);
        var touch = new Touch(stage.Window);
        var from = new Point(100, 70);

        touch.Press(1, from);
        Run(1);
        touch.Move(1, from + new Vector(-12, 0));
        foreach (var dx in new[] { -20, -35, -50 })
        {
            Run(1);
            touch.Move(1, from + new Vector(dx, 0));
            Assert.Equal(dx, X(row), 3);
            Assert.InRange(OpacityOf(row), .1, .99);
        }
        touch.Up(1, from + new Vector(-50, 0));
        Run(120);

        Assert.Equal(-Open, X(row), 3);
        Assert.Equal(new Rect(0, 40, 140, 40), Extent(stage.Window, Colors.Red));
        stage.Window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = stage.Window });
        Run(60);
        AssertClosed(stage);
        Assert.All(stage.List.GetRealizedContainers(), container => Assert.Equal((1, 0), (OpacityOf(Content(container)), MirrorOf(Content(container)).Y)));
    }

    [AvaloniaFact]
    public void AResizedRowRePlacesItsActions()
    {
        var (window, rows) = Stage();
        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);
        var action = (Button)Swipe.GetTrailing(rows[0])!;

        rows[0].HorizontalAlignment = HorizontalAlignment.Left;
        rows[0].Width = 150;
        Tick();

        Assert.Equal(150 - Open, action.TranslatePoint(default, window)!.Value.X, 3);
    }

    [AvaloniaFact]
    public void DetachingAnOpenRowReleasesTopLevelHandlersAndAReleasedTrackerCannotWinTheArena()
    {
        var panel = new StackPanel();
        var window = ShowWindow(panel);

        var detached = OpenAndDetachRow(panel);
        var escape = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = window };
        window.RaiseEvent(escape);
        Assert.False(escape.Handled);
        Press(window, new Point(100, 160));

        Frames.Advance(16);
        Tick();
        FlushAndCollect(window);

        Assert.False(detached.IsAlive, "a detached open swipe row stayed rooted by TopLevel handlers or s_open");

        var row = SwipeRow();
        panel.Children.Add(row);
        Tick();
        var touch = new Touch(window);
        var from = Center(row, window);

        touch.Press(1, from);
        Frames.Advance(20);
        Swipe.SetLeading(row, null);
        Swipe.SetTrailing(row, null);
        touch.Move(1, from + new Vector(-40, 0));
        touch.Up(1, from + new Vector(-40, 0));
        Frames.Advance(3000, 20);

        Assert.Equal(0, X(row), 3);
        Assert.Empty(row.GetVisualChildren());
        var afterReleaseEscape = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = window };
        window.RaiseEvent(afterReleaseEscape);
        Assert.False(afterReleaseEscape.Handled);
        GC.KeepAlive(window);
        GC.KeepAlive(panel);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference OpenAndDetachRow(StackPanel panel)
    {
        var row = SwipeRow();
        panel.Children.Add(row);
        Tick();
        row.RaiseEvent(new ContextRequestedEventArgs());
        Frames.Advance(3000, 20);
        Assert.Equal(-Open, X(row), 3);
        panel.Children.Remove(row);
        Tick();
        return new WeakReference(row);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheActionsAreInTheAutomationTreeOnlyWhileTheRowIsOpen(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var (window, rows) = Stage();
        var (leading, trailing) = ((Button)Swipe.GetLeading(rows[0])!, (Button)Swipe.GetTrailing(rows[0])!);
        AssertExposed(null);

        rows[0].RaiseEvent(new ContextRequestedEventArgs());
        Frames.Advance(3000, 20);
        AssertExposed(trailing);

        rows[0].RaiseEvent(new ContextRequestedEventArgs());
        Frames.Advance(3000, 20);
        AssertExposed(leading);

        rows[0].RaiseEvent(new ContextRequestedEventArgs());
        Assert.True(leading.IsEffectivelyVisible);
        AssertExposed(null);
        Frames.Advance(3000, 20);
        AssertExposed(null);

        new Touch(window).Drag(Frames, Center(rows[0], window), new Vector(-40, 0));
        Frames.Advance(3000, 20);
        AssertExposed(trailing);

        void AssertExposed(Button? shown) =>
            Assert.Equal((leading == shown, trailing == shown), (AutomationTree.Exposes(window, leading), AutomationTree.Exposes(window, trailing)));
    }

    /// <summary>A virtualized list of 40-high rows whose containers swipe to a trailing action and, given <paramref name="dismiss"/>, dismiss through it with their item.</summary>
    private static VirtualListStage SwipeList(ICommand? dismiss = null)
    {
        var stage = VirtualListStage.Show(_ => 40);
        stage.List.Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(Swipe.TrailingProperty, s_action),
                new Setter(Swipe.TrailingCommandProperty, dismiss),
                new Setter(Swipe.CommandParameterProperty, new Binding()),
                new Setter(Swipe.DismissProperty, dismiss is not null),
            },
        });
        Tick();
        return stage;
    }

    /// <summary>A virtualized list whose rows' content swipes to a trailing action, the row of item 1 red and the others blue.</summary>
    private static VirtualListStage ContentSwipeList(Action<Border> decorate, AnimationThread thread = AnimationThread.UIThread)
    {
        var stage = VirtualListStage.Show(_ => 40, new FuncDataTemplate<int>((item, _) =>
        {
            var row = new Border { Height = 40, Background = item == 1 ? Brushes.Red : Brushes.Blue, [PrestoAvalonia.ThreadProperty] = thread };
            Swipe.SetTrailing(row, s_action);
            decorate(row);
            return row;
        }));
        Tick();
        return stage;
    }

    private static Control Content(Control container) => ((ListBoxItem)container).Presenter!.Child!;

    private static void ScrollTo(VirtualListStage stage, double y)
    {
        stage.Scroller.Offset = new Vector(0, y);
        Tick();
    }

    private static IEnumerable<object?> Shown(VirtualListStage stage) =>
        stage.List.GetRealizedContainers().Where(container => container.IsEffectivelyVisible).OrderBy(container => container.Bounds.Y).Select(container => container.DataContext);

    private static void AssertClosed(VirtualListStage stage) => Assert.All(stage.List.GetRealizedContainers(), container =>
    {
        Assert.Equal(0, X(container));
        Assert.Equal(0, X(Content(container)));
        Assert.DoesNotContain(container.GetVisualDescendants(), visual => visual is Button { IsEffectivelyVisible: true });
    });

    private static FuncControlTemplate Plain(IBrush background) => new((_, _) => new Border { Background = background });

    private static Border SwipeRow()
    {
        var row = new Border { Height = 40, Background = Brushes.Red };
        Swipe.SetLeading(row, new Button { Width = Open });
        Swipe.SetTrailing(row, new Button { Width = Open });
        return row;
    }

    private static (Window Window, Border[] Rows) Stage(Action<Border>? decorate = null)
    {
        var rows = Enumerable.Range(0, 3).Select(_ => SwipeRow()).ToArray();
        foreach (var row in rows)
            decorate?.Invoke(row);
        return (ShowWindow(Stack(rows)), rows);
    }

    /// <summary>The first of ten rows in a vertical scroller, holding a draggable knob that logs what it raises.</summary>
    private static (Touch Touch, Point From, Border Row, Draggable Draggable, List<string> Log) RowWithDraggable(DraggableParams parameters)
    {
        var rows = Enumerable.Range(0, 10).Select(_ => SwipeRow()).ToArray();
        var knob = new Border { Width = 40, Background = Brushes.Blue };
        rows[0].Child = knob;
        var window = ShowWindow(new ScrollViewer { Content = Stack(rows) });
        var log = new List<string>();
        var draggable = PrestoAvalonia.CreateDraggable(knob, parameters with
        {
            OnGrab = drag =>
            {
                log.Add("grab");
                parameters.OnGrab?.Invoke(drag);
            },
            OnDrag = _ => log.Add("drag"),
            OnRelease = _ => log.Add("release"),
        });
        return (new Touch(window), Center(knob, window), rows[0], draggable, log);
    }

    private static StackPanel Stack(Border[] rows)
    {
        var panel = new StackPanel();
        panel.Children.AddRange(rows);
        return panel;
    }

    private static Window ShowWindow(Control content)
    {
        var window = new Window { Content = content, Background = Brushes.White, Width = 200, Height = 200 };
        window.Show();
        Tick();
        return window;
    }

    private sealed class Recorder(Action<object?>? execute = null) : ICommand
    {
        public List<object?> Runs { get; } = [];

        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanRun { get; set; } = true;

        public bool CanExecute(object? parameter) => CanRun;

        public void Execute(object? parameter)
        {
            Runs.Add(parameter);
            execute?.Invoke(parameter);
        }
    }
}
