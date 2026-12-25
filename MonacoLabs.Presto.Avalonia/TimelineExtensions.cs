using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto;

/// <summary>Adds what only Avalonia can play to a <see cref="Timeline"/>.</summary>
public static class TimelineExtensions
{
    /// <summary>
    /// Plays the effect <paramref name="effect"/> creates as part of the timeline: started when the timeline plays past
    /// <paramref name="position"/>, paused, resumed and completed with it, and undone when the playhead goes back before it or the
    /// timeline is reverted.
    /// </summary>
    /// <remarks>
    /// <paramref name="effect"/> is called again after every undo. <paramref name="duration"/> reserves room for what follows; without
    /// it the effect takes none, since its length is not known up front. Particles cannot be sought, so a seek past the position shows the
    /// effect's end state. An effect still running when the timeline ends finishes by itself.
    /// </remarks>
    public static Timeline AddEffect(this Timeline timeline, Func<ParticleEffect> effect, TimelinePosition position = default, double? duration = null)
    {
        ParticleEffect? current = null;
        timeline.Add(new TimerParams { Duration = duration ?? 0, Delay = 0 }, position);
        timeline._tail!._onPlayhead = Move;
        timeline._onStateChanged += Follow;
        timeline._onRevert += _ => Undo();
        return timeline;

        void Move(double time, bool played)
        {
            // At its exact position the effect is still to come, unless the timeline ends there.
            var past = Helpers.Round(time, Globals.Precision) > 0 || (time >= 0 && timeline._iterationTime > 0 && timeline._iterationTime >= timeline.IterationDuration);
            if (!past)
                Undo();
            else if (!played || timeline.Backwards)
                (current ??= Create()).Complete();
            // A callback earlier in this tick may have paused the timeline, as reaching its end also does.
            else if (current is null && (!timeline.Paused || timeline._currentTime >= timeline.Duration))
                current = Create();
        }

        void Follow(Timer _)
        {
            if (!timeline.Paused)
                current?.Resume();
            else if (!timeline.Canceled && !DetachTracker.IsDetachPaused(timeline))
                current?.Pause();
            // Nothing may resume it, and frozen particles would stay over the window.
            else if (!timeline.Completed)
                current?.Complete();
        }

        void Undo()
        {
            current?.Undo();
            current = null;
        }

        ParticleEffect Create()
        {
            var engine = timeline.Engine;
            var defaults = engine.Defaults;
            // Timed from its creation, not its position, a fade that composed would cut short the timeline's own on the same block.
            engine.Defaults = defaults with { Composition = Composition.Overlap };
            try
            {
                return effect();
            }
            finally
            {
                engine.Defaults = defaults;
            }
        }
    }
}
