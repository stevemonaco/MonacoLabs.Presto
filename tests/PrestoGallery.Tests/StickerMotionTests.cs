using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase;
using Path = Avalonia.Controls.Shapes.Path;

namespace PrestoGallery.Tests;

public sealed class StickerMotionTests
{
    [AvaloniaTheory]
    [InlineData("Leaf")]
    [InlineData("Flame")]
    [InlineData("Sun")]
    public async Task APlayEndsWithEveryLayerAtRestAndComplete(string name)
    {
        var (sticker, surface, window) = Show(name);

        _ = sticker.Play(surface);
        TestFrames.Tick(6);
        Assert.NotEqual(1, SceneHarness.At(sticker, "Scale"));
        await SceneHarness.Settle(400);

        AssertAtRest(sticker, surface);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Leaf")]
    [InlineData("Flame")]
    public void WhatAnswersTheContactStartsOnItsLabelAsTheDiscTouchesDown(string name)
    {
        var (sticker, surface, window) = Show(name);

        var timeline = sticker.Play(surface);
        var contact = timeline.Labels["contact"];
        Control[] answers = name == "Flame" ? [sticker.Ring, sticker.IconStroke, sticker.RingOut, surface] : [sticker.Ring, sticker.IconStroke];

        Assert.All(answers, layer => Assert.Contains(Presto.GetAnimations(layer), child => child.Offset + child.Delay == contact));
        timeline.Pause().Seek(contact - 20, muteCallbacks: true);
        Assert.NotInRange(SceneHarness.At(sticker, "Scale"), .95, 1.05);
        timeline.Seek(contact, muteCallbacks: true);
        Assert.Equal(1, SceneHarness.At(sticker, "Scale"), .02);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Leaf")]
    [InlineData("Flame")]
    [InlineData("Sun")]
    public void EveryLayerStartsHiddenOnTheFirstFrame(string name)
    {
        var (sticker, surface, window) = Show(name);

        _ = sticker.Play(surface);
        TestFrames.Tick();

        Assert.All(new[] { sticker.Ring, sticker.IconStroke }, line => Assert.Equal(new[] { 0d, 0 }, Presto.Get(line, "Draw")));
        Assert.Equal(0, sticker.Icon.Opacity);
        Assert.Equal(0, sticker.RingOut.Opacity);
        Assert.Equal(0, sticker.Rays.Opacity);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Leaf", 12)]
    [InlineData("Flame", 22)]
    [InlineData("Sun", 40)]
    public async Task PlayingAgainHalfwayStartsCleanAndEndsTheSame(string name, int frames)
    {
        var (sticker, surface, window) = Show(name);

        _ = sticker.Play(surface);
        TestFrames.Tick(frames);
        _ = sticker.Play(surface);
        TestFrames.Tick();

        Assert.Equal(0, sticker.Icon.Opacity);
        Assert.Equal(0, sticker.Rays.Opacity);
        Assert.Equal(0, SceneHarness.At(surface));
        Assert.Equal(new[] { 0d, 0 }, Presto.Get(sticker.Ring, "Draw"));
        await SceneHarness.Settle(400);
        AssertAtRest(sticker, surface);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Leaf", 5)]
    [InlineData("Flame", 20)]
    [InlineData("Sun", 40)]
    public async Task FinishingEarlyLeavesTheSameRestAndNothingRunning(string name, int frames)
    {
        var (sticker, surface, window) = Show(name);
        _ = sticker.Play(surface);
        TestFrames.Tick(frames);
        Assert.Equal(name == "Sun", SceneHarness.ParticleOverlays(sticker).Length > 0);

        sticker.Finish();

        AssertAtRest(sticker, surface);
        TestFrames.Tick(10);
        Assert.False(CompositorClock.IsAnimating());
        await SceneHarness.Settle(100);
        Assert.False(Presto.Engine.IsRunning);
        Assert.Empty(SceneHarness.ParticleOverlays(sticker));
        AssertAtRest(sticker, surface);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Sun", "Moon")]
    [InlineData("Moon", "Sun")]
    public async Task AGrandIconMorphsIntoTheOtherAndAReplayStartsFromItsOwn(string name, string other)
    {
        var (sticker, surface, window) = Show(name);
        _ = sticker.Play(surface).Call(_ => sticker.Morph());
        await SceneHarness.Settle(400);

        Assert.Same(Kind(other).Outline, sticker.Icon.Data);
        Assert.False(sticker.IconStroke.IsVisible);
        _ = sticker.Play(surface);
        Assert.Same(Kind(name).Outline, sticker.Icon.Data);
        await SceneHarness.Settle(400);
        AssertAtRest(sticker, surface);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void FinishingOrReplayingMidMorphEndsIt()
    {
        var (sticker, surface, window) = Show("Sun");
        sticker.Morph();
        TestFrames.Tick(10);
        sticker.Finish();
        Assert.Same(Kind("Moon").Outline, sticker.Icon.Data);

        sticker.Morph();
        _ = sticker.Play(surface);
        TestFrames.Tick(10);

        Assert.Same(Kind("Sun").Outline, sticker.Icon.Data);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Leaf")]
    [InlineData("Flame")]
    [InlineData("Sun")]
    public async Task ReducedItOnlyFadesInComplete(string name)
    {
        using var reduced = ReducedMotion.On();
        var (sticker, surface, window) = Show(name);

        _ = sticker.Play(surface).Call(_ => sticker.Morph());
        for (var i = 0; i < 6; i++)
        {
            TestFrames.Tick();
            Assert.InRange(sticker.Opacity, 0, .999);
            AssertAtRest(sticker, surface, faded: true);
        }
        await SceneHarness.Settle();

        AssertAtRest(sticker, surface);
        Assert.Empty(SceneHarness.ParticleOverlays(sticker));
        SceneHarness.Close(window);
    }

    private static StickerKind Kind(string name) => StickerKind.All.Single(kind => kind.Name == name);

    private static (Sticker Sticker, Panel Surface, Window Window) Show(string name)
    {
        var sticker = new Sticker(Kind(name)) { Width = 160, Height = 160 };
        var surface = new Panel { Children = { sticker } };
        return (sticker, surface, SceneHarness.Show(surface, 400, 400));
    }

    private static void AssertAtRest(Sticker sticker, Control surface, bool faded = false)
    {
        Assert.Equal(1, SceneHarness.At(sticker, "Scale"));
        Assert.Equal(0, SceneHarness.At(sticker, "Rotate"));
        if (!faded)
            Assert.Equal(1, sticker.Opacity);
        Assert.Equal(0, SceneHarness.At(surface));
        Assert.All(new[] { sticker.Ring, sticker.IconStroke }, line => Assert.True(
            line.StrokeDashArray is null || line.StrokeDashArray is [var dash, 0] && Math.Abs((dash * line.StrokeThickness) - line.Data!.ContourLength) < .01));
        Assert.True(sticker.IconStroke.IsVisible);
        Assert.Equal(1, sticker.Icon.Opacity);
        Assert.Equal(0, sticker.RingOut.Opacity);
        Assert.Equal(0, sticker.Rays.Opacity);
    }
}
