using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Rendering.Composition;

namespace MonacoLabs.Presto.Tests;

/// <summary>The effect shorthands: <c>Blur</c> and the <c>Shadow*</c> channels over one bridge-owned effect (MOTION-KIT-PLAN §3.4).</summary>
public sealed class EffectTests : CompositorTestBase
{
    [AvaloniaFact]
    public void BlurAnimatesTheRadius()
    {
        var border = new Border();

        Seeked(border, new() { ["Blur"] = 8 }, 0.5);

        Assert.Equal(4, Assert.IsType<BlurEffect>(border.Effect).Radius, 6);
    }

    [AvaloniaFact]
    public void BlurStartsFromTheUsersBlurRadius()
    {
        var own = new BlurEffect { Radius = 10 };
        var border = new Border { Effect = own };

        Seeked(border, new() { ["Blur"] = 20 }, 0.5);

        Assert.Equal(15, Assert.IsType<BlurEffect>(border.Effect).Radius, 6);
        Assert.Equal(10, own.Radius);
    }

    [AvaloniaTheory]
    [InlineData("Blur")]
    [InlineData("ShadowX")]
    public void RevertRestoresTheUsersOwnEffect(string shorthand)
    {
        IEffect own = shorthand == "Blur" ? new BlurEffect { Radius = 2 } : new DropShadowEffect { OffsetX = 2 };
        var border = new Border { Effect = own };

        var animation = Seeked(border, new() { [shorthand] = 12 });
        Assert.NotSame(own, border.Effect);

        animation.Revert();

        Assert.Same(own, border.Effect);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlurBackToZeroRestoresTheUsersEffectOrNone(bool withOwnEffect)
    {
        var own = withOwnEffect ? new DropShadowEffect() : null;
        var border = new Border { Effect = own };
        Seeked(border, new() { ["Blur"] = 8 });

        Seeked(border, new() { ["Blur"] = 0 });

        Assert.Same(own, border.Effect);
    }

    [AvaloniaFact]
    public void BackdropBlurAnimatesABlurOnTheBackdropEffect()
    {
        var border = new Border();

        var animation = Seeked(border, new() { ["BackdropBlur"] = 8 }, 0.5);
        var blur = Assert.IsType<BlurEffect>(border.BackdropEffect);
        Assert.Equal(4, blur.Radius, 6);
        animation.Seek(animation.Duration);

        Assert.Same(blur, border.BackdropEffect);
        Assert.Equal(8, blur.Radius, 6);
        Assert.Null(border.Effect);
    }

    [AvaloniaFact]
    public void BackdropBlurStartsFromTheUsersBackdropBlurAndRevertRestoresIt()
    {
        var own = new BlurEffect { Radius = 10 };
        var border = new Border { BackdropEffect = own };

        var animation = Seeked(border, new() { ["BackdropBlur"] = 20 }, 0.5);
        Assert.Equal(15, Assert.IsType<BlurEffect>(border.BackdropEffect).Radius, 6);
        Assert.Equal(10, own.Radius);
        Assert.Equal(15, (double)Presto.Get(border, "BackdropBlur")!, 6);

        animation.Revert();

        Assert.Same(own, border.BackdropEffect);
        Assert.Equal(10, (double)Presto.Get(border, "BackdropBlur")!, 6);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BackdropBlurBackToZeroRemovesItsBlur(bool withOwnEffect)
    {
        var own = withOwnEffect ? new DropShadowEffect() : null;
        var border = new Border { BackdropEffect = own };
        Seeked(border, new() { ["BackdropBlur"] = 8 });

        Seeked(border, new() { ["BackdropBlur"] = 0 });

        Assert.Same(own, border.BackdropEffect);
    }

    private static readonly Rect s_bar = new(30, 40, 40, 20);

    private static CompositionSolidColorVisual? ScrimOf(Visual visual) => ElementComposition.GetElementChildVisual(visual) as CompositionSolidColorVisual;

    [AvaloniaFact]
    public void ScrimDrawsABlackOverlayAtTheAnimatedOpacity()
    {
        var bar = ShowBar();

        var animation = Seeked(bar, new() { ["Scrim"] = 1 }, 0.5);
        Tick();

        var overlay = ScrimOf(bar)!;
        Assert.Equal((Colors.Black, .5f), (overlay.Color, overlay.Opacity));
        AssertNear(Color.FromRgb(128, 0, 0), Center(bar));
        Assert.Equal(s_bar, Extent(bar, pixel => pixel != Colors.White));

        animation.Seek(animation.Duration);
        Seeked(bar, new() { ["Scrim"] = 3 });
        Tick();

        Assert.Same(overlay, ScrimOf(bar));
        Assert.Equal(1, overlay.Opacity);
        Assert.Equal(s_bar, Extent(bar, Colors.Black));
    }

    [AvaloniaFact]
    public void AScrimOverlayFollowsItsVisualsSize()
    {
        var bar = ShowBar();
        Seeked(bar, new() { ["Scrim"] = 1 });
        Tick();
        Assert.Equal(s_bar, Extent(bar, Colors.Black));

        (bar.Width, bar.Height) = (60, 30);
        Tick();

        Assert.Equal(new Rect(30, 40, 60, 30), Extent(bar, Colors.Black));
        Assert.Null(Extent(bar, Colors.Red));
    }

    [AvaloniaFact]
    public void AScrimAtZeroOrRevertedLeavesNoOverlay()
    {
        var bar = ShowBar();
        Presto.Set(bar, new() { ["Scrim"] = 0 });
        Assert.Null(ScrimOf(bar));

        var animation = Seeked(bar, new() { ["Scrim"] = .6 });
        Assert.NotNull(ScrimOf(bar));
        animation.Seek(0);
        Assert.Null(ScrimOf(bar));

        animation.Seek(animation.Duration);
        Assert.NotNull(ScrimOf(bar));
        animation.Revert();
        Tick();

        Assert.Null(ScrimOf(bar));
        Assert.Equal(0d, Presto.Get(bar, "Scrim"));
        Assert.Equal(Colors.Red, Center(bar));
    }

    [AvaloniaFact]
    public void ScrimStartsFromTheOverlaysCurrentOpacity()
    {
        var bar = ShowBar();
        Assert.Equal(0d, Presto.Get(bar, "Scrim"));
        Seeked(bar, new() { ["Scrim"] = .8 });
        Assert.Equal(.8, (double)Presto.Get(bar, "Scrim")!, 6);

        Seeked(bar, new() { ["Scrim"] = .2 }, 0.5);

        Assert.Equal(.5, ScrimOf(bar)!.Opacity, 6);
        Assert.Equal(.5, (double)Presto.Get(bar, "Scrim")!, 6);
    }

    [AvaloniaFact]
    public void AScrimWrittenBeforeItsVisualAttachesIsDrawnWhenItDoes()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20, [Canvas.LeftProperty] = 30d, [Canvas.TopProperty] = 40d };
        Seeked(bar, new() { ["Scrim"] = .5 });
        Assert.Null(ScrimOf(bar));
        Assert.Equal(.5, (double)Presto.Get(bar, "Scrim")!, 6);

        var window = new Window { Content = new Canvas { Children = { bar } }, Background = Brushes.White, Width = 100, Height = 100 };
        window.Show();
        Tick();
        AssertNear(Color.FromRgb(128, 0, 0), Center(bar));

        var overlay = ScrimOf(bar);
        ((Canvas)window.Content).Children.Clear();
        Tick();
        ((Canvas)window.Content).Children.Add(bar);
        Tick();

        Assert.Same(overlay, ScrimOf(bar));
        AssertNear(Color.FromRgb(128, 0, 0), Center(bar));
    }

    [AvaloniaFact]
    public void ScrimAnimatesAlongsideTheEffectAndRevealShorthands()
    {
        var bar = ShowBar();

        Seeked(bar, new() { ["Scrim"] = 1, ["Blur"] = 4, ["BackdropBlur"] = 4, ["ClipInset"] = 4, ["MaskSweep"] = TweenValue.FromTo(0, 1) }, 0.5);

        Assert.Equal(.5f, ScrimOf(bar)!.Opacity);
        Assert.IsType<BlurEffect>(bar.Effect);
        Assert.IsType<BlurEffect>(bar.BackdropEffect);
        Assert.NotNull(bar.Clip);
        Assert.NotNull(bar.OpacityMask);
    }

    [AvaloniaFact]
    public void AScrimOnAVisualWhoseChildVisualSlotIsTakenWritesNothingAndReportsIt()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var bar = ShowBar();
        var taken = ElementComposition.GetElementVisual(bar)!.Compositor.CreateContainerVisual();
        ElementComposition.SetElementChildVisual(bar, taken);

        var animation = Seeked(bar, new() { ["Scrim"] = 1 }, 0.5);
        animation.Seek(animation.Duration);
        Assert.Equal(0d, Presto.Get(bar, "Scrim"));
        var onCompositor = bar.AnimateOnCompositor(new() { ["Scrim"] = TweenValue.FromTo(0, 1), Duration = 100, Ease = "linear" });
        Play(200);

        Assert.True(onCompositor.Completed);
        Assert.Equal(1d, (double)Presto.Get(bar, "Scrim")!, 6);
        Assert.Same(taken, ElementComposition.GetElementChildVisual(bar));
        Assert.Equal(Colors.Red, Center(bar));
        Assert.StartsWith("Presto draws no Scrim", Assert.Single(log.Entries).Message);

        onCompositor.Revert();
        animation.Revert();
        Assert.Same(taken, ElementComposition.GetElementChildVisual(bar));
    }

    [AvaloniaFact]
    public void BackdropBlurAnimatesAlongsideTheEffectShorthands()
    {
        var border = new Border();

        Seeked(border, new() { ["BackdropBlur"] = 8, ["Blur"] = 4 }, 0.5);
        Seeked(border, new() { ["ShadowBlur"] = 6 }, 0.5);

        Assert.IsType<BlurEffect>(border.BackdropEffect);
        Assert.IsType<DropShadowEffect>(border.Effect);
    }

    [AvaloniaFact]
    public void AShadowFadedOutIsRemoved()
    {
        var border = new Border();
        Seeked(border, new() { ["ShadowBlur"] = 8 });
        Assert.Equal(1, Assert.IsType<DropShadowEffect>(border.Effect).Opacity);

        var fading = Seeked(border, new() { ["ShadowOpacity"] = 0 }, 0.99);
        Assert.IsType<DropShadowEffect>(border.Effect);
        fading.Seek(fading.Duration);

        Assert.Null(border.Effect);
    }

    [AvaloniaFact]
    public void TheShadowShorthandsShareOneDropShadowEffect()
    {
        var border = new Border();
        var parameters = new AnimationParams
        {
            ["ShadowX"] = 4, ["ShadowY"] = 6, ["ShadowBlur"] = 10, ["ShadowColor"] = "#ff0000", ["ShadowOpacity"] = 0.5,
        };

        var animation = Seeked(border, parameters, 0.5);
        var shadow = Assert.IsType<DropShadowEffect>(border.Effect);
        animation.Seek(animation.Duration);

        Assert.Same(shadow, border.Effect);
        Assert.Equal(4, shadow.OffsetX, 6);
        Assert.Equal(6, shadow.OffsetY, 6);
        Assert.Equal(10, shadow.BlurRadius, 6);
        Assert.Equal(Colors.Red, shadow.Color);
        Assert.Equal(0.5, shadow.Opacity, 6);
    }

    [AvaloniaFact]
    public void ShadowColorTakesAColor()
    {
        var border = new Border();

        Seeked(border, new() { ["ShadowColor"] = TweenValue.Of(Colors.Blue) });

        Assert.Equal(Colors.Blue, Assert.IsType<DropShadowEffect>(border.Effect).Color);
    }

    [AvaloniaFact]
    public void ShadowOpacityIsClamped()
    {
        var border = new Border();

        Seeked(border, new() { ["ShadowOpacity"] = 3 }, 0.5);

        Assert.Equal(1, Assert.IsType<DropShadowEffect>(border.Effect).Opacity);
    }

    [AvaloniaFact]
    public void BlurAndShadowInOneAnimationThrow()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new Border().Animate(new() { ["Blur"] = 4, ["ShadowX"] = 2 }));

        Assert.Contains("Blur", error.Message);
        Assert.Contains("ShadowX", error.Message);
    }

    [AvaloniaFact]
    public void AShadowWhileABlurRunsThrows()
    {
        var border = new Border();
        border.Animate(new() { ["Blur"] = 4, Duration = 100 });
        Frames.Advance(16);

        var error = Assert.Throws<InvalidOperationException>(() => border.Animate(new() { ["ShadowBlur"] = 2, Duration = 100 }));

        Assert.Contains("Blur", error.Message);
        Assert.Contains("ShadowBlur", error.Message);
    }

    [AvaloniaFact]
    public void AReadClaimLapsesAtTheEndOfTheDispatcherJob()
    {
        var border = new Border();
        Presto.Get(border, "Blur");
        Assert.Throws<InvalidOperationException>(() => border.Animate(new() { ["ShadowBlur"] = 2, Duration = 100 }));

        var other = new Border();
        Presto.Get(other, "Blur");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Seeked(other, new() { ["ShadowBlur"] = 2 }, 0.5);

        Assert.IsType<DropShadowEffect>(other.Effect);
    }

    [AvaloniaFact]
    public void BlurThenShadowSwitchesKind()
    {
        var border = new Border();
        border.Animate(new() { ["Blur"] = 4, Duration = 100 });
        Frames.Advance(200, 16);
        Assert.IsType<BlurEffect>(border.Effect);

        border.Animate(new() { ["ShadowX"] = 5, Duration = 100 });
        Frames.Advance(200, 16);

        Assert.Equal(5, Assert.IsType<DropShadowEffect>(border.Effect).OffsetX);
    }

    [AvaloniaFact]
    public void AHoverBlurReturnsToRestAndRemovesTheEffect()
    {
        var box = Box();
        var window = Show(box);
        box.WhileHover(b => b.Property("Blur", 6).Duration(100).Ease(Eases.None));

        window.MouseMove(new Point(25, 25));
        Frames.Advance(150, 10);
        Assert.Equal(6, Assert.IsType<BlurEffect>(box.Effect).Radius, 6);

        window.MouseMove(new Point(150, 150));
        Frames.Advance(150, 10);

        Assert.Null(box.Effect);
        Assert.Empty(Presto.GetAnimations(box));
    }

    [AvaloniaFact]
    public void ABlurRendersAndBackAtZeroMatchesTheOriginal()
    {
        var bar = ShowBar();
        var original = Capture(bar);

        Seeked(bar, new() { ["Blur"] = 8 });
        Tick();
        var blurred = Capture(bar);
        Seeked(bar, new() { ["Blur"] = 0 });
        Tick();

        Assert.True(Difference(original, blurred) > 0);
        Assert.Equal(0, Difference(original, Capture(bar)));
    }
}
