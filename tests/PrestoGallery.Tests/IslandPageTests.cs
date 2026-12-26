using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class IslandPageTests
{
    private static readonly string[] States = ["Timer", "Call", "Track", "Player", "Idle"];

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryButtonTakesTheIslandToItsStatesNaturalSizeAndStopsTheAutomaticRun(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open();
        var island = page.GetControl<MorphSurface>("Island");
        var idle = island.Bounds.Size;
        HashSet<Size> sizes = [];

        foreach (var state in States)
        {
            Press(page, window, state);
            var early = island.Bounds.Size;
            // Longer than the automatic run holds a state.
            TestFrames.Tick(250);

            AssertAtRest(island);
            Assert.Equal(reduced, early == island.Bounds.Size);
            sizes.Add(island.Bounds.Size);
        }

        Assert.Equal(States.Length, sizes.Count);
        Assert.Equal(idle, island.Bounds.Size);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAutomaticRunGoesThroughEveryStateAndAroundAgain(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open();
        var island = page.GetControl<MorphSurface>("Island");
        HashSet<Size> sizes = [];

        // Nine states, and the first two again.
        for (var i = 0; i < 11; i++)
        {
            var before = island.Content;
            Assert.True(SceneHarness.Pump(() => island.Content != before, 250).Result);
            TestFrames.Tick(65);
            var size = ((Control)island.Content!).DesiredSize;
            Assert.Equal(size.Width, island.Bounds.Width, .01);
            Assert.Equal(size.Height, island.Bounds.Height, .01);
            sizes.Add(size);
        }

        Assert.Equal(9, sizes.Count);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Unlock", 1)]
    [InlineData("Upload", 2)]
    public void AChosenUnlockOrUploadGoesOnToItsOutcomeAndRests(string state, int changes)
    {
        var (page, window) = Open();
        var island = page.GetControl<MorphSurface>("Island");
        var idle = island.Bounds.Size;
        Press(page, window, state);

        for (var i = 0; i < changes; i++)
        {
            var before = island.Content;
            Assert.True(SceneHarness.Pump(() => island.Content != before, 250).Result);
        }
        var last = island.Content;
        TestFrames.Tick(250);

        Assert.Same(last, island.Content);
        Assert.Equal(idle, island.Bounds.Size);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAnsweredCallGoesOnUntilItIsHungUpAndADeclinedOneEnds(bool answered)
    {
        var (page, window) = Open();
        var island = page.GetControl<MorphSurface>("Island");
        var idle = island.Bounds.Size;
        Press(page, window, "Call");
        TestFrames.Tick(120);

        if (answered)
        {
            PressInside("Accept");
            TestFrames.Tick(250);
            Assert.NotEqual(idle, island.Bounds.Size);
        }
        PressInside(answered ? "HangUp" : "Decline");
        TestFrames.Tick(120);

        Assert.Equal(idle, island.Bounds.Size);
        SceneHarness.Close(window);

        void PressInside(string name) =>
            SceneHarness.Click(window, island.GetVisualDescendants().OfType<Button>().Single(control => control.Name == name));
    }

    [AvaloniaFact]
    public void ATapOpensAndClosesThePlayerButOneOnItsButtonPausesTheSongInBoth()
    {
        var (page, window) = Open();
        var island = page.GetControl<MorphSurface>("Island");
        Press(page, window, "Track");
        TestFrames.Tick(120);
        var small = island.Bounds.Size;
        Assert.True(Advances() && Bounces());

        SceneHarness.Click(window, island);
        TestFrames.Tick(120);
        var large = island.Bounds.Size;
        Assert.True(large.Height > small.Height * 3);

        SceneHarness.Click(window, island.GetVisualDescendants().OfType<Button>().Single());
        TestFrames.Tick(60);
        Assert.Equal(large, island.Bounds.Size);
        Assert.False(page.IsPlaying || Advances() || Bounces());

        SceneHarness.Click(window, SceneHarness.Slot(island, window).TopLeft + new Vector(60, 60));
        TestFrames.Tick(120);
        Assert.Equal(small, island.Bounds.Size);
        Assert.False(Bounces());
        SceneHarness.Close(window);

        bool Advances()
        {
            var before = page.Played;
            TestFrames.Tick(40);
            return page.Played > before;
        }

        bool Bounces()
        {
            var bar = island.GetVisualDescendants().OfType<Equalizer>().Single().Children[0];
            var before = SceneHarness.At(bar, "ScaleY");
            TestFrames.Tick(7);
            return SceneHarness.At(bar, "ScaleY") != before;
        }
    }

    [AvaloniaFact]
    public void TheClockStaysClearOfThePlayer()
    {
        var (page, window) = Open();
        Press(page, window, "Player");
        TestFrames.Tick(120);

        var (clock, island) = (page.GetControl<StackPanel>("Clock"), page.GetControl<MorphSurface>("Island"));
        Assert.True(clock.TranslatePoint(default, window)!.Value.Y > island.TranslatePoint(new Point(0, island.Bounds.Height), window)!.Value.Y);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, "Cancel")]
    [InlineData(false, "Send")]
    public void TheButtonOpensIntoAFormThatTakesTheFocusAndGivesItBack(bool reduced, string? closeWith)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open();
        var invite = page.GetControl<MorphSurface>("Invite");
        var closed = invite.Bounds.Size;

        SceneHarness.Click(window, invite);
        Assert.Same(invite.GetLogicalDescendants().OfType<TextBox>().First(), window.FocusManager!.GetFocusedElement());
        TestFrames.Tick(120);
        AssertAtRest(invite);
        Assert.True(invite.Bounds.Height > closed.Height * 3);

        if (closeWith is null)
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        else
            SceneHarness.Click(window, invite.GetLogicalDescendants().OfType<Button>().Single(button => closeWith.Equals(button.Content)));
        Assert.Same(invite.Content, window.FocusManager!.GetFocusedElement());
        TestFrames.Tick(120);
        AssertAtRest(invite);
        Assert.Equal(closed, invite.Bounds.Size);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LeavingMidMorphLeavesNothingRunningAndComingBackStartsAfresh()
    {
        var (page, window) = Open();
        var island = page.GetControl<MorphSurface>("Island");
        Press(page, window, "Upload");
        TestFrames.Tick(8);
        var upload = island.Content;

        ((ContentControl)page.Parent!).Content = null;
        // The engine drops what was canceled on its next tick.
        TestFrames.Tick(2);
        Assert.False(Presto.Engine.IsRunning);
        TestFrames.Tick(250);
        Assert.Same(upload, island.Content);

        window.Content = page;
        TestFrames.Tick(5);
        Assert.NotSame(upload, island.Content);
        Assert.True(page.GetControl<CheckBox>("AutoBox").IsChecked);
        AssertAtRest(island);
        SceneHarness.Close(window);
    }

    private static (IslandPage Page, Window Window) Open()
    {
        var page = new IslandPage();
        return (page, SceneHarness.Show(page, 1000, 900, frames: 5));
    }

    private static void Press(IslandPage page, Window window, string state) =>
        SceneHarness.Click(window, page.GetControl<WrapPanel>("States").Children.Cast<Button>().Single(button => state.Equals(button.Content)));

    // One content, at its natural size, on a surface with the look its root asks for.
    private static void AssertAtRest(MorphSurface surface)
    {
        var content = (Control)surface.Content!;
        Assert.Equal(content.DesiredSize, surface.Bounds.Size);
        var shape = (Border)surface.GetVisualChildren().Single();
        Assert.Equal(1, Assert.Single(shape.Child!.GetVisualChildren()).Opacity);
        Assert.Equal((MorphSurface.GetSurfaceBackground(content) ?? surface.Background, MorphSurface.GetSurfaceBoxShadow(content) ?? surface.BoxShadow),
            (shape.Background, shape.BoxShadow));
        var half = Math.Min(surface.Bounds.Width, surface.Bounds.Height) / 2;
        Assert.Equal(Math.Min(half, (MorphSurface.GetSurfaceCornerRadius(content) ?? surface.CornerRadius).TopLeft), shape.CornerRadius.TopLeft);
    }
}
