using Avalonia;
using Avalonia.Controls;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Platform;

namespace MonacoLabs.Presto.Lottie;

/// <summary>
/// Shows one <see cref="Frame"/> of a Lottie <see cref="Composition"/>, sized and stretched as an image and drawn through the
/// base's color filters, so tweening, seeking or binding <see cref="Frame"/> or <see cref="Progress"/> plays it.
/// </summary>
/// <remarks>The inherited <see cref="PrestoImageBase.Source"/> is not used.</remarks>
public sealed class LottieView : PrestoImageBase
{
    /// <summary>Defines the <see cref="Composition"/> property.</summary>
    public static readonly StyledProperty<LottieComposition?> CompositionProperty =
        AvaloniaProperty.Register<LottieView, LottieComposition?>(nameof(Composition));

    /// <summary>Defines the <see cref="Frame"/> property.</summary>
    public static readonly StyledProperty<double> FrameProperty =
        AvaloniaProperty.Register<LottieView, double>(nameof(Frame),
            coerce: static (o, v) => ((LottieView)o).Composition is { } c ? double.IsNaN(v) ? c.InPoint : Math.Clamp(v, c.InPoint, c.OutPoint) : v);

    /// <summary>Defines the <see cref="Progress"/> property.</summary>
    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<LottieView, double>(nameof(Progress), coerce: static (_, v) => double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 1));

    /// <summary>Defines the <see cref="Playback"/> property.</summary>
    public static readonly StyledProperty<LottiePlayback?> PlaybackProperty =
        AvaloniaProperty.Register<LottieView, LottiePlayback?>(nameof(Playback));

    private LottiePlayerHandle? _player;
    private Animation? _playback;
    private Engine? _playbackEngine;
    private ReducedMotionFollowers.Form _playbackForm;
    private bool _pausedHidden;
    private CompositionCustomVisual? _visual;
    private bool _syncing;

    internal LottieVisualHandler? Handler { get; private set; }

    static LottieView()
    {
        AffectsRender<LottieView>(CompositionProperty, FrameProperty, ProgressProperty);
        AffectsMeasure<LottieView>(CompositionProperty);
    }

    /// <summary>The Lottie animation to show.</summary>
    public LottieComposition? Composition
    {
        get => GetValue(CompositionProperty);
        set => SetValue(CompositionProperty, value);
    }

    /// <summary>The composition frame shown, fractional frames included, clamped to <see cref="LottieComposition.InPoint"/>..<see cref="LottieComposition.OutPoint"/>.</summary>
    public double Frame
    {
        get => GetValue(FrameProperty);
        set => SetValue(FrameProperty, value);
    }

    /// <summary><see cref="Frame"/> as a fraction from 0 at <see cref="LottieComposition.InPoint"/> to 1 at <see cref="LottieComposition.OutPoint"/>.</summary>
    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    /// <summary>
    /// What the view plays by itself while it is attached with a <see cref="Composition"/>, starting over on attach and when
    /// either property changes; null, the default, plays nothing and holds the frame reached.
    /// </summary>
    /// <remarks>
    /// It plays on the render thread, so a spinner keeps moving while the UI thread is blocked, unless <see cref="LottiePlayback.Thread"/>
    /// says otherwise. <see cref="Frame"/> and <see cref="Progress"/> then stand still until it ends or stops, and writing either
    /// stops it at the frame written. The Browser renders on the UI thread, so nothing survives a blocked UI thread there.
    /// </remarks>
    public LottiePlayback? Playback
    {
        get => GetValue(PlaybackProperty);
        set => SetValue(PlaybackProperty, value);
    }

    /// <summary>Raised when <see cref="Playback"/> reaches its end, which a looping one does only under reduced motion; one that is stopped, replaced or detached does not raise it.</summary>
    public event EventHandler? PlaybackCompleted;

    private double InPoint => Composition?.InPoint ?? 0;

    private double OutPoint => Composition?.OutPoint ?? 0;

    private double FrameCount => OutPoint - InPoint;

    private double FrameRate => Composition?.FrameRate ?? 0;

    private string MarkerNames => string.Join(", ", Composition?.Segments.Select(s => s.Name) ?? []);

    /// <inheritdoc/>
    protected override IImage? CurrentImage => Composition;

    /// <summary>Tweens <see cref="Frame"/> linearly from <see cref="LottieComposition.InPoint"/> to <see cref="LottieComposition.OutPoint"/>, or back when <paramref name="reverse"/> is set, at the composition's frame rate times <paramref name="speed"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="speed"/> is not above 0.</exception>
    public Animation Play(bool loop = false, bool reverse = false, double speed = 1)
    {
        ThrowIfNotPositive(speed);
        return PlayRange(Segment(null, reverse), loop, speed);
    }

    /// <summary>Plays the segment of the marker named <paramref name="marker"/>, ignoring case, as <see cref="Play(bool, bool, double)"/> plays the whole composition.</summary>
    /// <exception cref="ArgumentException">The composition has no such marker.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="speed"/> is not above 0.</exception>
    public Animation Play(string marker, bool loop = false, bool reverse = false, double speed = 1)
    {
        ThrowIfNotPositive(speed);
        return PlayRange(Segment(marker, reverse), loop, speed);
    }

    /// <summary>Tweens <see cref="Frame"/> linearly from <paramref name="from"/> to <paramref name="to"/>, backwards when <paramref name="to"/> is the lower.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="speed"/> is not above 0.</exception>
    public Animation PlaySegment(double from, double to, bool loop = false, double speed = 1)
    {
        ThrowIfNotPositive(speed);
        return PlayRange(new(null, from, to), loop, speed);
    }

    /// <summary>Plays <see cref="Playback"/> from its start again, if the view is attached with a <see cref="Composition"/>.</summary>
    public void RestartPlayback()
    {
        StopPlayback();
        if (Design.IsDesignMode || !this.IsAttachedToVisualTree() || Playback is not { } playback || Composition is not { } composition)
            return;
        if (playback.Segment is { } marker && !composition.TryGetSegment(marker, out _))
        {
            Logger.TryGet(LogEventLevel.Warning, LogArea.Control)?.Log(
                this, "The Lottie composition has no marker '{Marker}' for Playback to play. Markers: {Markers}.", marker, MarkerNames);
            SetCurrentValue(FrameProperty, InPoint);
            return;
        }
        PrestoAvalonia.EnsureInitialized();
        var frames = Frames(playback);
        var parameters = frames.Resolve();
        _playbackForm = ReducedMotionFollowers.Form.Of(parameters);
        _playbackEngine = ReducedMotionFollowers.Add(FollowReducedMotion);
        if (playback.Thread != AnimationThread.UIThread && ElementComposition.GetElementVisual(this) is { } element)
        {
            AttachVisual(element, composition, frames);
            return;
        }
        _playback = Presto.Animate(this, parameters with { Autoplay = false, HostLifetime = WhenDetached.Continue, OnComplete = CompletePlayback });
        // Last, since a zero-length playback completes inside it and PlaybackCompleted may start another.
        if (IsEffectivelyVisible)
            _playback.Resume();
        else
            _pausedHidden = true;
    }

    internal LottieSegment Segment(string? marker, bool reverse)
    {
        var segment = marker is null ? new LottieSegment(null, InPoint, OutPoint)
            : Composition?.TryGetSegment(marker, out var named) == true ? named
            : throw new ArgumentException(
                $"The Lottie composition has no marker '{marker}'. Markers: {MarkerNames}.", nameof(marker));
        return reverse ? new(segment.Name, segment.To, segment.From) : segment;
    }

    internal static void ThrowIfNotPositive(double speed)
    {
        if (!(speed > 0))
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "Speed must be above 0.");
    }

    internal double Milliseconds(LottieSegment segment, double speed) =>
        FrameRate > 0 ? Math.Abs(segment.To - segment.From) / FrameRate * 1000 / speed : 0;

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (Composition is not { } composition)
            return;
        if (_visual is { } visual)
            SendScene(visual, composition);
        var (placed, bounds) = Placement(composition);
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;
        _player ??= new LottiePlayerHandle(composition);
        var operation = new LottieDrawOperation(_player.Retain(), Handler?.DrawnFrame ?? Frame, placed, bounds, ImageEffect);
        context.Custom(operation);
        // An immediate context, such as a Presence ghost's RenderTargetBitmap, renders synchronously and never disposes.
        // While the visual plays, a recorded one is disposed as well: it only gives the view its hit-test area.
        if (!operation.Rendered && _visual is null)
            return;
        operation.Dispose();
        // A Presence exit ghost is drawn after the detach that released the player, while the view still counts as attached.
        if (ElementComposition.GetElementVisual(this) is null)
            ReleasePlayer();
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CompositionProperty)
        {
            // Stopped before the reset, so the reset is never taken for a seek of a running playback.
            StopPlayback();
            ReleasePlayer();
            Sync(FrameProperty, InPoint);
            Sync(ProgressProperty, 0);
            RestartPlayback();
        }
        else if (change.Property == PlaybackProperty)
        {
            RestartPlayback();
        }
        else if (change.Property == FrameProperty)
        {
            // The view's own writes come once the visual is gone, so this is a caller's seek, whose frame stands.
            if (_visual is not null)
            {
                DetachVisual();
                StopPlayback();
            }
            if (FrameCount > 0)
                Sync(ProgressProperty, (Frame - InPoint) / FrameCount);
        }
        else if (change.Property == ProgressProperty)
        {
            Sync(FrameProperty, InPoint + Progress * FrameCount);
        }
        else if (change.Property == BoundsProperty && _visual is { } visual)
        {
            visual.Size = new Vector(Bounds.Width, Bounds.Height);
            // Layout precedes the commit that shows it; the scene Render sends during that commit arrives a frame later.
            SendScene(visual, Composition!);
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Animate.AddVisibilityHandler(this, HandleVisibilityChanged);
        HiddenSignal.Changed += SendHidden;
        RestartPlayback();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Animate.RemoveVisibilityHandler(this, HandleVisibilityChanged);
        HiddenSignal.Changed -= SendHidden;
        StopPlayback();
        ReleasePlayer();
    }

    // The visual and its first messages go out in the commit that blanks the view's own drawing, so no frame between them is blank.
    private void AttachVisual(CompositionVisual element, LottieComposition composition, AnimationBuilder frames)
    {
        // As a tween on the UI thread would, it replaces any running one, whose next write would otherwise stop it.
        Presto.Remove(this, property: nameof(Frame));
        HoldFrame();
        _player ??= new LottiePlayerHandle(composition);
        Handler = new(_player.Retain(), Frame, Presto.Engine.OwnDefaults with { }, CompleteOnRenderThread);
        _visual = element.Compositor.CreateCustomVisual(Handler);
        _visual.Size = new Vector(Bounds.Width, Bounds.Height);
        ElementComposition.SetElementChildVisual(this, _visual);
        SendScene(_visual, composition);
        SendHidden();
        _visual.SendHandlerMessage(frames);
        RenderThreadWork.Report(this, RenderThreadWork.Kind.Lottie, nameof(LottieView));
        InvalidateVisual();
    }

    private double? DetachVisual()
    {
        if (_visual is not { } visual)
            return null;
        var reached = Handler!.DrawnFrame;
        visual.SendHandlerMessage(LottieVisualHandler.DetachMessage);
        ElementComposition.SetElementChildVisual(this, null);
        _visual = null;
        Handler = null;
        RenderThreadWork.Remove(this);
        InvalidateVisual();
        return reached;
    }

    private (Rect Placed, Rect Bounds) Placement(LottieComposition composition)
    {
        var (placed, _) = Place(composition.Size, Stretch, StretchDirection);
        return (placed, placed.Intersect(new Rect(Bounds.Size)));
    }

    private void SendScene(CompositionCustomVisual visual, LottieComposition composition)
    {
        var (placed, bounds) = Placement(composition);
        visual.SendHandlerMessage(new LottieVisualHandler.SceneMessage(placed, bounds, ImageEffect));
    }

    private void SendHidden() =>
        _visual?.SendHandlerMessage(new LottieVisualHandler.HiddenMessage(HiddenSignal.Hidden || !IsEffectivelyVisible));

    private AnimationBuilder Frames(LottiePlayback playback)
    {
        var segment = Segment(playback.Segment, playback.Reverse);
        return Prebuilt.LottieRecipes.Frames(segment.From, segment.To, Milliseconds(segment, playback.Speed), playback.Loop);
    }

    private void StopPlayback()
    {
        if (_playbackEngine is not { } engine)
            return;
        var playback = _playback;
        _playback = null;
        _playbackEngine = null;
        _pausedHidden = false;
        ReducedMotionFollowers.Remove(engine, FollowReducedMotion);
        // One already canceled completed, or lost Frame to a caller's animation, which keeps running.
        if (playback is { Canceled: false })
        {
            playback.Cancel();
            HoldFrame();
        }
        if (DetachVisual() is { } reached)
            SetCurrentValue(FrameProperty, reached);
    }

    private void CompletePlayback(Timer playback)
    {
        playback.Cancel();
        HoldFrame();
        PlaybackCompleted?.Invoke(this, EventArgs.Empty);
    }

    private void CompleteOnRenderThread(LottieVisualHandler handler, double reached)
    {
        // The playback was stopped, replaced or detached while this was on its way.
        if (handler != Handler)
            return;
        DetachVisual();
        SetCurrentValue(FrameProperty, reached);
        PlaybackCompleted?.Invoke(this, EventArgs.Empty);
    }

    // A canceled tween leaves its value at animation priority, which would mask a later write to Frame.
    private void HoldFrame()
    {
        var reached = Frame;
        Presto.ResolveAccessor(this, nameof(Frame)).Revert(this, null);
        SetCurrentValue(FrameProperty, reached);
    }

    private void FollowReducedMotion()
    {
        var replaced = _playback is { Canceled: true, Completed: false };
        if (!replaced && _playbackForm.Replays(ReducedMotionFollowers.Form.Of(Frames(Playback!).Resolve())))
            RestartPlayback();
    }

    private void HandleVisibilityChanged(object? sender, EventArgs e)
    {
        SendHidden();
        if (_playback is not { Canceled: false } playback)
            return;
        if (!IsEffectivelyVisible && !playback.Paused)
        {
            playback.Pause();
            _pausedHidden = true;
        }
        else if (IsEffectivelyVisible && _pausedHidden)
        {
            _pausedHidden = false;
            playback.Resume();
        }
    }

    private Animation PlayRange(LottieSegment segment, bool loop, double speed) =>
        Prebuilt.LottieRecipes.Frames(segment.From, segment.To, Milliseconds(segment, speed), loop).Animate(this);

    private void Sync(StyledProperty<double> property, double value)
    {
        if (_syncing)
            return;
        _syncing = true;
        try
        {
            SetCurrentValue(property, value);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void ReleasePlayer()
    {
        _player?.Dispose();
        _player = null;
    }
}
