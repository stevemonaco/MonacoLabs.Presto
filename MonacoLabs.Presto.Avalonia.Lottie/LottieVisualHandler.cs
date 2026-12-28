using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Targets;
using SkiaSharp;

namespace MonacoLabs.Presto.Lottie;

/// <summary>
/// Plays one <see cref="LottieView.Playback"/> on the render thread, on an engine of its own and through the view's Skottie
/// player, so it keeps moving while the UI thread is blocked.
/// </summary>
/// <param name="player">A reference of the handler's own to the view's player, which detaching releases.</param>
/// <param name="frame">What <see cref="DrawnFrame"/> reads until a frame is drawn.</param>
/// <param name="defaults">The engine's own copy of the defaults, taken on the UI thread.</param>
/// <param name="completed">Run on the UI thread with the frame reached when the playback ends.</param>
internal sealed class LottieVisualHandler(LottiePlayerHandle player, double frame, PrestoDefaults defaults, Action<LottieVisualHandler, double> completed)
    : CompositionCustomVisualHandler, IFrameSource, IMemberTarget
{
    private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
    {
        [nameof(Frame)] = ObjectTargetAdapter.MemberAccessor.Of<LottieVisualHandler, double>(handler => handler.Frame, (handler, frame) => handler.Frame = frame),
    };

    internal static readonly object DetachMessage = new();

    private static int s_layerPaintBuilds;

    private Engine? _engine;
    private Animation? _playback;
    private bool _hidden;
    private Action? _onFrame;
    private SceneMessage? _scene;
    private LottiePlayerHandle? _player = player;
    private SKPaint? _layerPaint;
    private double _drawnFrame = frame;

    /// <summary>Times any handler has built its layer paint, for a new scene, effect or bounds.</summary>
    internal static int LayerPaintBuilds => Volatile.Read(ref s_layerPaintBuilds);

    internal Engine? Engine => _engine;

    /// <summary>The composition frame to draw, which the playback tweens.</summary>
    public double Frame { get; set; }

    /// <summary>The last composition frame drawn, readable from any thread.</summary>
    internal double DrawnFrame => Volatile.Read(ref _drawnFrame);

    /// <inheritdoc/>
    public double Now => CompositionNow.TotalMilliseconds;

    IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;

    /// <inheritdoc/>
    public void Start(Action onFrame)
    {
        if (_onFrame is not null)
            return;
        _onFrame = onFrame;
        RegisterForNextAnimationFrameUpdate();
    }

    /// <inheritdoc/>
    public void Stop() => _onFrame = null;

    /// <inheritdoc/>
    public override void OnMessage(object message)
    {
        if (message is SceneMessage scene)
            Show(scene);
        else if (message is HiddenMessage hidden)
            Hide(hidden.Hidden);
        else if (message is AnimationBuilder play)
            Play(play);
        else if (ReferenceEquals(message, DetachMessage))
            Detach();
    }

    /// <inheritdoc/>
    public override void OnAnimationFrameUpdate()
    {
        if (_engine is not { } engine || _onFrame is not { } onFrame)
            return;
        using (engine.MakeCurrent())
            onFrame();
        Invalidate();
        // The engine stops its own frame source once it runs out of children, which is the signal to let the render loop sleep.
        if (_onFrame is null)
            return;
        RegisterForNextAnimationFrameUpdate();
    }

    /// <inheritdoc/>
    public override void OnRender(ImmediateDrawingContext drawingContext)
    {
        if (_player is not { } shared || _scene is not { } scene)
            return;
        LottieDrawOperation.Draw(drawingContext, shared, Frame, scene.Placed, scene.Bounds, _layerPaint);
        Volatile.Write(ref _drawnFrame, Frame);
    }

    private void Show(SceneMessage scene)
    {
        if (_scene is not { } shown || shown.Bounds != scene.Bounds || !shown.Effect.Equals(scene.Effect))
        {
            LottieDrawOperation.DisposeLayerPaint(_layerPaint);
            _layerPaint = LottieDrawOperation.LayerPaint(scene.Effect, scene.Bounds);
            Interlocked.Increment(ref s_layerPaintBuilds);
        }
        _scene = scene;
        Invalidate();
    }

    private void Play(AnimationBuilder play)
    {
        _engine = new Engine(this, defaults);
        // A zero-length playback completes as it starts, even on a hidden engine, so one that starts hidden is held by Autoplay.
        using (_engine.MakeCurrent())
            _playback = play.Autoplay(!_hidden).OnComplete(_ => Complete()).Animate(this);
    }

    private void Hide(bool hidden)
    {
        _hidden = hidden;
        // Showing wakes the engine, which has nothing left to run once the playback has completed.
        if (_playback is not { Completed: false } playback)
            return;
        _engine!.Hidden = hidden;
        if (!hidden)
            playback.Resume();
    }

    private void Complete()
    {
        var reached = Frame;
        Dispatcher.UIThread.Post(() => completed(this, reached));
    }

    private void Detach()
    {
        _engine?.Pause();
        _player?.Dispose();
        _player = null;
        LottieDrawOperation.DisposeLayerPaint(_layerPaint);
        _layerPaint = null;
        _scene = null;
    }

    internal sealed record SceneMessage(Rect Placed, Rect Bounds, ImageEffect Effect);

    internal sealed record HiddenMessage(bool Hidden);
}
