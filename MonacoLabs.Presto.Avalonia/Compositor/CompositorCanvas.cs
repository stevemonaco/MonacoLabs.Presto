using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using MonacoLabs.Presto.Platform;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// A control whose content is a <see cref="CompositorScene"/>, drawn into a composition visual of its own and animated
/// by the render loop rather than by the UI thread.
/// </summary>
public sealed class CompositorCanvas : Control
{
    /// <summary>Defines the <see cref="Scene"/> property.</summary>
    public static readonly StyledProperty<CompositorScene?> SceneProperty =
        AvaloniaProperty.Register<CompositorCanvas, CompositorScene?>(nameof(Scene));

    private CompositionCustomVisual? _visual;
    private List<object>? _queued;
    private CompositorScene? _held;

    /// <summary>Creates an empty canvas; a <see cref="Scene"/> is handed to the render thread once the canvas enters the visual tree.</summary>
    public CompositorCanvas() => PrestoAvalonia.EnsureInitialized();

    /// <summary>Raised as the canvas detaches or its scene is replaced; on an attached canvas, while messages still reach the old scene.</summary>
    internal event Action? SceneReleasing;

    /// <summary>The control <see cref="RenderThreadWork"/> names as the scene's host: this canvas, or the control it is a part of.</summary>
    internal Control Host
    {
        get => field ?? this;
        set;
    }

    /// <summary>The scene this canvas draws; replacing it while attached reverts the old scene and attaches the new one.</summary>
    /// <remarks>Attaching a scene another attached canvas holds throws <see cref="InvalidOperationException"/>.</remarks>
    public CompositorScene? Scene
    {
        get => GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    /// <summary>Hands <paramref name="message"/> to <see cref="CompositorScene.OnMessage"/> on the render thread; call it from the UI thread only.</summary>
    /// <remarks>
    /// A canvas is usually configured on the line after it is constructed, before anything has shown it, so messages
    /// posted while the canvas is outside the visual tree are queued here and sent, in order, behind the attach message.
    /// </remarks>
    public void Post(object message)
    {
        Debug.Assert(Dispatcher.UIThread.CheckAccess(), "A compositor scene may only be posted to from the UI thread.");
        if (_visual is { } visual)
            visual.SendHandlerMessage(message);
        else
            (_queued ??= []).Add(message);
    }

    /// <summary>Runs <paramref name="action"/> against the live scene on the render thread, or does nothing when the attached scene is not a <typeparamref name="TScene"/>.</summary>
    /// <inheritdoc cref="Post" path="/remarks"/>
    public void Invoke<TScene>(Action<TScene> action) where TScene : CompositorScene =>
        Post(new Action<CompositorScene>(scene =>
        {
            if (scene is TScene typed)
                action(typed);
        }));

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (ElementComposition.GetElementVisual(this) is not { } element)
            return;
        var scene = Scene;
        if (scene != null)
            Claim(scene);
        _visual = element.Compositor.CreateCustomVisual(new CompositorSceneHandler());
        ElementComposition.SetElementChildVisual(this, _visual);
        _visual.Size = new Vector(Bounds.Width, Bounds.Height);
        HiddenSignal.Changed += SendHidden;
        if (HiddenSignal.Hidden)
            SendHidden();
        if (scene != null)
            _visual.SendHandlerMessage(new CompositorSceneHandler.AttachMessage(scene, Presto.Engine.OwnDefaults with { }));
        if (_queued is not { } queued)
            return;
        foreach (var message in queued)
            _visual.SendHandlerMessage(message);
        _queued = null;
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        HiddenSignal.Changed -= SendHidden;
        SceneReleasing?.Invoke();
        _visual?.SendHandlerMessage(CompositorSceneHandler.DetachMessage);
        Release();
        ElementComposition.SetElementChildVisual(this, null);
        _visual = null;
    }

    private void Claim(CompositorScene scene)
    {
        if (scene.Canvas is { } other && other != this)
            throw new InvalidOperationException("The scene is already attached to another CompositorCanvas.");
        scene.Canvas = this;
        _held = scene;
        RenderThreadWork.Report(Host, RenderThreadWork.Kind.Scene, scene.GetType().Name);
    }

    private void Release()
    {
        _held?.Canvas = null;
        _held = null;
        RenderThreadWork.Remove(Host);
    }

    private void SendHidden() => _visual?.SendHandlerMessage(new CompositorSceneHandler.HiddenMessage(HiddenSignal.Hidden));

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_visual is not { } visual)
        {
            if (change.Property != SceneProperty || change.OldValue is null)
                return;
            _queued = null;
            SceneReleasing?.Invoke();
            return;
        }
        if (change.Property == BoundsProperty)
        {
            visual.Size = new Vector(Bounds.Width, Bounds.Height);
        }
        else if (change.Property == SceneProperty)
        {
            // After a rejected swap Scene names the rejected scene, so the scene to detach is the one held, not the old value.
            var scene = change.GetNewValue<CompositorScene?>();
            if (scene == _held)
                return;
            var old = _held;
            if (scene != null)
                Claim(scene);
            SceneReleasing?.Invoke();
            visual.SendHandlerMessage(CompositorSceneHandler.DetachMessage);
            if (scene == null)
            {
                Release();
                return;
            }
            old?.Canvas = null;
            visual.SendHandlerMessage(new CompositorSceneHandler.AttachMessage(scene, Presto.Engine.OwnDefaults with { }));
        }
    }
}
