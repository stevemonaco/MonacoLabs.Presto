using Avalonia;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto;

/// <summary>The arrivals under <paramref name="key"/> in one pass, in order, and the tracks they share.</summary>
internal sealed class ArrivalBatch(Visual key)
{
    // Arrivals under one panel in one pass; cleared once the pass has rendered.
    private static readonly Dictionary<Visual, ArrivalBatch> s_batches = [];

    // Batches of elements already laid out that wait for the loop playing them to end.
    private static readonly List<ArrivalBatch> s_laidOut = [];

    private bool _waits;

    public List<object> Elements { get; } = [];

    public TrackCache Tracks { get; } = [];

    /// <summary>The open batch under <paramref name="key"/>, or a new one that stays open for the pass, or for the loop that forms it when <paramref name="laidOut"/>.</summary>
    public static ArrivalBatch Of(Visual key, bool laidOut)
    {
        if (s_batches.TryGetValue(key, out var batch))
            return batch;
        s_batches[key] = batch = new ArrivalBatch(key);
        // Called from LayoutUpdated, AfterLayout would keep the batch open until the next pass.
        if (laidOut)
            Dispatcher.UIThread.Post(batch.Close, DispatcherPriority.Background);
        else
            ItemChanges.AfterLayout((Layoutable)key, batch.Close);
        return batch;
    }

    public static bool IsOpen(Visual key) => s_batches.ContainsKey(key);

    public static void Close(Visual key) => s_batches.Remove(key);

    /// <summary>Resolves the batches formed by elements that were laid out already, which no later layout pass does.</summary>
    public static void ResolveLaidOut()
    {
        if (s_laidOut.Count == 0)
            return;
        var batches = s_laidOut.ToArray();
        s_laidOut.Clear();
        foreach (var batch in batches)
            batch.Resolve();
    }

    /// <summary>Resolves the batch once it is complete: after the layout pass that forms it, or the loop that does when <paramref name="laidOut"/>.</summary>
    public void ResolveLater(bool laidOut)
    {
        if (_waits)
            return;
        _waits = true;
        if (laidOut)
            s_laidOut.Add(this);
        else
            ItemChanges.AfterLayout((Layoutable)key, Resolve, posted: false);
    }

    public void Close()
    {
        if (s_batches.GetValueOrDefault(key) == this)
            s_batches.Remove(key);
    }

    /// <summary>Plays the members that waited for the whole batch and its layout, each with its place among those still in it.</summary>
    public void Resolve()
    {
        Close();
        if (!key.IsAttachedToVisualTree())
            return;
        PresenceTracker[] members = [.. Elements.Select(element => Presence.TrackerOf((Visual)element)).Where(tracker => tracker?.IsIn(this) == true)!];
        var targets = Array.ConvertAll(members, object (member) => member.Control);
        // All stand-ins go first, so positions are measured where the elements rest and not at their start values.
        foreach (var member in members)
            member.EndStandIn();
        for (var i = 0; i < members.Length; i++)
            members[i].PlayResolved(i, targets);
    }
}
