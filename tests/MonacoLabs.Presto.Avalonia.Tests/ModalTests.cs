using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Modal"/> (Phase 64c): a 100x100 dialog in a 200x200 window, over a backdrop with a 40x40 opener at its top left.
/// </summary>
public sealed class ModalTests : CompositorTestBase
{
    [AvaloniaFact]
    public void OpeningShowsTheScrimBlursTheBackdropAndRevealsFromTheOriginsCenter()
    {
        var (_, modal, opener) = Stage();

        modal.Open(opener);
        Tick();
        Frames.Advance(100, 20);

        Assert.True(Scrim(modal).IsEffectivelyVisible);
        Assert.InRange(Scrim(modal).Opacity, .05, .95);
        var circle = Assert.IsType<EllipseGeometry>(Panel(modal).Clip);
        Assert.Equal(new Point(20, 20), circle.Rect.Center);
        var early = circle.Rect.Width;
        Frames.Advance(200, 20);
        Assert.True(circle.Rect.Width > early, $"the circle stayed {early} wide");

        Frames.Advance(3000, 20);
        Assert.Equal(1, Scrim(modal).Opacity, 3);
        Assert.True(modal.Backdrop!.Effect is BlurEffect { Radius: > 5 }, $"the backdrop showed {modal.Backdrop.Effect}");
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight, FlowDirection.RightToLeft)]
    [InlineData(FlowDirection.RightToLeft, FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft, FlowDirection.RightToLeft)]
    public void ItRevealsFromTheOpenerAsDrawnUnderEitherFlowDirection(FlowDirection direction, FlowDirection modalDirection)
    {
        var (window, modal, opener) = Stage();
        opener.Margin = new Thickness(30, 10, 0, 0);
        (window.FlowDirection, modal.FlowDirection) = (direction, modalDirection);
        Tick();

        modal.Open(opener);
        Frames.Advance(100, 20);

        var circle = Assert.IsType<EllipseGeometry>(Panel(modal).Clip);
        Assert.Equal(Center(opener, window), Panel(modal).TranslatePoint(circle.Rect.Center, window));
    }

    [AvaloniaFact]
    public void AnOutsideClickClosesItAndAnInsideClickDoesNot()
    {
        var (window, modal, _) = Opened();
        var closed = 0;
        modal.Closed += (_, _) => closed++;

        Press(window, new Point(100, 100));
        Assert.True(modal.IsOpen);

        Press(window, new Point(190, 190));
        Assert.False(modal.IsOpen);
        Assert.Equal(1, closed);
    }

    [AvaloniaFact]
    public void FocusMovesIntoItAndReturnsToTheOpener()
    {
        var (window, modal, opener) = Stage();
        opener.Focus();

        modal.Open(opener);
        var focused = (Visual)window.FocusManager!.GetFocusedElement()!;
        Assert.True(modal.IsVisualAncestorOf(focused), $"{focused} had focus while the modal was open");
        Assert.False(Modal.GetIsInitialFocus((InputElement)focused));
        Assert.False(Modal.GetIsInitialFocus(opener));

        modal.Close();
        Assert.Same(opener, window.FocusManager.GetFocusedElement());
    }

    [AvaloniaFact]
    public void TheMarkedElementTakesFocusAsItOpensAndTheOpenerGetsItBack()
    {
        var field = new TextBox { Width = 80 };
        Modal.SetIsInitialFocus(field, true);
        var (window, modal, opener) = Stage(new StackPanel { Children = { new TextBox { Width = 80 }, field } });
        Modal.SetIsInitialFocus(opener, true);
        opener.Focus();

        modal.Open(opener);
        Assert.Same(field, window.FocusManager!.GetFocusedElement());

        modal.Close();
        Assert.Same(opener, window.FocusManager.GetFocusedElement());
    }

    [AvaloniaFact]
    public void AMarkedElementThatCannotTakeFocusLeavesFocusOnThePanel()
    {
        var (disabled, hidden, unfocusable) = (new TextBox { IsEnabled = false }, new TextBox(), new Border { Width = 40, Height = 20 });
        foreach (var element in new Control[] { disabled, hidden, unfocusable })
            Modal.SetIsInitialFocus(element, true);
        var (window, modal, _) = Stage(new StackPanel { Children = { disabled, new Border { IsVisible = false, Child = hidden }, unfocusable, new TextBox() } });

        modal.Open();

        Assert.Same(Panel(modal), window.FocusManager!.GetFocusedElement());
    }

    [AvaloniaFact]
    public void TheClosedModalNeitherHitTestsNorShows()
    {
        var (window, modal, _) = Opened();
        var backdrop = modal.Backdrop!;

        modal.Close();
        Tick();
        Assert.True(Scrim(modal).IsVisible, "the scrim did not fade out");
        Assert.Same(backdrop, window.InputHitTest(new Point(190, 190)));

        Frames.Advance(3000, 20);
        Assert.False(Scrim(modal).IsVisible);
        Assert.False(Panel(modal).IsVisible);
        Assert.Same(backdrop, window.InputHitTest(new Point(100, 100)));
    }

    [AvaloniaFact]
    public void ReopeningMidCloseGrowsBackFromWhereTheCircleStands()
    {
        var (_, modal, opener) = Opened();
        modal.Close();
        Frames.Advance(Recipes.Tokens.Medium / 2, 20);
        var shrinking = Radius(modal);
        var full = Math.Sqrt((180 * 180) + (180 * 180));
        Assert.InRange(shrinking, 1, full - 1);

        modal.Open(opener);
        // A held hide sees the show on its next update, so one more frame of the exit plays first.
        for (var i = 0; i < 5; i++)
        {
            Frames.Advance(20);
            Assert.InRange(Radius(modal), shrinking / 2, full);
        }
        Assert.True(Radius(modal) > shrinking, $"the circle stood at {Radius(modal)} after reopening at {shrinking}");

        Frames.Advance(3000, 20);
        Assert.True(modal.IsOpen);
        Assert.True(Panel(modal).IsEffectivelyVisible);
        Assert.Equal(1, Scrim(modal).Opacity, 3);
        Assert.Null(Panel(modal).Clip);
    }

    [AvaloniaFact]
    public void OpeningAgainWhileOpenTakesTheNewOriginForTheClose()
    {
        var (_, modal, _) = Opened();

        modal.Open(new Point(150, 160));
        modal.Close();
        Frames.Advance(Recipes.Tokens.Medium / 2, 20);

        Assert.Equal(new Point(150, 160), ((EllipseGeometry)Panel(modal).Clip!).Rect.Center);
    }

    [AvaloniaFact]
    public void ABackdropReplacedWhileOpenUnblursAndTheNewOneBlurs()
    {
        var (window, modal, _) = Opened();
        var old = modal.Backdrop!;
        var replacement = new Border();
        ((Panel)window.Content!).Children.Insert(0, replacement);

        modal.Backdrop = replacement;
        Frames.Advance(3000, 20);

        Assert.Null(old.Effect);
        Assert.True(replacement.Effect is BlurEffect { Radius: > 5 }, $"the new backdrop showed {replacement.Effect}");
    }

    [AvaloniaFact]
    public void BackdropBlurBlursBehindTheScrimWhileOpenAndUnblursOnClose()
    {
        var (_, modal, opener) = Stage();
        modal.BackdropBlur = 12;

        modal.Open(opener);
        Tick();
        Frames.Advance(Recipes.Tokens.Medium / 2, 20);
        Assert.True(Scrim(modal).BackdropEffect is BlurEffect { Radius: > 0 and < 12 }, $"the scrim showed {Scrim(modal).BackdropEffect} halfway in");
        Frames.Advance(3000, 20);
        Assert.Equal(12, Assert.IsType<BlurEffect>(Scrim(modal).BackdropEffect).Radius, 3);

        modal.Close();
        Tick();
        Frames.Advance(3000, 20);
        Assert.Null(Scrim(modal).BackdropEffect);
    }

    [AvaloniaFact]
    public void BackdropBlurChangedWhileOpenAnimatesToTheNewRadius()
    {
        var (_, modal, _) = Opened();
        Assert.Null(Scrim(modal).BackdropEffect);

        modal.BackdropBlur = 8;
        Frames.Advance(3000, 20);
        Assert.Equal(8, Assert.IsType<BlurEffect>(Scrim(modal).BackdropEffect).Radius, 3);

        modal.BackdropBlur = 0;
        Frames.Advance(3000, 20);
        Assert.Null(Scrim(modal).BackdropEffect);
    }

    [AvaloniaFact]
    public void UnderReducedMotionBackdropBlurStillAnimates()
    {
        var (_, modal, opener) = Stage();
        modal.BackdropBlur = 12;
        Presto.Defaults.ReducedMotion = true;

        modal.Open(opener);
        Tick();
        Frames.Advance(Recipes.Tokens.Medium / 2, 20);

        Assert.True(Scrim(modal).BackdropEffect is BlurEffect { Radius: > 0 and < 12 }, $"the scrim showed {Scrim(modal).BackdropEffect} halfway in");
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheContentShowsAndHidesAtOnceAndTheScrimFades()
    {
        var (_, modal, opener) = Stage();
        Presto.Defaults.ReducedMotion = true;

        modal.Open(opener);
        Tick();
        Frames.Advance(40, 20);
        Assert.True(Panel(modal).IsEffectivelyVisible);
        Assert.Null(Panel(modal).Clip);
        Assert.InRange(Scrim(modal).Opacity, .1, .9);

        Frames.Advance(3000, 20);
        modal.Close();
        Tick();
        Assert.False(Panel(modal).IsVisible);
        Assert.True(Scrim(modal).IsVisible, "the scrim did not fade out");
    }

    [AvaloniaFact]
    public void AnIsOpenSetByAnIsOriginButtonsCommandRevealsFromTheButton()
    {
        var (window, modal, opener) = Stage();
        Modal.SetIsOrigin(opener, true);
        opener.Command = new TestCommand(_ => modal.IsOpen = true);

        Press(window, new Point(20, 20));
        Tick();
        Frames.Advance(100, 20);

        Assert.True(modal.IsOpen);
        Assert.Equal(new Point(20, 20), Assert.IsType<EllipseGeometry>(Panel(modal).Clip).Rect.Center);
    }

    [AvaloniaFact]
    public void AnOriginLessOpenInALaterJobShowsAtOnce()
    {
        var (window, modal, opener) = Stage();
        Modal.SetIsOrigin(opener, true);

        Press(window, new Point(20, 20));
        Dispatcher.UIThread.RunJobs();
        modal.Open();
        Tick();
        Frames.Advance(100, 20);

        Assert.True(Panel(modal).IsEffectivelyVisible);
        Assert.Null(Panel(modal).Clip);
    }

    [AvaloniaFact]
    public void AnIsOriginElementsTapIsTheOrigin()
    {
        var (window, modal, _) = Stage();
        var tile = new Border { Width = 40, Height = 40, Background = Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        Modal.SetIsOrigin(tile, true);
        tile.Tapped += (_, _) => modal.Open();
        ((Panel)window.Content!).Children.Insert(1, tile);
        Tick();

        Press(window, new Point(180, 180));
        Tick();
        Frames.Advance(100, 20);

        Assert.Equal(new Point(180, 180), Assert.IsType<EllipseGeometry>(Panel(modal).Clip).Rect.Center);
    }

    [AvaloniaFact]
    public void OpeningFromAnElementUnderAnotherVisualRootMapsThroughTheScreen()
    {
        var (window, modal, _) = Stage();
        var inside = new Button { Width = 30, Height = 20, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var other = new Window { Content = inside, Width = 100, Height = 100 };
        window.Position = new PixelPoint(100, 50);
        other.Show();
        other.Position = new PixelPoint(130, 120);
        Tick();
        Assert.Null(inside.TranslatePoint(new Point(15, 10), modal));

        modal.Open(inside);
        Tick();
        Frames.Advance(100, 20);

        Assert.Equal(new Point(45, 80), Assert.IsType<EllipseGeometry>(Panel(modal).Clip).Rect.Center);
    }

    [AvaloniaFact]
    public void OpeningFromAPointRevealsAroundThatPoint()
    {
        var (_, modal, _) = Stage();

        modal.Open(new Point(150, 160));
        Tick();
        Frames.Advance(100, 20);

        Assert.True(modal.IsOpen);
        Assert.Equal(new Point(150, 160), Assert.IsType<EllipseGeometry>(Panel(modal).Clip).Rect.Center);
    }

    [AvaloniaFact]
    public void EachShowReplaysTheEntrancesInsideTheContent()
    {
        var row = new Border { Width = 40, Height = 20, Background = Brushes.Red };
        Presence.SetEnter(row, Presto.Build().Opacity(from: 0).Duration(100).Ease("linear"));
        var leaving = Leaving();
        var content = new StackPanel { Children = { row, leaving } };
        var (_, modal, _) = Stage(content);

        for (var i = 0; i < 2; i++)
        {
            modal.Open();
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
            modal.Close();
            Frames.Advance(3000, 20);
        }
    }

    [AvaloniaFact]
    public void ANullScrimDrawsNothingAndLeavesATapToTheHost()
    {
        var (window, modal, opener) = Stage();
        modal.Scrim = null;
        modal.Open(opener);
        Frames.Advance(3000, 20);
        Tick();

        Assert.Equal(Colors.White, Row(window, 190)[190]);
        Assert.Same(modal.Backdrop, window.InputHitTest(new Point(190, 190)));
        Press(window, new Point(190, 190));
        Assert.True(modal.IsOpen);
    }

    [AvaloniaFact]
    public void ItMeasuresAsItsContentWhetherOpenOrClosed()
    {
        var modal = new Modal { Content = new Border { Width = 100, Height = 80 } };
        var host = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Children = { modal } };
        new Window { Content = host, Width = 200, Height = 200 }.Show();
        Tick();

        Assert.Equal(new Size(100, 80), modal.Content.DesiredSize);
        Assert.Equal(new Size(100, 80), host.Bounds.Size);

        modal.Open();
        Tick();
        Assert.Equal(new Size(100, 80), host.Bounds.Size);

        modal.Close();
        Frames.Advance(3000, 20);
        Tick();
        Assert.Equal(new Size(100, 80), host.Bounds.Size);
    }

    [AvaloniaFact]
    public void ByDefaultItIsClosedWithA32PercentBlackScrim()
    {
        var (_, modal, _) = Stage();

        Assert.False(modal.IsOpen);
        Assert.False(Panel(modal).IsVisible);
        Assert.Equal(Color.Parse("#52000000"), Assert.IsAssignableFrom<ISolidColorBrush>(modal.Scrim).Color);
    }

    [AvaloniaFact]
    public void ABindingToIsOpenWithNoModeWritesBackToItsSource()
    {
        var (_, modal, _) = Stage();
        var source = new CheckBox { IsChecked = false };
        modal.Bind(Modal.IsOpenProperty, new Binding(nameof(CheckBox.IsChecked)) { Source = source });

        modal.Open();

        Assert.True(source.IsChecked);
    }

    [AvaloniaTheory]
    [InlineData(MotionOrder.AfterChildren)]
    [InlineData(MotionOrder.Together)]
    [InlineData(MotionOrder.BeforeChildren)]
    public void TheContentLeavesInItsHideOrderWithThePanelWhileTheScrimFadesAtOnce(MotionOrder order)
    {
        var (root, rows) = LeavingRows(order: order == MotionOrder.AfterChildren ? null : order);
        var (window, modal, _) = Opened(root);

        modal.Close();
        Run(6);

        Assert.InRange(Scrim(modal).Opacity, .05, .95);
        Assert.Same(modal.Backdrop, window.InputHitTest(new Point(100, 10)));
        Assert.Equal(order != MotionOrder.AfterChildren, Panel(modal).Clip is not null);
        Assert.Equal(1, rows[0].Opacity);
        if (order == MotionOrder.BeforeChildren)
            Assert.Equal(1, rows[1].Opacity);
        else
            Assert.InRange(rows[1].Opacity, .2, .8);

        if (order == MotionOrder.AfterChildren)
        {
            Run(10);
            Assert.Null(Panel(modal).Clip);
            Assert.InRange(rows[0].Opacity, .2, .9);
            Run(10);
            Assert.True(Radius(modal) > 0);
            Assert.Equal([0d, 0d], rows.Select(row => row.Opacity));
        }
        RunUntil(() => !Panel(modal).IsVisible);
        AssertAtRest(rows);
    }

    [AvaloniaTheory]
    [InlineData(10)]
    [InlineData(26)]
    public void ReopenedWhileItsContentLeavesEverythingPlaysBack(int frames)
    {
        var (root, rows) = LeavingRows();
        var entered = 0;
        foreach (var row in rows)
            Presence.SetEnter(row, Presto.Build().X(from: 0).Duration(16).OnBegin(_ => entered++));
        var (_, modal, opener) = Opened(root);
        Run(3);
        Assert.Equal(2, entered);
        modal.Close();
        Run(frames);
        var left = rows[1].Opacity;
        Assert.InRange(left, 0, .6);

        modal.Open(opener);
        Run(5);

        Assert.InRange(rows[1].Opacity, left + .1, left + .7);
        Frames.Advance(3000, 20);
        Assert.True(Panel(modal).IsEffectivelyVisible);
        Assert.Null(Panel(modal).Clip);
        Assert.Equal(1, Scrim(modal).Opacity, 3);
        Assert.Equal(2, entered);
        AssertAtRest(rows);
    }

    [AvaloniaTheory]
    [InlineData(DismissReason.Escape)]
    [InlineData(DismissReason.Back)]
    public void EscapeOrBackWhileTheContentLeavesPassesAndLeavesTheCloseAlone(DismissReason reason)
    {
        var (root, rows) = LeavingRows();
        var (window, modal, _) = Opened(root);
        var closed = 0;
        modal.Closed += (_, _) => closed++;
        Ask(window, reason);
        Run(6);
        var leaving = rows[1].Opacity;

        Assert.False(Ask(window, reason));
        Run(2);

        Assert.True(Panel(modal).IsVisible);
        Assert.InRange(rows[1].Opacity, leaving - .3, leaving - .1);
        RunUntil(() => !Panel(modal).IsVisible);
        Assert.Equal(1, closed);
        AssertAtRest(rows);
    }

    [AvaloniaTheory]
    [InlineData("reduced")]
    [InlineData("reduce all")]
    [InlineData("off")]
    public void ReducedOrWithoutExitOnHideNoContentExitPlays(string why)
    {
        var (root, rows) = LeavingRows(exitOnHide: why != "off");
        var (_, modal, _) = Opened(root);
        Presto.Defaults.ReducedMotion = why == "reduced";
        Presto.Defaults.ReduceAll = why == "reduce all";

        modal.Close();

        Assert.Equal(why == "off", Panel(modal).IsVisible);
        Run(6);
        Assert.Equal([1d, 1d], rows.Select(row => row.Opacity));
        Assert.All(rows, row => Assert.Empty(Presto.GetAnimations(row)));
    }

    [AvaloniaFact]
    public void DetachedWhileItsContentLeavesItIsClosedAndAtRest()
    {
        var (root, rows) = LeavingRows();
        var (window, modal, _) = Opened(root);
        var host = (Panel)window.Content!;
        modal.Close();
        Run(6);
        Assert.InRange(rows[1].Opacity, .2, .8);

        host.Children.Remove(modal);
        Assert.Empty(Ghosts(window));
        host.Children.Add(modal);
        Run(60);

        Assert.False(Panel(modal).IsVisible);
        AssertAtRest(rows);
    }

    [AvaloniaTheory]
    [InlineData(DismissReason.Escape)]
    [InlineData(DismissReason.Back)]
    [InlineData(DismissReason.Scrim)]
    public void AnAllowedRequestRaisesDismissingWithItsReasonThenCloses(DismissReason reason)
    {
        var (window, modal, _) = Opened();
        var heard = new List<string>();
        modal.Dismissing += (_, e) => heard.Add($"{e.Reason} {modal.IsOpen}");
        modal.Closed += (_, _) => heard.Add("closed");

        Assert.True(Ask(window, reason));

        Assert.False(modal.IsOpen);
        Assert.Equal([$"{reason} True", "closed"], heard);
        Frames.Advance(3000, 20);
        Assert.False(modal.Content!.IsEffectivelyVisible);
        Assert.Null(modal.Backdrop!.Effect);
    }

    [AvaloniaTheory]
    [InlineData(DismissReason.Escape, true)]
    [InlineData(DismissReason.Escape, false)]
    [InlineData(DismissReason.Back, true)]
    [InlineData(DismissReason.Back, false)]
    [InlineData(DismissReason.Scrim, true)]
    [InlineData(DismissReason.Scrim, false)]
    public void ARefusedRequestLeavesItOpenWithTheInputHandled(DismissReason reason, bool canDismiss)
    {
        var (window, modal, _) = Opened();
        modal.CanDismiss = canDismiss;
        var raised = 0;
        modal.Dismissing += (_, e) =>
        {
            raised++;
            e.Cancel = true;
        };

        Assert.True(Ask(window, reason));
        Run(1);

        Assert.True(modal.IsOpen);
        Assert.Equal(canDismiss ? 1 : 0, raised);
        Assert.Empty(PlayingOn(modal.Content!));
    }

    [AvaloniaFact]
    public void AScrimPressHeldWhileItClosesAsksNothing()
    {
        var (window, modal, _) = Opened();
        var raised = 0;
        modal.Dismissing += (_, _) => raised++;

        window.MouseDown(new Point(190, 190), MouseButton.Left);
        modal.Close();
        window.MouseUp(new Point(190, 190), MouseButton.Left);

        Assert.Equal(0, raised);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClosingInCodeIgnoresTheRefusal(bool throughClose)
    {
        var (_, modal, _) = Opened();
        modal.CanDismiss = false;
        var raised = 0;
        modal.Dismissing += (_, _) => raised++;

        if (throughClose)
            modal.Close();
        else
            modal.IsOpen = false;

        Assert.False(modal.IsOpen);
        Assert.Equal(0, raised);
    }

    [AvaloniaFact]
    public void ADismissingHandlerThatClosesItClosesItOnceWithNoRefusal()
    {
        var (window, modal, _) = Opened();
        modal.Refusal = Recipes.Shake();
        var closed = 0;
        modal.Closed += (_, _) => closed++;
        modal.Dismissing += (_, e) =>
        {
            modal.Close();
            e.Cancel = true;
        };

        Ask(window, DismissReason.Escape);
        Run(1);

        Assert.False(modal.IsOpen);
        Assert.Equal(1, closed);
        Assert.Empty(PlayingOn(modal.Content!));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RefusalPlaysOnTheContentRestartsOnTheNextRefusalAndReverts(bool reduced)
    {
        var (window, modal, _) = Opened();
        var content = modal.Content!;
        var completed = 0;
        modal.CanDismiss = false;
        modal.Refusal = Presto.Build().X(100).Duration(160).Ease("linear").OnComplete(_ => completed++)
            .WhenReduced(b => b.Opacity(0).Duration(160).Ease("linear").OnComplete(_ => completed++));
        Presto.Defaults.ReducedMotion = reduced;
        double Progress() => reduced ? 1 - content.Opacity : X(content) / 100;

        Ask(window, DismissReason.Escape);
        Run(6);
        Assert.InRange(Progress(), .4, .8);
        Assert.Equal(reduced, X(content) == 0);

        Ask(window, DismissReason.Escape);
        Run(2);
        Assert.InRange(Progress(), .05, .3);

        Run(12);
        Assert.Equal(1, completed);
        AssertNothingLeft(content);
        Assert.Equal(1, content.Opacity);
        Assert.True(modal.IsOpen);
    }

    [AvaloniaFact]
    public void UnderReduceAllRefusalLeavesTheContentAtRest()
    {
        var (window, modal, _) = Opened();
        modal.CanDismiss = false;
        var completed = 0;
        modal.Refusal = Presto.Build().X(100).OnComplete(_ => completed++);
        Presto.Defaults.ReduceAll = true;

        Ask(window, DismissReason.Escape);

        Assert.Equal(1, completed);
        AssertNothingLeft(modal.Content!);
    }

    [AvaloniaTheory]
    [InlineData("close")]
    [InlineData("detach")]
    [InlineData("replace")]
    public void RefusalEndsAtRestWhenTheModalClosesOrTheContentLeavesWhileItPlays(string how)
    {
        var (window, modal, _) = Opened();
        var content = modal.Content!;
        modal.CanDismiss = false;
        modal.Refusal = Presto.Build().X(100).Duration(160).Ease("linear");
        Ask(window, DismissReason.Escape);
        Run(4);
        Assert.InRange(X(content), 10, 60);

        if (how == "close")
            modal.Close();
        else if (how == "detach")
            ((Panel)window.Content!).Children.Remove(modal);
        else
            modal.Content = new Border();

        Assert.Empty(PlayingOn(content));
        Assert.Equal(0, X(content));
    }

    [AvaloniaFact]
    public void ARefusingUpperOverlayLeavesTheLowerOneOpenAndUnasked()
    {
        var lower = new Modal { Content = new Border() };
        var upper = new Modal { Content = new Border(), CanDismiss = false };
        var window = new Window { Content = new Panel { Children = { lower, upper } }, Width = 200, Height = 200 };
        window.Show();
        var asked = 0;
        lower.Dismissing += (_, _) => asked++;
        lower.IsOpen = true;
        upper.IsOpen = true;

        Assert.True(Ask(window, DismissReason.Escape));
        Assert.True(Ask(window, DismissReason.Back));

        Assert.True(upper.IsOpen);
        Assert.True(lower.IsOpen);
        Assert.Equal(0, asked);
    }

    [AvaloniaTheory]
    [InlineData(DismissReason.Escape)]
    [InlineData(DismissReason.Back)]
    public void EscapePassesAHiddenOverlayToTheVisibleOne(DismissReason reason)
    {
        var (window, page, hidden, _) = Paged();
        var visible = new Modal { Content = new Border() };
        ((Panel)window.Content!).Children.Add(visible);
        visible.Open();
        hidden.Open();
        page.IsVisible = false;

        Assert.True(Ask(window, reason));
        Assert.Equal((false, true), (visible.IsOpen, hidden.IsOpen));
        Assert.False(Ask(window, reason));
        Assert.True(hidden.IsOpen);

        page.IsVisible = true;
        Assert.True(Ask(window, reason));
        Assert.False(hidden.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AnOpenModalLeavingTheScreenUnblursItsBackdropAndBlursItAgainOnReturn(bool hidden, bool detached)
    {
        var (window, page, modal, opener) = Paged();
        var host = (Panel)window.Content!;
        modal.Open(opener);
        Frames.Advance(3000, 20);
        var backdrop = modal.Backdrop!;
        Assert.NotNull(backdrop.Effect);

        if (hidden)
            page.IsVisible = false;
        if (detached)
            host.Children.Remove(page);
        Assert.Null(backdrop.Effect);
        Assert.True(modal.IsOpen);

        var replacement = new Border();
        host.Children.Insert(0, replacement);
        modal.Backdrop = replacement;
        Frames.Advance(3000, 20);
        Assert.Null(replacement.Effect);

        if (detached)
            host.Children.Add(page);
        Assert.Equal(hidden, replacement.Effect is null);
        page.IsVisible = true;
        Assert.Equal(6, Assert.IsType<BlurEffect>(replacement.Effect).Radius);
        Frames.Advance(3000, 20);
        Assert.Equal(6, Assert.IsType<BlurEffect>(replacement.Effect).Radius);
        Assert.Null(backdrop.Effect);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AnOpenModalTakesFocusWhenItIsAttachedOrShownAgain(bool detached, bool openedAway)
    {
        var (field, other) = (new TextBox { Width = 80 }, new TextBox { Width = 80 });
        Modal.SetIsInitialFocus(field, true);
        var (window, page, modal, opener) = Paged(new UserControl { Content = new StackPanel { Children = { other, field } } });
        var host = (Panel)window.Content!;
        if (openedAway)
            Leave();
        opener.Focus();

        modal.Open();
        if (openedAway)
        {
            Assert.Same(opener, window.FocusManager!.GetFocusedElement());
            Assert.Null(modal.Backdrop!.Effect);
        }
        else
        {
            Leave();
            Tick();
        }
        Return();
        Tick();
        Assert.Same(field, window.FocusManager!.GetFocusedElement());

        Leave();
        Return();
        other.Focus();
        Tick();
        Assert.Same(other, window.FocusManager.GetFocusedElement());

        modal.Close();
        Assert.Same(opener, window.FocusManager.GetFocusedElement());

        void Leave()
        {
            if (detached)
                host.Children.Remove(page);
            else
                page.IsVisible = false;
        }

        void Return()
        {
            if (detached)
                host.Children.Add(page);
            else
                page.IsVisible = true;
        }
    }

    [AvaloniaFact]
    public void ClosingWhileDetachedMovesNoFocus()
    {
        var (window, page, modal, opener) = Paged();
        var host = (Panel)window.Content!;
        var elsewhere = new Button();
        host.Children.Add(elsewhere);
        var closed = 0;
        modal.Closed += (_, _) => closed++;
        opener.Focus();
        modal.Open();
        host.Children.Remove(page);
        elsewhere.Focus();

        modal.Close();
        Assert.Equal(1, closed);
        host.Children.Add(page);
        Tick();

        Assert.Same(elsewhere, window.FocusManager!.GetFocusedElement());
        Assert.Null(modal.Backdrop!.Effect);
    }

    [AvaloniaFact]
    public void AClosedModalDoesNotHoldItsLastFocusedElement()
    {
        var (window, modal, opener) = Stage();
        opener.Focus();
        var field = FocusCloseAndSwap();
        Frames.Advance(3000, 20);

        FlushAndCollect(window);

        Assert.False(field.IsAlive);
        GC.KeepAlive(modal);

        [MethodImpl(MethodImplOptions.NoInlining)]
        WeakReference FocusCloseAndSwap()
        {
            var inside = new Button { Width = 40, Height = 20 };
            modal.Content = inside;
            modal.Open();
            Tick();
            Assert.True(inside.Focus());
            modal.Close();
            Frames.Advance(3000, 20);
            modal.Content = new Border();
            return new WeakReference(inside);
        }
    }

    [AvaloniaTheory]
    [InlineData(RawInputModifiers.None)]
    [InlineData(RawInputModifiers.Shift)]
    public void TabCyclesWithinTheContentAndFocusStillReturnsToTheOpener(RawInputModifiers modifiers)
    {
        var (first, last) = (new Button { Width = 40, Height = 20 }, new Button { Width = 40, Height = 20 });
        var (window, modal, opener) = Stage(new StackPanel { Children = { first, last } });
        opener.Focus();
        modal.Open(opener);
        Tick();
        var visited = new List<IInputElement>();

        for (var i = 0; i < 6; i++)
        {
            window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, "\t");
            visited.Add(window.FocusManager!.GetFocusedElement()!);
        }

        IInputElement[] round = modifiers == RawInputModifiers.Shift ? [last, first, Panel(modal)] : [first, last, Panel(modal)];
        Assert.Equal([.. round, .. round], visited);
        modal.Close();
        Assert.Same(opener, window.FocusManager!.GetFocusedElement());
    }

    [AvaloniaTheory]
    [InlineData(RawInputModifiers.None)]
    [InlineData(RawInputModifiers.Shift)]
    public void TabStaysInAModalWithNothingToFocus(RawInputModifiers modifiers)
    {
        var (window, modal, opener) = Stage();
        modal.Open(opener);
        Tick();

        window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, "\t");

        Assert.Same(Panel(modal), window.FocusManager!.GetFocusedElement());
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AButtonInAFlyoutIsItsOriginAndTheFlyoutClosesWithFocusLeftInside(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var (window, modal, opener) = Stage();
        var inside = new Button { Width = 60, Height = 30, Command = new TestCommand(_ => modal.IsOpen = true) };
        Modal.SetIsOrigin(inside, true);
        var flyout = new Flyout { Content = inside };
        Popover.SetClose(flyout, FadeOut);
        flyout.ShowAt(opener);
        Tick();
        var center = inside.TranslatePoint(new Point(30, 15), window)!.Value;

        Press(window, center);
        Run(3);

        Assert.True(modal.IsOpen);
        Assert.Equal(!reduced, flyout.IsOpen);
        Assert.Same(Panel(modal), window.FocusManager!.GetFocusedElement());
        if (reduced)
            Assert.Null(Panel(modal).Clip);
        else
            Assert.Equal(center, Assert.IsType<EllipseGeometry>(Panel(modal).Clip).Rect.Center);

        Run(30);
        Assert.False(flyout.IsOpen);
        Assert.Same(Panel(modal), window.FocusManager.GetFocusedElement());
        modal.Close();
        Assert.Null(window.FocusManager.GetFocusedElement());
    }

    [AvaloniaTheory]
    [InlineData("context", false)]
    [InlineData("context", true)]
    [InlineData("popup", false)]
    [InlineData("popup", true)]
    [InlineData("combo", false)]
    [InlineData("combo", true)]
    [InlineData("menu", false)]
    [InlineData("menu", true)]
    public void OpeningItClosesALightDismissPopupThatCanOpenAgain(string kind, bool close)
    {
        StepPopoverPolling();
        var (window, modal, opener) = Stage();
        var (open, isOpen) = AddPopup(window, opener, kind, close ? FadeOut : null);
        open();
        Tick();
        Assert.True(isOpen());

        modal.Open();
        Run(3);
        Assert.Equal(close, isOpen());
        Run(30);
        Assert.False(isOpen());
        Assert.Same(Panel(modal), window.FocusManager!.GetFocusedElement());

        modal.Close();
        open();
        Run(3);
        Assert.True(isOpen());
    }

    [AvaloniaFact]
    public void OpeningItClosesEveryLightDismissPopupAndTheMenuBarOfOne()
    {
        var (window, modal, opener) = Stage();
        var popups = new[] { "popup", "combo", "menu" }.Select(kind => AddPopup(window, opener, kind, null)).ToList();
        foreach (var popup in popups)
            popup.Open();
        Assert.All(popups, popup => Assert.True(popup.IsOpen()));
        var bar = window.GetVisualDescendants().OfType<Menu>().Single();
        Assert.True(bar.IsOpen);

        modal.Open();

        Assert.All(popups, popup => Assert.False(popup.IsOpen()));
        Assert.False(bar.IsOpen);
    }

    [AvaloniaFact]
    public void OpeningItLeavesStickyPopupsToolTipsAndOtherWindowsAlone()
    {
        var (window, modal, opener) = Stage();
        var sticky = new Popup { Child = Lime(), PlacementTarget = opener };
        ((Panel)window.Content!).Children.Add(sticky);
        sticky.IsOpen = true;
        ToolTip.SetTip(opener, "tip");
        ToolTip.SetIsOpen(opener, true);
        var (_, elsewhere) = PopupStage();
        var flyout = new Flyout { Content = Lime() };
        flyout.ShowAt(elsewhere);

        modal.Open();
        Run(3);

        Assert.True(sticky.IsOpen);
        Assert.True(ToolTip.GetIsOpen(opener));
        Assert.True(flyout.IsOpen);
    }

    [AvaloniaFact]
    public void AModalInsideNestedFlyoutsClosesOnlyTheOthers()
    {
        var (window, outerModal, opener) = Stage();
        var modal = new Modal { Content = Lime() };
        var inner = new Flyout { Content = modal };
        var button = new Button { Width = 40, Height = 20 };
        var outer = new Flyout { Content = button };
        var (open, isOpen) = AddPopup(window, opener, "popup", null);
        outer.ShowAt(opener);
        Tick();
        inner.ShowAt(button);
        open();
        Tick();

        modal.Open();

        Assert.False(isOpen());
        Assert.True(inner.IsOpen);
        Assert.True(outer.IsOpen);

        outerModal.Open();
        Assert.False(inner.IsOpen);
        Assert.False(outer.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void APopupThatTakesFocusBackAsItClosesLeavesItWhereItWasInside(bool close, bool marked)
    {
        StepPopoverPolling();
        var field = new TextBox { Width = 80 };
        Modal.SetIsInitialFocus(field, marked);
        var (window, modal, opener) = Stage(field);
        // An editable ComboBox focuses itself as its drop-down closes.
        var (open, isOpen) = AddPopup(window, opener, "combo", close ? FadeOut : null);
        window.GetVisualDescendants().OfType<ComboBox>().Single().IsEditable = true;
        var flyout = new Flyout { Content = Lime() };
        flyout.Closed += (_, _) => opener.Focus();
        if (close)
            Popover.SetClose(flyout, FadeOut);
        flyout.ShowAt(opener);
        open();
        Tick();

        modal.Open();
        Assert.True(Panel(modal).IsKeyboardFocusWithin);
        if (!marked)
            field.Focus();
        Run(30);

        Assert.False(isOpen());
        Assert.False(flyout.IsOpen);
        Assert.Same(field, window.FocusManager!.GetFocusedElement());
    }

    [AvaloniaFact]
    public void APopupWhoseClosingClosesTheModalLeavesItClosed()
    {
        var (_, modal, opener) = Stage();
        var flyout = new Flyout { Content = Lime() };
        flyout.Closed += (_, _) => modal.Close();
        flyout.ShowAt(opener);

        modal.Open();
        Frames.Advance(3000, 20);

        Assert.False(modal.IsOpen);
        Assert.False(Panel(modal).IsVisible);
        Assert.False(Panel(modal).IsKeyboardFocusWithin);
    }

    [AvaloniaFact]
    public void ALeavingRowsGhostStandsInTheModalAndEndsWhenItCloses()
    {
        var completed = 0;
        var row = Leaving(() => completed++);
        var content = new StackPanel { Children = { row } };
        var (window, modal, _) = Opened(content);

        content.Children.Remove(row);
        Tick();

        Assert.Empty(Ghosts(window));
        Assert.True(Panel(modal).IsVisualAncestorOf(Assert.Single(GhostImages(content))));
        modal.Close();
        RunUntil(() => !Panel(modal).IsVisible);
        Assert.Empty(GhostImages(content));
        Assert.Equal(1, completed);
    }

    [AvaloniaFact]
    public void AGhostFromAPageInItsOwnLayerManagerStaysUnderTheScrim()
    {
        var row = Leaving();
        var page = new Panel { Children = { row } };
        var modal = new Modal { Scrim = Brushes.Lime, Content = new Border { Width = 20, Height = 20 } };
        var window = Show(new Panel { Children = { new VisualLayerManager { EnableOverlayLayer = true, Child = page }, modal } });
        modal.Open();
        Frames.Advance(3000, 20);
        Tick();

        page.Children.Remove(row);
        Tick();

        Assert.Single(GhostImages(page));
        Assert.Equal(new Rect(0, 0, 200, 200), Extent(window, Colors.Lime));
        Assert.Null(Extent(window, pixel => pixel != Colors.Lime));
    }

    [AvaloniaFact]
    public void APressOnASiblingDrawnAfterItLeavesADropDownInsideOpen()
    {
        var combo = new ComboBox { Items = { "a", "b" } };
        var (window, modal, _) = Opened(combo);
        ((Panel)window.Content!).Children.Add(new Border { Background = Brushes.Lime, Margin = new Thickness(180, 180, 0, 0) });
        combo.IsDropDownOpen = true;
        Tick();

        Press(window, new Point(190, 190));

        Assert.True(combo.IsDropDownOpen);
        Assert.True(modal.IsOpen);
    }

    [AvaloniaFact]
    public void AGhostInAModalMeasuredWithInfiniteSpaceDoesNotBreakTheLayout()
    {
        var row = Leaving();
        var content = new StackPanel { Children = { row, new Border { Height = 40 } } };
        var modal = new Modal { Content = content, IsOpen = true };
        Show(new StackPanel { Children = { modal } });
        Tick();

        content.Children.Remove(row);
        Tick();

        Assert.Single(GhostImages(content));
        Assert.Equal(40, modal.Bounds.Height);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItIsAWindowInTheAutomationTreeOnlyWhileOpen(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var inside = new Button();
        var (window, modal, _) = Stage(inside);
        Assert.Empty(AutomationTree.Peer(modal).GetName());
        AutomationProperties.SetName(modal, "Rename");
        AssertExposed(false);

        modal.Open();
        AssertExposed(true);
        Assert.Equal(AutomationControlType.Window, AutomationTree.Peer(modal).GetAutomationControlType());
        Assert.Equal("Rename", AutomationTree.Peer(modal).GetName());
        Frames.Advance(3000, 20);

        modal.Close();
        AssertExposed(false);
        Assert.Equal(!reduced, Panel(modal).IsVisible);
        Frames.Advance(40, 20);

        modal.Open();
        AssertExposed(true);
        Frames.Advance(3000, 20);
        AssertExposed(true);

        modal.Close();
        Frames.Advance(3000, 20);
        AssertExposed(false);

        void AssertExposed(bool exposed) =>
            Assert.Equal((exposed, exposed), (AutomationTree.Exposes(window, modal), AutomationTree.Exposes(window, inside)));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FocusLandsInTheAutomationTreeAsItOpens(bool marked)
    {
        var field = new TextBox();
        Modal.SetIsInitialFocus(field, marked);
        var (window, modal, _) = Stage(field);
        Assert.False(AutomationTree.Exposes(window, modal));
        var root = (WindowBaseAutomationPeer)AutomationTree.Peer(window);
        var ancestors = new List<AutomationPeer>();
        root.FocusChanged += (_, _) =>
        {
            ancestors.Clear();
            for (var peer = root.GetFocus(); peer is not null; peer = peer.GetParent())
                ancestors.Add(peer);
        };

        for (var i = 0; i < 2; i++)
        {
            modal.Open();
            Assert.Same(AutomationTree.Peer(marked ? field : Panel(modal)), ancestors[0]);
            Assert.Contains(AutomationTree.Peer(modal), ancestors);
            Assert.Same(root, ancestors[^1]);

            modal.Close();
            Assert.False(AutomationTree.Exposes(window, field));
        }
    }

    [AvaloniaFact]
    public void AnAutomationClientHearsItEnterAndLeaveTheTreeOnceEach()
    {
        var (_, modal, _) = Stage();
        modal.Open();
        modal.Close();
        Assert.Null(ControlAutomationPeer.FromElement(modal));
        Frames.Advance(3000, 20);

        var changes = 0;
        AutomationTree.Peer(modal).GetParent()!.ChildrenChanged += (_, _) => changes++;

        modal.Open();
        Assert.Equal(1, changes);
        Frames.Advance(3000, 20);
        Assert.Equal(1, changes);

        modal.Close();
        Assert.Equal(2, changes);
        Frames.Advance(3000, 20);
        Assert.Equal(2, changes);
    }

    [AvaloniaFact]
    public void WhatIsBehindItStaysInTheAutomationTree()
    {
        var (window, _, opener) = Opened();

        Assert.True(AutomationTree.Exposes(window, opener));
    }
    private static AnimationBuilder FadeOut => Recipes.FadeOut(duration: 200, ease: "linear");

    /// <summary>Adds a closed light-dismiss popup of <paramref name="kind"/>, returning how to open it and whether it is open.</summary>
    private static (Action Open, Func<bool> IsOpen) AddPopup(Window window, Button opener, string kind, AnimationBuilder? close)
    {
        if (close is not null)
            window.Styles.Add(new Style(x => x.Is<TemplatedControl>().Template().OfType<Popup>()) { Setters = { new Setter(Popover.CloseProperty, close) } });
        var children = ((Panel)window.Content!).Children;
        switch (kind)
        {
            case "context":
                var context = new ContextMenu { Items = { new MenuItem { Header = "a" } } };
                Popover.SetClose(context, close);
                opener.ContextMenu = context;
                return (() => context.Open(opener), () => context.IsOpen);
            case "popup":
                var popup = new Popup { Child = Lime(), PlacementTarget = opener, IsLightDismissEnabled = true };
                Popover.SetClose(popup, close);
                children.Insert(1, popup);
                return (() => popup.IsOpen = true, () => popup.IsOpen);
            case "combo":
                var combo = new ComboBox { ItemsSource = new[] { "a", "b" }, VerticalAlignment = VerticalAlignment.Bottom };
                children.Insert(1, combo);
                Tick();
                return (() => combo.IsDropDownOpen = true, () => combo.GetVisualDescendants().OfType<Popup>().First().IsOpen);
            default:
                var item = new MenuItem { Header = "File", ItemsSource = new[] { "a", "b" } };
                children.Insert(1, new Menu { Items = { item }, VerticalAlignment = VerticalAlignment.Top });
                Tick();
                return (item.Open, () => item.GetVisualDescendants().OfType<Popup>().First().IsOpen);
        }
    }

    private static bool Ask(Window window, DismissReason reason) => Ask(window, reason, new Point(190, 190));

    private static Border Scrim(Modal modal) => modal.GetVisualChildren().OfType<Border>().First();

    private static double Radius(Modal modal) => ((EllipseGeometry)Panel(modal).Clip!).Rect.Width / 2;

    private static Decorator Panel(Modal modal) => (Decorator)modal.Content!.GetVisualParent()!.GetVisualParent()!;

    private static (Window Window, Modal Modal, Button Opener) Stage(Control? content = null)
    {
        var opener = new Button { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var backdrop = new Border { Background = Brushes.White, Child = opener };
        var modal = new Modal { Backdrop = backdrop, Content = content ?? new Border { Width = 100, Height = 100, Background = Brushes.Red } };
        var window = new Window { Content = new Panel { Children = { backdrop, modal } }, Width = 200, Height = 200 };
        window.Show();
        Tick();
        return (window, modal, opener);
    }

    private static (Window Window, Panel Page, Modal Modal, Button Opener) Paged(Control? content = null)
    {
        var (window, modal, opener) = Stage(content);
        var host = (Panel)window.Content!;
        host.Children.Remove(modal);
        var page = new Panel { Children = { modal } };
        host.Children.Add(page);
        Tick();
        return (window, page, modal, opener);
    }

    private (Window Window, Modal Modal, Button Opener) Opened(Control? content = null)
    {
        var staged = Stage(content);
        staged.Modal.Open(staged.Opener);
        Frames.Advance(3000, 20);
        Tick();
        return staged;
    }
}
