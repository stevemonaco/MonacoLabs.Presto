using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto.Targets;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Tests;

/// <summary>The <see cref="Follow"/> transform and effect shorthands (BRIDGE-FOLLOW).</summary>
public sealed class FollowTests : BridgeTestBase
{
    private static T Part<T>(Visual visual) where T : Transform =>
        Assert.Single(Assert.IsType<TransformGroup>(visual.RenderTransform).Children.OfType<T>());

    private static Border Shown()
    {
        var border = Box();
        Follow.SetTiming(border, Presto.Build().Duration(100).Ease("linear"));
        Show(border);
        return border;
    }

    [AvaloniaFact]
    public void XRotateScaleAndBlurAnimateToTheirBoundValuesAndLandExactly()
    {
        var border = Shown();
        var model = new LevelViewModel { Level = 1 };
        border.DataContext = model;
        foreach (var property in new[] { Follow.XProperty, Follow.RotateProperty, Follow.ScaleProperty, Follow.BlurProperty })
        {
            border.Bind(property, new Binding(nameof(LevelViewModel.Level)));
        }

        model.Level = 3.5;
        Frames.Advance(48, 16);

        var blur = Assert.IsType<BlurEffect>(border.Effect);
        Assert.InRange(Part<TranslateTransform>(border).X, 1.01, 3.49);
        Assert.InRange(Part<RotateTransform>(border).Angle, 1.01, 3.49);
        Assert.InRange(Part<ScaleTransform>(border).ScaleX, 1.01, 3.49);
        Assert.InRange(blur.Radius, 1.01, 3.49);
        Frames.Advance(100, 16);
        Assert.Equal((3.5, 3.5, 3.5, 3.5), (Part<TranslateTransform>(border).X, Part<RotateTransform>(border).Angle, Part<ScaleTransform>(border).ScaleY, blur.Radius));
    }

    [AvaloniaFact]
    public void TheFirstValueSnapsAndAUnitStringConverts()
    {
        var border = Shown();

        Follow.SetX(border, 40);
        Follow.SetRotate(border, "0.25turn");

        Assert.Equal(40, Part<TranslateTransform>(border).X);
        Assert.Equal(90, Part<RotateTransform>(border).Angle, 9);
        Assert.Null(Presto.Engine._head);
    }

    [AvaloniaFact]
    public void BeforeTheFirstAttachALaterValueSnaps()
    {
        var border = Box();
        Follow.SetTiming(border, Presto.Build().Duration(100).Ease("linear"));
        Follow.SetX(border, 0);

        Follow.SetX(border, 100);
        Assert.Equal(100, Part<TranslateTransform>(border).X);
        Assert.Null(Presto.Engine._head);

        Show(border);
        Follow.SetX(border, 0);
        Frames.Advance(48, 16);
        Assert.InRange(Part<TranslateTransform>(border).X, 30, 70);
    }

    [AvaloniaFact]
    public void ANonNumericStringThrowsAndKeepsTheFollowedValue()
    {
        var border = Shown();
        Follow.SetX(border, 40);

        Assert.Throws<FormatException>(() => Follow.SetX(border, "50%"));
        Assert.Throws<FormatException>(() => Follow.SetY(border, "10deg"));

        Assert.Equal(40, Part<TranslateTransform>(border).X);
    }

    [AvaloniaFact]
    public void AMidFlightRetargetKeepsTheVelocity()
    {
        var border = Box();
        Show(border);
        Follow.SetX(border, 0);
        Follow.SetX(border, 100);
        Frames.Advance(80, 5);

        // Resume rebases the start 12 ms back, as upstream does, so the frame after a retarget covers 17 ms.
        var previous = Part<TranslateTransform>(border).X;
        Frames.Advance(5);
        var current = Part<TranslateTransform>(border).X;
        Follow.SetX(border, 120);
        Frames.Advance(5);
        var (before, after) = ((current - previous) / 5, (Part<TranslateTransform>(border).X - current) / 17);

        Assert.True(before > .2, $"moving {before} per ms before the retarget");
        Assert.Equal(before, after, before * .1);
    }

    [AvaloniaFact]
    public void TimingIsHonoredAndAChangeTakesEffectFromTheNextValue()
    {
        var border = Shown();
        Follow.SetX(border, 0);

        Follow.SetX(border, 100);
        Frames.Advance(48, 16);
        Assert.InRange(Part<TranslateTransform>(border).X, 30, 70);
        Frames.Advance(64, 16);
        Assert.Equal(100, Part<TranslateTransform>(border).X);

        Follow.SetTiming(border, Presto.Build().Duration(1000).Ease("linear"));
        Follow.SetX(border, 0);
        Frames.Advance(112, 16);
        Assert.InRange(Part<TranslateTransform>(border).X, 80, 95);
    }

    [AvaloniaFact]
    public void AnAnimationOfTheSameShorthandLayersOverTheFollowAndRevertsToIt()
    {
        var border = Shown();
        Follow.SetX(border, 30);

        var animation = border.Animate(new() { ["X"] = 90, Duration = 100, Ease = "linear" });
        Frames.Advance(48, 16);
        Assert.InRange(Part<TranslateTransform>(border).X, 40, 80);
        Follow.SetX(border, 10);
        Frames.Advance(200, 16);

        Assert.Equal(90, Part<TranslateTransform>(border).X);
        animation.Revert();
        Assert.Equal(10, Part<TranslateTransform>(border).X);
        Follow.SetX(border, 60);
        Frames.Advance(200, 16);
        Assert.Equal(60, Part<TranslateTransform>(border).X);
    }

    [AvaloniaFact]
    public void AnAnimatedBlurLayersOverTheFollowedBlurAndRevertsToIt()
    {
        var border = Shown();
        Follow.SetBlur(border, 4);

        var animation = border.Animate(new() { ["Blur"] = 12, Duration = 100, Ease = "linear" });
        Frames.Advance(48, 16);
        Assert.InRange(Assert.IsType<BlurEffect>(border.Effect).Radius, 5, 11);
        Frames.Advance(200, 16);
        animation.Revert();

        Assert.Equal(4, Assert.IsType<BlurEffect>(border.Effect).Radius);
    }

    [AvaloniaFact]
    public void ClearingRestoresTheIdentityAndTheVisualsOwnRenderTransform()
    {
        var border = Shown();
        var own = new RotateTransform(15);
        border.RenderTransform = own;
        Follow.SetX(border, 0);
        Follow.SetBlur(border, 0);
        Follow.SetX(border, 40);
        Follow.SetBlur(border, 6);
        Frames.Advance(48, 16);

        border.ClearValue(Follow.XProperty);
        border.ClearValue(Follow.BlurProperty);
        Frames.Advance(16);

        Assert.Same(own, border.RenderTransform);
        Assert.Equal(15, own.Angle);
        Assert.Null(border.Effect);
        Assert.Null(Presto.Engine._head);
    }

    [AvaloniaFact]
    public void DetachingLandsEachShorthandAndPausesMotionValuesUntilReattach()
    {
        var (eased, tracked) = (Box(), Box());
        Follow.SetTiming(eased, Presto.Build().Duration(100).Ease("linear"));
        var panel = new StackPanel { Children = { eased, tracked } };
        var window = Show(panel);
        var source = Presto.CreateMotionValue(10);
        Follow.SetX(tracked, source);
        Follow.SetX(eased, 0);
        Follow.SetX(eased, 100);
        Frames.Advance(32, 16);

        window.Content = null;
        Assert.Equal(100, Part<TranslateTransform>(eased).X);
        source.Set(50);
        Frames.Advance(100, 16);
        Assert.Equal(10, Part<TranslateTransform>(tracked).X);

        window.Content = panel;
        Assert.Equal(50, Part<TranslateTransform>(tracked).X);
    }

    [AvaloniaFact]
    public void WithoutATimingTheShorthandsMoveWithTheGentleSpring()
    {
        var (unset, gentle) = (Box(), Box());
        Follow.SetTiming(gentle, Presto.Build().Ease(Springs.Gentle));
        Show(new StackPanel { Children = { unset, gentle } });
        Follow.SetX(unset, 0);
        Follow.SetX(gentle, 0);

        Follow.SetX(unset, 100);
        Follow.SetX(gentle, 100);
        for (var i = 0; i < 6; i++)
        {
            Frames.Advance(16);
            Assert.Equal(Part<TranslateTransform>(gentle).X, Part<TranslateTransform>(unset).X);
        }

        Assert.InRange(Part<TranslateTransform>(unset).X, 1, 99);
    }

    [AvaloniaFact]
    public void ReducedMotionSnaps()
    {
        Presto.Engine.Defaults.ReducedMotion = true;
        var border = Shown();
        Follow.SetX(border, 0);

        Follow.SetX(border, 100);

        Assert.Equal(100, Part<TranslateTransform>(border).X);
    }

    [AvaloniaFact]
    public void WhenReducedGivesTheTimingUnderReducedMotionFromTheNextValue()
    {
        Presto.Engine.Defaults.ReducedMotion = true;
        var border = Shown();
        Follow.SetX(border, 0);
        Follow.SetX(border, 100);
        Assert.Equal(100, Part<TranslateTransform>(border).X);

        Follow.SetWhenReduced(border, Presto.Build().Duration(100).Ease("linear"));
        Follow.SetX(border, 0);
        Frames.Advance(48, 16);
        Assert.InRange(Part<TranslateTransform>(border).X, 30, 70);
        Frames.Advance(64, 16);
        Assert.Equal(0, Part<TranslateTransform>(border).X);
    }

    [AvaloniaFact]
    public void AnimateInitialEasesTheFirstValueFromTheShownOne()
    {
        var border = Shown();
        Follow.SetX(border, 40);
        Assert.Equal(40, Part<TranslateTransform>(border).X);

        Follow.SetAnimateInitial(border, true);
        Follow.SetRotate(border, 90);
        Follow.SetScale(border, 2);
        Frames.Advance(48, 16);
        Assert.InRange(Part<RotateTransform>(border).Angle, 20, 70);
        Assert.InRange(Part<ScaleTransform>(border).ScaleX, 1.2, 1.8);
        Frames.Advance(64, 16);
        Assert.Equal((90, 2), (Part<RotateTransform>(border).Angle, Part<ScaleTransform>(border).ScaleX));
    }

    [AvaloniaFact]
    public void DrawTracksAMotionValueAndReleasingRestoresTheDashes()
    {
        var path = new Path { Data = Geometry.Parse("M0,0 L100,0"), Stroke = Brushes.Black, StrokeThickness = 2 };
        Show(path);
        var progress = Presto.CreateMotionValue();

        Follow.SetDraw(path, progress);
        Assert.Equal(0, path.StrokeDashArray![0]);
        progress.Set(.25);
        Frames.Advance(16);
        Assert.Equal([0, .25], (double[])PrestoAvalonia.Get(path, "Draw")!);
        Assert.Equal(25 / 2d, path.StrokeDashArray![0], 3);
        progress.Set(1.5);
        Frames.Advance(16);
        Assert.Equal([0, 1], (double[])PrestoAvalonia.Get(path, "Draw")!);

        path.ClearValue(Follow.DrawProperty);
        Assert.Null(path.StrokeDashArray);
    }

    [AvaloniaFact]
    public void DrawEasesToANumber()
    {
        var path = new Path { Data = Geometry.Parse("M0,0 L100,0"), Stroke = Brushes.Black, StrokeThickness = 2 };
        Follow.SetTiming(path, Presto.Build().Duration(100).Ease("linear"));
        Show(path);
        Follow.SetDraw(path, 0);

        Follow.SetDraw(path, 1);
        Frames.Advance(48, 16);
        Assert.InRange(((double[])PrestoAvalonia.Get(path, "Draw")!)[1], .2, .8);
        Frames.Advance(100, 16);
        Assert.Equal([0, 1], (double[])PrestoAvalonia.Get(path, "Draw")!);
    }

    [AvaloniaFact]
    public void ADataContextSwapSnaps()
    {
        var border = Shown();
        border.DataContext = new LevelViewModel();
        border.Bind(Follow.YProperty, new Binding(nameof(LevelViewModel.Level)));

        border.DataContext = new LevelViewModel { Level = 90 };

        Assert.Equal(90, Part<TranslateTransform>(border).Y);
    }

    [AvaloniaFact]
    public void FollowBindInitializesBridgeBeforeUsePresto()
    {
        static void ResetBridge()
        {
            PrestoAvalonia.Initialized = false;
            for (var i = Presto.Adapters.Count - 1; i >= 0; i--)
            {
                if (Presto.Adapters[i] is AvaloniaObjectTargetAdapter)
                    Presto.Adapters.RemoveAt(i);
            }
            Presto.Codecs.Remove(typeof(CornerRadius));
        }

        try
        {
            var border = Box();
            Show(border);
            var source = new Border { CornerRadius = new CornerRadius(0) };

            ResetBridge();
            using var cornerBinding = Follow.Bind(
                border,
                Border.CornerRadiusProperty,
                new Binding(nameof(Border.CornerRadius)) { Source = source },
                new FollowParams { Duration = 100, Ease = "linear" });

            Assert.True(PrestoAvalonia.Initialized);
            Assert.True(Presto.Codecs.ContainsKey(typeof(CornerRadius)));
            Assert.Contains(Presto.Adapters, a => a is AvaloniaObjectTargetAdapter);

            Presto.Engine.FrameSource = Frames;
            Presto.Engine._timeOffset = 0;
            source.CornerRadius = new CornerRadius(10);
            Frames.Advance(48, 16);
            Assert.InRange(border.CornerRadius.TopLeft, 1, 9);
            Frames.Advance(100, 16);
            Assert.Equal(new CornerRadius(10), border.CornerRadius);

            ResetBridge();
            var motion = Presto.CreateMotionValue(25);
            using var motionBinding = Follow.Bind(border, Layoutable.WidthProperty, motion);
            Assert.True(PrestoAvalonia.Initialized);
            Assert.Equal(25, border.Width);

            ResetBridge();
            Follow.SetTiming(border, Presto.Build().Duration(100).Ease("linear"));
            Follow.SetX(border, 10);
            Assert.True(PrestoAvalonia.Initialized);
            Assert.Equal(10, Part<TranslateTransform>(border).X);
            Presto.Engine.FrameSource = Frames;
            Presto.Engine._timeOffset = 0;
            Follow.SetX(border, 50);
            Frames.Advance(48, 16);
            Assert.InRange(Part<TranslateTransform>(border).X, 15, 45);
            Frames.Advance(100, 16);
            Assert.Equal(50, Part<TranslateTransform>(border).X);

            ResetBridge();
            var provided = new FollowExtension(new Binding(nameof(LevelViewModel.Level)))
                .ProvideValue(new ProvidedTarget(border, Layoutable.HeightProperty));
            Assert.True(PrestoAvalonia.Initialized);
            Assert.NotNull(provided);
        }
        finally
        {
            PrestoAvalonia.EnsureInitialized();
            Presto.Engine.FrameSource = Frames;
            Presto.Engine._timeOffset = 0;
            Presto.Engine.TimerCreated = DetachTracker.Track;
        }
    }

    [AvaloniaFact]
    public void CompanionPropertiesDoNotCollideAcrossNamespaces()
    {
        var firstModel = new LevelViewModel { Level = 10 };
        var secondModel = new LevelViewModel { Level = 20 };
        var first = new FirstCollisionHolder.CollisionControl { DataContext = firstModel };
        var second = new SecondCollisionHolder.CollisionControl { DataContext = secondModel };

        Show(new StackPanel { Children = { first, second } });
        using var firstBinding = Follow.Bind(first, FirstCollisionHolder.CollisionControl.LevelProperty, new Binding(nameof(LevelViewModel.Level)), new FollowParams { Duration = 100, Ease = "linear" });
        using var secondBinding = Follow.Bind(second, SecondCollisionHolder.CollisionControl.LevelProperty, new Binding(nameof(LevelViewModel.Level)), new FollowParams { Duration = 100, Ease = "linear" });

        Assert.Equal(10, first.GetValue(FirstCollisionHolder.CollisionControl.LevelProperty));
        Assert.Equal(20, second.GetValue(SecondCollisionHolder.CollisionControl.LevelProperty));

        firstModel.Level = 110;
        secondModel.Level = 220;
        Frames.Advance(48, 16);

        var firstMid = first.GetValue(FirstCollisionHolder.CollisionControl.LevelProperty);
        var secondMid = second.GetValue(SecondCollisionHolder.CollisionControl.LevelProperty);
        Assert.InRange(firstMid, 20, 100);
        Assert.InRange(secondMid, 40, 200);
        Assert.True(secondMid > firstMid);

        Frames.Advance(100, 16);
        Assert.Equal(110, first.GetValue(FirstCollisionHolder.CollisionControl.LevelProperty));
        Assert.Equal(220, second.GetValue(SecondCollisionHolder.CollisionControl.LevelProperty));
    }

    private sealed class FirstCollisionHolder
    {
        public sealed class CollisionControl : Control
        {
            public static readonly StyledProperty<double> LevelProperty =
                AvaloniaProperty.Register<CollisionControl, double>("Level");
        }
    }

    private sealed class SecondCollisionHolder
    {
        public sealed class CollisionControl : Control
        {
            public static readonly StyledProperty<double> LevelProperty =
                AvaloniaProperty.Register<CollisionControl, double>("Level");
        }
    }
}
