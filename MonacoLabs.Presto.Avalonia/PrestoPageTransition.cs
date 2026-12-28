using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Effects;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto;

/// <summary>An Avalonia page transition that plays <see cref="Enter"/> on the incoming host and <see cref="Exit"/> on the outgoing one.</summary>
/// <remarks>
/// It holds builders, not animations, so one instance can serve several hosts and every transition reads
/// <see cref="Recipes.Tokens"/>, reduced motion and function values afresh. A canceled transition leaves both hosts where
/// they stand for the next one to take over; a host no transition claims by the next frame is reverted.
/// </remarks>
public sealed class PrestoPageTransition : IPageTransition, IProgressPageTransition
{
    private static readonly ConditionalWeakTable<Visual, HostRun> s_hosts = new();

    /// <summary>Plays on the incoming host, stating the values it arrives from; null leaves it still.</summary>
    public AnimationBuilder? Enter { get; set; }

    /// <summary>Plays on the outgoing host until it is hidden, stating the values it leaves towards; null leaves it still.</summary>
    public AnimationBuilder? Exit { get; set; }

    /// <summary>Plays on the incoming host going back; null plays <see cref="Exit"/> reversed.</summary>
    public AnimationBuilder? BackEnter { get; set; }

    /// <summary>Plays on the outgoing host going back; null plays <see cref="Enter"/> reversed.</summary>
    public AnimationBuilder? BackExit { get; set; }

    /// <summary>How the two hosts stack while the transition runs.</summary>
    public PageStacking Stacking { get; set; } = PageStacking.IncomingAboveForward;

    /// <summary>The thread both hosts play on; the default takes the render thread whenever both builders fit it. Seeks (<see cref="Update"/>) always run on the UI thread.</summary>
    public AnimationThread Thread { get; set; } = AnimationThread.PreferCompositor;

    // Keyed by the visual parent of the pair's pages, or by this transition while they have none.
    private readonly ConditionalWeakTable<object, ProgressRun> _progress = new();

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException"><see cref="Thread"/> is <see cref="AnimationThread.Compositor"/> and a builder in play sets something the compositor has no counterpart for.</exception>
    public Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.CompletedTask;
        var (incoming, outgoing) = Begin(from, to, forward, seekable: false);
        return Finish(incoming, outgoing, cancellationToken);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Seeks paused UI-thread animations, never compositor ones, to <paramref name="progress"/> of the pair's whole length with every
    /// ease replaced by a linear one, so a dragged page stays under the pointer. It does nothing while several pages are visible.
    /// </remarks>
    public void Update(double progress, Visual? from, Visual? to, bool forward, double pageLength, IReadOnlyList<PageTransitionItem> visibleItems)
    {
        if (visibleItems.Count > 0)
            return;
        var host = from?.GetVisualParent() ?? to?.GetVisualParent() ?? (object)this;
        if (!_progress.TryGetValue(host, out var run) || run.From != from || run.To != to || run.Forward != forward
            || run.Incoming?.IsCurrent == false || run.Outgoing?.IsCurrent == false)
        {
            run?.Release();
            var (incoming, outgoing) = Begin(from, to, forward, seekable: true);
            _progress.AddOrUpdate(host, run = new ProgressRun(from, to, forward, incoming, outgoing));
        }
        var time = progress * Math.Max(run.Incoming?.Length ?? 0, run.Outgoing?.Length ?? 0);
        run.Incoming?.Seek(time);
        run.Outgoing?.Seek(time);
    }

    /// <inheritdoc/>
    public void Reset(Visual visual)
    {
        foreach (var (host, progress) in _progress)
        {
            if (progress.From == visual || progress.To == visual)
            {
                progress.Release();
                _progress.Remove(host);
            }
        }
        if (s_hosts.TryGetValue(visual, out var run))
            run.Release();
    }

    private (HostRun? Incoming, HostRun? Outgoing) Begin(Visual? from, Visual? to, bool forward, bool seekable)
    {
        PrestoAvalonia.EnsureInitialized();
        using var origin = PrestoDiagnostics.Origin("PageTransition");
        var enter = to == null ? null : forward ? Enter?.Resolve() : BackEnter?.Resolve() ?? Reversed(Exit);
        var exit = from == null ? null : forward ? Exit?.Resolve() : BackExit?.Resolve() ?? Reversed(Enter);
        using var scrim = to == null ? null : ScrimComposer.Keep(to);
        if (!seekable && to != null && s_hosts.TryGetValue(to, out var stopped))
            enter = stopped.Return(enter, Thread == AnimationThread.Compositor);
        var compositor = !seekable && Thread switch
        {
            AnimationThread.UIThread => false,
            AnimationThread.Compositor => true,
            _ => (enter == null || PrestoAvalonia.FallbackReason(to, enter) == null) && (exit == null || PrestoAvalonia.FallbackReason(from, exit) == null),
        };
        bool? incomingAbove = Stacking switch
        {
            PageStacking.IncomingAboveForward => forward,
            PageStacking.IncomingAbove => true,
            PageStacking.OutgoingAbove => false,
            _ => null,
        };

        if (to != null)
            to.IsVisible = true;
        var incoming = to == null ? null : new HostRun(to, enter, compositor, seekable, incomingAbove is { } above ? above ? 1 : 0 : null);
        var outgoing = from == null ? null : new HostRun(from, exit, compositor, seekable, incomingAbove is { } below ? below ? 0 : 1 : null);
        return (incoming, outgoing);
    }

    private static AnimationParams? Reversed(AnimationBuilder? builder) =>
        builder?.Resolve() is { } parameters ? parameters with { Reversed = parameters.Reversed != true } : null;

    private static async Task Finish(HostRun? incoming, HostRun? outgoing, CancellationToken cancellationToken)
    {
        using (cancellationToken.Register(() =>
        {
            incoming?.Cancel();
            outgoing?.Cancel();
        }))
        {
            // Awaited one by one, not through Task.WhenAll, so completion posts straight to the UI context without a thread-pool hop.
            await (incoming?.Done ?? Task.CompletedTask);
            await (outgoing?.Done ?? Task.CompletedTask);
        }

        if (cancellationToken.IsCancellationRequested)
            return;
        // Hidden before anything reverts, so the outgoing host never shows at rest.
        if (outgoing is { IsCurrent: true })
            outgoing.Hide();
        incoming?.Release();
        outgoing?.Release();
    }

    private sealed record ProgressRun(Visual? From, Visual? To, bool Forward, HostRun? Incoming, HostRun? Outgoing)
    {
        public void Release()
        {
            Incoming?.Release();
            Outgoing?.Release();
        }
    }

    private sealed class HostRun
    {
        private readonly Visual _host;
        private readonly Animation? _animation;
        private readonly IRevertible? _stood;
        private readonly CompositorAnimation? _compositorAnimation;
        private readonly IDisposable? _zIndex;
        private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private HostRun? _previous;

        public HostRun(Visual host, AnimationParams? parameters, bool compositor, bool seekable, int? zIndex)
        {
            _host = host;
            HostRun? otherThread = null;
            if (s_hosts.TryGetValue(host, out var previous))
            {
                previous.Stop();
                // A seek measures from the host's base values, so it cannot start where a running transition stands.
                if (seekable)
                    previous.Revert();
                else if (parameters != null && (compositor ? previous._animation != null : previous._compositorAnimation != null))
                    otherThread = previous;
                else
                    _previous = previous;
            }
            s_hosts.AddOrUpdate(host, this);

            if (zIndex is { } z)
                _zIndex = host.SetValue(Visual.ZIndexProperty, z, BindingPriority.Animation);
            if (parameters == null)
            {
                _done.SetResult();
            }
            else if (compositor)
            {
                _compositorAnimation = PrestoAvalonia.RunOnCompositor(host, parameters);
                // Reverted once the compositor has seeded from it, so both land in one commit and the offset is never drawn twice.
                otherThread?.Revert();
                _compositorAnimation.WhenEnded(() => _done.TrySetResult());
            }
            else
            {
                // The UI thread reads its start values from the host, so the host has to stand where the compositor left it.
                if (otherThread != null)
                    _stood = otherThread._compositorAnimation!.ScratchOf(host)!.HandOver(host, otherThread.Revert);
                _animation = Presto.Animate(host, parameters with { Autoplay = seekable ? false : parameters.Autoplay, HostLifetime = WhenDetached.Continue });
                _animation.WhenEnded(() => _done.TrySetResult());
                // Whoever seeks supplies the progress and its own settle, and easing it again would move the page away from the pointer.
                if (seekable)
                {
                    _animation._ease = null;
                    for (var tween = _animation._headTween; tween != null; tween = tween._next)
                        tween._ease = Eases.None;
                }
            }
        }

        public Task Done => _done.Task;

        public bool IsCurrent => s_hosts.TryGetValue(_host, out var run) && run == this;

        public void Cancel()
        {
            Stop();
            if (TopLevel.GetTopLevel(_host) is { } top)
                top.RequestAnimationFrame(_ => Dispatcher.UIThread.Post(Release));
            else
                Release();
        }

        public void Hide() => _host.IsVisible = false;

        public double Length => _animation is { } animation ? animation._delay + animation.Duration : 0;

        // Measured from the transition's start, so a staged side is sought into its delay.
        public void Seek(double time) => _animation?.Seek(time - _animation._delay);

        public void Release()
        {
            if (!IsCurrent)
                return;
            s_hosts.Remove(_host);
            Revert();
        }

        // Stops and reverts this run, and returns the tweens that take its host from where it stood to rest, on the timing of parameters.
        public AnimationParams? Return(AnimationParams? parameters, bool compositor)
        {
            Stop();
            if (parameters == null)
            {
                Release();
                return null;
            }
            // Throws for keyframes and settings the compositor lacks, some of which the tweens below would drop.
            if (compositor)
                PrestoAvalonia.ForCompositor(parameters);

            var named = parameters.Keyframes is { } keyframes ? KeyframeExpander.Expand(keyframes, parameters, 0) : parameters.Properties;
            var settings = new OrderedDictionary<string, TweenParams?>();
            foreach (var (name, value) in named)
                settings[Presto.Canonicalize(_host, name)] = value.Raw as TweenParams;
            foreach (var name in Moved())
            {
                if ((!compositor || CompositorProperty.Resolve(name, _host) != null) && !settings.Keys.Any(other => EffectShorthands.Exclude(name, other)))
                    settings.TryAdd(name, null);
            }

            var stood = Read(settings.Keys);
            Release();
            var rest = Read(settings.Keys);
            var tweens = new OrderedDictionary<string, TweenValue>();
            foreach (var (name, own) in settings)
            {
                var (from, to) = (stood[name], rest[name]);
                // An image or drawing brush cannot be tweened to.
                if (!CompositorCompiler.Decodes(to.Raw, Presto.Codecs[typeof(IBrush)]))
                    continue;
                // An open circle has no center to move to.
                if (name == nameof(ClipShorthand.ClipCircleCenter))
                    to = from;
                if (parameters.Reversed == true)
                    (from, to) = (to, from);
                tweens[name] = new TweenParams { From = from, To = to, Delay = own?.Delay, Duration = own?.Duration, Ease = own?.Ease };
            }
            // Rendered at once, so a delay never shows the host at rest first.
            return parameters with { Properties = tweens, Keyframes = null, ImmediateRender = true };
        }

        private IEnumerable<string> Moved()
        {
            for (var run = this; run != null; run = run._previous)
            {
                foreach (var timer in (Timer?[])[run._animation, run._compositorAnimation?.Clock, run._stood as Animation])
                {
                    for (var tween = timer?._headTween; tween != null; tween = tween._next)
                        yield return tween.Property;
                }
            }
        }

        // A property a compositor animation holds stands where its mirror does, and the rest where the host has it.
        private Dictionary<string, TweenValue> Read(IReadOnlyCollection<string> properties)
        {
            var mirror = CompositorScratch.Seed(_host, properties);
            return properties.ToDictionary(name => name, name =>
            {
                var value = CompositorProperty.Resolve(name, _host) is { } composed ? Presto.Get(mirror, composed.Channel) : Presto.Get(_host, name);
                // Snapshotted, since the codec reuses the brush it draws.
                return TweenValue.Of(value is IBrush brush ? brush.ToImmutable() : value);
            });
        }

        private void Stop()
        {
            _animation?.Cancel();
            // A pause keeps the composition properties registered, so the next compositor animation seeds from where they stand.
            _compositorAnimation?.Pause();
            _done.TrySetResult();
        }

        private void Revert()
        {
            _animation?.Revert();
            _stood?.Revert();
            _compositorAnimation?.Revert();
            _zIndex?.Dispose();
            _previous?.Revert();
            _previous = null;
        }
    }
}
