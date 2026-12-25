using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using PrestoGallery.Pages;

namespace PrestoGallery.Tests;

public sealed class CompositorPageTests
{
    [AvaloniaFact]
    public void ThePageRunsAndRevertsEverythingOnDetach()
    {
        var page = new CompositorPage();
        var window = SceneHarness.Show(page, 900, 700);
        var head = page.GetControl<Canvas>("UiOrbit").Children[^1];
        TestFrames.Tick(60);
        Assert.False(head.RenderTransform!.Value.IsIdentity, "the UI-thread comet never moved");
        Assert.Equal(4, page.Motions.Count);
        Assert.All(page.Motions, motion => Assert.True(motion.CurrentTime > 0, "a compositor control never started"));

        SceneHarness.Close(window);

        Assert.True(head.RenderTransform?.Value.IsIdentity ?? true, "the UI-thread comet kept its animated transform");
        Assert.All(page.Motions, motion => Assert.Equal(0, motion.CurrentTime));
    }

    [AvaloniaFact]
    public void TheBrushLaneRunsOnTheCompositorAndShowsEachSwatchsOwnBrushOnDetach()
    {
        var page = new CompositorPage();
        Border[] swatches = [.. new[] { "SolidSwatch", "ConicSwatch", "RadialSwatch", "UiSolidSwatch", "UiConicSwatch", "UiRadialSwatch" }.Select(page.GetControl<Border>)];
        IBrush?[] own = [.. swatches.Select(swatch => swatch.Background)];
        Assert.DoesNotContain(null, own);
        var window = SceneHarness.Show(page, 900, 900);
        TestFrames.Tick(30);

        Assert.Equal(3, page.BrushMotions.Count);
        Assert.All(page.BrushMotions, motion => Assert.False(motion.Completed, "a looping brush animation completed"));
        Assert.All(swatches[..3], swatch => Assert.IsAssignableFrom<CompositionBrush>(swatch.Background));

        SceneHarness.Close(window);

        Assert.All(swatches.Zip(own), pair => Assert.Same(pair.Second, pair.First.Background));
    }

    [AvaloniaFact]
    public void EachThreadModeLaneReportsTheThreadItGot()
    {
        var page = new CompositorPage();
        SceneHarness.Show(page, 900, 1100);
        TestFrames.Tick(30);

        Assert.Equal("X + Blur · Blur doesn't fit", page.GetControl<TextBlock>("UnfitLabel").Text);
        Assert.Equal<string?>(["UI thread", "render thread", "render thread", "UI thread", "UI thread"], [.. page.ThreadReadouts.Where((_, i) => i != 4)]);
        Assert.StartsWith("'Blur' has no composition property.", page.ThreadReadouts[4]);
        Border[] dots = [.. page.GetControl<Grid>("ThreadGrid").GetLogicalDescendants().OfType<Border>().Where(b => b.Classes.Contains("dot"))];
        Assert.False(dots[5].RenderTransform!.Value.IsIdentity, "the fallback never moved on the UI thread");
        Assert.True(dots[4].RenderTransform?.Value.IsIdentity ?? true, "the forced compositor lane moved although it threw");
    }

    [AvaloniaFact]
    public void TheXamlLanesAndRowsPlayOnTheThreadTheirParentSets()
    {
        var page = new CompositorPage();
        var window = SceneHarness.Show(page, 900, 1900);
        TestFrames.Tick(10);

        Assert.False(page.GetControl<Border>("XamlUi").RenderTransform!.Value.IsIdentity, "the UI-thread lane never moved");
        Assert.All(new[] { "XamlCompositor", "XamlPrefer" }, name => Assert.True(page.GetControl<Border>(name).RenderTransform?.Value.IsIdentity ?? true, $"{name} moved on the UI thread"));
        Assert.All(Rows("UiRows"), row => Assert.False(row.RenderTransform?.Value.IsIdentity ?? true, "a UI-thread row never moved"));
        Assert.All(Rows("RenderRows"), row => Assert.True(row.RenderTransform?.Value.IsIdentity ?? true, "a render-thread row moved on the UI thread"));
        SceneHarness.Close(window);

        Border[] Rows(string list)
        {
            Border[] rows = [.. page.GetControl<ItemsControl>(list).GetLogicalDescendants().OfType<Border>().Where(b => b.Classes.Contains("row"))];
            Assert.Equal(4, rows.Length);
            return rows;
        }
    }

    [AvaloniaFact]
    public async Task ClearingPlaysEachListsExitsOnItsThreadAndADealBringsTheRowsBack()
    {
        var page = new CompositorPage();
        var window = SceneHarness.Show(page, 900, 1900);
        TestFrames.Tick(100);
        Assert.Empty(SceneHarness.Ghosts(page));
        var ui = page.GetControl<ItemsControl>("UiRows");
        var render = page.GetControl<ItemsControl>("RenderRows");

        page.ClearRows();
        TestFrames.Tick(60);

        Assert.Equal((0, 0), (render.ItemCount, ui.ItemCount));
        var ghosts = SceneHarness.Ghosts(page).SelectMany(host => host.GetVisualDescendants().OfType<Image>())
            .ToLookup(ghost => ghost.GetVisualParent()!.TranslatePoint(new(Canvas.GetLeft(ghost), 0), window)!.Value.X >= SceneHarness.Slot(ui, window).X);
        Assert.Contains(ghosts[true], ghost => ghost.Opacity < 1);
        Assert.NotEmpty(ghosts[false]);
        Assert.All(ghosts[false], ghost => Assert.Equal((1, true), (ghost.Opacity, ghost.RenderTransform?.Value.IsIdentity ?? true)));
        Assert.True(await SceneHarness.Pump(() => !SceneHarness.Ghosts(page).Any()), "a ghost never left the overlay");

        page.DealRows();
        TestFrames.Tick();

        Assert.Equal((4, 4), (render.GetRealizedContainers().Count(), ui.GetRealizedContainers().Count()));
        Assert.Empty(SceneHarness.Ghosts(page));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task AStaleHeartbeatShowsTheUIThreadFrozenAndAFreshOneClearsIt()
    {
        var canvas = new CompositorCanvas { Scene = new OrbitScene(), Width = OrbitScene.Extent, Height = OrbitScene.Extent };
        SceneHarness.Show(canvas);

        canvas.Post(new OrbitScene.Heartbeat(Stopwatch.GetTimestamp() - Stopwatch.Frequency * 7 / 5));
        Assert.True(await SceneHarness.Pump(() => FrozenFor(canvas) >= 1400), "a heartbeat 1.4 s old did not read as frozen");

        canvas.Post(new OrbitScene.Heartbeat(Stopwatch.GetTimestamp()));
        Assert.True(await SceneHarness.Pump(() => FrozenFor(canvas) == 0), "a fresh heartbeat did not clear the freeze");

        // The heartbeat is a wall-clock timestamp, so only real time makes it stale; virtual frames take none.
        await Task.Delay(300);
        Assert.True(await SceneHarness.Pump(() => FrozenFor(canvas) > 0), "the scene never noticed the heartbeat stop");
    }

    // Read on the render thread, the only thread that may touch the scene.
    private static double FrozenFor(CompositorCanvas canvas)
    {
        var frozen = double.NaN;
        canvas.Invoke<OrbitScene>(scene => frozen = scene.FrozenFor);
        TestFrames.Tick();
        return frozen;
    }
}
