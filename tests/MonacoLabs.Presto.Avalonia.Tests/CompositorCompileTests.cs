using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Covers the compile half of COMPOSITOR-PLAN §4.3. tests/suites/waapi.test.js is DOM and WAAPI only and has no portable
/// counterpart, so these assert the same behavior against the compiled key frame tracks instead.
/// </summary>
public sealed class CompositorCompileTests : CompositorTestBase
{
    [AvaloniaFact]
    public void XAndYCompileIntoOneSampledTranslationTrack()
    {
        var track = Assert.Single(Compile(new Border(), new() { ["X"] = 100, ["Y"] = 200, Duration = 400, Ease = Eases.InOutQuad }));

        Assert.Equal(CompositorTrackKind.Translation, track.Kind);
        foreach (var progress in new[] { 0, .25, .5, 1 })
        {
            var frame = (int)(progress * (track.Keys.Length - 1));
            Assert.Equal(progress, track.Keys[frame], 1e-3);
            Assert.Equal(100 * Eases.InOutQuad(progress), track.Values[frame][0], 1e-3);
            Assert.Equal(200 * Eases.InOutQuad(progress), track.Values[frame][1], 1e-3);
            Assert.Equal(0d, track.Values[frame][2]);
        }
    }

    [AvaloniaFact]
    public void ASinglePlainTweenCompilesToTwoExactKeyFrames()
    {
        var track = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Duration = 400, Ease = Eases.InOutQuad }));

        Assert.Equal(2, track.Keys.Length);
        Assert.Equal(0f, track.Keys[0]);
        Assert.Equal(1f, track.Keys[1]);
        Assert.Equal(0d, track.Values[0][0]);
        Assert.Equal(100d, track.Values[1][0]);
        Assert.IsType<LinearEasing>(track.Easings[0]);
        var easing = Assert.IsType<PrestoEasing>(track.Easings[1]);
        Assert.Equal(Eases.InOutQuad(.3), easing.Ease(.3), 1e-9);
    }

    [AvaloniaFact]
    public void ASpringEaseCompilesWithoutTheSamplingCompletingIt()
    {
        var spring = new Spring();

        var track = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Ease = spring }));

        Assert.Equal(2, track.Keys.Length);
        var easing = Assert.IsType<PrestoEasing>(track.Easings[1]);
        for (var i = 0; i < 200; i++)
            easing.Ease(i / 199d);
        Assert.False(spring.Completed);
    }

    [AvaloniaFact]
    public void AnInertiaCompilesToTheCurveTheUIThreadPlays()
    {
        var inertia = new Inertia(1) { Max = 100 };
        var track = Assert.Single(Compile(new Border(), new() { ["X"] = inertia }));
        var border = new Border();
        var animation = Presto.Animate(border, new AnimationParams { ["X"] = inertia, Autoplay = false });

        Assert.Equal(animation.Duration, track.Duration.TotalMilliseconds, 1e-3);
        for (var i = 0; i <= 50; i++)
        {
            var progress = i / 50d;
            animation.Seek(progress * animation.Duration);
            Assert.Equal((double)PrestoAvalonia.Get(border, "X")!, ValueAt(track, progress), 1e-6);
        }
    }

    [AvaloniaTheory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void AnOvershootingEaseCompilesOpacityInsideZeroToOne(double from, double to)
    {
        var track = Assert.Single(Compile(new Border { Opacity = from }, new() { ["Opacity"] = to, Duration = 400, Ease = Eases.OutBack() }));

        Assert.All(track.Values, value => Assert.InRange(value[0], 0, 1));
        Assert.Equal(to, track.Values[^1][0]);
        // An eased segment would overshoot between its two key frames on the server.
        Assert.All(track.Easings, easing => Assert.IsType<LinearEasing>(easing));
    }

    [AvaloniaTheory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void AScrimCompilesFromWhereItStandsInsideZeroToOne(double from, double to)
    {
        var border = new Border();
        PrestoAvalonia.Set(border, new() { ["Scrim"] = from });

        var eased = Assert.Single(Compile(border, new() { ["Scrim"] = to, Duration = 400, Ease = Eases.OutBack() }));
        var linear = Assert.Single(Compile(border, new() { ["Scrim"] = to, Duration = 400, Ease = "linear" }));

        Assert.Equal(CompositorTrackKind.Scrim, eased.Kind);
        Assert.All(eased.Values, value => Assert.InRange(value[0], 0, 1));
        Assert.All(eased.Easings, easing => Assert.IsType<LinearEasing>(easing));
        Assert.Equal([from, to], linear.Values.Select(value => value[0]));
    }

    [AvaloniaFact]
    public void RotateCompilesToRadians()
    {
        var track = Assert.Single(Compile(new Border(), new() { ["Rotate"] = 360, Duration = 400 }));

        Assert.Equal(CompositorTrackKind.RotationAngle, track.Kind);
        Assert.Equal(2 * Math.PI, track.Values[^1][0], 1e-9);
    }

    [AvaloniaFact]
    public void AnAngleUnitConvertsTheSameWayItDoesOnTheUIThread()
    {
        var track = Assert.Single(Compile(new Border(), new() { ["Rotate"] = "1turn", Duration = 400 }));

        Assert.Equal(2 * Math.PI, track.Values[^1][0], 1e-9);
    }

    [AvaloniaFact]
    public void TheUniformScaleMultipliesTheAxisScales()
    {
        var track = Assert.Single(Compile(new Border(), new() { ["Scale"] = 2, ["ScaleX"] = 3, Duration = 400 }));

        Assert.Equal(CompositorTrackKind.Scale, track.Kind);
        Assert.Equal(new double[] { 6, 2, 1 }, track.Values[^1]);
    }

    [AvaloniaFact]
    public void LoopMapsToTheIterationCount()
    {
        var counted = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Duration = 400, Loop = 2 }));
        var forever = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Duration = 400, Loop = true }));

        Assert.Equal(3, counted.IterationCount);
        Assert.False(counted.Forever);
        Assert.True(forever.Forever);
    }

    [AvaloniaFact]
    public void AReversedRunCompilesMirroredKeyFramesPlayedForward()
    {
        var exact = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Duration = 400, Ease = Eases.InOutQuad, Reversed = true }));
        var sampled = Assert.Single(Compile(new Border(), new() { ["X"] = 100, ["Y"] = 50, Duration = 400, Ease = "linear", Reversed = true }));
        var alternating = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Duration = 400, Loop = 2, Alternate = true, Reversed = true }));

        Assert.Equal(PlaybackDirection.Normal, exact.Direction);
        Assert.Equal(new[] { 0f, 1f }, exact.Keys);
        Assert.Equal(100d, exact.Values[0][0]);
        Assert.Equal(0d, exact.Values[1][0]);
        Assert.Equal(1 - Eases.InOutQuad(.7), Assert.IsType<PrestoEasing>(exact.Easings[1]).Ease(.3), 1e-9);

        Assert.Equal(PlaybackDirection.Normal, sampled.Direction);
        Assert.Equal(sampled.Keys.Order(), sampled.Keys);
        Assert.Equal(100, sampled.Values[0][0], 1e-6);
        Assert.Equal(25, sampled.Values[sampled.Values.Length / 2][1], 1e-6);
        Assert.Equal(0, sampled.Values[^1][0], 1e-6);

        Assert.Equal(PlaybackDirection.Alternate, alternating.Direction);
        Assert.Equal(100, alternating.Values[0][0], 1e-6);
        Assert.Equal(0, alternating.Values[^1][0], 1e-6);
    }

    [AvaloniaTheory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    public void AnEvenNumberOfAlternatingIterationsCompilesToThereAndBackCycles(int loop, int cycles)
    {
        var track = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Duration = 400, Loop = loop, Alternate = true, Ease = Eases.InQuad }));

        Assert.Equal(PlaybackDirection.Normal, track.Direction);
        Assert.Equal(cycles, track.IterationCount);
        Assert.Equal(TimeSpan.FromMilliseconds(800), track.Duration);
        Assert.Equal([0f, .5f, 1f], track.Keys);
        Assert.Equal([0d, 100d, 0d], track.Values.Select(value => Math.Round(value[0], 9)));
        Assert.Equal(1 - Eases.InQuad(.7), track.Easings[2].Ease(.3), 1e-9);
    }

    [AvaloniaFact]
    public void ALoopDelayHoldsTheEndValueForTheRestOfTheCycle()
    {
        var track = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Duration = 400, Loop = 2, LoopDelay = 200 }));

        Assert.Equal(TimeSpan.FromMilliseconds(600), track.Duration);
        Assert.Equal(400d / 600, track.Keys[^2], 1e-6);
        Assert.Equal(1f, track.Keys[^1]);
        Assert.Equal(track.Values[^2], track.Values[^1]);
    }

    [AvaloniaTheory]
    [InlineData(2, 1600, 100)]
    [InlineData(1, 1000, 0)]
    public void AFiniteAlternatingLoopDelayUnrollsIntoOneTrackEndingWithTheMirror(int loop, double duration, double end)
    {
        var (mirror, tracks) = CompositorCompiler.Compile(0, [new Border()], new() { ["X"] = 100, Duration = 400, Loop = loop, LoopDelay = 200, Alternate = true });
        var track = Assert.Single(tracks);

        Assert.Equal(duration, mirror.Duration);
        Assert.Equal(TimeSpan.FromMilliseconds(duration), track.Duration);
        Assert.Equal(1, track.IterationCount);
        Assert.False(track.Forever);
        Assert.Equal(PlaybackDirection.Normal, track.Direction);
        Assert.Equal(100, track.Values[(int)Math.Round(500 / duration * (track.Keys.Length - 1))][0], 1e-6);
        Assert.Equal(end, track.Values[^1][0], 1e-6);
    }

    [AvaloniaFact]
    public void AnAlternatingLoopDelayForeverPlaysForwardAndBackCycles()
    {
        var track = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Duration = 400, Loop = true, LoopDelay = 200, Alternate = true }));

        Assert.Equal(TimeSpan.FromMilliseconds(1200), track.Duration);
        Assert.True(track.Forever);
        Assert.Equal(PlaybackDirection.Normal, track.Direction);
        Assert.Equal(.5, track.Keys[track.Keys.Length / 2], 1e-6);
        Assert.Equal(100, track.Values[track.Keys.Length / 2][0], 1e-6);
        Assert.Equal(0, track.Values[^1][0], 1e-6);
    }

    [AvaloniaFact]
    public void DelayBecomesTheTrackDelayAndLeavesTheFromValueOnKeyFrameZero()
    {
        var track = Assert.Single(Compile(new Border(), new() { ["X"] = new TweenParams { From = 20, To = 100 }, Duration = 400, Delay = 200 }));

        Assert.Equal(TimeSpan.FromMilliseconds(200), track.Delay);
        Assert.Equal(0f, track.Keys[0]);
        Assert.Equal(20d, track.Values[0][0]);
    }

    [AvaloniaFact]
    public void AStaggeredDelayResolvesPerTarget()
    {
        object[] targets = [new Border(), new Border()];
        var parameters = new CompositorAnimationParams { ["X"] = 100, Duration = 400, Delay = Presto.Stagger(100) };

        var first = CompositorCompiler.Compile(0, targets, parameters).Tracks;
        var second = CompositorCompiler.Compile(1, targets, parameters).Tracks;

        Assert.Equal(TimeSpan.Zero, Assert.Single(first).Delay);
        Assert.Equal(TimeSpan.FromMilliseconds(100), Assert.Single(second).Delay);
    }

    [AvaloniaFact]
    public void UniformTargetsSeededAlikeShareTheirSampledTracks()
    {
        object[] targets = [new Border(), new Border(), new Border()];
        var parameters = new CompositorAnimationParams
        {
            ["X"] = new TweenValue[] { 50, 100 }, ["Opacity"] = .5, Duration = 400, Delay = Presto.Stagger(100),
        };

        var compiled = CompositorCompiler.Compile(targets, parameters);

        for (var i = 0; i < targets.Length; i++)
        {
            Assert.Same(compiled[0].Tracks[0].Values, compiled[i].Tracks[0].Values);
            Assert.Same(compiled[0].Tracks[0].Keys, compiled[i].Tracks[0].Keys);
            Assert.All(compiled[i].Tracks, track => Assert.Equal(TimeSpan.FromMilliseconds(100 * i), track.Delay));
        }
    }

    [AvaloniaFact]
    public void ATargetSeededDifferentlyGetsItsOwnTracks()
    {
        object[] targets = [new Border(), new Border { Opacity = .2 }, new Border()];
        var parameters = new CompositorAnimationParams { ["X"] = new TweenValue[] { 50, 100 }, ["Opacity"] = 1, Duration = 400 };

        var compiled = CompositorCompiler.Compile(targets, parameters);
        var alone = CompositorCompiler.Compile(1, targets, parameters).Tracks;

        Assert.Same(compiled[0].Tracks[1].Values, compiled[2].Tracks[1].Values);
        Assert.Equal(alone[1].Values, compiled[1].Tracks[1].Values);
        Assert.NotEqual(compiled[0].Tracks[1].Values, compiled[1].Tracks[1].Values);
    }

    [AvaloniaFact]
    public void PerTargetValuesCompileEachTargetOnItsOwn()
    {
        object[] targets = [new Border(), new Border(), new Border()];
        CompositorAnimationParams[] cases =
        [
            new() { ["X"] = Presto.Stagger(50), Duration = 400, Ease = Eases.OutBack() },
            new() { ["X"] = (FunctionValue)((_, i, _) => 100 * (i + 1)), Duration = 400, Ease = Eases.OutBack() },
            new() { ["X"] = new TweenParams { To = 100, Duration = Presto.Stagger(100, new() { Start = 200 }) }, Ease = Eases.OutBack() },
        ];

        foreach (var parameters in cases)
        {
            var compiled = CompositorCompiler.Compile(targets, parameters);

            Assert.NotSame(compiled[0].Tracks[0].Values, compiled[1].Tracks[0].Values);
            for (var i = 0; i < targets.Length; i++)
                Assert.Equal(CompositorCompiler.Compile(i, targets, parameters).Tracks[0].Values, compiled[i].Tracks[0].Values);
        }
    }

    [AvaloniaTheory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(2, true)]
    public void ASharedTrackLeavesItsMirrorWhereSamplingWould(int loop, bool reversed)
    {
        object[] targets = [new Border(), new Border()];
        var parameters = new CompositorAnimationParams
        {
            ["X"] = new TweenValue[] { 50, 100 },
            Duration = 400,
            Loop = loop < 0 ? true : (LoopCount)loop,
            Reversed = reversed,
        };

        var compiled = CompositorCompiler.Compile(targets, parameters);

        Assert.Same(compiled[0].Tracks[0].Values, compiled[1].Tracks[0].Values);
        Assert.Equal(compiled[0].Mirror.CurrentTime, compiled[1].Mirror.CurrentTime);
        Assert.Equal(compiled[0].Mirror.Completed, compiled[1].Mirror.Completed);
    }

    [AvaloniaFact]
    public void APropertyWithItsOwnDelayKeepsItsDistanceFromAStaggeredOne()
    {
        object[] targets = [new Border(), new Border(), new Border()];
        var parameters = new CompositorAnimationParams
        {
            ["X"] = new TweenParams { To = 100, Delay = 0, Duration = 1000 }, ["Rotate"] = 90, Duration = 100, Delay = Presto.Stagger(50),
        };

        var compiled = CompositorCompiler.Compile(targets, parameters);

        for (var i = 0; i < targets.Length; i++)
            Assert.Equal(CompositorCompiler.Compile(i, targets, parameters).Tracks[1].Values, compiled[i].Tracks[1].Values);
    }

    [AvaloniaTheory]
    [InlineData("nothing", true)]
    [InlineData("delay", true)]
    [InlineData("seed", false)]
    [InlineData("builder", false)]
    [InlineData("value", false)]
    [InlineData("function value", false)]
    [InlineData("duration", false)]
    [InlineData("ease", false)]
    [InlineData("immediate render", false)]
    [InlineData("rate", false)]
    [InlineData("engine speed", false)]
    [InlineData("default modifier", false)]
    [InlineData("reduced form", false)]
    public void ABatchMemberSharesTracksOnlyWhileItsBuilderValuesAndTimingAgree(string changed, bool shares)
    {
        object[] targets = [new Border(), new Border()];
        var cache = new TrackCache();
        var builder = Presto.Build().X(100).Y(50).Duration(400).Ease("outBack").Delay(Presto.Stagger(100)).WhenReduced(b => b.X(10));
        CompiledTrack Member(int index) =>
            Assert.Single(CompositorCompiler.Compile(index, targets, PrestoAvalonia.ForCompositor(builder.ToParams()), cache, builder).Tracks);

        var first = Member(0);
        switch (changed)
        {
            case "delay":
                builder.Delay(100);
                break;
            case "seed":
                PrestoAvalonia.Set(targets[1], new() { ["X"] = 20 });
                break;
            case "builder":
                builder = builder.Clone();
                break;
            case "value":
                builder.X(200);
                break;
            case "function value":
                builder.X((_, _, _) => 100);
                break;
            case "duration":
                builder.Duration(200);
                break;
            case "ease":
                builder.Ease("inBack");
                break;
            case "immediate render":
                builder.ImmediateRender(false);
                break;
            case "rate":
                builder.PlaybackRate(2);
                break;
            case "engine speed":
                Presto.Engine.Speed = 2;
                break;
            case "default modifier":
                Presto.Defaults.Modifier = Math.Round;
                break;
            case "reduced form":
                Presto.Defaults.ReducedMotion = true;
                break;
        }
        var second = Member(1);

        Assert.Equal(shares, ReferenceEquals(first.Values, second.Values));
        Assert.Equal(TimeSpan.Zero, first.Delay);
        Assert.Equal(TimeSpan.FromMilliseconds(changed is "rate" or "engine speed" ? 50 : 100), second.Delay);
    }

    [AvaloniaTheory]
    [InlineData("Width")]
    [InlineData("SkewX")]
    public void APropertyWithNoCompositionCounterpartThrows(string property)
    {
        var exception = Assert.Throws<NotSupportedException>(() => Compile(new Border(), new() { [property] = 10, Duration = 400 }));

        Assert.Equal(
            $"'{property}' has no composition property. The compositor animates X, Y, Rotate, Scale, ScaleX, ScaleY, Opacity, Scrim and brush properties only.",
            exception.Message);
    }

    [AvaloniaFact]
    public void OpacityMaskAndAnUndecodableBrushAreRejectedNamingTheProperty()
    {
        var mask = Assert.Throws<NotSupportedException>(() => Compile(new Border(), new() { ["OpacityMask"] = "#000000", Duration = 400 }));
        var image = Assert.Throws<NotSupportedException>(() =>
            Compile(new Border(), new() { [Border.BackgroundProperty] = TweenValue.Of(new ImageBrush()), Duration = 400 }));

        Assert.StartsWith("'OpacityMask' has no composition property.", mask.Message);
        Assert.StartsWith("'Border.Background' has no composition property.", image.Message);
        Assert.Throws<NotSupportedException>(() => Compile(new Border { Background = new ImageBrush() }, new() { ["Background"] = TweenValue.Of(Brushes.Blue), Duration = 400 }));
    }

    [AvaloniaFact]
    public void AnExplicitStartTakesNoBrushFromAnUndecodableDrawnOne()
    {
        var blue = TweenValue.Of(Brushes.Blue);

        Assert.NotEmpty(Compile(new Border { Background = new ImageBrush() }, new() { ["Background"] = TweenValue.FromTo(blue, blue), Duration = 400 }));
    }

    [AvaloniaFact]
    public void KeyframesDrawingDifferentBrushKindsAreRejected()
    {
        GradientStops Stops() => [new GradientStop(Colors.Red, 0), new GradientStop(Colors.Blue, 1)];
        TweenValue[] frames = [TweenValue.Of(Brushes.Red), TweenValue.Of(new LinearGradientBrush { GradientStops = Stops() }), TweenValue.Of(new ConicGradientBrush { GradientStops = Stops() })];

        var exception = Assert.Throws<NotSupportedException>(() => Compile(new Border(), new() { ["Background"] = frames, Duration = 400 }));

        Assert.StartsWith("'Background' has no composition property.", exception.Message);
    }

    [AvaloniaFact]
    public void UniformTargetsAnimatingABrushCompileOnTheirOwn()
    {
        object[] targets = [new Border { Background = Brushes.Red }, new Border { Background = Brushes.Lime }];

        var compiled = CompositorCompiler.Compile(targets, new CompositorAnimationParams { ["Background"] = "#0000ff", Duration = 400, Delay = Presto.Stagger(100) });

        Assert.Equal(Colors.Red.ToUInt32(), compiled[0].Tracks[0].Values[0][0]);
        Assert.Equal(Colors.Lime.ToUInt32(), compiled[1].Tracks[0].Values[0][0]);
    }

    [AvaloniaFact]
    public void ASolidRecolorCompilesToOneSampledColorTrack()
    {
        var parameters = new CompositorAnimationParams { ["Background"] = "#0000ff", Duration = 400, Ease = "linear" };
        var border = new Border { Background = new SolidColorBrush(Colors.Red) };
        var animation = Presto.Animate(border, new AnimationParams { ["Background"] = "#0000ff", Duration = 400, Ease = "linear", Autoplay = false });

        var track = Assert.Single(Compile(new Border { Background = new SolidColorBrush(Colors.Red) }, parameters));
        animation.Seek(200);

        Assert.Equal(new TrackAddress(CompositorTrackKind.Brush, Border.BackgroundProperty, "Color"), track.Address);
        Assert.Equal(101, track.Keys.Length);
        Assert.Equal(Colors.Red.ToUInt32(), track.Values[0][0]);
        Assert.Equal(((ISolidColorBrush)border.Background!).Color.ToUInt32(), track.Values[50][0]);
        Assert.Equal(Colors.Blue.ToUInt32(), track.Values[^1][0]);
    }

    [AvaloniaFact]
    public void AGradientToGradientRunCompilesOneStopPerUnionOffset()
    {
        var border = new Border { Background = Linear(new GradientStop(Colors.Red, 0), new GradientStop(Colors.Lime, .3), new GradientStop(Colors.Blue, 1)) };
        var to = Linear(new GradientStop(Colors.Blue, 0), new GradientStop(Colors.Yellow, .6), new GradientStop(Colors.Red, 1));

        var tracks = Compile(border, new() { [Border.BackgroundProperty] = TweenValue.Of(to), Duration = 400 });

        var offsets = tracks.Where(t => t.Address.Member == "Offset").ToArray();
        Assert.Equal([0, 1, 2, 3], offsets.Select(t => t.Address.Stop));
        Assert.Equal([0, .3, .6, 1], offsets.Select(t => t.Values[^1][0]));
        Assert.Equal([0, 1, 2, 3], tracks.Where(t => t.Address is { Member: "Color", Stop: >= 0 }).Select(t => t.Address.Stop));
    }

    [AvaloniaTheory]
    [InlineData("Linear", new[] { "Opacity", "StartPoint", "EndPoint" }, "EndPoint", new[] { 1d, 0, (int)RelativeUnit.Relative })]
    [InlineData("Radial", new[] { "Opacity", "Center", "GradientOrigin", "RadiusX", "RadiusY" }, "RadiusX", new[] { .3, (int)RelativeUnit.Relative })]
    [InlineData("Conic", new[] { "Opacity", "Angle", "Center" }, "Angle", new[] { 90d })]
    public void EachGradientKindCompilesItsGeometryTracks(string kind, string[] members, string member, double[] end)
    {
        GradientBrush to = kind switch
        {
            "Linear" => new LinearGradientBrush { StartPoint = new(0, 0, RelativeUnit.Relative), EndPoint = new(1, 0, RelativeUnit.Relative) },
            "Radial" => new RadialGradientBrush { RadiusX = new(.3, RelativeUnit.Relative) },
            _ => new ConicGradientBrush { Angle = 90 },
        };
        to.GradientStops = [new GradientStop(Colors.Red, 0), new GradientStop(Colors.Blue, 1)];

        var tracks = Compile(new Border(), new() { ["Background"] = TweenValue.Of(to), Duration = 400 });

        Assert.Equal(members, tracks.Where(t => t.Address.Stop < 0).Select(t => t.Address.Member));
        Assert.Equal(end, tracks.Single(t => t.Address.Member == member).Values[^1]);
    }

    [AvaloniaFact]
    public void ASinglePlainConicAngleTweenCompilesToTwoExactKeyFramesWhileColorsAreSampled()
    {
        var border = new Border { Background = new ConicGradientBrush { GradientStops = [new GradientStop(Colors.Red, 0), new GradientStop(Colors.Blue, 1)] } };
        var to = new ConicGradientBrush { Angle = 90, GradientStops = [new GradientStop(Colors.Blue, 0), new GradientStop(Colors.Red, 1)] };

        var tracks = Compile(border, new() { ["Background"] = TweenValue.Of(to), Duration = 400, Ease = Eases.InOutQuad });

        var angle = tracks.Single(t => t.Address.Member == "Angle");
        Assert.Equal([0f, 1f], angle.Keys);
        Assert.Equal(new double[][] { [0], [90] }, angle.Values);
        Assert.Equal(Eases.InOutQuad(.3), Assert.IsType<PrestoEasing>(angle.Easings[1]).Ease(.3), 1e-9);
        Assert.All(tracks.Where(t => t.Address.Member == "Color"), color => Assert.Equal(101, color.Keys.Length));
    }

    [AvaloniaFact]
    public void StopColorsThatNeverChangeCompileToOneKeyFrameBesideExactGeometry()
    {
        var tracks = Compile(new Border(), new() { ["Background"] = Sweep(), Duration = 400, Loop = true, Ease = Eases.InOutQuad });

        var colors = tracks.Where(t => t.Address.Member == "Color").ToArray();
        Assert.Equal([Colors.Red.ToUInt32(), Colors.Blue.ToUInt32()], colors.Select(color => Assert.Single(color.Values)[0]));
        Assert.All(colors, color => Assert.Equal([0f], color.Keys));
        Assert.All(tracks.Where(t => t.Address.Member is "StartPoint" or "EndPoint"), point => Assert.Equal([0f, 1f], point.Keys));
    }

    [AvaloniaTheory]
    [InlineData(1, 0, false)]
    [InlineData(2, 0, true)]
    [InlineData(2, 100, false)]
    [InlineData(2, 100, true)]
    [InlineData(-1, 100, true)]
    public void AnUnchangingColorKeepsOneKeyFrameForTheWholeRunHoweverItLoops(int loop, double loopDelay, bool alternate)
    {
        var (mirror, tracks) = CompositorCompiler.Compile(0, [new Border()], new()
        {
            ["Background"] = Sweep(), Duration = 400, Loop = loop < 0 ? true : (LoopCount)loop, LoopDelay = loopDelay, Alternate = alternate, Reversed = true,
        });
        mirror.Seek(150, muteCallbacks: true);

        foreach (var compiled in new[] { tracks, CompositorCompiler.CompileFrom(mirror, tracks) })
        {
            var geometry = compiled.Single(t => t.Address.Member == "StartPoint");
            foreach (var color in compiled.Where(t => t.Address.Member == "Color"))
            {
                Assert.Equal([0f], color.Keys);
                Assert.Equal(geometry.Forever, color.Forever);
                Assert.Equal(geometry.Duration * geometry.IterationCount, color.Duration * color.IterationCount);
            }
        }
    }

    [AvaloniaFact]
    public void AColorThatChangesOnlyAtAMiddleKeyframeIsSampled()
    {
        TweenValue[] frames = ["#ff0000", "#0000ff", "#ff0000"];

        var track = Assert.Single(Compile(new Border { Background = Brushes.Red }, new() { ["Background"] = frames, Duration = 400, Ease = "linear" }));

        Assert.Equal(101, track.Keys.Length);
        Assert.Equal(track.Values[0], track.Values[^1]);
        Assert.Equal(Colors.Blue.ToUInt32(), track.Values[50][0]);
    }

    [AvaloniaFact]
    public void AnUnchangingColorWithAModifierIsSampled()
    {
        var red = TweenValue.Of(Brushes.Red);

        var track = Assert.Single(Compile(new Border(), new() { ["Background"] = new TweenParams { From = red, To = red, Modifier = channel => channel / 2 }, Duration = 400 }));

        Assert.Equal(101, track.Keys.Length);
    }

    [AvaloniaFact]
    public void AGradientToSolidRunDrawsAGradientEndingOnTheColor()
    {
        var border = new Border { Background = Linear(new GradientStop(Colors.Red, 0), new GradientStop(Colors.Blue, 1)) };

        var tracks = Compile(border, new() { ["Background"] = "#00ff00", Duration = 400 });

        Assert.DoesNotContain(tracks, t => t.Address is { Member: "Color", Stop: < 0 });
        Assert.Contains(tracks, t => t.Address.Member == "StartPoint");
        var colors = tracks.Where(t => t.Address.Member == "Color").ToArray();
        Assert.Equal(2, colors.Length);
        Assert.All(colors, color => Assert.Equal(Colors.Lime.ToUInt32(), color.Values[^1][0]));
    }

    [AvaloniaFact]
    public void EachTargetStartsFromItsControlsShorthandsAndOpacity()
    {
        var border = new Border { Opacity = .4 };
        PrestoAvalonia.Set(border, new() { ["X"] = 30, ["Rotate"] = 90 });

        var tracks = Compile(border, new() { ["X"] = 100, ["Rotate"] = 0, ["Opacity"] = 1, Duration = 400, Ease = "linear" });

        Assert.Equal(30, tracks.Single(t => t.Kind == CompositorTrackKind.Translation).Values[0][0], 1e-6);
        Assert.Equal(Math.PI / 2, tracks.Single(t => t.Kind == CompositorTrackKind.RotationAngle).Values[0][0], 1e-6);
        Assert.Equal(.4, tracks.Single(t => t.Kind == CompositorTrackKind.Opacity).Values[0][0], 1e-6);
    }

    [AvaloniaFact]
    public void TrackTimesAreWallClockScaledByThePlaybackRateAndTheEngineSpeed()
    {
        Presto.Engine.Speed = 2;

        var track = Assert.Single(Compile(new Border(), new() { ["X"] = 100, Duration = 800, Delay = 400, PlaybackRate = 2, Ease = "linear" }));

        Assert.Equal(TimeSpan.FromMilliseconds(200), track.Duration);
        Assert.Equal(TimeSpan.FromMilliseconds(100), track.Delay);
    }

    [AvaloniaFact]
    public void UnsetDurationDelayAndEaseComeFromTheEngineDefaults()
    {
        Presto.Defaults.Duration = 250;
        Presto.Defaults.Delay = 50;
        Presto.Defaults.Ease = Eases.InQuad;

        var track = Assert.Single(Compile(new Border(), new() { ["X"] = 100 }));

        Assert.Equal(TimeSpan.FromMilliseconds(250), track.Duration);
        Assert.Equal(TimeSpan.FromMilliseconds(50), track.Delay);
        Assert.Equal(Eases.InQuad(.3), Assert.IsType<PrestoEasing>(track.Easings[1]).Ease(.3), 1e-9);
    }

    [AvaloniaTheory]
    [InlineData(null, true, true)]
    [InlineData(null, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    public void PreserveVelocityComesFromTheParamsThenTheEngineDefaults(bool? set, bool byDefault, bool keeps)
    {
        Presto.Defaults.PreserveVelocity = byDefault;
        var bar = ShowBar();
        MoveTo(bar, new() { ["X"] = 100, Duration = 1000, Ease = "linear" }, 400, AnimationThread.Compositor);

        var track = Assert.Single(Compile(bar, new() { ["X"] = 0, Ease = s_spring, PreserveVelocity = set }));

        Assert.Equal(keeps, ValueAt(track, .01) > ValueAt(track, 0));
    }

    [AvaloniaTheory]
    [InlineData(null, true, false)]
    [InlineData(null, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public void ImmediateRenderComesFromTheParamsThenTheEngineDefaults(bool? set, bool byDefault, bool waits)
    {
        Presto.Defaults.ImmediateRender = byDefault;
        var parameters = new CompositorAnimationParams { ["X"] = TweenValue.FromTo(20, 100), Duration = 400, Delay = 200, ImmediateRender = set };

        var (mirror, tracks) = CompositorCompiler.Compile(0, [new Border()], parameters);
        mirror.Reset();

        Assert.Equal(waits ? 0 : 20, ((CompositorScratch)mirror.Targets[0]).X);
        // Sampling reads the start value either way.
        Assert.Equal([20d, 100d], Assert.Single(tracks).Values.Select(value => value[0]));
    }

    [AvaloniaTheory]
    [InlineData("a brush", false)]
    [InlineData("a brush without a delay", true)]
    [InlineData("a delay of its own", false)]
    [InlineData("a staggered delay", true)]
    public void ImmediateRenderFalseIsRejectedWhereNothingCanWait(string kind, bool compiles)
    {
        CompositorAnimationParams parameters = kind switch
        {
            "a brush" => new() { ["Background"] = "#0000ff", Delay = 200, ImmediateRender = false },
            "a brush without a delay" => new() { ["Background"] = "#0000ff", ImmediateRender = false },
            "a delay of its own" => new() { ["X"] = new TweenParams { To = 20, Delay = 100 }, ImmediateRender = false },
            _ => new() { ["X"] = 20, Delay = Presto.Stagger(100), ImmediateRender = false },
        };

        var thrown = Record.Exception(() => Compile(new Border(), parameters));

        if (compiles)
            Assert.Null(thrown);
        else
            Assert.Equal("ImmediateRender has no counterpart on the compositor.", Assert.IsType<NotSupportedException>(thrown).Message);
    }

    [AvaloniaTheory]
    [InlineData("X", 100, 0, .1)]
    [InlineData("X", 100, 40, .1)]
    [InlineData("Rotate", "1turn", 0, 2 * Math.PI / 1000)]
    [InlineData("Opacity", 0, 1, -.001)]
    [InlineData("Scrim", 1, 0, .001)]
    public void ATakeoversSpringStartsAtTheSpeedOfTheMirrorAndFollowsTheUIThreadsCurve(string property, object to, double then, double speed)
    {
        var move = new AnimationParams { [property] = to is string turn ? turn : Convert.ToDouble(to), Duration = 1000, Ease = "linear" };
        var spring = new AnimationParams { [property] = then, Ease = s_spring, PreserveVelocity = true };
        var (bar, twin) = (ShowBar(), ShowBar());
        var old = MoveTo(bar, move, 400, AnimationThread.Compositor);
        MoveTo(twin, move, 400, AnimationThread.UIThread);
        old.Seek(400);

        var track = Assert.Single(Compile(bar, PrestoAvalonia.ForCompositor(spring)));
        var onUI = Presto.Animate(twin, spring);

        Assert.NotEqual(s_spring.SettlingDuration, onUI.Duration);
        Assert.Equal(onUI.Duration, track.Duration.TotalMilliseconds, 1e-3);
        // A sampled track averages the turn over its first segment, a hundredth of the run.
        Assert.Equal(speed, (ValueAt(track, .001) - ValueAt(track, 0)) / (.001 * onUI.Duration), Math.Abs(speed) * (track.Keys.Length == 2 ? .05 : .5));
        for (var i = 0; i <= 100; i++)
        {
            onUI.Seek(i / 100d * onUI.Duration);
            var expected = property == "Rotate" ? MirrorOf(twin).Rotate * Math.PI / 180 : Convert.ToDouble(PrestoAvalonia.Get(twin, property));
            Assert.Equal(property is "Opacity" or "Scrim" ? Math.Clamp(expected, 0, 1) : expected, ValueAt(track, i / 100d), 1e-3);
        }
    }

    [AvaloniaFact]
    public void ARecolorsSpringStartsAtTheSpeedOfTheMirrorAndFollowsTheUIThreadsCurve()
    {
        var move = new AnimationParams { ["Background"] = "#0000ff", Duration = 1000, Ease = "linear" };
        var spring = new AnimationParams { ["Background"] = "#00ff00", Ease = s_spring, PreserveVelocity = true };
        var (bar, twin) = (ShowBar(), ShowBar());
        var old = MoveTo(bar, move, 400, AnimationThread.Compositor);
        MoveTo(twin, move, 400, AnimationThread.UIThread);
        old.Seek(400);

        var track = Assert.Single(Compile(bar, PrestoAvalonia.ForCompositor(spring)));
        var atRest = Assert.Single(Compile(bar, PrestoAvalonia.ForCompositor(spring with { PreserveVelocity = false })));
        var onUI = Presto.Animate(twin, spring);

        Assert.Equal(onUI.Duration, track.Duration.TotalMilliseconds, 1e-3);
        Assert.True(ColorAt(track, 3).B > ColorAt(atRest, 3).B + 3, "the blue it was gaining stopped at once");
        for (var i = 0; i <= 100; i++)
        {
            onUI.Seek(i / 100d * onUI.Duration);
            AssertNear(((ISolidColorBrush)twin.Background!).Color, ColorAt(track, i), 1);
        }

        static Color ColorAt(CompiledTrack track, int key) => Color.FromUInt32((uint)track.Values[key][0]);
    }

    [AvaloniaFact]
    public void AGradientsAngleAndOffsetsEachKeepTheirSpeed()
    {
        static TweenValue Cone(double angle, double offset) =>
            TweenValue.Of(new ConicGradientBrush { Angle = angle, GradientStops = [new GradientStop(Colors.Red, 0), new GradientStop(Colors.Blue, offset)] });
        var bar = ShowBar();
        MoveTo(bar, new() { ["Background"] = TweenValue.FromTo(Cone(0, .5), Cone(100, .5)), Duration = 1000, Ease = "linear" }, 400, AnimationThread.Compositor);

        var tracks = Compile(bar, new() { ["Background"] = Cone(0, .5), Ease = s_spring, PreserveVelocity = true });

        var angle = Assert.Single(tracks, track => track.Address.Member == "Angle");
        Assert.True(ValueAt(angle, .01) > ValueAt(angle, 0) + .5, "the angle turned back at once");
        Assert.Equal(0, angle.Values[^1][0], 1e-6);
        Assert.All(Assert.Single(tracks, track => track.Address is { Member: "Offset", Stop: 1 }).Values, value => Assert.Equal(.5, value[0], 1e-6));
    }

    [AvaloniaTheory]
    [InlineData("delayed")]
    [InlineData("not a spring")]
    [InlineData("without ImmediateRender")]
    [InlineData("reversed")]
    [InlineData("another property")]
    [InlineData("paused")]
    [InlineData("completed")]
    [InlineData("waiting")]
    public void WithoutAMovingPropertyOrASpringToThrowATakeoverStartsFromRest(string kind)
    {
        var bar = ShowBar();
        var move = new AnimationParams { ["X"] = 100, Duration = 1000, Ease = "linear", Delay = kind == "waiting" ? 5000 : 0 };
        var old = MoveTo(bar, move, kind switch { "completed" => 1000, "waiting" => 0, _ => 400 }, AnimationThread.Compositor);
        if (kind == "paused")
            old.Pause();
        var plain = new CompositorAnimationParams { ["X"] = 0, Ease = s_spring };
        plain = kind switch
        {
            "delayed" => plain with { Delay = 100 },
            "not a spring" => plain with { Ease = "outQuad", Duration = 300 },
            "without ImmediateRender" => plain with { ImmediateRender = false },
            "reversed" => plain with { Reversed = true },
            "another property" => new() { ["Y"] = 50, Ease = s_spring },
            _ => plain,
        };

        var expected = Assert.Single(Compile(bar, plain));
        var actual = Assert.Single(Compile(bar, plain with { PreserveVelocity = true }));

        Assert.Equal(expected.Duration, actual.Duration);
        Assert.Equal(expected.Delay, actual.Delay);
        Assert.Equal(expected.Keys, actual.Keys);
        Assert.Equal(expected.Values, actual.Values);
        for (var i = 0; i <= 20; i++)
            Assert.Equal(ValueAt(expected, i / 20d), ValueAt(actual, i / 20d));
    }

    [AvaloniaFact]
    public void TargetsAtDifferentSpeedsGetTheirOwnTracks()
    {
        Border[] bars = [ShowBar(), ShowBar()];
        var first = MoveTo(bars[0], new() { ["X"] = 100, Duration = 1000, Ease = "linear" }, 400, AnimationThread.Compositor);
        MoveTo(bars[1], new() { ["X"] = 100, Duration = 500, Ease = "linear" }, 200, AnimationThread.Compositor);
        first.Seek(400);

        var compiled = CompositorCompiler.Compile(bars, new() { ["X"] = 0, Ease = s_spring, PreserveVelocity = true });

        double Moved(int i) => ValueAt(compiled[i].Tracks[0], 5 / compiled[i].Tracks[0].Duration.TotalMilliseconds) - ValueAt(compiled[i].Tracks[0], 0);
        Assert.Equal(40, ValueAt(compiled[0].Tracks[0], 0), 1e-6);
        Assert.Equal(40, ValueAt(compiled[1].Tracks[0], 0), 1e-6);
        Assert.Equal(.5, Moved(0), .1);
        Assert.Equal(1, Moved(1), .1);
    }

    [AvaloniaFact]
    public void ATakeoverThatKeepsTheSpeedLeavesTheCallersSpringAlone()
    {
        var raised = 0;
        var spring = new Spring(stiffness: 120, damping: 12, onComplete: _ => raised++);
        var bar = ShowBar();
        MoveTo(bar, new() { ["X"] = 100, Duration = 1000, Ease = "linear" }, 400, AnimationThread.Compositor);

        var tracks = Compile(bar, new() { ["X"] = 0, ["Rotate"] = 90, ["ScaleX"] = new TweenParams { To = 2, Ease = spring }, Ease = spring, PreserveVelocity = true });
        foreach (var track in tracks)
        {
            for (var i = 0; i <= 200; i++)
                ValueAt(track, i / 200d);
        }

        Assert.Equal(0, raised);
        Assert.False(spring.Completed);
        Assert.Null(spring.Parent);
    }

    private static readonly Spring s_spring = new(stiffness: 120, damping: 12);

    /// <summary>Starts <paramref name="move"/> on <paramref name="visual"/> and leaves it playing at <paramref name="time"/>.</summary>
    private ThreadedAnimation MoveTo(Visual visual, AnimationParams move, double time, AnimationThread thread)
    {
        var animation = PrestoAvalonia.Animate(visual, move, thread);
        Frames.Advance(Frame);
        return animation.Seek(time);
    }

    /// <summary>What <paramref name="track"/> draws of its first component at <paramref name="progress"/>.</summary>
    private static double ValueAt(CompiledTrack track, double progress)
    {
        var k = Math.Max(1, Array.FindIndex(track.Keys, key => key >= (float)progress));
        var local = (progress - track.Keys[k - 1]) / (track.Keys[k] - track.Keys[k - 1]);
        return track.Values[k - 1][0] + ((track.Values[k][0] - track.Values[k - 1][0]) * track.Easings[k].Ease(local));
    }

    private static CompiledTrack[] Compile(Visual visual, CompositorAnimationParams parameters) =>
        CompositorCompiler.Compile(0, [visual], parameters).Tracks;

    private static TweenValue Sweep()
    {
        static LinearGradientBrush At(double x) => new()
        {
            StartPoint = new(x, 0, RelativeUnit.Absolute),
            EndPoint = new(x + 100, 0, RelativeUnit.Absolute),
            GradientStops = [new GradientStop(Colors.Red, 0), new GradientStop(Colors.Blue, 1)],
        };
        return TweenValue.FromTo(TweenValue.Of(At(-100)), TweenValue.Of(At(200)));
    }

    private static LinearGradientBrush Linear(params GradientStop[] stops) => new() { GradientStops = [.. stops] };
}
