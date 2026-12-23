using System.Runtime.CompilerServices;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Shaders;

/// <summary>
/// An animation of a <see cref="ShaderCanvas"/>'s uniforms that <see cref="ShaderCanvas.Animate(AnimationBuilder)"/> plays on
/// the render thread; each control reaches it there on the next compositor frame.
/// </summary>
/// <remarks>
/// The animation ends as by <see cref="Cancel"/> when the canvas leaves the visual tree or is given another
/// <see cref="ShaderCanvas.ShaderEffect"/>, and controls called after it ended do nothing.
/// </remarks>
public sealed class ShaderAnimation
{
    private readonly ShaderCanvas _owner;
    private readonly int _generation;
    private readonly TaskCompletionSource _done = new();
    private bool _ended;

    internal ShaderAnimation(ShaderCanvas owner)
    {
        _owner = owner;
        _generation = owner.Generation;
    }

    /// <summary>The animation on the scene engine, touched only on the render thread.</summary>
    internal Animation? Animation { get; set; }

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
        return this;
    }

    /// <summary>Completes on the UI thread once the animation completes.</summary>
    public Task Then() => _done.Task;

    /// <summary>Lets the animation be awaited, as <see cref="Then"/>.</summary>
    public TaskAwaiter GetAwaiter() => _done.Task.GetAwaiter();

    internal void Resolve() => _done.TrySetResult();

    private ShaderAnimation Control(Action<Animation> control)
    {
        if (!_ended && _owner.Generation == _generation) _owner.Canvas.Invoke<ShaderCanvasScene>(scene => scene.Control(this, control));
        return this;
    }
}
