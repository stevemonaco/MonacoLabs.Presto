using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// Draws its child through raster distortions, in this order: a noise <see cref="Turbulence"/>, a <see cref="Goo"/> that fuses
/// nearby shapes, a <see cref="Glitch"/>, then a <see cref="ShaderEffect"/>. At identity the child draws live; otherwise a snapshot of
/// it is drawn through the filters within the control's bounds, retaken whenever the child draws something new.
/// </summary>
/// <remarks>
/// Under <see cref="PrestoDefaults.ReducedMotion"/>, read at each draw, the three distortions draw as identity while a
/// <see cref="ShaderEffect"/> still applies; a change of the flag redraws at once.
/// </remarks>
public sealed class Distort : Decorator
{
    /// <summary>Defines the <see cref="Turbulence"/> property.</summary>
    public static readonly StyledProperty<double> TurbulenceProperty = AvaloniaProperty.Register<Distort, double>(nameof(Turbulence));

    /// <summary>Defines the <see cref="TurbulenceScale"/> property.</summary>
    public static readonly StyledProperty<double> TurbulenceScaleProperty = AvaloniaProperty.Register<Distort, double>(nameof(TurbulenceScale), 32);

    /// <summary>Defines the <see cref="TurbulencePhase"/> property.</summary>
    public static readonly StyledProperty<double> TurbulencePhaseProperty = AvaloniaProperty.Register<Distort, double>(nameof(TurbulencePhase));

    /// <summary>Defines the <see cref="Goo"/> property.</summary>
    public static readonly StyledProperty<double> GooProperty = AvaloniaProperty.Register<Distort, double>(nameof(Goo));

    /// <summary>Defines the <see cref="Glitch"/> property.</summary>
    public static readonly StyledProperty<double> GlitchProperty = AvaloniaProperty.Register<Distort, double>(nameof(Glitch));

    /// <summary>Defines the <see cref="ShaderEffect"/> property.</summary>
    public static readonly StyledProperty<ShaderEffect?> ShaderEffectProperty = FilteredImage.ShaderEffectProperty.AddOwner<Distort>();

    // Each render of a visual replaces its composition draw list, the only trace Avalonia leaves that a descendant redrew.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_DrawList")]
    [return: UnsafeAccessorType("Avalonia.Rendering.Composition.Drawing.CompositionRenderData, Avalonia.Base")]
    private static extern object? DrawList([UnsafeAccessorType("Avalonia.Rendering.Composition.CompositionDrawListVisual, Avalonia.Base")] object visual);

    // Raised on the UI thread after each commit, which every redraw ends in; unlike a frame request it costs nothing while nothing changes.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "add_AfterCommit")]
    private static extern void AddAfterCommit(Avalonia.Rendering.Composition.Compositor compositor, Action? handler);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "remove_AfterCommit")]
    private static extern void RemoveAfterCommit(Avalonia.Rendering.Composition.Compositor compositor, Action? handler);

    static Distort() => AffectsRender<Distort>(TurbulenceProperty, TurbulenceScaleProperty, TurbulencePhaseProperty, GooProperty, GlitchProperty,
        ShaderEffectProperty);

    /// <summary>How far seeded noise displaces the child's pixels, in DIPs: 0 leaves them in place.</summary>
    public double Turbulence
    {
        get => GetValue(TurbulenceProperty);
        set => SetValue(TurbulenceProperty, value);
    }

    /// <summary>The feature size of the <see cref="Turbulence"/> noise in DIPs; defaults to 32.</summary>
    public double TurbulenceScale
    {
        get => GetValue(TurbulenceScaleProperty);
        set => SetValue(TurbulenceScaleProperty, value);
    }

    /// <summary>How far the <see cref="Turbulence"/> noise has flowed along x, in multiples of <see cref="TurbulenceScale"/>; animate it for liquid motion.</summary>
    public double TurbulencePhase
    {
        get => GetValue(TurbulencePhaseProperty);
        set => SetValue(TurbulencePhaseProperty, value);
    }

    /// <summary>The blur radius in DIPs that is thresholded back to hard edges, fusing shapes closer than it like metaballs: 0 leaves the child unchanged.</summary>
    public double Goo
    {
        get => GetValue(GooProperty);
        set => SetValue(GooProperty, value);
    }

    /// <summary>
    /// How far, in DIPs, the red and blue channels split from green and seeded horizontal bands shift: 0 leaves the child
    /// unchanged. The bands are seeded by the value, so a held strength holds still and an animated one flickers.
    /// </summary>
    public double Glitch
    {
        get => GetValue(GlitchProperty);
        set => SetValue(GlitchProperty, value);
    }

    /// <summary>
    /// A <see cref="ShaderProgramKind.ColorFilter"/> program that maps each pixel, or a <see cref="ShaderProgramKind.Shader"/> program whose
    /// alpha masks the snapshot, applied after the distortions; its <c>p</c> is in DIPs from the control's top left, and a declared
    /// <c>float2 size</c> is the control's size. A <c>Shader</c> that declares <c>uniform shader content;</c> draws instead of the snapshot
    /// and samples it, as the distortions left it, through <c>content.eval(p)</c>, past its edges by
    /// <see cref="Shaders.ShaderEffect.TileMode"/>. Null, the default, applies none.
    /// </summary>
    /// <exception cref="ArgumentException">Set to an effect whose program is a <see cref="ShaderProgramKind.Blender"/>.</exception>
    public ShaderEffect? ShaderEffect
    {
        get => GetValue(ShaderEffectProperty);
        set => SetValue(ShaderEffectProperty, value);
    }

    private Snapshot? _snapshot;
    private CompositionVisual? _hidden;
    private Vector3D _hiddenScale;
    private readonly List<object?> _drawLists = [];
    private Avalonia.Rendering.Composition.Compositor? _watched;
    private Action? _check;
    private Action? _redraw;
    private Engine? _engine;

    /// <summary>How many snapshots of the child have been taken.</summary>
    internal int Snapshots { get; private set; }

    /// <summary>How many times the child's subtree has been checked for a redraw.</summary>
    internal int Checks { get; private set; }

    internal PixelSize? SnapshotSize => _snapshot?.Bitmap.PixelSize;

    internal int SnapshotReferences => _snapshot?.References ?? 0;

    internal SourceImage? SnapshotSource => _snapshot?.Source;

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var distorts = (Turbulence != 0 || Goo > 0 || Glitch != 0) && !Engine.Current.Defaults.ReducedMotion;
        if (Child is not { } child || (!distorts && ShaderEffect is null))
        {
            Release();
            return;
        }
        var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        if (_snapshot?.Scaling != scaling)
            Take(child, scaling);
        Hide(child);
        var bitmap = _snapshot!.Bitmap;
        var operation = new DistortDrawOperation(bitmap, new Rect(child.Bounds.Position, VisualSnapshot.SizeOf(bitmap, scaling)),
            new Rect(Bounds.Size), distorts ? (Turbulence, TurbulenceScale, TurbulencePhase, Goo, Glitch) : default,
            ShaderEffect is { } shader ? FilterElement.Program.Of(shader) : null, _snapshot.Retain(), _snapshot.Source);
        context.Custom(operation);
        // An immediate context, such as a RenderTargetBitmap or VisualSnapshot, renders synchronously and never disposes.
        if (operation.Rendered)
            operation.Dispose();
    }

    private void Take(Control child, double scaling)
    {
        _snapshot?.Dispose();
        _snapshot = new Snapshot(VisualSnapshot.Render(child, scaling), scaling);
        Snapshots++;
        _drawLists.Clear();
        Watch();
    }

    private void Watch()
    {
        if (_watched is not null || ElementComposition.GetElementVisual(this)?.Compositor is not { } compositor)
            return;
        _watched = compositor;
        AddAfterCommit(compositor, _check ??= Check);
    }

    // The child stays in layout and keeps its own properties; only its composition visual is scaled to nothing, which Avalonia never resets.
    private void Hide(Control child)
    {
        if (_hidden is not null || ElementComposition.GetElementVisual(child) is not { } visual)
            return;
        _hidden = visual;
        _hiddenScale = visual.Scale;
        visual.Scale = default;
    }

    private void Check()
    {
        Checks++;
        // The first check after a snapshot only records the draw lists, since the child may have drawn in the same pass.
        var first = _drawLists.Count == 0;
        if (_snapshot is null || Child is not { } child || !Redrew(child) || first)
            return;
        _snapshot.Dispose();
        _snapshot = null;
        InvalidateVisual();
    }

    // Records the draw lists of the child's subtree, returning whether any differs from the last record.
    private bool Redrew(Control child)
    {
        var changed = false;
        var i = 0;
        foreach (var visual in child.GetSelfAndVisualDescendants())
        {
            var drawList = ElementComposition.GetElementVisual(visual) is { } element ? DrawList(element) : null;
            changed |= i == _drawLists.Count || !ReferenceEquals(_drawLists[i], drawList);
            if (i == _drawLists.Count)
                _drawLists.Add(drawList);
            else
                _drawLists[i] = drawList;
            i++;
        }
        if (i < _drawLists.Count)
        {
            _drawLists.RemoveRange(i, _drawLists.Count - i);
            changed = true;
        }
        return changed;
    }

    private void Release()
    {
        _snapshot?.Dispose();
        _snapshot = null;
        _drawLists.Clear();
        if (_watched is not null)
            RemoveAfterCommit(_watched, _check);
        _watched = null;
        if (_hidden is null)
            return;
        _hidden.Scale = _hiddenScale;
        _hidden = null;
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ChildProperty)
            Release();
        else if (change.Property == ShaderEffectProperty && this.IsAttachedToVisualTree())
            FilteredImage.Resubscribe(change.OldValue as ShaderEffect, change.NewValue as ShaderEffect, OnShaderChanged);
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _engine = ReducedMotionFollowers.Add(_redraw ??= InvalidateVisual);
        FilteredImage.Resubscribe(null, ShaderEffect, OnShaderChanged);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Release();
        FilteredImage.Resubscribe(ShaderEffect, null, OnShaderChanged);
        if (_engine is null)
            return;
        ReducedMotionFollowers.Remove(_engine, _redraw!);
        _engine = null;
    }

    private void OnShaderChanged(ShaderEffect effect) => InvalidateVisual();

    // Disposed once the control and every draw operation still holding it let go; draw operations are released on the render thread.
    private sealed class Snapshot(WriteableBitmap bitmap, double scaling) : IDisposable
    {
        private int _references = 1;

        ~Snapshot() => bitmap.Dispose();

        public WriteableBitmap Bitmap => bitmap;
        public SourceImage Source { get; } = new(bitmap);
        public double Scaling => scaling;
        public int References => Volatile.Read(ref _references);

        public Snapshot Retain()
        {
            Interlocked.Increment(ref _references);
            return this;
        }

        public void Dispose()
        {
            if (Interlocked.Decrement(ref _references) != 0)
                return;
            GC.SuppressFinalize(this);
            Source.Dispose();
            bitmap.Dispose();
        }
    }
}
