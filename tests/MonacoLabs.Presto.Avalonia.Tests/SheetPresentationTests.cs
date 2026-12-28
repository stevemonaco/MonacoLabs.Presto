using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Prebuilt;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// A <see cref="Sheet"/> presented anchored: a 0/100/200 bottom sheet in a 200x200 window whose content opens in a flyout
/// at a button in the top left corner.
/// </summary>
public sealed class SheetPresentationTests : CompositorTestBase
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpeningAnAnchoredSheetShowsItsContentInAFlyoutAtTheAnchorAndLeavesThePanelHidden(bool ownFlyout)
    {
        var stage = Stage(ownFlyout ? new Flyout() : null);

        stage.Sheet.IsOpen = true;
        Tick();

        var presenter = stage.Content.FindAncestorOfType<FlyoutPresenter>();
        Assert.NotNull(presenter);
        Assert.NotNull(Extent(stage.Window, Colors.Lime));
        if (ownFlyout)
            Assert.Same(stage.Anchor, stage.Flyout!.Target);
        Assert.False(Panel(stage.Sheet).IsVisible);
        Assert.False(Strip(stage.Sheet).IsVisible);
        Assert.False(Scrim(stage.Sheet).IsHitTestVisible);
        Assert.Equal(1, stage.Sheet.DetentIndex);
        AssertSynced(stage.Sheet);
    }

    [AvaloniaTheory]
    [InlineData("light")]
    [InlineData("escape")]
    [InlineData("hide")]
    [InlineData("isOpen")]
    public void ClosingTheFlyoutClosesTheSheetAndReturnsTheContentToThePanel(string path)
    {
        var stage = Stage(new Flyout());
        stage.Sheet.IsOpen = true;
        Tick();

        if (path == "isOpen")
            stage.Sheet.IsOpen = false;
        else
            Dismiss(stage.Window, stage.Content.FindAncestorOfType<FlyoutPresenter>()!, path, stage.Flyout!.Hide);
        Tick();

        Assert.False(stage.Flyout!.IsOpen);
        Assert.False(stage.Sheet.IsOpen);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent?.Parent);
        Assert.False(Panel(stage.Sheet).IsVisible);
        AssertSynced(stage.Sheet);
    }

    [AvaloniaTheory]
    [InlineData("light")]
    [InlineData("isOpen")]
    public void APopoverCloseOnTheFlyoutPlaysWithTheContentBeforeItReturns(string path)
    {
        var flyout = new Flyout();
        Popover.SetClose(flyout, Recipes.FadeOut(duration: 200, ease: "linear"));
        var stage = Stage(flyout);
        stage.Sheet.IsOpen = true;
        Tick();
        var presenter = stage.Content.FindAncestorOfType<FlyoutPresenter>()!;

        if (path == "isOpen")
            stage.Sheet.IsOpen = false;
        else
            Dismiss(stage.Window, presenter, path, flyout.Hide);
        Tick();
        Frames.Advance(100, 16);

        Assert.True(flyout.IsOpen);
        Assert.InRange(presenter.Opacity, .3, .7);
        Assert.Same(presenter, stage.Content.FindAncestorOfType<FlyoutPresenter>());
        Assert.NotNull(Extent(stage.Window, Colors.Lime));

        RunUntil(() => !flyout.IsOpen);

        Assert.False(stage.Sheet.IsOpen);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent?.Parent);
        AssertSynced(stage.Sheet);
    }

    [AvaloniaTheory]
    [InlineData("light", false)]
    [InlineData("escape", false)]
    [InlineData("hide", false)]
    [InlineData("isOpen", false)]
    [InlineData("isOpen", true)]
    [InlineData("detach", true)]
    public void ClosedIsRaisedOnceTheFlyoutHasClosed(string path, bool withClose)
    {
        var (stage, presenter) = OpenStage(withClose);
        var closed = 0;
        stage.Sheet.Closed += (_, _) =>
        {
            closed++;
            Assert.False(stage.Sheet.IsOpen);
            Assert.Same(Panel(stage.Sheet), stage.Content.Parent?.Parent);
        };

        if (path is "isOpen" or "detach")
            stage.Sheet.IsOpen = false;
        else
            Dismiss(stage.Window, presenter, path, stage.Flyout!.Hide);
        Tick();
        Assert.Equal(withClose ? 0 : 1, closed);
        if (path == "detach")
            ((Panel)stage.Window.Content!).Children.Remove(stage.Sheet);
        else
            Settle(() => !stage.Flyout!.IsOpen);
        Tick();

        Assert.Equal(1, closed);
        Frames.Advance(3000, 20);
        Tick();
        Assert.Equal(1, closed);
    }

    [AvaloniaTheory]
    [InlineData("anchor")]
    [InlineData("edge")]
    [InlineData("anchored")]
    [InlineData("reopen")]
    public void AFlyoutThatClosesOrOpensUnderAnOpenSheetRaisesNoClosed(string how)
    {
        var (stage, _) = OpenStage(withClose: true);
        if (how == "anchored")
        {
            stage.Sheet.Presentation = SheetPresentation.Edge;
            RunUntil(() => !stage.Flyout!.IsOpen);
            Tick();
        }
        var closed = 0;
        stage.Sheet.Closed += (_, _) => closed++;

        switch (how)
        {
            case "anchor":
                var other = new Button { Width = 60, Height = 30 };
                ((Panel)stage.Window.Content!).Children.Add(other);
                Tick();
                stage.Sheet.Anchor = other;
                break;
            case "edge":
                stage.Sheet.Presentation = SheetPresentation.Edge;
                break;
            case "anchored":
                stage.Sheet.Presentation = SheetPresentation.Anchored;
                break;
            default:
                stage.Sheet.IsOpen = false;
                stage.Sheet.IsOpen = true;
                break;
        }
        Frames.Advance(3000, 20);
        Tick();

        Assert.Equal((true, 0), (stage.Sheet.IsOpen, closed));
        Assert.Equal(how != "edge", stage.Flyout!.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData("isOpen")]
    [InlineData("hide")]
    public void AClosedHandlerCanOpenAnAnchoredSheetAgain(string path)
    {
        var (stage, presenter) = OpenStage(withClose: false);
        var closed = 0;
        stage.Sheet.Closed += (_, _) =>
        {
            if (closed++ == 0)
                stage.Sheet.IsOpen = true;
        };

        if (path == "isOpen")
            stage.Sheet.IsOpen = false;
        else
            Dismiss(stage.Window, presenter, path, stage.Flyout!.Hide);
        Tick();

        Assert.Equal((1, true, true), (closed, stage.Sheet.IsOpen, stage.Flyout!.IsOpen));
        Assert.Same(stage.Anchor, stage.Flyout.Target);
        Assert.NotNull(stage.Content.FindAncestorOfType<FlyoutPresenter>());
    }

    [AvaloniaFact]
    public void ClosingTheWindowOverAnOpenFlyoutWithAnAnchoredPopoverCloseDoesNotThrow()
    {
        var flyout = new Flyout();
        Popover.SetClose(flyout, Popovers.PopoverOut());
        var stage = Stage(flyout);
        stage.Sheet.IsOpen = true;
        Tick();
        var host = stage.Content.FindAncestorOfType<OverlayPopupHost>()!;

        // Windows destroys a native popup before its owner, so the owner's close finds the presenter detached.
        ((Panel)host.GetVisualParent()!).Children.Remove(host);
        stage.Window.Close();
        Tick();

        Assert.False(flyout.IsOpen);
    }

    [AvaloniaFact]
    public void ReopenedWhileItsFlyoutClosesItShowsTheFlyoutAgainOnceClosed()
    {
        var flyout = new Flyout();
        Popover.SetClose(flyout, Recipes.FadeOut(duration: 200, ease: "linear"));
        var stage = Stage(flyout);
        var closed = 0;
        flyout.Closed += (_, _) => closed++;
        stage.Sheet.IsOpen = true;
        Tick();
        stage.Sheet.IsOpen = false;
        Frames.Advance(100, 16);

        stage.Sheet.IsOpen = true;
        RunUntil(() => closed == 1);
        Tick();

        Assert.True(flyout.IsOpen);
        Assert.Same(stage.Anchor, flyout.Target);
        Assert.True(stage.Sheet.IsOpen);
        Assert.NotNull(stage.Content.FindAncestorOfType<FlyoutPresenter>());
        Assert.False(Panel(stage.Sheet).IsVisible);
        AssertSynced(stage.Sheet);
    }

    [AvaloniaFact]
    public void ThePresentationDefaultsToTheEdge() => Assert.Equal(SheetPresentation.Edge, new Sheet().Presentation);

    [AvaloniaTheory]
    [InlineData("hidden")]
    [InlineData("null")]
    public void WithoutAVisibleAnchorItOpensAtItsEdge(string anchor)
    {
        var stage = Stage(new Flyout());
        if (anchor == "null")
            stage.Sheet.Anchor = null;
        else
            stage.Anchor.IsVisible = false;

        stage.Sheet.IsOpen = true;
        Tick();
        Frames.Advance(3000, 20);

        Assert.False(stage.Flyout!.IsOpen);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent?.Parent);
        Assert.True(stage.Content.IsEffectivelyVisible);
        Assert.Equal(100, stage.Sheet.Position.Value, 1);
        AssertSynced(stage.Sheet);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AnOpenSheetMovesBetweenItsEdgeAndItsFlyoutWhenThePresentationFlips(bool reduced, bool popover)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var flyout = new Flyout();
        if (popover)
            Popover.SetClose(flyout, Recipes.FadeOut(duration: 200, ease: "linear"));
        var stage = Stage(flyout);
        stage.Sheet.Presentation = SheetPresentation.Edge;
        stage.Sheet.DetentIndex = 2;
        Frames.Advance(3000, 20);
        Assert.Equal(200, stage.Sheet.Position.Value, 1);

        stage.Sheet.Presentation = SheetPresentation.Anchored;
        Tick();

        Assert.True(flyout.IsOpen);
        Assert.NotNull(stage.Content.FindAncestorOfType<FlyoutPresenter>());
        Assert.False(Panel(stage.Sheet).IsVisible);
        Assert.Equal(0, stage.Sheet.Position.Value, 1);
        Assert.Equal((1, true), (stage.Sheet.DetentIndex, stage.Sheet.IsOpen));

        stage.Sheet.Presentation = SheetPresentation.Edge;
        Tick();
        RunUntil(() => !flyout.IsOpen);
        stage.Window.UpdateLayout();

        Assert.Same(Panel(stage.Sheet), stage.Content.Parent?.Parent);
        Assert.True(Panel(stage.Sheet).IsVisible);
        Assert.Equal(100, stage.Sheet.Position.Value, 1);
        Assert.True(Scrim(stage.Sheet).IsHitTestVisible);
        Assert.Equal((1, true), (stage.Sheet.DetentIndex, stage.Sheet.IsOpen));
        Frames.Advance(3000, 20);
        Assert.Equal(100, stage.Sheet.Position.Value, 1);
    }

    [AvaloniaFact]
    public void EscapeOnAnAnchoredSheetIsLeftToItsFlyout()
    {
        var stage = Stage(new Flyout());
        var modal = new Modal { Content = new Border() };
        ((Panel)stage.Window.Content!).Children.Add(modal);
        modal.IsOpen = true;
        stage.Sheet.IsOpen = true;
        Tick();
        var escape = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = stage.Window };

        stage.Window.RaiseEvent(escape);

        Assert.False(escape.Handled);
        Assert.True(modal.IsOpen);
        Assert.True(stage.Sheet.IsOpen);

        Dismiss(stage.Window, stage.Content.FindAncestorOfType<FlyoutPresenter>()!, "escape", stage.Flyout!.Hide);
        Tick();

        Assert.False(stage.Sheet.IsOpen);
        Assert.True(modal.IsOpen);
        AssertSynced(stage.Sheet);
    }

    [AvaloniaFact]
    public void AnAnchoredSheetWithASingleDetentStaysClosed()
    {
        var stage = Stage(new Flyout());
        stage.Sheet.Detents = SheetDetents.Parse("0");

        stage.Sheet.IsOpen = true;
        Tick();

        Assert.False(stage.Flyout!.IsOpen);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent?.Parent);
        Assert.Equal(0, stage.Sheet.DetentIndex);
        AssertSynced(stage.Sheet);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStyleHidingTheAnchorWhileOpenMovesTheSheetToItsEdge(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var stage = Stage(new Flyout());
        stage.Window.Styles.Add(new Style(x => x.OfType<Panel>().Class("compact").Child().OfType<Button>()) { Setters = { new Setter(Visual.IsVisibleProperty, false) } });
        stage.Sheet.IsOpen = true;
        Tick();

        ((Panel)stage.Window.Content!).Classes.Add("compact");
        stage.Window.UpdateLayout();

        Assert.False(stage.Flyout!.IsOpen);
        Assert.True(stage.Sheet.IsOpen);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent?.Parent);
        Assert.Equal(100, stage.Sheet.Position.Value, 1);
        AssertSynced(stage.Sheet);
    }

    [AvaloniaFact]
    public void ChangingSheetAnchorWhileOpenMovesFlyout()
    {
        var flyout = new Flyout();
        var stage = Stage(flyout);
        var anchorB = new Button
        {
            Width = 60,
            Height = 30,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        ((Panel)stage.Window.Content!).Children.Add(anchorB);
        Tick();

        stage.Sheet.IsOpen = true;
        Tick();
        Assert.True(flyout.IsOpen);
        Assert.Same(stage.Anchor, flyout.Target);

        stage.Sheet.Anchor = anchorB;
        Tick();

        Assert.True(stage.Sheet.IsOpen);
        Assert.True(flyout.IsOpen);
        Assert.Same(anchorB, flyout.Target);
        Assert.Same(stage.Content, flyout.Content);
        AssertSynced(stage.Sheet);
    }

    [AvaloniaFact]
    public void DetachingAnOpenAnchoredSheetClosesItsFlyoutAndReleasesAnchorHandlers()
    {
        var (window, anchor) = PopupStage();

        var (detachedSheet, detachedFlyout) = OpenAndDetachAnchoredSheet(window, anchor);

        Frames.Advance(16);
        Tick();
        FlushAndCollect(window);

        Assert.False(detachedSheet.IsAlive, "a detached open anchored Sheet stayed rooted by its Anchor, Flyout, or TopLevel");
        Assert.False(detachedFlyout.IsAlive, "the detached Sheet's Flyout stayed rooted");
        GC.KeepAlive(window);
        GC.KeepAlive(anchor);
    }

    [AvaloniaFact]
    public void AClosedAnchoredSheetAttachedAgainWithItsAnchorKeepsItsEdgeStripHidden()
    {
        var stage = Stage(new Flyout());
        Assert.False(Strip(stage.Sheet).IsVisible);
        var page = stage.Window.Content;

        stage.Window.Content = null;
        stage.Window.Content = page;
        Tick();

        Assert.False(Strip(stage.Sheet).IsVisible);
    }

    [AvaloniaFact]
    public void AnOpenAnchoredSheetPresentsAgainWhenItIsAttachedAgain()
    {
        var (window, anchor) = PopupStage();
        var flyout = new Flyout();
        var content = Lime();
        var sheet = new Sheet
        {
            Detents = SheetDetents.Parse("0,0.5,1"),
            Content = content,
            Presentation = SheetPresentation.Anchored,
            Anchor = anchor,
            Flyout = flyout,
        };
        var host = (Panel)window.Content!;
        host.Children.Add(sheet);
        Tick();
        sheet.IsOpen = true;
        Tick();

        host.Children.Remove(sheet);
        Tick();
        Assert.True(sheet.IsOpen);
        Assert.False(flyout.IsOpen);

        host.Children.Add(sheet);
        Tick();

        Assert.True(sheet.IsOpen);
        Assert.True(flyout.IsOpen);
        Assert.Same(content, flyout.Content);
        Assert.False(Panel(sheet).IsVisible);

        sheet.IsOpen = false;
        Tick();
        Assert.False(flyout.IsOpen);
        Assert.Same(Panel(sheet), content.Parent?.Parent);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Sheet, WeakReference Flyout) OpenAndDetachAnchoredSheet(Window window, Button anchor)
    {
        var flyout = new Flyout();
        var content = Lime();
        var sheet = new Sheet
        {
            Detents = SheetDetents.Parse("0,0.5,1"),
            EdgeSwipe = 20,
            Content = content,
            Presentation = SheetPresentation.Anchored,
            Anchor = anchor,
            Flyout = flyout,
        };
        var host = (Panel)window.Content!;
        host.Children.Add(sheet);
        Tick();

        sheet.IsOpen = true;
        Tick();
        Assert.True(flyout.IsOpen);
        Assert.Same(content, flyout.Content);

        host.Children.Remove(sheet);
        Tick();

        Assert.False(flyout.IsOpen);
        Assert.Null(flyout.Content);
        Assert.Same(Panel(sheet), content.Parent?.Parent);

        anchor.IsVisible = false;
        window.UpdateLayout();
        anchor.IsVisible = true;
        window.UpdateLayout();
        Assert.False(flyout.IsOpen);

        return (new WeakReference(sheet), new WeakReference(flyout));
    }

    [AvaloniaTheory]
    [InlineData("isOpen", false)]
    [InlineData("isOpen", true)]
    [InlineData("light", false)]
    public void ItsContentLeavesInTheFlyoutBeforeItReturnsToThePanel(string path, bool withClose)
    {
        var (root, rows) = LeavingRows();
        var flyout = new Flyout();
        if (withClose)
            Popover.SetClose(flyout, Recipes.FadeOut(duration: 160, ease: "linear"));
        var stage = Stage(flyout, root);
        stage.Sheet.IsOpen = true;
        Tick();
        var presenter = root.FindAncestorOfType<FlyoutPresenter>()!;

        if (path == "isOpen")
            stage.Sheet.IsOpen = false;
        else
            Dismiss(stage.Window, presenter, path, flyout.Hide);
        Run(16);

        Assert.True(flyout.IsOpen);
        Assert.Same(presenter, root.FindAncestorOfType<FlyoutPresenter>());
        Assert.Equal(0, rows[1].Opacity);
        Assert.InRange(rows[0].Opacity, .2, .9);
        Assert.Equal(1, presenter.Opacity);

        RunUntil(() => !flyout.IsOpen);
        Assert.Same(Panel(stage.Sheet), root.Parent?.Parent);
        AssertSynced(stage.Sheet);
        Assert.False(stage.Sheet.IsOpen);
        AssertAtRest(rows);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReopenedOrFlippedToItsEdgeWhileItsContentLeavesItEndsUpOpenAndAtRest(bool flip)
    {
        var (root, rows) = LeavingRows();
        var flyout = new Flyout();
        var stage = Stage(flyout, root);
        var closed = 0;
        flyout.Closed += (_, _) => closed++;
        stage.Sheet.IsOpen = true;
        Tick();

        if (flip)
            stage.Sheet.Presentation = SheetPresentation.Edge;
        else
            stage.Sheet.IsOpen = false;
        Run(6);
        Assert.InRange(rows[1].Opacity, .2, .8);
        stage.Sheet.IsOpen = true;
        RunUntil(() => closed == 1);
        Tick();

        Assert.Equal(!flip, flyout.IsOpen);
        Assert.Equal(flip, Panel(stage.Sheet).IsVisible);
        Assert.Equal(flip ? 100 : 0, stage.Sheet.Position.Value, 1);
        Assert.True(root.IsEffectivelyVisible);
        Assert.True(stage.Sheet.IsOpen);
        AssertAtRest(rows);
    }

    [AvaloniaFact]
    public void ReopenedAnchoredWhileItsContentLeavesAtTheEdgeTheFlyoutShowsItAtRest()
    {
        var (root, rows) = LeavingRows();
        var flyout = new Flyout();
        var stage = Stage(flyout, root);
        stage.Sheet.Presentation = SheetPresentation.Edge;
        stage.Sheet.IsOpen = true;
        Frames.Advance(3000, 20);
        stage.Sheet.IsOpen = false;
        Run(6);
        Assert.InRange(rows[1].Opacity, .2, .8);

        stage.Sheet.Presentation = SheetPresentation.Anchored;
        stage.Sheet.IsOpen = true;
        Run(60);

        Assert.True(flyout.IsOpen);
        Assert.False(Panel(stage.Sheet).IsVisible);
        Assert.True(root.IsEffectivelyVisible);
        AssertAtRest(rows);
    }

    [AvaloniaTheory]
    [InlineData("detach")]
    [InlineData("reduced")]
    [InlineData("reduce all")]
    public void DetachedMidCloseOrReducedTheContentReturnsAtOnceAndAtRest(string how)
    {
        var (root, rows) = LeavingRows();
        var flyout = new Flyout();
        var stage = Stage(flyout, root);
        stage.Sheet.IsOpen = true;
        Tick();
        Presto.Defaults.ReducedMotion = how == "reduced";
        Presto.Defaults.ReduceAll = how == "reduce all";

        stage.Sheet.IsOpen = false;
        if (how == "detach")
        {
            Run(6);
            Assert.InRange(rows[1].Opacity, .2, .8);
            ((Panel)stage.Window.Content!).Children.Remove(stage.Sheet);
        }

        Assert.False(flyout.IsOpen);
        Assert.Same(Panel(stage.Sheet), root.Parent?.Parent);
        Assert.Empty(Ghosts(stage.Window));
        AssertAtRest(rows);
    }

    [AvaloniaTheory]
    [InlineData("light", DismissReason.Scrim, false)]
    [InlineData("light", DismissReason.Scrim, true)]
    [InlineData("escape", DismissReason.Escape, false)]
    [InlineData("escape", DismissReason.Escape, true)]
    public void DismissingItsFlyoutRaisesDismissingOnceThenCloses(string path, DismissReason reason, bool withClose)
    {
        var (stage, presenter) = OpenStage(withClose);
        var heard = new List<DismissReason>();
        stage.Sheet.Dismissing += (_, e) => heard.Add(e.Reason);

        Dismiss(stage.Window, presenter, path, stage.Flyout!.Hide);
        Run(3);
        Assert.Equal(withClose, stage.Flyout.IsOpen);
        if (withClose)
            Dismiss(stage.Window, presenter, path, stage.Flyout.Hide);
        RunUntil(() => !stage.Flyout.IsOpen);

        Assert.False(stage.Sheet.IsOpen);
        Assert.Equal([reason], heard);
    }

    [AvaloniaTheory]
    [InlineData("light", false, false)]
    [InlineData("light", false, true)]
    [InlineData("light", true, false)]
    [InlineData("light", true, true)]
    [InlineData("escape", false, false)]
    [InlineData("escape", false, true)]
    [InlineData("escape", true, false)]
    [InlineData("escape", true, true)]
    public void ARefusedDismissalKeepsItsFlyoutOpenAndPlaysRefusalEachTime(string path, bool withClose, bool canDismiss)
    {
        var (stage, presenter) = OpenStage(withClose);
        stage.Sheet.CanDismiss = canDismiss;
        var (refuse, raised) = (true, 0);
        stage.Sheet.Dismissing += (_, e) =>
        {
            raised++;
            e.Cancel = refuse;
        };
        stage.Sheet.Refusal = Presto.Build().X(100).Duration(160).Ease("linear");

        for (var i = 1; i <= 2; i++)
        {
            Dismiss(stage.Window, presenter, path, stage.Flyout!.Hide);
            Run(6);

            Assert.True(stage.Flyout.IsOpen);
            Assert.True(stage.Flyout.Popup.IsOpen);
            Assert.True(stage.Sheet.IsOpen);
            Assert.Equal(canDismiss ? i : 0, raised);
            Assert.InRange(X(stage.Content), 40, 80);
            Assert.Equal(1, presenter.Opacity);
            Run(12);
            AssertNothingLeft(stage.Content);
        }

        (refuse, stage.Sheet.CanDismiss) = (false, true);
        Dismiss(stage.Window, presenter, path, stage.Flyout!.Hide);
        RunUntil(() => !stage.Flyout.IsOpen);
        Assert.False(stage.Sheet.IsOpen);
        Tick();
        Assert.Null(Extent(stage.Window, Colors.Lime));
    }

    [AvaloniaTheory]
    [InlineData("isOpen", false)]
    [InlineData("isOpen", true)]
    [InlineData("hide", false)]
    [InlineData("hide", true)]
    public void ClosingAnAnchoredSheetInCodeAsksNothingEvenAfterARefusal(string path, bool withClose)
    {
        var (stage, presenter) = OpenStage(withClose);
        stage.Sheet.CanDismiss = false;
        stage.Sheet.Refusal = Presto.Build().X(100).Duration(160).Ease("linear");
        Dismiss(stage.Window, presenter, "escape", stage.Flyout!.Hide);
        Run(4);
        stage.Sheet.CanDismiss = true;
        var raised = 0;
        stage.Sheet.Dismissing += (_, e) =>
        {
            raised++;
            e.Cancel = true;
        };

        if (path == "isOpen")
            stage.Sheet.IsOpen = false;
        else
            stage.Flyout.Hide();
        Assert.Equal(0, X(stage.Content));
        RunUntil(() => !stage.Flyout.IsOpen);

        Assert.False(stage.Sheet.IsOpen);
        Assert.Equal(0, raised);
        Tick();
        Assert.Null(Extent(stage.Window, Colors.Lime));
    }

    [AvaloniaTheory]
    [InlineData("anchor")]
    [InlineData("sheet")]
    [InlineData("window")]
    [InlineData("popup")]
    public void AFlyoutClosedByALeavingElementAsksNothing(string leaving)
    {
        var (stage, _) = OpenStage(withClose: false);
        var raised = 0;
        stage.Sheet.Dismissing += (_, e) =>
        {
            raised++;
            e.Cancel = true;
        };

        if (leaving == "popup")
        {
            // Windows destroys a native popup before its owner, whose lost focus then closes the popup as light dismiss does.
            var host = stage.Content.FindAncestorOfType<OverlayPopupHost>()!;
            ((Panel)host.GetVisualParent()!).Children.Remove(host);
            Press(stage.Window, new Point(150, 150));
        }
        if (leaving is "window" or "popup")
            stage.Window.Close();
        else
            ((Panel)stage.Window.Content!).Children.Remove(leaving == "anchor" ? stage.Anchor : stage.Sheet);
        Run(2);

        Assert.False(stage.Flyout!.IsOpen);
        Assert.Equal(0, raised);
    }

    [AvaloniaTheory]
    [InlineData("light", false)]
    [InlineData("light", true)]
    [InlineData("escape", false)]
    [InlineData("escape", true)]
    public void ADismissingHandlerThatClosesAnAnchoredSheetClosesItWhetherOrNotItCancels(string path, bool withClose)
    {
        var (stage, presenter) = OpenStage(withClose);
        var raised = 0;
        stage.Sheet.Dismissing += (_, e) =>
        {
            raised++;
            stage.Sheet.IsOpen = false;
            e.Cancel = true;
        };

        Dismiss(stage.Window, presenter, path, stage.Flyout!.Hide);
        RunUntil(() => !stage.Flyout.IsOpen);

        Assert.False(stage.Sheet.IsOpen);
        Assert.Equal(1, raised);
        Assert.False(stage.Flyout.Popup.IsOpen);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent?.Parent);

        stage.Sheet.IsOpen = true;
        Tick();
        Dismiss(stage.Window, stage.Content.FindAncestorOfType<FlyoutPresenter>()!, path, stage.Flyout.Hide);
        Assert.Equal(2, raised);
    }

    [AvaloniaFact]
    public void AModalOpeningOverAnAnchoredSheetThatRefusesClosesItsFlyoutAndAsksNothing()
    {
        var (stage, _) = OpenStage(withClose: true);
        var raised = 0;
        stage.Sheet.CanDismiss = false;
        stage.Sheet.Dismissing += (_, _) => raised++;
        stage.Sheet.Refusal = Presto.Build().X(100).OnBegin(_ => raised++);
        var modal = new Modal { Content = new Border() };
        ((Panel)stage.Window.Content!).Children.Add(modal);

        modal.IsOpen = true;
        RunUntil(() => !stage.Flyout!.IsOpen);

        Assert.False(stage.Sheet.IsOpen);
        Assert.True(modal.IsOpen);
        Assert.Equal(0, raised);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent?.Parent);
    }

    [AvaloniaFact]
    public void AnAnchoredSheetLeavesTheAutomationTreeToItsFlyout()
    {
        var flyout = new Flyout();
        Popover.SetClose(flyout, Recipes.FadeOut(duration: 200, ease: "linear"));
        var inside = new Button();
        var stage = Stage(flyout, inside);
        AssertExposed(sheet: false, content: false);

        stage.Sheet.IsOpen = true;
        Tick();
        AssertExposed(sheet: false, content: true);

        stage.Sheet.Presentation = SheetPresentation.Edge;
        Tick();
        AssertExposed(sheet: false, content: true);
        RunUntil(() => !flyout.IsOpen);
        AssertExposed(sheet: true, content: true);
        Assert.Equal(AutomationControlType.Window, AutomationTree.Peer(stage.Sheet).GetAutomationControlType());

        stage.Sheet.Presentation = SheetPresentation.Anchored;
        Tick();
        AssertExposed(sheet: false, content: true);

        stage.Sheet.IsOpen = false;
        RunUntil(() => !flyout.IsOpen);
        AssertExposed(sheet: false, content: false);

        void AssertExposed(bool sheet, bool content) =>
            Assert.Equal((sheet, content), (AutomationTree.Exposes(stage.Window, stage.Sheet), AutomationTree.Exposes(stage.Window, inside)));
    }
    private sealed record Staged(Window Window, Button Anchor, Sheet Sheet, Flyout? Flyout, Control Content);

    private static void AssertSynced(Sheet sheet) => Assert.Equal(sheet.DetentIndex > 0, sheet.IsOpen);

    private static Border Scrim(Sheet sheet) => sheet.GetVisualChildren().OfType<Border>().First();

    private static Decorator Panel(Sheet sheet) => sheet.GetVisualChildren().OfType<Decorator>().Single(d => d is not Border);

    private static Border Strip(Sheet sheet) => sheet.GetVisualChildren().OfType<Border>().Last();

    private static (Staged Stage, FlyoutPresenter Presenter) OpenStage(bool withClose)
    {
        var flyout = new Flyout();
        if (withClose)
            Popover.SetClose(flyout, Recipes.FadeOut(duration: 160, ease: "linear"));
        var stage = Stage(flyout);
        stage.Sheet.IsOpen = true;
        Tick();
        return (stage, stage.Content.FindAncestorOfType<FlyoutPresenter>()!);
    }

    private static Staged Stage(Flyout? flyout, Control? content = null)
    {
        var (window, anchor) = PopupStage();
        content ??= Lime();
        var sheet = new Sheet
        {
            Detents = SheetDetents.Parse("0,0.5,1"),
            EdgeSwipe = 20,
            Content = content,
            Presentation = SheetPresentation.Anchored,
            Anchor = anchor,
            Flyout = flyout,
        };
        ((Panel)window.Content!).Children.Add(sheet);
        Tick();
        return new(window, anchor, sheet, flyout, content);
    }
}
