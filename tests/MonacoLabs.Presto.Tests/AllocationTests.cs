using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Per-frame allocation budget of the tick path. Each bound is the figure measured on a warm loop, so an allocation put
/// back into a render shows up here instead of as frame rate noise.
/// </summary>
public sealed class AllocationTests : EngineTestBase
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoopingTimerTicksWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var updates = 0;
        Presto.CreateTimer(new() { Duration = 400, Loop = true, OnUpdate = _ => updates++ });

        var bytes = BytesPerTick();

        Assert.True(updates >= 200, $"the timer stopped after {updates} updates");
        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NumberTweenTicksWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var targets = new TestObject[10];
        for (var i = 0; i < targets.Length; i++)
            targets[i] = new TestObject();
        Presto.Animate(targets, new() { ["PlainValue"] = 100, Delay = Presto.Stagger(10), Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }

    [Fact]
    public void AdditiveNumberColorAndComplexTweensTickWithoutAllocating()
    {
        Presto.Codecs[typeof(Pair)] = new PairCodec();
        try
        {
            var number = new TestObject();
            var color = new ColorTarget();
            var complex = new PairTarget();
            foreach (var duration in (double[])[400, 300])
            {
                Presto.Animate(number, new() { ["PlainValue"] = duration, Duration = duration, Loop = true, Alternate = true, Composition = Composition.Additive });
                Presto.Animate(color, new() { ["Background"] = duration == 400 ? "#FF4B4B" : "#2563EB", Duration = duration, Loop = true, Alternate = true, Composition = Composition.Additive });
                Presto.Animate(complex, new() { ["Size"] = TweenValue.Of(new Pair { X = duration, Y = 50 }), Duration = duration, Loop = true, Alternate = true, Composition = Composition.Additive });
            }

            var bytes = BytesPerTick();

            Assert.NotEqual(0, complex.Size.X);
            Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
        }
        finally
        {
            Presto.Codecs.Remove(typeof(Pair));
        }
    }

    [Fact]
    public void OffsetNumberColorAndComplexTweensTickWithoutAllocating()
    {
        Presto.Codecs[typeof(Pair)] = new PairCodec();
        try
        {
            var number = new TestObject();
            var color = new ColorTarget();
            var complex = new PairTarget();
            Presto.Animate(number, new() { ["PlainValue"] = 400, Duration = 400, Loop = true, Alternate = true, Composition = Composition.Additive });
            Presto.Animate(number, new() { ["PlainValue"] = 30, Duration = 300, Loop = true, Alternate = true, Composition = Composition.Offset });
            Presto.Animate(color, new() { ["Background"] = "rgba(40,20,10,0)", Duration = 300, Loop = true, Alternate = true, Composition = Composition.Offset });
            Presto.Animate(complex, new() { ["Size"] = TweenValue.Of(new Pair { X = 30, Y = 50 }), Duration = 300, Loop = true, Alternate = true, Composition = Composition.Offset });

            var bytes = BytesPerTick();

            Assert.NotEqual(0, complex.Size.X);
            Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
        }
        finally
        {
            Presto.Codecs.Remove(typeof(Pair));
        }
    }

    [Fact]
    public void AnOffsetReshapedByItsCodecTicksWithoutAllocating()
    {
        Presto.Codecs[typeof(Strip)] = new StripCodec();
        try
        {
            var target = new StripTarget { Lights = new Strip(3, 10, 20, 30) };
            Presto.Animate(target, new() { ["Lights"] = TweenValue.Of(new Strip(9, 5)), Duration = 300, Loop = true, Alternate = true, Composition = Composition.Offset });

            var bytes = BytesPerTick();

            Assert.Equal(3, target.Lights.Slots.Length);
            Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
        }
        finally
        {
            Presto.Codecs.Remove(typeof(Strip));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DiscreteTweenTicksWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var target = new ToggleTarget();
        Presto.Animate(target, new() { ["On"] = TweenValue.Of(true), Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BouncingInertiaTweenTicksWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        Presto.Animate(new StyleTarget(), new() { ["X"] = new Inertia(2) { Max = 300 }, Loop = true });

        var bytes = BytesPerTick();

        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ColorTweenTicksWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var target = new ColorTarget();
        Presto.Animate(target, new() { ["Background"] = "#FF4B4B", Duration = 400, Loop = true, Alternate = true });

        var bytes = BytesPerTick();

        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChannelMomentumTicksWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        // A barely damped spring, so the animatable is still moving for the whole measurement.
        var animatable = Presto.CreateAnimatable(new ColorTarget(), new()
        {
            ["Background"] = new(), Ease = new Spring(stiffness: 5, damping: .2), PreserveVelocity = true,
        });
        animatable.Set("Background", [255, 75, 75, 1]);
        Frames.Advance(160, 16);
        animatable.Set("Background", [0, 0, 255, 1]);

        var bytes = BytesPerTick();

        Assert.False(animatable.Animations["Background"].Paused);
        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }

    [Fact]
    public void ASpringThatKeptTheSpeedItTookOverTicksWithoutAllocating()
    {
        Presto.Codecs[typeof(Pair)] = new PairCodec();
        try
        {
            var number = new TestObject();
            var color = new ColorTarget();
            var complex = new PairTarget();
            Presto.Animate(number, new() { ["PlainValue"] = 1000 });
            Presto.Animate(color, new() { ["Background"] = "#FF4B4B" });
            Presto.Animate(complex, new() { ["Size"] = TweenValue.Of(new Pair { X = 400, Y = 50 }) });
            Frames.Advance(160, 16);
            // Barely damped, so all of them are still moving for the whole measurement.
            var parameters = new AnimationParams { Ease = new Spring(stiffness: 5, damping: .2), PreserveVelocity = true };
            Animation[] thrown =
            [
                Presto.Animate(number, parameters with { Properties = new() { ["PlainValue"] = 0 } }),
                Presto.Animate(color, parameters with { Properties = new() { ["Background"] = "#2563EB" } }),
                Presto.Animate(complex, parameters with { Properties = new() { ["Size"] = TweenValue.Of(new Pair()) } }),
            ];

            var bytes = BytesPerTick();

            Assert.All(thrown, animation => Assert.False(animation.Paused));
            Assert.NotNull(thrown[1]._headTween!._channelEases);
            Assert.NotNull(thrown[2]._headTween!._channelEases);
            Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
        }
        finally
        {
            Presto.Codecs.Remove(typeof(Pair));
        }
    }

    [Theory]
    [InlineData(false, false, null)]
    [InlineData(true, false, null)]
    [InlineData(false, true, null)]
    [InlineData(false, false, true)]
    [InlineData(false, false, false)]
    public void ParticleSystemStepsWithoutAllocating(bool diagnostics, bool stops, bool? attachedAlongAPath)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var parameters = new EmitterParams
        {
            Burst = 500, Rate = 5000, Lifetime = (100, 200), Gravity = .001, Drag = 1, Spin = (-1, 1), Flutter = 2, Seed = 1,
        };
        if (attachedAlongAPath is { } attached)
        {
            parameters = parameters with
            {
                Along = new() { Path = MotionPath.Through([(0, 0), (300, 100), (500, 0)]), Duration = 1000, Ease = "inOutQuad", AlignAngle = true, Loop = true, Offset = 250 },
                Attached = attached,
                InheritVelocity = attached ? 0 : .5,
            };
        }
        var system = new ParticleSystem(stops
            ? parameters with
            {
                Size = ParticleCurve.Through((0, 2), (.25, 9, "outQuad"), (1, 3)),
                ColorOverLife = new((0, new(255, 240, 200)), (.4, new(240, 90, 30), "outQuad"), (1, new(60, 60, 60, 0))),
                SpinOverLife = ParticleCurve.Through((0, 1), (.5, .2, "outQuad"), (1, -1)),
            }
            : parameters with { Size = new(4, 8, "outQuad"), ColorMix = new(0, 1), EndColor = new(0, 0, 0) });
        system.Start();
        for (var i = 0; i < 10; i++)
            system.Step(16);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 200; i++)
            system.Step(16);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(system.Live > 400, $"{system.Live} live");
        Assert.Equal(0, bytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MotionValueGraphFlushesWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var source = Presto.CreateMotionValue();
        var other = Presto.CreateMotionValue(1);
        var mapped = source.Map([0, 250, 500], [0, 1, 0], Eases.OutQuad);
        var raised = 0;
        MotionValue.Combine(mapped, other, (a, b) => a * b).Changed += _ => raised++;
        Presto.CreateTimer(new() { Duration = 400, Loop = true, OnUpdate = _ => source.Set(source.Value + 1) });

        var bytes = BytesPerTick();

        Assert.True(raised >= 200, $"the sink raised {raised} times");
        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SettlingSpringAndVelocityOfStepWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var source = Presto.CreateMotionValue();
        var raised = 0;
        source.Spring(new Spring(stiffness: 120, damping: 12)).VelocityOf().Changed += _ => raised++;
        Presto.CreateTimer(new() { Duration = 400, Loop = true, OnLoop = _ => source.Set(source.Value == 0 ? 100 : 0) });
        source.Set(100);

        var bytes = BytesPerTick();

        Assert.True(raised >= 50, $"the velocity raised {raised} times");
        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LagOfAMovingSourceStepsWithoutAllocating(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var source = Presto.CreateMotionValue();
        var raised = 0;
        source.Lag(100).Changed += _ => raised++;
        Presto.CreateTimer(new() { Duration = 400, Loop = true, OnUpdate = timer => source.Set(timer.IterationProgress * 100) });

        var bytes = BytesPerTick();

        Assert.True(raised >= 50, $"the lag raised {raised} times");
        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }
    [Fact]
    public void ColorMixAndShiftWithoutAllocating()
    {
        var from = new PrestoColor(37, 99, 235);
        var to = new PrestoColor(245, 158, 11);
        PrestoColor.Mix(from, to, .5, ColorSpace.Oklch, HueInterpolation.Longer);
        from.ShiftOklch(dc: .2);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 1; i < 100; i++)
        {
            PrestoColor.Mix(from, to, i / 100.0, ColorSpace.Oklch, HueInterpolation.Longer);
            from.ShiftOklch(dc: .2, dh: i);
        }
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, bytes);
    }

    [Fact]
    public void ReadingAPlainValueAsAPossibleFunctionAllocatesNothing()
    {
        TweenValue value = 100;
        var target = new TestObject();
        object[] targets = [target];
        Animation.GetFunctionValue(value, target, 0, targets, null);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Animation.GetFunctionValue(value, target, 0, targets, null);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, bytes);
    }

    [Fact]
    public void CancelWithoutAPendingThenOrCancelAllocatesNothing()
    {
        Presto.CreateTimer(new() { Duration = 100 }).Cancel();
        var timer = Presto.CreateTimer(new() { Duration = 100 });

        var before = GC.GetAllocatedBytesForCurrentThread();
        timer.Cancel();
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, bytes);
    }

    [Fact]
    public void CreatingATimerWithDiagnosticsOffNeverTouchesTheRegistry()
    {
        TimerParams parameters = new() { Autoplay = false };
        Presto.CreateTimer(parameters);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var untracked = Presto.CreateTimer(parameters);
        var offBytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Presto.Engine.Diagnostics.Enabled = true;
        before = GC.GetAllocatedBytesForCurrentThread();
        Presto.CreateTimer(parameters);
        var onBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Null(untracked._diagnostics);
        Assert.DoesNotContain(untracked, Presto.Engine.Diagnostics.Roots);
        Assert.True(offBytes < onBytes, $"{offBytes} bytes off, {onBytes} on");
    }

    [Fact]
    public void EaseFactoriesAndParserAllocateNoMoreWithDiagnosticsInactive()
    {
        Eases.Out(2);
        EaseParser.Parse("out(1.5)");

        var before = GC.GetAllocatedBytesForCurrentThread();
        Eases.Out(3);
        var factoryBytes = GC.GetAllocatedBytesForCurrentThread() - before;
        // The minimum of three, so a cache resize during one parse does not count against the budget.
        var parserBytes = long.MaxValue;
        foreach (var ease in new[] { "out(3.25)", "out(3.5)", "out(3.75)" })
        {
            before = GC.GetAllocatedBytesForCurrentThread();
            EaseParser.Parse(ease);
            parserBytes = Math.Min(parserBytes, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        // measured before ease names existed: 176 and 352.
        Assert.True(factoryBytes <= 176, $"{factoryBytes} bytes per factory call");
        Assert.True(parserBytes <= 352, $"{parserBytes} bytes per parse");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TimelineTicksWithoutAllocatingAcrossItsLoopBoundary(bool diagnostics)
    {
        Presto.Engine.Diagnostics.Enabled = diagnostics;
        var targets = new[] { new TestObject(), new TestObject(), new TestObject() };
        Presto.CreateTimeline(new() { Loop = true, Defaults = new() { Duration = 200 } })
            .Add(targets[0], new() { ["PlainValue"] = 100 })
            .Add(targets[1], new() { ["PlainValue"] = 100 }, "-=100")
            .Add(targets[2], new() { ["PlainValue"] = 100 }, "+=50");

        var bytes = BytesPerTick();

        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddingATimelineChildAllocatesTheSameHoweverManyCameBefore(bool colors)
    {
        BytesPerChild(200);
        var few = BytesPerChild(20);
        var many = BytesPerChild(200);

        // measured 2.8 times for numbers and 4 for colors when every internal render composed the chained value.
        Assert.True(many <= few * 1.1, $"{many:0} bytes per child of 200, {few:0} of 20");

        double BytesPerChild(int count)
        {
            var targets = new object[count];
            for (var i = 0; i < count; i++)
                targets[i] = colors ? new ColorTarget() : new TestObject();
            var before = GC.GetAllocatedBytesForCurrentThread();
            var timeline = Presto.CreateTimeline(new() { Autoplay = false });
            foreach (var target in targets)
                timeline.Add(target, colors ? new() { ["Background"] = "rgba(40,20,10,1)", Duration = 100 } : new() { ["PlainValue"] = 100, Duration = 100 });
            return (GC.GetAllocatedBytesForCurrentThread() - before) / (double)count;
        }
    }

    [Fact]
    public void StoppingAtPausePointsAndTheStartPassAllocateNothing()
    {
        var stops = 0;
        foreach (var playbackEase in new EaseValue?[] { null, Eases.InOutQuad })
        {
            Presto.CreateTimeline(new() { Loop = true, PlaybackEase = playbackEase })
                .Add(new TimerParams { Duration = 400 }, 0)
                .AddPause(100, t => { stops++; t.Resume(); })
                .AddPause(300, t => t.Resume());
        }
        var targets = new[] { new TestObject(), new TestObject() };
        Timeline Unplayed() => Presto.CreateTimeline(new() { Autoplay = false })
            .Add(targets[0], new() { ["PlainValue"] = 100, Duration = 200 })
            .Add(targets[1], new() { ["PlainValue"] = 50, Duration = 200 }, "-=100");
        Unplayed().LeaveStart();
        var unplayed = Unplayed();

        var bytes = BytesPerTick();
        var before = GC.GetAllocatedBytesForCurrentThread();
        unplayed.LeaveStart();
        var startPassBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(stops >= 10, $"the timelines stopped {stops} times");
        Assert.True(bytes <= 0, $"{bytes:0.##} bytes per tick");
        Assert.Equal(0, startPassBytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RaisingACueWithNoneOrOneSubscriberAllocatesNothing(bool subscribed)
    {
        var cue = new Cue();
        var typed = new Cue<int>();
        if (subscribed)
        {
            cue.Subscribe(new NoOpObserver<object?>());
            typed.Subscribe(new NoOpObserver<int>());
        }
        cue.Raise();
        typed.Raise(0);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 1; i < 100; i++)
        {
            cue.Raise();
            typed.Raise(i);
        }
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, bytes);
    }

    private sealed class NoOpObserver<T> : IObserver<T>
    {
        public void OnNext(T value) { }
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }

    private sealed class Pair
    {
        public double X { get; set; }
        public double Y { get; set; }
    }

    private sealed class PairTarget
    {
        public Pair Size { get; set; } = new();
    }

    /// <summary>Encodes into one reused <see cref="Pair"/>, so writing a complex value costs nothing.</summary>
    private sealed class PairCodec : IValueCodec
    {
        private readonly Pair _encoded = new();

        public bool TryDecode(object value, DecomposedValue into)
        {
            if (value is not Pair pair)
                return false;
            ValueParser.Decompose(new[] { pair.X, pair.Y }, into);
            return true;
        }

        public object Encode(double number, Tween tween)
        {
            _encoded.X = tween._numbers[0];
            _encoded.Y = tween._numbers[1];
            return _encoded;
        }
    }

    private sealed class ToggleTarget
    {
        public bool On { get; set; }
    }
}
