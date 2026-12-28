using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Lottie;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Pages;

namespace PrestoGallery.Tests;

/// <summary>The Lottie page's Playback lanes: the two spinners, the file picker and the one-shot.</summary>
public sealed class LottiePageTests
{
    private readonly LottiePage _page = new();

    [AvaloniaFact]
    public void TheSpinnersPlayOnTheRenderThreadAndOnTheUiThread()
    {
        Assert.Equal(AnimationThread.PreferCompositor, _page.GetControl<LottieView>("RenderSpinner").Playback!.Thread);
        Assert.Equal(AnimationThread.UIThread, _page.GetControl<LottieView>("UiSpinner").Playback!.Thread);
    }

    [AvaloniaFact]
    public async Task PickingAFilePlaysItFromItsStartAndPickingAnotherStartsThatOne()
    {
        var window = Show();
        var picker = _page.GetControl<ComboBox>("FilePicker");
        var view = _page.GetControl<LottieView>("Picked");
        Assert.Null(picker.SelectedItem);
        Assert.Null(view.Composition);
        Assert.Null(ElementComposition.GetElementChildVisual(view));

        picker.SelectedItem = "spinner.json";
        await Changed(view, from: null);
        TestFrames.Tick(30);
        var spinner = view.Composition!;
        Assert.Empty(spinner.Segments);
        Assert.InRange(Reached(view), 20, 30);

        TestFrames.Tick(30);
        picker.SelectedItem = "toggle.json";
        await Changed(view, from: spinner);
        TestFrames.Tick(10);
        Assert.NotEmpty(view.Composition!.Segments);
        Assert.InRange(Reached(view), 5, 11);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task PickingSeveralFilesInARowShowsOnlyTheLast()
    {
        var picker = _page.GetControl<ComboBox>("FilePicker");
        var view = _page.GetControl<LottieView>("Picked");
        var shown = new List<double>();
        view.PropertyChanged += (_, e) =>
        {
            if (e.Property == LottieView.CompositionProperty)
                shown.Add(view.Composition!.OutPoint);
        };

        foreach (var file in new[] { "orrery.json", "blossom.json", "spinner.json", "trophy.lottie", "toggle.json" })
            picker.SelectedItem = file;
        await Changed(view, from: null);
        await Task.Delay(200);

        Assert.Equal([60], shown);
        Assert.NotEmpty(view.Composition!.Segments);
    }

    [AvaloniaFact]
    public async Task AnOpenedFileIsNotReplacedByAPickStillLoading()
    {
        var picker = _page.GetControl<ComboBox>("FilePicker");
        var view = _page.GetControl<LottieView>("Picked");
        using var asset = AssetLoader.Open(new Uri("avares://PrestoGallery/Assets/Lottie/toggle.json"));
        // Copied to memory, so that Open finishes without giving the pick a chance to resume first.
        var file = new MemoryStream();
        asset.CopyTo(file);
        file.Position = 0;

        picker.SelectedItem = "orrery.json";
        // Long enough for the load to finish on its thread, with only its return to this one still to come.
        Thread.Sleep(200);

        await _page.Open(() => Task.FromResult<Stream>(file));
        await Task.Delay(200);

        Assert.Equal(60, view.Composition!.OutPoint);
        Assert.Null(picker.SelectedItem);
    }

    [AvaloniaFact]
    public async Task AFileThatCannotPlayShowsItsMessageAndOneThatCanPlays()
    {
        var window = Show();
        var picker = _page.GetControl<ComboBox>("FilePicker");
        var view = _page.GetControl<LottieView>("Picked");
        var error = _page.GetControl<TextBlock>("FileError");
        picker.SelectedItem = "spinner.json";

        await _page.Open(() => Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes("{}"))));
        Assert.Equal("Lottie JSON has no finite number 'w'.", error.Text);

        await _page.Open(() => throw new IOException("The file is in use."));
        Assert.Equal("The file is in use.", error.Text);
        Assert.Equal("spinner.json", picker.SelectedItem);
        await Changed(view, from: null);
        Assert.Empty(view.Composition!.Segments);
        Assert.Equal("The file is in use.", error.Text);

        await _page.Open(() => Task.FromResult(AssetLoader.Open(new Uri("avares://PrestoGallery/Assets/Lottie/toggle.json"))));
        Assert.Null(error.Text);
        Assert.Null(picker.SelectedItem);
        TestFrames.Tick(10);
        Assert.NotEmpty(view.Composition.Segments);
        Assert.InRange(Reached(view), 5, 11);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheOneShotCountsItsCompletionsAndReplays()
    {
        var window = Show();
        var completions = _page.GetControl<TextBlock>("Completions");
        Assert.Equal("Not completed yet", completions.Text);

        TestFrames.Tick(60);
        Assert.Equal("Completed 1×", completions.Text);

        SceneHarness.Click(window, _page.GetControl<Button>("Replay"));
        Assert.Equal("Completed 1×", completions.Text);
        TestFrames.Tick(60);
        Assert.Equal("Completed 2×", completions.Text);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("spinner.json", 60, 0)]
    [InlineData("toggle.json", 60, 3)]
    [InlineData("orrery.json", 180, 0)]
    [InlineData("rocket.json", 120, 0)]
    [InlineData("blossom.json", 180, 0)]
    [InlineData("trophy.lottie", 120, 2)]
    public void EveryBundledLottieAssetLoadsAndDrawsPixels(string file, double outPoint, int markers)
    {
        var composition = LottieComposition.Load(new Uri($"avares://PrestoGallery/Assets/Lottie/{file}"));
        Assert.Equal(outPoint, composition.OutPoint);
        Assert.Equal(markers, composition.Segments.Count);

        var view = new LottieView { Composition = composition, Frame = outPoint / 2, Width = 160, Height = 160 };
        var host = new Border { Background = PrestoGallery.Showcase.Palette.Background, Child = view };
        var window = SceneHarness.Show(host, 180, 180, frames: 2);
        var drawn = SceneHarness.CountPixels(host, new Avalonia.Rect(0, 0, 180, 180), PrestoGallery.Showcase.Palette.Background.Color);
        SceneHarness.Close(window);

        Assert.True(drawn > 1000, $"{file} drew only {drawn} non-background pixels");
    }

    [AvaloniaFact]
    public void SwitchingThePlayerPresetLoadsTheChosenComposition()
    {
        var window = Show();
        var picker = _page.GetControl<ComboBox>("PlayerPicker");
        var player = _page.GetControl<LottieView>("Player");
        Assert.Equal(180, player.Composition!.OutPoint);

        picker.SelectedItem = "trophy.lottie";
        TestFrames.Tick(10);
        Assert.Equal(120, player.Composition.OutPoint);
        Assert.Equal(["trophy"], player.Composition.AnimationIds);
        SceneHarness.Close(window);
    }

    // A picked file loads on a pool thread, in real time.
    private static async Task Changed(LottieView view, LottieComposition? from)
    {
        for (var i = 0; i < 500 && view.Composition == from; i++)
            await Task.Delay(10);
        Assert.NotSame(from, view.Composition);
    }

    // Render-thread playback reports only frames it has drawn.
    private Window Show()
    {
        var window = SceneHarness.Show(_page, 1100, 2800);
        HeadlessDrawing.Resume();
        return window;
    }

    // Render-thread playback moves Frame only when it stops.
    // Ten ticks reach 9.36, or 10.32 when the headless render timer, on real time, starts the playback a tick early.
    private static double Reached(LottieView view)
    {
        var playback = view.Playback;
        view.Playback = null;
        var reached = view.Frame;
        view.Playback = playback;
        return reached;
    }
}
