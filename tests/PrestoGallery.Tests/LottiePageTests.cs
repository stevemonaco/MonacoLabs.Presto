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
    public void PickingAFilePlaysItFromItsStartAndPickingAnotherStartsThatOne()
    {
        var window = Show();
        var picker = _page.GetControl<ComboBox>("FilePicker");
        var view = _page.GetControl<LottieView>("Picked");
        Assert.Null(picker.SelectedItem);
        Assert.Null(view.Composition);
        Assert.Null(ElementComposition.GetElementChildVisual(view));

        picker.SelectedItem = "spinner.json";
        TestFrames.Tick(30);
        Assert.Empty(view.Composition!.Segments);
        Assert.InRange(Reached(view), 20, 30);

        TestFrames.Tick(30);
        picker.SelectedItem = "toggle.json";
        TestFrames.Tick(10);
        Assert.NotEmpty(view.Composition.Segments);
        Assert.InRange(Reached(view), 5, 11);
        SceneHarness.Close(window);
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
        Assert.Equal("Lottie JSON has no numeric 'w'.", error.Text);

        await _page.Open(() => throw new IOException("The file is in use."));
        Assert.Equal("The file is in use.", error.Text);
        Assert.Equal("spinner.json", picker.SelectedItem);

        await _page.Open(() => Task.FromResult(AssetLoader.Open(new Uri("avares://PrestoGallery/Assets/Lottie/toggle.json"))));
        Assert.Null(error.Text);
        Assert.Null(picker.SelectedItem);
        TestFrames.Tick(10);
        Assert.NotEmpty(view.Composition!.Segments);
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
