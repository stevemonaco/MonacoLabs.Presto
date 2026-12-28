using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;
using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

/// <summary>The gallery's SkSL assets compile, and <see cref="ShaderPresets"/> builds effects each host accepts.</summary>
public sealed class ShaderAssetsTests
{
    private static readonly Color Backdrop = Colors.Lime;

    [AvaloniaFact]
    public void EveryShaderAssetCompiles()
    {
        var assets = AssetLoader.GetAssets(new Uri("avares://PrestoGallery/Assets/Shaders/"), null)
            .Where(asset => asset.AbsolutePath.EndsWith(".sksl", StringComparison.Ordinal)).ToList();
        var failures = new List<string>();
        foreach (var asset in assets)
        {
            try
            {
                if (!ShaderSupport.CanDraw(ShaderProgram.Load(asset)))
                    failures.Add($"{asset}: cannot draw");
            }
            catch (FormatException e)
            {
                failures.Add($"{asset}: {e.Message}");
            }
        }

        Assert.Contains(assets, asset => asset.AbsolutePath.EndsWith("/radial-wipe.sksl", StringComparison.Ordinal));
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [AvaloniaFact]
    public void EachSourcePresetSamplesContent()
    {
        var sources = ShaderPresets.Lab.Where(preset => !preset.OnCanvas).ToList();

        Assert.Equal(5, sources.Count);
        Assert.All(sources, preset => Assert.Matches(@"uniform\s+shader\s+content\s*;", preset.Program.Sksl));
    }

    [AvaloniaTheory]
    [InlineData("Burn")]
    [InlineData("Swirl")]
    [InlineData("Directional warp")]
    [InlineData("Ripple")]
    [InlineData("Glitch")]
    public void ATransitionShowsTheOldImageAsItStartsAndTheNewOneAsItEnds(string name)
    {
        var (image, window) = Show();
        var animation = image.TransitionTo(Solid(Colors.Blue), Transition(name));

        Seek(animation, 3);
        AssertMostly(Colors.Red, image);
        Seek(animation, 97);
        AssertMostly(Colors.Blue, image);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void BurningToATransparentImageEndsTransparent()
    {
        var (image, window) = Show();
        var animation = image.TransitionTo(Solid(Colors.Transparent), Transition("Burn"));

        Seek(animation, 97);
        AssertMostly(Backdrop, image);
        SceneHarness.Close(window);
    }

    private static ImageTransition Transition(string name) => new()
    {
        Kind = ImageTransitionKind.Shader,
        Effect = ShaderPresets.Transitions.Single(preset => preset.Name == name).CreateEffect(),
        Builder = Presto.Build().Duration(100).Ease(Eases.None),
    };

    private static (FilteredImage Image, Window Window) Show()
    {
        var image = new FilteredImage { Source = Solid(Colors.Red), Stretch = Stretch.Fill, Width = 60, Height = 60 };
        var host = new Border
        {
            Background = new SolidColorBrush(Backdrop),
            Child = image,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        return (image, SceneHarness.Show(host, 100, 100));
    }

    private static void Seek(Animation animation, double time)
    {
        animation.Pause();
        animation.Seek(time);
        TestFrames.Tick();
    }

    // A front may just touch the image at either end, so nine pixels in ten must show the expected color.
    private static void AssertMostly(Color expected, FilteredImage image)
    {
        var (pixels, stride) = SceneHarness.Capture(image);
        var matching = 0;
        for (var y = 0; y < 60; y++)
        {
            for (var x = 0; x < 60; x++)
            {
                var i = (y * stride) + (x * 4);
                if (Math.Abs(pixels[i] - expected.R) <= 24 && Math.Abs(pixels[i + 1] - expected.G) <= 24 && Math.Abs(pixels[i + 2] - expected.B) <= 24)
                    matching++;
            }
        }
        Assert.True(matching >= 3240, $"{matching} of 3600 pixels near {expected}");
    }

    private static RenderTargetBitmap Solid(Color color)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(10, 10));
        using (var context = bitmap.CreateDrawingContext())
            context.FillRectangle(new SolidColorBrush(color), new Rect(0, 0, 10, 10));
        return bitmap;
    }
}
