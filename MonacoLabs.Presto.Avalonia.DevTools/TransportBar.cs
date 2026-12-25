using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.DevTools;

/// <summary>
/// Time controls for <see cref="Presto.Engine"/> (freeze, step, dilation) and the latest frame's statistics, flowed onto as
/// many lines as the width needs; a <see cref="Narrow"/> bar starts the statistics on a line of their own.
/// </summary>
internal sealed class TransportBar : Panel
{
    private const double Spacing = 4;

    private static readonly double[] s_dilations = [0.1, 0.25, 0.5, 1, 2];

    private readonly Sparkline _sparkline = new() { Width = 120, Height = 18 };
    private readonly Border _sparklineBox;
    private readonly TextBlock _counters = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
    private readonly TextBlock _speed = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Opacity = 0.7 };
    private readonly TextBlock _hidden = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Text = "hidden · paused" };
    private double _shownFrame = double.NaN;
    private double _shownSpeed = double.NaN;
    private bool _narrow;

    internal TransportBar()
    {
        Margin = new Thickness(6, 4);
        Freeze.Click += (_, _) =>
        {
            if (Presto.Engine.Frozen)
                Presto.Engine.Thaw();
            else
                Presto.Engine.Freeze();
            Refresh();
        };
        Step.Click += (_, _) =>
        {
            Presto.Engine.Freeze().Step();
            Refresh();
        };
        Children.Add(Freeze);
        Children.Add(Step);
        Presets = new ToggleButton[s_dilations.Length];
        for (var i = 0; i < s_dilations.Length; i++)
        {
            var dilation = s_dilations[i];
            var preset = Presets[i] = DevToolsOverlay.Compact(new ToggleButton { Content = $"{dilation}×" });
            preset.Click += (_, _) =>
            {
                Presto.Engine.TimeDilation = dilation;
                Refresh();
            };
            Children.Add(preset);
        }
        _sparklineBox = new Border { Child = _sparkline, Margin = new Thickness(8, 0), VerticalAlignment = VerticalAlignment.Center };
        Children.Add(_sparklineBox);
        Children.Add(_counters);
        Children.Add(_speed);
        Children.Add(_hidden);
        Refresh();
    }

    internal ToggleButton Freeze { get; } = DevToolsOverlay.Compact(new ToggleButton { Content = "Freeze" });

    internal RepeatButton Step { get; } = DevToolsOverlay.Compact(new RepeatButton { Content = "Step", Delay = 400, Interval = 1000 / 60 });

    internal ToggleButton[] Presets { get; }

    /// <summary>Whether the bar is laid out for a narrow overlay: statistics on their own line, no sparkline, abbreviated counters.</summary>
    internal bool Narrow
    {
        get => _narrow;
        set
        {
            if (value == _narrow)
                return;
            _narrow = value;
            _sparklineBox.IsVisible = !value;
            ShowCounters(in Presto.Engine.Diagnostics.LastFrame);
            InvalidateMeasure();
        }
    }

    /// <summary>Syncs the controls with the engine and, when it has run a frame since the last call, samples that frame.</summary>
    internal void Refresh()
    {
        var engine = Presto.Engine;
        Freeze.IsChecked = engine.Frozen;
        _hidden.IsVisible = engine.Hidden && engine.PauseOnHidden;
        for (var i = 0; i < Presets.Length; i++)
            Presets[i].IsChecked = engine.TimeDilation == s_dilations[i];
        if (engine.Speed != _shownSpeed)
        {
            _shownSpeed = engine.Speed;
            _speed.Text = $"speed {_shownSpeed:0.##}×";
        }
        ref readonly var frame = ref engine.Diagnostics.LastFrame;
        if (frame.EngineTime == _shownFrame)
            return;
        _shownFrame = frame.EngineTime;
        var milliseconds = frame.UpdateDuration.TotalMilliseconds;
        _sparkline.Push(milliseconds);
        ShowCounters(in frame);
    }

    private void ShowCounters(in FrameStats frame) => _counters.Text = _narrow
        ? $"{frame.RootsTicked} r · {frame.TweensRendered} tw · {frame.ValuesStepped} sp · {frame.UpdateDuration.TotalMilliseconds:0.00} ms"
        : $"{frame.RootsTicked} roots · {frame.TweensRendered} tweens · {frame.ValuesStepped} springs · {frame.UpdateDuration.TotalMilliseconds:0.00} ms";

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
            child.Measure(Size.Infinity);
        return Flow(availableSize.Width, arrange: false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Flow(finalSize.Width, arrange: true);
        return finalSize;
    }

    // Every line is as tall as the tallest child, so children centered vertically line up across the bar.
    private Size Flow(double width, bool arrange)
    {
        var lineHeight = 0.0;
        foreach (var child in Children)
        {
            if (child.IsVisible)
                lineHeight = Math.Max(lineHeight, child.DesiredSize.Height);
        }

        double x = 0, y = 0, widest = 0;
        var statistics = Children.IndexOf(_sparklineBox);
        var statisticsBroken = false;
        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            if (!child.IsVisible)
                continue;
            var size = child.DesiredSize;
            var statisticsStart = _narrow && i >= statistics && !statisticsBroken;
            if (x > 0 && (x + size.Width > width || statisticsStart))
            {
                (x, y) = (0, y + lineHeight + Spacing);
            }
            statisticsBroken |= statisticsStart;
            if (arrange)
                child.Arrange(new Rect(x, y, size.Width, lineHeight));
            widest = Math.Max(widest, x + size.Width);
            x += size.Width + Spacing;
        }
        return new Size(widest, y + lineHeight);
    }
}
