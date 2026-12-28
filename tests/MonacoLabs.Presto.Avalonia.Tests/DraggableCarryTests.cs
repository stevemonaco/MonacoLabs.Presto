using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Draggables;
using MonacoLabs.Presto.Gestures;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="DraggableParams.Carry"/>: one draggable on a virtualizing 200 by 200 list in a 300 by 300 window, whose 40-high
/// rows each hold a 20 by 20 avatar at (10, 10) that is its source.
/// </summary>
public sealed class DraggableCarryTests : BridgeTestBase
{
    private const string Avatar = "avatar";
    private static readonly Point OnAvatar = new(20, 60);
    private static readonly Point BesideAvatar = new(120, 60);

    [AvaloniaFact]
    public void AClickOnASourceStillSelectsItsListBoxItem()
    {
        var stage = Inbox();

        stage.Window.MouseDown(OnAvatar, MouseButton.Left);
        stage.Window.MouseUp(OnAvatar, MouseButton.Left);

        Assert.Equal(1, stage.List.SelectedIndex);
        Assert.Empty(stage.Log);
        Assert.Null(stage.Draggable.Source);
    }

    [AvaloniaTheory]
    [InlineData(null, 3, 4)]
    [InlineData(8d, 8, 9)]
    [InlineData(1d, 1, 2)]
    public void AMouseCarriesPastTheDragThresholdInAnyDirection(double? threshold, double within, double past)
    {
        foreach (var direction in new Vector[] { new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1) })
        {
            var stage = Inbox(new() { DragThreshold = threshold });

            stage.Window.MouseDown(OnAvatar, MouseButton.Left);
            MoveTo(stage, OnAvatar + (direction * within));
            Assert.Empty(stage.Log);
            Assert.Null(CopyIn(stage.Window));

            MoveTo(stage, OnAvatar + (direction * past));
            Assert.Equal(["grab", "drag"], stage.Log);
            Assert.Equal(1, stage.Draggable.Item);
            Assert.Same(AvatarOf(stage, 1), stage.Draggable.Source);
            Assert.Equal(direction * past, new Vector(stage.Draggable.X, stage.Draggable.Y));
            stage.Window.MouseUp(OnAvatar + (direction * past), MouseButton.Left);
            stage.Window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(true, false, 0, 30, false)]
    [InlineData(true, false, 30, 0, true)]
    [InlineData(false, true, 30, 0, false)]
    [InlineData(false, true, 0, 30, true)]
    [InlineData(false, false, 30, 30, false)]
    public void ACarryClaimsOnlyAlongAnEnabledAxis(bool x, bool y, double dx, double dy, bool carries)
    {
        var stage = Inbox(new() { X = new() { Enabled = x }, Y = new() { Enabled = y } });

        stage.Window.MouseDown(OnAvatar, MouseButton.Left);
        MoveTo(stage, OnAvatar + new Vector(dx, dy));

        Assert.Equal(carries, stage.Log.Count > 0);
        Assert.Equal(carries ? (dx, dy) : (0, 0), (stage.Draggable.X, stage.Draggable.Y));
    }

    [AvaloniaTheory]
    [InlineData(5, 2, Orientation.Horizontal)]
    [InlineData(2, 5, Orientation.Vertical)]
    public void ALockedCarryFollowsOnlyTheAxisItWonAlong(double dx, double dy, Orientation locked)
    {
        var stage = Inbox(new() { DirectionLock = true });

        stage.Window.MouseDown(OnAvatar, MouseButton.Left);
        MoveTo(stage, OnAvatar + new Vector(dx, dy));
        Assert.Equal(["grab", "drag"], stage.Log);
        Assert.Equal(locked, stage.Draggable.LockedAxis);
        MoveTo(stage, OnAvatar + new Vector(30, 30));

        Assert.Equal(locked == Orientation.Horizontal ? (30d, 0d) : (0d, 30d), (stage.Draggable.X, stage.Draggable.Y));
    }

    [AvaloniaFact]
    public void ATouchThatMovesFirstScrollsWithATouchHoldAndOneThatRestsCarries()
    {
        var stage = Inbox(new() { TouchHold = 350 });
        var touch = new Touch(stage.Window);

        touch.Press(1, OnAvatar);
        touch.Move(1, OnAvatar - new Point(0, 12));
        Assert.True(stage.List.Scroll!.Offset.Y > 0);
        Frames.Advance(500, 20);
        touch.Up(1, OnAvatar - new Point(0, 12));
        Assert.Empty(stage.Log);

        stage.List.Scroll.Offset = default;
        touch.Press(1, OnAvatar);
        Frames.Advance(400, 20);
        Assert.Equal(["grab"], stage.Log);
        touch.Move(1, OnAvatar + new Point(0, 30));
        Frames.Advance(20);
        Assert.Equal(30, stage.Draggable.Y);
        Assert.Equal(0, stage.List.Scroll.Offset.Y);
    }

    [AvaloniaFact]
    public void WithoutATouchHoldATouchCarriesAlongTheListBeforeItScrolls()
    {
        var stage = Inbox();
        var touch = new Touch(stage.Window);

        touch.Press(1, OnAvatar);
        touch.Move(1, OnAvatar - new Point(0, 4));
        Frames.Advance(20);
        Assert.Equal(["grab", "drag"], stage.Log);

        touch.Move(1, OnAvatar - new Point(0, 30));
        Frames.Advance(20);
        Assert.Equal(-30, stage.Draggable.Y);
        Assert.Equal(0, stage.List.Scroll!.Offset.Y);
    }

    [AvaloniaFact]
    public void AMouseCarriesByMovingWhateverTheTouchHold()
    {
        var stage = Inbox(new() { TouchHold = 350 });

        stage.Window.MouseDown(OnAvatar, MouseButton.Left);
        Frames.Advance(500, 20);
        Assert.Empty(stage.Log);
        MoveTo(stage, OnAvatar + new Point(0, 5));

        Assert.Equal(["grab", "drag"], stage.Log);
    }

    [AvaloniaFact]
    public void ANullSourceLeavesThePressAlone()
    {
        var stage = Inbox();

        stage.Window.MouseDown(BesideAvatar, MouseButton.Left);
        Assert.Equal(1, stage.List.SelectedIndex);
        MoveTo(stage, BesideAvatar + new Point(50, 50));
        stage.Window.MouseUp(BesideAvatar + new Point(50, 50), MouseButton.Left);

        Assert.Empty(stage.Log);
    }

    [AvaloniaFact]
    public void WithoutASourceTheTargetItselfIsCarried()
    {
        var target = Box();
        target.DataContext = "card";
        var window = Show(target);
        var draggable = PrestoAvalonia.CreateDraggable(target, new() { Carry = new() });

        window.MouseDown(new Point(25, 25), MouseButton.Left);
        window.MouseMove(new Point(65, 25));
        Frames.Advance(20);

        Assert.Same(target, draggable.Source);
        Assert.Equal("card", draggable.Item);
        Assert.Equal(new Rect(40, 0, 50, 50), WindowRect(CopyIn(window)!, window));
        Assert.Equal(new Rect(0, 0, 50, 50), WindowRect(target, window));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void InASwipeRowAMouseCarriesFromTheSourceAndSwipesFromElsewhere(bool fromSource)
    {
        var stage = Inbox(swipe: true);
        var from = fromSource ? OnAvatar : BesideAvatar;

        stage.Window.MouseDown(from, MouseButton.Left);
        MoveTo(stage, from + new Point(-30, 0));

        Assert.Equal(fromSource, stage.Log.Contains("grab"));
        Assert.Equal(fromSource ? 0 : -30, Convert.ToDouble(PrestoAvalonia.Get((Control)AvatarOf(stage, 1).Parent!, "X")));
    }

    [AvaloniaTheory]
    [InlineData(400, true)]
    [InlineData(100, false)]
    public void AHoldOnTheSourceBeatsTheRowsSwipeOnlyWhenItWins(double rested, bool carries)
    {
        var stage = Inbox(new() { TouchHold = 350 }, swipe: true);
        var touch = new Touch(stage.Window);

        touch.Press(1, OnAvatar);
        Frames.Advance(rested, 20);
        touch.Move(1, OnAvatar + new Point(-30, 0));
        Frames.Advance(500, 20);

        Assert.Equal(carries, stage.Log.Contains("grab"));
        Assert.Equal(carries ? 0 : -30, Convert.ToDouble(PrestoAvalonia.Get((Control)AvatarOf(stage, 1).Parent!, "X")));
    }

    [AvaloniaFact]
    public void TheCopyStandsOverTheSourceInAScrolledListAndFollowsThePointerWhileTheSourceStays()
    {
        var stage = Inbox();
        stage.List.Scroll!.Offset = new Vector(0, 405);
        Dispatcher.UIThread.RunJobs();
        var source = AvatarOf(stage, 11);
        var before = WindowRect(source, stage.Window);
        var from = before.Center;

        Hold(stage.Window, from);
        var copy = CopyIn(stage.Window)!;

        Assert.Equal(before, WindowRect(copy, stage.Window));
        Assert.Equal(before, WindowRect(Snapshot(copy), stage.Window));
        MoveTo(stage, from + new Point(150, 90));
        Assert.Equal(before.Translate(new Vector(150, 90)), WindowRect(copy, stage.Window));
        Assert.Equal(before, WindowRect(source, stage.Window));
        Assert.Equal(405, stage.List.Scroll.Offset.Y);
        Assert.False(copy.IsHitTestVisible);
    }

    [AvaloniaTheory]
    [InlineData("scaled parent")]
    [InlineData("scaled by Presto")]
    public void TheCopyStandsOverATransformedSourceAndFollowsInWindowUnits(string how)
    {
        var source = Box();
        source.Margin = new Thickness(13, 7, 0, 0);
        Control content = new Panel { Children = { source } };
        if (how == "scaled parent")
            content = new Panel { Children = { content }, RenderTransform = new ScaleTransform(.7, .7), RenderTransformOrigin = RelativePoint.TopLeft };
        else
            PrestoAvalonia.Set(source, new() { ["X"] = 20, ["Scale"] = 1.5 });
        var window = Show(content);
        PrestoAvalonia.CreateDraggable(source, new() { Carry = new() });
        var before = WindowRect(source, window);

        Hold(window, before.Center);
        var copy = CopyIn(window)!;

        AssertNear(before, WindowRect(copy, window));
        AssertNear(before, WindowRect(Snapshot(copy), window));
        window.MouseMove(before.Center + new Point(60, 40));
        Frames.Advance(20);
        AssertNear(before.Translate(new Vector(60, 40)), WindowRect(copy, window));
    }

    [AvaloniaFact]
    public void TheCopyIsInTheWindowsLayerFromInsideANestedOne()
    {
        var source = Box();
        var (window, _, manager) = ShowNested(source);
        PrestoAvalonia.CreateDraggable(source, new() { Carry = new() });

        Hold(window, Center(source, window));

        Assert.Equal(new Rect(40, 30, 50, 50), WindowRect(CopyIn(window)!, window));
        Assert.NotSame(OverlayLayer.GetOverlayLayer(window), OverlayLayer.GetOverlayLayer(source));
        Assert.Empty(OverlayLayer.GetOverlayLayer(manager)!.Children);
    }

    [AvaloniaTheory]
    [InlineData("release")]
    [InlineData("return home")]
    [InlineData("escape")]
    [InlineData("capture loss")]
    [InlineData("reset")]
    [InlineData("disable")]
    [InlineData("revert")]
    [InlineData("scope")]
    [InlineData("list detached")]
    [InlineData("reset mid-fade")]
    [InlineData("disable mid-return")]
    [InlineData("scope mid-return")]
    [InlineData("stop in flight")]
    [InlineData("close")]
    public void EveryWayOutRemovesTheCopyDisposesItsBitmapAndRestoresTheSource(string how)
    {
        var scope = Presto.CreateScope();
        Stage stage = null!;
        scope.Add(_ => stage = Inbox(new()
        {
            Carry = new() { SourceOpacity = .4 },
            MaxVelocity = how == "stop in flight" ? 50 : null,
            DropGroup = "folders",
            DropMiss = how is "return home" or "disable mid-return" or "scope mid-return" ? DropMiss.ReturnHome : DropMiss.Stay,
        }));
        var (window, draggable) = (stage.Window, stage.Draggable);
        var source = Carry(stage);
        var copy = CopyIn(window)!;
        var bitmap = (WriteableBitmap)Snapshot(copy).Source!;
        Assert.Equal(.4, source.Opacity);

        switch (how)
        {
            case "release":
                window.MouseUp(OnAvatar + new Point(80, 0), MouseButton.Left);
                Frames.Advance(300, 20);
                break;
            case "return home":
                window.MouseUp(OnAvatar + new Point(80, 0), MouseButton.Left);
                Assert.NotNull(CopyIn(window));
                Frames.Advance(3000, 20);
                break;
            case "escape":
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                Frames.Advance(3000, 20);
                break;
            case "capture loss":
                stage.Pointer!.Capture(null);
                Frames.Advance(300, 20);
                break;
            case "list detached":
                window.Content = null;
                break;
            case "reset mid-fade":
                LetGo();
                draggable.Reset();
                break;
            case "disable mid-return":
                LetGo();
                draggable.Disable();
                break;
            case "scope mid-return":
                LetGo();
                scope.Revert();
                break;
            case "reset":
                draggable.Reset();
                break;
            case "disable":
                draggable.Disable();
                break;
            case "revert":
                draggable.Revert();
                break;
            case "scope":
                scope.Revert();
                break;
            case "stop in flight":
                LetGo();
                draggable.Stop();
                break;
            case "close":
                window.Close();
                break;
        }

        Assert.False(copy.IsAttachedToVisualTree());
        Assert.Throws<ObjectDisposedException>(() => bitmap.Lock());
        Assert.Equal(1, source.Opacity);
        Assert.False(source.IsSet(Visual.OpacityProperty));
        Assert.Null(stage.Pointer!.Captured);

        void LetGo()
        {
            window.MouseUp(OnAvatar + new Point(80, 0), MouseButton.Left);
            Frames.Advance(60, 20);
            Assert.Same(copy, CopyIn(window));
        }
    }

    [AvaloniaFact]
    public void TheSnapshotIsTakenBeforeTheSourceIsDimmed()
    {
        var stage = Inbox(new() { Carry = new() { SourceOpacity = 0 } });

        Hold(stage.Window, OnAvatar);

        using var locked = ((WriteableBitmap)Snapshot(CopyIn(stage.Window)!).Source!).Lock();
        Assert.Equal(255, System.Runtime.InteropServices.Marshal.ReadByte(locked.Address, (10 * locked.RowBytes) + (10 * 4) + 3));
    }

    [AvaloniaFact]
    public void AContentTemplateIsBuiltFromTheItemInTheSourcesBox()
    {
        var stage = Inbox(new()
        {
            Carry = new() { ContentTemplate = new FuncDataTemplate<int>((item, _) => new TextBlock { Text = $"{item} message", Background = Brushes.Lime }) },
        });

        Hold(stage.Window, OnAvatar);

        var text = Assert.Single(CopyIn(stage.Window)!.GetVisualDescendants().OfType<TextBlock>());
        Assert.Equal("1 message", text.Text);
        Assert.Equal(1, text.DataContext);
        Assert.Equal(new Rect(10, 50, 20, 20), WindowRect(text, stage.Window));
    }

    [AvaloniaFact]
    public void ACarryDropsWhereItIsLetGoOnAZoneAroundTheListAndIsRemovedAfterOnDrop()
    {
        var log = new List<string>();
        var stage = Inbox(new()
        {
            DropGroup = "folders",
            OnDrop = drag => log.Add($"{drag.Item} on {drag.Zone!.GetType().Name} at {drag.X}, copy {(CopyIn(drag.Zone) is null ? "gone" : "out")}"),
        });
        Drop.SetGroup(stage.List, "folders");

        Carry(stage);
        Assert.Same(stage.List, stage.Draggable.Zone);
        stage.Window.MouseUp(OnAvatar + new Point(80, 0), MouseButton.Left);

        Assert.Equal(["1 on ListBox at 80, copy out"], log);
        Assert.Null(CopyIn(stage.Window));

        stage.Window.MouseDown(OnAvatar + new Point(0, 40), MouseButton.Left);
        MoveTo(stage, OnAvatar + new Point(10, 40));
        Assert.Equal((2, 10d), (stage.Draggable.Item, stage.Draggable.X));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADropStillNamesTheItemWhoseRowWasRecycledOrRemovedMidDrag(bool removed)
    {
        var log = new List<string>();
        var stage = Inbox(Logged(log) with { Carry = new() { SourceOpacity = .4 } });
        Drop.SetGroup(stage.List, "folders");
        var source = Carry(stage);

        if (removed)
        {
            stage.Items.RemoveAt(1);
            Settle(stage);
        }
        else
        {
            ScrollTo(stage, 2000);
        }

        Assert.False(source.IsAttachedToVisualTree());
        Assert.Equal((1, source), (stage.Draggable.Item, stage.Draggable.Source));
        Assert.Same(CopyIn(stage.Window), stage.Pointer!.Captured);
        MoveTo(stage, OnAvatar + new Point(100, 0));
        stage.Window.MouseUp(OnAvatar + new Point(100, 0), MouseButton.Left);

        Assert.Equal(["settle", "drop 1", "release"], log);
        Assert.Null(CopyIn(stage.Window));
        Assert.Equal(1, source.Opacity);
    }

    [AvaloniaFact]
    public void ASourceRecycledForAnotherItemIsNoLongerDimmed()
    {
        var stage = Inbox(new() { Carry = new() { SourceOpacity = .4 } }, rows: true);
        var source = Carry(stage);
        Assert.Equal(.4, source.Opacity);

        ScrollTo(stage, 2000);

        Assert.True(source.IsAttachedToVisualTree());
        Assert.NotEqual(1, source.DataContext);
        Assert.Equal(1, source.Opacity);
        Assert.Equal(1, stage.Draggable.Item);
        Assert.NotNull(CopyIn(stage.Window));
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(50d)]
    public void DetachingTheListEndsTheDragWithoutADropOrAMiss(double? maxVelocity)
    {
        var log = new List<string>();
        var stage = Inbox(Logged(log) with { MaxVelocity = maxVelocity });
        Drop.SetGroup(stage.List, "folders");
        Carry(stage);
        Assert.Same(stage.List, stage.Draggable.Zone);

        stage.Window.Content = null;
        Frames.Advance(1000, 20);

        Assert.Equal(["release", "settle"], log.Order());
        Assert.Null(stage.Draggable.Zone);
        Assert.Null(CopyIn(stage.Window));
    }

    [AvaloniaTheory]
    [InlineData(DropMiss.Stay)]
    [InlineData(DropMiss.ReturnHome)]
    public void ASecondGrabWhileAMissLeavesStartsClean(DropMiss miss)
    {
        var stage = Inbox(new() { Carry = new() { SourceOpacity = .4 }, DropMiss = miss });
        var first = Carry(stage);
        stage.Window.MouseUp(OnAvatar + new Point(80, 0), MouseButton.Left);
        Frames.Advance(60, 20);
        Assert.NotNull(CopyIn(stage.Window));

        Hold(stage.Window, OnAvatar + new Point(0, 40));
        Frames.Advance(1500, 20);

        var second = AvatarOf(stage, 2);
        var copy = CopyIn(stage.Window)!;
        Assert.Equal((1d, .4, 1d), (first.Opacity, second.Opacity, copy.Opacity));
        Assert.Equal(WindowRect(second, stage.Window), WindowRect(copy, stage.Window));
        Assert.Equal(2, stage.Draggable.Item);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void APressThatWaitsWhileACopyFliesHomeLeavesTheReturnRunning(bool letGo)
    {
        var updates = 0;
        var stage = Inbox(new() { DropMiss = DropMiss.ReturnHome, OnUpdate = _ => updates++ });
        var next = OnAvatar + new Point(0, 40);
        Carry(stage);
        LetGo(stage, escape: false);
        Frames.Advance(60, 20);

        stage.Window.MouseDown(next, MouseButton.Left);
        if (letGo)
            stage.Window.MouseUp(next, MouseButton.Left);
        stage.Draggable.Refresh();
        var (x, updated) = (stage.Draggable.X, updates);
        Frames.Advance(60, 20);
        Assert.InRange(stage.Draggable.X, 1, x - 1);
        Assert.Equal(updated + 3, updates);
        Frames.Advance(3000, 20);
        Assert.Null(CopyIn(stage.Window));

        MoveTo(stage, next + new Point(10, 0));
        Assert.Equal(letGo ? 1 : 2, stage.Draggable.Item);
    }

    [AvaloniaFact]
    public void AnEdgeScrollsTheSourcesListAndNotTheCopyUntilThePointerLeavesIt()
    {
        var stage = Inbox();
        var source = Carry(stage);
        var edge = new Point(20, 195);

        MoveTo(stage, edge);
        Frames.Advance(100, 20);
        var scrolled = stage.List.Scroll!.Offset.Y;
        Assert.True(scrolled > 0);
        Assert.Equal(new Rect(10, 185, 20, 20), WindowRect(CopyIn(stage.Window)!, stage.Window));

        ScrollTo(stage, 2000);
        Assert.False(source.IsAttachedToVisualTree());
        stage.Draggable.Refresh();
        Frames.Advance(100, 20);
        Assert.True(stage.List.Scroll.Offset.Y > 2000);
        Assert.Equal(new Rect(10, 185, 20, 20), WindowRect(CopyIn(stage.Window)!, stage.Window));

        MoveTo(stage, new Point(250, 195));
        scrolled = stage.List.Scroll.Offset.Y;
        Frames.Advance(100, 20);
        Assert.Equal(scrolled, stage.List.Scroll.Offset.Y);
    }

    [AvaloniaTheory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData(50d, false)]
    [InlineData(50d, true)]
    public void ACarryIsThrownOnlyWithAMaxVelocity(double? maxVelocity, bool inertia)
    {
        var stage = Inbox(new() { MaxVelocity = maxVelocity, ReleaseInertia = inertia ? new() : null });
        Carry(stage);

        stage.Window.MouseUp(OnAvatar + new Point(80, 0), MouseButton.Left);
        Frames.Advance(60, 20);
        Assert.Equal(maxVelocity is not null, stage.Draggable.X > 80);
        Frames.Advance(6000, 20);

        Assert.Equal(maxVelocity is not null, stage.Draggable.X > 80);
        Assert.Null(CopyIn(stage.Window));
    }

    [AvaloniaFact]
    public void TheCopyIsRemovedWhenOnDropThrows()
    {
        var stage = Inbox(new() { DropGroup = "folders", OnDrop = _ => throw new InvalidOperationException("drop failed") });
        Drop.SetGroup(stage.List, "folders");
        Carry(stage);

        Assert.Throws<InvalidOperationException>(() => stage.Window.MouseUp(OnAvatar + new Point(80, 0), MouseButton.Left));

        Assert.Null(CopyIn(stage.Window));
        Assert.Null(stage.Draggable.Zone);
        Assert.Null(stage.Pointer!.Captured);
    }

    [AvaloniaFact]
    public void AMissFadesTheCopyWhereItIsAndRemovesIt()
    {
        var log = new List<string>();
        var stage = Inbox(Logged(log));
        Carry(stage);

        stage.Window.MouseUp(OnAvatar + new Point(80, 0), MouseButton.Left);
        Assert.Equal(["settle", "miss", "release"], log);

        AssertFades(stage);
        Assert.Equal(3, log.Count);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReturnLandsOnTheSourceWhereItHasScrolledTo(bool escape)
    {
        var landings = new List<Rect>();
        Stage stage = null!;
        stage = Inbox(new()
        {
            DropMiss = escape ? DropMiss.Stay : DropMiss.ReturnHome,
            OnSettle = _ => landings.Add(WindowRect(CopyIn(stage.Window)!, stage.Window)),
        });
        var source = Carry(stage);
        ScrollTo(stage, 25);

        LetGo(stage, escape);
        Frames.Advance(60, 20);
        Assert.InRange(stage.Draggable.X, 1, 79);
        Assert.Equal(1, CopyIn(stage.Window)!.Opacity);
        Frames.Advance(3000, 20);

        Assert.Equal(new Rect(10, 25, 20, 20), WindowRect(source, stage.Window));
        AssertNear(WindowRect(source, stage.Window), landings[^1]);
        Assert.Equal(escape ? 1 : 2, landings.Count);
        Assert.Null(CopyIn(stage.Window));
    }

    [AvaloniaTheory]
    [InlineData("out of view", false)]
    [InlineData("out of view", true)]
    [InlineData("recycled", false)]
    [InlineData("recycled", true)]
    [InlineData("removed", false)]
    [InlineData("removed", true)]
    [InlineData("hidden", false)]
    [InlineData("reduced motion", false)]
    [InlineData("reduced motion", true)]
    public void ACopyWithNoWayHomeFadesInstead(string why, bool escape)
    {
        var log = new List<string>();
        var stage = Inbox(Logged(log) with { DropMiss = escape ? DropMiss.Stay : DropMiss.ReturnHome }, rows: why == "recycled");
        var source = Carry(stage);
        switch (why)
        {
            case "out of view":
                ScrollTo(stage, 75);
                Assert.Equal(1, source.DataContext);
                Assert.True(source.IsEffectivelyVisible);
                break;
            case "recycled":
                ScrollTo(stage, 2000);
                Assert.NotEqual(1, source.DataContext);
                Assert.True(source.IsEffectivelyVisible && WindowRect(source, stage.Window).Intersects(new Rect(0, 0, 200, 200)));
                break;
            case "removed":
                stage.Items.RemoveAt(1);
                Settle(stage);
                break;
            case "hidden":
                stage.List.IsVisible = false;
                break;
            case "reduced motion":
                Presto.Defaults.ReducedMotion = true;
                break;
        }

        LetGo(stage, escape);
        Assert.Equal(escape ? ["settle", "release", "miss"] : ["settle", "miss", "release"], log);

        AssertFades(stage);
        Assert.Equal(3, log.Count);
    }

    [AvaloniaFact]
    public void AHoldLetGoInPlaceResolvesNoDropAndLeavesNoCopy()
    {
        var log = new List<string>();
        var stage = Inbox(Logged(log) with { TouchHold = 350 });
        Drop.SetGroup(stage.List, "folders");
        var touch = new Touch(stage.Window);

        touch.Press(1, OnAvatar);
        Frames.Advance(400, 20);
        Assert.NotNull(CopyIn(stage.Window));
        touch.Up(1, OnAvatar);

        Assert.Equal(["settle", "release"], log);
        Assert.Null(CopyIn(stage.Window));
    }

    [AvaloniaFact]
    public void TheLiftPlaysOnTheCopy()
    {
        var stage = Inbox(new() { Lift = Presto.Build().Scale(to: 2).Duration(100) });

        Hold(stage.Window, OnAvatar);
        Frames.Advance(200, 20);

        Assert.Equal(new Rect(0, 40, 40, 40), WindowRect(CopyIn(stage.Window)!, stage.Window));
        Assert.Equal(new Rect(10, 50, 20, 20), WindowRect(AvatarOf(stage, 1), stage.Window));
    }

    [AvaloniaFact]
    public void OnlyACarryWithoutASourceShowsADefaultHoverCursorAndTheHostShowsTheGrabCursor()
    {
        var stage = Inbox();
        stage.Window.MouseMove(OnAvatar);
        Assert.Null(stage.List.Cursor);

        Hold(stage.Window, OnAvatar);
        Assert.NotNull(CopyIn(stage.Window)!.Cursor);
        Assert.Same(CopyIn(stage.Window), stage.Pointer!.Captured);
        Assert.Null(stage.List.Cursor);

        var target = Box();
        var window = Show(target);
        PrestoAvalonia.CreateDraggable(target, new() { Carry = new() });
        window.MouseMove(new Point(25, 25));
        Assert.NotNull(target.Cursor);
    }

    [AvaloniaFact]
    public void ReparentAndAContainerThrowWithCarry()
    {
        var target = Box();
        var panel = new Panel { Children = { target } };
        Show(panel);

        Assert.Throws<InvalidOperationException>(() => PrestoAvalonia.CreateDraggable(target, new() { Carry = new(), Container = panel }));
        var draggable = PrestoAvalonia.CreateDraggable(target, new() { Carry = new() });
        Assert.Throws<InvalidOperationException>(() => draggable.Reparent(new StackPanel()));
        Assert.Same(panel, target.Parent);
    }

    private static Stage Inbox(DraggableParams? parameters = null, bool swipe = false, bool rows = false)
    {
        var (window, list) = VirtualListStage.Show(_ => 40, new FuncDataTemplate<int>((_, _) =>
        {
            var row = new Border
            {
                Height = 40,
                Background = Brushes.Blue,
                Child = new Border
                {
                    Name = Avatar, Width = 20, Height = 20, Margin = new Thickness(10), Background = Brushes.Red,
                    HorizontalAlignment = HorizontalAlignment.Left,
                },
            };
            if (swipe)
                Swipe.SetTrailing(row, new Button { Width = 60 });
            return row;
        }));
        var log = new List<string>();
        parameters ??= new();
        var draggable = PrestoAvalonia.CreateDraggable(list, parameters with
        {
            Carry = (parameters.Carry ?? new()) with { Source = pressed => pressed is not Border { Name: Avatar } avatar ? null : rows ? avatar.FindAncestorOfType<ListBoxItem>() : avatar },
            OnGrab = _ => log.Add("grab"),
            OnDrag = _ => log.Add("drag"),
        });
        var stage = new Stage(window, list, draggable, log);
        window.AddHandler(InputElement.PointerPressedEvent, (_, e) => stage.Pointer = e.Pointer, handledEventsToo: true);
        return stage;
    }

    private static DraggableParams Logged(List<string> log) => new()
    {
        DropGroup = "folders",
        OnRelease = _ => log.Add("release"),
        OnSettle = _ => log.Add("settle"),
        OnDrop = drag => log.Add($"drop {drag.Item}"),
        OnDropMiss = _ => log.Add("miss"),
    };

    private static Border AvatarOf(Stage stage, int index) =>
        stage.List.ContainerFromIndex(index)!.GetVisualDescendants().OfType<Border>().Single(border => border.Name == Avatar);

    private static Canvas? CopyIn(Visual visual) => OverlayLayer.GetOverlayLayer(TopLevel.GetTopLevel(visual)!)!.Children.OfType<Canvas>().SingleOrDefault();

    private static Image Snapshot(Canvas copy) => Assert.Single(copy.GetVisualDescendants().OfType<Image>());

    // The bitmap is a whole number of pixels, so it can be up to one larger than the source.
    private static void AssertNear(Rect expected, Rect actual)
    {
        Assert.Equal(expected.X, actual.X, .01);
        Assert.Equal(expected.Y, actual.Y, .01);
        Assert.Equal(expected.Width, actual.Width, 1d);
        Assert.Equal(expected.Height, actual.Height, 1d);
    }

    /// <summary>Grabs by a move that leaves the pointer where it was pressed, so the copy stands on its source.</summary>
    private void Hold(Window window, Point at)
    {
        window.MouseDown(at, MouseButton.Left);
        window.MouseMove(at + new Point(5, 0));
        window.MouseMove(at);
        Frames.Advance(20);
    }

    /// <summary>Carries the source in row 1 by 80 DIPs to the right, in four frames of 20, and returns it.</summary>
    private Control Carry(Stage stage)
    {
        stage.Window.MouseDown(OnAvatar, MouseButton.Left);
        for (var i = 1; i <= 4; i++)
            MoveTo(stage, OnAvatar + new Point(i * 20, 0));
        return stage.Draggable.Source!;
    }

    private static void LetGo(Stage stage, bool escape)
    {
        if (escape)
            stage.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        else
            stage.Window.MouseUp(OnAvatar + new Point(80, 0), MouseButton.Left);
    }

    private void ScrollTo(Stage stage, double offset)
    {
        stage.List.Scroll!.Offset = new Vector(0, offset);
        Settle(stage);
    }

    private void Settle(Stage stage)
    {
        // A virtualizing panel keeps the row that has the focus or takes it from Tab, as the pressed one does.
        stage.Window.FocusManager!.Focus(null);
        KeyboardNavigation.SetTabOnceActiveElement(stage.List, null);
        Dispatcher.UIThread.RunJobs();
    }

    private void AssertFades(Stage stage)
    {
        var copy = CopyIn(stage.Window)!;
        var at = WindowRect(copy, stage.Window);
        Assert.Equal(80, stage.Draggable.X);
        Frames.Advance(100, 20);
        Assert.InRange(copy.Opacity, .01, .99);
        Assert.Equal(at, WindowRect(copy, stage.Window));
        Frames.Advance(120, 20);
        Assert.Null(CopyIn(stage.Window));
        Assert.Equal(1, copy.Opacity);
    }

    private void MoveTo(Stage stage, Point point)
    {
        stage.Window.MouseMove(point);
        Frames.Advance(20);
    }

    private sealed record Stage(Window Window, ListBox List, Draggable Draggable, List<string> Log)
    {
        public IPointer? Pointer { get; set; }

        public ObservableCollection<int> Items => (ObservableCollection<int>)List.ItemsSource!;
    }

    [AvaloniaTheory]
    [InlineData(false, FlowDirection.RightToLeft)]
    [InlineData(false, FlowDirection.LeftToRight)]
    [InlineData(true, FlowDirection.RightToLeft)]
    [InlineData(true, FlowDirection.LeftToRight)]
    public void ACopyStandsOnItsSourceInARightToLeftWindow(bool template, FlowDirection direction)
    {
        static Border Striped() => new()
        {
            Background = Brushes.Red,
            Child = new Border { Width = 10, Background = Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Left },
        };
        var source = Striped();
        (source.Width, source.Height, source.Margin, source.FlowDirection) = (50, 50, new Thickness(20, 10, 0, 0), direction);
        (source.HorizontalAlignment, source.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
        var zone = new Border { Width = 60, Height = 60, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        Drop.SetGroup(zone, "folders");
        var window = Show(new Panel { Children = { zone, source } });
        window.FlowDirection = FlowDirection.RightToLeft;
        Dispatcher.UIThread.RunJobs();
        var draggable = PrestoAvalonia.CreateDraggable(source, new()
        {
            Carry = new() { ContentTemplate = template ? new FuncDataTemplate<object>((_, _) => Striped()) : null },
            DropGroup = "folders",
            DropMiss = DropMiss.ReturnHome,
        });
        var before = WindowRect(source, window);
        Assert.Equal(new Rect(130, 10, 50, 50), before);
        var pixels = PixelsOf(window).Pixels;

        Hold(window, before.Center);
        var copy = CopyIn(window)!;
        Assert.Equal(before, WindowRect(copy, window));
        Assert.Equal(pixels, PixelsOf(window).Pixels);

        window.MouseMove(new Point(30, 170));
        Frames.Advance(20);
        Assert.Equal(before.Translate(new Point(30, 170) - before.Center), WindowRect(copy, window));
        Assert.Same(zone, draggable.Zone);

        window.MouseMove(new Point(100, 100));
        Frames.Advance(20);
        Assert.Null(draggable.Zone);
        source.Margin = new Thickness(60, 30, 0, 0);
        Dispatcher.UIThread.RunJobs();
        window.MouseUp(new Point(100, 100), MouseButton.Left);
        var last = default(Rect);
        for (var i = 0; i < 300 && copy.IsAttachedToVisualTree(); i++)
        {
            last = WindowRect(copy, window);
            Frames.Advance(20);
        }
        Assert.False(copy.IsAttachedToVisualTree());
        AssertNear(new Rect(90, 30, 50, 50), last);
    }

    [AvaloniaFact]
    public void ATemplateInPlaceOfATextBlockFlowsRightToLeft()
    {
        var source = new TextBlock { Text = "ab", Width = 50, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var start = new Border { Width = 10, HorizontalAlignment = HorizontalAlignment.Left };
        var window = Show(new Panel { Children = { source } });
        window.FlowDirection = FlowDirection.RightToLeft;
        Dispatcher.UIThread.RunJobs();
        PrestoAvalonia.CreateDraggable(source, new() { Carry = new() { ContentTemplate = new FuncDataTemplate<object>((_, _) => start) } });

        Hold(window, new Point(175, 10));

        Assert.Equal(new Rect(150, 0, 50, 20), WindowRect(CopyIn(window)!, window));
        Assert.Equal(new Rect(190, 0, 10, 20), WindowRect(start, window));
    }
}
