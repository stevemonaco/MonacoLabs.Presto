using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto;

/// <summary>
/// Eases a host's real layout size whenever its content changes size (≈ Compose <c>animateContentSize</c>), clipping the
/// content meanwhile. The content is laid out at its final size from the first frame, so its text never reflows.
/// </summary>
/// <remarks>
/// The host's sole visual child is given a right and bottom margin at <see cref="BindingPriority.Animation"/> that makes up
/// the difference between the size drawn and the size laid out, so the host and its siblings follow the eased size while
/// the child is laid out at its final size, and a change mid-flight is measured as it happens. Only an axis along which the
/// host's size follows its content eases; a stretched axis, or one the content fills, moves in one frame.
/// </remarks>
public sealed class ContentSizeTransition : IRevertible, IReleasable
{
    private static readonly ConditionalWeakTable<Control, ContentSizeTransition> s_live = new();
    private static readonly List<Control> s_resizing = [];

    private readonly Control _host;
    private readonly Inset _inset = new();
    private readonly Action<Timer> _push;
    private readonly Action<Timer> _release;

    private Layoutable? _child;
    private Size _childNatural;
    private Thickness _margin;
    private AnimatedValue<Thickness>? _held;
    private AnimatedValue<Geometry?>? _clip;
    private Animation? _mirror;
    private bool _reverted;
    private bool _movedRight;
    private bool _movedBottom;

    // With record false, the host's first layout pass only records its size; unscoped is for a transition whose owner reverts it.
    internal ContentSizeTransition(Control host, LayoutMotion motion, bool record, bool scoped = true)
    {
        _host = host;
        Timing = motion;
        _push = _ => Push();
        _release = _ => Release();
        if (record)
            Record(SoleChild());

        s_live.TryGetValue(host, out var replaced);
        replaced?.Revert();
        s_live.AddOrUpdate(host, this);
        host.LayoutUpdated += OnLayoutUpdated;
        if (scoped)
            Engine.Current.CurrentScope?.Register(this);
    }

    /// <inheritdoc cref="Timer.Progress"/>
    public double Progress => _mirror?.Progress ?? 0;

    /// <inheritdoc cref="Timer.Completed"/>
    public bool Completed => _mirror?.Completed ?? true;

    /// <summary>Stops the resize in flight, leaving the host at its natural size.</summary>
    public ContentSizeTransition Cancel()
    {
        _mirror?.Cancel();
        _mirror = null;
        _inset.Right = _inset.Bottom = 0;
        Release();
        return this;
    }

    /// <summary>Cancels the resize and stops easing later size changes, so the host resizes in one frame again.</summary>
    public ContentSizeTransition Revert()
    {
        Cancel();
        _host.LayoutUpdated -= OnLayoutUpdated;
        if (s_live.TryGetValue(_host, out var live) && live == this)
            s_live.Remove(_host);
        _reverted = true;
        return this;
    }

    void IRevertible.Revert() => Revert();

    bool IReleasable.IsReleased => _reverted;

    /// <inheritdoc cref="Animation.Then"/>
    public async Task<ContentSizeTransition> Then(Action<ContentSizeTransition>? callback = null)
    {
        if (_mirror is { } mirror)
            await mirror.Then(callback == null ? null : _ => callback(this));
        else
            callback?.Invoke(this);
        return this;
    }

    /// <summary>Completes when <see cref="Then"/> would, but is canceled when the resize in flight is canceled, reverted, retargeted by a later size change, or replaced on its host.</summary>
    /// <param name="cancellationToken">Cancels the wait only; the resize keeps playing.</param>
    public async Task<ContentSizeTransition> ThenOrCancel(CancellationToken cancellationToken = default)
    {
        if (_mirror is { } mirror)
            await mirror.ThenOrCancel(cancellationToken);
        return this;
    }

    /// <inheritdoc cref="Timer.GetAwaiter"/>
    public TaskAwaiter<ContentSizeTransition> GetAwaiter() => Then().GetAwaiter();

    /// <summary>The timing and ease of the resizes from now on.</summary>
    internal LayoutMotion Timing { get; set; }

    /// <summary>Called on every frame of a resize before the content is clipped, so the host's corners can follow <see cref="Drawn"/>.</summary>
    internal Action? Drawing { get; init; }

    /// <summary>The size layout gives the host once no resize is under way, or null until a layout pass has recorded one.</summary>
    internal Size? Natural { get; set; }

    /// <summary>The size the host is drawn at: during a resize, the one the pass after its last frame lays it out at.</summary>
    internal Size Drawn
    {
        get
        {
            var natural = Natural ?? _host.Bounds.Size;
            return new Size(Math.Max(0, natural.Width + _inset.Right), Math.Max(0, natural.Height + _inset.Bottom));
        }
    }

    /// <summary>Whether a content size transition eases <paramref name="host"/>'s size.</summary>
    internal static bool Eases(Control host) => s_live.TryGetValue(host, out _);

    /// <summary>Whether <paramref name="visual"/> is a host whose content a resize under way clips to its drawn box.</summary>
    internal static bool Clips(Visual visual) => visual is Control host && s_resizing.Contains(host);

    /// <summary>Whether a host in <paramref name="control"/>'s top level is resizing that is neither <paramref name="control"/>, inside it, nor its ancestor.</summary>
    internal static bool ResizingBeside(Control control)
    {
        if (TopLevel.GetTopLevel(control) is not { } top)
            return false;
        foreach (var host in s_resizing)
        {
            if (host != control && !control.IsVisualAncestorOf(host) && !host.IsVisualAncestorOf(control) && TopLevel.GetTopLevel(host) == top)
                return true;
        }
        return false;
    }

    /// <summary>The builder's timing and ease, which is all a content size transition takes.</summary>
    /// <exception cref="NotSupportedException">The builder animates a property, or sets anything else a layout transition cannot honor.</exception>
    internal static LayoutMotion Motion(AnimationBuilder builder) =>
        LayoutMotion.Timing(builder, "Layout decides the size a content size transition eases to, so give it only timing and an ease.");

    private Layoutable? SoleChild() =>
        _host.GetVisualChildren() is IReadOnlyList<Visual> { Count: 1 } children ? children[0] as Layoutable : null;

    // Unless held, the child has no margin of this transition's yet, so the sizes laid out are already natural.
    private void Record(Layoutable? child, bool held = true)
    {
        _child = child;
        var inset = held ? new Thickness(0, 0, _inset.Right, _inset.Bottom) : default;
        Natural = child is null || !_host.IsArrangeValid ? null : _host.Bounds.Size.Deflate(inset);
        if (child is not null)
            _childNatural = child.DesiredSize.Deflate(inset);
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        // A transition reverted by an earlier handler of this pass still runs from the event's snapshot.
        if (!s_live.TryGetValue(_host, out var live) || live != this)
            return;
        var child = SoleChild();
        // A swapped child takes over the resize from the size drawn now.
        var swapped = child != _child;
        if (swapped)
            Release();
        if (child is null)
            Cancel();
        var last = Natural;
        var lastChild = _childNatural;
        Record(child, held: !swapped);
        if (child is null || last is not { } was || Natural is not { } now)
            return;

        // An axis eases only when the host grew by as much as its content did, which a stretched axis does not.
        var width = now.Width - was.Width;
        var height = now.Height - was.Height;
        var followsWidth = Math.Abs(_childNatural.Width - lastChild.Width) > 1 && Math.Abs(width - (_childNatural.Width - lastChild.Width)) <= 1;
        var followsHeight = Math.Abs(_childNatural.Height - lastChild.Height) > 1 && Math.Abs(height - (_childNatural.Height - lastChild.Height)) <= 1;
        // Avalonia caps a desired size at its constraint, so a filled axis reads back this margin rather than the content.
        var (fillsWidth, fillsHeight) = Fills(child);
        // Content that trims or wraps to its constraint changes size with the margin the last pass moved, so it lands too.
        var landsWidth = followsWidth && (fillsWidth || _movedRight);
        var landsHeight = followsHeight && (fillsHeight || _movedBottom);
        var easeWidth = followsWidth && !landsWidth;
        var easeHeight = followsHeight && !landsHeight;
        var (lastRight, lastBottom) = (_inset.Right, _inset.Bottom);
        var right = landsWidth ? 0 : easeWidth ? _inset.Right - width : _inset.Right;
        var bottom = landsHeight ? 0 : easeHeight ? _inset.Bottom - height : _inset.Bottom;
        if (easeWidth || easeHeight || swapped && !Completed)
            Play(child, right, bottom, landsWidth, landsHeight);
        else if (right == 0 && bottom == 0 && (_inset.Right != 0 || _inset.Bottom != 0))
            Cancel();
        else if (right != _inset.Right || bottom != _inset.Bottom)
            Play(child, right, bottom, landsWidth, landsHeight);
        var constraint = LayoutInformation.GetPreviousMeasureConstraint(child) ?? Size.Infinity;
        _movedRight = _inset.Right != lastRight && double.IsFinite(constraint.Width);
        _movedBottom = _inset.Bottom != lastBottom && double.IsFinite(constraint.Height);
    }

    // The clamp sets the desired size to the constraint exactly; a child that merely comes close may still grow with its margin.
    private static (bool Width, bool Height) Fills(Layoutable child) =>
        LayoutInformation.GetPreviousMeasureConstraint(child) is { } constraint
            ? (child.DesiredSize.Width >= constraint.Width - Epsilon, child.DesiredSize.Height >= constraint.Height - Epsilon)
            : default;

    private const double Epsilon = 1e-6;

    private void Play(Layoutable child, double right, double bottom, bool landsWidth, bool landsHeight)
    {
        var motion = Timing.Current;
        var running = Running(_inset, motion, _mirror, out var spring);
        var thrownRight = landsWidth ? null : Throw(spring, running, ref right);
        var thrownBottom = landsHeight ? null : Throw(spring, running?._next, ref bottom);
        _inset.Right = right;
        _inset.Bottom = bottom;
        _mirror?.Cancel();
        using var origin = PrestoDiagnostics.Origin("ContentSizeTransition");
        var mirror = _mirror = Presto.Animate(_inset, new AnimationParams
        {
            ["Right"] = new TweenParams { To = 0d, Ease = thrownRight },
            ["Bottom"] = new TweenParams { To = 0d, Ease = thrownBottom },
            Duration = motion.Duration,
            Delay = running is null ? motion.Delay : 0,
            Ease = motion.Ease,
            OnRender = _push,
            OnComplete = _release,
        });
        if (mirror.Duration <= Constants.MinValue)
        {
            Cancel();
            return;
        }
        if (_held is null)
        {
            _margin = child.Margin;
            _held = new AnimatedValue<Thickness>(child, Layoutable.MarginProperty);
            _clip = new AnimatedValue<Geometry?>(child, Visual.ClipProperty);
            s_resizing.Add(_host);
        }
        // Written now rather than at the mirror's first frame, so the pass this layout change triggers already draws the old size.
        Push();
    }

    /// <summary>The first tween of <paramref name="last"/> while its speed can be kept by a move that eases with <paramref name="motion"/>'s spring.</summary>
    internal static Tween? Running(object target, LayoutMotion motion, Animation? last, out Spring? spring)
    {
        (motion.Ease ?? Engine.Current.Defaults.Ease).Resolve(target, 0, 1, out spring);
        // One still in its delay has no speed to keep, so it waits again.
        return spring != null && last is { Completed: false } && (last.Began || last.Delay == 0) ? last._headTween : null;
    }

    private static EaseValue? Throw(Spring? spring, Tween? running, ref double inset)
    {
        if (spring is null || running is null || running._currentTime >= running._updateDuration)
            return null;
        var velocity = Animatable.Velocity(running, running._ease, running._toNumber - running._fromNumber) * Constants.K * Globals.TimeScale;
        if (velocity == 0)
            return null;
        // A spring's velocity is relative to its distance and has a limit, so a distance near 0 is widened, by hundredths of a pixel, to fit it.
        var least = Math.Abs(velocity) / Spring.MaxSpringParamValue;
        if (Math.Abs(inset) < least)
            inset = Math.CopySign(least, inset);
        return new Spring(spring.Mass, spring.Stiffness, spring.Damping, -velocity / inset);
    }

    private void Push()
    {
        if (_held is null || _child is null)
            return;
        _held.Push(new Thickness(_margin.Left, _margin.Top, _margin.Right + _inset.Right, _margin.Bottom + _inset.Bottom));
        Drawing?.Invoke();
        _clip!.Push(InnerBox(_child));
    }

    // The content is clipped rather than the host, whose ClipToBounds would also clip its own shadow.
    internal Geometry InnerBox(Layoutable child)
    {
        var (inset, radius) = _host switch
        {
            Border border => (border.BorderThickness + border.Padding, border.CornerRadius),
            ContentPresenter presenter => (presenter.BorderThickness + presenter.Padding, presenter.CornerRadius),
            Decorator decorator => (decorator.Padding, default),
            _ => (default(Thickness), default(CornerRadius)),
        };
        var box = new Rect(Drawn).Deflate(inset).Translate(-(Vector)child.Bounds.Position);
        var corners = new CornerRadius(
            Math.Max(0, radius.TopLeft - Math.Max(inset.Left, inset.Top)),
            Math.Max(0, radius.TopRight - Math.Max(inset.Right, inset.Top)),
            Math.Max(0, radius.BottomRight - Math.Max(inset.Right, inset.Bottom)),
            Math.Max(0, radius.BottomLeft - Math.Max(inset.Left, inset.Bottom)));
        return corners.IsUniform ? new RectangleGeometry(box, corners.TopLeft, corners.TopLeft) : Rounded(box, corners);
    }

    private static StreamGeometry Rounded(Rect box, CornerRadius corners)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(new Point(box.Left + corners.TopLeft, box.Top), true);
        Corner(context, box.TopRight, corners.TopRight, new Vector(-1, 0), new Vector(0, 1));
        Corner(context, box.BottomRight, corners.BottomRight, new Vector(0, -1), new Vector(-1, 0));
        Corner(context, box.BottomLeft, corners.BottomLeft, new Vector(1, 0), new Vector(0, -1));
        Corner(context, box.TopLeft, corners.TopLeft, new Vector(0, 1), new Vector(1, 0));
        context.EndFigure(true);
        return geometry;
    }

    private static void Corner(StreamGeometryContext context, Point corner, double radius, Vector into, Vector outOf)
    {
        context.LineTo(corner + into * radius);
        if (radius > 0)
            context.ArcTo(corner + outOf * radius, new Size(radius, radius), 0, false, SweepDirection.Clockwise);
    }

    private void Release()
    {
        if (_held is null)
            return;
        _held.Dispose();
        _held = null;
        _clip!.Dispose();
        _clip = null;
        // Kept through the pass the last frame lays out, so the moves it makes beside the host land with it.
        if (TopLevel.GetTopLevel(_host) is { } top)
            ItemChanges.AfterLayout(top, () => s_resizing.Remove(_host));
        else
            s_resizing.Remove(_host);
    }

    private sealed class Inset : IMemberTarget
    {
        private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
        {
            [nameof(Right)] = ObjectTargetAdapter.MemberAccessor.Of<Inset, double>(inset => inset.Right, (inset, value) => inset.Right = value),
            [nameof(Bottom)] = ObjectTargetAdapter.MemberAccessor.Of<Inset, double>(inset => inset.Bottom, (inset, value) => inset.Bottom = value),
        };

        public double Right { get; set; }

        public double Bottom { get; set; }

        IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;
    }
}
