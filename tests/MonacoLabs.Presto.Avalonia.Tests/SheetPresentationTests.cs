using System.Runtime.CompilerServices;
using Avalonia;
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
        if (ownFlyout) Assert.Same(stage.Anchor, stage.Flyout!.Target);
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

        if (path == "isOpen") stage.Sheet.IsOpen = false;
        else Dismiss(stage.Window, stage.Content.FindAncestorOfType<FlyoutPresenter>()!, path, stage.Flyout!.Hide);
        Tick();

        Assert.False(stage.Flyout!.IsOpen);
        Assert.False(stage.Sheet.IsOpen);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent);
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

        if (path == "isOpen") stage.Sheet.IsOpen = false;
        else Dismiss(stage.Window, presenter, path, flyout.Hide);
        Tick();
        Frames.Advance(100, 16);

        Assert.True(flyout.IsOpen);
        Assert.InRange(presenter.Opacity, .3, .7);
        Assert.Same(presenter, stage.Content.FindAncestorOfType<FlyoutPresenter>());
        Assert.NotNull(Extent(stage.Window, Colors.Lime));

        RunUntil(() => !flyout.IsOpen);

        Assert.False(stage.Sheet.IsOpen);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent);
        AssertSynced(stage.Sheet);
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
        if (anchor == "null") stage.Sheet.Anchor = null;
        else stage.Anchor.IsVisible = false;

        stage.Sheet.IsOpen = true;
        Tick();
        Frames.Advance(3000, 20);

        Assert.False(stage.Flyout!.IsOpen);
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent);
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
        if (popover) Popover.SetClose(flyout, Recipes.FadeOut(duration: 200, ease: "linear"));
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

        Assert.Same(Panel(stage.Sheet), stage.Content.Parent);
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
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent);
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
        Assert.Same(Panel(stage.Sheet), stage.Content.Parent);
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
        Assert.Same(Panel(sheet), content.Parent);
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
        Assert.Same(Panel(sheet), content.Parent);

        anchor.IsVisible = false;
        window.UpdateLayout();
        anchor.IsVisible = true;
        window.UpdateLayout();
        Assert.False(flyout.IsOpen);

        return (new WeakReference(sheet), new WeakReference(flyout));
    }

    private sealed record Staged(Window Window, Button Anchor, Sheet Sheet, Flyout? Flyout, Border Content);

    private static void AssertSynced(Sheet sheet) => Assert.Equal(sheet.DetentIndex > 0, sheet.IsOpen);

    private static Border Scrim(Sheet sheet) => sheet.GetVisualChildren().OfType<Border>().First();

    private static Decorator Panel(Sheet sheet) => sheet.GetVisualChildren().OfType<Decorator>().Single(d => d is not Border);

    private static Border Strip(Sheet sheet) => sheet.GetVisualChildren().OfType<Border>().Last();

    private static Staged Stage(Flyout? flyout)
    {
        var (window, anchor) = PopupStage();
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
        ((Panel)window.Content!).Children.Add(sheet);
        Tick();
        return new(window, anchor, sheet, flyout, content);
    }
}
