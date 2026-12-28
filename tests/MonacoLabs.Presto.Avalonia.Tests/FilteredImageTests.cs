using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

/// <summary>A <see cref="FilteredImage"/> laid out as <see cref="Image"/> is, drawn plain at rest and through its color matrix otherwise.</summary>
public sealed class FilteredImageTests : CompositorTestBase
{
    public static TheoryData<Stretch, StretchDirection> Stretches()
    {
        var data = new TheoryData<Stretch, StretchDirection>();
        foreach (var stretch in Enum.GetValues<Stretch>())
        {
            foreach (var direction in Enum.GetValues<StretchDirection>())
                data.Add(stretch, direction);
        }

        return data;
    }

    [AvaloniaFact]
    public void OnlyANamedOneIsAnImageToAutomation()
    {
        var image = Place(new FilteredImage { Source = Picture() });
        var peer = AutomationTree.Peer(image);
        AssertIsElement(false);

        AutomationProperties.SetName(image, "Skyline");
        AssertIsElement(true);
        Assert.Equal((AutomationControlType.Image, "Skyline"), (peer.GetAutomationControlType(), peer.GetName()));
        AutomationProperties.SetName(image, " ");
        AssertIsElement(false);

        AutomationProperties.SetLabeledBy(image, new TextBlock { Text = "Caption" });
        AssertIsElement(true);
        Assert.Equal("Caption", peer.GetName());
        AutomationProperties.SetAccessibilityView(image, AccessibilityView.Raw);
        AssertIsElement(false);

        image.ClearValue(AutomationProperties.LabeledByProperty);
        AutomationProperties.SetAccessibilityView(image, AccessibilityView.Content);
        AssertIsElement(true);

        void AssertIsElement(bool expected) => Assert.Equal((expected, expected), (peer.IsControlElement(), peer.IsContentElement()));
    }

    [AvaloniaFact]
    public void AnimatedFiltersRaiseNoAutomationEvent()
    {
        var image = Place(new FilteredImage { Source = Picture() });

        AutomationTree.AssertSilent(image, () =>
        {
            image.Animate(b => b.Grayscale(1).Duration(100));
            Run(10);
        });

        Assert.Equal(1, image.Grayscale);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Stretches))]
    public void MeasureAndArrangeMatchImage(Stretch stretch, StretchDirection direction)
    {
        var source = Picture();
        var filtered = new FilteredImage { Source = source, Stretch = stretch, StretchDirection = direction };
        var image = new Image { Source = source, Stretch = stretch, StretchDirection = direction };

        foreach (var available in (Size[])[Size.Infinity, new(50, 30), new(8, 8)])
        {
            filtered.Measure(available);
            image.Measure(available);
            Assert.Equal(image.DesiredSize, filtered.DesiredSize);

            var slot = new Rect(available.Width is double.PositiveInfinity ? new Size(70, 45) : available);
            filtered.Arrange(slot);
            image.Arrange(slot);
            Assert.Equal(image.Bounds, filtered.Bounds);
        }
    }

    [AvaloniaFact]
    public void DefaultFiltersDrawExactlyAsImage()
    {
        var source = Picture();
        var image = Place(new Image { Source = source, Stretch = Stretch.Uniform, Width = 60, Height = 50 });
        var expected = Capture(image);

        var filtered = Place(new FilteredImage { Source = source, Stretch = Stretch.Uniform, Width = 60, Height = 50 });

        Assert.Equal(expected, Capture(filtered));
    }

    [AvaloniaFact]
    public void DefaultFiltersComposeExactlyTheIdentity()
    {
        var image = new Cells();
        var composed = ColorMatrix.Compose(1, 1, 1, 0, 0, 0, 0, Colors.White, 0, Colors.Black, Colors.White, 0);

        Assert.True(image.Composed.AsSpan().SequenceEqual(ColorMatrix.Identity.AsSpan()));
        Assert.True(image.Composed.AsSpan().SequenceEqual(composed.AsSpan()));
        Assert.False(image.IsFiltering);
    }

    [AvaloniaTheory]
    [InlineData("Brightness", 0.5)]
    [InlineData("Contrast", 0.5)]
    [InlineData("Saturate", 0.5)]
    [InlineData("Grayscale", 0.5)]
    [InlineData("Sepia", 0.5)]
    [InlineData("HueRotate", 90)]
    [InlineData("Tint", 0.5)]
    [InlineData("Duotone", 0.5)]
    [InlineData("Invert", 0.5)]
    public void AnySingleFilterOffItsDefaultStillFilters(string property, double value)
    {
        var image = new FilteredImage { Source = Solid(Colors.Red), TintColor = Colors.Blue, DuotoneHighlight = Colors.Blue };
        image.SetValue(AvaloniaPropertyRegistry.Instance.FindRegistered(image, property)!, value);
        Place(image);

        Assert.True(image.IsFiltering);
        Assert.NotEqual(Colors.Red, Row(image, 5)[5]);
    }

    [AvaloniaFact]
    public void GrayscaleRendersTheSpecLuminance() =>
        AssertNear(Color.FromRgb(54, 54, 54), Filtered(Colors.Red, image => image.Grayscale = 1));

    [AvaloniaFact]
    public void InvertTurnsRedCyan() => AssertNear(Colors.Cyan, Filtered(Colors.Red, image => image.Invert = 1));

    // hue-rotate(180deg) on red: R clamps from 0.213 - 0.787, G and B are 0.213 + 0.213.
    [AvaloniaFact]
    public void HueRotateMapsRedToItsSpecValue() =>
        AssertNear(Color.FromRgb(0, 109, 109), Filtered(Colors.Red, image => image.HueRotate = 180));

    [AvaloniaFact]
    public void TintMapsLuminanceOntoTheColor() =>
        AssertNear(Color.FromRgb(0, 0, 54), Filtered(Colors.Red, image => (image.Tint, image.TintColor) = (1, Colors.Blue)));

    [AvaloniaFact]
    public void AncestorOpacityClipAndScaleStillApplyToTheFilteredLayer()
    {
        var image = new FilteredImage
        {
            Source = Solid(Colors.Red), Invert = 1, Stretch = Stretch.None, RenderTransform = new ScaleTransform(2, 2),
            RenderTransformOrigin = RelativePoint.TopLeft, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        var host = Place(new Border { Child = image, Opacity = 0.5, Width = 15, Height = 30, ClipToBounds = true });

        AssertNear(Color.FromRgb(0, 128, 128), Row(host, 5)[5]);
        AssertNear(Color.FromRgb(0, 128, 128), Row(host, 18)[12]);
        Assert.Equal(Colors.Black, Row(host, 18)[17]);
        Assert.Equal(Colors.Black, Row(host, 22)[5]);
    }

    [AvaloniaFact]
    public void AnAnimatedFilterRendersBetweenFramesAndRevertsToTheLocalValue()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Grayscale = 0.25 });
        var animation = image.Animate(b => b.Property(FilteredImage.GrayscaleProperty, from: 1.0, to: 0.0).Duration(100).Ease(Eases.None));

        Frames.Advance(50, 10);
        Tick();
        Assert.InRange(Row(image, 5)[5].R, 120, 190);

        Frames.Advance(100, 10);
        Tick();
        Assert.False(image.IsFiltering);
        Assert.Equal(Colors.Red, Row(image, 5)[5]);

        animation.Revert();
        Assert.Equal(0.25, image.Grayscale);
    }

    [AvaloniaFact]
    public void AHoverOnSaturateReturnsToTheBaseValue()
    {
        var image = new FilteredImage
        {
            Source = Solid(Colors.Red), Width = 50, Height = 50, Stretch = Stretch.Fill,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        var window = Show(image);
        Motion.SetHover(image, Presto.Build().Property(FilteredImage.SaturateProperty, 0.0).Duration(100).Ease(Eases.None));

        window.MouseMove(new Point(25, 25));
        Frames.Advance(150, 10);
        Assert.Equal(0, image.Saturate, 6);

        window.MouseMove(new Point(150, 150));
        Frames.Advance(150, 10);
        Assert.Equal(1, image.Saturate, 6);
        Assert.False(image.IsFiltering);
    }

    [AvaloniaFact]
    public void ADrawingIsRasterizedOnceWhileFilteringAndAgainAfterAResize()
    {
        var drawing = new DrawingImage(new GeometryDrawing { Brush = Brushes.Red, Geometry = new RectangleGeometry(new Rect(0, 0, 20, 20)) });
        var image = Place(new FilteredImage { Source = drawing, Stretch = Stretch.Fill, Width = 40, Height = 40 });
        Assert.Equal(0, image.Rasterizations);

        image.Grayscale = 1;
        Tick();
        AssertNear(Color.FromRgb(54, 54, 54), Row(image, 30)[30]);
        image.Grayscale = 0.9;
        Tick();
        Assert.Equal(1, image.Rasterizations);

        image.Width = 60;
        Tick();
        Assert.Equal(2, image.Rasterizations);
        AssertNear(Color.FromRgb(74, 49, 49), Row(image, 30)[50]);
    }

    [AvaloniaFact]
    public void ADrawingIsRasterizedAgainWhenTheDrawingChanges()
    {
        var geometry = new RectangleGeometry(new Rect(0, 0, 20, 20));
        var drawing = new DrawingImage(new GeometryDrawing { Brush = Brushes.Red, Geometry = geometry });
        var image = Place(new FilteredImage { Source = drawing, Stretch = Stretch.Fill, Width = 40, Height = 40, Invert = 1 });
        Assert.Equal(1, image.Rasterizations);
        AssertNear(Colors.Cyan, Row(image, 20)[20]);

        drawing.Drawing = new GeometryDrawing { Brush = Brushes.Blue, Geometry = geometry };
        Tick();

        Assert.Equal(2, image.Rasterizations);
        AssertNear(Colors.Yellow, Row(image, 20)[20]);
    }

    [AvaloniaFact]
    public void ACroppedBitmapIsFilteredFromItsOwnRegionOnly()
    {
        var cropped = new CroppedBitmap(Picture(), new PixelRect(10, 0, 10, 5));
        var image = Place(new FilteredImage { Source = cropped, Stretch = Stretch.Fill, Width = 40, Height = 20, Invert = 1 });

        for (var y = 0; y < 20; y++)
        {
            var row = Row(image, y);
            for (var x = 0; x < 40; x++)
                AssertNear(Colors.Magenta, row[x]);
        }
    }

    [AvaloniaFact]
    public void AnimatingAFilterOnTheCompositorIsNotSupported() =>
        Assert.Throws<NotSupportedException>(() => new FilteredImage().AnimateOnCompositor(b => b.Property(FilteredImage.GrayscaleProperty, 1.0)));

    [AvaloniaFact]
    public void IdentityEffectsDrawExactlyAsImageWhateverTheirNoise()
    {
        var source = Picture();
        var expected = Capture(Place(new Image { Source = source, Stretch = Stretch.Uniform, Width = 60, Height = 50 }));

        var filtered = Place(new FilteredImage
        {
            Source = source, Stretch = Stretch.Uniform, Width = 60, Height = 50,
            DissolveScale = 8, DissolveSoftness = 0.4, Pixelate = 1, Ripple = 0, RippleScale = 10, Seed = 7,
        });

        Assert.False(filtered.IsFiltering);
        Assert.Equal(expected, Capture(filtered));
    }

    [AvaloniaFact]
    public void AFullDissolveIsTransparent() =>
        Assert.All(Pixels(Dissolved(image => image.Dissolve = 1)), pixel => Assert.Equal(Colors.Black, pixel));

    [AvaloniaFact]
    public void AHalfDissolveKeepsSomePixelsAndClearsOthers()
    {
        var pixels = Pixels(Dissolved(image => image.Dissolve = 0.5));

        Assert.Contains(Colors.Red, pixels);
        Assert.Contains(Colors.Black, pixels);
    }

    [AvaloniaFact]
    public void TheSameSeedDissolvesTheSamePixels()
    {
        var first = Pixels(Dissolved(image => (image.Dissolve, image.Seed) = (0.5, 1)));

        Assert.Equal(first, Pixels(Dissolved(image => (image.Dissolve, image.Seed) = (0.5, 1))));
        Assert.NotEqual(first, Pixels(Dissolved(image => (image.Dissolve, image.Seed) = (0.5, 2))));
    }

    [AvaloniaFact]
    public void ColorFiltersApplyToThePixelsADissolveKeeps()
    {
        var pixels = Pixels(Dissolved(image => (image.Dissolve, image.Grayscale) = (0.5, 1)));

        Assert.Contains(Colors.Black, pixels);
        Assert.Contains(pixels, pixel => pixel.R is >= 52 and <= 56);
        Assert.All(pixels, pixel => Assert.True(Math.Abs(pixel.R - pixel.G) <= 2 && Math.Abs(pixel.R - pixel.B) <= 2, pixel.ToString()));
    }

    [AvaloniaFact]
    public void AnAnimatedDissolveBackToZeroDrawsPlainAgain()
    {
        var image = Dissolved(_ => { });
        Assert.False(image.IsFiltering);
        image.Animate(b => b.Dissolve(from: 1, to: 0).Duration(100).Ease(Eases.None));

        Frames.Advance(50, 10);
        Tick();
        Assert.True(image.IsFiltering);

        Frames.Advance(100, 10);
        Tick();
        Assert.False(image.IsFiltering);
        Assert.All(Pixels(image), pixel => Assert.Equal(Colors.Red, pixel));
    }

    [AvaloniaFact]
    public void ASpriteSheetFrameDissolves()
    {
        var sheet = Place(new SpriteSheet { Source = Solid(Colors.Red), Columns = 2, Rows = 2, Frame = 3, Stretch = Stretch.Fill, Width = 60, Height = 60, Dissolve = 0.5 });
        var pixels = Pixels(sheet);

        Assert.Contains(Colors.Red, pixels);
        Assert.Contains(Colors.Black, pixels);
    }

    [AvaloniaFact]
    public void PixelateDrawsUniformBlocksFromTheTopLeft()
    {
        var image = Place(new FilteredImage { Source = Gradient(), Stretch = Stretch.Fill, Width = 60, Height = 60, Pixelate = 8 });
        var pixels = Pixels(image);

        for (var y = 0; y < 60; y++)
        {
            for (var x = 0; x < 60; x++)
                Assert.Equal(pixels[y / 8 * 8 * 60 + x / 8 * 8], pixels[y * 60 + x]);
        }

        Assert.NotEqual(pixels[0], pixels[8]);
        Assert.NotEqual(pixels[0], pixels[8 * 60]);
        Assert.DoesNotContain(Colors.Black, pixels);
    }

    [AvaloniaTheory]
    [InlineData(16)]
    [InlineData(7)]
    public void PixelateDrawsPartialEdgeBlocksOpaque(double size)
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60, Pixelate = size });

        Assert.All(Pixels(image), pixel => AssertNear(Colors.Red, pixel));
    }

    [AvaloniaFact]
    public void PixelateSamplesPartialEdgeBlocksFromInsideTheImage()
    {
        var plain = Pixels(Place(new FilteredImage { Source = Gradient(), Stretch = Stretch.Fill, Width = 60, Height = 60 }));
        var pixels = Pixels(Place(new FilteredImage { Source = Gradient(), Stretch = Stretch.Fill, Width = 60, Height = 60, Pixelate = 16 }));

        Assert.Contains(pixels[59 * 60 + 59], plain.GetRange(48 * 60, 12 * 60));
        Assert.Contains(pixels[59 * 60], plain);
        Assert.Contains(pixels[59], plain);
    }

    [AvaloniaFact]
    public void RippleKeepsTheEdgesOpaque()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60, Ripple = 8, RippleScale = 16 });

        Assert.All(Pixels(image), pixel => AssertNear(Colors.Red, pixel));
    }

    [AvaloniaFact]
    public void RippleMovesPixelsTheSameWayForTheSameSeedWithinTheDestination()
    {
        var plain = Pixels(Place(new FilteredImage { Source = Gradient(), Stretch = Stretch.Fill, Width = 60, Height = 60 }));
        var rippled = Rippled(1);
        var first = Pixels(rippled);

        Assert.True(first.Where((pixel, i) => pixel != plain[i]).Count() > 600);
        Assert.Equal(first, Pixels(Rippled(1)));
        Assert.NotEqual(first, Pixels(Rippled(2)));
        Assert.All(Row(rippled, 30)[60..70], pixel => Assert.Equal(Colors.Black, pixel));
        Assert.All(Row(rippled, 62)[..60], pixel => Assert.Equal(Colors.Black, pixel));
    }

    [AvaloniaFact]
    public void TheDissolveMaskIsNotPixelated()
    {
        var pixels = Pixels(Dissolved(image => (image.Pixelate, image.Dissolve, image.DissolveScale) = (12, 0.5, 4)));

        Assert.Contains(Enumerable.Range(0, 12 * 12), i => pixels[i / 12 * 60 + i % 12] != pixels[0]);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASubclassDrawsCellsThroughTheFilters(bool drawing)
    {
        var image = Place(new Cells
        {
            Source = drawing ? HalvesDrawing() : Picture(), Stretch = Stretch.Fill, Width = 40, Height = 20, Grayscale = 1,
        });

        var left = (byte)(drawing ? 18 : 54);
        AssertNear(Color.FromRgb(left, left, left), Row(image, 5)[10]);
        AssertNear(Color.FromRgb(182, 182, 182), Row(image, 5)[30]);
        var rasterizations = image.Rasterizations;
        Assert.Equal(drawing ? 2 : 0, rasterizations);

        image.InvalidateVisual();
        Tick();
        image.InvalidateVisual();
        Tick();

        Assert.Equal(rasterizations, image.Rasterizations);
    }

    [AvaloniaTheory]
    [InlineData(0, 50, false)]
    [InlineData(50, 0, false)]
    [InlineData(0, 50, true)]
    [InlineData(50, 0, true)]
    public void AZeroWidthOrHeightDrawsNothing(double width, double height, bool filtered)
    {
        var image = new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.None, Width = width, Height = height, Margin = new Thickness(20) };
        if (filtered)
            image.Invert = 1;
        var placed = Place(image);

        Assert.Equal(0, CountPixels(placed, new Rect(0, 0, 100, 100), Colors.Black));
    }

    [AvaloniaFact]
    public void DetachingReleasesTheRastersSoAReattachedDrawingIsRasterizedAgain()
    {
        var drawing = new DrawingImage(new GeometryDrawing { Brush = Brushes.Red, Geometry = new RectangleGeometry(new Rect(0, 0, 20, 20)) });
        var image = Place(new FilteredImage { Source = drawing, Stretch = Stretch.Fill, Width = 40, Height = 40, Invert = 1 });
        var window = (Window)image.Parent!;
        image.InvalidateVisual();
        Tick();
        Assert.Equal(1, image.Rasterizations);

        window.Content = null;
        Tick();
        window.Content = image;
        Tick();

        Assert.Equal(2, image.Rasterizations);
        AssertNear(Colors.Cyan, Row(image, 20)[20]);
    }

    [AvaloniaFact]
    public void RenderingFilteredImageIntoAnOffscreenBitmapReleasesItsRasterRefCount()
    {
        var drawing = new DrawingImage(new GeometryDrawing { Brush = Brushes.Red, Geometry = new RectangleGeometry(new Rect(0, 0, 20, 20)) });
        var image = Place(new FilteredImage { Source = drawing, Stretch = Stretch.Fill, Width = 40, Height = 40 });
        image.Invert = 1;

        using (var target = new RenderTargetBitmap(new PixelSize(40, 40)))
            target.Render(image);
        Assert.Equal(1, image.Rasterizations);
        Assert.Equal(1, image.TotalRasterReferences);

        using (var snapshot = VisualSnapshot.Render(image, 1))
        {
            Assert.Equal(new PixelSize(40, 40), snapshot.PixelSize);
            using var locked = snapshot.Lock();
            var at = (20 * locked.RowBytes) + (20 * 4);
            var (b0, b1, b2) = (Marshal.ReadByte(locked.Address, at), Marshal.ReadByte(locked.Address, at + 1), Marshal.ReadByte(locked.Address, at + 2));
            var pixel = snapshot.Format == PixelFormat.Bgra8888 ? Color.FromRgb(b2, b1, b0) : Color.FromRgb(b0, b1, b2);
            AssertNear(Colors.Cyan, pixel);
        }
        Assert.Equal(1, image.TotalRasterReferences);

        WindowOf(image).Content = null;
        Assert.Equal(0, image.TotalRasterReferences);
    }

    [AvaloniaFact]
    public void WithoutASkiaLeaseAFilteredDrawDrawsTheBitmapUnfilteredAndDoesNotThrow()
    {
        var bitmap = Solid(Colors.Red);
        var effect = new ImageEffect(ColorMatrix.Invert(1), 4, 32, 8, 0.5, 24, 0.1, 0);
        var (impl, recorder) = LeaselessContext.Create();
        using var operation = new ImageEffectDrawOperation(bitmap, new Rect(0, 0, 10, 10), new Rect(5, 5, 20, 20), effect);

        operation.Render(CreateImmediateContext(impl, false));

        Assert.Equal([(new Rect(0, 0, 10, 10), new Rect(5, 5, 20, 20))], recorder.Bitmaps);
        Assert.Equal(0, recorder.Layers);
    }

    // Keeps the right half of the host's bounds, which tests both `size` and where `p` is measured from.
    internal const string RightHalf = "uniform float2 size; half4 main(float2 p) { return half4(step(size.x / 2, p.x)); }";
    internal const string Inverting = "uniform float amount; half4 main(half4 c) { return half4(mix(c.rgb, c.a - c.rgb, amount), c.a); }";

    [AvaloniaFact]
    public void AColorFilterThatInvertsDrawsAsTheInvertPropertyDoes()
    {
        var effect = new ShaderEffect(ShaderProgram.ColorFilter(ShaderProgramTests.Invert));
        var expected = Capture(Place(new FilteredImage { Source = Gradient(), Width = 60, Height = 60, Invert = 1 }));

        Assert.Equal(expected, Capture(Place(new FilteredImage { Source = Gradient(), Width = 60, Height = 60, ShaderEffect = effect })));
    }

    [AvaloniaFact]
    public void AShaderMaskHidesTheLeftHalfOfTheDrawnImage()
    {
        var image = Place(new FilteredImage
        {
            Source = Solid(Colors.Red), Width = 40, Height = 40, Margin = new Thickness(20, 0, 0, 0),
            ShaderEffect = new ShaderEffect(ShaderProgram.Shader(RightHalf)),
        });

        Assert.Equal(new Rect(40, 0, 20, 40), Extent(image, Colors.Red));
    }

    [AvaloniaFact]
    public void TheShaderEffectAppliesAfterTheColorFilters()
    {
        var redOnly = new ShaderEffect(ShaderProgram.ColorFilter("half4 main(half4 c) { return half4(c.r, 0, 0, c.a); }"));

        AssertNear(Color.FromRgb(54, 0, 0), Filtered(Colors.Red, image => (image.Grayscale, image.ShaderEffect) = (1, redOnly)));
    }

    [AvaloniaFact]
    public void ABlenderProgramThrowsArgumentException()
    {
        var image = new FilteredImage();
        var blender = new ShaderEffect(ShaderProgram.Blender("half4 main(half4 src, half4 dst) { return src; }"));

        Assert.Throws<ArgumentException>(() => image.ShaderEffect = blender);
        Assert.Null(image.ShaderEffect);
    }

    [AvaloniaFact]
    public void SettingAUniformRedrawsTheImage()
    {
        var effect = new ShaderEffect(ShaderProgram.ColorFilter(Inverting));
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), ShaderEffect = effect });
        Assert.Equal(Colors.Red, Row(image, 5)[5]);

        effect["amount"] = 1;
        Tick();

        AssertNear(Colors.Cyan, Row(image, 5)[5]);
    }

    [AvaloniaFact]
    public void WithoutASkiaLeaseAShaderEffectDrawsTheBitmapUnfiltered()
    {
        var shader = FilterElement.Program.Of(new ShaderEffect(ShaderProgram.ColorFilter(ShaderProgramTests.Invert)));
        var effect = new ImageEffect(ColorMatrix.Identity, 0, 32, 1, 0, 24, 0.1, 0) { Shader = shader };
        var (impl, recorder) = LeaselessContext.Create();
        using var operation = new ImageEffectDrawOperation(Solid(Colors.Red), new Rect(0, 0, 10, 10), new Rect(5, 5, 20, 20), effect);

        operation.Render(CreateImmediateContext(impl, false));

        Assert.False(effect.IsIdentity);
        Assert.Equal([(new Rect(0, 0, 10, 10), new Rect(5, 5, 20, 20))], recorder.Bitmaps);
        Assert.Equal(0, recorder.Layers);
    }

    // Scales content about the center by `zoom`: below 1 magnifies, above 1 samples past the edges.
    private const string Lens =
        "uniform shader content; uniform float2 size; uniform float zoom; half4 main(float2 p) { float2 c = size / 2; return content.eval(c + (p - c) * zoom); }";

    private static ShaderEffect LensOf(double zoom) => new(ShaderProgram.Shader(Lens)) { ["zoom"] = zoom };

    [AvaloniaFact]
    public void ALensAfterGrayscaleDrawsGrayPixelsFromNearerTheCenter()
    {
        var image = Place(new FilteredImage { Source = Framed(), Width = 40, Height = 40, Grayscale = 1, ShaderEffect = LensOf(0.5) });

        AssertNear(Color.FromRgb(18, 18, 18), Row(image, 5)[5]);
        AssertNear(Color.FromRgb(18, 18, 18), Row(image, 20)[20]);
    }

    [AvaloniaFact]
    public void AnAnimatedUniformCopiesTheSourceOnce()
    {
        var effect = LensOf(1);
        var image = Place(new FilteredImage { Source = Framed(), Width = 40, Height = 40, ShaderEffect = effect });
        Assert.Equal(Colors.Red, Row(image, 5)[5]);

        Presto.Animate(effect, new() { ["zoom"] = 0.5, Duration = 100, Ease = "linear" });
        Play(120);

        AssertNear(Colors.Blue, Row(image, 5)[5]);
        Assert.Equal(1, Assert.Single(image.SourceImages).Copies);
    }

    [AvaloniaFact]
    public void ANewSourceIsCopiedAgainAndTheOldHolderDroppedAndDetachingReleasesThem()
    {
        var image = Place(new FilteredImage { Source = Framed(), Width = 40, Height = 40, ShaderEffect = LensOf(0.5) });
        var first = Assert.Single(image.SourceImages);
        Assert.Equal(1, first.Copies);

        image.Source = Framed();
        Tick();
        Tick();

        var second = Assert.Single(image.SourceImages);
        Assert.NotSame(first, second);
        Assert.Equal(1, second.Copies);
        Assert.Null(first.Copy);

        WindowOf(image).Content = null;
        Tick();

        Assert.Empty(image.SourceImages);
        Assert.Null(second.Copy);
    }

    [AvaloniaFact]
    public void ADrawingWithALensIsRasterizedOnceWhileFiltering()
    {
        var drawing = new DrawingImage(new GeometryDrawing { Brush = Brushes.Red, Geometry = new RectangleGeometry(new Rect(0, 0, 20, 20)) });
        var effect = LensOf(0.5);
        var image = Place(new FilteredImage { Source = drawing, Stretch = Stretch.Fill, Width = 40, Height = 40, ShaderEffect = effect });

        effect["zoom"] = 0.6;
        Tick();
        effect["zoom"] = 0.7;
        Tick();

        AssertNear(Colors.Red, Row(image, 20)[20]);
        Assert.Equal(1, image.Rasterizations);
        Assert.Equal(1, Assert.Single(image.SourceImages).Copies);
    }

    [AvaloniaTheory]
    [InlineData(ShaderTileMode.Clamp, "#FF0000")]
    [InlineData(ShaderTileMode.Decal, "#000000")]
    public void ALensSamplingPastTheEdgeFollowsTheTileMode(ShaderTileMode mode, string corner)
    {
        var effect = LensOf(2);
        effect.TileMode = mode;

        var image = Place(new FilteredImage { Source = Framed(), Width = 40, Height = 40, ShaderEffect = effect });

        Assert.Equal(Color.Parse(corner), Row(image, 2)[2]);
        AssertNear(Colors.Blue, Row(image, 20)[20]);
    }

    [AvaloniaFact]
    public void ALensOverACroppedBitmapSamplesItsOwnRegionOnly()
    {
        var cropped = new CroppedBitmap(Picture(), new PixelRect(10, 0, 10, 5));

        var image = Place(new FilteredImage { Source = cropped, Stretch = Stretch.Fill, Width = 40, Height = 20, ShaderEffect = LensOf(2) });

        Assert.All(Pixels(image), pixel => AssertNear(Colors.Lime, pixel));
    }

    [AvaloniaFact]
    public void AOnePixelCropDrawsPlainFilteredAndThroughASourceProgram()
    {
        var stripes = new RenderTargetBitmap(new PixelSize(3, 3));
        using (var context = stripes.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.Red, new Rect(0, 0, 3, 3));
            context.FillRectangle(Brushes.Lime, new Rect(1, 0, 1, 3));
        }

        AssertDraws(Colors.Lime, _ => { });
        AssertDraws(Colors.Magenta, image => image.Invert = 1);
        AssertDraws(Colors.Lime, image => image.ShaderEffect = LensOf(1));

        void AssertDraws(Color expected, Action<FilteredImage> effect)
        {
            var image = new FilteredImage { Source = new CroppedBitmap(stripes, new PixelRect(1, 0, 1, 3)), Stretch = Stretch.Fill, Width = 40, Height = 40 };
            effect(image);
            Assert.All(Pixels(Place(image)), pixel => AssertNear(expected, pixel));
        }
    }

    [AvaloniaFact]
    public void WithoutASkiaLeaseASourceEffectDrawsTheBitmapUnfiltered()
    {
        var bitmap = Solid(Colors.Red);
        var source = new SourceImage(bitmap);
        var effect = new ImageEffect(ColorMatrix.Identity, 0, 32, 1, 0, 24, 0.1, 0) { Shader = FilterElement.Program.Of(LensOf(0.5)) };
        var (impl, recorder) = LeaselessContext.Create();
        using var operation = new ImageEffectDrawOperation(bitmap, new Rect(0, 0, 10, 10), new Rect(5, 5, 20, 20), effect, image: source.Retain());

        operation.Render(CreateImmediateContext(impl, false));

        Assert.Equal([(new Rect(0, 0, 10, 10), new Rect(5, 5, 20, 20))], recorder.Bitmaps);
        Assert.Equal(0, recorder.Layers);
        Assert.Equal(0, source.Copies);
    }

    [AvaloniaTheory]
    [InlineData("RippleScale")]
    [InlineData("DissolveScale")]
    [InlineData("DissolveSoftness")]
    public void NoiseTuningBelowAThousandthDrawsAsAThousandth(string property)
    {
        var floor = Pixels(Noisy(property, 1e-3));

        Assert.Equal(floor, Pixels(Noisy(property, 0)));
        Assert.Equal(floor, Pixels(Noisy(property, -5)));
        Assert.NotEqual(floor, Pixels(Noisy(property, 8)));
    }

    [AvaloniaTheory]
    [InlineData("RippleScale", 32, 16)]
    [InlineData("DissolveScale", 24, 12)]
    [InlineData("DissolveSoftness", 0.1, 0.4)]
    [InlineData("Seed", 0, 2)]
    public void UnsetNoiseTuningDrawsAsItsDocumentedDefault(string property, double value, double other)
    {
        var unset = Pixels(Noisy(property, null));

        Assert.Equal(unset, Pixels(Noisy(property, value)));
        Assert.NotEqual(unset, Pixels(Noisy(property, other)));
    }

    [AvaloniaFact]
    public void AnUnsetTintColorIsWhiteAndAnUnsetDuotoneRunsFromBlackToWhite()
    {
        var image = new FilteredImage();
        Assert.Equal((Colors.White, Colors.Black, Colors.White), (image.TintColor, image.DuotoneShadow, image.DuotoneHighlight));

        AssertNear(Color.FromRgb(54, 54, 54), Filtered(Colors.Red, image => image.Tint = 1));
        AssertNear(Color.FromRgb(54, 54, 54), Filtered(Colors.Red, image => image.Duotone = 1));
    }

    [AvaloniaFact]
    public void AnUnsetStretchIsUniformInBothDirectionsAsImagesIs()
    {
        var image = new FilteredImage();

        Assert.Equal((Stretch.Uniform, StretchDirection.Both), (image.Stretch, image.StretchDirection));
        Assert.Equal((new Image().Stretch, new Image().StretchDirection), (image.Stretch, image.StretchDirection));
    }

    private static FilteredImage Noisy(string property, double? value)
    {
        var image = new FilteredImage { Source = Gradient(), Stretch = Stretch.Fill, Width = 60, Height = 60 };
        if (property == "RippleScale")
            image.Ripple = 8;
        else
            image.Dissolve = 0.5;
        if (value is { } set)
        {
            if (property == "Seed")
                image.Seed = (int)set;
            else
            {
                image.SetValue(property switch
                {
                    "RippleScale" => PrestoImageBase.RippleScaleProperty,
                    "DissolveScale" => PrestoImageBase.DissolveScaleProperty,
                    _ => PrestoImageBase.DissolveSoftnessProperty,
                }, set);
            }
        }
        return Place(image);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern ImmediateDrawingContext CreateImmediateContext(IDrawingContextImpl impl, bool ownsImpl);

    // IDrawingContextImpl is not implementable in C#; a proxy stands in for a backend that offers no features.
    public class LeaselessContext : DispatchProxy
    {
        public List<(Rect Source, Rect Destination)> Bitmaps { get; } = [];

        public int Layers { get; private set; }

        public List<double> Opacities { get; } = [];

        public static (IDrawingContextImpl Impl, LeaselessContext Recorder) Create()
        {
            var impl = Create<IDrawingContextImpl, LeaselessContext>();
            return (impl, (LeaselessContext)(object)impl);
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case "DrawBitmap":
                    Bitmaps.Add(((Rect)args![2]!, (Rect)args[3]!));
                    break;
                case "PushLayer":
                    Layers++;
                    break;
                case "PushOpacity":
                    Opacities.Add((double)args![0]!);
                    break;
                case "get_Transform":
                    return Matrix.Identity;
            }
            return null;
        }
    }

    private static FilteredImage Rippled(int seed) =>
        Place(new FilteredImage { Source = Gradient(), Stretch = Stretch.Fill, Width = 60, Height = 60, Ripple = 8, RippleScale = 16, Seed = seed });

    private static FilteredImage Dissolved(Action<FilteredImage> effect)
    {
        var image = new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60, DissolveScale = 8 };
        effect(image);
        return Place(image);
    }

    private static List<Color> Pixels(Control control)
    {
        var pixels = new List<Color>();
        for (var y = 0; y < control.Bounds.Height; y++)
            pixels.AddRange(Row(control, y)[..(int)control.Bounds.Width]);
        return pixels;
    }

    private static Color Filtered(Color color, Action<FilteredImage> filter)
    {
        var image = new FilteredImage { Source = Solid(color) };
        filter(image);
        return Row(Place(image), 5)[5];
    }

    private static RenderTargetBitmap Solid(Color color)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(10, 10));
        using (var context = bitmap.CreateDrawingContext())
            context.FillRectangle(new SolidColorBrush(color), new Rect(0, 0, 10, 10));
        return bitmap;
    }

    // A 40x40 red frame around a blue 20x20 center.
    private static RenderTargetBitmap Framed()
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(40, 40));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.Red, new Rect(0, 0, 40, 40));
            context.FillRectangle(Brushes.Blue, new Rect(10, 10, 20, 20));
        }
        return bitmap;
    }

    private static T Place<T>(T control) where T : Control
    {
        control.HorizontalAlignment = HorizontalAlignment.Left;
        control.VerticalAlignment = VerticalAlignment.Top;
        new Window { Content = control, Background = Brushes.Black, Width = 100, Height = 100 }.Show();
        Tick();
        return control;
    }

    // Red grows to the right and blue downwards, so no two pixels match.
    private static RenderTargetBitmap Gradient()
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(60, 60));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(new LinearGradientBrush
            {
                StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.Parse("100%,0%"),
                GradientStops = { new GradientStop(Color.FromRgb(20, 0, 0), 0), new GradientStop(Colors.Red, 1) },
            }, new Rect(0, 0, 60, 60));
            context.FillRectangle(new LinearGradientBrush
            {
                StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.Parse("0%,100%"),
                GradientStops = { new GradientStop(Color.FromArgb(0, 0, 0, 255), 0), new GradientStop(Color.FromArgb(128, 0, 0, 255), 1) },
            }, new Rect(0, 0, 60, 60));
        }
        return bitmap;
    }

    private static DrawingImage HalvesDrawing() => new(new DrawingGroup
    {
        Children =
        {
            new GeometryDrawing { Brush = Brushes.Blue, Geometry = new RectangleGeometry(new Rect(0, 0, 10, 10)) },
            new GeometryDrawing { Brush = Brushes.Lime, Geometry = new RectangleGeometry(new Rect(10, 0, 10, 10)) },
        },
    });

    // Draws the left half of the source over the left half of the control and the right half over the right.
    private sealed class Cells : PrestoImageBase
    {
        internal ColorMatrix Composed => ImageEffect.Matrix;

        public override void Render(DrawingContext context)
        {
            if (Source is not { } source)
                return;
            var half = Bounds.Width / 2;
            for (var i = 0; i < 2; i++)
            {
                using (context.PushTransform(Matrix.CreateScale(0.5, 1) * Matrix.CreateTranslation(half * i, 0)))
                    DrawImage(context, source, new Rect(source.Size.Width / 2 * i, 0, source.Size.Width / 2, source.Size.Height));
            }
        }
    }

    // Four colored quadrants, so any misplaced or resampled pixel changes the frame.
    private static RenderTargetBitmap Picture()
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(20, 10));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.Red, new Rect(0, 0, 10, 5));
            context.FillRectangle(Brushes.Lime, new Rect(10, 0, 10, 5));
            context.FillRectangle(Brushes.Blue, new Rect(0, 5, 10, 5));
            context.FillRectangle(Brushes.Yellow, new Rect(10, 5, 10, 5));
        }
        return bitmap;
    }
}
