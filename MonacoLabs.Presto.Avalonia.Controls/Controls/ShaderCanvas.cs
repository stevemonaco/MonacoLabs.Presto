using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// A control filled by a <see cref="ShaderProgramKind.Shader"/> program on the render thread, which supplies the uniforms
/// <c>float2 size</c> (its size in DIPs), <c>float time</c> (seconds since it attached) and <c>float2 pointer</c> (the
/// pointer in its DIPs, or (-1, -1) while outside it) when the program declares them.
/// </summary>
/// <remarks>
/// <see cref="ShaderEffect"/> and its values are set on the UI thread, and a change reaches the render thread on the next
/// compositor frame; <see cref="Animate(AnimationBuilder)"/> animates them on the render thread, where the UI thread's effect
/// never sees the animated values. Where the renderer cannot draw shaders, or the program is uncompiled, the canvas draws
/// <see cref="Background"/>.
/// </remarks>
public sealed class ShaderCanvas : Control
{
    /// <summary>Defines the <see cref="ShaderEffect"/> property.</summary>
    public static readonly StyledProperty<ShaderEffect?> ShaderEffectProperty =
        AvaloniaProperty.Register<ShaderCanvas, ShaderEffect?>(nameof(ShaderEffect), coerce: CoerceShaderEffect);

    /// <summary>Defines the <see cref="Blend"/> property.</summary>
    public static readonly StyledProperty<Blend> BlendProperty =
        AvaloniaProperty.Register<ShaderCanvas, Blend>(nameof(Blend));

    /// <summary>Defines the <see cref="TimeWrap"/> property.</summary>
    public static readonly StyledProperty<double> TimeWrapProperty =
        AvaloniaProperty.Register<ShaderCanvas, double>(nameof(TimeWrap), 3600, validate: static wrap => wrap > 0);

    /// <summary>Defines the <see cref="ReducedTime"/> property.</summary>
    public static readonly StyledProperty<double> ReducedTimeProperty =
        AvaloniaProperty.Register<ShaderCanvas, double>(nameof(ReducedTime));

    /// <summary>Defines the <see cref="Background"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BackgroundProperty =
        AvaloniaProperty.Register<ShaderCanvas, IBrush?>(nameof(Background));

    internal readonly CompositorCanvas Canvas = new();
    private readonly Action _flush;
    private readonly List<Follower> _followers = [];
    private TopLevel? _tracked;
    private Point _pointer = ShaderCanvasScene.Outside;
    private bool _flushing;
    private bool _changed;

    /// <summary>Creates an empty canvas.</summary>
    public ShaderCanvas()
    {
        _flush = Flush;
        VisualChildren.Add(Canvas);
    }

    /// <summary>The effect whose program fills the canvas; null, the default, draws <see cref="Background"/>.</summary>
    /// <exception cref="ArgumentException">Set to an effect whose program is not a <see cref="ShaderProgramKind.Shader"/>.</exception>
    public ShaderEffect? ShaderEffect
    {
        get => GetValue(ShaderEffectProperty);
        set => SetValue(ShaderEffectProperty, value);
    }

    /// <summary>How the fill combines with what is under the canvas; <see cref="Blend.Normal"/> by default.</summary>
    public Blend Blend
    {
        get => GetValue(BlendProperty);
        set => SetValue(BlendProperty, value);
    }

    /// <summary>The seconds after which <c>time</c> starts again from 0, 3 600 by default, so a program with a known period can loop seamlessly.</summary>
    /// <exception cref="ArgumentException">Set to 0 or less.</exception>
    public double TimeWrap
    {
        get => GetValue(TimeWrapProperty);
        set => SetValue(TimeWrapProperty, value);
    }

    /// <summary>The seconds <c>time</c> stands at while <see cref="Presto.Engine"/> asks for reduced motion; 0 by default.</summary>
    public double ReducedTime
    {
        get => GetValue(ReducedTimeProperty);
        set => SetValue(ReducedTimeProperty, value);
    }

    /// <summary>What the canvas draws where it cannot draw its program, or has none.</summary>
    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>The scene of the current attach, null while the canvas is outside the visual tree.</summary>
    internal ShaderCanvasScene? Scene { get; private set; }

    /// <summary>Counts the detaches and effect swaps, each of which ends the animations started before it.</summary>
    internal int Generation { get; private set; }

    /// <summary>Raised after each detach and effect swap moves <see cref="Generation"/> on.</summary>
    internal event Action? AnimationsEnded;

    /// <summary>Plays <paramref name="builder"/> on the render thread, its targets the uniforms of <see cref="ShaderEffect"/>; call it from the UI thread only.</summary>
    /// <remarks>
    /// The builder's reduced form is picked by <see cref="Presto.Engine"/>'s flags now. Called before the canvas is shown, the
    /// animation starts once it is.
    /// </remarks>
    /// <exception cref="InvalidOperationException"><see cref="ShaderEffect"/> is null.</exception>
    public ShaderAnimation Animate(AnimationBuilder builder)
    {
        if (ShaderEffect is null)
            throw new InvalidOperationException("Set ShaderEffect before animating it.");
        var parameters = builder.Resolve() with { WhenReduced = null };
        var handle = new ShaderAnimation(this);
        Canvas.Invoke<ShaderCanvasScene>(scene => scene.Play(handle, parameters));
        return handle;
    }

    /// <inheritdoc cref="Animate(AnimationBuilder)"/>
    public ShaderAnimation Animate(Action<AnimationBuilder> build) => Animate(Presto.Build(build));

    /// <summary>
    /// Sets the <c>float</c> or <c>int</c> uniform <paramref name="uniform"/> of <see cref="ShaderEffect"/> to <paramref name="value"/>
    /// on each of its changes while the canvas is attached, until the result is disposed; call it from the UI thread only.
    /// </summary>
    /// <remarks>It writes the UI thread's effect, as a set from code does, and keeps writing the effect it was given after a swap.</remarks>
    /// <exception cref="InvalidOperationException"><see cref="ShaderEffect"/> is null.</exception>
    /// <exception cref="ArgumentException">The program is compiled and declares no such uniform of one component.</exception>
    public IDisposable Follow(string uniform, MotionValue value) => AddFollower(uniform, value, null);

    /// <summary>Sets the <c>float2</c> uniform <paramref name="uniform"/> of <see cref="ShaderEffect"/> to (<paramref name="x"/>, <paramref name="y"/>), as <see cref="Follow(string, MotionValue)"/> does.</summary>
    /// <exception cref="InvalidOperationException"><see cref="ShaderEffect"/> is null.</exception>
    /// <exception cref="ArgumentException">The program is compiled and declares no such uniform of two components.</exception>
    public IDisposable Follow(string uniform, MotionValue x, MotionValue y) => AddFollower(uniform, x, y);

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        var effect = ShaderEffect;
        foreach (var follower in _followers)
            follower.Start();
        FilteredImage.Resubscribe(null, effect, OnEffectChanged);
        Presto.Engine.ReducedMotionChanged += OnReducedMotionChanged;
        // Set before the inner canvas attaches, so the scene is built from it and the animations queued before the show follow.
        Canvas.Scene = Scene = new ShaderCanvasScene(effect, effect?.Snapshot ?? default, Generation, Settings);
        TrackPointer();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        foreach (var follower in _followers)
            follower.Stop();
        FilteredImage.Resubscribe(ShaderEffect, null, OnEffectChanged);
        Presto.Engine.ReducedMotionChanged -= OnReducedMotionChanged;
        Generation++;
        AnimationsEnded?.Invoke();
        Canvas.Scene = Scene = null;
        TrackPointer();
        _pointer = ShaderCanvasScene.Outside;
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShaderEffectProperty)
        {
            Generation++;
            AnimationsEnded?.Invoke();
        }
        if (Scene is null)
            return;
        if (change.Property == ShaderEffectProperty)
        {
            var effect = change.GetNewValue<ShaderEffect?>();
            FilteredImage.Resubscribe(change.GetOldValue<ShaderEffect?>(), effect, OnEffectChanged);
            var snapshot = effect?.Snapshot ?? default;
            var generation = Generation;
            Canvas.Invoke<ShaderCanvasScene>(scene => scene.Use(effect, snapshot, generation));
            TrackPointer();
        }
        else if (change.Property == BlendProperty || change.Property == TimeWrapProperty || change.Property == ReducedTimeProperty || change.Property == BackgroundProperty)
        {
            var settings = Settings;
            Canvas.Invoke<ShaderCanvasScene>(scene => scene.Configure(settings));
        }
    }

    private ShaderCanvasScene.Settings Settings => new(Blend, TimeWrap, ReducedTime, Background?.ToImmutable());

    // Ahead of the render pass, so every uniform set since the last pass arrives in one message on the next compositor frame;
    // a commit callback would be too late, as a message sent from one rides the commit after.
    private void OnEffectChanged(ShaderEffect effect)
    {
        _changed = true;
        Schedule();
    }

    private void Schedule()
    {
        if (_flushing)
            return;
        _flushing = true;
        Dispatcher.UIThread.Post(_flush, DispatcherPriority.Normal);
    }

    private void Flush()
    {
        _flushing = false;
        if (Scene is null)
            return;
        var snapshot = _changed && ShaderEffect is { } effect ? effect.Snapshot : default;
        var pointer = _pointer;
        _changed = false;
        Canvas.Invoke<ShaderCanvasScene>(scene => scene.Apply(snapshot, pointer));
    }

    // On the top level, tunneling and with handled events too, so the controls laid over the canvas do not hide the pointer.
    private void TrackPointer()
    {
        var top = Scene is not null && ShaderCanvasScene.Declares(ShaderEffect, "pointer", ShaderUniformType.Float2) ? TopLevel.GetTopLevel(this) : null;
        if (top == _tracked)
            return;
        _tracked?.RemoveHandler(PointerMovedEvent, OnPointerMoved);
        _tracked?.RemoveHandler(PointerExitedEvent, OnPointerExited);
        _tracked = top;
        top?.AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        top?.AddHandler(PointerExitedEvent, OnPointerExited, RoutingStrategies.Direct, handledEventsToo: true);
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        var position = e.GetPosition(this);
        MovePointer(new Rect(Bounds.Size).Contains(position) ? position : ShaderCanvasScene.Outside);
    }

    private void OnPointerExited(object? sender, PointerEventArgs e) => MovePointer(ShaderCanvasScene.Outside);

    private void MovePointer(Point pointer)
    {
        if (pointer == _pointer)
            return;
        _pointer = pointer;
        Schedule();
    }

    private Follower AddFollower(string uniform, MotionValue x, MotionValue? y)
    {
        var effect = ShaderEffect ?? throw new InvalidOperationException("Set ShaderEffect before following a value into it.");
        effect.Validate(uniform, y is null ? 1 : 2);
        var follower = new Follower(this, effect, uniform, x, y);
        _followers.Add(follower);
        if (Scene is not null)
            follower.Start();
        return follower;
    }

    private void OnReducedMotionChanged(Engine engine)
    {
        var (reducedMotion, reduceAll) = (engine.OwnDefaults.ReducedMotion, engine.OwnDefaults.ReduceAll);
        Canvas.Invoke<ShaderCanvasScene>(scene => scene.Motion(reducedMotion, reduceAll));
    }

    internal static ShaderEffect? CoerceShaderEffect(AvaloniaObject host, ShaderEffect? effect) =>
        effect is { Program.Kind: not ShaderProgramKind.Shader }
            ? throw new ArgumentException($"A {host.GetType().Name} takes a Shader program, not a {effect.Program.Kind}.", nameof(ShaderEffect))
            : effect;

    private sealed class Follower(ShaderCanvas canvas, ShaderEffect effect, string uniform, MotionValue x, MotionValue? y) : IDisposable
    {
        public void Start()
        {
            Write(x);
            x.Changed += Write;
            if (y is not null)
                y.Changed += Write;
        }

        public void Stop()
        {
            x.Changed -= Write;
            if (y is not null)
                y.Changed -= Write;
        }

        public void Dispose()
        {
            if (canvas._followers.Remove(this))
                Stop();
        }

        private void Write(MotionValue _)
        {
            if (y is null)
                effect.Set(uniform, x.Value);
            else
                effect.Set(uniform, new Point(x.Value, y.Value));
        }
    }
}
