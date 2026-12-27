using System.Collections.Immutable;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// The render-thread side of a <see cref="ShaderCanvas"/>: a copy of its effect, which the scene engine animates, filled over
/// the canvas with the built-in <c>size</c>, <c>time</c> and <c>pointer</c> set; one is built, from what the canvas holds, for each attach.
/// </summary>
internal sealed class ShaderCanvasScene(ShaderEffect? source, ImmutableArray<float> values, int generation, ShaderCanvasScene.Settings settings) : CompositorScene
{
    /// <summary>The <c>pointer</c> while the pointer is outside the canvas.</summary>
    internal static readonly Point Outside = new(-1, -1);

    private int _generation;
    private Settings _settings = settings;
    private bool _size;
    private bool _pointer;
    private Point _pointerAt = Outside;
    private Timer? _clock;

    /// <summary>The render thread's copy of the canvas's effect.</summary>
    internal ShaderEffect? Effect { get; private set; }

    private bool Reduced => Engine.Defaults.ReducedMotion || Engine.Defaults.ReduceAll;

    protected override void OnAttached() => Use(source, values, generation);

    /// <summary>
    /// Replaces the copy with one of <paramref name="effect"/>'s program at <paramref name="snapshot"/>, ending what animated the old one;
    /// <paramref name="generation"/> is the canvas's <see cref="ShaderCanvas.Generation"/> with that effect.
    /// </summary>
    internal void Use(ShaderEffect? effect, ImmutableArray<float> snapshot, int generation)
    {
        if (Effect is { } old)
            Presto.Remove(old);
        _generation = generation;
        Effect = effect is null ? null : new ShaderEffect(effect.Program);
        if (Effect is { Program.IsCompiled: true } copy)
            copy.Apply(snapshot);
        _size = Declares(effect, "size", ShaderUniformType.Float2);
        _pointer = Declares(effect, "pointer", ShaderUniformType.Float2);
        if (Declares(effect, "time", ShaderUniformType.Float))
        {
            _clock ??= Presto.CreateTimer();
            Hold();
        }
        else
        {
            _clock?.Cancel();
            _clock = null;
        }
        Invalidate();
    }

    /// <summary>Takes the pointer and, unless <paramref name="snapshot"/> is default, the values the canvas's effect held at its last change.</summary>
    internal void Apply(ImmutableArray<float> snapshot, Point pointer)
    {
        _pointerAt = pointer;
        if (!snapshot.IsDefault && Effect is { Program.IsCompiled: true } copy)
            copy.Apply(snapshot);
        Invalidate();
    }

    internal static bool Declares(ShaderEffect? effect, string name, ShaderUniformType type) =>
        effect is not null && effect.Program.Uniforms.Any(u => u.Name == name && u.Type == type);

    internal void Configure(Settings settings)
    {
        _settings = settings;
        Invalidate();
    }

    /// <summary>Takes the main engine's reduced-motion flags, which hold <c>time</c> at <see cref="Settings.ReducedTime"/> while either is set.</summary>
    internal void Motion(bool reducedMotion, bool reduceAll)
    {
        Engine.Defaults.ReducedMotion = reducedMotion;
        Engine.Defaults.ReduceAll = reduceAll;
        Hold();
        Invalidate();
    }

    /// <summary>Plays <paramref name="parameters"/> on the copy, unless the canvas has swapped its effect since <paramref name="handle"/> was made.</summary>
    internal void Play(ShaderAnimation handle, AnimationParams parameters)
    {
        if (handle.Generation != _generation || Effect is not { } copy)
            return;
        var animation = handle.Animation = Presto.Animate(copy, parameters);
        _ = animation.Then(_ => PostToUI(handle.Resolve));
        animation.ThenOrCancel().ContinueWith(_ => PostToUI(handle.Interrupt), TaskContinuationOptions.OnlyOnCanceled);
    }

    /// <summary>Applies <paramref name="control"/> to <paramref name="handle"/>'s animation and redraws, since a seek on a paused one ticks no frame.</summary>
    /// <remarks>Leaves one that a later animation replaced alone, as <see cref="Timer.Resume"/> and <see cref="Timer.Seek"/> would revive it.</remarks>
    internal void Control(ShaderAnimation handle, Action<Animation> control)
    {
        if (handle.Animation is not { } animation || animation is { Canceled: true, Completed: false })
            return;
        control(animation);
        Invalidate();
    }

    /// <summary>Reverts <paramref name="handle"/>'s animation, a replaced one included, as a scope reverts it after the one that replaced it.</summary>
    internal void Revert(ShaderAnimation handle)
    {
        handle.Animation?.Revert();
        Invalidate();
    }

    protected override void OnRender(ImmediateDrawingContext context, Size size)
    {
        var bounds = new Rect(size);
        if (Effect is { } effect)
        {
            if (_size)
                effect.Update("size", (float)size.Width, (float)size.Height);
            if (_clock is { } clock)
                effect.Update("time", (float)(Reduced ? _settings.ReducedTime : clock.CurrentTime / 1000 % _settings.TimeWrap));
            if (_pointer)
                effect.Update("pointer", (float)_pointerAt.X, (float)_pointerAt.Y);
            if (FillShader(context, effect, bounds, _settings.Blend))
                return;
        }
        if (_settings.Background is { } background)
            context.DrawRectangle(background, null, bounds);
    }

    private void Hold()
    {
        if (Reduced)
            _clock?.Pause();
        else
            _clock?.Resume();
    }

    /// <summary>The canvas's properties the scene draws with, in seconds where they are times.</summary>
    internal sealed record Settings(Blend Blend, double TimeWrap, double ReducedTime, IImmutableBrush? Background);
}
