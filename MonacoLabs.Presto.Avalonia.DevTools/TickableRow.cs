using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.DevTools;

/// <summary>One line of the tickable list: a root, a timeline child or a tween, kept across refreshes and updated in place.</summary>
internal sealed partial class TickableRow : INotifyPropertyChanged
{
    private TickableState? _state;
    private double _progress;
    private string _iteration = "";
    private string _target = "";
    private string _detail = "";
    private bool _isEnded;
    private bool _isExpanded;
    private int _shape = -1;
    private int? _valuesStamp;
    private (int Current, double Count) _iterationOf = (-1, 0);

    internal TickableRow(Timer timer, int depth)
    {
        Timer = timer;
        Indent = new Thickness(depth * 14, 0, 0, 0);
        Glyph = timer switch { Timeline => "≡", Animation => "◆", _ => "○" };
        Label = NameOf(timer);
        ScopeName = timer.Scope is { } scope ? $"scope {(scope.Root is { } owner ? Summarize(owner) : scope.GetType().Name)}" : null;
        Hint = timer switch
        {
            Timeline => "Timeline: plays the animations inside it on one clock",
            Animation => "Animation: changes properties of its targets over time",
            _ => "Timer: runs callbacks, and animates nothing itself",
        };
        if (ScopeName != null)
            Hint += $"\nMade in {ScopeName}";
        Origin = timer.Origin;
    }

    internal TickableRow(Tween tween, int depth)
    {
        Tween = tween;
        Indent = new Thickness(depth * 14, 0, 0, 0);
        Glyph = "↳";
        Hint = "Tween: one property of one target";
        Label = tween.Property;
        _target = Summarize(tween.Target);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal Timer? Timer { get; }

    internal Tween? Tween { get; }

    internal int Generation { get; set; }

    public Thickness Indent { get; }

    public string Glyph { get; }

    public string Label { get; }

    public string Hint { get; }

    public string? Origin { get; }

    public string? ScopeName { get; }

    public bool IsExpandable => _shape > 0;

    public bool IsExpanded
    {
        get => _isExpanded;
        set => Set(ref _isExpanded, value);
    }

    public string Target
    {
        get => _target;
        private set => Set(ref _target, value);
    }

    /// <summary>A timer's animated property names, or a tween's values.</summary>
    public string Detail
    {
        get => _detail;
        private set => Set(ref _detail, value);
    }

    public TickableState? State
    {
        get => _state;
        private set
        {
            if (Set(ref _state, value))
                OnPropertyChanged(nameof(StateText));
        }
    }

    public string StateText => _state?.ToString().ToLowerInvariant() ?? "";

    public double Progress
    {
        get => _progress;
        private set => Set(ref _progress, value);
    }

    public string Iteration
    {
        get => _iteration;
        private set => Set(ref _iteration, value);
    }

    public bool IsEnded
    {
        get => _isEnded;
        private set => Set(ref _isEnded, value);
    }

    internal bool Matches(string search) =>
        Label.Contains(search, StringComparison.OrdinalIgnoreCase) ||
        _target.Contains(search, StringComparison.OrdinalIgnoreCase) ||
        ScopeName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true ||
        _detail.Contains(search, StringComparison.OrdinalIgnoreCase);

    /// <summary>Polls the timer or tween; <paramref name="parent"/> is the state of the timer this row sits under, null for a root.</summary>
    internal void Update(TickableState? parent, bool ended)
    {
        IsEnded = ended;
        if (Tween is { } tween)
        {
            Progress = ProgressOf(tween);
            if (ValuesMoved(tween, ref _valuesStamp))
                Detail = Values(tween);
            return;
        }
        var timer = Timer!;
        State = timer.Completed ? TickableState.Completed
            : timer.Canceled ? TickableState.Canceled
            : parent is { } state && state != TickableState.Running ? state
            : parent is null && timer.Paused ? (DetachTracker.IsDetachPaused(timer) ? TickableState.Detached : TickableState.Paused)
            : timer.Began ? TickableState.Running
            : timer.CurrentTime < 0 || (parent is null && timer.Delay > 0) ? TickableState.Delay
            : TickableState.Pending;
        Progress = double.IsPositiveInfinity(timer.IterationCount) ? timer.IterationProgress : timer.Progress;
        if (_iterationOf != (timer.CurrentIteration, timer.IterationCount))
        {
            _iterationOf = (timer.CurrentIteration, timer.IterationCount);
            var count = double.IsPositiveInfinity(timer.IterationCount) ? "∞" : timer.IterationCount.ToString();
            Iteration = $"{timer.CurrentIteration + 1}/{count}";
        }
        var shape = Shape(timer);
        if (shape != _shape)
        {
            _shape = shape;
            OnPropertyChanged(nameof(IsExpandable));
            var (target, properties) = Describe(timer);
            Target = target;
            Detail = string.Join(", ", properties);
        }
    }

    internal static double ProgressOf(Tween tween)
    {
        var time = tween.Parent.IterationTime - tween.StartTime;
        return tween.Duration > 0 ? Math.Clamp(time / tween.Duration, 0, 1) : time >= 0 ? 1 : 0;
    }

    /// <summary>True when <paramref name="tween"/>'s from, current or to value differs from what <paramref name="shown"/> stamps, which it then updates.</summary>
    internal static bool ValuesMoved(Tween tween, ref int? shown)
    {
        var stamp = TweenStamp.Of(tween);
        if (stamp == shown)
            return false;
        shown = stamp;
        return true;
    }

    internal static string Values(Tween tween) => $"{Display(tween.GetFrom())} → {Display(tween.GetTo())}, now {Display(tween.GetCurrent())}";

    /// <summary>The id the app gave <paramref name="timer"/>, or its kind and number: a generated id is only a number.</summary>
    internal static string NameOf(Timer timer)
    {
        if (!int.TryParse(timer.Id, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            return timer.Id;
        return $"{timer switch { Timeline => "Timeline", Animation => "Animation", _ => "Timer" }} {timer.Id}";
    }

    internal static string Display(TweenSnapshot value) =>
        Decimal().Replace(value.Text, m => double.Parse(m.ValueSpan, CultureInfo.InvariantCulture).ToString("0.###", CultureInfo.InvariantCulture));

    [GeneratedRegex(@"-?\d+\.\d{4,}")]
    private static partial Regex Decimal();

    /// <summary>What <paramref name="timer"/> does in a few words, such as "Square X, Rotate": its given id, or its targets and properties.</summary>
    internal static string Summary(Timer timer)
    {
        var name = NameOf(timer);
        if (name == timer.Id)
            return name;
        var (target, properties) = Describe(timer);
        return target.Length == 0 ? name : $"{target} {string.Join(", ", properties.Select(property => property[(property.LastIndexOf('.') + 1)..]))}";
    }

    private static (string Target, List<string> Properties) Describe(Timer timer)
    {
        var targets = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var properties = new List<string>();
        foreach (var tween in AllTweens(timer))
        {
            targets.Add(tween.Target);
            if (!properties.Contains(tween.Property))
                properties.Add(tween.Property);
        }
        var target = targets.Count switch
        {
            0 => "",
            1 => Summarize(targets.First()),
            var count => $"{count} targets",
        };
        return (target, properties);
    }

    /// <summary>The tweens of <paramref name="timer"/>, then those of each of its descendants.</summary>
    internal static IEnumerable<Tween> AllTweens(Timer timer)
    {
        foreach (var tween in timer.Tweens)
            yield return tween;
        foreach (var child in timer.Children)
        {
            foreach (var tween in AllTweens(child))
                yield return tween;
        }
    }

    internal static int Shape(Timer timer)
    {
        var count = 0;
        foreach (var _ in timer.Tweens)
            count++;
        foreach (var child in timer.Children)
            count += 1 + Shape(child);
        return count;
    }

    internal static string Summarize(object target) => target switch
    {
        StyledElement { Name.Length: > 0 } named => named.Name!,
        Control { Parent: Panel panel } control => $"{control.GetType().Name}[{panel.Children.IndexOf(control)}]",
        _ => target.GetType().Name,
    };

    private bool Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
