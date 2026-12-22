using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using Microsoft.Extensions.Time.Testing;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using Tempo.Model;
using Tempo.ViewModels;
using Tempo.Views;

namespace Tempo.Tests;

/// <summary>
/// A temporary data root, a fake clock at a fixed noon and manual ticks per test; disposing deletes the root, stops
/// managing <see cref="PrestoAvalonia.MotionPreference"/> and restores <see cref="PrestoDefaults.ReducedMotion"/>.
/// </summary>
public abstract class TempoTestBase : IDisposable
{
    protected const int FrameTime = 16;

    private readonly bool _reducedWas = Presto.Defaults.ReducedMotion;

    protected string Root { get; } = Path.Combine(Path.GetTempPath(), "Tempo.Tests", Guid.NewGuid().ToString("N"));

    protected FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 10, 9, 12, 0, 0, TimeSpan.Zero));

    internal ManualTicks Ticks { get; } = new();

    public void Dispose()
    {
        PrestoAvalonia.MotionPreference = null;
        TestApp.SystemReducedMotion = false;
        Presto.Defaults.ReducedMotion = _reducedWas;
        // A test that never flushes can leave a debounced save writing; the folder is temp, so a few retries then leave it.
        for (var attempt = 0; attempt < 5 && Directory.Exists(Root); attempt++)
        {
            try
            {
                Directory.Delete(Root, recursive: true);
            }
            catch (IOException)
            {
                Thread.Sleep(20);
            }
        }
        GC.SuppressFinalize(this);
    }

    /// <summary>Loads from <see cref="Root"/>, which starts as a saved empty file unless <paramref name="firstRun"/> leaves it missing.</summary>
    protected async Task<MainViewModel> LoadAsync(bool firstRun = false)
    {
        var store = new TempoStore(Root);
        if (!firstRun && !store.Exists)
            await store.SaveAsync(new TempoData());
        return await MainViewModel.LoadAsync(store, Time, Ticks);
    }

    protected async Task<MainViewModel> LoadWithTasksAsync(params string[] titles)
    {
        var vm = await LoadAsync();
        foreach (var title in titles)
        {
            vm.NewTaskTitle = title;
            vm.AddTaskCommand.Execute(null);
        }
        return vm;
    }

    /// <summary>Shows a window straight on the shell, with <paramref name="titles"/> added, and lets it settle.</summary>
    protected Task<(MainWindow Window, MainViewModel ViewModel)> ShowAsync(bool reduced, params string[] titles) =>
        ShowAsync(reduced, () => LoadWithTasksAsync(titles));

    /// <summary>As <see cref="ShowAsync(bool, string[])"/>, with the window at <paramref name="size"/>.</summary>
    protected Task<(MainWindow Window, MainViewModel ViewModel)> ShowAsync(bool reduced, Size size, params string[] titles) =>
        ShowAsync(reduced, () => LoadWithTasksAsync(titles), size);

    /// <summary>Shows a window straight on the shell over the first-run sample data, and lets it settle.</summary>
    protected Task<(MainWindow Window, MainViewModel ViewModel)> ShowSeededAsync(bool reduced, Size? size = null) =>
        ShowAsync(reduced, () => LoadAsync(firstRun: true), size);

    private static async Task<(MainWindow Window, MainViewModel ViewModel)> ShowAsync(bool reduced, Func<Task<MainViewModel>> load, Size? size = null)
    {
        TestFrames.Install();
        var vm = await load();
        vm.Motion = reduced ? MotionPreference.Reduced : MotionPreference.Full;
        var window = new MainWindow { DataContext = vm };
        if (size is { } launch)
            window.UseLaunchSize(launch);
        window.Show();
        TestFrames.Tick(30);
        return (window, vm);
    }

    /// <summary>Shows a window on the intro, which hands off once <paramref name="load"/> completes; ticks nothing.</summary>
    protected async Task<(MainWindow Window, MainViewModel ViewModel)> ShowIntroAsync(Task load, bool reduced = false, bool firstRun = false, Size? size = null)
    {
        TestFrames.Install();
        var vm = await LoadAsync(firstRun);
        vm.Motion = reduced ? MotionPreference.Reduced : MotionPreference.Full;
        var window = new MainWindow { DataContext = vm };
        if (size is { } launch)
            window.UseLaunchSize(launch);
        window.View.Start(load, skipIntro: false);
        window.Show();
        return (window, vm);
    }

    /// <returns>The milliseconds ticked until the view shows the shell.</returns>
    protected static int TickUntilShell(MainWindow window, int limit, Action? eachFrame = null) => TickUntilShell(window.View, limit, eachFrame);

    /// <returns>The milliseconds ticked until <paramref name="view"/> shows the shell.</returns>
    protected static int TickUntilShell(MainView view, int limit, Action? eachFrame = null)
    {
        var elapsed = 0;
        while (view.Content is not ShellView)
        {
            Assert.True(elapsed < limit, $"No handoff within {limit} ms.");
            TestFrames.Tick();
            elapsed += FrameTime;
            eachFrame?.Invoke();
        }
        return elapsed;
    }

    protected static void OpenConfirm(MainViewModel vm, System.Windows.Input.ICommand request)
    {
        vm.OpenSettingsCommand.Execute(null);
        TestFrames.Tick(50);
        request.Execute(null);
        TestFrames.Tick(40);
    }

    protected static void Hold(Window window, int frames = 45)
    {
        var ring = Find<ProgressRing>(window, "Hold");
        ring.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space });
        TestFrames.Tick(frames);
        ring.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Space });
    }

    protected static IEnumerable<Border> Rows(Window window) =>
        Find<ListBox>(window, "TaskList").GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("task-row"));

    protected static Controls SettingsRows(Window window) =>
        window.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Classes.Contains("settings")).Children;

    protected static void AssertAtRest(IEnumerable<Control> rows) =>
        Assert.All(rows, row => Assert.Equal((1d, 0d), (row.Opacity, row.RenderTransform?.Value.M32 ?? 0)));

    /// <summary>Asserts that the settings are closed with their rows back in <paramref name="sheet"/>, and at rest once the entrance a move there replays is over.</summary>
    protected static void AssertClosed(Sheet sheet, Controls rows)
    {
        Assert.False(sheet.Flyout!.IsOpen);
        Assert.Equal(0, sheet.Position.Value);
        Assert.Same(sheet, rows[0].FindAncestorOfType<Sheet>());
        Assert.False(rows[0].IsEffectivelyVisible);
        TestFrames.Tick(45);
        AssertAtRest(rows);
    }

    /// <summary>The overlay layer around the shell's pages, where their rows leave their ghosts.</summary>
    protected static OverlayLayer PagesOverlay(Window window) => OverlayLayer.GetOverlayLayer(Find<DockPanel>(window, "Panels"))!;

    protected static TextBlock ClockBlock(Window window) => Find<TextBlock>(window, "Remaining");

    /// <summary>The canvas of digits morphing over <paramref name="block"/>, if any.</summary>
    protected static Control? Morph(TextBlock block) =>
        AdornerLayer.GetAdornerLayer(block)!.Children.SingleOrDefault(c => AdornerLayer.GetAdornedElement(c) == block);

    protected static string? ClockText(Window window) => ClockBlock(window).Text;

    protected static T Find<T>(Window window, string name) where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

    /// <summary>The opacity the compositor draws, which a render-thread page transition moves without touching <c>Opacity</c>.</summary>
    protected static double DrawnOpacity(Visual visual)
    {
        var server = Member(ElementComposition.GetElementVisual(visual)!, "Server");
        return Convert.ToDouble(Member(server, "Opacity"));
    }

    // Walks declared members only: the composition types re-declare Server with narrower types.
    private static object Member(object owner, string name)
    {
        for (var type = owner.GetType(); type != null; type = type.BaseType)
        {
            if (type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly) is { } property)
                return property.GetValue(owner)!;
        }
        throw new InvalidOperationException($"{owner.GetType()} has no {name}.");
    }
}
