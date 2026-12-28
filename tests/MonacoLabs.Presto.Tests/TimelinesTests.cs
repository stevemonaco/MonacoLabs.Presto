namespace MonacoLabs.Presto.Tests;

/// <summary>Port of anime.js tests/suites/timelines.test.js.</summary>
public sealed class TimelinesTests : EngineTestBase
{
    private static double StartTimeOf(Timeline timeline, int index)
    {
        var child = TestHelpers.GetChildAtIndex(timeline, index)!;
        return child._offset + child._delay;
    }

    [Fact]
    public void ChildrenPositionShouldBeAddedToTheirDelay()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Autoplay = false, Defaults = new() { Duration = 50 } })
            .Add(target, new() { ["TranslateX"] = 100, Delay = 200 })
            .Add(target, new() { ["TranslateX"] = -100, Delay = 300 })
            .Add(target, new() { ["TranslateX"] = 0, Delay = 50 }, "+=150")
            .Add(target, new() { ["TranslateX"] = 100 }, "+=50");

        Assert.Equal(200, StartTimeOf(tl, 0));
        Assert.Equal(550, StartTimeOf(tl, 1));
        Assert.Equal(800, StartTimeOf(tl, 2));
        Assert.Equal(900, StartTimeOf(tl, 3));
    }

    [Fact]
    public void DurationIsTheSumOfEveryChildEndTimeTimesTheIterationCount()
    {
        StyleTarget[] targets = [new(), new(), new(), new()];
        var tl = Presto.CreateTimeline(new()
        {
            Id = "Test",
            Defaults = new()
            {
                Duration = 50,
                Ease = "outExpo",
                Delay = new FunctionValue((_, i, _) => 10 + (i * 20)),
            },
            Alternate = true,
            Loop = 1,
        })
        .Add(targets, new() { ["TranslateX"] = 250 })
        .Add(targets, new() { ["Opacity"] = .5, ["Scale"] = 2 })
        .Add(targets[0], new() { ["Rotate"] = 180 })
        .Add(targets, new() { ["TranslateX"] = 0, ["Scale"] = 1 });

        Assert.Equal(420 * 2, tl.Duration);
    }

    [Fact]
    public void DefaultParametersAreInheritedByChildren()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new()
        {
            Loop = 1,
            Reversed = true,
            Defaults = new()
            {
                Duration = 10,
                Ease = "inOut",
                Alternate = true,
                Loop = 3,
                Composition = Composition.Overlap,
            },
        })
        .Add(target, new() { ["TranslateX"] = 100, Duration = 15 })
        .Add(target, new() { ["TranslateX"] = 200, Reversed = false, Ease = "outExpo", Composition = Composition.Additive });

        var first = TestHelpers.GetChildAtIndex(tl, 0)!;
        var second = TestHelpers.GetChildAtIndex(tl, 1)!;

        Assert.False(first._reversed);
        Assert.False(second._reversed);
        // (( 15 * 4 ) + ( 10 * 4 )) * 2
        Assert.Equal(200, tl.Duration);
        Assert.Equal(Eases.InOut()(.75), first._headTween!._ease(.75));
        Assert.Equal(Eases.OutExpo(.75), second._headTween!._ease(.75));
        Assert.Equal(Composition.Overlap, first._headTween!._composition);
        Assert.Equal(Composition.Additive, second._headTween!._composition);
    }

    [Fact]
    public void BasicTimePositions()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 10 } })
            .Add(target, new() { ["TranslateX"] = 100 })
            .Add(target, new() { ["TranslateX"] = 200 })
            .Add(target, new() { ["TranslateX"] = 300 });

        Assert.Equal(0, TestHelpers.OffsetOf(tl, 0));
        Assert.Equal(10, TestHelpers.OffsetOf(tl, 1));
        Assert.Equal(20, TestHelpers.OffsetOf(tl, 2));
        Assert.Equal(30, tl.Duration);
    }

    [Fact]
    public void AbsoluteTimePositions()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 10 } })
            .Add(target, new() { ["TranslateX"] = 100 }, 50)
            .Add(target, new() { ["TranslateX"] = 200 }, 25)
            .Add(target, new() { ["TranslateX"] = 300 }, 100);

        Assert.Equal(50, TestHelpers.OffsetOf(tl, 0));
        Assert.Equal(25, TestHelpers.OffsetOf(tl, 1));
        Assert.Equal(100, TestHelpers.OffsetOf(tl, 2));
        Assert.Equal(110, tl.Duration);
    }

    [Fact]
    public void RelativeTimePositions()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 10 } })
            .Add(target, new() { ["TranslateX"] = 100 }, "+=20")  // 0 + 20 = 20
            .Add(target, new() { ["TranslateX"] = 200 }, "*=2")   // (20 + 10) * 2 = 60
            .Add(target, new() { ["TranslateX"] = 300 }, "-=50"); // (60 + 10) - 50 = 20

        Assert.Equal(20, TestHelpers.OffsetOf(tl, 0));
        Assert.Equal(60, TestHelpers.OffsetOf(tl, 1));
        Assert.Equal(20, TestHelpers.OffsetOf(tl, 2));
        Assert.Equal(70, tl.Duration);
    }

    [Fact]
    public void PreviousOperatorWithRelativeValues()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 10 } })
            .Add(target, new() { ["TranslateX"] = 100 })
            .Add(target, new() { ["Rotate"] = 100 }, "<<+=100");

        Assert.Equal(100, TestHelpers.OffsetOf(tl, 1));
    }

    [Fact]
    public void PreviousAnimationEndPosition()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 10 } })
            .Add(target, new() { ["TranslateX"] = 100 }, "+=40")
            .Add(target, new() { ["TranslateX"] = 200 }, "-=30") // 40 + 10 - 30 = 20
            .Add(target, new() { ["TranslateX"] = 300 }, "<");   // 20 + 10 = 30

        Assert.Equal(40, TestHelpers.OffsetOf(tl, 0));
        Assert.Equal(20, TestHelpers.OffsetOf(tl, 1));
        Assert.Equal(30, TestHelpers.OffsetOf(tl, 2));
        Assert.Equal(50, tl.Duration);
    }

    [Fact]
    public void PreviousAnimationEndPositionWithRelativeValue()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 10 } })
            .Add(target, new() { ["TranslateX"] = 100 }, "+=40")
            .Add(target, new() { ["TranslateX"] = 200 }, "-=30")  // 40 + 10 - 30 = 20
            .Add(target, new() { ["TranslateX"] = 300 }, "<+=5"); // 20 + 10 + 5 = 35

        Assert.Equal(35, TestHelpers.OffsetOf(tl, 2));
    }

    [Fact]
    public void PreviousAnimationStartPosition()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 10 } })
            .Add(target, new() { ["TranslateX"] = 100 }, "+=40")
            .Add(target, new() { ["TranslateX"] = 200 }, "-=30") // 40 + 10 - 30 = 20
            .Add(target, new() { ["TranslateX"] = 300 }, "<<");  // 20

        Assert.Equal(40, TestHelpers.OffsetOf(tl, 0));
        Assert.Equal(20, TestHelpers.OffsetOf(tl, 1));
        Assert.Equal(20, TestHelpers.OffsetOf(tl, 2));
        Assert.Equal(50, tl.Duration);
    }

    [Fact]
    public void PreviousAnimationStartPositionWithRelativeValues()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 10 } })
            .Add(target, new() { ["TranslateX"] = 100 }, "+=40")
            .Add(target, new() { ["TranslateX"] = 200 }, "-=30")   // 40 + 10 - 30 = 20
            .Add(target, new() { ["TranslateX"] = 300 }, "<<+=5"); // 20 + 5 = 25

        Assert.Equal(40, TestHelpers.OffsetOf(tl, 0));
        Assert.Equal(20, TestHelpers.OffsetOf(tl, 1));
        Assert.Equal(25, TestHelpers.OffsetOf(tl, 2));
        Assert.Equal(50, tl.Duration);
    }

    [Fact]
    public void MixedTimePositionTypes()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 10 } })
            .Add(target, new() { ["TranslateX"] = 100 }, 50)
            .Add(target, new() { ["TranslateX"] = 200 }, "-=20") // (50 + 10) - 20 = 40
            .Add(target, new() { ["TranslateX"] = 300 }, 0);

        Assert.Equal(50, TestHelpers.OffsetOf(tl, 0));
        Assert.Equal(40, TestHelpers.OffsetOf(tl, 1));
        Assert.Equal(0, TestHelpers.OffsetOf(tl, 2));
        Assert.Equal(60, tl.Duration);
    }

    [Fact]
    public void TimelineValues()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Autoplay = false, Defaults = new() { Duration = 100, Ease = "linear" } })
            .Add(target, new() { ["TranslateX"] = 100 })
            .Add(target, new() { ["TranslateX"] = 200 }, "-=50")
            .Add(target, new() { ["TranslateX"] = 300 }, "-=50")
            .Add(target, new()
            {
                ["TranslateX"] = new TweenParams[]
                {
                    new() { To = 250, Duration = 50, Delay = 50 },
                    new() { To = 350, Duration = 100 },
                    new() { To = 150, Duration = 150 },
                },
            });

        Assert.Equal("0px", target.TranslateX);
        tl.Seek(25);
        Assert.Equal("25px", target.TranslateX);
        tl.Seek(100);
        Assert.Equal("125px", target.TranslateX);
        tl.Seek(150);
        Assert.Equal("212.5px", target.TranslateX);
        tl.Seek(tl.Duration);
        Assert.Equal("150px", target.TranslateX);
    }

    [Fact]
    public void AddAnimationsAndTimersAsTargets()
    {
        var target = new StyleTarget();
        var timerUpdated = false;
        var completed = false;

        var timer = Presto.CreateTimer(new() { OnUpdate = _ => timerUpdated = true });
        var animation = Presto.Animate(target, new() { ["X"] = 100 });

        var tl = Presto.CreateTimeline(new() { OnComplete = _ => completed = true })
            .Add(timer, new() { ["CurrentTime"] = timer.Duration, Duration = 30 })
            .Add(animation, new() { ["CurrentTime"] = animation.Duration, Duration = 30 }, 20);

        Assert.False(timerUpdated);
        Assert.Equal(0, target.X);

        RunUntil(() => completed);

        Assert.True(completed);
        Assert.Equal(50, tl.Duration);
        Assert.True(timerUpdated);
        Assert.Equal(100, target.X);
    }

    [Fact]
    public void AddTimers()
    {
        var firstUpdated = false;
        var secondUpdated = false;
        var completed = false;

        Presto.CreateTimeline(new() { OnComplete = _ => completed = true })
            .Add(new TimerParams { Duration = 30, OnUpdate = _ => firstUpdated = true })
            .Add(new TimerParams { Duration = 30, OnUpdate = _ => secondUpdated = true }, 20);

        RunUntil(() => completed);

        Assert.True(completed);
        Assert.True(firstUpdated);
        Assert.True(secondUpdated);
    }

    [Fact]
    public void AddZeroDurationAnimation()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Autoplay = false })
            .Add(target, new() { ["Y"] = -100, Duration = 0 }, 2000);

        tl.Seek(2000);

        Assert.Equal(-100, target.Y);
    }

    [Fact]
    public void AZeroDurationFromTheDefaultsOrAFunctionLandsOnThePosition()
    {
        var byDefaults = new StyleTarget();
        var byFunction = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Autoplay = false, Defaults = new() { Duration = 0 } })
            .Add(byDefaults, new() { ["Y"] = -100 }, 2000)
            .Add(byFunction, new() { ["Y"] = -100, Duration = new FunctionValue((_, _, _) => 0) }, 2000);

        tl.Seek(2000);

        Assert.Equal(-100, byDefaults.Y);
        Assert.Equal(-100, byFunction.Y);
    }

    [Fact]
    public void RaisingAChildLoopGrowsTheTimelineToFitIt()
    {
        var tl = Presto.CreateTimeline().Add(new TimerParams { Duration = 100 });
        var child = tl._head!;
        Frames.Advance(48);

        child.Loop = 2;
        Assert.Equal(300, tl.Duration);
        RunUntil(() => tl.Completed);

        Assert.True(child.Completed);
        Assert.Equal(300, tl.CurrentTime);
    }

    [Fact]
    public void LoweringAChildLoopKeepsTheTimelineDuration()
    {
        var tl = Presto.CreateTimeline().Add(new TimerParams { Duration = 100, Loop = 2 });
        var child = tl._head!;
        Frames.Advance(48);

        child.Loop = 0;
        Assert.Equal(100, child.Duration);
        Assert.Equal(300, tl.Duration);
        RunUntil(() => tl.Completed);

        Assert.True(child.Completed);
        Assert.Equal(300, tl.CurrentTime);
    }

    [Fact]
    public void RemovingTheNextChildsTargetFromAChildCallbackKeepsTheRestRendering()
    {
        StyleTarget a = new(), b = new(), c = new();
        var removed = false;
        var cUpdatesSinceRemoval = 0;
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 200 } })
            .Add(a, new()
            {
                ["TranslateX"] = 100,
                OnUpdate = self =>
                {
                    if (removed || self.CurrentTime < 50)
                        return;
                    removed = true;
                    Presto.Remove(b);
                },
            })
            .Add(b, new() { ["TranslateX"] = 100 }, 0)
            .Add(c, new() { ["TranslateX"] = 100, OnUpdate = _ => { if (removed) cUpdatesSinceRemoval++; } }, 0);

        RunUntil(() => removed);
        Assert.Equal(1, cUpdatesSinceRemoval);
        Frames.Advance(16);

        Assert.Equal(2, cUpdatesSinceRemoval);
        Assert.Equal(2, TestHelpers.GetChildLength(tl));
    }

    [Fact]
    public void LabelWithAnOutHandleStoresTheSameTimeAsLabel()
    {
        var byName = Presto.CreateTimeline(new() { Autoplay = false }).Label("A", "+=40");
        var byHandle = Presto.CreateTimeline(new() { Autoplay = false }).Label("A", out var label, "+=40");

        Assert.Equal("A", label.Name);
        Assert.Equal(byName.Labels["A"], byHandle.Labels["A"]);
    }

    [Fact]
    public void LabelWithADeclaredHandleStoresUnderItsName()
    {
        var label = new TimelineLabel("A");
        var tl = Presto.CreateTimeline(new() { Autoplay = false }).Label(label, 40);

        Assert.Equal(40, tl.Labels["A"]);
    }

    [Fact]
    public void LabelsAreAReadOnlyView()
    {
        var tl = Presto.CreateTimeline(new() { Autoplay = false }).Add(new TimerParams { Duration = 100 });
        var labels = tl.Labels;

        tl.Label("A", 40);
        Assert.Equal(40, labels["A"]);
        tl.Stretch(200);

        Assert.Equal(80, labels["A"]);
        Assert.Same(labels, tl.Labels);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, double>)labels)["A"] = 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeekToALabelMatchesSeekToItsTime(bool muteCallbacks)
    {
        var byTimeCalls = 0;
        var byLabelCalls = 0;
        var byTime = Presto.CreateTimeline(new() { Autoplay = false, Defaults = new() { Duration = 100 } })
            .Add(new StyleTarget(), new() { ["TranslateX"] = 100 })
            .Call(_ => byTimeCalls++, 50)
            .Label("A", 75);
        var byLabel = Presto.CreateTimeline(new() { Autoplay = false, Defaults = new() { Duration = 100 } })
            .Add(new StyleTarget(), new() { ["TranslateX"] = 100 })
            .Call(_ => byLabelCalls++, 50)
            .Label("A", out var label, 75);

        byTime.Seek(byTime.Labels["A"], muteCallbacks);
        var returned = byLabel.Seek(label, muteCallbacks);

        Assert.Same(byLabel, returned);
        Assert.Equal(byTime.CurrentTime, byLabel.CurrentTime);
        Assert.Equal(byTimeCalls, byLabelCalls);
        Assert.Equal(muteCallbacks ? 0 : 1, byLabelCalls);
    }

    [Fact]
    public void SeekToAnUnknownLabelThrows()
    {
        var tl = Presto.CreateTimeline(new() { Autoplay = false });

        Assert.Throws<KeyNotFoundException>(() => tl.Seek(new TimelineLabel("missing")));
    }

    [Fact]
    public void AChildNeverAutoplaysWhateverItsAutoplaySays()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Autoplay = false })
            .Add(target, new() { ["X"] = 100, Duration = 100, Autoplay = true })
            .Add(new TimerParams { Duration = 100, Autoplay = true });

        Frames.Advance(100, 16);

        Assert.False(TestHelpers.GetChildAtIndex(tl, 0)!.IsScheduled);
        Assert.False(TestHelpers.GetChildAtIndex(tl, 1)!.IsScheduled);
        Assert.Equal(0, TestHelpers.GetChildAtIndex(tl, 1)!.CurrentTime);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void AddingAChildRendersOnlyTheChildrenItCanChainOff()
    {
        var renders = 0;
        Ease counted = t =>
        {
            renders++;
            return t;
        };
        var first = new TestObject { PlainValue = 0 };
        var timeline = Presto.CreateTimeline(new() { Autoplay = false, Defaults = new() { Duration = 100, Ease = Eases.None } })
            .Add(first, new() { ["PlainValue"] = 100, Ease = counted });

        renders = 0;
        for (var i = 0; i < 20; i++)
            timeline.Add(new TestObject(), new() { ["PlainValue"] = 100 });
        Assert.Equal(0, renders);

        timeline.Add(first, new() { ["PlainValue"] = 0 }, 50);
        Assert.NotEqual(0, renders);
        Assert.Equal(50, TestHelpers.GetTweenAtIndex(TestHelpers.GetChildAtIndex(timeline, 21)!, 0)!._fromNumber);
    }

    [Theory]
    [InlineData("Resume")]
    [InlineData("Play")]
    [InlineData("Restart")]
    [InlineData("Reverse")]
    public void PlayingAChildLeavesItToItsTimeline(string control)
    {
        var first = new TestObject { PlainValue = 0 };
        var last = new TestObject { PlainValue = 0 };
        var timeline = Presto.CreateTimeline(new() { Defaults = new() { Duration = 100, Ease = "linear" } })
            .Add(first, new() { ["PlainValue"] = 100 })
            .Add(last, new() { ["PlainValue"] = 100 });
        Frames.Advance(50);
        var child = TestHelpers.GetChildAtIndex(timeline, 0)!;

        _ = control switch
        {
            "Resume" => child.Resume(),
            "Play" => child.Play(),
            "Restart" => child.Restart(),
            _ => child.Reverse(),
        };
        Assert.True(child.Paused);
        Assert.False(child.IsScheduled);
        Assert.Equal(2, TestHelpers.GetChildLength(timeline));

        Frames.Advance(200);
        Assert.True(timeline.Completed);
        Assert.Equal(control == "Reverse" ? 0 : 100, first.PlainValue);
        Assert.Equal(100, last.PlainValue);
        timeline.Remove(first);
        Assert.Equal(1, TestHelpers.GetChildLength(timeline));
    }

    [Fact]
    public void AfterAChildIsAlternatedAddingRendersEveryChild()
    {
        var renders = 0;
        Ease counted = t =>
        {
            renders++;
            return t;
        };
        var timeline = Presto.CreateTimeline(new() { Autoplay = false, Defaults = new() { Duration = 100, Ease = Eases.None } })
            .Add(new TestObject(), new() { ["PlainValue"] = 100, Ease = counted });
        TestHelpers.GetChildAtIndex(timeline, 0)!.Alternate();
        timeline.Add(new TestObject(), new() { ["PlainValue"] = 100 });

        renders = 0;
        timeline.Add(new TestObject(), new() { ["PlainValue"] = 100 });

        Assert.NotEqual(0, renders);
    }

    [Fact]
    public void WithoutCompositionAddingAChildNeitherRendersTheTimelineNorInitializesTheChild()
    {
        static Timeline Build(StyleTarget target, bool composition) =>
            Presto.CreateTimeline(new() { Autoplay = false, Composition = composition, Defaults = new() { Ease = "linear" } })
                .Add(target, new() { Duration = 200, ["TranslateX"] = 100 })
                .Add(target, new() { Duration = 200, ["TranslateX"] = 400 }, 100);
        var composed = new StyleTarget();
        var loose = new StyleTarget();
        var composedTl = Build(composed, true);
        var looseTl = Build(loose, false);

        composedTl.Seek(200);
        looseTl.Seek(200);

        Assert.Equal("225px", composed.TranslateX);
        Assert.Equal("250px", loose.TranslateX);
    }

    [Fact]
    public void PlaybackEaseDefaultsToTheEngineDefaults()
    {
        Presto.Defaults.PlaybackEase = "inQuad";
        var tl = Presto.CreateTimeline(new() { Autoplay = false }).Add(new TimerParams { Duration = 100 });

        tl.Seek(50);

        Assert.Equal(25, tl.IterationTime);
    }

    [Fact]
    public void OnRenderDefaultsToTheEngineDefaults()
    {
        var rendered = new List<Timer>();
        Presto.Defaults.OnRender = rendered.Add;
        var tl = Presto.CreateTimeline(new() { Autoplay = false }).Add(new StyleTarget(), new() { ["X"] = 100, Duration = 100 });

        tl.Seek(50);

        Assert.Contains(tl, rendered);
    }
}
