using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using PrestoGallery.Showcase.Pages;
using PrestoGallery.ViewModels;

namespace PrestoGallery.Tests;

public sealed class LoadInPageTests
{
    private const int ProfileCall = 0, OrdersCall = 3, TeamCall = 4;

    // The requests' order.
    private static readonly (string Bones, string Content)[] Sections =
    [
        ("ProfileBones", "ProfileContent"), ("KpiBones", "KpiContent"), ("RevenueBones", "RevenueContent"),
        ("OrderBones", "OrderContent"), ("TeamBones", "TeamContent"),
    ];

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EverySectionShowsSweptBonesUntilItsResponseArrivesAndItsContentAfter(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (window, page, api) = Show();
        Assert.True(Skeleton.GetIsActive(page.GetControl<StackPanel>("Overview")));
        Assert.All(Sections, section => AssertWaiting(page, section, reduced));

        for (var i = 0; i < Sections.Length; i++)
        {
            api.Respond(i);
            TestFrames.Tick(60);
            Assert.All(Sections[..(i + 1)], section => AssertLoaded(page, section));
            Assert.All(Sections[(i + 1)..], section => AssertWaiting(page, section, reduced));
        }

        Assert.False(Skeleton.GetIsActive(page.GetControl<StackPanel>("Overview")));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ResponsesOutOfOrderSwapOnlyTheirOwnSectionsAndTheLastBonesSweepWhileTheyFade()
    {
        var (window, page, api) = Show();

        api.Respond(TeamCall);
        api.Respond(ProfileCall);
        TestFrames.Tick(60);

        int[] waiting = [1, 2, OrdersCall];
        AssertLoaded(page, Sections[TeamCall]);
        AssertLoaded(page, Sections[ProfileCall]);
        Assert.All(waiting, i => AssertWaiting(page, Sections[i]));

        foreach (var i in waiting)
            api.Respond(i);
        TestFrames.Tick(3);
        Assert.All(Bones(page, "OrderBones"), bone => Assert.IsType<IGradientBrush>(bone.Background, exactMatch: false));
        TestFrames.Tick(60);
        Assert.All(Sections, section => AssertLoaded(page, section));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void OnFlakyTheOrdersFailOnceShowARetryAndLoadOnIt()
    {
        var (window, page, api) = Show();
        page.GetControl<ComboBox>("Network").SelectedItem = FakeApi.Presets.Single(preset => preset.FailsOnce);
        api.RespondToAll();
        TestFrames.Tick(60);

        var orders = ((LoadInViewModel)page.DataContext!).Orders;
        Assert.StartsWith("503 · ", orders.Status);
        Assert.True(page.GetControl<Button>("Retry").IsEffectivelyVisible);
        Assert.All(Sections.Where((_, i) => i != OrdersCall), section => AssertLoaded(page, section));

        SceneHarness.Click(window, page.GetControl<Button>("Retry"));
        TestFrames.Tick(30);
        Assert.Equal("pending", orders.Status);
        AssertWaiting(page, Sections[OrdersCall]);

        api.RespondToAll();
        TestFrames.Tick(60);
        Assert.StartsWith("200 · ", orders.Status);
        AssertLoaded(page, Sections[OrdersCall]);
        Assert.False(page.GetControl<Button>("Retry").IsEffectivelyVisible);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReloadCancelsWhatIsPendingAndBringsEverySkeletonBack(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (window, page, api) = Show();
        api.Respond(ProfileCall);
        TestFrames.Tick(60);
        AssertLoaded(page, Sections[ProfileCall]);

        SceneHarness.Click(window, page.GetControl<Button>("Reload"));
        TestFrames.Tick(30);

        Assert.Equal([false, true, true, true, true, false, false, false, false, false], api.Canceled);
        Assert.All(Sections, section => AssertWaiting(page, section, reduced));
        Assert.True(Shades(page, Bones(page, "KpiBones")[0], window) > 1, "a bone that was still waiting does not move");
        Assert.True(Shades(page, Bones(page, "ProfileBones")[0], window) > 1, "a bone that had faded out does not move again");
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContentRisesCountsAndGrowsUnlessMotionIsReducedWhichOnlyFadesIt(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (window, page, api) = Show(onUIThread: true);

        api.RespondToAll();
        TestFrames.Tick(3);

        var row = page.GetControl<Panel>("OrderContent").GetVisualDescendants().OfType<Grid>().First(grid => grid.Classes.Contains("rises"));
        var bar = page.GetControl<Panel>("RevenueContent").GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("bar"));
        var figure = page.GetControl<Panel>("KpiContent").GetVisualDescendants().OfType<TextBlock>().First(text => text.Classes.Contains("figure"));
        Assert.InRange(row.Opacity, 0, .99);
        Assert.Equal(!reduced, SceneHarness.At(row, "Y") > 0);
        Assert.Equal(!reduced, PrestoAvalonia.Get(row, "Scale") is < 1d);
        Assert.Equal(!reduced, PrestoAvalonia.Get(bar, "ScaleY") is < 1d);
        Assert.Equal(reduced, bar.Opacity < 1);
        Assert.Equal(reduced, figure.Text == $"{84210:N0}");

        TestFrames.Tick(90);
        Assert.Equal((1, 0), (row.Opacity, SceneHarness.At(row, "Y")));
        Assert.Equal(1, bar.Opacity);
        Assert.Equal($"{84210:N0}", figure.Text);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void KpiTilesArriveOneStaggerStepApart()
    {
        var (window, page, api) = Show(onUIThread: true);
        api.RespondToAll();
        TestFrames.Tick();
        var tiles = page.GetControl<Panel>("KpiContent").GetVisualDescendants().OfType<Grid>().ToArray();
        var starts = new int[tiles.Length];

        for (var frame = 1; frame <= 40; frame++)
        {
            TestFrames.Tick();
            for (var i = 0; i < tiles.Length; i++)
            {
                if (starts[i] == 0 && tiles[i].Opacity > 0)
                    starts[i] = frame;
            }
        }

        Assert.Equal(4, tiles.Length);
        // 50 ms is three frames.
        Assert.All(starts.Zip(starts.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, 2, 4));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void FewerOrdersThanBonesEaseTheSectionToItsHeight()
    {
        var (window, page, api) = Show();
        var card = page.GetControl<Panel>("OrderBones").GetVisualAncestors().OfType<Border>().First();
        var full = card.Bounds.Height;

        api.Respond(OrdersCall);
        List<double> heights = [];
        for (var i = 0; i < 80; i++)
        {
            TestFrames.Tick();
            heights.Add(card.Bounds.Height);
        }

        Assert.Equal(full - (2 * 36), heights[^1], 1);
        Assert.Equal(heights.OrderDescending(), heights);
        Assert.Contains(heights, height => height < full - 10 && height > heights[^1] + 10);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void DetachingCancelsThePendingRequestsAndRevertsTheBones()
    {
        var (window, page, api) = Show();
        api.Respond(ProfileCall);
        TestFrames.Tick(3);
        var bones = Sections.SelectMany(section => Bones(page, section.Bones)).ToArray();

        window.Content = null;
        TestFrames.Tick();

        Assert.Equal([false, true, true, true, true], api.Canceled);
        Assert.All(bones, bone => Assert.False(bone.IsAnimating(Border.BackgroundProperty)));
        Assert.All(((LoadInViewModel)page.DataContext!).Sections.Skip(1), section => Assert.True(section.IsLoading));
        window.Close();
    }

    [Fact]
    public void LaunchOptionsListThePage() => Assert.Contains(LaunchOptions.PageList(), line => line.TrimStart().StartsWith("load-in "));

    private static (Window Window, LoadInPage Page, Gates Api) Show(bool onUIThread = false)
    {
        var gates = new Gates();
        var page = new LoadInPage { DataContext = new LoadInViewModel(new FakeApi(gates.Delay)) };
        if (onUIThread)
            PrestoAvalonia.SetThread(page, AnimationThread.UIThread);
        var window = SceneHarness.Show(page, 1000, 1100, frames: 3);
        return (window, page, gates);
    }

    private static Border[] Bones(LoadInPage page, string skeleton) =>
        [.. page.GetControl<Panel>(skeleton).GetVisualDescendants().OfType<Border>().Where(Skeleton.GetIsBone)];

    /// <summary>How many colors the middle of <paramref name="bone"/> is drawn in over 1.6 s, longer than a pass of the band.</summary>
    private static int Shades(LoadInPage page, Border bone, Window window)
    {
        var center = SceneHarness.Center(bone, window);
        HashSet<Color> shown = [];
        for (var i = 0; i < 50; i++)
        {
            TestFrames.Tick(2);
            var (pixels, stride) = SceneHarness.Capture(page);
            shown.Add(SceneHarness.PixelAt(pixels, ((int)center.Y * stride / 4) + (int)center.X));
        }
        return shown.Count;
    }

    private static void AssertWaiting(LoadInPage page, (string Bones, string Content) section, bool reduced = false)
    {
        Assert.True(page.GetControl<Panel>(section.Bones).IsEffectivelyVisible);
        Assert.False(page.GetControl<Panel>(section.Content).IsVisible);
        var bones = Bones(page, section.Bones);
        Assert.NotEmpty(bones);
        Assert.All(bones, bone => Assert.True(reduced || bone.Background is IGradientBrush, "a bone was not swept"));
    }

    private static void AssertLoaded(LoadInPage page, (string Bones, string Content) section)
    {
        Assert.False(page.GetControl<Panel>(section.Bones).IsVisible);
        Assert.True(page.GetControl<Panel>(section.Content).IsEffectivelyVisible);
    }

    /// <summary>A delay per request, in the order they are sent, that ends when the test says so.</summary>
    private sealed class Gates
    {
        private readonly List<TaskCompletionSource> _calls = [];

        public IEnumerable<bool> Canceled => _calls.Select(call => call.Task.IsCanceled);

        public Task Delay(TimeSpan latency, CancellationToken token)
        {
            var call = new TaskCompletionSource();
            token.Register(() => call.TrySetCanceled(token));
            _calls.Add(call);
            return call.Task;
        }

        public void Respond(int call) => _calls[call].SetResult();

        public void RespondToAll() => _calls.ForEach(call => call.TrySetResult());
    }
}
