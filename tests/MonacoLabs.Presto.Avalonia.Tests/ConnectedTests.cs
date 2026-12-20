using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Microsoft.Extensions.Time.Testing;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Connected"/> (CONNECTED-ANIMATIONS-PLAN §6): keyed elements prepare on detach and claim on attach, and
/// anchored ones enter with the flight. Leaving elements are blue, arriving ones red and anchored ones lime, measured in pixels.
/// </summary>
public sealed class ConnectedTests : CompositorTestBase
{
    [AvaloniaFact]
    public void AContentSwapFliesTheArrivingElementFromWhereTheLeavingOneWasDrawn()
    {
        var host = ShowHost(View(Keyed(nameof(AContentSwapFliesTheArrivingElementFromWhereTheLeavingOneWasDrawn), Brushes.Blue), 0, 50));
        var drawn = Extent(host, Colors.Blue)!.Value;

        var arriving = Keyed(nameof(AContentSwapFliesTheArrivingElementFromWhereTheLeavingOneWasDrawn), Brushes.Red, ConnectedRecipes.Held);
        host.Content = View(arriving, 80, 130);
        Tick();

        Assert.Equal(drawn, Box(arriving));
        Assert.Null(LayoutTransition.TakePrepared(nameof(AContentSwapFliesTheArrivingElementFromWhereTheLeavingOneWasDrawn)));
    }

    [AvaloniaFact]
    public void AContentSwapFliesOutOfAScrolledList()
    {
        var scroller = new ScrollViewer
        {
            Height = 200,
            Content = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Children = { new Border { Height = 150 }, Keyed(nameof(AContentSwapFliesOutOfAScrolledList), Brushes.Blue), new Border { Height = 400 } },
            },
        };
        var host = ShowHost(scroller);
        scroller.Offset = new Vector(0, 100);
        Tick();
        var drawn = Extent(host, Colors.Blue)!.Value;

        var arriving = Keyed(nameof(AContentSwapFliesOutOfAScrolledList), Brushes.Red, ConnectedRecipes.Held);
        host.Content = View(arriving, 80, 130);
        Tick();

        Assert.Equal(drawn, Box(arriving));
    }

    [AvaloniaFact]
    public void CoexistingViewsFlyFromTheLiveElementAndLeaveNothingPrepared()
    {
        const string key = nameof(CoexistingViewsFlyFromTheLiveElementAndLeaveNothingPrepared);
        var root = ShowRoot();
        var leaving = View(Keyed(key, Brushes.Blue), 0, 50);
        root.Children.Add(leaving);
        Tick();
        var drawn = Extent(root, Colors.Blue)!.Value;

        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        root.Children.Add(View(arriving, 80, 130));
        Tick();
        root.Children.Remove(leaving);
        Tick();

        Assert.Equal(drawn, Box(arriving));
        Assert.Null(LayoutTransition.TakePrepared(key));
    }

    [AvaloniaFact]
    public void APreparedRectIsTakenWithinThreeSecondsAndExpiresAfter()
    {
        const string key = nameof(APreparedRectIsTakenWithinThreeSecondsAndExpiresAfter);
        var drawn = new Rect(10, 20, 30, 40);
        var time = new FakeTimeProvider();
        LayoutTransition.TimeProvider = time;
        try
        {
            LayoutTransition.Prepare(key, drawn);
            time.Advance(TimeSpan.FromMilliseconds(2999));
            Assert.Equal(drawn, LayoutTransition.TakePrepared(key));

            LayoutTransition.Prepare(key, drawn);
            time.Advance(TimeSpan.FromMilliseconds(3001));
            Assert.Null(LayoutTransition.TakePrepared(key));
        }
        finally
        {
            LayoutTransition.TimeProvider = TimeProvider.System;
        }
    }

    [AvaloniaFact]
    public void AKeyThatNeverReturnsDoesNotAccumulate()
    {
        const string gone = nameof(AKeyThatNeverReturnsDoesNotAccumulate) + "-gone";
        const string fresh = nameof(AKeyThatNeverReturnsDoesNotAccumulate) + "-fresh";
        const string next = nameof(AKeyThatNeverReturnsDoesNotAccumulate) + "-next";
        var drawn = new Rect(10, 20, 30, 40);
        var time = new FakeTimeProvider();
        LayoutTransition.TimeProvider = time;
        try
        {
            LayoutTransition.Prepare(gone, drawn);
            time.Advance(TimeSpan.FromMilliseconds(2000));
            LayoutTransition.Prepare(fresh, drawn);
            time.Advance(TimeSpan.FromMilliseconds(1001));
            LayoutTransition.Prepare(next, drawn);

            Assert.False(LayoutTransition.IsPrepared(gone));
            Assert.Equal(drawn, LayoutTransition.TakePrepared(fresh));
            Assert.Equal(drawn, LayoutTransition.TakePrepared(next));
        }
        finally
        {
            LayoutTransition.TimeProvider = TimeProvider.System;
        }
    }

    [AvaloniaFact]
    public void AFirstLoadWithNothingPreparedAnimatesNothing()
    {
        var arriving = Keyed(nameof(AFirstLoadWithNothingPreparedAnimatesNothing), Brushes.Red, ConnectedRecipes.Held);
        ShowHost(View(arriving, 80, 130));

        Assert.Equal(SlotOf(arriving), Box(arriving));
    }

    [AvaloniaFact]
    public void ChangingTheKeyOfAnAttachedElementDoesNotFly()
    {
        const string key = nameof(ChangingTheKeyOfAnAttachedElementDoesNotFly);
        var root = ShowRoot();
        root.Children.Add(View(Keyed(key, Brushes.Blue), 0, 50));
        var arriving = Keyed(null, Brushes.Red, ConnectedRecipes.Held);
        root.Children.Add(View(arriving, 80, 130));
        Tick();

        Connected.SetKey(arriving, key);
        Tick();

        Assert.Equal(SlotOf(arriving), Box(arriving));
    }

    [AvaloniaFact]
    public void ClearingTheKeyStopsPreparing()
    {
        const string key = nameof(ClearingTheKeyStopsPreparing);
        var leaving = Keyed(key, Brushes.Blue);
        var host = ShowHost(View(leaving, 0, 50));

        Connected.SetKey(leaving, null);
        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        host.Content = View(arriving, 80, 130);
        Tick();

        Assert.Equal(SlotOf(arriving), Box(arriving));
    }

    /// <summary>Halfway through an 80-each-way linear flight the middle element is 40 short of its slot, and the next one flies from there.</summary>
    [AvaloniaFact]
    public void LeavingMidFlightFliesTheNextArrivalFromWhereTheLeavingElementWasDrawn()
    {
        const string key = nameof(LeavingMidFlightFliesTheNextArrivalFromWhereTheLeavingElementWasDrawn);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        host.Content = View(Keyed(key, Brushes.Green, Presto.Build().Duration(800).Ease(Eases.None)), 80, 130);
        Tick();
        Frames.Advance(400);

        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        host.Content = View(arriving, 0, 150);
        Tick();

        var box = Box(arriving);
        Assert.InRange(box.Left, 37, 43);
        Assert.InRange(box.Top, 87, 93);
    }

    [AvaloniaFact]
    public void ChainingOnADefaultLeavesTheDefaultUnchanged()
    {
        var motion = Connected.DefaultMotion.ToParams();
        var anchorMotion = Connected.DefaultAnchorMotion.ToParams();

        Connected.DefaultMotion.Duration(9999);
        Connected.DefaultAnchorMotion.Duration(9999);

        Assert.Equal(motion.Duration, Connected.DefaultMotion.ToParams().Duration);
        Assert.Equal(anchorMotion.Duration, Connected.DefaultAnchorMotion.ToParams().Duration);
    }

    [AvaloniaFact]
    public void AnAnchoredElementAttachedBeforeItsKeyedElementEntersWithTheFlight()
    {
        const string key = nameof(AnAnchoredElementAttachedBeforeItsKeyedElementEntersWithTheFlight);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var anchored = Anchored(key);
        host.Content = new Panel { Children = { anchored, View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130) } };

        AssertEnters(host, anchored);
    }

    [AvaloniaFact]
    public void AnAnchoredElementAttachedAfterItsKeyedElementEntersWithTheFlight()
    {
        const string key = nameof(AnAnchoredElementAttachedAfterItsKeyedElementEntersWithTheFlight);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var anchored = Anchored(key);
        host.Content = new Panel { Children = { View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130), anchored } };

        AssertEnters(host, anchored);
    }

    [AvaloniaFact]
    public void AnAnchoredElementAttachedWithNoLiveFlightShowsNormally()
    {
        const string key = nameof(AnAnchoredElementAttachedWithNoLiveFlightShowsNormally);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var view = View(Keyed(key, Brushes.Red), 80, 130);
        host.Content = view;
        Tick();
        Frames.Advance(600);

        var anchored = Anchored(key);
        view.Children.Add(anchored);
        Tick();

        Assert.Equal(SlotOf(anchored), Extent(host, Colors.Lime));
    }

    [AvaloniaFact]
    public void AnAnchoredElementAttachedAfterAFlightThatDidNotMoveShowsNormally()
    {
        const string key = nameof(AnAnchoredElementAttachedAfterAFlightThatDidNotMoveShowsNormally);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var view = View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 0, 50);
        host.Content = view;
        Tick();

        var anchored = Anchored(key);
        view.Children.Add(anchored);
        Tick();

        Assert.Equal(SlotOf(anchored), Extent(host, Colors.Lime));
    }

    [AvaloniaFact]
    public void DetachingAnAnchoredElementRevertsItsEntrance()
    {
        const string key = nameof(DetachingAnAnchoredElementRevertsItsEntrance);
        var completed = false;
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var anchored = Anchored(key, Presto.Build().Y(from: 24, to: 0).Duration(100).Ease(Eases.None).OnComplete(_ => completed = true));
        var view = new Panel { Children = { View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130), anchored } };
        host.Content = view;
        Tick();
        Assert.True(Extent(host, Colors.Lime)!.Value.Top > SlotOf(anchored).Top + 10, "the entrance did not start");

        view.Children.Remove(anchored);
        Frames.Advance(200);

        Assert.False(completed);
    }

    [AvaloniaFact]
    public void MotionOnAnAnchoredElementOverridesTheDefaultEntrance()
    {
        const string key = nameof(MotionOnAnAnchoredElementOverridesTheDefaultEntrance);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var anchored = Anchored(key, Presto.Build().Y(from: 24, to: 0).Duration(600000).Ease(Eases.None));
        host.Content = new Panel { Children = { View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130), anchored } };
        Tick();

        AssertNear(SlotOf(anchored).Translate(new Vector(0, 24)), Extent(host, Colors.Lime)!.Value);
    }

    [AvaloniaFact]
    public void ACompiledXamlViewFliesItsKeyedElementAndEntersItsAnchoredOne()
    {
        const int id = 17017;
        var leaving = new ConnectedXamlView { DataContext = new ConnectedXamlViewModel(id, new Thickness(0, 50, 0, 0), ConnectedRole.Source) };
        var host = ShowHost(leaving);
        Tick();
        var drawn = Extent(host, Colors.Red)!.Value;
        Assert.Equal(SlotOf(leaving.Caption), Extent(host, Colors.Lime));
        Assert.Equal(SlotOf(leaving.Aside), Extent(host, Colors.Magenta));

        var arriving = new ConnectedXamlView { DataContext = new ConnectedXamlViewModel(id, new Thickness(80, 130, 0, 0), ConnectedRole.Destination) };
        host.Content = arriving;
        Tick();

        Assert.Equal(drawn, Box(arriving.Photo));
        Assert.Equal(ConnectedRole.Destination, Connected.GetRole(arriving.Photo));
        Assert.Same(ConnectedRecipes.Held, Connected.GetMotionOut(arriving.Photo));
        Assert.Null(Extent(host, Colors.Magenta));
        AssertEnters(host, arriving.Caption);
        Assert.Equal(SlotOf(arriving.Aside), Extent(host, Colors.Magenta));
    }

    [AvaloniaFact]
    public void DoesNothingInDesignMode()
    {
        const string key = nameof(DoesNothingInDesignMode);
        var isDesignMode = typeof(Design).GetProperty(nameof(Design.IsDesignMode))!; // The setter is internal.
        Border leaving, arriving, anchored;
        Panel container;
        isDesignMode.SetValue(null, true);
        try
        {
            leaving = Keyed(key, Brushes.Blue);
            Connected.SetMotionOut(leaving, Presto.Build().Loop(2));
            arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held, ConnectedRole.Destination);
            anchored = Anchored(key);
            container = Around(key, Presto.Build().Opacity(from: 0).OnUpdate(_ => { }), View(arriving, 80, 130), anchored);
        }
        finally
        {
            isDesignMode.SetValue(null, false);
        }

        var host = ShowHost(View(leaving, 0, 50));
        host.Content = container;
        Tick();

        Assert.Equal(SlotOf(arriving), Box(arriving));
        Assert.Equal(SlotOf(anchored), Extent(host, Colors.Lime));
    }

    [AvaloniaFact]
    public void AMotionTheElementsRoleCannotCarryThrowsWhereItIsSet()
    {
        const string key = nameof(AMotionTheElementsRoleCannotCarryThrowsWhereItIsSet);
        Assert.Throws<NotSupportedException>(() => Keyed(key, Brushes.Red, Presto.Build().Opacity(to: 0)));
        Assert.Throws<NotSupportedException>(() => Anchored(key, Presto.Build().Opacity(from: 0).OnUpdate(_ => { })));

        var later = new Border();
        Connected.SetMotion(later, Presto.Build().Loop(2));
        Assert.Throws<NotSupportedException>(() => Connected.SetKey(later, key));
        Assert.Throws<NotSupportedException>(() => Around(key, Presto.Build().Opacity(from: 0).OnUpdate(_ => { })));
    }

    [AvaloniaFact]
    public void AMotionOutAFlightCannotCarryThrowsWhereItIsSet()
    {
        const string key = nameof(AMotionOutAFlightCannotCarryThrowsWhereItIsSet);
        var keyed = Keyed(key, Brushes.Red);
        Assert.Throws<NotSupportedException>(() => Connected.SetMotionOut(keyed, Presto.Build().Opacity(to: 0)));

        var later = new Border();
        Connected.SetMotionOut(later, Presto.Build().Loop(2));
        Assert.Throws<NotSupportedException>(() => Connected.SetKey(later, key));
    }

    [AvaloniaFact]
    public void AnUnsetRoleIsBoth() => Assert.Equal(ConnectedRole.Both, Connected.GetRole(new Border()));

    /// <summary>A transitioning host attaches the next view before it detaches the last one, so there the source leaves beside its live destination.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt(bool transitioning)
    {
        var key = $"{nameof(ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt)}-{transitioning}";
        var view = View(Keyed(key, Brushes.Blue, role: ConnectedRole.Source), 0, 50);
        var host = transitioning ? new TransitioningContentControl { PageTransition = null, Content = view } : new ContentControl { Content = view };
        Show(host);
        var drawn = Extent(host, Colors.Blue)!.Value;

        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held, ConnectedRole.Destination);
        host.Content = View(arriving, 80, 130);
        Tick();
        Assert.Equal(drawn, Box(arriving));
        Assert.Null(Extent(host, Colors.Blue));

        var rebuilt = Keyed(key, Brushes.Red, ConnectedRecipes.Held, ConnectedRole.Destination);
        host.Content = View(rebuilt, 0, 150);
        Tick();
        Assert.Equal(SlotOf(rebuilt), Box(rebuilt));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASourceNeverFliesInAndDropsAnyPreparedEntry(bool live)
    {
        var key = $"{nameof(ASourceNeverFliesInAndDropsAnyPreparedEntry)}-{live}";
        var root = ShowRoot();
        var view = View(Keyed(key, Brushes.Blue), 0, 50);
        root.Children.Add(view);
        Tick();
        if (!live) root.Children.Remove(view);

        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held, ConnectedRole.Source);
        var anchored = Anchored(key);
        root.Children.AddRange([anchored, View(arriving, 80, 130)]);
        Tick();

        Assert.Equal(SlotOf(arriving), Box(arriving));
        Assert.Equal(SlotOf(anchored), Extent(root, Colors.Lime));
        Assert.Null(LayoutTransition.TakePrepared(key));
    }

    [AvaloniaFact]
    public void ChangingTheRoleOfAnAttachedElementDoesNotFlyItAndAppliesToItsNextLeaveAndTheNextArrival()
    {
        const string key = nameof(ChangingTheRoleOfAnAttachedElementDoesNotFlyItAndAppliesToItsNextLeaveAndTheNextArrival);
        var root = ShowRoot();
        var first = View(Keyed(key, Brushes.Green), 0, 50);
        var changed = Keyed(key, Brushes.Blue, ConnectedRecipes.Held, ConnectedRole.Source);
        root.Children.AddRange([first, View(changed, 80, 130)]);
        Tick();

        Connected.SetRole(changed, ConnectedRole.Destination);
        Tick();
        Assert.Equal(SlotOf(changed), Extent(root, Colors.Blue));

        root.Children.Remove(first);
        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        root.Children.Add(View(arriving, 0, 150));
        Tick();
        Assert.Equal(SlotOf(arriving), Box(arriving));

        Connected.SetRole(arriving, ConnectedRole.Destination);
        root.Children.Clear();
        Assert.False(LayoutTransition.IsPrepared(key));
    }

    /// <summary>Only the motion under test holds the flight at its start; every motion it outranks, and the leaving element's own, would have landed.</summary>
    [AvaloniaTheory]
    [InlineData(true, "Motion")]
    [InlineData(true, "MotionOut")]
    [InlineData(true, "DefaultMotion")]
    [InlineData(false, "Motion")]
    [InlineData(false, "MotionOut")]
    [InlineData(false, "DefaultMotion")]
    public void AFlightTakesTheArrivingMotionThenTheLeavingMotionOutThenTheDefault(bool live, string held)
    {
        var key = $"{nameof(AFlightTakesTheArrivingMotionThenTheLeavingMotionOutThenTheDefault)}-{live}-{held}";
        var quick = Presto.Build().Duration(50);
        var defaultMotion = Connected.DefaultMotion;
        Connected.DefaultMotion = held == "DefaultMotion" ? ConnectedRecipes.Held : quick;
        try
        {
            var leaving = Keyed(key, Brushes.Blue, quick);
            Connected.SetMotionOut(leaving, held switch { "Motion" => quick, "MotionOut" => ConnectedRecipes.Held, _ => null });
            var root = ShowRoot();
            var view = View(leaving, 0, 50);
            root.Children.Add(view);
            Tick();
            var drawn = Extent(root, Colors.Blue)!.Value;

            if (!live) root.Children.Remove(view);
            var arriving = Keyed(key, Brushes.Red, held == "Motion" ? ConnectedRecipes.Held : null);
            root.Children.Add(View(arriving, 80, 130));
            Pump(() => false, 80);

            AssertNear(drawn, Box(arriving));
        }
        finally
        {
            Connected.DefaultMotion = defaultMotion;
        }
    }

    [AvaloniaFact]
    public void ChangingTheMotionOutAfterTheElementLeftDoesNotChangeTheFlight()
    {
        const string key = nameof(ChangingTheMotionOutAfterTheElementLeftDoesNotChangeTheFlight);
        var motionOut = ConnectedRecipes.Held.Clone();
        var leaving = Keyed(key, Brushes.Blue);
        Connected.SetMotionOut(leaving, motionOut);
        var host = ShowHost(View(leaving, 0, 50));
        var drawn = Extent(host, Colors.Blue)!.Value;

        host.Content = null;
        Tick();
        motionOut.Duration(50);
        var arriving = Keyed(key, Brushes.Red);
        host.Content = View(arriving, 80, 130);
        Pump(() => false, 80);

        AssertNear(drawn, Box(arriving));
    }

    [AvaloniaFact]
    public void AFlightAndItsEntrancesCarryTheConnectedOrigin()
    {
        const string key = nameof(AFlightAndItsEntrancesCarryTheConnectedOrigin);
        List<Timer> created = [];
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        Presto.Engine.Diagnostics.Enabled = true;
        Presto.Engine.Diagnostics.TimerCreated += created.Add;
        try
        {
            host.Content = new Panel { Children = { View(Keyed(key, Brushes.Red), 80, 130), Anchored(key), Around(key, null, Bar(0, 0)) } };
            Tick();

            Assert.Equal(3, created.Count);
            Assert.All(created, timer => Assert.Equal("Connected", timer.Origin));
        }
        finally
        {
            Presto.Engine.Diagnostics.TimerCreated -= created.Add;
        }
    }

    [AvaloniaFact]
    public void AnAnchorLeftUnderTheKeyDoesNotKeepTheFlownElementAlive()
    {
        const string key = nameof(AnAnchorLeftUnderTheKeyDoesNotKeepTheFlownElementAlive);
        var host = new ContentControl { Content = View(Keyed(key, Brushes.Blue), 0, 50) };
        ShowRoot().Children.AddRange([host, Anchored(key)]);

        var flown = FlyAndLeave(host, key);
        Pump(() => false, 10);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(flown.TryGetTarget(out _), "the registry kept the flight's control alive");
    }

    [AvaloniaFact]
    public void AKeyedElementDetachedBeforeItsFirstLayoutPassPreparesNothing()
    {
        const string key = nameof(AKeyedElementDetachedBeforeItsFirstLayoutPassPreparesNothing);
        var root = ShowRoot();
        var view = View(Keyed(key, Brushes.Blue), 0, 50);

        root.Children.Add(view);
        root.Children.Remove(view);

        Assert.Null(LayoutTransition.TakePrepared(key));
    }

    [AvaloniaFact]
    public void FlightsAndEntrancesRegisterWithTheAmbientScope()
    {
        const string key = nameof(FlightsAndEntrancesRegisterWithTheAmbientScope);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        var anchored = Anchored(key, Presto.Build().Y(from: 24, to: 0).Duration(600000).Ease(Eases.None));
        var scope = new Scope();
        var part = Bar(0, 0);
        scope.Execute(_ =>
        {
            host.Content = new Panel { Children = { View(arriving, 80, 130), anchored, Around(key, Presto.Build().Opacity(from: 0).Duration(600000), part) } };
            ((Window)TopLevel.GetTopLevel(host)!).UpdateLayout();
        });
        Tick();
        Assert.NotEqual(SlotOf(arriving), Box(arriving));
        Assert.NotEqual(SlotOf(anchored), Extent(host, Colors.Lime));
        Assert.Single(Holders(part));

        scope.Revert();
        Tick();

        Assert.Equal(SlotOf(arriving), Box(arriving));
        Assert.Equal(SlotOf(anchored).Union(SlotOf(part)), Extent(host, Colors.Lime));
    }

    [AvaloniaFact]
    public void AnUnsetDefaultMotionLasts500MsWithOutQuint()
    {
        var border = new Border();
        var animation = Presto.Animate(border, Connected.DefaultMotion.X(100).ToParams() with { Autoplay = false });

        animation.Seek(150);

        Assert.Equal(500, animation.Duration);
        Assert.Equal(0, animation._delay);
        Assert.Equal(100 * Eases.OutQuint(.3), X(border), 1e-6);
    }

    [AvaloniaFact]
    public void AnUnsetDefaultAnchorMotionRisesAndFadesInAfterADelayWithOutQuart()
    {
        var border = new Border();
        var animation = Presto.Animate(border, Connected.DefaultAnchorMotion.ToParams() with { Autoplay = false });

        animation.Seek(0);
        Assert.Equal(24d, PrestoAvalonia.Get(border, "Y"));
        Assert.Equal(0, border.Opacity);

        animation.Seek(200);

        Assert.Equal(400, animation.Duration);
        Assert.Equal(150, animation._delay);
        Assert.Equal(24 * (1 - Eases.OutQuart(.5)), (double)PrestoAvalonia.Get(border, "Y")!, 1e-6);
        Assert.Equal(Eases.OutQuart(.5), border.Opacity, 1e-6);
    }

    /// <summary>The title bar holds a flight under a key of its own two levels down, so it is split although the container names the ring's key.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AContainerEntersAllButTheBranchesThatFlyAsOneBatchInVisualTreeOrder(bool templated)
    {
        var key = $"{nameof(AContainerEntersAllButTheBranchesThatFlyAsOneBatchInVisualTreeOrder)}-{templated}";
        var host = ShowHost(new Panel { Children = { View(Keyed(key, Brushes.Blue), 0, 50), View(Keyed($"{key}-word", Brushes.Green), 0, 80), View(Keyed($"{key}-still", Brushes.Yellow), 0, 110) } });

        var ring = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        var word = Keyed($"{key}-word", Brushes.Green, ConnectedRecipes.Held);
        var (menu, close, aside) = (Bar(100, 0), Bar(100, 25), new Panel { Children = { Bar(100, 50) } });
        var still = View(Keyed($"{key}-still", Brushes.Yellow, ConnectedRecipes.Held), 0, 110);
        var title = new Panel { Children = { menu, new Panel { Children = { View(word, 40, 180) } }, close } };
        var body = new Panel { Children = { View(ring, 80, 130), aside, still } };
        Dictionary<object, (int Index, int Total)> parts = [];
        var motion = Presto.Build().Opacity(from: 0).Duration(600000).Delay(new FunctionValue((part, i, total) =>
        {
            parts[part!] = (i, total);
            return 0;
        }));
        host.Content = Around(key, motion, title, templated ? Templated(body) : body);
        Tick();

        Assert.Equal([(menu, (0, 4)), (close, (1, 4)), (aside, (2, 4)), (still, (3, 4))], parts.OrderBy(part => part.Value.Index).Select(part => ((Control)part.Key, part.Value)));
        Assert.Same(Assert.Single(Holders(menu)), Assert.Single(Holders(still)));
        Assert.Null(Extent(host, Colors.Lime));
        Assert.Equal(new Rect(0, 50, 40, 20), Box(ring));
        Assert.Equal(new Rect(0, 80, 40, 20), Extent(host, Colors.Green));
    }

    [AvaloniaFact]
    public void AStaggerCascadesTheParts()
    {
        const string key = nameof(AStaggerCascadesTheParts);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var (first, second) = (Bar(100, 20), Bar(100, 60));
        host.Content = Around(key, Presto.Build().Opacity(from: 0).Duration(50).Delay(Presto.Stagger(400)), first, View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130), second);

        Play(200);
        Assert.Equal(SlotOf(first), Extent(host, Colors.Lime));

        Play(400);
        Assert.Equal(SlotOf(first).Union(SlotOf(second)), Extent(host, Colors.Lime));
    }

    [AvaloniaFact]
    public void PartsWithNoMotionOnTheContainerPlayTheDefaultEntranceFromTheFirstFrame()
    {
        const string key = nameof(PartsWithNoMotionOnTheContainerPlayTheDefaultEntranceFromTheFirstFrame);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var part = Bar(100, 20);
        host.Content = Around(key, null, Templated(new Panel { Children = { part, View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130) } }));

        AssertEnters(host, part);
    }

    /// <summary>A from-only fade ends at the opacity it starts over, which a running entrance of the part's own has just set to 0.</summary>
    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void TheBatchReplacesThePresenceArrivalOfAPart(AnimationThread thread)
    {
        var key = $"{nameof(TheBatchReplacesThePresenceArrivalOfAPart)}-{thread}";
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var part = Bar(100, 20);
        Presence.SetArrive(part, Presto.Build().X(from: 10).Opacity(from: 0).Duration(300));
        var container = Around(key, null, View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130), part);
        PrestoAvalonia.SetThread(container, thread);
        host.Content = container;

        AssertEnters(host, part);
        Assert.Equal(0, X(part));
    }

    [AvaloniaFact]
    public void TheBatchReplacesTheEntranceOfAnAnchoredPart()
    {
        const string key = nameof(TheBatchReplacesTheEntranceOfAnAnchoredPart);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var part = Anchored(key);
        host.Content = Around(key, null, View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130), part);

        AssertEnters(host, part);
    }

    [AvaloniaFact]
    public void AContainerWithNoFlightInFlightShowsNormallyAndARebuiltChildDoesNotReplayIt()
    {
        const string key = nameof(AContainerWithNoFlightInFlightShowsNormallyAndARebuiltChildDoesNotReplayIt);
        var part = Bar(100, 20);
        var pages = new ContentControl { Content = View(Keyed(key, Brushes.Blue), 0, 50) };
        var host = ShowHost(Around(key, null, part, pages));
        Assert.Equal(SlotOf(part), Extent(host, Colors.Lime));

        var ring = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        pages.Content = View(ring, 80, 130);
        Tick();

        Assert.NotEqual(SlotOf(ring), Box(ring));
        Assert.Equal(SlotOf(part), Extent(host, Colors.Lime));
    }

    /// <summary>Templated content attaches after the container, so there the container hears of the layout pass before the flight does.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AContainerWhoseFlightDidNotMoveShowsNormally(bool templated)
    {
        var key = $"{nameof(AContainerWhoseFlightDidNotMoveShowsNormally)}-{templated}";
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var part = Bar(100, 20);
        var ring = View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 0, 50);
        host.Content = Around(key, null, part, templated ? Templated(ring) : ring);
        Tick();

        Assert.Equal(SlotOf(part), Extent(host, Colors.Lime));
    }

    [AvaloniaFact]
    public void AContainerWhoseFlightIsInstantShowsNormally()
    {
        const string key = nameof(AContainerWhoseFlightIsInstantShowsNormally);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var part = Bar(100, 20);
        var ring = Keyed(key, Brushes.Red, Presto.Build().Duration(0));
        host.Content = Around(key, null, part, View(ring, 80, 130));
        Tick();

        Assert.Equal(SlotOf(ring), Box(ring));
        Assert.Equal(SlotOf(part), Extent(host, Colors.Lime));
    }

    [AvaloniaTheory]
    [InlineData("clear")]
    [InlineData("change")]
    [InlineData("detach")]
    public void ClearingOrChangingAnchorAroundOrDetachingTheContainerRevertsTheBatch(string how)
    {
        var key = $"{nameof(ClearingOrChangingAnchorAroundOrDetachingTheContainerRevertsTheBatch)}-{how}";
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var part = Bar(100, 20);
        var container = Around(key, Presto.Build().Y(from: 24).Opacity(from: 0).Duration(600000), View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130), part);
        host.Content = container;
        Tick();
        Assert.Null(Extent(host, Colors.Lime));

        if (how == "detach") host.Content = null;
        else Connected.SetAnchorAround(container, how == "change" ? $"{key}-other" : null);

        Assert.Empty(Holders(part));
        if (how == "detach")
        {
            container.Children.Remove(part);
            host.Content = part;
        }
        Tick();
        Assert.Equal(SlotOf(part), Extent(host, Colors.Lime));
    }

    [AvaloniaFact]
    public void APartThatLeavesMidBatchIsRevertedWhileTheOthersPlayOn()
    {
        const string key = nameof(APartThatLeavesMidBatchIsRevertedWhileTheOthersPlayOn);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var (stays, leaves) = (Bar(100, 20), Bar(100, 60));
        var container = Around(key, Presto.Build().Opacity(from: 0).Duration(600000), View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130), stays, leaves);
        var elsewhere = new Panel();
        host.Content = new Panel { Children = { container, elsewhere } };
        Tick();
        Assert.Null(Extent(host, Colors.Lime));

        container.Children.Remove(leaves);

        Assert.Empty(Holders(leaves));
        Assert.NotEmpty(Holders(stays));
        elsewhere.Children.Add(leaves);
        Tick();
        Assert.Equal(SlotOf(leaves), Extent(host, Colors.Lime));
    }

    [AvaloniaFact]
    public void AFinishedBatchDoesNotKeepAPartThatLeftTheContainerAlive()
    {
        const string key = nameof(AFinishedBatchDoesNotKeepAPartThatLeftTheContainerAlive);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var stays = Bar(100, 20);
        var left = EnterAndLeave(host, key, stays);
        Pump(() => false, 10);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(left.TryGetTarget(out _), "the batch kept the part alive");
        Assert.NotEmpty(Holders(stays));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference<Border> EnterAndLeave(ContentControl host, string key, Border stays)
    {
        var part = Bar(100, 60);
        var pages = new ContentControl { Content = new Panel { Children = { part, View(Keyed(key, Brushes.Red, Presto.Build().Duration(50)), 80, 130) } } };
        host.Content = Around(key, Presto.Build().Opacity(from: 0).Duration(50), stays, pages);
        Play(100);
        Assert.Equal(SlotOf(stays).Union(SlotOf(part)), Extent(host, Colors.Lime));
        pages.Content = null;
        Tick();
        return new(part);
    }

    /// <summary>The list is taken out while the reader shows, as in a compact layout, so every row prepares its key and claims it back.</summary>
    [AvaloniaFact]
    public void AReaderOpenedFromAVirtualizedRowAndClosedMidFlightFliesBackFromWhereItWasDrawnAndLeavesNothingLive()
    {
        const string key = nameof(AReaderOpenedFromAVirtualizedRowAndClosedMidFlightFliesBackFromWhereItWasDrawnAndLeavesNothingLive);
        var flight = Presto.Build().Duration(400).Ease(Eases.None);
        var list = VirtualizedList(["red", .. Enumerable.Range(0, 50).Select(i => $"row{i}")]);
        list.ContainerPrepared += (_, e) =>
        {
            Connected.SetMotion(e.Container, flight);
            Connected.SetKey(e.Container, $"{key}-{e.Container.DataContext}");
        };
        var host = ShowHost(list);
        var (avatar, first, second) = (Keyed($"{key}-red", Brushes.Red, flight), Bar(100, 20), Bar(100, 60));
        var reader = Around($"{key}-red", Presto.Build().Y(from: 24).Opacity(from: 0).Duration(300).Delay(Presto.Stagger(50)), View(avatar, 80, 130), first, second);

        host.Content = reader;
        Play(200);
        var drawn = Box(host);
        Assert.InRange(drawn.Top, 40, 100);
        Assert.NotEmpty(Holders(first));
        host.Content = list;
        Tick();

        AssertNear(drawn, Box(host));
        Assert.All([first, second], part => Assert.Empty(Holders(part)));

        Play(600);
        Assert.Equal(new Rect(0, 0, 40, 20), Box(host));
        Assert.All(list.GetRealizedContainers(), container =>
        {
            Assert.Equal(SlotOf(container), LayoutTransition.MeasureDrawn(container));
            Assert.NotEqual(true, LayoutTransition.Live(container)?.InFlight);
            AssertNothingLeft(container);
        });

        host.Content = reader;
        Play(600);
        Assert.Equal(SlotOf(avatar), Box(host));
        Assert.Equal(SlotOf(first).Union(SlotOf(second)), Extent(host, Colors.Lime));
    }

    /// <summary>A panel whose children enter around the flight of <paramref name="key"/>.</summary>
    private static Panel Around(string key, AnimationBuilder? motion, params Control[] children)
    {
        var container = new Panel();
        container.Children.AddRange(children);
        Connected.SetMotion(container, motion);
        Connected.SetAnchorAround(container, key);
        return container;
    }

    /// <summary>A host that builds <paramref name="view"/> from a template while it is measured, after its container has attached.</summary>
    private static ContentControl Templated(Control view) => new() { Content = "page", ContentTemplate = new FuncDataTemplate<string>((_, _) => view) };

    private static Border Bar(double x, double y) => new()
    {
        Background = Brushes.Lime,
        Width = 40,
        Height = 20,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new Thickness(x, y, 0, 0),
    };

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference<Border> FlyAndLeave(ContentControl host, string key)
    {
        var arriving = Keyed(key, Brushes.Red, Presto.Build().Duration(50));
        host.Content = View(arriving, 80, 130);
        Tick();
        Frames.Advance(100);
        host.Content = null;
        Tick();
        return new(arriving);
    }

    /// <summary>The default entrance holds the element transparent through its delay, then brings it to rest in its slot.</summary>
    private static void AssertEnters(Visual host, Control anchored)
    {
        Tick();
        Assert.Null(Extent(host, Colors.Lime));
        Assert.True(Pump(() => Extent(host, Colors.Lime) == SlotOf(anchored)), "the anchored element did not come to rest");
    }

    private static Border Anchored(string key, AnimationBuilder? motion = null)
    {
        var border = Bar(100, 20);
        Connected.SetAnchor(border, key);
        Connected.SetMotion(border, motion);
        return border;
    }

    private static Border Keyed(string? key, IBrush brush, AnimationBuilder? motion = null, ConnectedRole role = ConnectedRole.Both)
    {
        var border = new Border { Background = brush, Width = 40, Height = 20 };
        Connected.SetKey(border, key);
        Connected.SetMotion(border, motion);
        Connected.SetRole(border, role);
        return border;
    }

    private static Panel View(Border element, double x, double y)
    {
        element.HorizontalAlignment = HorizontalAlignment.Left;
        element.VerticalAlignment = VerticalAlignment.Top;
        element.Margin = new Thickness(x, y, 0, 0);
        return new Panel { Children = { element } };
    }

    private static ContentControl ShowHost(Control view)
    {
        var host = new ContentControl { Content = view };
        Show(host);
        return host;
    }

    private static Panel ShowRoot()
    {
        var root = new Panel();
        Show(root);
        return root;
    }

    private static new void Show(Control content)
    {
        new Window { Content = content, Background = Brushes.White, Width = 160, Height = 220 }.Show();
        Tick();
    }

    /// <summary>Held flights still creep a fraction of a pixel per second of compositor time, which antialiasing shows at the edges.</summary>
    private static void AssertNear(Rect expected, Rect actual)
    {
        Assert.InRange(actual.Left, expected.Left - 1, expected.Left + 1);
        Assert.InRange(actual.Top, expected.Top - 1, expected.Top + 1);
    }
}
