using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// One surface that becomes another when its content changes: its size, corners, background and shadow move to the new
/// content's on one spring, while the old content blurs and fades out and the new one in.
/// </summary>
/// <remarks>
/// The size is real layout size, so neighbors make room, and a change mid-morph goes on from the size, corners, colors and speed on screen.
/// Both contents are laid out at their final size, so text never reflows, and the surface grows from its own alignment.
/// A content's root sets what the surface becomes through <see cref="SurfaceCornerRadiusProperty"/>,
/// <see cref="SurfaceBackgroundProperty"/> and <see cref="SurfaceBoxShadowProperty"/>, and elements with the same
/// <see cref="KeyProperty"/> in both contents glide from one place to the other. Under
/// <see cref="PrestoDefaults.ReducedMotion"/>, read as each morph starts, the shape lands at once and the contents cross-fade.
/// </remarks>
public sealed class MorphSurface : ContentControl
{
    /// <summary>The shadow under the surface, for a content that sets no <see cref="SurfaceBoxShadowProperty"/>.</summary>
    public static readonly StyledProperty<BoxShadows> BoxShadowProperty =
        Border.BoxShadowProperty.AddOwner<MorphSurface>();

    /// <summary>
    /// The shape's timing and ease, the builder's only; null (the default) is a spring of bounce 0.25 over 500 ms. The contents
    /// keep their own timing.
    /// </summary>
    /// <remarks>Setting a builder that animates a property or sets anything else throws <see cref="NotSupportedException"/>.</remarks>
    public static readonly StyledProperty<AnimationBuilder?> MotionProperty =
        AvaloniaProperty.Register<MorphSurface, AnimationBuilder?>(nameof(Motion));

    /// <summary>On a content's root: the corner radius the surface takes, any large one making a pill; null (the default) is the surface's own.</summary>
    public static readonly AttachedProperty<CornerRadius?> SurfaceCornerRadiusProperty =
        AvaloniaProperty.RegisterAttached<MorphSurface, Control, CornerRadius?>("SurfaceCornerRadius");

    /// <summary>On a content's root: the background the surface takes; null (the default) is the surface's own.</summary>
    public static readonly AttachedProperty<IBrush?> SurfaceBackgroundProperty =
        AvaloniaProperty.RegisterAttached<MorphSurface, Control, IBrush?>("SurfaceBackground");

    /// <summary>On a content's root: the shadow the surface takes; null (the default) is the surface's own.</summary>
    public static readonly AttachedProperty<BoxShadows?> SurfaceBoxShadowProperty =
        AvaloniaProperty.RegisterAttached<MorphSurface, Control, BoxShadows?>("SurfaceBoxShadow");

    /// <summary>
    /// On an element inside a content: the key it shares with an element of the next content, which then glides from the place
    /// and size of this one instead of fading; null (the default) is none.
    /// </summary>
    /// <remarks>
    /// Keys count inside one surface only, the first element with a key standing for it. The arriving element is drawn, as a
    /// picture cropped to its box, so what moves in it holds still until it lands.
    /// </remarks>
    public static readonly AttachedProperty<string?> KeyProperty =
        AvaloniaProperty.RegisterAttached<MorphSurface, Control, string?>("Key");

    private readonly List<Glide> _glides = [];
    private readonly Stage _stage;
    private readonly Border _surface;
    private readonly ContentSizeTransition _resize;
    private readonly Look _look = new();

    private Slot? _current;
    private bool _lands = true;
    private Size _natural;
    private Appearance _to;
    private Animation? _reshaping;
    private Size _clipped;
    // Held during a morph, whose edges and contents would otherwise step from pixel to pixel, each on its own.
    private IDisposable? _unrounded;
    private bool _rounds = true;
    // What the content shown replaced, and the opacity it had, until the pass that lays the new one out.
    private (Slot Slot, double Opacity)? _replaced;

    static MorphSurface()
    {
        // A templated control clips by default, which would cut the shadow off.
        ClipToBoundsProperty.OverrideDefaultValue<MorphSurface>(false);
        AffectsArrange<MorphSurface>(BackgroundProperty, CornerRadiusProperty, BoxShadowProperty, HorizontalAlignmentProperty, VerticalAlignmentProperty);
        AffectsArrange<Control>(SurfaceCornerRadiusProperty, SurfaceBackgroundProperty, SurfaceBoxShadowProperty);
    }

    /// <summary>Creates an empty surface.</summary>
    public MorphSurface()
    {
        PrestoAvalonia.EnsureInitialized();
        // Local, so a theme's ContentControl template cannot replace the surface.
        Template = null;
        _stage = new Stage(this);
        _surface = new Border { Child = _stage, UseLayoutRounding = false };
        VisualChildren.Add(_surface);
        LogicalChildren.Add(_surface);
        _resize = new ContentSizeTransition(_surface, Timing(), record: false, scoped: false) { Drawing = Draw };
        // After the transition's own handler, which decides whether a new size eases.
        _surface.LayoutUpdated += OnLaidOut;
    }

    /// <inheritdoc cref="BoxShadowProperty"/>
    public BoxShadows BoxShadow
    {
        get => GetValue(BoxShadowProperty);
        set => SetValue(BoxShadowProperty, value);
    }

    /// <inheritdoc cref="MotionProperty"/>
    public AnimationBuilder? Motion
    {
        get => GetValue(MotionProperty);
        set => SetValue(MotionProperty, value);
    }

    /// <summary>Gets the corner radius the surface takes for <paramref name="content"/>.</summary>
    public static CornerRadius? GetSurfaceCornerRadius(Control content) => content.GetValue(SurfaceCornerRadiusProperty);

    /// <summary>Sets the corner radius the surface takes for <paramref name="content"/>.</summary>
    public static void SetSurfaceCornerRadius(Control content, CornerRadius? value) => content.SetValue(SurfaceCornerRadiusProperty, value);

    /// <summary>Gets the background the surface takes for <paramref name="content"/>.</summary>
    public static IBrush? GetSurfaceBackground(Control content) => content.GetValue(SurfaceBackgroundProperty);

    /// <summary>Sets the background the surface takes for <paramref name="content"/>.</summary>
    public static void SetSurfaceBackground(Control content, IBrush? value) => content.SetValue(SurfaceBackgroundProperty, value);

    /// <summary>Gets the shadow the surface takes for <paramref name="content"/>.</summary>
    public static BoxShadows? GetSurfaceBoxShadow(Control content) => content.GetValue(SurfaceBoxShadowProperty);

    /// <summary>Sets the shadow the surface takes for <paramref name="content"/>.</summary>
    public static void SetSurfaceBoxShadow(Control content, BoxShadows? value) => content.SetValue(SurfaceBoxShadowProperty, value);

    /// <summary>Gets the key <paramref name="element"/> shares with its counterpart in another content.</summary>
    public static string? GetKey(Control element) => element.GetValue(KeyProperty);

    /// <summary>Sets the key <paramref name="element"/> shares with its counterpart in another content.</summary>
    public static void SetKey(Control element, string? value) => element.SetValue(KeyProperty, value);

    // Which side the surface grows from, as the share of its free space that lies left of it and above it.
    private Vector Anchor => new(
        HorizontalAlignment switch { HorizontalAlignment.Left => 0, HorizontalAlignment.Right => 1, _ => .5 },
        VerticalAlignment switch { VerticalAlignment.Top => 0, VerticalAlignment.Bottom => 1, _ => .5 });

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        // Before the base, so the presenter becomes the content's logical parent and a leaving content keeps its styles and data.
        if (change.Property == ContentProperty)
            Swap();
        base.OnPropertyChanged(change);
        if (change.Property == ContentProperty)
        {
            if (Content is ILogical content)
                LogicalChildren.Remove(content);
        }
        else if (change.Property == ContentTemplateProperty)
        {
            if (_current is not null)
                _current.ContentTemplate = ContentTemplate;
        }
        else if (change.Property == UseLayoutRoundingProperty)
        {
            if (change.Priority == BindingPriority.Animation || _unrounded is not null)
                return;
            _rounds = UseLayoutRounding;
            foreach (var child in _stage.Children)
            {
                if (child is Slot slot)
                    slot.UseLayoutRounding = _rounds;
            }
        }
        else if (change.Property == MotionProperty)
        {
            _resize.Timing = Timing();
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (_stage.Available != availableSize)
        {
            _stage.Available = availableSize;
            _stage.InvalidateMeasure();
            _surface.InvalidateMeasure();
        }
        // Unbounded, so neither a spring past the space there is nor a content that fills it stops the resize; the stage keeps the contents within it.
        _surface.Measure(Size.Infinity);
        return _surface.DesiredSize;
    }

    /// <inheritdoc/>
    protected override void ArrangeCore(Rect finalRect)
    {
        base.ArrangeCore(finalRect);
        if (_unrounded is null || _resize.Natural is not { } natural)
            return;
        // Around the pixels it will rest on, so it does not shift by a fraction of one as it lands.
        var free = Bounds.Size - natural;
        var rest = Bounds.Position + new Vector(
            HorizontalAlignment == HorizontalAlignment.Stretch ? 0 : free.Width * Anchor.X,
            VerticalAlignment == VerticalAlignment.Stretch ? 0 : free.Height * Anchor.Y);
        Bounds = Bounds.Translate(LayoutHelper.RoundLayoutPoint(rest, LayoutHelper.GetLayoutScale(this)) - rest);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = new Size(Math.Max(finalSize.Width, _surface.DesiredSize.Width), Math.Max(finalSize.Height, _surface.DesiredSize.Height));
        _surface.Arrange(Placed(size, finalSize, Anchor));
        return finalSize;
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Rest();
    }

    private static Rect Placed(Size size, Size within, Vector anchor) =>
        new(new Point((within.Width - size.Width) * anchor.X, (within.Height - size.Height) * anchor.Y), size);

    private LayoutMotion Timing() => (Motion is { } motion
        ? LayoutMotion.Timing(motion, "The content decides what the surface becomes, so MorphSurface.Motion takes only timing and an ease.")
        : new LayoutMotion(0, Ease: new Spring(bounce: .25, duration: 500 * Globals.TimeScale))) with
    { LandsWhenReduced = true };

    private void Swap()
    {
        var morphs = _current is not null && IsLoaded && IsEffectivelyVisible;
        if (!morphs)
            Rest();
        if (_current is { } old)
        {
            if (morphs)
                _replaced ??= (old, old.Opacity);
            // One replaced before it was ever laid out, or laid out empty, has nothing to show.
            if (morphs && old.Bounds.Size != default)
                Leave(old);
            else
                Drop(old);
        }
        _current = Returning();
        var arriving = _current is null;
        if (_current is null)
        {
            _current = new Slot { Content = Content, ContentTemplate = ContentTemplate, UseLayoutRounding = _rounds };
            _stage.Children.Add(_current);
            if (((ILogical)_current).IsAttachedToLogicalTree)
                _current.UpdateChild();
        }
        if (morphs)
            Enter(_current, arriving);
        _stage.InvalidateMeasure();
    }

    // A control has one parent, so the slot of a content set again while it leaves must be reused.
    private Slot? Returning()
    {
        foreach (var child in _stage.Children)
        {
            if (child is not Slot slot || !Equals(slot.Content, Content))
                continue;
            if (slot.ContentTemplate == ContentTemplate)
                return slot;
            Drop(slot);
            return null;
        }
        return null;
    }

    private void Enter(Slot slot, bool arriving)
    {
        slot.Leaving = null;
        slot.IsHitTestVisible = true;
        var tokens = Recipes.Tokens;
        var reduced = Engine.Current.Defaults.ReducedMotion;
        slot.Motion?.Cancel();
        if (reduced)
            Presto.Set(slot, new AnimationParams { ["Scale"] = 1, ["Blur"] = 0 });
        else if (arriving)
            Presto.Set(slot, new AnimationParams { ["Scale"] = tokens.Scale, ["Blur"] = tokens.BlurRadius });
        if (arriving)
            Presto.Set(slot, new AnimationParams { ["Opacity"] = 0 });
        slot.Motion = Play(slot, reduced ? tokens.Short : tokens.Short * 1.5, 1, reduced ? null : (1, 0), _ => LandGlides());
    }

    private void Leave(Slot slot)
    {
        slot.Leaving = slot.Bounds.Size;
        slot.IsHitTestVisible = false;
        var tokens = Recipes.Tokens;
        slot.Motion?.Cancel();
        slot.Motion = Play(slot, tokens.Short, 0, Engine.Current.Defaults.ReducedMotion ? null : (tokens.Scale, tokens.BlurRadius), _ => Drop(slot));
    }

    private static Animation Play(Control target, double duration, double opacity, (double Scale, double Blur)? shape, Action<Timer>? completed)
    {
        using var origin = PrestoDiagnostics.Origin("MorphSurface");
        var motion = new AnimationParams { ["Opacity"] = opacity, Duration = duration, Ease = Eases.OutQuad, OnComplete = completed };
        if (shape is var (scale, blur))
            (motion.Properties["Scale"], motion.Properties["Blur"]) = (scale, blur);
        return Presto.Animate(target, motion);
    }

    private void Drop(Slot slot)
    {
        slot.Motion?.Cancel();
        _stage.Children.Remove(slot);
        slot.Content = null;
        slot.ShowAll();
    }

    private void Rest()
    {
        _replaced = null;
        EndGlides();
        for (var i = _stage.Children.Count - 1; i >= 0; i--)
        {
            var slot = (Slot)_stage.Children[i];
            if (slot == _current)
                slot.Motion?.Complete();
            else
                Drop(slot);
        }
        _resize.Cancel();
        Land(_to);
        Draw();
        _resize.Natural = null;
        _lands = true;
        // Invalid until it is laid out again, so a pass elsewhere while this is hidden does not record the old size.
        _surface.InvalidateMeasure();
    }

    private void OnLaidOut(object? sender, EventArgs e)
    {
        if (_resize.Natural is not { } natural)
            return;
        var to = CurrentAppearance();
        // The tolerance of the resize itself, which layout rounding can move by a pixel.
        var resized = Math.Abs(natural.Width - _natural.Width) > 1 || Math.Abs(natural.Height - _natural.Height) > 1;
        if (_lands || to != _to || resized)
        {
            _natural = natural;
            if (_lands || Engine.Current.Defaults.ReducedMotion || (to == _to && _resize.Completed))
                Land(to);
            else
                Morph(to);
            _lands = false;
        }
        else if (_resize.Completed && _reshaping is { Completed: true })
        {
            Settle();
            Round();
        }
        StartGlides();
        Draw();
    }

    private Appearance CurrentAppearance()
    {
        var root = _current?.Child ?? this;
        return new Appearance(
            root.GetValue(SurfaceCornerRadiusProperty) ?? CornerRadius,
            root.GetValue(SurfaceBackgroundProperty) ?? Background,
            root.GetValue(SurfaceBoxShadowProperty) ?? BoxShadow);
    }

    private void Land(Appearance to)
    {
        _reshaping?.Cancel();
        _reshaping = null;
        _to = to;
        Settle();
        Round();
    }

    private void Settle()
    {
        // Layout rounding puts the size read during a resize off by up to half a pixel, and the corners' limit with it.
        if (_resize is { Completed: true, Natural: { } natural })
            _natural = natural;
        (_look.CornerRadius, _look.BoxShadow, _look.Background) = (Limited(_to.CornerRadius, _natural), _to.BoxShadow, _to.Background);
    }

    // Once nothing eases any more, the surface goes back to whole pixels.
    private void Round()
    {
        if (_unrounded is null)
            return;
        _unrounded.Dispose();
        _unrounded = null;
        InvalidateMeasure();
    }

    private void Morph(Appearance to)
    {
        _to = to;
        _unrounded ??= SetValue(UseLayoutRoundingProperty, false, BindingPriority.Animation);
        var from = _look.Background ?? Faded(to.Background);
        var end = to.Background ?? Faded(from);
        var blends = Blends(from) && Blends(end);
        _look.Background = blends ? from : to.Background;
        var reshape = new AnimationParams
        {
            [nameof(Look.CornerRadius)] = TweenValue.Of(Limited(to.CornerRadius, _natural)),
            [nameof(Look.BoxShadow)] = TweenValue.Of(to.BoxShadow),
            // Before the resize, which clips the content to the corners of the same frame.
            Priority = TimerParams.DefaultPriority - 1,
            OnRender = _ => Draw(),
            OnComplete = _ =>
            {
                Settle();
                Draw();
                if (_resize.Completed)
                    Round();
            },
        };
        if (blends)
            reshape.Properties[nameof(Look.Background)] = TweenValue.Of(end);
        _reshaping = Ease(_look, _reshaping, reshape);
    }

    private Animation Ease(object target, Animation? last, AnimationParams parameters)
    {
        var motion = _resize.Timing.Current;
        var running = ContentSizeTransition.Running(target, motion, last, out var spring);
        last?.Cancel();
        using var origin = PrestoDiagnostics.Origin("MorphSurface");
        var animation = Presto.Animate(target, parameters with { Duration = motion.Duration, Delay = running is null ? motion.Delay : 0, Ease = motion.Ease });
        for (var next = animation._headTween; next is not null && running is not null; (next, running) = (next._next, running._next))
            ThrownSpring.Carry(running, next, spring!);
        return animation;
    }

    private void StartGlides()
    {
        if (_replaced is not var (old, opacity) || _current is not { } current)
            return;
        _replaced = null;
        current.ShowAll();
        if (Engine.Current.Defaults.ReducedMotion)
        {
            EndGlides();
            return;
        }

        var leaving = Pieces(old);
        foreach (var (key, piece) in Pieces(current))
        {
            var end = PlaceOf(piece, current, current);
            if (end.Width <= 0 || end.Height <= 0)
                continue;
            var glide = _glides.Find(glide => glide.Key == key);
            if (glide is null)
            {
                if (!leaving.TryGetValue(key, out var from) || from == piece || PlaceOf(from, old, _stage) is not { Height: > 0 } start)
                    continue;
                old.Hide(from);
                glide = new Glide(key) { Box = start };
                _glides.Add(glide);
            }
            Aim(glide, current, piece, end, glide.View?.Opacity ?? opacity);
        }
        foreach (var glide in _glides.ToArray())
        {
            if (glide.Slot == old && old != current)
                glide.Fade = Play(glide.View!, Recipes.Tokens.Short, 0, null, _ => End(glide));
        }
        // With timings of 0 both have ended by now.
        LandGlides();
    }

    private void Aim(Glide glide, Slot slot, Control piece, Rect end, double opacity)
    {
        // Its own entrance would be photographed at its start.
        Presence.RevertArrival(piece);
        // Sharp at the larger end, but no more than four times over, which a hairline that becomes a block would ask for.
        var enlarged = Math.Clamp(Math.Max(glide.Box.Height, end.Height) / piece.Bounds.Height, 1, 4);
        var view = Snapshots.Snapshot(piece, TopLevel.GetTopLevel(this)!.RenderScaling * enlarged);
        (view.Width, view.Height, view.Stretch) = (double.NaN, double.NaN, Stretch.Fill);
        (view.IsHitTestVisible, view.UseLayoutRounding, view.ZIndex, view.Opacity) = (false, false, 1, opacity);
        slot.Hide(piece);

        Discard(glide);
        (glide.Slot, glide.View, glide.Aspect) = (slot, view, end.Width / end.Height);
        _stage.Children.Add(view);
        glide.Fade = Play(view, Recipes.Tokens.Short, 1, null, null);
        glide.Motion = Ease(glide, glide.Motion, new AnimationParams
        {
            [nameof(Glide.Box)] = TweenValue.Of(end),
            OnRender = _ => _stage.InvalidateArrange(),
            OnComplete = _ => LandGlides(),
        });
    }

    // Pieces that arrive before their content has faded in wait for it, as they would turn transparent.
    private void LandGlides()
    {
        if (_current is not { Motion.Completed: true } current)
            return;
        var arriving = _glides.FindAll(glide => glide.Slot == current);
        if (!arriving.TrueForAll(glide => glide.Motion is { Completed: true }))
            return;
        arriving.ForEach(End);
        current.ShowAll();
    }

    private void End(Glide glide)
    {
        _glides.Remove(glide);
        glide.Motion?.Cancel();
        Discard(glide);
    }

    private void EndGlides()
    {
        while (_glides.Count > 0)
            End(_glides[^1]);
        _current?.ShowAll();
    }

    private void Discard(Glide glide)
    {
        glide.Fade?.Cancel();
        if (glide.View is not { } view)
            return;
        _stage.Children.Remove(view);
        var bitmap = view.Source as IDisposable;
        view.Source = null;
        bitmap?.Dispose();
    }

    private static Dictionary<string, Control> Pieces(Slot slot)
    {
        var pieces = new Dictionary<string, Control>();
        Collect(slot);
        return pieces;

        void Collect(Visual parent)
        {
            foreach (var child in parent.GetVisualChildren())
            {
                if (!child.IsVisible)
                    continue;
                if (child is Control control && GetKey(control) is { } key)
                    pieces.TryAdd(key, control);
                else if (child is not MorphSurface)
                    Collect(child);
            }
        }
    }

    // Measured from the point of the slot that the alignment holds still.
    private Rect PlaceOf(Control piece, Slot slot, Visual within)
    {
        var box = piece.Bounds.TransformToAABB(piece.GetVisualParent()!.TransformToVisual(within) ?? Matrix.Identity);
        var origin = within == slot ? default : slot.Bounds.Position;
        return box.Translate(new Vector(-origin.X - (slot.Bounds.Width * Anchor.X), -origin.Y - (slot.Bounds.Height * Anchor.Y)));
    }

    private static bool Blends(IBrush brush) => brush is ISolidColorBrush or IGradientBrush;

    private static IBrush Faded(IBrush? brush) =>
        brush is ISolidColorBrush solid ? new ImmutableSolidColorBrush(new Color(0, solid.Color.R, solid.Color.G, solid.Color.B)) : Brushes.Transparent;

    private static CornerRadius Limited(CornerRadius radius, Size size)
    {
        var half = Math.Min(size.Width, size.Height) / 2;
        return new CornerRadius(
            Math.Clamp(radius.TopLeft, 0, half), Math.Clamp(radius.TopRight, 0, half), Math.Clamp(radius.BottomRight, 0, half), Math.Clamp(radius.BottomLeft, 0, half));
    }

    private void Draw()
    {
        var size = _resize.Drawn;
        var radius = Limited(_look.CornerRadius, size);
        (_surface.Background, _surface.BoxShadow) = (_look.Background, _look.BoxShadow);
        if (radius == _surface.CornerRadius && size == _clipped)
            return;
        _surface.CornerRadius = radius;
        _clipped = size;
        _stage.Clip = _resize.InnerBox(_stage);
    }

    private readonly record struct Appearance(CornerRadius CornerRadius, IBrush? Background, BoxShadows BoxShadow);

    /// <summary>Hosts the content shown and those leaving, each at its own final size and anchored by the surface's alignment.</summary>
    internal sealed class Stage(MorphSurface owner) : Panel, IContentStage
    {
        public Size Available { get; set; }

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (var child in Children)
            {
                if (child is not Slot slot)
                {
                    child.Measure(Size.Infinity);
                    continue;
                }
                if (slot.Leaving is null)
                    slot.Available = Available;
                slot.Measure(slot.Available);
            }
            return owner._current?.DesiredSize ?? default;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            // The resize makes up the size drawn with this margin, while the stage itself has the size it ends at.
            var drawn = new Size(finalSize.Width + Margin.Right, finalSize.Height + Margin.Bottom);
            foreach (var child in Children)
            {
                if (child is Slot slot)
                    slot.Arrange(Placed(slot.Leaving ?? finalSize, drawn, owner.Anchor));
            }
            foreach (var glide in owner._glides)
            {
                var height = Math.Max(0, glide.Box.Height);
                glide.View!.Arrange(new Rect((drawn.Width * owner.Anchor.X) + glide.Box.X, (drawn.Height * owner.Anchor.Y) + glide.Box.Y, height * glide.Aspect, height));
            }
            return finalSize;
        }
    }

    internal sealed class Slot : ContentPresenter, IContentSlot
    {
        private readonly Dictionary<Control, IDisposable> _hidden = [];

        protected override Type StyleKeyOverride => typeof(ContentPresenter);

        // The content is rounded inside it, but where it lies follows the surface.
        protected override void ArrangeCore(Rect finalRect)
        {
            base.ArrangeCore(finalRect);
            Bounds = Bounds.WithX(finalRect.X).WithY(finalRect.Y);
        }

        public Size Available { get; set; }

        /// <summary>The size it was laid out at when it was replaced, or null while it is the content shown.</summary>
        public Size? Leaving { get; set; }

        public Animation? Motion { get; set; }

        public void Hide(Control piece) => _hidden[piece] = piece.SetValue(OpacityProperty, 0d, BindingPriority.Animation)!;

        public void ShowAll()
        {
            foreach (var hold in _hidden.Values)
                hold.Dispose();
            _hidden.Clear();
        }
    }

    private sealed class Glide(string key) : IMemberTarget
    {
        private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
        {
            [nameof(Box)] = ObjectTargetAdapter.MemberAccessor.Of<Glide, Rect>(glide => glide.Box, (glide, value) => glide.Box = value),
        };

        public string Key => key;

        public Rect Box { get; set; }

        // Decides the width drawn, rather than the width of Box.
        public double Aspect { get; set; }

        public Slot? Slot { get; set; }

        public Image? View { get; set; }

        public Animation? Motion { get; set; }

        public Animation? Fade { get; set; }

        IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;
    }

    private sealed class Look : IMemberTarget
    {
        private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
        {
            [nameof(CornerRadius)] = ObjectTargetAdapter.MemberAccessor.Of<Look, CornerRadius>(look => look.CornerRadius, (look, value) => look.CornerRadius = value),
            [nameof(Background)] = ObjectTargetAdapter.MemberAccessor.Of<Look, IBrush?>(look => look.Background, (look, value) => look.Background = value),
            [nameof(BoxShadow)] = ObjectTargetAdapter.MemberAccessor.Of<Look, BoxShadows>(look => look.BoxShadow, (look, value) => look.BoxShadow = value),
        };

        public CornerRadius CornerRadius { get; set; }

        public IBrush? Background { get; set; }

        public BoxShadows BoxShadow { get; set; }

        IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;
    }
}
