using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonacoLabs.Presto.DevTools;

/// <summary>
/// Playback controls, a scrub track and the tween table for the root of the selection. Controls always act on the root:
/// a selected timeline child is only highlighted on its track. An ended root is controlled only after an explicit revive.
/// </summary>
internal sealed class RootInspector : DockPanel
{
    private readonly StackPanel _controls;
    private readonly TextBlock _time = new() { FontSize = 12, MinWidth = 130, VerticalAlignment = VerticalAlignment.Center };
    private readonly ConditionalWeakTable<Timer, StrongBox<double>> _speeds = new();
    private (double Time, double Duration, double Count) _shownTime;
    private WeakReference? _revived;
    private Timer? _scrubbedRoot;
    private bool _warned;
    private bool _resumeAfterScrub;

    internal RootInspector()
    {
        Track = new ScrubTrack(this) { Margin = new Thickness(6, 2) };
        Play.Click += (_, _) => Root?.Play();
        Pause.Click += (_, _) => Root?.Pause();
        Reverse.Click += (_, _) => Root?.Reverse();
        Restart.Click += (_, _) => Root?.Restart();
        Revive.Click += (_, _) => ConfirmRevive();
        ConfirmRevert.Click += (_, _) =>
        {
            if (Root is not { } root)
                return;
            root.Revert();
            Revert.Flyout?.Hide();
        };
        Revert.Flyout = new Flyout { Content = ConfirmRevert };
        Seek.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && Root is { } root && TryParse(Seek, out var time))
                root.Seek(time);
        };
        Speed.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || Root is not { } root || !TryParse(Speed, out var speed) || speed <= 0)
                return;
            _speeds.TryAdd(root, new StrongBox<double>(root.Speed));
            root.Speed = speed;
        };

        ToolTip.SetTip(Track, "Drag to scrub.\nRed line: now\nTop bar: its loops, with delays in gray\nBars below: the animations inside a timeline\nGold frame: what is selected in the list");
        ToolTip.SetTip(Speed, "Speed; Enter sets it");
        ToolTip.SetTip(Seek, "Time to seek to; Enter seeks");
        _controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { Play, Pause, Reverse, Restart, Seek, Speed, Revert } };
        var header = new WrapPanel { Margin = new Thickness(6, 2), Children = { _time, CreatedAt, _controls, Revive, Warning } };
        _time.Margin = new Thickness(0, 0, 8, 0);
        SetDock(header, Dock.Top);
        var track = new ScrollViewer { Content = Track, MaxHeight = 150 };
        SetDock(track, Dock.Top);
        Children.Add(header);
        Children.Add(track);
        var titles = TweenTable.Header();
        titles.Margin = new Thickness(6, 4, 6, 0);
        SetDock(titles, Dock.Top);
        Children.Add(titles);
        Children.Add(new ScrollViewer { Content = Tweens, Margin = new Thickness(6, 2) });
    }

    internal Timer? Root { get; private set; }

    internal ScrubTrack Track { get; }

    internal TweenTable Tweens { get; } = new();

    internal Button Play { get; } = DevToolsUi.Icon(new Button(), DevToolsUi.PlayIcon, "Play");

    internal Button Pause { get; } = DevToolsUi.Icon(new Button(), DevToolsUi.PauseIcon, "Pause");

    internal Button Reverse { get; } = DevToolsUi.Icon(new Button(), DevToolsUi.ReverseIcon, "Reverse");

    internal Button Restart { get; } = DevToolsUi.Icon(new Button(), DevToolsUi.RestartIcon, "Restart");

    internal TextBox Seek { get; } = DevToolsUi.Box(new TextBox { PlaceholderText = "seek ms", Width = 70, VerticalContentAlignment = VerticalAlignment.Center });

    internal TextBox Speed { get; } = DevToolsUi.Box(new TextBox { Width = 50, VerticalContentAlignment = VerticalAlignment.Center });

    internal Button Revert { get; } = DevToolsUi.Flat(new Button { Content = "Revert…" });

    internal Button ConfirmRevert { get; } = DevToolsUi.Flat(new Button { Content = "Revert to the start values" });

    /// <summary>Shown while the root has completed or been canceled; scrubbing it revives it and can override newer animations.</summary>
    internal Button Revive { get; } = DevToolsUi.Flat(new Button { Content = "Revive" });

    /// <summary>The first app frame of the root's <see cref="Timer.CreationTrace"/>, with the whole trace as its tooltip; hidden without a trace.</summary>
    internal TextBlock CreatedAt { get; } = DevToolsUi.Cell(0.7);

    internal TextBlock Warning { get; } = new() { FontSize = 12, Foreground = Brushes.OrangeRed, IsVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0) };

    private bool Blocked => Root is { } root && (root.Completed || root.Canceled) && root != _revived?.Target;

    internal static Timer RootOf(Timer timer)
    {
        while (timer.Parent is { } parent)
            timer = parent;
        return timer;
    }

    /// <summary>Follows the list selection; the overlay calls it once per frame.</summary>
    internal void Refresh(Timer? selected, Tween? tween)
    {
        var root = selected is null ? null : RootOf(selected);
        if (root != Root)
        {
            Root = root;
            _shownTime = (double.NaN, 0, 0);
            _warned = false;
            Warning.IsVisible = false;
            Revive.Content = "Revive";
            if (root != null)
            {
                Speed.Text = root.Speed.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                Track.Clear();
                Tweens.Clear();
            }
            CreatedAt.Text = root?.CreationTrace is { } trace ? AppFrame(trace) : null;
            CreatedAt.IsVisible = CreatedAt.Text != null;
            ToolTip.SetTip(CreatedAt, root?.CreationTrace?.ToString());
        }
        IsVisible = root != null;
        if (root is null)
            return;
        var blocked = Blocked;
        _controls.IsEnabled = !blocked;
        Revive.IsVisible = blocked;
        if (_shownTime != (root.CurrentTime, root.Duration, root.IterationCount))
        {
            _shownTime = (root.CurrentTime, root.Duration, root.IterationCount);
            _time.Text = double.IsPositiveInfinity(root.IterationCount)
                ? $"{TickableRow.NameOf(root)}  {root.IterationCurrentTime:0} / {root.IterationDuration:0} ms · loop {root.CurrentIteration + 1}"
                : $"{TickableRow.NameOf(root)}  {root.CurrentTime:0} / {root.Duration:0} ms";
        }
        Track.Update(root, tween != null ? Span(ScrubTrack.Origin(tween.Parent) + tween.StartTime, tween.Duration)
            : selected != root ? Span(ScrubTrack.Origin(selected!.Parent!) + selected.Offset, (selected.Delay + selected.Duration) / selected.Speed)
            : null);
        Tweens.Refresh(selected!, tween);
    }

    /// <summary>Pauses the root for scrubbing, remembering whether to resume it; false while the root is ended and not revived.</summary>
    internal bool BeginScrub()
    {
        if (Root is not { } root || Blocked)
            return false;
        _scrubbedRoot = root;
        _resumeAfterScrub = !root.Paused;
        root.Pause();
        return true;
    }

    internal void ScrubTo(double time) => _scrubbedRoot?.Seek(time);

    internal void RestoreSpeeds()
    {
        foreach (var (root, speed) in _speeds)
            root.Speed = speed.Value;
    }

    internal void EndScrub()
    {
        if (_resumeAfterScrub)
            _scrubbedRoot?.Resume();
        _scrubbedRoot = null;
        _resumeAfterScrub = false;
    }

    private static (double, double) Span(double start, double length) => (start, start + length);

    private void ConfirmRevive()
    {
        if (Root is not { } root)
            return;
        if (!_warned && Conflicts(root) is { Length: > 0 } conflicts)
        {
            _warned = true;
            Warning.Text = $"Reviving overrides live tweens: {conflicts}";
            Warning.IsVisible = true;
            Revive.Content = "Revive anyway";
            return;
        }
        _revived = new WeakReference(root);
        Warning.IsVisible = false;
    }

    private static string Conflicts(Timer root) => string.Join(", ", TickableRow.AllTweens(root)
        .Select(tween => TweenTable.NewerOwner(tween) is { } owner ? $"{tween.Property} (#{owner.Id})" : null)
        .Where(conflict => conflict != null));

    private static string? AppFrame(StackTrace trace)
    {
        foreach (var frame in trace.GetFrames())
        {
            if (DiagnosticMethodInfo.Create(frame) is not { DeclaringTypeName: { } type } method || IsPresto(type))
                continue;
            var line = frame.GetFileLineNumber();
            var file = Path.GetFileName(frame.GetFileName());
            return $"created at {type[(type.LastIndexOfAny(['.', '+']) + 1)..]}.{method.Name}" + (file is null ? "" : $" ({file}:{line})");
        }
        return null;
    }

    private static bool IsPresto(string name) => name == "MonacoLabs.Presto" || name.StartsWith("MonacoLabs.Presto.", StringComparison.Ordinal);

    private static bool TryParse(TextBox box, out double value) =>
        double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
