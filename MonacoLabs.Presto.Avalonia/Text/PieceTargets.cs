using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Core;

namespace MonacoLabs.Presto.Text;

/// <summary>
/// A trigger's animation played on the pieces <see cref="TextReveal.PiecesProperty"/> asks for: the text is held
/// transparent until they exist, the animation is rebuilt each time they are replaced, and when it completes a split is
/// reverted and an <see cref="AnimatedText"/> is back at rest.
/// </summary>
internal sealed class PieceTargets : IRevertible, IReleasable
{
    private IDisposable? _hold;
    private Action? _end;
    private ThreadedAnimation? _animation;
    private Action? _ended;

    private PieceTargets(Control text, TextPieces pieces, AnimationBuilder builder, AnimationParams parameters, AnimationThread thread, string origin, Action? ended)
    {
        var mask = TextReveal.GetMask(text);
        if (mask && pieces != TextPieces.Lines && text is AnimatedText)
            throw new InvalidOperationException($"An AnimatedText masks only whole lines: set TextReveal.Pieces to Lines instead of {pieces}, or use a TextBlock.");
        if (ended is null)
        {
            _hold = text.SetValue(Visual.OpacityProperty, 0d, BindingPriority.Animation);
            var completed = parameters.OnComplete;
            parameters = parameters with
            {
                OnComplete = timer =>
                {
                    completed?.Invoke(timer);
                    Revert();
                },
            };
        }
        if (text is AnimatedText glyphs)
            PlayOnGlyphs(glyphs, pieces, mask, builder, parameters, thread, origin, ended);
        else
            PlayOnSplit((TextBlock)text, pieces, mask, parameters, ended);
    }

    /// <summary>The animation over the current pieces, an Animation or a <see cref="CompositorAnimation"/>, rebuilt each time they are replaced; null once reverted.</summary>
    public IRevertible? Animation => (IRevertible?)_animation?.Compositor ?? _animation?.UIThread;

    /// <summary>Holds the animation paused while true, including the one built over new pieces.</summary>
    public bool Paused
    {
        get;
        set
        {
            field = value;
            if (value)
                _animation?.Pause();
            // Resume would revive one that was canceled meanwhile.
            else if (_animation is not { UIThread.Canceled: true })
                _animation?.Resume();
        }
    }

    bool IReleasable.IsReleased => _end is null;

    /// <summary>
    /// Plays <paramref name="parameters"/>, which <paramref name="builder"/> resolved to, on <paramref name="target"/>'s pieces; null when it is not a text control asking
    /// for pieces, or the parameters are a reduced form. Only the pieces of an <see cref="AnimatedText"/> play on another <paramref name="thread"/> than the UI thread. An exit, which passes <paramref name="ended"/>, splits
    /// at once with no hold and keeps the pieces as it leaves them until <see cref="Revert"/>; <paramref name="ended"/> runs when its animation ends, not when one over new pieces replaces it.
    /// </summary>
    public static PieceTargets? Play(Visual target, AnimationBuilder builder, AnimationParams parameters, AnimationThread thread, string origin, Action? ended = null) =>
        TextReveal.PiecesOf(target) is var pieces and not TextPieces.None && !parameters.IsReducedMotion
            ? new PieceTargets((Control)target, pieces, builder, parameters, thread, origin, ended)
            : null;

    public void Revert()
    {
        _hold?.Dispose();
        _hold = null;
        var end = _end;
        _end = null;
        end?.Invoke();
    }

    /// <summary>Has the exit report its end again, once its animation has been turned round.</summary>
    public void AwaitEnd() => _animation?.WhenEnded(_ended!);

    private void PlayOnSplit(TextBlock block, TextPieces pieces, bool mask, AnimationParams parameters, Action? ended)
    {
        var split = PrestoAvalonia.SplitText(block, pieces switch
        {
            TextPieces.Lines => new() { Lines = new() { Wrap = mask }, Words = null },
            TextPieces.Words => new() { Words = new() { Wrap = mask } },
            _ => new() { Words = null, Chars = new() { Wrap = mask } },
        });
        _end = () => split.Revert();
        split.AddEffect(split => Started(new ThreadedAnimation(Presto.Animate(pieces switch
        {
            TextPieces.Lines => split.Lines,
            TextPieces.Words => split.Words,
            _ => split.Chars,
        }, parameters), null), ended).UIThread!);
    }

    private void PlayOnGlyphs(AnimatedText text, TextPieces pieces, bool mask, AnimationBuilder builder, AnimationParams parameters, AnimationThread thread, string origin, Action? ended)
    {
        var build = ThreadedAnimation.KeepTime(text =>
        {
            var targets = pieces switch
            {
                TextPieces.Lines => text.Lines,
                TextPieces.Words => text.Words,
                _ => text.Glyphs,
            };
            // With nothing to play on, only a UI-thread animation completes.
            var animation = PrestoAvalonia.Animate(targets, parameters, targets.Count == 0 ? AnimationThread.UIThread : thread);
            if (thread == AnimationThread.PreferCompositor)
                ThreadChoice.NoteFallback(text, builder, origin, PrestoAvalonia.FallbackReason(targets, parameters));
            return Started(animation, ended);
        });
        Func<AnimatedText, Action?> effect = text =>
        {
            // The animation that new pieces replace is reverted, which does not end the reveal.
            _animation = null;
            var animation = build(text);
            // ReduceAll completes a one-shot inside its creation, before there is an animation to revert.
            if (_end is null)
                animation.Revert();
            return null;
        };
        _end = () =>
        {
            text._effects.Remove(effect);
            var animation = _animation;
            _animation = null;
            animation?.Revert();
            text.MasksLines = false;
        };
        // A split registers itself.
        Engine.Current.CurrentScope?.Register(this);
        text.MasksLines = mask;
        text.AddEffect(effect);
    }

    private ThreadedAnimation Started(ThreadedAnimation animation, Action? ended)
    {
        // A new split reverts the animation it replaces before this one exists.
        animation.UIThread?._onRevert += _ =>
        {
            if (_animation == animation)
                _animation = null;
        };
        _animation = animation;
        if (Paused)
            animation.Pause();
        _hold?.Dispose();
        _hold = null;
        if (ended is not null)
        {
            _ended = () =>
            {
                if (_animation == animation)
                    ended();
            };
            animation.WhenEnded(_ended);
        }
        return animation;
    }
}
