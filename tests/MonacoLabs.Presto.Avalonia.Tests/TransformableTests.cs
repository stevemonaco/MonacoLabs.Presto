using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Draggables;
using MonacoLabs.Presto.Gestures;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers the pointer core of <c>PrestoAvalonia.CreateTransformable</c>, driven by synthetic touch in a headless window.</summary>
public sealed class TransformableTests : BridgeTestBase
{
    private static readonly TransformableParams s_free = new() { PanBounds = PanBounds.Free };

    // A 200x200 target filling its parent, so parent and window coordinates coincide.
    private static (Window Window, Panel Parent, Border Target) Scene()
    {
        var target = new Border { Background = Brushes.Red };
        var parent = new Panel { Children = { target } };
        return (Show(parent), parent, target);
    }

    [AvaloniaFact]
    public void SpreadingTwoFingersDoublesTheScaleAndKeepsTheirMidpointFixed()
    {
        var (window, parent, target) = Scene();
        int grabs = 0, updates = 0;
        var transformable = target.CreateTransformable(s_free with { OnGrab = _ => grabs++, OnUpdate = _ => updates++ });
        var touch = new Touch(window);

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(1, new Point(20, 60));
        touch.Move(2, new Point(100, 60));

        Assert.Equal(2, transformable.Scale, 3);
        Assert.Equal(40, transformable.X, 3);
        Assert.Equal(40, transformable.Y, 3);
        var p = target.TranslatePoint(new Point(60, 60), parent)!.Value;
        Assert.Equal(60, p.X, 3);
        Assert.Equal(60, p.Y, 3);
        Assert.True(transformable.IsManipulating);
        Assert.Equal(1, grabs);
        Assert.Equal(2, updates);
    }

    [AvaloniaFact]
    public void MovingBothFingersTogetherPans()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free);
        var touch = new Touch(window);

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(1, new Point(70, 80));
        touch.Move(2, new Point(110, 80));

        Assert.Equal(1, transformable.Scale, 3);
        Assert.Equal(30, transformable.X, 3);
        Assert.Equal(20, transformable.Y, 3);
    }

    [AvaloniaTheory]
    [InlineData(true, 45)]
    [InlineData(false, 0)]
    public void TurningTwoFingersRotatesOnlyWhenRotateIsOn(bool rotate, double expected)
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free with { Rotate = rotate });
        var touch = new Touch(window);
        var arm = 40 / Math.Sqrt(2);

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(2, new Point(40 + arm, 60 + arm));

        Assert.Equal(expected, transformable.Rotation, 3);
        Assert.Equal(1, transformable.Scale, 3);
    }

    [AvaloniaFact]
    public void AThirdFingerChangesNothing()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free);
        var touch = new Touch(window);

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));

        Assert.False(touch.Down(3, new Point(150, 150)).Handled);
        Assert.False(touch.Move(3, new Point(190, 190)).Handled);
        touch.Up(3, new Point(190, 190));

        Assert.Equal(1, transformable.Scale, 3);
        Assert.Equal(0, transformable.X, 3);
        Assert.Equal(0, transformable.Y, 3);
        Assert.True(transformable.IsManipulating);
    }

    [AvaloniaFact]
    public void LiftingAFingerHandsOverToAPanAndASecondFingerPinchesFromThere()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free);
        var touch = new Touch(window);

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(2, new Point(120, 60));
        var (x, y, scale) = (transformable.X, transformable.Y, transformable.Scale);

        touch.Up(2, new Point(120, 60));
        Assert.Equal((x, y, scale), (transformable.X, transformable.Y, transformable.Scale));
        Assert.True(transformable.IsManipulating);

        touch.Move(1, new Point(50, 65));
        Assert.Equal(x + 10, transformable.X, 3);
        Assert.Equal(y + 5, transformable.Y, 3);
        Assert.Equal(scale, transformable.Scale, 3);

        (x, y) = (transformable.X, transformable.Y);
        touch.Down(3, new Point(130, 65));
        Assert.Equal((x, y, scale), (transformable.X, transformable.Y, transformable.Scale));

        touch.Move(3, new Point(170, 65));
        Assert.Equal(scale * 1.5, transformable.Scale, 3);
    }

    // Spreads (40,60)-(80,60) to (20,60)-(100,60): twice the scale about a last focal point of (60,60).
    private static void PinchPastMaxScale(Touch touch)
    {
        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(1, new Point(20, 60));
        touch.Move(2, new Point(100, 60));
        touch.Up(1, new Point(20, 60));
        touch.Up(2, new Point(100, 60));
    }

    // Zooms to 2 about the center of the 200x200 target, where Contain allows X in [-100, 100].
    private static void ZoomToTwo(Touch touch)
    {
        touch.Down(1, new Point(80, 100));
        touch.Down(2, new Point(120, 100));
        touch.Move(1, new Point(60, 100));
        touch.Move(2, new Point(140, 100));
        touch.Up(1, new Point(60, 100));
        touch.Up(2, new Point(140, 100));
    }

    [AvaloniaFact]
    public void BeyondMaxScaleTheReleaseSpringsBackAboutTheLastFocalPoint()
    {
        var (window, parent, target) = Scene();
        var transformable = target.CreateTransformable(s_free with { MaxScale = 1.5 });
        var touch = new Touch(window);
        var focal = new Point(60, 60);

        PinchPastMaxScale(touch);
        Assert.Equal(1.5 * Math.Pow(2 / 1.5, 0.35), transformable.Scale, 3);
        var content = parent.TranslatePoint(focal, target)!.Value;

        Frames.Advance(1000, 20);

        Assert.Equal(1.5, transformable.Scale, 3);
        var p = target.TranslatePoint(content, parent)!.Value;
        Assert.Equal(focal.X, p.X, 3);
        Assert.Equal(focal.Y, p.Y, 3);
    }

    [AvaloniaFact]
    public void UnderContainThePanClampsAndAFlickCoastsIntoTheEdgeAndSettlesOnIt()
    {
        var (window, _, target) = Scene();
        var peak = double.MinValue;
        Transformable? transformable = null;
        transformable = target.CreateTransformable(new TransformableParams { OnUpdate = _ => peak = Math.Max(peak, transformable!.X) });
        var touch = new Touch(window);
        ZoomToTwo(touch);
        Frames.Advance(100, 20);
        Assert.Equal(0, transformable.X, 3);

        touch.Down(1, new Point(100, 100));
        for (var x = 125; x <= 175; x += 25)
        {
            touch.Move(1, new Point(x, 100));
            Frames.Advance(20);
        }
        touch.Up(1, new Point(175, 100));
        Frames.Advance(3000, 20);

        Assert.True(peak > 100);
        Assert.Equal(100, transformable.X, 3);
        Assert.Equal(0, transformable.Y, 3);

        touch.Down(1, new Point(100, 100));
        touch.Move(1, new Point(150, 100));
        Assert.Equal(100 + 50 * 0.35, transformable.X, 3);
        touch.Up(1, new Point(150, 100));
        Frames.Advance(3000, 20);
        Assert.Equal(100, transformable.X, 3);
    }

    [AvaloniaFact]
    public void ARotationSnapLandsOnAMultiple()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free with { Rotate = true, RotationSnap = 90 });
        var touch = new Touch(window);
        var turned = new Point(40 + 40 * Math.Cos(Math.PI / 3), 60 + 40 * Math.Sin(Math.PI / 3));

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(2, turned);
        Assert.Equal(60, transformable.Rotation, 3);
        touch.Up(1, new Point(40, 60));
        touch.Up(2, turned);
        Frames.Advance(3000, 20);

        Assert.Equal(90, transformable.Rotation, 3);
    }

    [AvaloniaFact]
    public void ACustomSettleDurationIsHonored()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free with { MaxScale = 1.5, Settle = new AnimationBuilder().Duration(300) });
        var touch = new Touch(window);

        PinchPastMaxScale(touch);
        Frames.Advance(200, 20);
        Assert.True(transformable.Scale > 1.5);

        Frames.Advance(120, 20);
        Assert.Equal(1.5, transformable.Scale, 3);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheReleaseLandsOnItsClampedTargetAtOnce()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(new TransformableParams { MaxScale = 1.5 });
        var touch = new Touch(window);
        Presto.Defaults.ReducedMotion = true;

        PinchPastMaxScale(touch);
        Assert.Equal(1.5, transformable.Scale, 3);

        touch.Down(1, new Point(100, 100));
        touch.Move(1, new Point(150, 100));
        Frames.Advance(20);
        touch.Move(1, new Point(200, 100));
        Assert.True(transformable.X > 50);
        touch.Up(1, new Point(200, 100));

        Assert.Equal(50, transformable.X, 3);
        Frames.Advance(20);
        Assert.Equal(50, transformable.X, 3);
    }

    [AvaloniaFact]
    public void OnReleaseAndOnSettleFireOncePerGesture()
    {
        var (window, _, target) = Scene();
        var log = new List<string>();
        target.CreateTransformable(s_free with
        {
            MaxScale = 1.5,
            OnRelease = _ => log.Add("release"),
            OnSettle = _ => log.Add("settle"),
        });
        var touch = new Touch(window);

        PinchPastMaxScale(touch);
        Assert.Equal(["release"], log);
        Frames.Advance(1000, 20);
        Assert.Equal(["release", "settle"], log);

        PinchPastMaxScale(touch);
        Frames.Advance(1000, 20);
        Assert.Equal(["release", "settle", "release", "settle"], log);
    }

    [AvaloniaFact]
    public void ATouchDuringAReleaseStopsItAndGrabsFromWhereItIs()
    {
        var (window, _, target) = Scene();
        var settles = 0;
        var transformable = target.CreateTransformable(s_free with { MaxScale = 1.5, OnSettle = _ => settles++ });
        var touch = new Touch(window);

        PinchPastMaxScale(touch);
        Frames.Advance(100, 20);
        var (x, scale) = (transformable.X, transformable.Scale);

        Assert.True(touch.Down(1, new Point(100, 100)).Handled);
        Frames.Advance(1000, 20);

        Assert.Equal((x, scale), (transformable.X, transformable.Scale));
        Assert.Equal(0, settles);
    }

    [AvaloniaFact]
    public void AtRestAOneFingerDragIsLeftToAncestors()
    {
        var (window, parent, target) = Scene();
        var transformable = target.CreateTransformable();
        var touch = new Touch(window);
        var parentMoves = 0;
        parent.PointerMoved += (_, _) => parentMoves++;

        var down = touch.Down(1, new Point(100, 100));
        var move = touch.Move(1, new Point(130, 100));

        Assert.False(down.Handled);
        Assert.False(move.Handled);
        Assert.Null(down.Pointer.Captured);
        Assert.Equal(1, parentMoves);
        Assert.Equal(0, transformable.X);
        Assert.False(transformable.IsManipulating);
    }

    [AvaloniaFact]
    public void OnceZoomedInAOneFingerDragPansRatherThanSwipingAnEnclosingCarousel()
    {
        var target = new Border { Background = Brushes.Red };
        var carousel = new Carousel { IsSwipeEnabled = true, ItemsSource = new Control[] { new Panel { Children = { target } }, new Border() } };
        var window = Show(carousel);
        var transformable = target.CreateTransformable(s_free).ZoomTo(2, animate: false);
        var touch = new Touch(window);

        touch.Down(1, new Point(100, 100));
        for (var x = 90; x >= 40; x -= 10)
            touch.Move(1, new Point(x, 100));

        Assert.Equal(-60, transformable.X, 3);
        Assert.True(transformable.IsManipulating);
        Assert.False(carousel.IsSwiping);
        touch.Up(1, new Point(40, 100));
        Assert.Equal(0, carousel.SelectedIndex);
    }

    [AvaloniaFact]
    public void AMouseDragPansOnceZoomedIn()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable();
        var touch = new Touch(window);
        ZoomToTwo(touch);
        Assert.Equal(2, transformable.Scale, 3);
        Assert.False(transformable.IsManipulating);

        window.MouseDown(new Point(100, 100), MouseButton.Left);
        window.MouseMove(new Point(130, 110));
        window.MouseUp(new Point(130, 110), MouseButton.Left);

        Assert.Equal(30, transformable.X, 3);
        Assert.Equal(10, transformable.Y, 3);
    }

    private static void DoubleClick(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    [AvaloniaFact]
    public void ADoubleTapZoomsToDoubleTapScaleAboutTheTapAndTogglesBack()
    {
        var (window, parent, target) = Scene();
        var transformable = target.CreateTransformable();
        var tap = new Point(60, 80);
        var content = parent.TranslatePoint(tap, target)!.Value;

        DoubleClick(window, tap);
        Frames.Advance(1000, 20);

        Assert.Equal(2.5, transformable.Scale, 3);
        var p = target.TranslatePoint(content, parent)!.Value;
        Assert.Equal(tap.X, p.X, 3);
        Assert.Equal(tap.Y, p.Y, 3);

        DoubleClick(window, tap);
        Frames.Advance(1000, 20);

        Assert.Equal((0, 0, 1), (transformable.X, transformable.Y, transformable.Scale));
    }

    [AvaloniaFact]
    public void ControlWheelZoomsAboutTheCursorAtOnce()
    {
        var (window, parent, target) = Scene();
        var transformable = target.CreateTransformable();
        var cursor = new Point(60, 80);
        var content = parent.TranslatePoint(cursor, target)!.Value;

        window.MouseWheel(cursor, new Vector(0, 1), RawInputModifiers.Control);

        Assert.Equal(1.15, transformable.Scale, 3);
        var p = target.TranslatePoint(content, parent)!.Value;
        Assert.Equal(cursor.X, p.X, 3);
        Assert.Equal(cursor.Y, p.Y, 3);
    }

    [AvaloniaFact]
    public void WithZoomOffTheWheelAndADoubleTapLeaveTheScale()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(new TransformableParams { Zoom = false });
        var wheels = 0;
        window.AddHandler(InputElement.PointerWheelChangedEvent, (_, _) => wheels++, handledEventsToo: false);

        window.MouseWheel(new Point(60, 80), new Vector(0, 1), RawInputModifiers.Control);
        DoubleClick(window, new Point(60, 80));
        Frames.Advance(1000, 20);

        Assert.Equal(1, transformable.Scale);
        Assert.Equal(1, wheels);
    }

    [AvaloniaTheory]
    [InlineData(WheelZoom.WithControl, 1, true)]
    [InlineData(WheelZoom.Always, 1 / 1.15, false)]
    public void APlainWheelZoomsOnlyUnderAlwaysAndOtherwiseScrollsTheAncestor(WheelZoom mode, double scale, bool scrolls)
    {
        var target = new Border { Background = Brushes.Red, Height = 200 };
        var scroller = new ScrollViewer { Content = new StackPanel { Children = { target, new Border { Height = 400 } } } };
        var window = Show(scroller);
        var transformable = target.CreateTransformable(new TransformableParams { WheelZoom = mode, MinScale = 0.5 });

        window.MouseWheel(new Point(100, 100), new Vector(0, -1));

        Assert.Equal(scale, transformable.Scale, 3);
        Assert.Equal(scrolls, scroller.Offset.Y > 0);
    }

    [AvaloniaTheory]
    [InlineData(WheelZoom.WithControl)]
    [InlineData(WheelZoom.Always)]
    public void AHorizontalOnlyWheelUnderAZoomingModeIsLeftToTheAncestor(WheelZoom mode)
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(new TransformableParams { WheelZoom = mode });
        var wheels = 0;
        window.AddHandler(InputElement.PointerWheelChangedEvent, (_, _) => wheels++, handledEventsToo: false);

        window.MouseWheel(new Point(60, 80), new Vector(1, 0), RawInputModifiers.Control);
        Assert.Equal((1, 1), (transformable.Scale, wheels));

        window.MouseWheel(new Point(60, 80), new Vector(1, 1), RawInputModifiers.Control);
        Assert.Equal((1.15, 1), (Math.Round(transformable.Scale, 3), wheels));
    }

    [AvaloniaFact]
    public void ZoomPanAndRotateToClampAndPlayThroughSettle()
    {
        var (_, _, target) = Scene();
        var transformable = target.CreateTransformable(new TransformableParams { Rotate = true, Settle = new AnimationBuilder().Duration(300) });

        transformable.ZoomTo(10);
        Frames.Advance(150, 20);
        Assert.InRange(transformable.Scale, 1.01, 3.99);
        Frames.Advance(200, 20);
        Assert.Equal((0, 0, 4), (transformable.X, transformable.Y, transformable.Scale));

        transformable.PanTo(1000, -1000);
        Assert.Equal(0, transformable.X);
        Frames.Advance(350, 20);
        Assert.Equal((300, -300), (transformable.X, transformable.Y));

        transformable.RotateTo(90);
        Frames.Advance(350, 20);
        Assert.Equal((300, 300, 90), (transformable.X, transformable.Y, transformable.Rotation));
    }

    [AvaloniaFact]
    public void UnanimatedMovesApplyAtOnceAndResetRestoresIdentity()
    {
        var (_, _, target) = Scene();
        var updates = 0;
        var transformable = target.CreateTransformable(new TransformableParams { Rotate = true, OnUpdate = _ => updates++ });

        transformable.ZoomTo(2, new Point(0, 0), animate: false);
        Assert.Equal((100, 100, 2), (transformable.X, transformable.Y, transformable.Scale));
        transformable.RotateTo(45, animate: false);
        Assert.Equal(45, transformable.Rotation);
        transformable.ZoomTo(0.1, animate: false);
        Assert.Equal(1, transformable.Scale);
        Assert.Equal(3, updates);

        transformable.Reset(animate: false);
        Assert.Equal((0, 0, 1, 0), (transformable.X, transformable.Y, transformable.Scale, transformable.Rotation));
    }

    [AvaloniaFact]
    public void ADraggableAndATransformableCannotShareATargetUntilOneIsReverted()
    {
        var (_, _, target) = Scene();

        var draggable = PrestoAvalonia.CreateDraggable(target);
        var error = Assert.Throws<InvalidOperationException>(() => target.CreateTransformable());
        Assert.Contains(nameof(Draggable), error.Message);
        Assert.Contains(nameof(Transformable), error.Message);

        draggable.Revert();
        var transformable = target.CreateTransformable();
        error = Assert.Throws<InvalidOperationException>(() => PrestoAvalonia.CreateDraggable(target));
        Assert.Contains(nameof(Draggable), error.Message);
        Assert.Contains(nameof(Transformable), error.Message);

        transformable.Revert();
        PrestoAvalonia.CreateDraggable(target);
    }

    [AvaloniaFact]
    public void ASecondGestureOfTheSameTypeCannotShareATargetUntilTheFirstIsReverted()
    {
        var (_, _, target) = Scene();

        var draggable = PrestoAvalonia.CreateDraggable(target);
        var error = Assert.Throws<InvalidOperationException>(() => PrestoAvalonia.CreateDraggable(target));
        Assert.Contains(nameof(Draggable), error.Message);

        draggable.Revert();
        var transformable = target.CreateTransformable();
        Assert.Throws<InvalidOperationException>(() => target.CreateTransformable());

        transformable.Revert();
        target.CreateTransformable();
    }

    [AvaloniaTheory]
    [InlineData(0, 4)]
    [InlineData(-1, 4)]
    [InlineData(double.NaN, 4)]
    [InlineData(2, 1)]
    [InlineData(1, double.NaN)]
    public void ScaleLimitsThatAreNotPositiveOrAreReversedThrow(double min, double max)
    {
        var (_, _, target) = Scene();

        Assert.Throws<ArgumentOutOfRangeException>(() => target.CreateTransformable(new() { MinScale = min, MaxScale = max }));

        PrestoAvalonia.CreateDraggable(target);
    }

    // Drags pointer 1 from `from` by `step` per 20 ms frame, then lets go mid-motion so the release carries a throw.
    private void Flick(Touch touch, Point from, Vector step, int steps = 3)
    {
        touch.Down(1, from);
        for (var i = 1; i <= steps; i++)
        {
            Frames.Advance(20);
            touch.Move(1, from + step * i);
        }
        touch.Up(1, from + step * steps);
    }

    private static (double X, double Y, double Scale, double Rotation) State(Transformable transformable) =>
        (transformable.X, transformable.Y, transformable.Scale, transformable.Rotation);

    [AvaloniaFact]
    public void RevertingTheScopeItWasCreatedInRevertsIt()
    {
        var (_, parent, target) = Scene();
        var scope = Presto.CreateScope();
        var transformable = scope.Execute(_ => target.CreateTransformable(s_free));
        transformable.ZoomTo(2, animate: false);
        Assert.Equal(-100, target.TranslatePoint(default, parent)!.Value.X, 3);

        scope.Revert();

        Assert.Equal(new Point(0, 0), target.TranslatePoint(default, parent));
        PrestoAvalonia.CreateDraggable(target);
    }

    [AvaloniaFact]
    public void ItKeepsTheEngineThatWasCurrentAtCreation()
    {
        var (window, _, target) = Scene();
        var frames = new ManualFrameSource();
        var engine = new Engine(frames) { Precision = 0 };
        Transformable transformable;
        using (engine.MakeCurrent())
            transformable = target.CreateTransformable(s_free with { PanAtRest = true });
        var touch = new Touch(window);

        touch.Down(1, new Point(100, 100));
        for (var i = 1; i <= 3; i++)
        {
            frames.Advance(20);
            touch.Move(1, new Point(100 + 10.4 * i, 100));
        }
        Assert.Equal(31, transformable.X);
        Assert.Equal(31.2, transformable.Animate.Get("X"), 3);
        Assert.InRange(transformable.Velocity, .45, .6);
        touch.Up(1, new Point(131.2, 100));
        Frames.Advance(500, 20);
        Assert.Equal(31.2, transformable.Animate.Get("X"), 3);
        frames.Advance(3000, 20);
        var coasted = transformable.Animate.Get("X");
        Assert.True(coasted > 35, $"coasted to {coasted}");

        engine.Defaults.ReducedMotion = true;
        transformable.PanTo(0, 0, animate: false);
        touch.Down(1, new Point(195, 100));
        for (var i = 1; i <= 3; i++)
        {
            frames.Advance(20);
            touch.Move(1, new Point(195 - 10 * i, 100));
        }
        touch.Up(1, new Point(165, 100));
        frames.Advance(500, 20);
        Assert.Equal(-30, transformable.Animate.Get("X"), 3);
    }

    [AvaloniaFact]
    public void WithPanOffTheFingersDoNotPanButAZoomStillKeepsItsFocalPointFixed()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free with { Pan = false });
        var touch = new Touch(window);

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(1, new Point(20, 60));
        touch.Move(2, new Point(100, 60));

        Assert.Equal(2, transformable.Scale, 3);
        Assert.Equal(140 / 3d, transformable.X, 3);
        Assert.Equal(40, transformable.Y, 3);

        var (still, _, stillTarget) = Scene();
        var panless = stillTarget.CreateTransformable(s_free with { Pan = false, Zoom = false });
        var fingers = new Touch(still);
        fingers.Down(1, new Point(40, 60));
        fingers.Down(2, new Point(80, 60));
        fingers.Move(1, new Point(70, 80));
        fingers.Move(2, new Point(110, 80));

        Assert.True(panless.IsManipulating);
        Assert.Equal((0, 0, 1), (panless.X, panless.Y, panless.Scale));
    }

    [AvaloniaFact]
    public void AGrabOnARubberBandedStatePicksUpWithoutAJump()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free with { MaxScale = 1.5 });
        var touch = new Touch(window);
        PinchPastMaxScale(touch);
        Frames.Advance(20);
        var (x, y, scale) = (transformable.X, transformable.Y, transformable.Scale);
        Assert.True(scale > 1.5);

        touch.Down(1, new Point(100, 100));
        touch.Move(1, new Point(101, 100));

        Assert.Equal(scale, transformable.Scale, 3);
        Assert.Equal(x + 1, transformable.X, 3);
        Assert.Equal(y, transformable.Y, 3);

        var (contained, _, containedTarget) = Scene();
        var edge = containedTarget.CreateTransformable();
        var fingers = new Touch(contained);
        ZoomToTwo(fingers);
        Frames.Advance(100, 20);
        fingers.Down(1, new Point(100, 100));
        fingers.Move(1, new Point(250, 100));
        fingers.Up(1, new Point(250, 100));
        var banded = edge.X;
        Assert.True(banded > 100);

        fingers.Down(1, new Point(100, 100));
        fingers.Move(1, new Point(110, 100));

        Assert.Equal(banded + 10 * 0.35, edge.X, 3);
    }

    [AvaloniaFact]
    public void ItsReadingsAreRoundedToTheEnginePrecisionAndVelocityIsInUnitsPerMillisecond()
    {
        Presto.Engine.Precision = 1;
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free with { Rotate = true, PanAtRest = true });

        transformable.ZoomTo(1.23456, new Point(0, 0), animate: false).RotateTo(12.3456, new Point(0, 0), animate: false);

        foreach (var (name, reported) in new[] { ("X", transformable.X), ("Y", transformable.Y), ("Scale", transformable.Scale), ("Rotate", transformable.Rotation) })
        {
            var raw = transformable.Animate.Get(name);
            Assert.NotEqual(raw, reported);
            Assert.Equal(Math.Round(raw, 1), reported);
        }

        var touch = new Touch(window);
        touch.Down(1, new Point(100, 100));
        for (var i = 1; i <= 4; i++)
        {
            Frames.Advance(20);
            touch.Move(1, new Point(100 + 10 * i, 100 + 5 * i));
        }

        Assert.Equal(new Vector(.5, .25).Length, transformable.Velocity, 2);
    }

    [AvaloniaFact]
    public void AReleasedPinchKeepsItsScale()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free);
        var touch = new Touch(window);

        touch.Down(1, new Point(80, 100));
        touch.Down(2, new Point(120, 100));
        for (var i = 1; i <= 4; i++)
        {
            Frames.Advance(20);
            touch.Move(1, new Point(80 - 5 * i, 100));
            touch.Move(2, new Point(120 + 5 * i, 100));
        }
        touch.Up(1, new Point(60, 100));
        touch.Up(2, new Point(140, 100));
        Frames.Advance(1000, 20);

        Assert.Equal(2, transformable.Scale, 3);
    }

    [AvaloniaFact]
    public void WhenTheReleaseLandsAtOnceOnSettleFollowsOnReleaseSynchronouslyUnlessOnReleaseStops()
    {
        Presto.Defaults.ReducedMotion = true;
        var (window, _, target) = Scene();
        var log = new List<string>();
        var stop = false;
        target.CreateTransformable(s_free with
        {
            PanAtRest = true,
            OnRelease = transformable =>
            {
                log.Add("release");
                if (stop)
                    transformable.Stop();
            },
            OnSettle = _ => log.Add("settle"),
        });
        var touch = new Touch(window);

        touch.Down(1, new Point(100, 100));
        touch.Move(1, new Point(130, 100));
        touch.Up(1, new Point(130, 100));
        Assert.Equal(["release", "settle"], log);

        stop = true;
        touch.Down(1, new Point(100, 100));
        touch.Move(1, new Point(130, 100));
        touch.Up(1, new Point(130, 100));
        Frames.Advance(100, 20);

        Assert.Equal(["release", "settle", "release"], log);
    }

    [AvaloniaFact]
    public void WithoutAReleaseInertiaTheReleaseCoastsAsADefaultInertia()
    {
        double Coast(Inertia? inertia)
        {
            var (window, _, target) = Scene();
            var transformable = target.CreateTransformable(s_free with { PanAtRest = true, ReleaseInertia = inertia });
            Flick(new Touch(window), new Point(50, 100), new Vector(10, 0));
            Frames.Advance(3000, 20);
            return transformable.X;
        }

        var unset = Coast(null);

        Assert.True(unset > 31, $"coasted to {unset}");
        Assert.Equal(Coast(new Inertia()), unset, 3);
    }

    private static void MoveTo(Transformable transformable, string verb) => _ = verb switch
    {
        "ZoomTo" => transformable.ZoomTo(1.5, animate: false),
        "PanTo" => transformable.PanTo(10, 10, animate: false),
        "RotateTo" => transformable.RotateTo(30, animate: false),
        _ => transformable.Reset(animate: false),
    };

    [AvaloniaTheory]
    [InlineData("ZoomTo")]
    [InlineData("PanTo")]
    [InlineData("RotateTo")]
    [InlineData("Reset")]
    public void AProgrammaticMoveStopsTheCoastAndDropsTheGestureWithoutARelease(string verb)
    {
        var (window, _, target) = Scene();
        var releases = 0;
        var transformable = target.CreateTransformable(s_free with { PanAtRest = true, OnRelease = _ => releases++ });
        var touch = new Touch(window);
        Flick(touch, new Point(50, 100), new Vector(10, 0));
        Frames.Advance(40, 20);

        MoveTo(transformable, verb);
        var moved = State(transformable);
        Frames.Advance(1000, 20);
        Assert.Equal(moved, State(transformable));

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(2, new Point(100, 60));
        MoveTo(transformable, verb);
        moved = State(transformable);
        Assert.False(transformable.IsManipulating);

        touch.Move(2, new Point(140, 60));
        touch.Up(1, new Point(40, 60));
        touch.Up(2, new Point(140, 60));
        Assert.Equal(moved, State(transformable));
        Assert.Equal(1, releases);
    }

    [AvaloniaFact]
    public void WithoutAVisualParentProgrammaticMovesAndRefreshDoNothing()
    {
        var (_, parent, target) = Scene();
        var updates = 0;
        var transformable = target.CreateTransformable(s_free with { Rotate = true, OnUpdate = _ => updates++ });
        parent.Children.Remove(target);

        transformable.ZoomTo(2, animate: false).PanTo(10, 10, animate: false).RotateTo(30, animate: false).Refresh();
        transformable.ZoomTo(2).PanTo(10, 10).RotateTo(30);
        Frames.Advance(1000, 20);

        Assert.Equal(0, updates);
        Assert.Equal((0, 0, 1, 0), State(transformable));
    }

    [AvaloniaFact]
    public void StopFreezesTheTransformAndItsSettleButKeepsThePointers()
    {
        var (window, _, target) = Scene();
        var settles = 0;
        var transformable = target.CreateTransformable(s_free with { Settle = new AnimationBuilder().Duration(300), OnSettle = _ => settles++ });

        transformable.ZoomTo(3);
        Frames.Advance(100, 20);
        transformable.Stop();
        var scale = transformable.Scale;
        Frames.Advance(1000, 20);

        Assert.InRange(scale, 1.01, 2.6);
        Assert.Equal(scale, transformable.Scale);
        Assert.Equal(0, settles);

        var touch = new Touch(window);
        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        transformable.Stop();
        touch.Move(2, new Point(100, 60));

        Assert.True(transformable.IsManipulating);
        Assert.Equal(scale * 1.5, transformable.Scale, 3);
    }

    [AvaloniaFact]
    public void RefreshClampsTheScaleAndTheTranslationAtOnceWhenNotSettling()
    {
        var (window, _, target) = Scene();
        var updates = 0;
        var transformable = target.CreateTransformable(s_free with { MaxScale = 1.5, OnUpdate = _ => updates++ });
        var touch = new Touch(window);
        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(1, new Point(20, 60));
        touch.Move(2, new Point(100, 60));
        Assert.True(transformable.Scale > 1.5);
        updates = 0;

        transformable.Refresh();

        Assert.Equal(1.5, transformable.Scale);
        Assert.Equal(1, updates);

        var (_, parent, contained) = Scene();
        var refreshed = contained.CreateTransformable().ZoomTo(2, new Point(0, 0), animate: false);
        Assert.Equal((100, 100), (refreshed.X, refreshed.Y));
        parent.Width = 100;
        parent.UpdateLayout();

        refreshed.Refresh();

        Assert.Equal((50, 100), (refreshed.X, refreshed.Y));
    }

    [AvaloniaFact]
    public void RefreshDuringACoastReAimsItAtTheNewBounds()
    {
        var (window, parent, target) = Scene();
        var transformable = target.CreateTransformable();
        var touch = new Touch(window);
        ZoomToTwo(touch);
        Frames.Advance(100, 20);
        Flick(touch, new Point(100, 100), new Vector(25, 0));
        Frames.Advance(40, 20);
        var x = transformable.X;
        parent.Width = 100;
        parent.UpdateLayout();

        transformable.Refresh();

        Assert.Equal(x, transformable.X);
        Frames.Advance(3000, 20);
        Assert.Equal(50, transformable.X, 3);
    }

    [AvaloniaFact]
    public void DisableDropsTheGestureAndStopsListeningUntilEnabled()
    {
        var (window, _, target) = Scene();
        int grabs = 0, releases = 0;
        var transformable = target.CreateTransformable(s_free with { OnGrab = _ => grabs++, OnRelease = _ => releases++ });
        var touch = new Touch(window);
        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(2, new Point(100, 60));
        var scale = transformable.Scale;

        transformable.Disable();

        Assert.False(transformable.IsManipulating);
        touch.Move(2, new Point(140, 60));
        touch.Up(1, new Point(40, 60));
        touch.Up(2, new Point(140, 60));
        Assert.False(touch.Down(1, new Point(40, 60)).Handled);
        Assert.False(touch.Down(2, new Point(80, 60)).Handled);
        touch.Move(2, new Point(120, 60));
        touch.Up(1, new Point(40, 60));
        touch.Up(2, new Point(120, 60));
        Assert.Equal(scale, transformable.Scale);
        Assert.Equal((1, 0), (grabs, releases));

        transformable.Enable().Enable();
        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(2, new Point(120, 60));

        Assert.Equal(scale * 2, transformable.Scale, 3);
        Assert.Equal(2, grabs);
    }

    [AvaloniaFact]
    public void WithoutRotateSetTurningTwoFingersDoesNotRotate()
    {
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(new TransformableParams { PanBounds = PanBounds.Free });
        var touch = new Touch(window);
        var arm = 40 / Math.Sqrt(2);

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(2, new Point(40 + arm, 60 + arm));

        Assert.Equal(0, transformable.Rotation);
    }

    [AvaloniaFact]
    public void WithoutRotationSnapAReleasedTurnIsNotSnapped()
    {
        Presto.Defaults.ReducedMotion = true;
        var (window, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free with { Rotate = true });
        var touch = new Touch(window);
        var turned = new Point(40 + 40 * Math.Cos(Math.PI / 3), 60 + 40 * Math.Sin(Math.PI / 3));

        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(2, turned);
        touch.Up(1, new Point(40, 60));
        touch.Up(2, turned);
        Frames.Advance(1000, 20);

        Assert.Equal(60, transformable.Rotation, 3);
    }

    [AvaloniaFact]
    public void UncapturedMousePressAtRestDoesNotLockOutSubsequentPan()
    {
        var target = Box();
        var parent = new Panel { Background = Brushes.Transparent, Children = { target } };
        var window = Show(parent);
        var transformable = target.CreateTransformable(s_free);

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseUp(new Point(150, 150), MouseButton.Left);
        Assert.False(transformable.IsManipulating);

        // Press at a distinct point (> DoubleClickSize away) so Avalonia does not treat it as a double-tap.
        transformable.Animate.Set("Scale", 2, 0);
        window.MouseDown(new Point(10, 10), MouseButton.Left);
        window.MouseMove(new Point(30, 20));
        window.MouseUp(new Point(30, 20), MouseButton.Left);
        Assert.Equal(20, transformable.X, 3);
        Assert.Equal(10, transformable.Y, 3);
    }

    [AvaloniaFact]
    public void UncapturedTouchReleasedOutsideTriggerDoesNotCausePhantomPinch()
    {
        var target = Box();
        var parent = new Panel { Background = Brushes.Transparent, Children = { target } };
        parent.PointerReleased += (_, e) => e.Handled = true;
        var window = Show(parent);
        var transformable = target.CreateTransformable(s_free);
        var touch = new Touch(window);

        Assert.False(touch.Down(1, new Point(25, 25)).Handled);
        touch.Up(1, new Point(150, 150));

        var next = touch.Down(2, new Point(30, 25));
        touch.Move(2, new Point(45, 25));

        Assert.False(next.Handled);
        Assert.False(transformable.IsManipulating);
        Assert.Equal(1, transformable.Scale, 3);
        Assert.Equal(0, transformable.X, 3);
        touch.Up(2, new Point(45, 25));
    }

    [AvaloniaFact]
    public void EnableAfterRevertReclaimsOwnership()
    {
        var (_, _, target) = Scene();
        var transformable = target.CreateTransformable(s_free);
        transformable.Revert();

        var draggable = PrestoAvalonia.CreateDraggable(target);
        var error = Assert.Throws<InvalidOperationException>(() => transformable.Enable());
        Assert.Contains(nameof(Draggable), error.Message);
        Assert.Contains(nameof(Transformable), error.Message);

        draggable.Revert();
        transformable.Enable();
        Assert.Throws<InvalidOperationException>(() => PrestoAvalonia.CreateDraggable(target));

        transformable.Revert();
        PrestoAvalonia.CreateDraggable(target).Revert();
    }

    // A 200x200 viewport over a 1000x1000 board, so a scale of 0.2 shows all of it.
    private static (Window Window, Canvas Board, Transformable Camera) Wall(TransformableParams? parameters = null, RelativePoint? origin = null)
    {
        var board = new Canvas { Background = Brushes.Red, Width = 1000, Height = 1000, RenderTransformOrigin = origin ?? RelativePoint.Center };
        var window = Show(new Canvas { Children = { board } });
        return (window, board, board.CreateTransformable(parameters ?? new() { PanBounds = PanBounds.Free, MinScale = .1 }));
    }

    // Where the target draws `area` of its content, in its parent's space.
    private static Rect Seen(Control target, Rect area) => area.TransformToAABB(target.TransformToVisual((Visual)target.Parent!)!.Value);

    private static void AssertFrames(Control target, Rect area, Rect expected)
    {
        var seen = Seen(target, area);
        Assert.Equal(expected.X, seen.X, 1e-3);
        Assert.Equal(expected.Y, seen.Y, 1e-3);
        Assert.Equal(expected.Width, seen.Width, 1e-3);
        Assert.Equal(expected.Height, seen.Height, 1e-3);
    }

    [AvaloniaTheory]
    [InlineData(0, 0)]
    [InlineData(.5, .5)]
    [InlineData(1, .25)]
    public void AFlightCentersItsAreaWithTheMarginWhateverTheOrigin(double originX, double originY)
    {
        var (_, board, camera) = Wall(origin: new(originX, originY, RelativeUnit.Relative));
        (board[Canvas.LeftProperty], board[Canvas.TopProperty]) = (30, -20);
        ((Control)board.Parent!).UpdateLayout();

        camera.FlyTo(new Rect(600, 300, 100, 50));
        Frames.Advance(5000, 20);
        AssertFrames(board, new Rect(600, 300, 100, 50), new Rect(24, 62, 152, 76));

        camera.FlyTo(new Rect(600, 300, 100, 50), margin: 50);
        Frames.Advance(5000, 20);
        AssertFrames(board, new Rect(600, 300, 100, 50), new Rect(50, 75, 100, 50));
    }

    [AvaloniaFact]
    public void AFlightFramesItsAreaInTheContainer()
    {
        var viewport = new Border { Width = 100, Height = 100 };
        var target = new Border { Background = Brushes.Red, Width = 100, Height = 100 };
        Canvas.SetLeft(viewport, 80);
        Show(new Canvas { Children = { viewport, target } });

        target.CreateTransformable(s_free with { Container = viewport }).FlyTo(new Rect(0, 0, 50, 50), margin: 10);
        Frames.Advance(5000, 20);

        AssertFrames(target, new Rect(0, 0, 50, 50), new Rect(90, 10, 80, 80));
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight, FlowDirection.RightToLeft, 1)]
    [InlineData(FlowDirection.RightToLeft, FlowDirection.LeftToRight, 1)]
    [InlineData(FlowDirection.RightToLeft, FlowDirection.RightToLeft, 1)]
    [InlineData(FlowDirection.LeftToRight, FlowDirection.LeftToRight, 2)]
    public void AFlightFramesItsAreaInAContainerMirroredOrScaledBesideIt(FlowDirection direction, FlowDirection boardDirection, double scale)
    {
        var viewport = new Border
        {
            Width = 100, Height = 100, Margin = new Thickness(20, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            RenderTransform = new ScaleTransform(scale, scale), RenderTransformOrigin = RelativePoint.TopLeft,
        };
        var target = new Border { Background = Brushes.Red, Width = 50, Height = 50 };
        var window = Show(new Panel { Children = { viewport, new Canvas { FlowDirection = boardDirection, Children = { target } } } });
        window.FlowDirection = direction;
        Dispatcher.UIThread.RunJobs();

        target.CreateTransformable(s_free with { Container = viewport }).FitTo(margin: 10);
        Frames.Advance(5000, 20);

        var drawn = WindowRect(viewport, window);
        var framed = WindowRect(target, window);
        Assert.Equal(drawn.Center.X, framed.Center.X, 3);
        Assert.Equal(drawn.Center.Y, framed.Center.Y, 3);
        Assert.Equal(drawn.Width - 20, framed.Width, 3);
    }

    [AvaloniaFact]
    public void AMarginTakesNoMoreThanAQuarterOfTheContainerASide()
    {
        var (_, board, camera) = Wall();

        camera.FlyTo(new Rect(0, 0, 100, 100), margin: 500);
        Frames.Advance(5000, 20);

        AssertFrames(board, new Rect(0, 0, 100, 100), new Rect(50, 50, 100, 100));
    }

    [AvaloniaFact]
    public void AFlightToAControlFramesItsBoxUnderItsOwnAndItsAncestorsTransforms()
    {
        var (_, board, camera) = Wall();
        var card = new Border { Width = 100, Height = 50, RenderTransform = new RotateTransform(90) };
        var cluster = new Canvas { Width = 200, Height = 200, Children = { card }, RenderTransformOrigin = RelativePoint.TopLeft, RenderTransform = new ScaleTransform(2, 2) };
        (cluster[Canvas.LeftProperty], cluster[Canvas.TopProperty]) = (400, 100);
        board.Children.Add(cluster);
        board.UpdateLayout();
        camera.ZoomTo(3, animate: false).RotateTo(30, animate: false);

        camera.FlyTo(card);
        Frames.Advance(5000, 20);

        var box = new Rect(card.Bounds.Size).TransformToAABB(card.TransformToVisual((Visual)board.Parent!)!.Value);
        Assert.Equal(62, box.X, 1e-3);
        Assert.Equal(24, box.Y, 1e-3);
        Assert.Equal(76, box.Width, 1e-3);
        Assert.Equal(152, box.Height, 1e-3);
    }

    [AvaloniaFact]
    public void AFlightWithNothingToFrameDoesNothingAndIsAlreadyComplete()
    {
        var (_, board, camera) = Wall();
        var unmeasured = new Border();
        board.Children.Add(unmeasured);
        camera.PanTo(10, 10, animate: false);
        var before = State(camera);

        Assert.True(camera.FlyTo(new Border { Width = 10, Height = 10 }).Completed);
        Assert.True(camera.FlyTo((Control)board.Parent!).Completed);
        Assert.True(camera.FlyTo(unmeasured).Completed);
        ((Panel)board.Parent!).Children.Remove(board);
        Assert.True(camera.FlyTo(new Rect(0, 0, 100, 100)).Completed);
        Assert.True(camera.FitTo().Completed);
        Frames.Advance(1000, 20);

        Assert.Equal(before, State(camera));
    }

    [AvaloniaFact]
    public void AFlightEndsInsideTheScaleLimitsAndThePanBounds()
    {
        var (_, _, camera) = Wall(new() { MinScale = .5, MaxScale = 2 });

        camera.FlyTo(new Rect(0, 0, 10, 10));
        Frames.Advance(5000, 20);
        Assert.Equal(2, camera.Scale);
        Assert.Equal((500, 500), (camera.X, camera.Y));

        camera.FitTo();
        Frames.Advance(5000, 20);
        Assert.Equal(.5, camera.Scale);
        Assert.Equal((-400, -400), (camera.X, camera.Y));
    }

    [AvaloniaFact]
    public void FitToFramesTheWholeTarget()
    {
        var (_, board, camera) = Wall();

        camera.FitTo(margin: 10);
        Frames.Advance(5000, 20);

        AssertFrames(board, new Rect(0, 0, 1000, 1000), new Rect(10, 10, 180, 180));
    }

    [AvaloniaFact]
    public void ALongFlightPullsBackNoFurtherThanTheScaleAndPanLimitsAndMovesSmoothly()
    {
        var (_, board, camera) = Wall(new() { MinScale = .4, MaxScale = 4 });
        // Both ends are clear of the edges, which the pull-back between them runs into.
        camera.FlyTo(new Rect(100, 60, 50, 50));
        Frames.Advance(8000, 20);
        var flight = camera.FlyTo(new Rect(850, 400, 50, 50));
        flight.Pause();
        var (smallest, sharpest) = (double.MaxValue, 0d);
        var (last, step) = (Seen(board, new Rect(0, 0, 1000, 1000)), default(Vector));

        for (var i = 1; i <= 1000; i++)
        {
            flight.Seek(flight.Duration * i / 1000);
            var seen = Seen(board, new Rect(0, 0, 1000, 1000));
            smallest = Math.Min(smallest, camera.Animate.Get("Scale"));
            Assert.True(seen is { X: <= 1e-6, Y: <= 1e-6 } && seen.Right >= 200 - 1e-6 && seen.Bottom >= 200 - 1e-6, $"{seen} at {i}");
            Vector moved = seen.Position - last.Position;
            sharpest = Math.Max(sharpest, (moved - step).Length);
            (last, step) = (seen, moved);
        }

        Assert.Equal(.4, smallest, 1e-3);
        Assert.True(sharpest < .15, $"the speed jumped by {sharpest}");
    }

    [AvaloniaFact]
    public void AFlightStartsWhereTheViewStandsAndReturnsRotationToZeroTheShortWay()
    {
        var (_, board, camera) = Wall(new() { PanBounds = PanBounds.Free, MinScale = .1, Rotate = true });
        camera.ZoomTo(1.7, animate: false).PanTo(-120, 45, animate: false).RotateTo(330, animate: false);
        var corner = new Rect(0, 0, 0, 0);
        var before = Seen(board, corner).Position;

        var flight = camera.FlyTo(new Rect(600, 300, 100, 50));
        flight.Pause().Seek(.01);
        var after = Seen(board, corner).Position;
        Assert.Equal(before.X, after.X, .01);
        Assert.Equal(before.Y, after.Y, .01);

        flight.Seek(flight.Duration / 2);
        Assert.Equal(-15, camera.Rotation, 3);
        flight.Seek(flight.Duration);
        Assert.Equal(0, camera.Rotation);
        AssertFrames(board, new Rect(600, 300, 100, 50), new Rect(24, 62, 152, 76));
    }

    [AvaloniaFact]
    public void AFlightFromARubberBandedViewStartsWithoutAJump()
    {
        var (window, _, target) = Scene();
        var camera = target.CreateTransformable(new() { MaxScale = 1.5 });
        var touch = new Touch(window);
        touch.Down(1, new Point(40, 60));
        touch.Down(2, new Point(80, 60));
        touch.Move(2, new Point(200, 60));
        touch.Move(1, new Point(100, 60));
        var (x, y, scale) = (camera.X, camera.Y, camera.Scale);
        Assert.True(scale > 1.5 && x > 100 * (scale - 1), $"{x} at {scale}");

        var flight = camera.FlyTo(new Rect(100, 100, 50, 50));
        flight.Pause().Seek(.01);

        Assert.Equal(x, camera.X, .01);
        Assert.Equal(y, camera.Y, .01);
        Assert.Equal(scale, camera.Scale, .001);
        flight.Seek(flight.Duration);
        Assert.Equal((-37.5, -37.5, 1.5), (camera.X, camera.Y, camera.Scale));
    }

    [AvaloniaFact]
    public void AFlightLastsLongerTheFartherItGoes()
    {
        var (_, _, camera) = Wall(new() { PanBounds = PanBounds.Free, MinScale = .1, Rotate = true });
        camera.FlyTo(new Rect(0, 0, 100, 100));
        Frames.Advance(5000, 20);

        Assert.Equal(200, camera.FlyTo(new Rect(1, 0, 100, 100)).Duration);
        var near = camera.FlyTo(new Rect(200, 0, 100, 100)).Duration;
        var far = camera.FlyTo(new Rect(900, 900, 100, 100)).Duration;
        Assert.InRange(near, 400, far * .8);
        camera.RotateTo(180, animate: false);
        Assert.Equal(1000, camera.FlyTo(new Rect(1, 0, 100, 100)).Duration, 300d);
    }

    [AvaloniaFact]
    public void OnlyOnUpdateAndOnSettleRunForAFlight()
    {
        int grabs = 0, updates = 0, releases = 0, settles = 0;
        var (_, _, camera) = Wall(new()
        {
            OnGrab = _ => grabs++, OnUpdate = _ => updates++, OnRelease = _ => releases++, OnSettle = _ => settles++,
        });
        var frames = 0;

        var flight = camera.FlyTo(new Rect(0, 0, 100, 100));
        Assert.Equal(0, updates);
        while (!flight.Completed)
        {
            Assert.Equal(0, settles);
            Frames.Advance(20);
            Assert.Equal(++frames, updates);
        }
        Frames.Advance(1000, 20);

        Assert.Equal((0, frames, 0, 1), (grabs, updates, releases, settles));
        Assert.Equal(0, camera.Velocity);
    }

    [AvaloniaTheory]
    [InlineData("grab")]
    [InlineData("pinch")]
    [InlineData("wheel")]
    [InlineData("magnify")]
    [InlineData("double-tap")]
    [InlineData("ZoomTo")]
    [InlineData("PanTo")]
    [InlineData("RotateTo")]
    [InlineData("Reset")]
    [InlineData("Stop")]
    [InlineData("Disable")]
    [InlineData("Revert")]
    [InlineData("FlyTo")]
    public async Task WhateverTakesOverFromAFlightDoesSoWhereTheViewStands(string how)
    {
        var settles = 0;
        // At scale 1, the least, where a press would otherwise be left alone.
        var (window, board, camera) = Wall(new() { PanBounds = PanBounds.Free, OnSettle = _ => settles++ });
        var flight = camera.FlyTo(new Rect(600, 300, 200, 200));
        var canceled = flight.ThenOrCancel(TestContext.Current.CancellationToken);
        var completed = flight.Then();
        Frames.Advance(300, 20);
        var touch = new Touch(window);
        var stood = State(camera);
        Assert.Equal(1, stood.Scale);

        switch (how)
        {
            case "grab":
                Assert.True(touch.Down(1, new Point(100, 100)).Handled);
                break;
            case "pinch":
                touch.Down(1, new Point(80, 100));
                touch.Down(2, new Point(120, 100));
                break;
            case "wheel":
                window.MouseWheel(new Point(100, 100), new Vector(0, 1), RawInputModifiers.Control);
                break;
            case "magnify":
                using (var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true))
                    board.RaiseEvent(new PointerDeltaEventArgs(InputElement.PointerTouchPadGestureMagnifyEvent, board, pointer, window,
                        new Point(100, 100), 0, PointerPointProperties.None, KeyModifiers.None, new Vector(.1, 0)));
                Assert.Equal(1.1, State(camera).Scale, 6);
                break;
            case "double-tap":
                DoubleClick(window, new Point(100, 100));
                break;
            case "Stop":
                camera.Stop();
                break;
            case "Disable":
                camera.Disable();
                break;
            case "Revert":
                camera.Revert();
                break;
            case "FlyTo":
                _ = camera.FlyTo(new Rect(0, 0, 200, 200));
                break;
            default:
                MoveTo(camera, how);
                break;
        }

        var animated = how is "FlyTo" or "double-tap";
        if (animated || how is "grab" or "pinch" or "Stop" or "Disable")
            Assert.Equal(stood, State(camera));
        var taken = State(camera);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled);
        Frames.Advance(5000, 20);
        Assert.False(completed.IsCompleted);
        Assert.Equal(animated ? 1 : 0, settles);
        if (!animated)
            Assert.Equal(taken, State(camera));
        var landed = State(camera);
        _ = flight.Seek(flight.Duration);
        Assert.Equal(landed, State(camera));
    }

    [AvaloniaFact]
    public void AFlightDropsAGestureWithoutARelease()
    {
        var releases = 0;
        var (window, _, target) = Scene();
        var camera = target.CreateTransformable(s_free with { OnRelease = _ => releases++ });
        var touch = new Touch(window);
        foreach (var fly in new Func<Timer>[] { () => camera.FlyTo(new Rect(50, 50, 50, 50)), () => camera.FitTo() })
        {
            touch.Down(1, new Point(40, 60));
            touch.Down(2, new Point(80, 60));

            fly();

            Assert.False(camera.IsManipulating);
            touch.Up(1, new Point(40, 60));
            touch.Up(2, new Point(80, 60));
            Frames.Advance(5000, 20);
        }
        Assert.Equal(0, releases);
    }

    [AvaloniaFact]
    public async Task AwaitingAFlightReturnsOnceItHasLanded()
    {
        var (_, board, camera) = Wall();
        var landed = camera.FlyTo(new Rect(600, 300, 100, 50)).ThenOrCancel(TestContext.Current.CancellationToken);
        Frames.Advance(100, 20);
        Assert.False(landed.IsCompleted);
        Frames.Advance(5000, 20);

        await landed;

        AssertFrames(board, new Rect(600, 300, 100, 50), new Rect(24, 62, 152, 76));
    }

    [AvaloniaFact]
    public void CancelingAFlightLeavesTheViewWhereItStands()
    {
        var settles = 0;
        var (_, _, camera) = Wall(new() { PanBounds = PanBounds.Free, MinScale = .1, OnSettle = _ => settles++ });
        var flight = camera.FlyTo(new Rect(600, 300, 100, 50));
        Frames.Advance(200, 20);

        flight.Cancel();
        var stood = State(camera);
        Frames.Advance(5000, 20);

        Assert.Equal(stood, State(camera));
        Assert.Equal(0, settles);
    }

    [AvaloniaFact]
    public void RevertingAFlightReturnsToItsStart()
    {
        var (_, _, camera) = Wall();
        camera.PanTo(10, 20, animate: false);
        var flight = camera.FlyTo(new Rect(600, 300, 100, 50));
        Frames.Advance(200, 20);

        flight.Revert();

        Assert.Equal((10, 20, 1, 0), State(camera));
    }

    [AvaloniaFact]
    public void AFlightLandsThoughItsTargetLeftTheTree()
    {
        var (_, board, camera) = Wall();
        var parent = (Panel)board.Parent!;
        var flight = camera.FlyTo(new Rect(600, 300, 100, 50));
        Frames.Advance(200, 20);

        parent.Children.Remove(board);
        Frames.Advance(5000, 20);

        Assert.True(flight.Completed);
        parent.Children.Add(board);
        parent.UpdateLayout();
        AssertFrames(board, new Rect(600, 300, 100, 50), new Rect(24, 62, 152, 76));
    }

    private static readonly Rect[] s_stops = [new(0, 0, 100, 100), new(900, 0, 100, 100), new(900, 900, 50, 50), new(400, 400, 200, 200)];

    private static Timeline Tour(Transformable camera)
    {
        var tour = Presto.CreateTimeline(new() { Autoplay = false });
        for (var i = 1; i < s_stops.Length; i++)
            tour.Sync(camera.FlyTo(s_stops[i], from: s_stops[i - 1]), "+=100").Label($"stop{i}");
        return tour;
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATourOfFlightsBuiltUpFrontShowsTheRightViewWhereverItIsSought(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var settles = 0;
        var (_, board, camera) = Wall(new() { PanBounds = PanBounds.Free, MinScale = .1, OnSettle = _ => settles++ });
        var tour = Tour(camera);
        Assert.Equal((0, 0, 1, 0), State(camera));
        void AssertAt(int stop) => AssertFrames(board, s_stops[stop], new Rect(24, 24, 152, 152));

        tour.Play();
        Frames.Advance(20);
        AssertAt(0);
        Frames.Advance(20000, 20);
        AssertAt(3);
        Assert.Equal(3, settles);
        Assert.Equal(1, board.Opacity);

        foreach (var stop in new[] { 1, 3, 2, 1, 2 })
        {
            tour.Seek(tour.Labels[$"stop{stop}"] + 50);
            AssertAt(stop);
        }
        tour.Seek(0);
        AssertAt(0);

        var middle = tour.Labels["stop2"] + 100 + (tour.Labels["stop3"] - tour.Labels["stop2"] - 100) / 2;
        tour.Seek(middle);
        var there = State(camera);
        tour.Seek(tour.Duration);
        tour.Seek(middle);
        Assert.Equal(there, State(camera));
        tour.Seek(0);
        Assert.Equal(1, board.Opacity);
        tour.Seek(middle);
        Assert.Equal(there, State(camera));
    }

    [AvaloniaFact]
    public void AFlightFromWhereTheViewStandsCanLeadATour()
    {
        var (_, board, camera) = Wall();
        camera.PanTo(-50, -50, animate: false);
        var tour = Presto.CreateTimeline(new()).Sync(camera.FlyTo(s_stops[0])).Sync(camera.FlyTo(s_stops[1], from: s_stops[0]));

        Frames.Advance(20);
        Assert.InRange(camera.X, -80, -20);
        Frames.Advance(10000, 20);

        Assert.True(tour.Completed);
        AssertFrames(board, s_stops[1], new Rect(24, 24, 152, 152));
        tour.Seek(0);
        Assert.Equal((-50, -50, 1), (camera.X, camera.Y, camera.Scale));
    }

    [AvaloniaFact]
    public void AFlightATimelineDrivesWritesNothingOnceTheViewIsTakenOver()
    {
        var (window, _, camera) = Wall();
        var tour = Presto.CreateTimeline(new()).Sync(camera.FlyTo(s_stops[1], from: s_stops[0]));
        Frames.Advance(300, 20);

        new Touch(window).Down(1, new Point(100, 100));
        var stood = State(camera);
        Frames.Advance(10000, 20);
        Assert.True(tour.Completed);
        tour.Seek(100);

        Assert.True(camera.IsManipulating);
        Assert.Equal(stood, State(camera));
    }

    [AvaloniaFact]
    public void AFlightFollowsItsContainerAndRefreshShowsItThereAtOnce()
    {
        var (window, board, camera) = Wall();
        var parent = (Control)board.Parent!;
        var flight = camera.FlyTo(s_stops[1]);
        Frames.Advance(200, 20);
        flight.Pause();
        var before = State(camera);
        parent.Width = 100;
        parent.UpdateLayout();
        Assert.Equal(before, State(camera));

        camera.Refresh();

        Assert.NotEqual(before, State(camera));
        flight.Resume();
        Frames.Advance(10000, 20);
        Assert.True(flight.Completed);
        AssertFrames(board, s_stops[1], new Rect(24, 74, 52, 52));
    }

    [AvaloniaFact]
    public void AFlightKeepsTheEngineOfItsTransformable()
    {
        var (_, _, target) = Scene();
        var frames = new ManualFrameSource();
        var engine = new Engine(frames);
        Transformable camera;
        using (engine.MakeCurrent())
            camera = target.CreateTransformable(s_free);

        var flight = camera.FlyTo(new Rect(0, 0, 50, 50));

        Assert.Same(engine, flight.Engine);
        Frames.Advance(5000, 20);
        Assert.Equal(1, camera.Scale);
        frames.Advance(5000, 20);
        Assert.Equal(3.04, camera.Scale, 3);
    }

    [AvaloniaFact]
    public void UnderReducedMotionAFlightCutsToItsEndAndFadesInOverTheTargetsOwnOpacity()
    {
        Presto.Defaults.ReducedMotion = true;
        var settles = 0;
        var (_, board, camera) = Wall(new() { PanBounds = PanBounds.Free, MinScale = .1, OnSettle = _ => settles++ });
        board.Opacity = .8;

        var flight = camera.FlyTo(s_stops[1]);
        Frames.Advance(20);
        AssertFrames(board, s_stops[1], new Rect(24, 24, 152, 152));
        Assert.InRange(board.Opacity, 0, .3);
        Frames.Advance(80, 20);
        Assert.InRange(board.Opacity, .3, .6);
        Assert.Equal(0, settles);
        Frames.Advance(200, 20);

        Assert.True(flight.Completed);
        Assert.Equal((.8, 1), (board.Opacity, settles));
        Assert.False(board.IsAnimating(Visual.OpacityProperty));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReducedFlightCutShortUncoversTheTargetsOpacity(bool byHandle)
    {
        Presto.Defaults.ReducedMotion = true;
        var (window, board, camera) = Wall();
        board.Opacity = .8;
        var flight = camera.FlyTo(s_stops[1]);
        Frames.Advance(60, 20);
        Assert.InRange(board.Opacity, 0, .5);

        if (byHandle)
            flight.Cancel();
        else
            new Touch(window).Down(1, new Point(100, 100));

        Assert.Equal(.8, board.Opacity);
        Assert.False(board.IsAnimating(Visual.OpacityProperty));
    }

    [AvaloniaFact]
    public void UnderReduceAllAFlightAndATourLandAtOnce()
    {
        Presto.Defaults.ReduceAll = true;
        var settles = 0;
        var (_, board, camera) = Wall(new() { PanBounds = PanBounds.Free, MinScale = .1, OnSettle = _ => settles++ });

        Assert.True(camera.FlyTo(s_stops[1]).Completed);
        AssertFrames(board, s_stops[1], new Rect(24, 24, 152, 152));
        Assert.Equal(1, settles);

        Tour(camera).Play();
        Frames.Advance(200, 20);
        AssertFrames(board, s_stops[3], new Rect(24, 24, 152, 152));
    }

    [AvaloniaFact]
    public void ZoomFollowsEverythingThatChangesTheScale()
    {
        var (window, _, target) = Scene();
        var camera = target.CreateTransformable(s_free with { MaxScale = 1.5 });
        var zoom = camera.Zoom;
        var raised = 0d;
        zoom.Changed += value => raised = value.Value;
        void AssertFollows(double expected)
        {
            Assert.Equal(expected, zoom.Value, 1e-3);
            Assert.Equal(expected, camera.Scale, 1e-3);
            Frames.Advance(20);
            Assert.Equal(zoom.Value, raised);
        }
        Assert.Same(zoom, camera.Zoom);
        Assert.Equal(1, zoom.Value);

        window.MouseWheel(new Point(60, 80), new Vector(0, 1), RawInputModifiers.Control);
        AssertFollows(1.15);
        camera.ZoomTo(1, animate: false);
        AssertFollows(1);

        var touch = new Touch(window);
        PinchPastMaxScale(touch);
        AssertFollows(1.5 * Math.Pow(2 / 1.5, 0.35));
        Frames.Advance(1000, 20);
        AssertFollows(1.5);

        camera.Reset();
        Frames.Advance(200, 20);
        Assert.InRange(zoom.Value, 1.0001, 1.4999);
        Frames.Advance(1000, 20);
        AssertFollows(1);

        camera.FlyTo(new Rect(0, 0, 10, 10));
        Frames.Advance(200, 20);
        Assert.InRange(zoom.Value, 1.0001, 1.4999);
        Frames.Advance(1000, 20);
        AssertFollows(1.5);

        touch.Down(1, new Point(130, 130));
        touch.Down(2, new Point(150, 130));
        touch.Move(2, new Point(170, 130));
        Assert.True(zoom.Value > 1.5);
        camera.Refresh();
        AssertFollows(1.5);

        camera.Revert();
        Assert.Equal(1, zoom.Value);
        Assert.Same(zoom, camera.Zoom);
    }

    [AvaloniaFact]
    public void ZoomCannotBeSet()
    {
        var (_, _, target) = Scene();

        Assert.Throws<InvalidOperationException>(() => target.CreateTransformable().Zoom.Set(2));
    }
}
