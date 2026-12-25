using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.DevTools;

/// <summary>Time controls for <see cref="Presto.Engine"/> (freeze, step, dilation) and the latest frame's statistics, wrapping where the width runs out.</summary>
internal sealed class TransportBar : WrapPanel
{
    private static readonly double[] s_dilations = [0.1, 0.25, 0.5, 1, 2];

    private readonly (TextBlock Label, string Wide, string Narrow)[] _labels;
    private double _shownFrame = double.NaN;
    private double _shownSpeed = double.NaN;
    private bool _narrow;

    internal TransportBar()
    {
        ItemSpacing = 12;
        LineSpacing = 4;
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
        Presets = new ToggleButton[s_dilations.Length];
        var presets = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < s_dilations.Length; i++)
        {
            var dilation = s_dilations[i];
            var preset = Presets[i] = DevToolsUi.Flat(new ToggleButton { Content = $"{dilation}×", Padding = new Thickness(6, 0) }, $"Run time at {dilation}×");
            preset.Click += (_, _) =>
            {
                Presto.Engine.TimeDilation = dilation;
                Refresh();
            };
            presets.Children.Add(preset);
        }
        var (roots, tweens, springs, milliseconds) = (Label(), Label(), Label(), Label());
        _labels = [(roots, "roots", "r"), (tweens, "tweens", "tw"), (springs, "springs", "sp"), (milliseconds, "ms", "ms")];
        ShowLabels();
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { Freeze, Step } });
        Children.Add(presets);
        Children.Add(new WrapPanel
        {
            ItemSpacing = 10,
            Children =
            {
                Sparkline,
                Pair(Milliseconds, milliseconds, "How long Presto worked on the last frame. At 60 fps a frame has 16.7 ms for everything the app does."),
                Pair(Roots, roots, "Top-level animations, timelines and timers advanced in the last frame. An animation inside a timeline counts as part of the timeline."),
                Pair(Tweens, tweens, "Single property changes in the last frame. An animation has one per property and target, so moving 3 controls in X and Y is 6 tweens."),
                Pair(Springs, springs, "Motion values still moving in the last frame, such as one following a spring. A spring on an Animatable runs as an animation and counts under tweens."),
                Speed,
                HiddenNote,
            },
        });
        ToolTip.SetTip(Sparkline, "Presto's work per frame, over the latest frames");
        ToolTip.SetTip(Speed, "The app's own engine speed (Presto.Engine.Speed), apart from the presets on the left");
        ToolTip.SetTip(HiddenNote, "The app is minimized or in the background, so the engine waits");
        Refresh();
    }

    internal ToggleButton Freeze { get; } = DevToolsUi.Icon(new ToggleButton(), DevToolsUi.PauseIcon, "Freeze", "Freeze the engine");

    internal RepeatButton Step { get; } = DevToolsUi.Icon(new RepeatButton { Delay = 400, Interval = 1000 / 60 }, DevToolsUi.StepIcon, "Step", "Freeze and step one frame; hold to repeat");

    internal ToggleButton[] Presets { get; }

    internal Sparkline Sparkline { get; } = new() { Width = 90, Height = 16, VerticalAlignment = VerticalAlignment.Center };

    internal TextBlock Roots { get; } = Number(22);

    internal TextBlock Tweens { get; } = Number(29);

    internal TextBlock Springs { get; } = Number(22);

    internal TextBlock Milliseconds { get; } = Number(36);

    internal TextBlock Speed { get; } = Label();

    internal TextBlock HiddenNote { get; } = new() { Text = "hidden · paused", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Whether the bar is laid out for a narrow panel, without the sparkline and with abbreviated labels.</summary>
    internal bool Narrow
    {
        get => _narrow;
        set
        {
            if (value == _narrow)
                return;
            _narrow = value;
            Sparkline.IsVisible = !value;
            ShowLabels();
        }
    }

    /// <summary>Syncs the controls with the engine and, when it has run a frame since the last call, samples that frame.</summary>
    internal void Refresh()
    {
        var engine = Presto.Engine;
        Freeze.IsChecked = engine.Frozen;
        HiddenNote.IsVisible = engine.Hidden && engine.PauseOnHidden;
        for (var i = 0; i < Presets.Length; i++)
            Presets[i].IsChecked = engine.TimeDilation == s_dilations[i];
        if (engine.Speed != _shownSpeed)
        {
            _shownSpeed = engine.Speed;
            Speed.Text = $"speed {_shownSpeed:0.##}×";
        }
        ref readonly var frame = ref engine.Diagnostics.LastFrame;
        if (frame.EngineTime == _shownFrame)
            return;
        _shownFrame = frame.EngineTime;
        Sparkline.Push(frame.UpdateDuration.TotalMilliseconds);
        Roots.Text = $"{frame.RootsTicked}";
        Tweens.Text = $"{frame.TweensRendered}";
        Springs.Text = $"{frame.ValuesStepped}";
        Milliseconds.Text = $"{frame.UpdateDuration.TotalMilliseconds:0.00}";
    }

    private void ShowLabels()
    {
        foreach (var (label, wide, narrow) in _labels)
            label.Text = _narrow ? narrow : wide;
    }

    // The width is held for a usual value, so a digit more or less moves nothing beside it.
    private static TextBlock Number(double width) => new() { MinWidth = width, TextAlignment = TextAlignment.Right, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };

    private static TextBlock Label() => new() { Opacity = 0.6, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };

    private static StackPanel Pair(TextBlock number, TextBlock label, string tip)
    {
        var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Height = DevToolsUi.ControlHeight, Background = Brushes.Transparent, Children = { number, label } };
        ToolTip.SetTip(pair, tip);
        return pair;
    }
}
