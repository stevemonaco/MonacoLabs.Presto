using System.Runtime.CompilerServices;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Shaders;

/// <summary>
/// An animation of a <see cref="ShaderCanvas"/>'s uniforms that <see cref="ShaderCanvas.Animate(AnimationBuilder)"/> plays on
/// the render thread; each control reaches it there on the next compositor frame.
/// </summary>
/// <remarks>
/// The animation is reverted with the <see cref="Scope"/> it was created in, and ends as by <see cref="Cancel"/> when the canvas
/// leaves the visual tree or is given another <see cref="ShaderCanvas.ShaderEffect"/>. Controls called after it ended do nothing,
/// except <see cref="Revert"/> after it completed or was canceled.
/// </remarks>
public sealed class ShaderAnimation : IRevertible, IReleasable
{
    private readonly ShaderCanvas _owner;
    private readonly Completion<ShaderAnimation> _completion;
    private TaskCompletionSource<ShaderAnimation>? _orCancel;
    private bool _ended;
    private bool _reverted;

    internal ShaderAnimation(ShaderCanvas owner)
    {
        _owner = owner;
        _completion = new(this);
        Generation = owner.Generation;
        Engine.Current.CurrentScope?.Register(this);
    }

    /// <summary>The canvas's <see cref="ShaderCanvas.Generation"/> when the animation was made.</summary>
    internal int Generation { get; }

    /// <summary>The animation on the scene engine, touched only on the render thread.</summary>
    internal Animation? Animation { get; set; }

    private bool IsReleased => _reverted || _owner.Generation != Generation;

    private bool HasEnded => _ended || IsReleased;

    /// <inheritdoc cref="Timer.Pause"/>
    public ShaderAnimation Pause() => Control(static animation => animation.Pause());

    /// <inheritdoc cref="Timer.Resume"/>
    public ShaderAnimation Resume() => Control(static animation => animation.Resume());

    /// <summary>Moves the playhead to <paramref name="time"/> milliseconds, as <see cref="Timer.Seek"/> does.</summary>
    public ShaderAnimation Seek(double time) => Control(animation => animation.Seek(time));

    /// <summary>Stops the animation where it stands; <see cref="Then"/> stays unresolved, as a canceled <see cref="Timer"/>'s does.</summary>
    public ShaderAnimation Cancel()
    {
        Control(static animation => animation.Cancel());
        _ended = true;
        Interrupt();
        return this;
    }

    /// <summary>
    /// Puts the uniforms the animation wrote back to the values they had before it, on the next compositor frame, and ends it as
    /// <see cref="Cancel"/> does. Does nothing once the canvas has left the visual tree or taken another <see cref="ShaderCanvas.ShaderEffect"/>.
    /// </summary>
    public ShaderAnimation Revert()
    {
        if (IsReleased)
            return this;
        _reverted = true;
        _owner.Canvas.Invoke<ShaderCanvasScene>(scene => scene.Revert(this));
        Interrupt();
        return this;
    }

    void IRevertible.Revert() => Revert();

    bool IReleasable.IsReleased => IsReleased;

    /// <summary>Completes on the UI thread once the animation completes.</summary>
    /// <inheritdoc cref="Timer.Then" path="/param"/>
    public Task<ShaderAnimation> Then(Action<ShaderAnimation>? callback = null) => _completion.Then(callback);

    /// <summary>
    /// Completes when <see cref="Then"/> would, but is canceled when the animation ends first: by <see cref="Cancel"/>, <see cref="Revert"/>,
    /// a later animation of the same uniform, or the canvas leaving the visual tree or taking another <see cref="ShaderCanvas.ShaderEffect"/>.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait only; the animation keeps playing.</param>
    public Task<ShaderAnimation> ThenOrCancel(CancellationToken cancellationToken = default)
    {
        if (_completion.IsCompleted)
            return Task.FromResult(this);
        if (HasEnded)
            return Task.FromCanceled<ShaderAnimation>(new CancellationToken(canceled: true));
        if (_orCancel is null)
        {
            _orCancel = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _owner.AnimationsEnded += Interrupt;
        }
        return cancellationToken.CanBeCanceled ? _orCancel.Task.WaitAsync(cancellationToken) : _orCancel.Task;
    }

    /// <summary>Lets the animation be awaited, as <see cref="Then"/>.</summary>
    public TaskAwaiter<ShaderAnimation> GetAwaiter() => Then().GetAwaiter();

    internal void Resolve()
    {
        if (_completion.IsCompleted || HasEnded)
            return;
        _completion.IsCompleted = true;
        Release()?.SetResult(this);
        _completion.Resolve();
    }

    internal void Interrupt()
    {
        _ended = true;
        Release()?.SetCanceled();
    }

    private TaskCompletionSource<ShaderAnimation>? Release()
    {
        var orCancel = _orCancel;
        if (orCancel is null)
            return null;
        _orCancel = null;
        _owner.AnimationsEnded -= Interrupt;
        return orCancel;
    }

    private ShaderAnimation Control(Action<Animation> control)
    {
        if (!HasEnded)
            _owner.Canvas.Invoke<ShaderCanvasScene>(scene => scene.Control(this, control));
        return this;
    }
}
