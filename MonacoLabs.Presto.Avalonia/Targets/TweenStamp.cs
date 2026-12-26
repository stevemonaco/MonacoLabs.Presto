namespace MonacoLabs.Presto.Targets;

/// <summary>Tells a tool whether a tween's from, current or to value changed, without the allocating snapshots.</summary>
internal static class TweenStamp
{
    /// <summary>A hash of every number <see cref="Tween.GetFrom"/>, <see cref="Tween.GetCurrent"/> and <see cref="Tween.GetTo"/> would report.</summary>
    internal static int Of(Tween tween)
    {
        var hash = new HashCode();
        hash.Add(tween._fromNumber);
        hash.Add(tween._number);
        hash.Add(tween._toNumber);
        foreach (var number in tween._fromNumbers)
            hash.Add(number);
        foreach (var number in tween._numbers)
            hash.Add(number);
        foreach (var number in tween._toNumbers)
            hash.Add(number);
        return hash.ToHashCode();
    }
}
