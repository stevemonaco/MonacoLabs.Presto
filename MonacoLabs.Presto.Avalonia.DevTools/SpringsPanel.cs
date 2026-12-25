using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.DevTools;

/// <summary>The engine's moving <see cref="MotionValue"/>s and every property of the registered <see cref="Animatable"/>s: value, target and a speed sparkline.</summary>
internal sealed class SpringsPanel : StackPanel
{
    private const string Columns = "2*,*,*,120";

    private readonly Dictionary<object, Entry> _entries = new(ReferenceEqualityComparer.Instance);
    private int _generation;

    internal SpringsPanel() => Margin = new Thickness(6, 2);

    internal static Grid Header() => DevToolsUi.Titles(
        Columns,
        ("Name", "The property an Animatable moves, or, for a motion value, whether it follows a spring or is coasting"),
        ("Now", "Its value in the current frame"),
        ("Target", "Where it is heading; empty when it has no target, as while coasting"),
        ("Speed", "How fast the value is changing, over the latest frames"));

    /// <summary>Polls the springs; the overlay calls it once per frame.</summary>
    internal void Refresh()
    {
        var diagnostics = Presto.Engine.Diagnostics;
        var now = Presto.Engine.Now;
        _generation++;
        foreach (var value in diagnostics.ActiveValues)
        {
            var entry = Find(value) ?? Add(value, value.FollowSpring != null ? "Motion value (spring)" : "Motion value (velocity)");
            var polled = (value.Value, value.SpringTarget);
            if (entry.Polled != polled)
            {
                entry.Polled = polled;
                entry.Value.Text = Format(value.Value);
                entry.Target.Text = value.SpringTarget is { } settling ? Format(settling) : "";
            }
            entry.Sample(value.Value, now);
        }
        foreach (var animatable in diagnostics.Animatables)
        {
            foreach (var (property, animation) in animatable.Animations)
            {
                var entry = Find(animation) ?? Add(animation, $"{(animatable.Targets.Count > 0 ? TickableRow.Summarize(animatable.Targets[0]) : "")}.{property}");
                if (FirstTween(animation) is { } first && entry.Polled != (TweenStamp.Of(first), null))
                {
                    entry.Polled = (TweenStamp.Of(first), null);
                    var current = first.GetCurrent();
                    entry.Value.Text = TickableRow.Display(current);
                    entry.Target.Text = TickableRow.Display(first.GetTo());
                    entry.Number = current.Channels.Length == 0 ? current.Number : double.NaN;
                }
                entry.Sample(entry.Number, now);
            }
        }
        foreach (var (key, entry) in _entries)
        {
            if (entry.Generation == _generation)
                continue;
            _entries.Remove(key);
            Children.Remove(entry.Row);
        }
        IsVisible = _entries.Count > 0;
    }

    private Entry? Find(object key)
    {
        if (_entries.TryGetValue(key, out var entry))
            entry.Generation = _generation;
        return entry;
    }

    private Entry Add(object key, string label)
    {
        var entry = _entries[key] = new Entry(label) { Generation = _generation };
        Children.Add(entry.Row);
        return entry;
    }

    private static Tween? FirstTween(Animation animation)
    {
        foreach (var tween in animation.Tweens)
            return tween;
        return null;
    }

    private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private sealed class Entry
    {
        private double _last = double.NaN;
        private double _time;

        internal Entry(string label)
        {
            var name = DevToolsUi.Cell();
            name.Text = label;
            Row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(Columns),
                Children = { name, Value, Target, Speed },
            };
            for (var i = 0; i < Row.Children.Count; i++)
                Grid.SetColumn(Row.Children[i], i);
        }

        internal Grid Row { get; }

        internal TextBlock Value { get; } = DevToolsUi.Cell();

        internal TextBlock Target { get; } = DevToolsUi.Cell();

        internal Sparkline Speed { get; } = new() { Height = 14, VerticalAlignment = VerticalAlignment.Center };

        /// <summary>What the texts were last built from: a motion value's value and spring target, or the <see cref="TweenStamp"/> of an animation's first tween.</summary>
        internal (double, double?) Polled { get; set; } = (double.NaN, null);

        /// <summary>An animation's current number, NaN for a color or complex one, as of <see cref="Polled"/>.</summary>
        internal double Number { get; set; } = double.NaN;

        internal int Generation { get; set; }

        internal void Sample(double number, double now)
        {
            if (!double.IsFinite(number))
                return;
            if (double.IsNaN(_last))
                (_last, _time) = (number, now);
            if (now <= _time)
                return;
            Speed.Push(Math.Abs(number - _last) / (now - _time));
            (_last, _time) = (number, now);
        }
    }
}
