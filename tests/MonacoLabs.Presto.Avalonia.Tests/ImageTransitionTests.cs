using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="FilteredImage.TransitionTo(IImage?, ImageTransition)"/> composites the outgoing and incoming images by its progress.</summary>
public sealed class ImageTransitionTests : CompositorTestBase
{
    public static TheoryData<ImageTransitionKind> Kinds() => new(Enum.GetValues<ImageTransitionKind>());

    [AvaloniaTheory]
    [MemberData(nameof(Kinds))]
    public void ProgressZeroDrawsTheOldImageAndOneTheNew(ImageTransitionKind kind)
    {
        var (image, animation) = RedToBlue(kind);

        Seek(animation, 0);
        Assert.Equal(0, image.TransitionProgress);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Red, pixel, 3));

        Seek(animation, 100);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Blue, pixel, 3));
    }

    [AvaloniaFact]
    public void AutomationReadsOneNamedImageThroughATransition()
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Crossfade);
        AutomationProperties.SetName(image, "Skyline");
        var peer = AutomationTree.Peer(image);

        AutomationTree.AssertSilent(image, () => Seek(animation, 50));

        Assert.NotNull(image.Outgoing);
        Assert.Equal((true, "Skyline"), (peer.IsControlElement(), peer.GetName()));
        Assert.Empty(peer.GetChildren());
    }

    [AvaloniaFact]
    public void AHalfCrossfadeOfAnOpaquePairDoesNotDarken()
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Crossfade);

        Seek(animation, 50);

        Assert.All(Pixels(image), pixel => AssertNear(Color.FromRgb(128, 0, 128), pixel, 3));
    }

    [AvaloniaTheory]
    [InlineData(25)]
    [InlineData(50)]
    [InlineData(75)]
    public void AnOpaqueRipplePairNeverDarkens(double time)
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Ripple);

        Seek(animation, time);

        Assert.All(Pixels(image), pixel => Assert.True(pixel.R + pixel.B >= 250, $"{pixel} darkened"));
    }

    public static TheoryData<ImageTransitionKind, Stretch> KindsAndStretches()
    {
        var data = new TheoryData<ImageTransitionKind, Stretch>();
        foreach (var kind in Enum.GetValues<ImageTransitionKind>())
        {
            foreach (var stretch in (Stretch[])[Stretch.None, Stretch.Fill, Stretch.Uniform, Stretch.UniformToFill])
                data.Add(kind, stretch);
        }

        return data;
    }

    [AvaloniaTheory]
    [MemberData(nameof(KindsAndStretches))]
    public void TheOldImageNeverShowsBesideANewOneOfAnotherAspect(ImageTransitionKind kind, Stretch stretch)
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red, 20, 10), Stretch = stretch, Width = 100, Height = 100 });
        image.HorizontalAlignment = HorizontalAlignment.Center;
        var animation = image.TransitionTo(Solid(Colors.Blue, 10, 20), Of(kind, Linear));

        foreach (var time in (double[])[0, 25, 50, 90])
        {
            Seek(animation, time);
            if (stretch == Stretch.Uniform)
                Assert.Equal(new Rect(25, 0, 50, 100), image.Bounds);
            Assert.Equal(0, ShownOutside(image));
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Kinds))]
    public void AnInterruptedTransitionNeverShowsBesideANewImageOfAnotherAspect(ImageTransitionKind kind)
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red, 20, 10), Width = 100, Height = 100 });
        image.HorizontalAlignment = HorizontalAlignment.Center;
        Seek(image.TransitionTo(Solid(Colors.Lime, 20, 10), ImageTransitionKind.Crossfade, Linear), 50);
        var animation = image.TransitionTo(Solid(Colors.Blue, 10, 20), Of(kind, Linear));

        foreach (var time in (double[])[0, 25, 50, 90])
        {
            Seek(animation, time);
            Assert.Equal(new Rect(25, 0, 50, 100), image.Bounds);
            Assert.Equal(0, ShownOutside(image));
        }
    }

    [AvaloniaFact]
    public void AHalfDissolveShowsRedAndBluePixels()
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Dissolve);

        Seek(animation, 50);
        var pixels = Pixels(image);

        Assert.Contains(Colors.Red, pixels);
        Assert.Contains(Colors.Blue, pixels);
    }

    [AvaloniaTheory]
    [InlineData(ImageTransitionKind.Ripple)]
    [InlineData(ImageTransitionKind.Wipe)]
    public void BothImagesContributeMidway(ImageTransitionKind kind)
    {
        var (image, animation) = RedToBlue(kind);

        Seek(animation, 50);
        var pixels = Pixels(image);

        Assert.Contains(pixels, pixel => pixel.R > 30);
        Assert.Contains(pixels, pixel => pixel.B > 30);
    }

    [AvaloniaFact]
    public void PixelateBlocksTheOldImageThenTheNewOne()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60 });
        var animation = image.TransitionTo(Halves(), ImageTransitionKind.Pixelate, Linear);

        Seek(animation, 25);
        Assert.All(Row(image, 45)[..60], pixel => AssertNear(Colors.Red, pixel, 3));

        // Blocks of 12.5 DIPs put x = 29 and 31 in the block sampled at x = 25, either side of the halves' seam.
        Seek(animation, 75);
        Assert.Equal(Row(image, 5)[29], Row(image, 5)[31]);

        Seek(animation, 100);
        Assert.NotEqual(Row(image, 5)[29], Row(image, 5)[31]);
    }

    [AvaloniaTheory]
    [InlineData(25)]
    [InlineData(40)]
    [InlineData(75)]
    public void APixelateTransitionNeverDarkensTheEdgeBlocks(double time)
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Pixelate);

        Seek(animation, time);

        Assert.All(Pixels(image), pixel => AssertNear(time < 50 ? Colors.Red : Colors.Blue, pixel, 3));
    }

    [AvaloniaFact]
    public void TwoDrawingsAreEachRasterizedOnceThroughATransition()
    {
        var image = Place(new FilteredImage { Source = Drawing(Brushes.Red), Stretch = Stretch.Fill, Width = 60, Height = 60, Grayscale = 1 });
        var animation = image.TransitionTo(Drawing(Brushes.Blue), ImageTransitionKind.Crossfade, Linear);
        Seek(animation, 10);
        Assert.Equal(2, image.Rasterizations);

        foreach (var time in (double[])[30, 50, 70, 90])
            Seek(animation, time);

        Assert.Equal(2, image.Rasterizations);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Kinds))]
    public void AnEmptyDrawingTransitionsToAnImageInEveryKind(ImageTransitionKind kind)
    {
        var flat = new DrawingImage(new GeometryDrawing { Brush = Brushes.Red, Geometry = new RectangleGeometry(new Rect(0, 0, 0, 10)) });
        foreach (var empty in (DrawingImage[])[new(), flat])
        {
            var image = Place(new FilteredImage { Source = empty, Stretch = Stretch.Fill, Width = 60, Height = 60 });

            var animation = image.TransitionTo(Solid(Colors.Blue), Of(kind, Linear));
            foreach (var time in (double[])[0, 25, 75])
                Seek(animation, time);
            Seek(animation, 50);
            if (kind is ImageTransitionKind.Crossfade or ImageTransitionKind.Shader)
                Assert.All(Pixels(image), pixel => AssertNear(Color.FromRgb(0, 0, 128), pixel, 3));
            Seek(animation, 100);
            Assert.All(Pixels(image), pixel => AssertNear(Colors.Blue, pixel, 3));

            var back = image.TransitionTo(empty, Of(kind, Linear));
            foreach (var time in (double[])[0, 25, 50, 75, 100])
                Seek(back, time);
            Assert.Equal(0, CountPixels(WindowOf(image), new Rect(0, 0, 100, 100), Colors.Black));
            Assert.Equal(0, image.Rasterizations);
        }
    }

    [AvaloniaFact]
    public void CompletingReleasesTheOutgoingImage()
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Dissolve);
        Assert.NotNull(image.Outgoing);
        var done = animation.Then();

        Frames.Advance(150, 10);
        Tick();

        Assert.True(done.IsCompletedSuccessfully);
        Assert.Null(image.Outgoing);
        Assert.Equal(1, image.TransitionProgress);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Kinds))]
    public void SpringSourceTransitionCompletesWithOvershootWithoutPrematureRelease(ImageTransitionKind kind)
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60, DissolveScale = 8 });
        var animation = image.TransitionTo(Solid(Colors.Blue), Of(kind, Presto.Build().Ease(Springs.Bouncy)));

        var sawOvershoot = false;
        for (var i = 0; i < 200 && !animation.Completed; i++)
        {
            Frames.Advance(16);
            Tick();
            if (!animation.Completed && image.TransitionProgress > 1)
            {
                sawOvershoot = true;
                Assert.NotNull(image.Outgoing);
            }
        }

        Assert.True(sawOvershoot, "spring transition never overshot 1");
        Assert.True(animation.Completed);
        Assert.Null(image.Outgoing);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Blue, pixel, 3));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnInterruptionStartsFromTheCompositeOnScreenAndEndsOnTheNewSource(bool viaSource)
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Crossfade);
        var dissolve = new ImageTransition { Kind = ImageTransitionKind.Dissolve, Builder = Linear };
        Frames.Advance(50, 10);
        Tick();
        var before = Capture(image);

        if (viaSource)
        {
            image.SourceTransition = dissolve;
            image.Source = Solid(Colors.Lime);
        }
        else
        {
            image.TransitionTo(Solid(Colors.Lime), dissolve);
        }

        Assert.IsType<RenderTargetBitmap>(image.Outgoing);
        Tick();
        Assert.True(Difference(before, Capture(image)) < 1);
        Assert.True(animation.Canceled);

        Frames.Advance(150, 10);
        Tick();
        Assert.Null(image.Outgoing);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Lime, pixel, 3));
    }

    [AvaloniaTheory]
    [InlineData(ImageTransitionKind.Crossfade)]
    [InlineData(ImageTransitionKind.Shader)]
    public void ColorFiltersApplyToBothImagesMidTransition(ImageTransitionKind kind)
    {
        var (image, animation) = RedToBlue(kind);
        image.Grayscale = 1;

        Seek(animation, 50);

        Assert.All(Pixels(image), pixel =>
        {
            Assert.True(pixel.R > 10);
            Assert.InRange(pixel.G, pixel.R - 3, pixel.R + 3);
            Assert.InRange(pixel.B, pixel.R - 3, pixel.R + 3);
        });
    }

    [AvaloniaFact]
    public void RevertSnapsToTheNewSource()
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Wipe);
        Seek(animation, 50);

        animation.Revert();
        Tick();

        Assert.Null(image.Outgoing);
        Assert.Equal(1, image.TransitionProgress);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Blue, pixel, 3));
    }

    [AvaloniaFact]
    public void CancelingOrMutedCompletionReleasesOutgoingAndDrawsNewSourceAlone()
    {
        var (canceledImage, canceledAnimation) = RedToBlue(ImageTransitionKind.Crossfade);
        Frames.Advance(50, 10);
        Tick();
        Assert.NotNull(canceledImage.Outgoing);

        canceledAnimation.Cancel();
        Tick();

        Assert.Null(canceledImage.Outgoing);
        Assert.All(Pixels(canceledImage), pixel => AssertNear(Colors.Blue, pixel, 3));

        var (removedImage, _) = RedToBlue(ImageTransitionKind.Crossfade);
        Frames.Advance(50, 10);
        Tick();
        Assert.NotNull(removedImage.Outgoing);

        Presto.Remove(removedImage);
        Tick();

        Assert.Null(removedImage.Outgoing);
        Assert.All(Pixels(removedImage), pixel => AssertNear(Colors.Blue, pixel, 3));

        var (mutedImage, mutedAnimation) = RedToBlue(ImageTransitionKind.Crossfade);
        Frames.Advance(50, 10);
        Tick();
        Assert.NotNull(mutedImage.Outgoing);

        mutedAnimation.Complete(muteCallbacks: true);
        Tick();

        Assert.Null(mutedImage.Outgoing);
        Assert.Equal(1, mutedImage.TransitionProgress);
        Assert.All(Pixels(mutedImage), pixel => AssertNear(Colors.Blue, pixel, 3));
    }

    [AvaloniaFact]
    public void TheSameSourceWithNoTransitionRunningChangesNothingButStillRunsTheTiming()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60 });
        var animation = image.TransitionTo(image.Source, ImageTransitionKind.Crossfade, Linear);

        Frames.Advance(50, 10);
        Tick();
        Assert.Null(image.Outgoing);
        Assert.Equal(1, image.TransitionProgress);
        Assert.All(Pixels(image), pixel => Assert.Equal(Colors.Red, pixel));

        Frames.Advance(100, 10);
        Assert.True(animation.Completed);
    }

    [AvaloniaFact]
    public void WithSourceTransitionAssigningSourcePlaysATransition()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), SourceTransition = Crossfade, Stretch = Stretch.Fill, Width = 60, Height = 60 });

        image.Source = Solid(Colors.Blue);
        Frames.Advance(50, 10);
        Tick();
        Assert.All(Pixels(image), pixel => Assert.True(pixel.R > 30 && pixel.B > 30));

        Frames.Advance(150, 10);
        Tick();
        Assert.Null(image.Outgoing);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Blue, pixel, 3));
    }

    [AvaloniaTheory]
    [InlineData("3")]
    [InlineData("1 800")]
    [InlineData("Swirl")]
    [InlineData("Crossfade,Dissolve")]
    [InlineData("Shader")]
    [InlineData("shader 800")]
    public void ParseRejectsNumericUndefinedAndShaderKinds(string s) => Assert.Throws<FormatException>(() => ImageTransition.Parse(s));

    private const string Wiping = "uniform shader from; uniform shader to; uniform float2 size; uniform float progress;"
        + " half4 main(float2 p) { return p.x < size.x * progress ? to.eval(p) : from.eval(p); }";

    [AvaloniaFact]
    public void AMidwayWipeProgramShowsTheNewImageOnTheLeftAndTheOldOnTheRight()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60 });
        var wipe = new ImageTransition { Kind = ImageTransitionKind.Shader, Effect = new(ShaderProgram.Shader(Wiping)), Builder = Linear };

        Seek(image.TransitionTo(Solid(Colors.Blue), wipe), 50);

        var row = Row(image, 30);
        Assert.All(row[..30], pixel => AssertNear(Colors.Blue, pixel, 3));
        Assert.All(row[30..60], pixel => AssertNear(Colors.Red, pixel, 3));
    }

    [AvaloniaFact]
    public void AnInterruptedShaderTransitionStartsFromTheSnapshot()
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Crossfade);
        Seek(animation, 50);

        var shader = image.TransitionTo(Solid(Colors.Lime), Of(ImageTransitionKind.Shader, Linear));
        Seek(shader, 0);
        Assert.IsType<RenderTargetBitmap>(image.Outgoing);
        Assert.All(Pixels(image), pixel => AssertNear(Color.FromRgb(128, 0, 128), pixel, 3));

        Seek(shader, 50);
        Assert.All(Pixels(image), pixel => AssertNear(Color.FromRgb(64, 128, 64), pixel, 3));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AShaderTransitionDrawsEachImageThroughTheShaderEffectUnlessItSamplesItsSource(bool source)
    {
        var (image, animation) = RedToBlue(ImageTransitionKind.Shader);
        image.ShaderEffect = new(source
            ? ShaderProgram.Shader("uniform shader content; half4 main(float2 p) { return content.eval(p) * half4(1, 0, 0, 1); }")
            : ShaderProgram.ColorFilter("half4 main(half4 c) { return c * half4(1, 0, 0, 1); }"));

        Seek(animation, 50);

        Assert.All(Pixels(image), pixel => AssertNear(Color.FromRgb(128, 0, source ? (byte)128 : (byte)0), pixel, 3));
    }

    [AvaloniaFact]
    public void ATransitionUniformRedrawsAndProgressNeverReachesTheAppsEffect()
    {
        var effect = new ShaderEffect(ShaderProgram.Shader(
            "uniform shader from; uniform shader to; uniform float progress; uniform float amount; half4 main(float2 p) { return mix(from.eval(p), to.eval(p), progress * amount); }"));
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60 });
        Seek(image.TransitionTo(Solid(Colors.Blue), new ImageTransition { Kind = ImageTransitionKind.Shader, Effect = effect, Builder = Linear }), 50);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Red, pixel, 3));

        effect["amount"] = 1;
        Tick();

        Assert.All(Pixels(image), pixel => AssertNear(Color.FromRgb(128, 0, 128), pixel, 3));
        Assert.Equal(0, effect["progress"]);
    }

    [AvaloniaFact]
    public void AShaderTransitionWithoutATransitionProgramThrowsAndLeavesTheSourceUnchanged()
    {
        var red = Solid(Colors.Red);
        var image = Place(new FilteredImage { Source = red, Stretch = Stretch.Fill, Width = 60, Height = 60 });
        var mask = new ShaderEffect(ShaderProgram.Shader("half4 main(float2 p) { return half4(1); }"));

        Assert.Throws<ArgumentException>(() => image.TransitionTo(Solid(Colors.Blue), ImageTransitionKind.Shader));
        Assert.Throws<ArgumentException>(() => image.TransitionTo(Solid(Colors.Blue), new ImageTransition { Kind = ImageTransitionKind.Shader, Effect = mask }));
        Assert.Throws<ArgumentException>(() => image.SourceTransition = new() { Kind = ImageTransitionKind.Shader });

        Assert.Same(red, image.Source);
        Assert.Null(image.SourceTransition);
        Assert.Null(image.Outgoing);
    }

    [AvaloniaFact]
    public void WithoutShaderSupportAShaderTransitionDrawsAsACrossfade()
    {
        var (from, to) = (new SourceImage(Solid(Colors.Red)), new SourceImage(Solid(Colors.Blue, 5, 5)));
        var (impl, recorder) = FilteredImageTests.LeaselessContext.Create();
        using var operation = new ImageTransitionDrawOperation(new Rect(0, 0, 60, 60), FilterElement.Program.Of(Mixing()),
            (Child("from", from), null), (Child("to", to), null), 0.25);

        operation.Render(CreateImmediateContext(impl, false));

        Assert.Equal([(new Rect(0, 0, 10, 10), new Rect(0, 0, 60, 60)), (new Rect(0, 0, 5, 5), new Rect(0, 0, 60, 60))], recorder.Bitmaps);
        Assert.Equal([0.25], recorder.Opacities);
        Assert.Equal(0, recorder.Layers);
        Assert.Equal(0, from.Copies + to.Copies);

        static SourceChild Child(string name, SourceImage image) =>
            new(name, image, new Rect(image.Bitmap.Size), new Rect(0, 0, 60, 60), new FilterChain([]));
    }

    [AvaloniaFact]
    public void AnUncompiledTransitionProgramDrawsAsACrossfade()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60 });
        var uncompiled = new ShaderEffect(ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader(Wiping)));

        Seek(image.TransitionTo(Solid(Colors.Blue), new ImageTransition { Kind = ImageTransitionKind.Shader, Effect = uncompiled, Builder = Linear }), 50);

        Assert.All(Pixels(image), pixel => AssertNear(Color.FromRgb(128, 0, 128), pixel, 3));
    }

    private static readonly ShaderProgram s_mixing = ShaderProgram.Shader(
        "uniform shader from; uniform shader to; uniform float progress; half4 main(float2 p) { return mix(from.eval(p), to.eval(p), progress); }");

    private static ShaderEffect Mixing() => new(s_mixing);

    private static ImageTransition Of(ImageTransitionKind kind, AnimationBuilder builder) =>
        new() { Kind = kind, Builder = builder, Effect = kind == ImageTransitionKind.Shader ? Mixing() : null };

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern ImmediateDrawingContext CreateImmediateContext(IDrawingContextImpl impl, bool ownsImpl);

    [AvaloniaFact]
    public void WithoutSourceTransitionSourceSnaps()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60 });

        image.Source = Solid(Colors.Blue);
        Tick();

        Assert.Null(image.Outgoing);
        Assert.Equal(1, image.TransitionProgress);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Blue, pixel, 3));
    }

    [AvaloniaFact]
    public void SettingSourceBeforeAttachDoesNotTransition()
    {
        var image = new FilteredImage { Source = Solid(Colors.Red), SourceTransition = Crossfade, Stretch = Stretch.Fill, Width = 60, Height = 60 };
        image.Source = Solid(Colors.Blue);

        Place(image);

        Assert.Null(image.Outgoing);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Blue, pixel, 3));
    }

    [AvaloniaFact]
    public void ABoundSourceChangeTransitions()
    {
        var holder = new Border { Tag = Solid(Colors.Red) };
        var image = new FilteredImage { SourceTransition = Crossfade, Stretch = Stretch.Fill, Width = 60, Height = 60 };
        image.Bind(PrestoImageBase.SourceProperty, new Binding(nameof(Border.Tag)) { Source = holder });
        Place(image);

        holder.Tag = Solid(Colors.Blue);
        Assert.NotNull(image.Outgoing);
    }

    [AvaloniaFact]
    public void DetachingMidTransitionReleasesTheOutgoingImage()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), SourceTransition = Crossfade, Stretch = Stretch.Fill, Width = 60, Height = 60 });
        image.Source = Solid(Colors.Blue);
        Frames.Advance(50, 10);
        Tick();
        image.Source = Solid(Colors.Lime);
        var snapshot = Assert.IsType<RenderTargetBitmap>(image.Outgoing);

        ((Window)image.Parent!).Content = null;
        Tick();

        Assert.Null(image.Outgoing);
        Assert.ThrowsAny<ObjectDisposedException>(() => snapshot.CreateDrawingContext());
    }

    [AvaloniaFact]
    public void XamlGivesSourceTransitionAsAStringAStyleSetterOrAnElement()
    {
        var view = Place(new ImageTransitionXamlView());

        Assert.Equal(ImageTransitionKind.Wipe, view.Parsed.SourceTransition!.Kind);
        Assert.Equal(800, view.Parsed.TransitionTo(Solid(Colors.Blue), view.Parsed.SourceTransition).Duration);
        Assert.Equal(ImageTransitionKind.Pixelate, view.Styled.SourceTransition!.Kind);
        Assert.Equal(new ImageTransition { Kind = ImageTransitionKind.Ripple, PeakRipple = 8 }, view.Element.SourceTransition);
    }

    [AvaloniaFact]
    public void WithoutABuilderATransitionPlaysSixHundredMillisecondsEasedInOutQuad()
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60 });

        var animation = image.TransitionTo(Solid(Colors.Blue), new ImageTransition());
        Assert.Equal(600, animation.Duration, 6);
        Seek(animation, 150);
        Assert.Equal(Eases.InOutQuad(0.25), image.TransitionProgress, 6);

        var timed = image.TransitionTo(Solid(Colors.Lime), new ImageTransition { Builder = Linear });
        Assert.Equal(100, timed.Duration, 6);
        Seek(timed, 25);
        Assert.Equal(0.25, image.TransitionProgress, 6);
    }

    [AvaloniaFact]
    public void TransitionToDoesNotAlsoPlayTheSourceTransitionForItsOwnSourceWrite()
    {
        var red = Solid(Colors.Red);
        var image = Place(new FilteredImage
        {
            Source = red, SourceTransition = new() { Kind = ImageTransitionKind.Wipe, Builder = Linear }, Stretch = Stretch.Fill, Width = 60, Height = 60,
        });

        var animation = image.TransitionTo(Solid(Colors.Blue), ImageTransitionKind.Crossfade, Linear);
        Seek(animation, 50);

        Assert.Same(red, image.Outgoing);
        Assert.False(animation.Canceled);
        Assert.All(Pixels(image), pixel => AssertNear(Color.FromRgb(128, 0, 128), pixel, 3));
    }

    [AvaloniaFact]
    public void ASourceChangeMidTransitionWithoutSourceTransitionRetargetsTheRunningTransition()
    {
        var red = Solid(Colors.Red);
        var image = Place(new FilteredImage { Source = red, Stretch = Stretch.Fill, Width = 60, Height = 60 });
        var animation = image.TransitionTo(Solid(Colors.Blue), ImageTransitionKind.Crossfade, Linear);
        Seek(animation, 50);

        image.Source = Solid(Colors.Lime);
        Tick();

        Assert.Same(red, image.Outgoing);
        Assert.False(animation.Canceled);
        Assert.All(Pixels(image), pixel => AssertNear(Color.FromRgb(128, 128, 0), pixel, 3));
        Seek(animation, 100);
        Assert.All(Pixels(image), pixel => AssertNear(Colors.Lime, pixel, 3));
    }

    [AvaloniaTheory]
    [InlineData("Kind")]
    [InlineData("Angle")]
    [InlineData("Feather")]
    [InlineData("PeakPixelate")]
    [InlineData("PeakRipple")]
    public void AnUnsetTransitionTuningPlaysAsItsDocumentedDefault(string tuning)
    {
        var (unset, documented, other) = tuning switch
        {
            "Kind" => (new ImageTransition(), new ImageTransition { Kind = ImageTransitionKind.Crossfade }, new ImageTransition { Kind = ImageTransitionKind.Ripple }),
            "Angle" => (new ImageTransition { Kind = ImageTransitionKind.Wipe }, new ImageTransition { Kind = ImageTransitionKind.Wipe, Angle = 0 },
                new ImageTransition { Kind = ImageTransitionKind.Wipe, Angle = 90 }),
            "Feather" => (new ImageTransition { Kind = ImageTransitionKind.Wipe }, new ImageTransition { Kind = ImageTransitionKind.Wipe, Feather = 0.2 },
                new ImageTransition { Kind = ImageTransitionKind.Wipe, Feather = 0.6 }),
            "PeakPixelate" => (new ImageTransition { Kind = ImageTransitionKind.Pixelate }, new ImageTransition { Kind = ImageTransitionKind.Pixelate, PeakPixelate = 24 },
                new ImageTransition { Kind = ImageTransitionKind.Pixelate, PeakPixelate = 8 }),
            _ => (new ImageTransition { Kind = ImageTransitionKind.Ripple }, new ImageTransition { Kind = ImageTransitionKind.Ripple, PeakRipple = 20 },
                new ImageTransition { Kind = ImageTransitionKind.Ripple, PeakRipple = 5 }),
        };
        var midway = Midway((image, red) => image.TransitionTo(red, unset with { Builder = Linear }));

        Assert.Equal(midway, Midway((image, red) => image.TransitionTo(red, documented with { Builder = Linear })));
        Assert.NotEqual(midway, Midway((image, red) => image.TransitionTo(red, other with { Builder = Linear })));
        if (tuning == "Kind")
            Assert.Equal(midway, Midway((image, red) => image.TransitionTo(red, builder: Linear)));
    }

    private static byte[] Midway(Func<FilteredImage, IImage, Animation> transition)
    {
        var image = Place(new FilteredImage { Source = Halves(), Stretch = Stretch.Fill, Width = 60, Height = 60 });
        Seek(transition(image, Solid(Colors.Red)), 40);
        return Capture(image);
    }

    private static AnimationBuilder Linear => Presto.Build().Duration(100).Ease(Eases.None);

    private static ImageTransition Crossfade => new() { Builder = Linear };

    private static (FilteredImage Image, Animation Animation) RedToBlue(ImageTransitionKind kind)
    {
        var image = Place(new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60, DissolveScale = 8 });
        return (image, image.TransitionTo(Solid(Colors.Blue), Of(kind, Linear)));
    }

    private static void Seek(Animation animation, double time)
    {
        animation.Pause();
        animation.Seek(time);
        Tick();
    }

    private static List<Color> Pixels(Control control)
    {
        var pixels = new List<Color>();
        for (var y = 0; y < control.Bounds.Height; y++)
            pixels.AddRange(Row(control, y)[..(int)control.Bounds.Width]);
        return pixels;
    }

    private static int ShownOutside(Control control)
    {
        var slot = SlotOf(control);
        var count = 0;
        for (var y = 0; y < 100; y++)
        {
            var row = Row(control, y);
            for (var x = 0; x < 100; x++)
            {
                if (!slot.Contains(new Point(x + 0.5, y + 0.5)) && row[x] != Colors.Black)
                    count++;
            }
        }
        return count;
    }

    private static RenderTargetBitmap Solid(Color color, int width = 10, int height = 10)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(width, height));
        using (var context = bitmap.CreateDrawingContext())
            context.FillRectangle(new SolidColorBrush(color), new Rect(0, 0, width, height));
        return bitmap;
    }

    private static DrawingImage Drawing(IBrush brush) =>
        new(new GeometryDrawing { Brush = brush, Geometry = new RectangleGeometry(new Rect(0, 0, 10, 10)) });

    private static RenderTargetBitmap Halves()
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(20, 10));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.Blue, new Rect(0, 0, 10, 10));
            context.FillRectangle(Brushes.Lime, new Rect(10, 0, 10, 10));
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
}
