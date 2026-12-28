using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Microsoft.Extensions.Time.Testing;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Connected"/> (CONNECTED-ANIMATIONS-PLAN §6): keyed elements prepare as they leave and claim as they arrive, and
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
    public void AFlightInARightToLeftWindowStartsWhereTheElementWasDrawn()
    {
        const string key = nameof(AFlightInARightToLeftWindowStartsWhereTheElementWasDrawn);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 10, 50));
        WindowOf(host).FlowDirection = FlowDirection.RightToLeft;
        Tick();
        var drawn = Extent(host, Colors.Blue)!.Value;
        Assert.Equal(new Rect(110, 50, 40, 20), drawn);

        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        host.Content = View(arriving, 80, 130);
        Tick();

        Assert.Equal(drawn, Box(arriving));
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
    public void AKeyedElementFliesOnlyFromAnElementOrEntryOfItsOwnWindow()
    {
        const string key = nameof(AKeyedElementFliesOnlyFromAnElementOrEntryOfItsOwnWindow);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var drawn = Extent(host, Colors.Blue)!.Value;
        var elsewhere = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        Show(View(elsewhere, 80, 130));

        host.Content = null;
        Tick();
        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        host.Content = View(arriving, 80, 130);
        Tick();

        Assert.Equal(SlotOf(elsewhere), Box(elsewhere));
        Assert.Equal(drawn, Box(arriving));
    }

    [AvaloniaFact]
    public void AFlightPlaysOnlyTheEntrancesOfItsOwnWindow()
    {
        const string key = nameof(AFlightPlaysOnlyTheEntrancesOfItsOwnWindow);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var (present, presentElsewhere) = (Anchored(key), Anchored(key));
        var elsewhere = ShowRoot();
        elsewhere.Children.Add(presentElsewhere);
        Tick();

        var view = new Panel { Children = { present, View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130) } };
        host.Content = view;
        Tick();
        var (arriving, arrivingElsewhere) = (Anchored(key), Anchored(key));
        var (part, partElsewhere) = (Bar(100, 60), Bar(100, 60));
        view.Children.AddRange([arriving, Around(key, null, part)]);
        elsewhere.Children.AddRange([arrivingElsewhere, Around(key, null, partElsewhere)]);
        Tick();

        Assert.All([present, arriving, part], entered => Assert.NotEmpty(Holders(entered)));
        Assert.All([presentElsewhere, arrivingElsewhere, partElsewhere], stayed => Assert.Empty(Holders(stayed)));

        elsewhere.Children.Add(View(Keyed(key, Brushes.Blue), 0, 50));
        Tick();
        elsewhere.Children.Add(View(Keyed(key, Brushes.Red), 0, 50));
        Tick();
        var late = Anchored(key);
        view.Children.Add(late);

        Assert.NotEmpty(Holders(late));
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

    /// <summary>A fifth of the way through an 80-each-way flight, X has eased out about halfway while Y has barely left.</summary>
    [AvaloniaFact]
    public void AnArcFlightLeadsWithXAndPassesTheSharedElementRules()
    {
        const string key = nameof(AnArcFlightLeadsWithXAndPassesTheSharedElementRules);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var arriving = Keyed(key, Brushes.Red, Recipes.ArcFlight(800));
        host.Content = View(arriving, 80, 130);
        Play(160);

        var box = Box(arriving);
        Assert.InRange(box.Left, 80 * Eases.OutCubic(.2) - 4, 80 * Eases.OutCubic(.2) + 4);
        Assert.InRange(box.Top, 50, 50 + 80 * Eases.InOutCubic(.2) + 2);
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
        if (!live)
            root.Children.Remove(view);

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

            if (!live)
                root.Children.Remove(view);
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

    [AvaloniaFact]
    public void UnderReducedMotionTheDefaultFlightIsInstantAndTheDefaultEntranceAShortFade()
    {
        Presto.Defaults.ReducedMotion = true;
        var flight = LayoutMotion.From(Connected.DefaultMotion);
        var border = new Border();
        var entrance = Presto.Animate(border, Connected.DefaultAnchorMotion.ToParams() with { Autoplay = false });

        entrance.Seek(0);

        Assert.Equal((0, 0), (flight.Duration, flight.Delay));
        Assert.Equal((Recipes.Tokens.Short, 0), (entrance.Duration, entrance._delay));
        Assert.Equal(0, border.Opacity);
        Assert.Null(border.RenderTransform);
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
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AContainerWhoseFlightDidNotMoveShowsNormally(bool templated, bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var key = $"{nameof(AContainerWhoseFlightDidNotMoveShowsNormally)}-{templated}-{reduced}";
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var part = Bar(100, 20);
        var ring = View(Keyed(key, Brushes.Red, reduced ? null : ConnectedRecipes.Held), 0, 50);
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
    [InlineData(false)]
    [InlineData(true)]
    public void UnderReducedMotionAnAnchorAndAContainersPartsFadeAroundAFlightThatLandsAtOnce(bool templated)
    {
        Presto.Defaults.ReducedMotion = true;
        var key = $"{nameof(UnderReducedMotionAnAnchorAndAContainersPartsFadeAroundAFlightThatLandsAtOnce)}-{templated}";
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var ring = Keyed(key, Brushes.Red);
        var view = View(ring, 80, 130);
        var (anchored, part) = (Anchored(key), Bar(100, 60));
        host.Content = new Panel { Children = { anchored, Around(key, null, part, templated ? Templated(view) : view) } };
        Tick();

        Assert.Equal(SlotOf(ring), Box(ring));
        Assert.Null(Extent(host, Colors.Lime));
        Assert.Empty(Holders(ring));
        Assert.True(Pump(() => Extent(host, Colors.Lime) == SlotOf(anchored).Union(SlotOf(part))), "the entrances did not come to rest");
    }

    [AvaloniaTheory]
    [InlineData(130, true)]
    [InlineData(50, false)]
    public void AnAnchorArrivingRightAfterAReducedFlightLandedEntersOnlyIfItMoved(double y, bool enters)
    {
        Presto.Defaults.ReducedMotion = true;
        var key = $"{nameof(AnAnchorArrivingRightAfterAReducedFlightLandedEntersOnlyIfItMoved)}-{y}";
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var ring = Keyed(key, Brushes.Red);
        var view = View(ring, 0, y);
        host.Content = view;
        var anchored = Anchored(key);
        ring.LayoutUpdated += Join;
        Tick();

        Assert.Equal(enters, Holders(anchored).Count == 1);

        void Join(object? sender, EventArgs e)
        {
            ring.LayoutUpdated -= Join;
            view.Children.Add(anchored);
        }
    }

    [AvaloniaFact]
    public void AnAnchorOrAContainerThatArrivesAfterAReducedFlightLandedShowsNormally()
    {
        Presto.Defaults.ReducedMotion = true;
        const string key = nameof(AnAnchorOrAContainerThatArrivesAfterAReducedFlightLandedShowsNormally);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var view = View(Keyed(key, Brushes.Red), 80, 130);
        host.Content = view;
        Tick();

        var (anchored, part) = (Anchored(key), Bar(100, 60));
        view.Children.AddRange([anchored, Around(key, null, part)]);
        Tick();

        Assert.Equal(SlotOf(anchored).Union(SlotOf(part)), Extent(host, Colors.Lime));
    }

    [AvaloniaFact]
    public void AReducedFormWithADurationFliesAndThePartsEnterAroundIt()
    {
        Presto.Defaults.ReducedMotion = true;
        const string key = nameof(AReducedFormWithADurationFliesAndThePartsEnterAroundIt);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var part = Bar(100, 20);
        var ring = Keyed(key, Brushes.Red, Presto.Build().Duration(100).WhenReduced(reduced => reduced.Duration(600000).Ease(Eases.None)));
        host.Content = Around(key, null, part, View(ring, 80, 130));

        AssertEnters(host, part);
        AssertNear(new Rect(0, 50, 40, 20), Box(ring));
    }

    [AvaloniaFact]
    public void ABatchLeavesTheSparePresenterOfATransitioningContentControlAloneForALaterSwap()
    {
        const string key = nameof(ABatchLeavesTheSparePresenterOfATransitioningContentControlAloneForALaterSwap);
        var host = ShowHost(View(Keyed(key, Brushes.Blue), 0, 50));
        var pages = new TransitioningContentControl { PageTransition = null, Content = View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130) };
        var part = Bar(100, 20);
        host.Content = Around(key, Presto.Build().Opacity(from: 0).Duration(600000), part, pages);
        Tick();
        var spare = pages.GetVisualDescendants().OfType<ContentPresenter>().Single(presenter => !presenter.IsVisible);
        Assert.Single(Holders(part));
        Assert.Empty(Holders(spare));

        var next = Bar(100, 60);
        pages.Content = next;
        Tick();

        Assert.True(spare.IsVisible);
        Assert.Equal(SlotOf(next), Extent(host, Colors.Lime));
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

        if (how == "detach")
            host.Content = null;
        else
            Connected.SetAnchorAround(container, how == "change" ? $"{key}-other" : null);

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

    [AvaloniaFact]
    public void AContainerShownInPlaceAgainKeepsOneHandlerPerPart()
    {
        const string key = nameof(AContainerShownInPlaceAgainKeepsOneHandlerPerPart);
        var list = View(Keyed(key, Brushes.Blue), 0, 50);
        var part = Bar(100, 20);
        var reader = Around(key, null, View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130), part);
        reader.IsVisible = false;
        ShowRoot().Children.AddRange([list, reader]);
        Tick();
        Assert.Null(DetachHandlers(part));

        for (var i = 0; i < 3; i++)
        {
            (list.IsVisible, reader.IsVisible) = (false, true);
            Tick();
            Assert.Single(DetachHandlers(part)!.GetInvocationList());

            (list.IsVisible, reader.IsVisible) = (true, false);
            Assert.Null(DetachHandlers(part));
            Tick();
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = nameof(Visual.DetachedFromVisualTree))]
    private static extern ref EventHandler<VisualTreeAttachmentEventArgs>? DetachHandlers(Visual visual);

    /// <summary>The list is taken out while the reader shows, as in a compact layout, so every row prepares its key, and the opened one claims it from the reader.</summary>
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

    /// <summary>Whichever of the two is flipped first decides the path: the leaving view is still live, or it has just prepared its key.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AListAndAReaderThatStayInTheTreeFlyBothWaysWhicheverIsFlippedFirst(bool showFirst)
    {
        var key = $"{nameof(AListAndAReaderThatStayInTheTreeFlyBothWaysWhicheverIsFlippedFirst)}-{showFirst}";
        var list = VirtualizedList([.. Items(10), "red", .. Items(30)], decorate: row => KeyRed(row, key));
        // The theme clips a flight to the row's container.
        list.Styles.Add(new Style(x => x.OfType<ListBoxItem>()) { Setters = { new Setter(Visual.ClipToBoundsProperty, false) } });
        var avatar = Keyed(key, Brushes.Red, Presto.Build().Duration(100).Ease(Eases.None));
        var reader = View(avatar, 80, 60);
        reader.IsVisible = false;
        var root = ShowRoot();
        root.Children.AddRange([list, reader]);
        Tick();
        ScrollTo(list, 180);
        var row = new Rect(0, 20, 40, 20);
        Assert.Equal(row, Box(root));

        Flip(list, reader);
        AssertNear(row, Box(root));
        Play(200);
        Assert.Equal(SlotOf(avatar), Box(root));

        Flip(reader, list);
        Assert.Equal(SlotOf(avatar), Box(root));
        Assert.Equal(new Vector(0, 180), list.Scroll!.Offset);
        Assert.False(LayoutTransition.IsPrepared(key));

        void Flip(Control from, Control to)
        {
            if (showFirst)
                to.IsVisible = true;
            from.IsVisible = false;
            Assert.Equal(!showFirst, LayoutTransition.IsPrepared(key));
            to.IsVisible = true;
            Tick();
        }
    }

    [AvaloniaFact]
    public void AHiddenElementIsNoSourceAndLeavesTheKeyToOthersEvenAsItDetaches()
    {
        const string key = nameof(AHiddenElementIsNoSourceAndLeavesTheKeyToOthersEvenAsItDetaches);
        var hidden = new Panel { Children = { View(Keyed(key, Brushes.Blue), 0, 50) } };
        var root = ShowRoot();
        root.Children.Add(hidden);
        Tick();
        hidden.IsVisible = false;
        Assert.NotNull(LayoutTransition.TakePrepared(key));

        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        var view = View(arriving, 80, 130);
        root.Children.Add(view);
        Tick();
        var slot = SlotOf(arriving);
        Assert.Equal(slot, Box(arriving));

        root.Children.Remove(view);
        hidden.Children.Clear();
        Assert.Equal(slot, LayoutTransition.TakePrepared(key));
    }

    [AvaloniaFact]
    public void AnElementAttachedHiddenArrivesWhenFirstShown()
    {
        const string key = nameof(AnElementAttachedHiddenArrivesWhenFirstShown);
        var root = ShowRoot();
        root.Children.Add(View(Keyed(key, Brushes.Blue), 0, 50));
        var arriving = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        var view = View(arriving, 80, 130);
        view.IsVisible = false;
        root.Children.Add(view);
        Tick();
        Assert.Null(LayoutTransition.Live(arriving));

        view.IsVisible = true;
        Tick();

        Assert.Equal(new Rect(0, 50, 40, 20), Box(arriving));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEntranceIsRevertedWhenHiddenAndReplaysWhenShownAgain(bool around)
    {
        var key = $"{nameof(AnEntranceIsRevertedWhenHiddenAndReplaysWhenShownAgain)}-{around}";
        var list = View(Keyed(key, Brushes.Blue), 0, 50);
        var avatar = View(Keyed(key, Brushes.Red, ConnectedRecipes.Held), 80, 130);
        var part = around ? Bar(100, 20) : Anchored(key);
        var reader = around ? Around(key, null, avatar, part) : new Panel { Children = { avatar, part } };
        reader.IsVisible = false;
        var root = ShowRoot();
        root.Children.AddRange([list, reader]);
        Tick();

        for (var i = 0; i < 2; i++)
        {
            (list.IsVisible, reader.IsVisible) = (false, true);
            Tick();
            Assert.NotEmpty(Holders(part));
            AssertEnters(root, part);

            (list.IsVisible, reader.IsVisible) = (true, false);
            Assert.Empty(Holders(part));
            Tick();
        }
    }

    [AvaloniaFact]
    public void AnElementShownAgainWithNoCounterpartDiscardsItsOwnEntryAndDoesNotFly()
    {
        const string key = nameof(AnElementShownAgainWithNoCounterpartDiscardsItsOwnEntryAndDoesNotFly);
        var element = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        var view = View(element, 0, 50);
        ShowRoot().Children.Add(view);
        Tick();

        view.IsVisible = false;
        Assert.True(LayoutTransition.IsPrepared(key));
        element.Margin = new Thickness(80, 130, 0, 0);
        view.IsVisible = true;
        Tick();

        Assert.Equal(SlotOf(element), Box(element));
        Assert.False(LayoutTransition.IsPrepared(key));
    }

    [AvaloniaFact]
    public void AnExitOnHideViewLeavesWhenItsHeldHideEnds()
    {
        const string key = nameof(AnExitOnHideViewLeavesWhenItsHeldHideEnds);
        var view = View(Keyed(key, Brushes.Blue), 0, 50);
        Presence.SetExit(view, Presto.Build().Opacity(to: 0).Duration(200));
        Presence.SetExitOnHide(view, true);
        ShowRoot().Children.Add(view);
        Tick();

        view.IsVisible = false;
        Play(100);
        Assert.False(LayoutTransition.IsPrepared(key));

        Play(200);
        Assert.True(LayoutTransition.IsPrepared(key));
    }

    /// <summary>The list comes back to rest at another offset, so a row that claimed its own place would be drawn away from its slot.</summary>
    [AvaloniaTheory]
    [InlineData("content", true)]
    [InlineData("content", false)]
    [InlineData("container", true)]
    [InlineData("container", false)]
    [InlineData("presenter", true)]
    [InlineData("presenter", false)]
    public void ARowScrolledOutAndBackStaysAtRest(string keyed, bool recycles)
    {
        var key = $"{nameof(ARowScrolledOutAndBackStaysAtRest)}-{keyed}-{recycles}";
        var (list, _) = KeyedRows(key, keyed, recycles);

        ScrollTo(list, 400);
        Assert.Null(list.ContainerFromIndex(2));
        Assert.False(LayoutTransition.IsPrepared(key));

        ScrollTo(list, 20);
        Assert.Equal(new Rect(0, 20, 40, 20), Box(list));
    }

    [AvaloniaTheory]
    [InlineData("content", "item")]
    [InlineData("container", "item")]
    [InlineData("presenter", "item")]
    [InlineData("content", "remove")]
    [InlineData("container", "remove")]
    [InlineData("content", "hide")]
    [InlineData("container", "hide")]
    public void ARowWhoseItemOrWholeListLeavesPreparesItsKey(string keyed, string leaves)
    {
        var key = $"{nameof(ARowWhoseItemOrWholeListLeavesPreparesItsKey)}-{keyed}-{leaves}";
        var (list, items) = KeyedRows(key, keyed);

        if (leaves == "item")
            items.Remove("red");
        else if (leaves == "hide")
            list.IsVisible = false;
        else
            ((ContentControl)list.Parent!).Content = null;

        Assert.Equal(new Point(0, 40), LayoutTransition.TakePrepared(key)?.Position);
    }

    /// <summary>A panel keeps a container that is its own item in the tree, hidden, while it is scrolled out.</summary>
    [AvaloniaFact]
    public void AContainerItsListHidesAndShowsNeitherLeavesNorArrivesAndIsNoSourceMeanwhile()
    {
        const string key = nameof(AContainerItsListHidesAndShowsNeitherLeavesNorArrivesAndIsNoSourceMeanwhile);
        var element = Keyed(key, Brushes.Red, ConnectedRecipes.Held);
        var item = Item(element);
        var list = new ListBox { Height = 100, VerticalAlignment = VerticalAlignment.Top, Items = { item } };
        for (var i = 0; i < 40; i++)
            list.Items.Add(Item(new Border { Height = 20 }));
        var root = ShowRoot();
        root.Children.Add(list);
        Tick();

        ScrollTo(list, 400);
        Assert.False(item.IsVisible);
        Assert.False(LayoutTransition.IsPrepared(key));

        var arriving = Keyed(key, Brushes.Blue, ConnectedRecipes.Held);
        var view = View(arriving, 80, 130);
        root.Children.Add(view);
        Tick();
        Assert.Equal(SlotOf(arriving), Extent(root, Colors.Blue));

        ScrollTo(list, 5);
        Assert.Equal(new Rect(0, 0, 40, 15), Box(root));

        root.Children.Remove(view);
        ScrollTo(list, 400);
        root.Children.Remove(list);
        Assert.False(LayoutTransition.IsPrepared(key));

        static ListBoxItem Item(Control content) => new() { Content = content, Padding = default, MinHeight = 0, HorizontalContentAlignment = HorizontalAlignment.Left };
    }

    /// <summary>A shown list whose third item, "red", has <paramref name="key"/> on its content, on its container, or on a presenter used as one.</summary>
    private static (ItemsControl List, ObservableCollection<string> Items) KeyedRows(string key, string keyed, bool recycles = true)
    {
        ObservableCollection<string> items = [.. Items(2), "red", .. Items(40)];
        var list = new KeyedListBox(recycles, presenters: keyed == "presenter");
        list.Height = 100;
        list.VerticalAlignment = VerticalAlignment.Top;
        list.ItemsSource = items;
        list.ItemTemplate = Rows(decorate: row =>
        {
            if (keyed == "content")
                KeyRed(row, key);
        });
        if (keyed != "content")
        {
            list.ContainerPrepared += (_, e) =>
            {
                Connected.SetMotion(e.Container, ConnectedRecipes.Held);
                Connected.SetKey(e.Container, e.Container.DataContext is "red" ? key : null);
            };
        }
        ShowHost(list);
        return (list, items);
    }

    private static void KeyRed(Border row, string key)
    {
        if (row.Background != Brushes.Red)
            return;
        Connected.SetMotion(row, ConnectedRecipes.Held);
        Connected.SetKey(row, key);
    }

    private static IEnumerable<string> Items(int count) => Enumerable.Range(0, count).Select(i => $"row{count}-{i}");

    private static void ScrollTo(ItemsControl list, double offset)
    {
        list.FindDescendantOfType<ScrollViewer>()!.Offset = new Vector(0, offset);
        Tick();
    }

    private sealed class KeyedListBox : ListBox
    {
        private readonly bool _recycles;
        private readonly bool _presenters;

        public KeyedListBox(bool recycles, bool presenters)
        {
            _recycles = recycles;
            _presenters = presenters;
            Styles.Add(new Style(x => x.OfType<ListBoxItem>())
            {
                Setters = { new Setter(PaddingProperty, new Thickness(0)), new Setter(MinHeightProperty, 0d) },
            });
        }

        protected override Type StyleKeyOverride => typeof(ListBox);

        protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey)
        {
            var needs = base.NeedsContainerOverride(item, index, out recycleKey);
            if (!_recycles)
                recycleKey = null;
            return needs;
        }

        protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) =>
            _presenters ? new ContentPresenter() : base.CreateContainerForItemOverride(item, index, recycleKey);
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
