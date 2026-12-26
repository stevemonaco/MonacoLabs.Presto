using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// A scene animated and drawn on Avalonia's render thread by a <see cref="CompositorCanvas"/>, so it keeps running
/// while the UI thread is blocked.
/// </summary>
/// <remarks>
/// The scene is constructed on the UI thread, but from the moment its canvas attaches it belongs to the render thread:
/// <see cref="OnAttached"/>, <see cref="OnMessage"/>, <see cref="OnRender"/> and the callbacks of everything they create
/// run there, and none of them may touch an <see cref="AvaloniaObject"/> except through <see cref="PostToUI"/>. The UI
/// thread reaches an attached scene only through <see cref="CompositorCanvas.Post"/> and
/// <see cref="CompositorCanvas.Invoke{TScene}"/>. <see cref="Now"/>, <see cref="Size"/> and <see cref="Invalidate()"/>
/// hold the compositor lock and are only valid from those callbacks; while no canvas holds the scene they throw
/// <see cref="InvalidOperationException"/>. A scene is attached to one canvas at a time.
/// </remarks>
public abstract class CompositorScene
{
    internal const int BrushCacheLimit = 1024;

    private readonly Dictionary<(uint Color, byte Alpha, double Falloff), IImmutableBrush> _brushes = [];
    private protected readonly List<RoundedFill> _fills = [];

    private CompositorSceneHandler? _handler;

    /// <summary>The engine the render loop ticks this scene with, started from a copy of the main engine's defaults taken on the UI thread at attach.</summary>
    public Engine Engine { get; private set; } = null!;

    /// <summary>The scope everything created in <see cref="OnAttached"/> registers with; the canvas reverts it on detach.</summary>
    public Scope Scope { get; private set; } = null!;

    /// <summary>
    /// Whether the renderer can draw a <see cref="Blend"/> other than <see cref="Blend.Normal"/>; where it cannot, everything
    /// draws as normal. True until something with another blend has drawn and found otherwise; read it on the render thread.
    /// </summary>
    public bool SupportsBlending { get; private protected set; } = true;

    /// <summary>The compositor's clock in milliseconds, which is also the scene engine's time.</summary>
    protected double Now => Handler.Now;

    /// <summary>The size the canvas gave the scene, which <see cref="OnRender"/> is also clipped to.</summary>
    protected Size Size => Handler.Size;

    private CompositorSceneHandler Handler
    {
        get
        {
            var handler = _handler ?? throw new InvalidOperationException("The scene is not attached to a CompositorCanvas.");
            Engine.AssertThreadAffinity();
            return handler;
        }
    }

    /// <summary>Builds the scene's animations; runs with <see cref="Engine"/> ambient and <see cref="Scope"/> current, so <see cref="Presto.Animate(object?, AnimationParams)"/> and friends need no arguments of their own.</summary>
    protected virtual void OnAttached()
    {
    }

    /// <summary>Reacts to a message from <see cref="CompositorCanvas.Post"/>; runs exactly as <see cref="OnAttached"/> does.</summary>
    protected virtual void OnMessage(object message)
    {
    }

    /// <summary>Draws the scene, after every frame its engine ticked.</summary>
    protected abstract void OnRender(ImmediateDrawingContext context, Size size);

    /// <summary>Runs <paramref name="action"/> on the UI thread, which is the only way a scene may reach a control.</summary>
    /// <remarks>
    /// Everything else a scene starts stays on the render thread: <c>OnUpdate</c>, <c>OnComplete</c> and the rest of the
    /// callbacks run there and must not touch an <see cref="AvaloniaObject"/>, and <c>Then()</c> on a scene timer
    /// completes on the thread pool, since the render thread has no synchronization context and the task is created
    /// with <see cref="TaskCreationOptions.RunContinuationsAsynchronously"/>.
    /// </remarks>
    protected void PostToUI(Action action) => Dispatcher.UIThread.Post(action);

    /// <summary>Marks the whole scene for redrawing.</summary>
    protected void Invalidate() => Handler.InvalidateScene();

    /// <summary>A brush this scene caches: the same color and opacity hand back the same instance, opacity rounded to 256 steps.</summary>
    /// <remarks>
    /// Meant for a small palette. The cache is cleared once it holds 1 024 brushes, so a scene
    /// that tweens colors through more distinct values than that allocates again instead of growing without bound.
    /// </remarks>
    protected IImmutableBrush Brush(Color color, double opacity = 1) => Brush(color, opacity, 0);

    /// <summary>As <see cref="Brush(Color, double)"/>; a <paramref name="falloff"/> above 0 fades the brush out over that outer part of the circle it fills.</summary>
    private protected IImmutableBrush Brush(Color color, double opacity, double falloff)
    {
        var key = (color.ToUInt32(), Alpha: Quantize(opacity), falloff);
        if (_brushes.TryGetValue(key, out var brush))
            return brush;
        if (_brushes.Count >= BrushCacheLimit)
            _brushes.Clear();
        return _brushes[key] = falloff > 0
            ? new ImmutableRadialGradientBrush(
                [new(1 - falloff, color), new(1, new Color(0, color.R, color.G, color.B))], key.Alpha / 255d,
                radiusX: RelativeScalar.Middle, radiusY: RelativeScalar.Middle)
            : new ImmutableSolidColorBrush(color, key.Alpha / 255d);
    }

    /// <summary>
    /// Draws what follows, until the result is disposed, as one layer combined with what is under it by <paramref name="blend"/>;
    /// as <see cref="Blend.Normal"/> on a renderer that cannot blend.
    /// </summary>
    /// <remarks>Drawings inside one push cover each other as usual; for each to blend with the ones before it, give each its own push.</remarks>
    protected PushedBlend PushBlend(ImmediateDrawingContext context, Blend blend)
    {
        if (blend == Blend.Normal)
            return default;
        var backend = RenderBackends.For(context);
        SupportsBlending = backend.Supports(RenderFeature.Blending);
        return SupportsBlending ? new PushedBlend(backend, blend) : default;
    }

    /// <summary>
    /// Draws <paramref name="dots"/> in order, each combined by <paramref name="blend"/> with what is under it, the dots before it
    /// included; as <see cref="Blend.Normal"/> on a renderer that cannot blend.
    /// </summary>
    /// <remarks>Made for thousands of dots a frame: keep them in an array of the scene's own and pass a span over it.</remarks>
    protected void FillDots(ImmediateDrawingContext context, ReadOnlySpan<SceneDot> dots, Blend blend = Blend.Normal)
    {
        if (dots.IsEmpty)
            return;
        var backend = RenderBackends.For(context);
        var batched = backend.Supports(RenderFeature.Blending);
        if (blend != Blend.Normal)
            SupportsBlending = batched;
        _fills.Clear();
        foreach (ref readonly var dot in dots)
        {
            var radius = dot.Radius;
            if (radius <= 0)
                continue;
            if (batched)
                _fills.Add(new(Matrix.Identity, new Rect(dot.Center, default(Size)).Inflate(radius), radius, dot.Color, Math.Clamp(dot.Opacity, 0, 1), 0));
            else
                context.DrawEllipse(Brush(dot.Color, dot.Opacity), null, dot.Center, radius, radius);
        }
        if (batched)
            backend.Fill(CollectionsMarshal.AsSpan(_fills), blend);
    }

    /// <summary>
    /// Draws <paramref name="lines"/> through their ranges of <paramref name="points"/> in order, each combined by
    /// <paramref name="blend"/> with what is under it, the lines before it included; as <see cref="Blend.Normal"/>, in segments of one
    /// width and opacity, on a renderer that cannot vary them.
    /// </summary>
    /// <remarks>
    /// Made for hundreds of lines a frame: keep both in arrays of the scene's own and pass spans over them. A translucent line covers
    /// itself again where it crosses itself.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">A line's range is not inside <paramref name="points"/>; nothing is drawn.</exception>
    protected void StrokeLines(ImmediateDrawingContext context, ReadOnlySpan<ScenePoint> points, ReadOnlySpan<SceneLine> lines, Blend blend = Blend.Normal)
    {
        if (lines.IsEmpty)
            return;
        // Slicing throws for a range outside the points.
        foreach (ref readonly var line in lines)
            points.Slice(line.Start, line.Count);
        var backend = RenderBackends.For(context);
        var batched = backend.Supports(RenderFeature.Blending);
        if (blend != Blend.Normal)
            SupportsBlending = batched;
        if (batched)
        {
            backend.Stroke(points, lines, blend);
            return;
        }
        StrokeSegments(context, points, lines, Brush);
    }

    /// <summary>What <see cref="StrokeLines"/> draws on a renderer that cannot vary a line's width or opacity.</summary>
    internal static void StrokeSegments(ImmediateDrawingContext context, ReadOnlySpan<ScenePoint> points, ReadOnlySpan<SceneLine> lines, Func<Color, double, IImmutableBrush> brush)
    {
        foreach (ref readonly var line in lines)
        {
            for (var i = line.Start + 1; i < line.Start + line.Count; i++)
            {
                var (from, to) = (points[i - 1], points[i]);
                var width = (from.Width + to.Width) / 2;
                if (width > 0)
                    context.DrawLine(new ImmutablePen(brush(line.Color, (from.Opacity + to.Opacity) / 2), width), from.Position, to.Position);
            }
        }
    }

    /// <summary>
    /// Fills <paramref name="rect"/> through <paramref name="effect"/>'s program at the values it holds now, its <c>p</c> in DIPs from
    /// the rect's top left, combined by <paramref name="blend"/> with what is under it.
    /// </summary>
    /// <remarks>A scene sets and animates the effect from its own code, on the render thread.</remarks>
    /// <returns>False, having drawn nothing, where the renderer cannot draw shaders or the program is uncompiled or declares a child shader.</returns>
    /// <exception cref="ArgumentException">The program is not a <see cref="ShaderProgramKind.Shader"/>.</exception>
    protected bool FillShader(ImmediateDrawingContext context, ShaderEffect effect, Rect rect, Blend blend = Blend.Normal)
    {
        var program = effect.Program;
        if (program.Kind != ShaderProgramKind.Shader)
            throw new ArgumentException($"A {program.Kind} program cannot fill.", nameof(effect));
        if (!program.IsCompiled || program.Children.Count > 0)
            return false;
        var backend = RenderBackends.For(context);
        if (!backend.Supports(RenderFeature.Shaders))
            return false;
        backend.FillProgram(program, effect.Snapshot, new RoundedRect(rect), blend);
        return true;
    }

    internal int CachedBrushCount => _brushes.Count;

    // Scenes tween opacity every frame, so it is rounded to the 256 steps the framebuffer has anyway; unrounded, the cache would grow without bound.
    private static byte Quantize(double opacity) => (byte)Math.Clamp(Math.Round(opacity * 255), 0, 255);

    /// <summary>The canvas the scene is attached to, kept on the UI thread so a second canvas cannot take it over.</summary>
    internal CompositorCanvas? Canvas { get; set; }

    internal void Attach(CompositorSceneHandler handler, Engine engine, Scope scope)
    {
        _handler = handler;
        Engine = engine;
        Scope = scope;
    }

    internal CompositorSceneHandler? Holder => _handler;

    internal void Detach() => _handler = null;

    internal void RaiseAttached() => OnAttached();

    internal void RaiseMessage(object message) => OnMessage(message);

    internal void Render(ImmediateDrawingContext context) => OnRender(context, Size);
}
