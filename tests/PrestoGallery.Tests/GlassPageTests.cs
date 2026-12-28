using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class GlassPageTests
{
    [AvaloniaFact]
    public void EverySliderReachesThePanelAndThePrintedCode()
    {
        var (page, window) = Open();
        var tuned = page.GetControl<Glass>("Tuned");

        foreach (var (slider, value) in new[]
                 {
                     ("WidthSlider", 500), ("HeightSlider", 300), ("ThicknessSlider", 51.5), ("BevelSlider", 33), ("DispersionSlider", .45),
                     ("FrostSlider", 9), ("TintSlider", .2), ("RimSlider", .35), ("LightAngleSlider", 120), ("CornerSlider", 44),
                 })
            page.GetControl<Slider>(slider).Value = value;
        TestFrames.Tick();

        Assert.Equal(new Size(500, 300), tuned.Bounds.Size);
        Assert.Equal((51.5, 33, .45, 9), (tuned.Thickness, tuned.Bevel, tuned.Dispersion, tuned.Frost));
        Assert.Equal((.35, 120, new CornerRadius(44)), (tuned.Rim, tuned.LightAngle, tuned.CornerRadius));
        Assert.Equal(51, tuned.Tint.A);
        Assert.Equal(
            """
            <presto:Glass Width="500" Height="300" CornerRadius="44" Thickness="51.5" Bevel="33"
                          Dispersion="0.45" Frost="9" Tint="#330b0e14" Rim="0.35" LightAngle="120" />
            """.ReplaceLineEndings("\n"),
            page.GetControl<CodePanel>("TunedCode").Code);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(48)]
    [InlineData(220)]
    public void HoveringThePanesOutlineShowsWhichWayItResizes(double radius)
    {
        var (page, window) = Open(height: 2600);
        var tuned = page.GetControl<Glass>("Tuned");
        page.GetControl<Slider>("CornerSlider").Value = radius;
        TestFrames.Tick();
        var box = SceneHarness.Slot(tuned, window);
        var inset = (Math.Min(radius, box.Height / 2) * (1 - Math.Sqrt(.5))) + 4;

        Assert.Equal("SizeWestEast", At(new(box.Left + 4, box.Center.Y)));
        Assert.Equal("SizeWestEast", At(new(box.Right - 4, box.Center.Y)));
        Assert.Equal("SizeNorthSouth", At(new(box.Center.X, box.Top + 4)));
        Assert.Equal("SizeNorthSouth", At(new(box.Center.X, box.Bottom - 4)));
        Assert.Equal("TopLeftCorner", At(box.TopLeft + new Vector(inset, inset)));
        Assert.Equal("TopRightCorner", At(box.TopRight + new Vector(-inset, inset)));
        Assert.Equal("BottomLeftCorner", At(box.BottomLeft + new Vector(inset, -inset)));
        Assert.Equal("BottomRightCorner", At(box.BottomRight - new Vector(inset, inset)));
        Assert.Equal("SizeAll", At(box.Center));
        Assert.Equal("SizeAll", At(new(box.Left + 30, box.Center.Y)));
        SceneHarness.Close(window);

        string? At(Point point)
        {
            window.MouseMove(point);
            return tuned.Cursor?.ToString();
        }
    }

    [AvaloniaTheory]
    [InlineData(1, 0, false)]
    [InlineData(-1, 0, false)]
    [InlineData(0, 1, false)]
    [InlineData(0, -1, false)]
    [InlineData(1, 1, false)]
    [InlineData(-1, -1, true)]
    public void AnEdgeStaysUnderThePointerThatPullsItAndTheMiddleOfAMovedPaneStays(int x, int y, bool touch)
    {
        var (page, window) = Open(height: 2600);
        var tuned = page.GetControl<Glass>("Tuned");
        SceneHarness.Drag(window, SceneHarness.Center(tuned, window), new Vector(-70, 20), touch);
        var before = SceneHarness.Slot(tuned, window);
        // On a corner, the curve of the 48 DIP radius starts 14 DIPs in.
        var inset = x != 0 && y != 0 ? 18 : 4;
        var grab = before.Center + new Vector(x * ((before.Width / 2) - inset), y * ((before.Height / 2) - inset));

        SceneHarness.Drag(window, grab, new Vector(x * 40, y * 30), touch);

        var after = SceneHarness.Slot(tuned, window);
        Assert.Equal(before.Width + (Math.Abs(x) * 80), after.Width, 1.5);
        Assert.Equal(before.Height + (Math.Abs(y) * 60), after.Height, 1.5);
        Assert.Equal(before.Center.X, after.Center.X, 1.5);
        Assert.Equal(before.Center.Y, after.Center.Y, 1.5);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALookEasesEverySliderToItsValues(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open(height: 2600);
        var tuned = page.GetControl<Glass>("Tuned");

        Press(page, window, "Looks", "Bubble");
        Assert.Equal(reduced, tuned.Width == 320);
        TestFrames.Tick(60);

        Assert.Equal((320, 320, 70, 160, 0), (tuned.Width, tuned.Height, tuned.Thickness, tuned.Bevel, (double)tuned.Tint.A));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TheLensFollowsADragOnBothAxesAndATouchDoesNotScrollThePage(bool touch, bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open();
        var lens = page.GetControl<Glass>("Lens");
        var start = SceneHarness.Center(lens, window);

        SceneHarness.Drag(window, start, new Vector(60, -30), touch);

        Assert.Equal(start + new Vector(60, -30), SceneHarness.Center(lens, window));
        Assert.Equal(default, ((ScrollViewer)page.Parent!).Offset);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheRoundButtonShedsDropsThatPartFromItAndTakesThemBack(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open(height: 2600);
        var drops = page.GetControl<Panel>("Drops").Children.Cast<Glass>().ToList();
        var more = page.GetControl<Button>("More");
        var merge = page.GetControl<GlassGroup>("Dock").MergeDistance;
        Assert.All(drops, drop => Assert.False(drop.IsEffectivelyEnabled));
        Assert.All(drops, drop => Assert.True(Drawn(drop).Width < 10));

        SceneHarness.Click(window, more);
        TestFrames.Tick(120);
        var boxes = drops.Select(Drawn).Prepend(SceneHarness.Slot(more, window)).ToList();
        Assert.All(boxes.Zip(boxes.Skip(1)), pair => Assert.True(pair.First.Top - pair.Second.Bottom >= merge - .5));
        // Panels that never fade keep to the group's cheap program.
        Assert.All(drops, drop => Assert.Equal(1, drop.Opacity));

        var plain = drops[0].Tint;
        SceneHarness.Click(window, boxes[1].Center);
        TestFrames.Tick(30);
        Assert.NotEqual(plain, drops[0].Tint);

        SceneHarness.Click(window, more);
        TestFrames.Tick(120);
        Assert.All(drops, drop => Assert.True(!drop.IsEffectivelyEnabled && Drawn(drop).Width < 10));
        SceneHarness.Close(window);

        Rect Drawn(Glass drop) => new Rect(drop.Bounds.Size).TransformToAABB(drop.TransformToVisual(window)!.Value);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATabBringsTheLensAndItsPhoto(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open(height: 2600);
        var tabs = page.GetControl<StackPanel>("Tabs").Children;
        for (var i = tabs.Count - 1; i >= 0; i--)
        {
            SceneHarness.Click(window, tabs[i]);
            TestFrames.Tick(120);

            Assert.Equal(SceneHarness.Center(tabs[i], window).X, SceneHarness.Center(page.GetControl<Glass>("Picker"), window).X, 1);
            Assert.Equal(Enumerable.Range(0, 3).Select(place => place == i ? 1d : 0), page.GetControl<Panel>("Places").Children.Select(place => place.Opacity));
        }
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheWallScrollsUntilPausedAndStandsUnderReducedMotionUntilPlayed(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open();
        var wall = page.GetControl<Marquee>("Wall");
        Assert.Equal(reduced, wall.IsPaused);
        Assert.Equal(!reduced, Moves());

        SceneHarness.Click(window, page.GetControl<Button>("PlayButton"));
        TestFrames.Tick(60);

        Assert.Equal(!reduced, wall.IsPaused);
        Assert.Equal(reduced, Moves());
        SceneHarness.Close(window);

        bool Moves()
        {
            var tile = wall.GetVisualDescendants().OfType<UniformGrid>().First();
            var before = SceneHarness.Slot(tile, window).Top;
            TestFrames.Tick(5);
            return Math.Abs(SceneHarness.Slot(tile, window).Top - before) > .5;
        }
    }

    [AvaloniaFact]
    public void TheWallsPhotosTakeAFractionOfTheGpuCache()
    {
        var (page, window) = Open();
        var photos = page.GetControl<Marquee>("Wall").GetVisualDescendants().OfType<Image>().Select(image => image.Source).Distinct().Cast<Bitmap>().ToList();

        Assert.Equal(3, photos.Count);
        // Four bytes a pixel and a third more for the mipmaps, out of SkiaOptions' 29 MB.
        Assert.True(photos.Sum(photo => photo.PixelSize.Width * photo.PixelSize.Height * 4 * 4 / 3) < 10_000_000);
        SceneHarness.Close(window);
    }

    // An ImageBrush is sampled without smoothing, so a photo in one steps by whole pixels under edges that glide.
    [AvaloniaFact]
    public void TheWallsPhotosMoveByFractionsOfAPixel()
    {
        var (page, window) = Open();
        var wall = page.GetControl<Marquee>("Wall");
        var seen = SceneHarness.Slot(wall, window);
        var photo = wall.GetVisualDescendants().OfType<UniformGrid>().SelectMany(grid => grid.Children).Select(photo => SceneHarness.Slot(photo, window))
            .First(slot => slot.X < seen.X + 10 && slot.Top > seen.Top + 10 && slot.Bottom < seen.Bottom);
        var inside = photo.Deflate(20);

        var frames = new List<byte[]>();
        for (var i = 0; i < 9; i++)
        {
            TestFrames.Tick();
            frames.Add(SceneHarness.Crop(SceneHarness.Capture(window), inside));
        }

        Assert.All(frames.Zip(frames.Skip(1)), pair => Assert.False(pair.First.AsSpan().SequenceEqual(pair.Second)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TextOnThePlayerIsLegibleOverAWhiteBackdrop()
    {
        var smoke = GlassPage.Smoke;
        double Over(byte channel) => (channel * smoke.A / 255d) + 255 - smoke.A;
        var behind = Color.FromRgb((byte)Over(smoke.R), (byte)Over(smoke.G), (byte)Over(smoke.B));

        Assert.True((SceneHarness.Luminance(Palette.Ink.Color) + .05) / (SceneHarness.Luminance(behind) + .05) >= 4.5);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachProgramIsDrawnMovesUnlessMotionIsReducedAndTakesTheSlider(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open(height: 2600);
        var (pane, knob) = (page.GetControl<Glass>("Pane"), page.GetControl<Slider>("Knob"));
        foreach (var (name, uniform, value, moves) in new[] { ("Fluted", "rib", 40, false), ("Water", "height", 12, true), ("Rain", "amount", .25, true) })
        {
            Press(page, window, "Programs", name);
            var effect = pane.ShaderEffect!;
            Assert.True(ShaderSupport.CanDraw(effect.Program));
            knob.Value = value;
            Assert.Equal(value, effect[uniform], 1e-6);
            if (!moves)
                continue;
            var time = effect["time"];
            TestFrames.Tick(10);
            Assert.Equal(!reduced, effect["time"] > time);
        }
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavingRevertsEverythingAndLeavesNothingRunning(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open();
        var (lens, tools) = (page.GetControl<Glass>("Lens"), page.GetControl<Panel>("Drops").Children.ToList());
        SceneHarness.Drag(window, SceneHarness.Center(lens, window), new Vector(60, -30));
        SceneHarness.Click(window, page.GetControl<Button>("More"));
        TestFrames.Tick(20);

        window.Content = null;
        TestFrames.Tick(2);

        Assert.False(Presto.Engine.IsRunning);
        Assert.All(tools.Append(lens), panel =>
        {
            Assert.Empty(Presto.GetAnimations(panel));
            Assert.Equal(0, SceneHarness.At(panel));
        });
        window.Close();
    }

    private static void Press(GlassPage page, Window window, string panel, string button) =>
        SceneHarness.Click(window, page.GetControl<WrapPanel>(panel).Children.OfType<Button>().Single(child => button.Equals(child.Content)));

    private static (GlassPage Page, Window Window) Open(double height = 1400)
    {
        var page = new GlassPage();
        return (page, SceneHarness.Show(page, 1200, height, frames: 20));
    }
}
