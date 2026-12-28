using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto;

public static partial class PrestoAvalonia
{
    /// <summary>
    /// Animates the transform, opacity, scrim and brushes of <paramref name="targets"/> on the render thread,
    /// so the animation carries on while the UI thread is busy.
    /// </summary>
    /// <remarks>
    /// Only "X", "Y", "Rotate", "Scale", "ScaleX", "ScaleY", "Opacity", "Scrim" and brush properties other than <c>OpacityMask</c> have
    /// composition counterparts; anything else, and an image, visual or drawing brush, throws.
    /// Every target has to be a <see cref="Visual"/>, or a <see cref="GlyphPiece"/>, all of whose members play there, or this throws
    /// <see cref="NotSupportedException"/>, and one outside the visual tree starts when it is attached to one.
    /// Each visual gets its own playback mirror and composition animations, so this is meant for a handful of them, not
    /// thousands. Pieces of a <see cref="MonacoLabs.Presto.Controls.AnimatedText"/> keep time together and share their tracks when only their delay differs, so it suits thousands of those.
    /// </remarks>
    [OverloadResolutionPriority(1)]
    public static CompositorAnimation AnimateOnCompositor(object? targets, CompositorAnimationParams parameters)
    {
        EnsureInitialized();
        return new CompositorAnimation(targets, parameters);
    }

    /// <summary>Runs a snapshot of <paramref name="builder"/> on the render thread, as the <see cref="CompositorAnimationParams"/> overload does.</summary>
    /// <exception cref="NotSupportedException">The builder set something the compositor has no counterpart for.</exception>
    public static CompositorAnimation AnimateOnCompositor(object? targets, AnimationBuilder builder) =>
        RunOnCompositor(targets, builder.ToParams());

    /// <summary>
    /// Runs the first-use work of compositor animations (the compiler, the key frame animations and the brushes) without
    /// drawing anything, so an app can pay it behind a splash instead of on its first animated interaction.
    /// </summary>
    /// <param name="visual">Any visual of the window to animate in, such as the window itself; outside the visual tree the work waits for its attach.</param>
    public static void WarmUpCompositor(Visual visual)
    {
        EnsureInitialized();
        CompositorWarmUp.Run(visual);
    }

    /// <summary>
    /// Whether the animation can run on the render thread: no setting the compositor lacks and a composition counterpart for
    /// every property, a brush property counting when its end value is one the brush codec decodes. Otherwise the reason names
    /// the first setting (<c>"Keyframes"</c>, <c>"OnUpdate"</c>…) or property (<c>"Width"</c>, <c>"OpacityMask"</c>) it lacks.
    /// </summary>
    /// <remarks>It answers for controls, so it names a member only a <see cref="GlyphPiece"/> has there, such as <c>"SkewX"</c>.</remarks>
    public static bool CanAnimateOnCompositor(AnimationParams parameters, [NotNullWhen(false)] out string? reason)
    {
        EnsureInitialized();
        var p = parameters.Resolve(Engine.Current);
        reason = UnsupportedOnCompositor(p);
        if (reason != null)
            return false;
        foreach (var (name, value) in p.Properties)
        {
            if (CompositorProperty.Find(name) != null
                || (CompositorProperty.NamesBrush(name) && CompositorCompiler.Decodes(value.Raw, Presto.Codecs[typeof(IBrush)])))
            {
                continue;
            }

            reason = name;
            return false;
        }
        return true;
    }

    /// <inheritdoc cref="CanAnimateOnCompositor(AnimationParams, out string?)"/>
    public static bool CanAnimateOnCompositor(AnimationBuilder builder, [NotNullWhen(false)] out string? reason) =>
        CanAnimateOnCompositor(builder.ToParams(), out reason);

    /// <summary>Animates <paramref name="targets"/> on the thread <paramref name="thread"/> picks.</summary>
    /// <remarks>
    /// <see cref="AnimationThread.PreferCompositor"/> also falls back when any target is neither a <see cref="Visual"/> nor a <see cref="GlyphPiece"/>, a brush
    /// key is not a brush property of a target or names one whose current brush the codec cannot decode, or pieces already play an animation on the UI
    /// thread that this one combines with: a transform beside a transform, or the same member. So it does when it would take a composition
    /// property over from an animation on the render thread that still moves another member in it, such as <c>Y</c> beside <c>X</c>, which goes along.
    /// </remarks>
    /// <exception cref="NotSupportedException"><paramref name="thread"/> is <see cref="AnimationThread.Compositor"/> and the compositor has no counterpart for a property or setting, or a target is neither a <see cref="Visual"/> nor a <see cref="GlyphPiece"/>.</exception>
    public static ThreadedAnimation Animate(object? targets, AnimationParams parameters, AnimationThread thread)
    {
        EnsureInitialized();
        return thread == AnimationThread.Compositor || (thread == AnimationThread.PreferCompositor && CarriesAll(TargetParser.Parse(targets)))
            ? new ThreadedAnimation(null, RunOnCompositor(targets, parameters))
            : new ThreadedAnimation(Presto.Animate(targets, parameters), null);

        bool CarriesAll(IReadOnlyList<object> parsed) =>
            FallbackReason(parsed, parameters) == null && !GlyphTracks.JoinsUIThread(parsed, parameters.Resolve(Engine.Current).Properties.Keys);
    }

    /// <summary>Animates <paramref name="targets"/> with a snapshot of <paramref name="builder"/> on the thread <paramref name="thread"/> picks.</summary>
    /// <inheritdoc cref="Animate(object?, AnimationParams, AnimationThread)" path="/exception"/>
    public static ThreadedAnimation Animate(object? targets, AnimationBuilder builder, AnimationThread thread) =>
        Animate(targets, builder.ToParams(), thread);

    /// <inheritdoc cref="Animate(object?, AnimationBuilder, AnimationThread)"/>
    public static ThreadedAnimation Animate(object? targets, Action<AnimationBuilder> build, AnimationThread thread) =>
        Animate(targets, Presto.Build(build), thread);

    internal static CompositorAnimation RunOnCompositor(object? targets, AnimationParams parameters) =>
        AnimateOnCompositor(targets, ForCompositor(parameters));

    /// <summary>Runs <paramref name="parameters"/> on <paramref name="target"/> as member <paramref name="index"/> of <paramref name="allTargets"/>, which function values and staggers resolve against and which share the tracks <paramref name="builder"/> compiles to through <paramref name="tracks"/>.</summary>
    internal static CompositorAnimation RunOnCompositor(
        Visual target, AnimationParams parameters, int index, IReadOnlyList<object> allTargets, AnimationBuilder builder, TrackCache? tracks)
    {
        EnsureInitialized();
        return new CompositorAnimation(target, index, allTargets, ForCompositor(parameters), builder, tracks);
    }

    internal static CompositorAnimationParams ForCompositor(AnimationParams p)
    {
        p = p.Resolve(Engine.Current);
        if (UnsupportedOnCompositor(p) is { } unsupported)
            throw new NotSupportedException($"{unsupported} has no counterpart on the compositor.");

        var parameters = new CompositorAnimationParams
        {
            Duration = p.Duration,
            Delay = p.Delay,
            Ease = p.Ease,
            ImmediateRender = p.ImmediateRender,
            PreserveVelocity = p.PreserveVelocity,
            Loop = p.Loop,
            LoopDelay = p.LoopDelay,
            Alternate = p.Alternate,
            Reversed = p.Reversed,
            Autoplay = p.Autoplay,
            PlaybackRate = p.PlaybackRate,
            OnBegin = p.OnBegin,
            OnComplete = p.OnComplete,
            IsReducedMotion = p.IsReducedMotion,
            HostLifetime = p.HostLifetime,
        };
        foreach (var (name, value) in p.Properties)
            parameters.Properties[name] = value;
        return parameters;
    }

    /// <summary>
    /// Why <see cref="AnimationThread.PreferCompositor"/> plays <paramref name="parameters"/> on the UI thread: the reason
    /// <see cref="CanAnimateOnCompositor(AnimationParams, out string?)"/> gives, the type of a target that is not a
    /// <see cref="Visual"/>, a brush property a target cannot carry, or a brush of a <see cref="GlyphPiece"/> it has no track for. Null when the render thread plays them.
    /// </summary>
    internal static string? FallbackReason(object? targets, AnimationParams parameters) => FallbackReason(TargetParser.Parse(targets), parameters);

    private static string? FallbackReason(IReadOnlyList<object> parsed, AnimationParams parameters)
    {
        object[] pieces = [.. parsed.Where(target => target is GlyphPiece)];
        var onlyPieces = pieces.Length > 0 && pieces.Length == parsed.Count;
        if (!onlyPieces && !CanAnimateOnCompositor(parameters, out var reason))
            return reason;
        parameters = parameters.Resolve(Engine.Current);
        if (pieces.Length > 0 && UnsupportedOnCompositor(parameters, glyphs: true) is { } unsupported)
            return unsupported;
        var properties = parameters.Properties;
        var codec = Presto.Codecs[typeof(IBrush)];
        foreach (var target in parsed)
        {
            if (target is GlyphPiece)
                continue;
            if (target is not Visual visual)
                return target.GetType().Name;
            foreach (var name in properties.Keys)
            {
                if (CompositorProperty.Find(name) != null)
                    continue;
                if (CompositorProperty.Resolve(name, visual) is not { Brush: { } brush } || !CompositorCompiler.Decodes(CompositorScratch.StartOf(visual, brush), codec))
                    return name;
            }
        }
        return pieces.Length > 0 ? GlyphTracks.FallbackReason(pieces, properties) : null;
    }

    private static string? UnsupportedOnCompositor(AnimationParams p, bool glyphs = false) =>
        p.Keyframes != null ? nameof(p.Keyframes) :
        p.FrameRate != null ? nameof(p.FrameRate) :
        p.PlaybackEase != null ? nameof(p.PlaybackEase) :
        p.Composition != null ? nameof(p.Composition) :
        p.Modifier != null ? nameof(p.Modifier) :
        CompositorCompiler.CannotWait(p.ImmediateRender, p.Delay, p.Properties, glyphs) ? nameof(p.ImmediateRender) :
        p.Id != null ? nameof(p.Id) :
        p.Priority != new TimerParams().Priority ? nameof(p.Priority) :
        p.OnBeforeUpdate != null ? nameof(p.OnBeforeUpdate) :
        p.OnUpdate != null ? nameof(p.OnUpdate) :
        p.OnLoop != null ? nameof(p.OnLoop) :
        p.OnPause != null ? nameof(p.OnPause) :
        p.OnRender != null ? nameof(p.OnRender) :
        p.HostLifetime != null && p.HostLifetime != ThreadChoice.Own ? nameof(AvaloniaAnimationParams.WhenDetached) :
        !CarriesEverySetting(p) ? "A setting" :
        null;

    private static readonly AnimationParams s_uncarried = new();
    private static AvaloniaAnimationParams? s_uncarriedAvalonia;

    // A whitelist of what ForCompositor copies, so a setting added later is rejected until it is carried. ReplayOn is the trigger's own.
    private static bool CarriesEverySetting(AnimationParams p) =>
        p with
        {
            Properties = s_uncarried.Properties,
            Duration = null,
            Delay = null,
            Ease = null,
            ImmediateRender = null,
            PreserveVelocity = null,
            Loop = null,
            LoopDelay = null,
            Alternate = null,
            Reversed = null,
            Autoplay = null,
            PlaybackRate = null,
            OnBegin = null,
            OnComplete = null,
            WhenReduced = null,
            IsReducedMotion = false,
            ReplayOn = null,
            HostLifetime = null,
        } == (p is AvaloniaAnimationParams ? s_uncarriedAvalonia ??= new() { Properties = s_uncarried.Properties } : s_uncarried);

    /// <inheritdoc cref="AnimateOnCompositor(object?, AnimationBuilder)"/>
    public static CompositorAnimation AnimateOnCompositor(object? targets, Action<AnimationBuilder> build) =>
        AnimateOnCompositor(targets, Presto.Build(build));
}
