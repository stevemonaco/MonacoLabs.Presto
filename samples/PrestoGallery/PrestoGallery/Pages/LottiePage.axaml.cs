using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Lottie;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

/// <summary>
/// Lottie playback through <see cref="LottieView"/>: spinners looped from XAML on the render thread and on the UI thread, a
/// view that plays whichever file it is given, a one-shot that reports its end, marker segments played by buttons and on
/// hover, a player scrubbed through Progress with speed, direction and inherited filters, and a timeline that plays a
/// segment beside a sibling.
/// </summary>
public partial class LottiePage : ShowcasePage
{
    // No platform registers .lottie, so Android and iOS also need the generic types such a file falls back to.
    private static readonly FilePickerFileType LottieFiles = new("Lottie")
    {
        Patterns = ["*.json", "*.lottie"],
        MimeTypes = ["application/json", "application/zip+dotlottie", "application/octet-stream"],
        AppleUniformTypeIdentifiers = ["public.json", "public.data"],
    };

    private Animation? _run;
    private int _completions;

    public LottiePage()
    {
        InitializeComponent();
        #region snippet LottieMarkers
        foreach (var segment in Toggle.Composition!.Segments)
        {
            var button = new Button { Content = segment.Name };
            button.Click += (_, _) => Scope.Execute(_ => Toggle.Play(segment.Name!));
            MarkerButtons.Children.Add(button);
        }
        MarkerList.Text = string.Join("   ", Toggle.Composition.Segments.Select(s => $"{s.Name} {s.From}–{s.To}"));
        #endregion
        #region snippet LottieCompleted
        OneShot.PlaybackCompleted += (_, _) => Completions.Text = $"Completed {++_completions}×";
        Replay.Click += (_, _) => OneShot.RestartPlayback();
        #endregion
        SourceCode.CSharp = $"{Snippets.LottiePick}\n\n{Snippets.LottieOpen}";
        OneShotCode.CSharp = Snippets.LottieCompleted;
        MarkerCode.CSharp = Snippets.LottieMarkers;
        TimelineCode.CSharp = Snippets.LottieTimeline;
        Scrub.AddHandler(PointerPressedEvent, (_, _) => _run?.Pause(), RoutingStrategies.Tunnel, handledEventsToo: true);
        Scrub.AddHandler(PointerReleasedEvent, (_, _) => Run(), RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    protected override void OnAttached()
    {
        Run();
        #region snippet LottieTimeline
        Presto.CreateTimeline(new() { Loop = !Presto.Defaults.ReducedMotion, Alternate = true, LoopDelay = 800 })
            .Add(Switch, Recipes.PlayLottie("on", loop: false), 0)
            .Add(SwitchLabel, b => b.Opacity(from: 0).X(from: -24).Duration(333).Ease(Eases.OutQuad), 0);
        #endregion
    }

    private void Run()
    {
        var reverse = ReverseToggle.IsChecked == true;
        var progress = Player.Progress;
        _run?.Revert();
        _run = Scope.Execute(_ => Player.Play(loop: true, reverse: reverse, speed: SpeedSlider.Value));
        _run.IterationProgress = reverse ? 1 - progress : progress;
        PlayerCode.CSharp = $"""
            var run = Player.Play(loop: true, reverse: {(reverse ? "true" : "false")}, speed: {SpeedSlider.Value.ToString("0.##", CultureInfo.InvariantCulture)});
            run.IterationProgress = {(reverse ? "1 - " : "")}Player.Progress;

            // Scrub pressed: the binding drives Progress until it is released and played again
            run.Pause();
            """;
    }

    #region snippet LottiePick
    private async void FilePicked(object? sender, SelectionChangedEventArgs e)
    {
        if (FilePicker.SelectedItem is not string file)
            return;
        FileError.Text = null;
        var composition = await LottieComposition.LoadAsync(new Uri($"avares://PrestoGallery/Assets/Lottie/{file}"));
        if (Equals(FilePicker.SelectedItem, file))
            Picked.Composition = composition;
    }
    #endregion

    private async void OpenFile(object? sender, RoutedEventArgs e)
    {
        var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new() { FileTypeFilter = [LottieFiles] });
        if (files is [var file])
            await Open(file.OpenReadAsync);
    }

    #region snippet LottieOpen
    internal async Task Open(Func<Task<Stream>> openRead)
    {
        try
        {
            await using var stream = await openRead();
            // The browser's file streams only read asynchronously, and FromStream does not.
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            copy.Position = 0;
            Picked.Composition = LottieComposition.FromStream(copy);
            FilePicker.SelectedItem = null;
            FileError.Text = null;
        }
        // Not only FormatException: an unreadable file fails with whatever its platform throws.
        catch (Exception e)
        {
            FileError.Text = e.Message;
        }
    }
    #endregion

    private void PlaybackChanged(object? sender, RoutedEventArgs e)
    {
        if (_run is not null)
            Run();
    }

    private void PlayerPicked(object? sender, SelectionChangedEventArgs e)
    {
        if (Player is null || PlayerPicker.SelectedItem is not string file)
            return;
        Player.Composition = LottieComposition.Load(new Uri($"avares://PrestoGallery/Assets/Lottie/{file}"));
        if (_run is not null)
            Run();
    }
}
