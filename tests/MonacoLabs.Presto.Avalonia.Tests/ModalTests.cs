using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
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
    [InlineData("escape")]
    [InlineData("back")]
    public void EscapeOrBackClosesIt(string how)
    {
        var (window, modal, _) = Opened();

        Dismiss(window, how);
        Frames.Advance(3000, 20);

        Assert.False(modal.IsOpen);
        Assert.False(modal.Content!.IsEffectivelyVisible);
        Assert.Null(modal.Backdrop!.Effect);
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

        modal.Close();
        Assert.Same(opener, window.FocusManager.GetFocusedElement());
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
        var (_, modal, _) = Stage(new StackPanel { Children = { row } });

        for (var i = 0; i < 2; i++)
        {
            modal.Open();
            Tick();
            Frames.Advance(50, 10);
            Assert.InRange(row.Opacity, .3, .7);

            Frames.Advance(3000, 20);
            Assert.Equal(1, row.Opacity);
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
        if (order == MotionOrder.BeforeChildren) Assert.Equal(1, rows[1].Opacity);
        else Assert.InRange(rows[1].Opacity, .2, .8);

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
        foreach (var row in rows) Presence.SetEnter(row, Presto.Build().X(from: 0).Duration(16).OnBegin(_ => entered++));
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
    [InlineData("escape")]
    [InlineData("back")]
    public void EscapeOrBackWhileTheContentLeavesPassesAndLeavesTheCloseAlone(string how)
    {
        var (root, rows) = LeavingRows();
        var (window, modal, _) = Opened(root);
        var closed = 0;
        modal.Closed += (_, _) => closed++;
        Dismiss(window, how);
        Run(6);
        var leaving = rows[1].Opacity;

        Assert.False(Dismiss(window, how).Handled);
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

    private static RoutedEventArgs Dismiss(Window window, string how)
    {
        var args = how == "escape"
            ? new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = window }
            : new RoutedEventArgs(TopLevel.BackRequestedEvent);
        window.RaiseEvent(args);
        return args;
    }

    private static Border Scrim(Modal modal) => modal.GetVisualChildren().OfType<Border>().First();

    private static double Radius(Modal modal) => ((EllipseGeometry)Panel(modal).Clip!).Rect.Width / 2;

    private static Decorator Panel(Modal modal) => (Decorator)modal.Content!.GetVisualParent()!;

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

    private (Window Window, Modal Modal, Button Opener) Opened(Control? content = null)
    {
        var staged = Stage(content);
        staged.Modal.Open(staged.Opener);
        Frames.Advance(3000, 20);
        Tick();
        return staged;
    }
}
