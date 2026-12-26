using Avalonia.Controls;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;

namespace MonacoLabs.Presto;

/// <summary>An animation a <see cref="MotionTracker"/> plays on its element, either a UI-thread one or a compositor one.</summary>
internal sealed class StateDriver(Control control, MotionTracker.Entry? entry, Animation? animation, CompositorAnimation? compositor)
{
    private bool _pausedHidden;

    /// <summary>The state that played the animation, or null when it applies several at once.</summary>
    public MotionTracker.Entry? Entry => entry;

    /// <summary>When the animation ends, its delay included.</summary>
    public double End => compositor?.End ?? animation!._delay + animation.Duration;

    /// <summary>Uncovers the value beneath <paramref name="property"/>, leaving the animation's other properties as they are.</summary>
    public void Release(string property)
    {
        if (compositor != null)
        {
            compositor.RevertTrack(property);
            return;
        }
        // One still playing would write the property again, as a released compositor track would not.
        Presto.Remove(control, animation, property);
        Presto.ResolveAccessor(control, property).Revert(control, null);
    }

    /// <summary>Ends the animation and uncovers the value beneath <paramref name="property"/>.</summary>
    public void Stop(string property)
    {
        if (animation is { Canceled: false })
            animation.Cancel();
        Release(property);
    }

    /// <summary>Pauses an animation that loops forever while its element is hidden, and resumes it on a show only if it was paused here.</summary>
    public void FollowVisibility(bool visible)
    {
        if (visible)
        {
            if (!_pausedHidden)
                return;
            _pausedHidden = false;
            if (compositor != null)
                compositor.Resume();
            // Resume would revive one that was canceled meanwhile.
            else if (!animation!.Canceled)
                animation.Resume();
        }
        else if (End >= Constants.MaxValue && !(compositor?.Paused ?? animation!.Paused))
        {
            compositor?.Pause();
            animation?.Pause();
            _pausedHidden = true;
        }
    }

    /// <summary>Runs <paramref name="completed"/> when the animation plays to its end, at once when it already has, and never when it is canceled.</summary>
    public void WhenCompleted(Action completed)
    {
        if (compositor != null)
        {
            // Without Running, one that has not started would read as completed.
            if (compositor.Running)
                compositor.WhenEnded(() => { if (compositor.Completed) completed(); });
        }
        else if (animation!.Completed)
        {
            completed();
        }
        else
        {
            animation.OnComplete = _ => completed();
        }
    }
}
