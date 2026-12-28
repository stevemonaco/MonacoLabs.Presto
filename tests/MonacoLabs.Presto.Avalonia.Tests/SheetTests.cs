using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Draggables;
using MonacoLabs.Presto.Gestures;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Sheet"/> (Phase 63c): a bottom sheet in a 200x200 window with detents at 0, 100 and 200, dragged by
/// synthetic touch.
/// </summary>
public sealed class SheetTests : CompositorTestBase
{
    [AvaloniaFact]
    public void OpeningShowsTheContentAndPlaysTheEntrancesInside()
    {
        var row = new Border { Height = 20, Background = Brushes.Blue };
        Presence.SetEnter(row, Presto.Build().Opacity(from: 0).Duration(100).Ease("linear"));
        var (_, sheet) = Stage(new StackPanel { Children = { row } });
        Assert.False(row.IsEffectivelyVisible);

        sheet.IsOpen = true;
        Tick();
        Frames.Advance(50);

        Assert.True(row.IsEffectivelyVisible);
        Assert.InRange(row.Opacity, .3, .7);
        Frames.Advance(3000, 20);
        Assert.Equal(1, sheet.DetentIndex);
        Assert.Equal(100, sheet.Position.Value, 1);
    }

    [AvaloniaTheory]
    [InlineData(-30, 1)]
    [InlineData(-70, 2)]
    [InlineData(80, 0)]
    public void ADragReleasedBetweenDetentsSettlesOnTheNearest(double by, int detent)
    {
        var (window, sheet) = Opened();

        new Touch(window).Drag(Frames, new Point(100, 150), new Vector(0, by));
        Frames.Advance(3000, 20);

        Assert.Equal(detent, sheet.DetentIndex);
        Assert.Equal(100 * detent, sheet.Position.Value, 1);
        Assert.Equal(detent > 0, sheet.IsOpen);
    }

    [AvaloniaFact]
    public void AFlingSkipsToTheNextDetent()
    {
        var (window, sheet) = Opened();

        new Touch(window).Drag(Frames, new Point(100, 150), new Vector(0, -16), steps: 2, hold: false);
        Frames.Advance(3000, 20);

        Assert.Equal(2, sheet.DetentIndex);
        Assert.Equal(200, sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void AHardFlingToTheFullDetentBouncesPastItOnceAndBarelySwingsBack()
    {
        var (window, sheet) = Opened();
        var full = sheet.Bounds.Height;

        new Touch(window).Drag(Frames, new Point(100, 150), new Vector(0, -60), steps: 2, hold: false);
        var (peak, swing) = (0d, 0d);
        for (var i = 0; i < 150; i++)
        {
            Frames.Advance(10);
            var position = sheet.Position.Value;
            peak = Math.Max(peak, position);
            if (peak > full)
                swing = Math.Max(swing, full - position);
        }

        Assert.True(peak > full + 1, $"the sheet peaked at {peak}");
        Assert.True(swing < (peak - full) * .02, $"past by {peak - full}, swung back {swing}");
        Assert.Equal(full, sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void ACrosswiseFirstMoveDropsThePressAndTheSheetStays()
    {
        var (window, sheet) = Opened();
        var touch = new Touch(window);

        touch.Press(1, new Point(100, 150));
        Frames.Advance(20);
        touch.Move(1, new Point(110, 148));
        for (var i = 1; i <= 3; i++)
        {
            Frames.Advance(20);
            touch.Move(1, new Point(110, 148 - (20 * i)));
        }
        touch.Up(1, new Point(110, 88));
        Frames.Advance(3000, 20);

        Assert.Equal(1, sheet.DetentIndex);
        Assert.Equal(100, sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void AShorterTimeConstantSettlesSooner()
    {
        var (_, snappy) = Stage(new Border { Background = Brushes.Red });
        var (_, standard) = Stage(new Border { Background = Brushes.Red });
        snappy.TimeConstant = 150;

        snappy.IsOpen = true;
        standard.IsOpen = true;
        Tick();
        Frames.Advance(450, 20);

        Assert.InRange(snappy.Position.Value, 95, 100);
        Assert.InRange(standard.Position.Value, 50, 80);
        Frames.Advance(3000, 20);
        Assert.Equal(100, snappy.Position.Value, 1);
        Assert.Equal(100, standard.Position.Value, 1);
    }

    [AvaloniaFact]
    public void TheDefaultTimeConstantIs350() => Assert.Equal(350, new Sheet().TimeConstant);

    [AvaloniaFact]
    public void TheScrimOpacityTracksThePosition()
    {
        var (window, sheet) = Opened();
        Assert.Equal(.5, Scrim(sheet).Opacity, 3);

        var touch = new Touch(window);
        touch.Down(1, new Point(100, 150));
        for (var i = 1; i <= 5; i++)
        {
            Frames.Advance(20);
            touch.Move(1, new Point(100, 150 - (10 * i)));
        }
        Frames.Advance(20);

        Assert.Equal(150, sheet.Position.Value, 1);
        Assert.Equal(.75, Scrim(sheet).Opacity, 3);
        touch.Up(1, new Point(100, 100));
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(100)]
    public void AnInnerScrollerHandsTheDragOffAtItsTopAndScrollsOtherwise(double offset)
    {
        var scroller = new ScrollViewer { Content = new Border { Height = 1000, Background = Brushes.Blue } };
        var (window, sheet) = Stage(scroller);
        sheet.DetentIndex = 2;
        Frames.Advance(3000, 20);
        scroller.Offset = new Vector(0, offset);
        Tick();

        new Touch(window).Drag(Frames, new Point(100, 60), new Vector(0, 60));
        Frames.Advance(3000, 20);

        if (offset == 0)
        {
            Assert.Equal(1, sheet.DetentIndex);
            Assert.Equal(0, scroller.Offset.Y);
        }
        else
        {
            Assert.Equal(200, sheet.Position.Value, 1);
            Assert.True(scroller.Offset.Y < offset, $"the list stayed at {scroller.Offset.Y}");
        }
    }

    [AvaloniaTheory]
    [InlineData(-40, 0, true)]
    [InlineData(0, -70, false)]
    public void AContestedDraggableInTheContentAndTheSheetEachTakeTheirOwnAxis(double dx, double dy, bool draggableMoves)
    {
        var (window, sheet, scroller, knob) = OpenedOverKnob(new Size(200, 1000));
        var grabs = 0;
        var draggable = PrestoAvalonia.CreateDraggable(knob, new() { Y = new() { Enabled = false }, OnGrab = _ => grabs++ });

        new Touch(window).Drag(Frames, Center(knob, window), new Vector(dx, dy), steps: 14);
        Frames.Advance(3000, 20);

        Assert.Equal(draggableMoves ? 1 : 0, grabs);
        Assert.Equal(draggableMoves, draggable.X < 0);
        Assert.Equal(draggableMoves ? 100 : 200, sheet.Position.Value, 1);
        Assert.Equal(default, scroller.Offset);
    }

    [AvaloniaTheory]
    [InlineData(14, false)]
    [InlineData(5, true)]
    public void OnASharedAxisTheSheetClaimsBeforeAContestedDraggableUnlessTheFirstMovePassesBothSlops(int steps, bool draggableMoves)
    {
        var (window, sheet, _, knob) = OpenedOverKnob(new Size(1000, 200));
        var draggable = PrestoAvalonia.CreateDraggable(knob, new() { X = new() { Enabled = false } });

        new Touch(window).Drag(Frames, Center(knob, window), new Vector(0, -70), steps);
        Frames.Advance(3000, 20);

        Assert.Equal(draggableMoves, draggable.Y < 0);
        Assert.Equal(draggableMoves ? 100 : 200, sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void AnOpenSheetGetsBackAndEscapeBeforeAnEarlierTopLevelHandler()
    {
        var window = new Window { Width = 200, Height = 200 };
        var appSaw = 0;
        window.AddHandler(TopLevel.BackRequestedEvent, (_, e) => appSaw++);
        window.AddHandler(InputElement.KeyDownEvent, (_, e) => appSaw++);
        var sheet = new Sheet { Detents = SheetDetents.Parse("0,0.5"), Content = new Border() };
        window.Content = sheet;
        window.Show();
        sheet.IsOpen = true;

        window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
        Assert.False(sheet.IsOpen);
        sheet.IsOpen = true;
        window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = window });
        Assert.False(sheet.IsOpen);
        Assert.Equal(0, appSaw);

        window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
        Assert.Equal(1, appSaw);
    }

    [AvaloniaFact]
    public void EscapeClosesTheMostRecentlyOpenedOverlayFirst()
    {
        var sheet = new Sheet { Detents = SheetDetents.Parse("0,0.5"), Content = new Border() };
        var modal = new Modal { Content = new Border() };
        var window = new Window { Content = new Panel { Children = { sheet, modal } }, Width = 200, Height = 200 };
        window.Show();
        void Escape() => window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = window });

        modal.IsOpen = true;
        sheet.IsOpen = true;
        Escape();
        Assert.False(sheet.IsOpen);
        Assert.True(modal.IsOpen);

        sheet.IsOpen = true;
        modal.IsOpen = false;
        modal.IsOpen = true;
        Escape();
        Assert.False(modal.IsOpen);
        Assert.True(sheet.IsOpen);
    }

    [AvaloniaFact]
    public void OpeningASheetWithASingleDetentLeavesItClosed()
    {
        var (window, sheet) = Stage(new Border { Background = Brushes.Red });
        sheet.Detents = SheetDetents.Parse("0");

        sheet.IsOpen = true;
        Tick();

        Assert.False(sheet.IsOpen);
        Assert.Equal(0, sheet.DetentIndex);
        Assert.False(Scrim(sheet).IsHitTestVisible);
        Assert.NotSame(Scrim(sheet), window.InputHitTest(new Point(100, 40)));
    }

    [AvaloniaFact]
    public void TheDetentIndexIsCoercedIntoTheDeclaredDetents()
    {
        var sheet = new Sheet { Content = new Border() };

        sheet.DetentIndex = 5;
        Assert.Equal(1, sheet.DetentIndex);
        Assert.True(sheet.IsOpen);

        sheet.Detents = SheetDetents.Parse("0,0.5,1");
        sheet.DetentIndex = 2;
        sheet.Detents = SheetDetents.Parse("0,0.5");
        Assert.Equal(1, sheet.DetentIndex);
    }

    [AvaloniaFact]
    public void ItFillsTheOverlayLayer()
    {
        var window = new Window { Width = 200, Height = 200 };
        window.Show();
        var sheet = new Sheet { Detents = SheetDetents.Parse("0,0.5"), Content = new Border { Background = Brushes.Red } };
        OverlayLayer.GetOverlayLayer(window)!.Children.Add(sheet);
        sheet.IsOpen = true;
        Tick();
        Frames.Advance(3000, 20);

        Assert.Equal(new Size(200, 200), sheet.Bounds.Size);
        Assert.Equal(100, sheet.Content!.TranslatePoint(default, window)!.Value.Y, 1);
    }

    [AvaloniaFact]
    public void TheEdgePseudoClassFollowsTheEdge()
    {
        var (window, sheet) = Stage(new Border());
        string[] edges = [":left", ":top", ":right", ":bottom"];
        Assert.Equal([":bottom"], edges.Where(sheet.Classes.Contains));

        sheet.Edge = Edge.Right;
        Assert.Equal([":right"], edges.Where(sheet.Classes.Contains));

        window.Styles.Add(new Style(x => x.OfType<Sheet>().Class("side")) { Setters = { new Setter(Sheet.EdgeProperty, Edge.Top) } });
        sheet.ClearValue(Sheet.EdgeProperty);
        sheet.Classes.Add("side");
        Tick();
        Assert.Equal([":top"], edges.Where(sheet.Classes.Contains));
    }

    [AvaloniaFact]
    public void AStyleOnTheBottomEdgeReachesTheContent()
    {
        var grab = new Border { Classes = { "grab" } };
        var (window, sheet) = Stage(new StackPanel { Children = { grab } });
        window.Styles.Add(new Style(x => x.OfType<Sheet>().Class(":bottom").Descendant().OfType<Border>().Class("grab"))
        {
            Setters = { new Setter(Border.BackgroundProperty, Brushes.Green) },
        });
        Tick();
        Assert.Same(Brushes.Green, grab.Background);

        sheet.Edge = Edge.Right;
        Assert.Null(grab.Background);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOpenSheetFlippedToTheBottomByAStyleStaysOpenOnItsNewEdgeWithoutReplayingEntrances(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var entered = 0;
        var row = new Border { Height = 20, Background = Brushes.Blue };
        Presence.SetEnter(row, Presto.Build().Opacity(from: 0).Duration(100).OnBegin(_ => entered++).WhenReduced(r => r.Opacity(from: 0)));
        var sheet = new Sheet { Detents = SheetDetents.Parse("0,0.5"), Content = new StackPanel { Children = { row } } };
        var host = new Panel { Children = { sheet } };
        host.Styles.Add(new Style(x => x.OfType<Sheet>()) { Setters = { new Setter(Sheet.EdgeProperty, Edge.Right) } });
        host.Styles.Add(new Style(x => x.OfType<Panel>().Class("compact").Child().OfType<Sheet>()) { Setters = { new Setter(Sheet.EdgeProperty, Edge.Bottom) } });
        var window = new Window { Content = host, Width = 300, Height = 200 };
        window.Show();
        Tick();
        sheet.IsOpen = true;
        Tick();
        Frames.Advance(3000, 20);
        Assert.Equal((150d, 1), (Math.Round(sheet.Position.Value, 1), entered));

        host.Classes.Add("compact");
        window.UpdateLayout();

        Assert.Equal(Edge.Bottom, sheet.Edge);
        Assert.True(sheet.IsOpen);
        Assert.Equal(100, sheet.Position.Value, 1);
        Assert.True(row.IsEffectivelyVisible);
        Tick();
        Frames.Advance(3000, 20);
        Assert.Equal(1, entered);
        Assert.Equal(100, sheet.Position.Value, 1);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOpenSheetWhoseDetentsShrinkLandsOpenOnTheCoercedDetentAtOnce(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var (window, sheet) = Stage(new Border { Background = Brushes.Red });
        sheet.DetentIndex = 2;
        Frames.Advance(3000, 20);

        sheet.Detents = SheetDetents.Parse("0,0.5");
        window.UpdateLayout();

        Assert.Equal((1, true), (sheet.DetentIndex, sheet.IsOpen));
        Assert.Equal(100, sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void DetentsNeverResolveBelowTheOneBefore()
    {
        var (window, sheet) = Stage(new Border { Background = Brushes.Red });
        window.Height = 400;
        sheet.Detents = SheetDetents.Parse("0,250,0.5");
        sheet.DetentIndex = 2;
        Tick();
        Assert.Equal(250, sheet.Position.Value, 1);
        Assert.Equal(250, Panel(sheet).Bounds.Height);

        new Touch(window).Drag(Frames, new Point(100, 300), new Vector(0, -5));
        Frames.Advance(3000, 20);

        Assert.True(sheet.IsOpen);
        Assert.Equal(250, sheet.Position.Value, 1);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ChangingTheEdgeOrDetentsMidDragDropsTheDragAndALaterDragWorks(bool reduced, bool detents)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var (window, sheet) = Opened();
        var touch = new Touch(window);
        var pointer = touch.Press(1, new Point(100, 150));
        for (var i = 1; i <= 3; i++)
        {
            Frames.Advance(20);
            touch.Move(1, new Point(100, 150 - (10 * i)));
        }
        Assert.Same(sheet, pointer.Captured);

        if (detents)
            sheet.Detents = SheetDetents.Parse("0,0.5");
        else
            sheet.Edge = Edge.Right;
        window.UpdateLayout();

        Assert.Null(pointer.Captured);
        Assert.Equal(100, sheet.Position.Value, 1);
        touch.Move(1, new Point(100, 100));
        touch.Up(1, new Point(100, 100));
        Assert.Equal((1, 100d), (sheet.DetentIndex, Math.Round(sheet.Position.Value, 1)));

        if (detents)
            touch.Drag(Frames, new Point(100, 150), new Vector(0, 80));
        else
            touch.Drag(Frames, new Point(150, 100), new Vector(-70, 0));
        Frames.Advance(3000, 20);
        var landed = detents ? 0 : 2;
        Assert.Equal(landed, sheet.DetentIndex);
        Assert.Equal(100 * landed, sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void UnderReducedMotionItLandsAtOnceAndTheScrimFades()
    {
        var (window, sheet) = Stage(new Border { Background = Brushes.Red });
        Presto.Defaults.ReducedMotion = true;

        sheet.IsOpen = true;
        Assert.Equal(100, sheet.Position.Value, 1);
        Frames.Advance(100, 20);
        Assert.InRange(Scrim(sheet).Opacity, .1, .4);
        Frames.Advance(Recipes.Tokens.Short);
        Assert.Equal(.5, Scrim(sheet).Opacity, 3);

        new Touch(window).Drag(Frames, new Point(100, 150), new Vector(0, -70));
        Assert.Equal(200, sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void AReleaseIsHandledOnlyAfterADrag()
    {
        var (window, _) = Opened();
        var touch = new Touch(window);

        touch.Press(1, new Point(100, 150));
        Assert.False(touch.Up(1, new Point(100, 150)).Handled);

        touch.Press(1, new Point(100, 150));
        for (var i = 1; i <= 3; i++)
        {
            Frames.Advance(20);
            touch.Move(1, new Point(100, 150 - (10 * i)));
        }
        Assert.True(touch.Up(1, new Point(100, 120)).Handled);
    }

    [AvaloniaFact]
    public void WithoutDetentsItOpensToItsContentsOwnExtent()
    {
        var sheet = new Sheet { Content = new Border { Height = 60, Background = Brushes.Red } };
        var window = new Window { Content = sheet, Width = 200, Height = 200 };
        window.Show();
        Tick();

        sheet.DetentIndex = 5;
        Frames.Advance(3000, 20);

        Assert.Equal(1, sheet.DetentIndex);
        Assert.Equal(60, sheet.Position.Value, 1);
        Assert.Equal(140, sheet.Content!.TranslatePoint(default, window)!.Value.Y, 1);
    }

    [AvaloniaFact]
    public void ItDefaultsClosedOnTheFirstDetentWithTwoWayStateAClippedBoundsAndATranslucentBlackScrim()
    {
        var sheet = new Sheet();

        Assert.Equal(0, sheet.DetentIndex);
        Assert.False(sheet.IsOpen);
        Assert.Equal(BindingMode.TwoWay, Sheet.DetentIndexProperty.GetMetadata(typeof(Sheet)).DefaultBindingMode);
        Assert.Equal(BindingMode.TwoWay, Sheet.IsOpenProperty.GetMetadata(typeof(Sheet)).DefaultBindingMode);
        Assert.True(sheet.ClipToBounds);
        Assert.Equal(Color.Parse("#52000000"), Assert.IsAssignableFrom<ISolidColorBrush>(sheet.Scrim).Color);
    }

    [AvaloniaFact]
    public void WithoutAScrimATapOverTheHostReachesTheHost()
    {
        var (window, sheet) = Opened();
        sheet.Scrim = null;
        Tick();

        Press(window, new Point(100, 40));
        Frames.Advance(3000, 20);

        Assert.True(sheet.IsOpen);
        Assert.NotSame(Scrim(sheet), window.InputHitTest(new Point(100, 40)));
    }

    [AvaloniaFact]
    public void SheetDragBeforeArrangeDoesNotThrow()
    {
        var unarranged = new Sheet { Content = new Border { Background = Brushes.Red } };
        ((IGestureMember)unarranged).Won(default, held: false);
        Assert.False(unarranged.IsOpen);

        // Clearing _stops via Detents before layout runs leaves the arranged panel hit-testable with empty _stops.
        var scroller = new ScrollViewer { Content = new Border { Height = 1000, Background = Brushes.Blue } };
        var (window, sheet) = Stage(scroller);
        sheet.IsOpen = true;
        Frames.Advance(3000, 20);
        Tick();

        sheet.Detents = SheetDetents.Parse("0,0.4,0.8");
        new Touch(window).Drag(Frames, new Point(100, 150), new Vector(0, -40));

        window.UpdateLayout();
        Assert.True(sheet.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(MotionOrder.AfterChildren)]
    [InlineData(MotionOrder.Together)]
    [InlineData(MotionOrder.BeforeChildren)]
    public void TheContentLeavesInItsHideOrderWithTheGlideAndThenThePanelHides(MotionOrder order)
    {
        var (root, rows) = LeavingRows(order: order == MotionOrder.AfterChildren ? null : order);
        var (window, sheet) = Opened(root);

        sheet.IsOpen = false;
        Assert.NotSame(Scrim(sheet), window.InputHitTest(new Point(100, 40)));
        Run(6);

        Assert.Equal(order == MotionOrder.AfterChildren, sheet.Position.Value == 100);
        if (order == MotionOrder.BeforeChildren)
            Assert.Equal(1, rows[1].Opacity);
        else
            Assert.InRange(rows[1].Opacity, .2, .8);
        Assert.Equal(1, rows[0].Opacity);

        if (order == MotionOrder.AfterChildren)
        {
            Run(20);
            Assert.InRange(sheet.Position.Value, 50, 99);
            Assert.Equal(sheet.Position.Value / 200, Scrim(sheet).Opacity, 3);
            Assert.Equal([0d, 0d], rows.Select(row => row.Opacity));
        }
        if (order == MotionOrder.BeforeChildren)
        {
            RunUntil(() => rows[1].Opacity < 1);
            Assert.Equal(0, sheet.Position.Value, 1);
        }
        Assert.True(Panel(sheet).IsVisible);
        RunUntil(() => !Panel(sheet).IsVisible);
        AssertClosedAtRest(sheet, rows);

        sheet.IsOpen = true;
        Frames.Advance(3000, 20);
        Assert.Equal(100, sheet.Position.Value, 1);
        Assert.True(Panel(sheet).IsVisible);
    }

    [AvaloniaFact]
    public void TheContentLeavesOnTheRenderThreadWhereItAsksForThat()
    {
        var (root, rows) = LeavingRows();
        var (_, sheet) = Opened(root);
        PrestoAvalonia.SetThread(sheet, AnimationThread.PreferCompositor);

        sheet.IsOpen = false;
        Run(6);

        Assert.NotEmpty(Holders(rows[1]));
        Assert.Equal(100, sheet.Position.Value);
        Run(200);
        Assert.False(Panel(sheet).IsVisible);
        AssertClosedAtRest(sheet, rows);
    }

    [AvaloniaFact]
    public void ClosedWhileItStillGlidesOpenThePanelStandsUntilItsContentHasLeft()
    {
        var (root, rows) = LeavingRows();
        var (_, sheet) = Stage(root);
        sheet.IsOpen = true;
        Run(10);
        var at = sheet.Position.Value;
        Assert.InRange(at, 10, 90);

        sheet.IsOpen = false;
        Run(15);

        Assert.True(Panel(sheet).IsVisible);
        Assert.Equal(at, sheet.Position.Value);
        Assert.Equal(0, rows[1].Opacity);
        Run(10);
        Assert.InRange(sheet.Position.Value, 0, at - 1);
        RunUntil(() => !Panel(sheet).IsVisible);
        AssertClosedAtRest(sheet, rows);
    }

    [AvaloniaTheory]
    [InlineData(10, 1)]
    [InlineData(10, 2)]
    [InlineData(30, 1)]
    [InlineData(30, 2)]
    public void ReopenedWhileItsContentLeavesEverythingPlaysBackWithTheGlide(int frames, int detent)
    {
        var (root, rows) = LeavingRows();
        var entered = 0;
        foreach (var row in rows)
            Presence.SetEnter(row, Presto.Build().X(from: 0).Duration(16).OnBegin(_ => entered++));
        var (_, sheet) = Opened(root);
        sheet.IsOpen = false;
        Run(frames);
        var (left, at) = (rows[1].Opacity, sheet.Position.Value);
        Assert.Equal(frames == 30, at < 100);

        sheet.DetentIndex = detent;
        Run(5);

        Assert.InRange(rows[1].Opacity, left + .1, left + .7);
        if (at < 100 || detent == 2)
            Assert.True(sheet.Position.Value > at);
        Frames.Advance(4000, 20);
        Assert.Equal(100 * detent, sheet.Position.Value, 1);
        Assert.True(Panel(sheet).IsVisible);
        Assert.Equal(2, entered);
        AssertAtRest(rows);

        sheet.IsOpen = false;
        Run(6);
        Assert.Equal(100 * detent, sheet.Position.Value, 1);
        Assert.InRange(rows[1].Opacity, .2, .8);
    }

    [AvaloniaFact]
    public void ClosedAgainWhileItGlidesBackTheContentAndTheGlideGoOutTogether()
    {
        var (root, rows) = LeavingRows();
        var (_, sheet) = Opened(root);
        sheet.IsOpen = false;
        Run(30);
        sheet.IsOpen = true;
        Run(5);
        var (left, at) = (rows[1].Opacity, sheet.Position.Value);

        sheet.IsOpen = false;
        Run(3);

        Assert.True(rows[1].Opacity < left);
        Assert.True(sheet.Position.Value < at);
        RunUntil(() => !Panel(sheet).IsVisible);
        AssertClosedAtRest(sheet, rows);
    }

    [AvaloniaTheory]
    [InlineData(MotionOrder.AfterChildren)]
    [InlineData(MotionOrder.BeforeChildren)]
    public void ADragReleasedClosedTakesItsContentOutWithTheFling(MotionOrder order)
    {
        var (root, rows) = LeavingRows(order: order);
        var (window, sheet) = Opened(root);

        new Touch(window).Drag(Frames, new Point(100, 110), new Vector(0, 70));
        Assert.Equal(0, sheet.DetentIndex);
        var at = sheet.Position.Value;
        Run(6);

        Assert.True(sheet.Position.Value < at);
        Assert.InRange(rows[1].Opacity, .2, .8);
        RunUntil(() => !Panel(sheet).IsVisible);
        AssertClosedAtRest(sheet, rows);
    }

    [AvaloniaTheory]
    [InlineData(4, false)]
    [InlineData(4, true)]
    [InlineData(24, false)]
    [InlineData(24, true)]
    public void GrabbedWhileItsContentLeavesTheContentPlaysBackAndAReleaseDecides(int frames, bool closed)
    {
        var (root, rows) = LeavingRows();
        root.Background = Brushes.Red;
        var (window, sheet) = Opened(root);
        sheet.IsOpen = false;
        Run(frames);
        var touch = new Touch(window);
        touch.Press(1, new Point(100, 190));
        touch.Move(1, new Point(100, 186));
        var (left, at) = (rows[1].Opacity, sheet.Position.Value);
        Assert.Equal(frames == 24, at < 100);
        Run(5);
        Assert.Equal(at, sheet.Position.Value);
        Assert.InRange(rows[1].Opacity, left + .1, 1);
        for (var i = 0; i < 8; i++)
        {
            Run(1);
            touch.Move(1, new Point(100, closed ? 256 : 186));
        }
        touch.Up(1, default);

        if (closed)
        {
            Run(5);
            Assert.InRange(rows[1].Opacity, 0, .9);
            RunUntil(() => !Panel(sheet).IsVisible);
            AssertClosedAtRest(sheet, rows);
            return;
        }
        Run(200);
        Assert.Equal(100, sheet.Position.Value, 1);
        Assert.True(Panel(sheet).IsVisible);
        AssertAtRest(rows);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosingToAPeekOrWithoutExitOnHidePlaysNoContentExit(bool peek)
    {
        var (root, rows) = LeavingRows(exitOnHide: peek);
        var (_, sheet) = Stage(root);
        if (peek)
            sheet.Detents = SheetDetents.Parse("0.2,0.5");
        Tick();
        sheet.IsOpen = true;
        Frames.Advance(3000, 20);

        sheet.IsOpen = false;
        Run(6);

        Assert.InRange(sheet.Position.Value, 41, 99);
        Assert.All(rows, row => Assert.Empty(Presto.GetAnimations(row)));
        Frames.Advance(3000, 20);
        Assert.Equal(peek, Panel(sheet).IsVisible);
        Assert.Equal(peek ? 40 : 0, sheet.Position.Value, 1);
    }

    [AvaloniaTheory]
    [InlineData("edge", false)]
    [InlineData("detents", false)]
    [InlineData("resize", false)]
    [InlineData("detach", false)]
    [InlineData("scope", false)]
    [InlineData("edge", true)]
    [InlineData("detents", true)]
    [InlineData("resize", true)]
    [InlineData("detach", true)]
    public void WhateverLandsTheSheetAtOnceMidBatchPutsItsContentAtRest(string how, bool reopened)
    {
        var (root, rows) = LeavingRows();
        var (window, sheet) = Opened(root);
        var host = (Panel)window.Content!;
        var scope = new Scope();
        scope.Add(_ =>
        {
            sheet.IsOpen = false;
            return null;
        });
        Run(26);
        if (reopened)
        {
            sheet.IsOpen = true;
            Run(2);
        }
        Assert.InRange(sheet.Position.Value, 5, 99);

        switch (how)
        {
            case "edge":
                sheet.Edge = Edge.Top;
                break;
            case "detents":
                sheet.Detents = SheetDetents.Parse("0,0.4");
                break;
            case "resize":
                window.Height = 160;
                break;
            case "scope":
                scope.Revert();
                break;
            default:
                host.Children.Remove(sheet);
                Assert.Empty(Ghosts(window));
                host.Children.Add(sheet);
                break;
        }
        Tick();

        Assert.Equal(reopened, Panel(sheet).IsVisible);
        Assert.Equal(!reopened ? 0 : how is "detents" or "resize" ? 80 : 100, sheet.Position.Value, 1);
        Assert.All(rows, row => Assert.Empty(Presto.GetAnimations(row)));
        Assert.Equal([1d, 1d], rows.Select(row => row.Opacity));
        Run(60);
        Assert.Equal(reopened, Panel(sheet).IsVisible);
        AssertAtRest(rows);
    }

    [AvaloniaTheory]
    [InlineData("close", 0)]
    [InlineData("open", 1)]
    [InlineData("drag", 1)]
    public void DetachedMidGlideOrMidDragItStandsOnItsDetent(string how, int detent)
    {
        var (window, sheet) = how == "open" ? Stage(new Border { Background = Brushes.Red }) : Opened();
        var host = (Panel)window.Content!;
        var touch = new Touch(window);
        if (how == "drag")
        {
            touch.Press(1, new Point(100, 150));
            for (var i = 1; i <= 3; i++)
            {
                Frames.Advance(20);
                touch.Move(1, new Point(100, 150 + (10 * i)));
            }
        }
        else
        {
            sheet.IsOpen = how == "open";
            Frames.Advance(100, 20);
        }
        Assert.InRange(sheet.Position.Value, 5, 95);

        host.Children.Remove(sheet);
        AssertStands();

        host.Children.Add(sheet);
        Tick();
        if (how == "drag")
            touch.Up(1, new Point(100, 180));
        Frames.Advance(3000, 20);
        AssertStands();

        void AssertStands()
        {
            Assert.Equal((detent, detent > 0), (sheet.DetentIndex, sheet.IsOpen));
            Assert.Equal(100 * detent, sheet.Position.Value, 1);
            Assert.Equal(detent > 0, Panel(sheet).IsVisible);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReducedTheSheetLandsClosedAtOnceWithNoContentExit(bool reduceAll)
    {
        var (root, rows) = LeavingRows();
        var (_, sheet) = Opened(root);
        Presto.Defaults.ReducedMotion = !reduceAll;
        Presto.Defaults.ReduceAll = reduceAll;

        sheet.IsOpen = false;

        Assert.False(Panel(sheet).IsVisible);
        Assert.Equal(0, sheet.Position.Value);
        Assert.All(rows, row => Assert.Empty(Presto.GetAnimations(row)));
        Run(20);
        AssertClosedAtRest(sheet, rows);
    }

    [AvaloniaFact]
    public void EscapeWhileTheContentLeavesPassesAndLeavesTheCloseAlone()
    {
        var (root, rows) = LeavingRows();
        var (window, sheet) = Opened(root);
        sheet.IsOpen = false;
        Run(6);
        var escape = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = window };

        window.RaiseEvent(escape);
        Run(2);

        Assert.False(escape.Handled);
        Assert.Equal(100, sheet.Position.Value, 1);
        Assert.InRange(rows[1].Opacity, .1, .7);
        RunUntil(() => !Panel(sheet).IsVisible);
        AssertClosedAtRest(sheet, rows);
    }

    [AvaloniaTheory]
    [InlineData(DismissReason.Escape)]
    [InlineData(DismissReason.Back)]
    [InlineData(DismissReason.Scrim)]
    [InlineData(DismissReason.Drag)]
    public void AnAllowedRequestRaisesDismissingWithItsReasonThenCloses(DismissReason reason)
    {
        var (window, sheet) = Opened();
        var heard = new List<(DismissReason, bool)>();
        sheet.Dismissing += (_, e) => heard.Add((e.Reason, sheet.IsOpen));

        Assert.True(Ask(window, reason));

        Assert.False(sheet.IsOpen);
        Assert.Equal([(reason, true)], heard);
        Frames.Advance(3000, 20);
        Assert.Equal(0, sheet.Position.Value, 1);
        Assert.False(sheet.Content!.IsEffectivelyVisible);
    }

    [AvaloniaTheory]
    [InlineData("isOpen", false)]
    [InlineData("isOpen", true)]
    [InlineData("escape", false)]
    [InlineData("escape", true)]
    [InlineData("drag", false)]
    [InlineData("drag", true)]
    [InlineData("exits", false)]
    [InlineData("exits", true)]
    public void ClosedIsRaisedOnceTheSheetIsOffScreen(string how, bool reduced)
    {
        var (window, sheet) = Opened(how == "exits" ? LeavingRows().Root : null);
        var closed = CountClosed(sheet);
        Presto.Defaults.ReducedMotion = reduced;

        if (how is "escape" or "drag")
            Assert.True(Ask(window, how == "drag" ? DismissReason.Drag : DismissReason.Escape));
        else
            sheet.IsOpen = false;

        Assert.Equal((false, reduced ? 1 : 0), (sheet.IsOpen, closed()));
        RunUntil(() => !Panel(sheet).IsVisible);
        Assert.Equal(1, closed());
        Frames.Advance(3000, 20);
        Assert.Equal(1, closed());
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASheetReopenedOrGrabbedOpenBeforeItHasGoneRaisesNoClosed(bool grabbed)
    {
        var (window, sheet) = Opened();
        var closed = CountClosed(sheet);
        sheet.IsOpen = false;
        Run(6);

        if (grabbed)
            new Touch(window).Drag(Frames, new Point(100, 195), new Vector(0, -60));
        else
            sheet.IsOpen = true;
        Frames.Advance(3000, 20);
        Assert.Equal((true, 0), (sheet.IsOpen, closed()));

        sheet.IsOpen = false;
        Frames.Advance(3000, 20);
        Assert.Equal(1, closed());
    }

    [AvaloniaTheory]
    [InlineData("edge")]
    [InlineData("detents")]
    [InlineData("resize")]
    [InlineData("detach")]
    public void ASheetLandedMidCloseRaisesClosedOnceAndCanBeRemovedByItsHandler(string how)
    {
        var (window, sheet) = Opened();
        var host = (Panel)window.Content!;
        var closed = CountClosed(sheet);
        sheet.Closed += (_, _) => host.Children.Remove(sheet);
        sheet.IsOpen = false;
        Run(6);
        Assert.Equal(0, closed());

        switch (how)
        {
            case "edge":
                sheet.Edge = Edge.Top;
                break;
            case "detents":
                sheet.Detents = SheetDetents.Parse("0,0.4");
                break;
            case "resize":
                window.Height = 160;
                break;
            default:
                host.Children.Remove(sheet);
                Assert.Equal(1, closed());
                break;
        }
        Tick();

        Assert.Equal(1, closed());
        Assert.DoesNotContain(sheet, host.Children);
        Frames.Advance(3000, 20);
        Assert.Equal(1, closed());
    }

    [AvaloniaFact]
    public void ClosedBeforeItWasEverLaidOutItRaisesClosedAsItIsLaidOutOrLeavesTheTreeAndAtOnceOutsideIt()
    {
        var sheet = new Sheet { Content = new Border() };
        var closed = CountClosed(sheet);

        sheet.IsOpen = true;
        sheet.IsOpen = false;
        Assert.Equal(1, closed());

        var host = new Panel { IsVisible = false, Children = { sheet } };
        new Window { Width = 200, Height = 200, Content = host }.Show();
        sheet.IsOpen = true;
        sheet.IsOpen = false;
        Tick();
        Assert.Equal(1, closed());
        host.IsVisible = true;
        Tick();
        Assert.Equal(2, closed());

        sheet = new Sheet { Content = new Border() };
        closed = CountClosed(sheet);
        host.IsVisible = false;
        host.Children.Add(sheet);
        sheet.IsOpen = true;
        sheet.IsOpen = false;
        host.Children.Remove(sheet);
        Assert.Equal(1, closed());
    }

    [AvaloniaFact]
    public void ASheetClosedToAPeekRaisesClosedAsItComesToRestThere()
    {
        var (_, sheet) = Opened();
        sheet.Detents = SheetDetents.Parse("0.2,0.5");
        Tick();
        var closed = 0;
        sheet.Closed += (_, _) => closed++;

        sheet.IsOpen = false;
        Run(6);
        Assert.Equal(0, closed);
        Frames.Advance(3000, 20);

        Assert.Equal((1, 40d), (closed, Math.Round(sheet.Position.Value, 1)));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AClosedHandlerCanOpenTheSheetAgain(bool reduced)
    {
        var (_, sheet) = Opened();
        Presto.Defaults.ReducedMotion = reduced;
        var closed = 0;
        sheet.Closed += (_, _) =>
        {
            if (closed++ == 0)
                sheet.IsOpen = true;
        };

        sheet.IsOpen = false;
        Frames.Advance(6000, 20);

        Assert.Equal((1, true, true), (closed, sheet.IsOpen, Panel(sheet).IsVisible));
        Assert.Equal(100, sheet.Position.Value, 1);
    }

    [AvaloniaTheory]
    [InlineData(DismissReason.Escape, true)]
    [InlineData(DismissReason.Escape, false)]
    [InlineData(DismissReason.Back, true)]
    [InlineData(DismissReason.Back, false)]
    [InlineData(DismissReason.Scrim, true)]
    [InlineData(DismissReason.Scrim, false)]
    [InlineData(DismissReason.Drag, true)]
    [InlineData(DismissReason.Drag, false)]
    public void ARefusedRequestLeavesItOpenWithTheInputHandled(DismissReason reason, bool canDismiss)
    {
        var (window, sheet) = Opened();
        sheet.CanDismiss = canDismiss;
        var raised = 0;
        sheet.Dismissing += (_, e) =>
        {
            raised++;
            e.Cancel = true;
        };

        Assert.True(Ask(window, reason));
        Run(1);

        Assert.True(sheet.IsOpen);
        Assert.Equal(canDismiss ? 1 : 0, raised);
        Assert.Empty(PlayingOn(sheet.Content!));
        Frames.Advance(3000, 20);
        Assert.Equal((1, 100d), (sheet.DetentIndex, Math.Round(sheet.Position.Value, 1)));
    }

    [AvaloniaTheory]
    [InlineData("0,0.5,1", 2, false)]
    [InlineData("0,0.5,1", 2, true)]
    [InlineData("0,0.5,1", 1, false)]
    [InlineData("0,0.5,1", 1, true)]
    [InlineData("0.2,0.5", 1, false)]
    [InlineData("0.2,0.5", 1, true)]
    public void ARefusedFlingGoesStraightToTheNearestOpenDetent(string detents, int from, bool reduced)
    {
        var (window, sheet) = Opened();
        sheet.Detents = SheetDetents.Parse(detents);
        sheet.DetentIndex = from;
        Tick();
        Frames.Advance(3000, 20);
        sheet.CanDismiss = false;
        Presto.Defaults.ReducedMotion = reduced;

        new Touch(window).Drag(Frames, new Point(100, 200 - sheet.Position.Value), new Vector(0, 60), steps: 2, hold: false);

        Assert.Equal((1, true), (sheet.DetentIndex, sheet.IsOpen));
        if (reduced)
            Assert.Equal(100, sheet.Position.Value, 1);
        var at = sheet.Position.Value;
        for (var i = 0; i < 150; i++)
        {
            Frames.Advance(20);
            Assert.InRange(sheet.Position.Value, Math.Min(at, 100) - .1, Math.Max(at, 100) + .1);
        }
        Assert.Equal(100, sheet.Position.Value, 1);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARefusedDragHeldPastThePeekStillSettlesOpen(bool reduced)
    {
        var (window, sheet) = Opened();
        sheet.Detents = SheetDetents.Parse("0.2,0.5");
        Tick();
        sheet.CanDismiss = false;
        Presto.Defaults.ReducedMotion = reduced;

        new Touch(window).Drag(Frames, new Point(100, 110), new Vector(0, 80));
        if (!reduced)
            Assert.InRange(sheet.Position.Value, 1, 39);
        Frames.Advance(3000, 20);

        Assert.Equal((1, true), (sheet.DetentIndex, sheet.IsOpen));
        Assert.Equal(100, sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void ADragBetweenOpenDetentsAsksNothing()
    {
        var (window, sheet) = Opened();
        sheet.DetentIndex = 2;
        Frames.Advance(3000, 20);
        sheet.CanDismiss = false;
        var asked = CountAsks(sheet);

        new Touch(window).Drag(Frames, new Point(100, 60), new Vector(0, 80));
        Frames.Advance(3000, 20);

        Assert.Equal((1, 0), (sheet.DetentIndex, asked()));
    }

    [AvaloniaTheory]
    [InlineData("swipe", true)]
    [InlineData("swipe", false)]
    [InlineData("grab", true)]
    [InlineData("grab", false)]
    public void ADragThatStartsFromAClosedOrClosingSheetAsksNothing(string from, bool canDismiss)
    {
        var (window, sheet) = Opened();
        sheet.EdgeSwipe = 20;
        sheet.CanDismiss = canDismiss;
        var asked = CountAsks(sheet);
        sheet.IsOpen = false;
        if (from == "swipe")
            Frames.Advance(3000, 20);
        else
            Run(6);
        var at = sheet.Position.Value;

        new Touch(window).Drag(Frames, new Point(100, 195), new Vector(0, from == "swipe" ? -30 : 30));
        Assert.NotEqual(at, sheet.Position.Value);
        Frames.Advance(3000, 20);

        Assert.Equal((0, false, 0), (sheet.DetentIndex, sheet.IsOpen, asked()));
        Assert.Equal(0, sheet.Position.Value, 1);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClosingInCodeIgnoresTheRefusal(bool throughIsOpen)
    {
        var (_, sheet) = Opened();
        sheet.CanDismiss = false;
        var asked = CountAsks(sheet);

        if (throughIsOpen)
            sheet.IsOpen = false;
        else
            sheet.DetentIndex = 0;
        Frames.Advance(3000, 20);

        Assert.Equal((false, 0), (sheet.IsOpen, asked()));
        Assert.Equal(0, sheet.Position.Value, 1);
    }

    [AvaloniaTheory]
    [InlineData(DismissReason.Escape)]
    [InlineData(DismissReason.Drag)]
    public void ADismissingHandlerThatClosesItPlaysNoRefusal(DismissReason reason)
    {
        var (window, sheet) = Opened();
        sheet.Refusal = Recipes.Shake();
        sheet.Dismissing += (_, e) =>
        {
            sheet.IsOpen = false;
            e.Cancel = true;
        };

        Ask(window, reason);
        Assert.Empty(PlayingOn(sheet.Content!));
        Frames.Advance(3000, 20);

        Assert.False(sheet.IsOpen);
        Assert.Equal(0, sheet.Position.Value, 1);
    }

    [AvaloniaTheory]
    [InlineData(DismissReason.Escape, false)]
    [InlineData(DismissReason.Escape, true)]
    [InlineData(DismissReason.Scrim, false)]
    [InlineData(DismissReason.Scrim, true)]
    [InlineData(DismissReason.Drag, false)]
    [InlineData(DismissReason.Drag, true)]
    public void RefusalPlaysOnTheContentRestartsOnTheNextRefusalAndReverts(DismissReason reason, bool reduced)
    {
        var (window, sheet) = Opened();
        var content = sheet.Content!;
        sheet.CanDismiss = false;
        sheet.Refusal = Presto.Build().X(100).Duration(160).Ease("linear").WhenReduced(b => b.Opacity(0).Duration(160).Ease("linear"));
        Presto.Defaults.ReducedMotion = reduced;
        double Progress() => reduced ? 1 - content.Opacity : X(content) / 100;

        Ask(window, reason);
        Run(6);
        Assert.InRange(Progress(), .4, .8);
        Assert.Equal(reduced, X(content) == 0);

        Ask(window, DismissReason.Back);
        Run(2);
        Assert.InRange(Progress(), .05, .3);

        Run(12);
        AssertNothingLeft(content);
        Assert.Equal((1d, true), (content.Opacity, sheet.IsOpen));
    }

    [AvaloniaTheory]
    [InlineData("isOpen")]
    [InlineData("detent")]
    [InlineData("detach")]
    public void RefusalEndsAtRestWhenTheSheetClosesOrDetachesWhileItPlays(string how)
    {
        var (window, sheet) = Opened();
        var content = sheet.Content!;
        sheet.CanDismiss = false;
        sheet.Refusal = Presto.Build().X(100).Duration(160).Ease("linear");
        Ask(window, DismissReason.Escape);
        Run(4);
        Assert.InRange(X(content), 10, 60);

        if (how == "isOpen")
            sheet.IsOpen = false;
        else if (how == "detent")
            sheet.DetentIndex = 0;
        else
            ((Panel)window.Content!).Children.Remove(sheet);

        Assert.Empty(PlayingOn(content));
        Assert.Equal(0, X(content));
    }

    [AvaloniaFact]
    public void ALeavingRowsGhostStandsInTheSheetAndFollowsItsDrag()
    {
        var (window, sheet, content, row) = OpenedOverLeavingRow();
        var ghostAt = row.TranslatePoint(default, window)!.Value;

        content.Children.Remove(row);
        Tick();

        Assert.Empty(Ghosts(window));
        var ghost = Assert.Single(GhostImages(content));
        Assert.True(Panel(sheet).IsVisualAncestorOf(ghost));
        Assert.Equal(ghostAt, ghost.TranslatePoint(default, window));
        var touch = new Touch(window);
        touch.Down(1, new Point(100, 150));
        for (var i = 1; i <= 5; i++)
        {
            Frames.Advance(20);
            touch.Move(1, new Point(100, 150 - (10 * i)));
        }
        Frames.Advance(20);
        Assert.Equal(150, sheet.Position.Value, 1);
        Assert.Equal(ghostAt.Y - 50, ghost.TranslatePoint(default, window)!.Value.Y, 1);
        touch.Up(1, new Point(100, 100));
    }

    [AvaloniaFact]
    public void ClosingTheSheetMidExitEndsTheExitAndLeavesNoGhost()
    {
        var completed = 0;
        var (window, sheet, content, row) = OpenedOverLeavingRow(() => completed++);
        content.Children.Remove(row);
        Tick();
        var layer = OverlayLayer.GetOverlayLayer(content)!;

        sheet.IsOpen = false;
        Frames.Advance(100, 20);
        Assert.Single(layer.Children);
        Assert.Equal(0, completed);
        RunUntil(() => !Panel(sheet).IsVisible);

        Assert.Empty(layer.Children);
        Assert.Empty(Ghosts(window));
        Assert.Equal(1, completed);
    }

    [AvaloniaFact]
    public void AMorphStartedDuringTheSlideInStaysOnItsBlockOnEveryFrame()
    {
        var block = new TextBlock { Text = "12", FontFamily = Inter, FontSize = 40 };
        var (window, sheet) = Stage(new StackPanel { Children = { block } });
        sheet.IsOpen = true;
        Tick();
        Frames.Advance(40, 20);
        Assert.InRange(sheet.Position.Value, 1, 60);

        Recipes.MorphGlyphs(block, "34");
        block.UpdateLayout();
        var host = (Canvas)Assert.Single(AdornerLayer.GetAdornerLayer(block)!.Children);
        Assert.NotEmpty(host.Children);
        for (var i = 0; i < 20; i++)
        {
            Frames.Advance(20);
            var off = block.TranslatePoint(default, window)!.Value;
            Assert.All(host.Children, piece =>
            {
                var from = piece.TranslatePoint(default, host)!.Value + off;
                Assert.InRange(Point.Distance(from, piece.TranslatePoint(default, window)!.Value), 0, 1);
            });
        }
        Assert.True(sheet.Position.Value > 60, $"the sheet slid only to {sheet.Position.Value}");
    }

    [AvaloniaFact]
    public void TheEntrancesInsidePlayTheSameOnASecondOpenAfterAGhost()
    {
        var row = new Border { Height = 20, Background = Brushes.Blue };
        Presence.SetEnter(row, Presto.Build().Opacity(from: 0).Duration(100).Ease("linear"));
        var leaving = Leaving();
        var content = new StackPanel { Children = { row, leaving } };
        var (_, sheet) = Stage(content);

        for (var i = 0; i < 2; i++)
        {
            sheet.IsOpen = true;
            Tick();
            Frames.Advance(50, 10);
            Assert.InRange(row.Opacity, .3, .7);

            Frames.Advance(3000, 20);
            Assert.Equal(1, row.Opacity);
            if (i == 0)
            {
                content.Children.Remove(leaving);
                Tick();
                Assert.Single(GhostImages(content));
            }
            sheet.IsOpen = false;
            Frames.Advance(3000, 20);
        }
    }

    [AvaloniaFact]
    public void APressOnTheScrimClosesADropDownOpenedInsideAndDoesNotGrabTheSheet()
    {
        var combo = new ComboBox { Items = { "a", "b" } };
        var (window, sheet) = Opened(new StackPanel { Children = { combo } });
        combo.IsDropDownOpen = true;
        Tick();

        new Touch(window).Drag(Frames, new Point(190, 60), new Vector(0, 60));
        Frames.Advance(3000, 20);

        Assert.False(combo.IsDropDownOpen);
        Assert.True(sheet.IsOpen);
        Assert.Equal(100, sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void APressOutsideASheetNarrowerThanTheWindowLeavesADropDownInsideOpen()
    {
        var combo = new ComboBox { Items = { "a", "b" } };
        var (window, sheet) = Opened(new StackPanel { Children = { combo } });
        sheet.Width = 100;
        Tick();
        combo.IsDropDownOpen = true;
        Tick();

        Press(window, new Point(190, 60));

        Assert.True(combo.IsDropDownOpen);
        Assert.True(sheet.IsOpen);
    }

    [AvaloniaFact]
    public void AGhostInASheetMeasuredWithInfiniteSpaceDoesNotBreakTheLayout()
    {
        var row = Leaving();
        var content = new StackPanel { Children = { row, new Border { Height = 40 } } };
        var sheet = new Sheet { Content = content, IsOpen = true };
        Show(new StackPanel { Children = { sheet } });
        Tick();
        Assert.Equal(90, sheet.Bounds.Height);

        content.Children.Remove(row);
        Tick();

        Assert.Single(GhostImages(content));
        Assert.Equal(40, sheet.Bounds.Height);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItIsInTheAutomationTreeOnlyWhileOpen(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var inside = new Button();
        var (window, sheet) = Stage(inside);
        Assert.Empty(AutomationTree.Peer(sheet).GetName());
        AutomationProperties.SetName(sheet, "Filters");
        AssertExposed(false);

        sheet.DetentIndex = 1;
        AssertExposed(true);
        Assert.Equal("Filters", AutomationTree.Peer(sheet).GetName());
        Frames.Advance(3000, 20);

        sheet.IsOpen = false;
        AssertExposed(false);
        Assert.Equal(!reduced, Panel(sheet).IsVisible);
        Frames.Advance(40, 20);

        sheet.IsOpen = true;
        AssertExposed(true);
        Frames.Advance(3000, 20);
        AssertExposed(true);

        sheet.IsOpen = false;
        Frames.Advance(3000, 20);
        AssertExposed(false);

        void AssertExposed(bool exposed) =>
            Assert.Equal((exposed, exposed), (AutomationTree.Exposes(window, sheet), AutomationTree.Exposes(window, inside)));
    }

    [AvaloniaFact]
    public void ItIsAWindowToAutomationWhileItsScrimBlocksAndOtherwiseAPane()
    {
        var (_, sheet) = Opened();
        var peer = AutomationTree.Peer(sheet);
        Assert.Equal(AutomationControlType.Window, peer.GetAutomationControlType());

        sheet.Scrim = null;
        Assert.Equal(AutomationControlType.Pane, peer.GetAutomationControlType());

        sheet.Scrim = Brushes.Transparent;
        Assert.Equal(AutomationControlType.Window, peer.GetAutomationControlType());
    }

    [AvaloniaFact]
    public void APeekStaysInTheAutomationTreeAsAPane()
    {
        var inside = new Button();
        var (window, sheet) = Stage(inside);
        Assert.False(AutomationTree.Exposes(window, inside));

        sheet.Detents = SheetDetents.Parse("40,0.5,1");
        Tick();
        AssertExposedAs(AutomationControlType.Pane);

        sheet.IsOpen = true;
        AssertExposedAs(AutomationControlType.Window);

        sheet.IsOpen = false;
        AssertExposedAs(AutomationControlType.Pane);
        Frames.Advance(3000, 20);
        AssertExposedAs(AutomationControlType.Pane);

        sheet.Detents = SheetDetents.Parse("0,0.5,1");
        Tick();
        Assert.False(AutomationTree.Exposes(window, sheet));
        Assert.False(AutomationTree.Exposes(window, inside));

        void AssertExposedAs(AutomationControlType role)
        {
            Assert.True(AutomationTree.Exposes(window, sheet));
            Assert.True(AutomationTree.Exposes(window, inside));
            Assert.Equal(role, AutomationTree.Peer(sheet).GetAutomationControlType());
        }
    }

    [AvaloniaFact]
    public void WhatIsBehindABlockingSheetStaysInTheAutomationTree()
    {
        var (window, _) = Opened();
        var behind = new Button();
        ((Panel)window.Content!).Children.Insert(0, behind);

        Assert.True(AutomationTree.Exposes(window, behind));
    }

    [AvaloniaFact]
    public void AnAutomationClientHearsItEnterAndLeaveTheTreeOnceEach()
    {
        var (_, sheet) = Stage(new Button());
        var changes = 0;
        AutomationTree.Peer(sheet).GetParent()!.ChildrenChanged += (_, _) => changes++;

        sheet.IsOpen = true;
        AssertHeard(1);

        sheet.IsOpen = false;
        AssertHeard(2);

        sheet.Detents = SheetDetents.Parse("40,0.5,1");
        Tick();
        AssertHeard(3);

        sheet.Detents = SheetDetents.Parse("0,0.5,1");
        Tick();
        AssertHeard(4);

        void AssertHeard(int expected)
        {
            Assert.Equal(expected, changes);
            Frames.Advance(3000, 20);
            Assert.Equal(expected, changes);
        }
    }

    /// <summary>A sheet open at 100 of 200 whose content starts with a red row that fades for 5 s as it leaves.</summary>
    private (Window Window, Sheet Sheet, StackPanel Content, Border Row) OpenedOverLeavingRow(Action? completed = null)
    {
        var row = Leaving(completed);
        var content = new StackPanel { Background = Brushes.White, Children = { row } };
        var (window, sheet) = Opened(content);
        return (window, sheet, content, row);
    }

    /// <summary>Asks the open sheet in <paramref name="window"/> to dismiss, returning whether the input reached the window handled.</summary>
    private bool Ask(Window window, DismissReason reason)
    {
        if (reason != DismissReason.Drag)
            return Ask(window, reason, new Point(100, 40));
        var handled = false;
        window.AddHandler(InputElement.PointerReleasedEvent, (_, e) => handled = e.Handled, handledEventsToo: true);
        new Touch(window).Drag(Frames, new Point(100, 110), new Vector(0, 70));
        return handled;
    }

    /// <summary>Counts what <paramref name="sheet"/> is asked from here on: each <see cref="Sheet.Dismissing"/> and each refusal.</summary>
    private static Func<int> CountAsks(Sheet sheet)
    {
        var asked = 0;
        sheet.Dismissing += (_, _) => asked++;
        sheet.Refusal = Presto.Build().Opacity(.5).Duration(100).OnBegin(_ => asked++);
        return () => asked;
    }

    /// <summary>Counts each <see cref="Sheet.Closed"/> of <paramref name="sheet"/>, which has to be closed and off screen by then.</summary>
    private static Func<int> CountClosed(Sheet sheet)
    {
        var closed = 0;
        sheet.Closed += (_, _) =>
        {
            Assert.False(sheet.IsOpen);
            Assert.Equal(0, sheet.Position.Value, 1);
            Assert.False(sheet.GetVisualParent() is not null && sheet.Content!.IsEffectivelyVisible);
            closed++;
        };
        return () => closed;
    }

    private void AssertClosedAtRest(Sheet sheet, Border[] rows)
    {
        Assert.False(sheet.IsOpen);
        Assert.Equal(0, sheet.Position.Value, 1);
        Assert.Equal(0, Scrim(sheet).Opacity, 3);
        AssertAtRest(rows);
    }

    private static Decorator Panel(Sheet sheet) => (Decorator)sheet.Content!.GetVisualParent()!.GetVisualParent()!;

    private static Border Scrim(Sheet sheet) => sheet.GetVisualChildren().OfType<Border>().First();

    private static (Window Window, Sheet Sheet) Stage(Control content)
    {
        var sheet = new Sheet { Detents = SheetDetents.Parse("0,0.5,1"), Content = content };
        var window = new Window { Content = new Panel { Children = { new Border { Background = Brushes.White }, sheet } }, Width = 200, Height = 200 };
        window.Show();
        Tick();
        return (window, sheet);
    }

    /// <summary>A sheet at its middle detent over a scroller of <paramref name="extent"/> with a 40x40 knob near its top.</summary>
    private (Window Window, Sheet Sheet, ScrollViewer Scroller, Border Knob) OpenedOverKnob(Size extent)
    {
        var knob = new Border { Width = 40, Height = 40, Background = Brushes.Blue };
        Canvas.SetLeft(knob, 80);
        Canvas.SetTop(knob, 40);
        var scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Canvas { Width = extent.Width, Height = extent.Height, Children = { knob } },
        };
        var (window, sheet) = Opened(scroller);
        return (window, sheet, scroller, knob);
    }

    private (Window Window, Sheet Sheet) Opened(Control? content = null)
    {
        var staged = Stage(content ?? new Border { Background = Brushes.Red });
        staged.Sheet.IsOpen = true;
        Frames.Advance(3000, 20);
        Tick();
        return staged;
    }
}
