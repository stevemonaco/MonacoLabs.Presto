using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Shapes;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// A determinate ring that draws <see cref="Value"/> clockwise from the top, whole or split into <see cref="Segments"/>
/// arcs. With a <see cref="HoldDuration"/> it is also a hold-to-confirm control: pressing it fills it, and
/// <see cref="Confirmed"/> is raised, then <see cref="Command"/> executed, when it is full.
/// </summary>
/// <remarks>
/// <para>
/// It takes the size it is given, so set its <c>Width</c> and <c>Height</c>. <see cref="Value"/> is drawn as it is. To ease to each new value, bind it through <c>{presto:Follow}</c> or
/// <see cref="Follow.Bind(AvaloniaObject, AvaloniaProperty, Avalonia.Data.BindingBase, FollowParams?)"/>, which snap
/// under <see cref="PrestoDefaults.ReducedMotion"/>; to draw a <see cref="MotionValue"/>, bind it with
/// <see cref="Follow.Bind(AvaloniaObject, AvaloniaProperty, MotionValue, FollowParams?)"/>.
/// </para>
/// <para>
/// A hold, by the pointer or by Space or Enter while focused, fills the ring linearly from its value over the share of
/// <see cref="HoldDuration"/> left, under reduced motion too, since the wait is the confirmation. Letting go rewinds it to
/// its value over <see cref="MotionTokens.Short"/>, at once under reduced motion.
/// </para>
/// <para>
/// Losing focus, being disabled, being hidden and leaving the visual tree let go of a hold too. While one stands, until the
/// pointer or key that started it is let go, no other press or key starts another.
/// </para>
/// </remarks>
public sealed class ProgressRing : Control, ICustomHitTest
{
    /// <summary>The share drawn, 0 to 1.</summary>
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<ProgressRing, double>(nameof(Value));

    /// <summary>How many arcs the ring is split into; 1 by default.</summary>
    public static readonly StyledProperty<int> SegmentsProperty =
        AvaloniaProperty.Register<ProgressRing, int>(nameof(Segments), 1, validate: count => count > 0);

    /// <summary>The space between two segments, in degrees; 6 by default.</summary>
    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<ProgressRing, double>(nameof(Gap), 6);

    /// <summary>The stroke thickness; 4 by default.</summary>
    public static readonly StyledProperty<double> ThicknessProperty =
        AvaloniaProperty.Register<ProgressRing, double>(nameof(Thickness), 4);

    /// <summary>The drawn part; white by default.</summary>
    public static readonly StyledProperty<IBrush> FillProperty =
        AvaloniaProperty.Register<ProgressRing, IBrush>(nameof(Fill), Brushes.White);

    /// <summary>The track under it; 40 % white by default.</summary>
    public static readonly StyledProperty<IBrush> TrackProperty =
        AvaloniaProperty.Register<ProgressRing, IBrush>(nameof(Track), new ImmutableSolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)));

    /// <summary>Milliseconds a hold takes to fill an empty ring; 0, the default, takes no holds.</summary>
    public static readonly StyledProperty<double> HoldDurationProperty =
        AvaloniaProperty.Register<ProgressRing, double>(nameof(HoldDuration));

    /// <summary>Executed with <see cref="CommandParameter"/> when a hold fills the ring; while it cannot execute, the ring is disabled.</summary>
    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<ProgressRing, ICommand?>(nameof(Command));

    /// <summary>The parameter <see cref="Command"/> is queried and executed with.</summary>
    public static readonly StyledProperty<object?> CommandParameterProperty =
        AvaloniaProperty.Register<ProgressRing, object?>(nameof(CommandParameter));

    private Path[] _fills = [];
    private Size _built;
    // The pointer or key that started the standing hold.
    private object? _holder;
    private Animation? _hold;
    private bool _confirmed;
    private double _rest;
    private bool _canExecute = true;

    /// <summary>Creates an empty ring.</summary>
    public ProgressRing() => Build();

    /// <summary>Raised when a hold fills the ring.</summary>
    public event EventHandler? Confirmed;

    /// <summary>Raised when a hold starts, before <see cref="Value"/> moves.</summary>
    public event EventHandler? HoldStarted;

    /// <summary>Raised when a hold ends before the ring is full, let go or because the ring lost focus, was disabled, was hidden or was detached.</summary>
    public event EventHandler? HoldCanceled;

    /// <inheritdoc cref="ValueProperty"/>
    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <inheritdoc cref="SegmentsProperty"/>
    public int Segments
    {
        get => GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    /// <inheritdoc cref="GapProperty"/>
    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    /// <inheritdoc cref="ThicknessProperty"/>
    public double Thickness
    {
        get => GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    /// <inheritdoc cref="FillProperty"/>
    public IBrush Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <inheritdoc cref="TrackProperty"/>
    public IBrush Track
    {
        get => GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    /// <inheritdoc cref="HoldDurationProperty"/>
    public double HoldDuration
    {
        get => GetValue(HoldDurationProperty);
        set => SetValue(HoldDurationProperty, value);
    }

    /// <inheritdoc cref="CommandProperty"/>
    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    /// <inheritdoc cref="CommandParameterProperty"/>
    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    /// <inheritdoc/>
    protected override bool IsEnabledCore => base.IsEnabledCore && _canExecute;

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty)
        {
            Draw();
        }
        else if (change.Property == SegmentsProperty || change.Property == FillProperty || change.Property == TrackProperty)
        {
            Build();
        }
        else if (change.Property == GapProperty)
        {
            Reshape();
        }
        else if (change.Property == ThicknessProperty)
        {
            foreach (var child in VisualChildren)
                ((Path)child).StrokeThickness = Thickness;
            Reshape();
        }
        else if (change.Property == HoldDurationProperty)
        {
            Focusable = HoldDuration > 0;
        }
        else if (change.Property == CommandProperty)
        {
            if (this.IsAttachedToVisualTree())
            {
                if (change.GetOldValue<ICommand?>() is { } old)
                    old.CanExecuteChanged -= OnCanExecuteChanged;
                if (change.GetNewValue<ICommand?>() is { } command)
                    command.CanExecuteChanged += OnCanExecuteChanged;
            }
            QueryCanExecute();
        }
        else if (change.Property == CommandParameterProperty)
        {
            QueryCanExecute();
        }
        else if (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled)
        {
            LetGo();
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Animate.AddVisibilityHandler(this, OnVisibilityChanged);
        if (Command is { } command)
            command.CanExecuteChanged += OnCanExecuteChanged;
        QueryCanExecute();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Animate.RemoveVisibilityHandler(this, OnVisibilityChanged);
        LetGo(atOnce: true);
        if (Command is { } command)
            command.CanExecuteChanged -= OnCanExecuteChanged;
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in VisualChildren)
            ((Control)child).Measure(availableSize);
        return default;
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (finalSize != _built)
        {
            _built = finalSize;
            ShapeArcs();
        }
        foreach (var child in VisualChildren)
            ((Control)child).Arrange(new Rect(finalSize));
        return finalSize;
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    // The paths are hit only on their strokes, so a press in the ring's hole would miss it.
    bool ICustomHitTest.HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    /// <inheritdoc/>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (HoldDuration <= 0 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        e.Pointer.Capture(this);
        e.Handled = true;
        Hold(e.Pointer);
    }

    /// <inheritdoc/>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        Release(e.Pointer);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (HoldDuration <= 0 || e.Key is not (Key.Space or Key.Enter))
            return;
        e.Handled = true;
        Hold(e.Key);
    }

    /// <inheritdoc/>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        Release(e.Key);
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        LetGo();
    }

    private void OnVisibilityChanged(object? sender, EventArgs e)
    {
        if (!IsEffectivelyVisible)
            LetGo(atOnce: true);
    }

    private void OnCanExecuteChanged(object? sender, EventArgs e) => QueryCanExecute();

    private void QueryCanExecute()
    {
        var canExecute = Command?.CanExecute(CommandParameter) ?? true;
        if (canExecute == _canExecute)
            return;
        _canExecute = canExecute;
        UpdateIsEffectivelyEnabled();
    }

    private void Build()
    {
        VisualChildren.Clear();
        _fills = new Path[Segments];
        for (var i = 0; i < Segments; i++)
            VisualChildren.Add(Arc(Track));
        for (var i = 0; i < Segments; i++)
            VisualChildren.Add(_fills[i] = Arc(Fill));
        Reshape();
    }

    private void Reshape()
    {
        _built = default;
        InvalidateArrange();
    }

    private Path Arc(IBrush brush) =>
        new() { Stroke = brush, StrokeThickness = Thickness, StrokeLineCap = PenLineCap.Round };

    private void ShapeArcs()
    {
        var radius = Math.Max(0, (Math.Min(_built.Width, _built.Height) - Thickness) / 2);
        var center = new Point(_built.Width / 2, _built.Height / 2);
        var count = _fills.Length;
        var span = 360d / count;
        var gap = count > 1 ? Math.Min(Gap, span) : 0;
        for (var i = 0; i < count; i++)
        {
            var geometry = ArcGeometry(center, radius, (i * span) + (gap / 2), ((i + 1) * span) - (gap / 2));
            ((Path)VisualChildren[i]).Data = geometry;
            _fills[i].Data = geometry;
        }
        Draw();
    }

    private void Draw()
    {
        var count = _fills.Length;
        for (var i = 0; i < count; i++)
            DrawAccessor.Apply(_fills[i], 0, Math.Clamp((Value * count) - i, 0, 1));
    }

    private static StreamGeometry ArcGeometry(Point center, double radius, double from, double to)
    {
        Point At(double degrees) => center + new Vector(Math.Sin(degrees * Math.PI / 180), -Math.Cos(degrees * Math.PI / 180)) * radius;

        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        // Two halves, so a whole ring's arc never ends where it starts and neither half needs the large-arc flag.
        context.BeginFigure(At(from), false);
        context.ArcTo(At((from + to) / 2), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
        context.ArcTo(At(to), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
        context.EndFigure(false);
        return geometry;
    }

    private void Hold(object input)
    {
        if (_holder is not null)
            return;
        _holder = input;
        _confirmed = false;
        _rest = Value;
        HoldStarted?.Invoke(this, EventArgs.Empty);
        if (_holder is null)
            return;
        _hold = this.Animate(new AvaloniaAnimationParams
        {
            [nameof(Value)] = 1,
            Duration = HoldDuration * Math.Max(0, 1 - Value),
            Ease = Eases.None,
            OnComplete = _ => Confirm(),
        });
    }

    private void Confirm()
    {
        _confirmed = true;
        Confirmed?.Invoke(this, EventArgs.Empty);
        if (Command is { } command && command.CanExecute(CommandParameter))
            command.Execute(CommandParameter);
    }

    private void Release(object input)
    {
        if (input.Equals(_holder))
            LetGo();
    }

    // An animation of a detached control pauses, so a ring leaving the screen lands at once.
    private void LetGo(bool atOnce = false)
    {
        if (_holder is null)
            return;
        _holder = null;
        _hold?.Pause();
        _hold = null;
        if (!_confirmed)
            HoldCanceled?.Invoke(this, EventArgs.Empty);
        this.Animate(new AvaloniaAnimationParams
        {
            [nameof(Value)] = _rest,
            Duration = atOnce || Engine.Current.Defaults.ReducedMotion ? 0 : Recipes.Tokens.Short,
            Ease = Recipes.Tokens.Ease,
            OnComplete = rewind => rewind.Revert(),
        });
    }

    private sealed class Peer : ControlAutomationPeer, IRangeValueProvider
    {
        private const double ReportInterval = 1000;

        private readonly ProgressRing _ring;
        private readonly Timer _report;
        private double _reported;

        public Peer(ProgressRing ring) : base(ring)
        {
            _ring = ring;
            _reported = Value;
            _report = Presto.CreateTimer(new TimerParams { Autoplay = false, Duration = ReportInterval * Globals.TimeScale, OnComplete = _ => Report() });
            ring.PropertyChanged += HandleRingChanged;
        }

        public bool IsReadOnly => true;

        public double Minimum => 0;

        public double Maximum => 1;

        public double Value => Math.Clamp(_ring.Value, 0, 1);

        public double SmallChange => double.NaN;

        public double LargeChange => double.NaN;

        public void SetValue(double value) => throw new InvalidOperationException("A progress ring's value is read-only.");

        protected override AutomationControlType GetAutomationControlTypeCore() =>
            _ring.HoldDuration > 0 ? AutomationControlType.Button : AutomationControlType.ProgressBar;

        protected override object? GetProviderCore(Type providerType) =>
            providerType == typeof(IRangeValueProvider) && _ring.HoldDuration > 0 ? null : base.GetProviderCore(providerType);

        // Follow and a hold change Value on every frame, so the changes of an interval are reported as one.
        private void HandleRingChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == ValueProperty && _report.Paused)
                _report.Restart();
        }

        private void Report()
        {
            var value = Value;
            if (_ring.HoldDuration > 0 || value == _reported)
                return;
            RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, _reported, value);
            _reported = value;
        }
    }
}
