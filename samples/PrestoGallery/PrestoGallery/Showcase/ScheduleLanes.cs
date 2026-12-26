namespace PrestoGallery.Showcase;

/// <summary>Splits a day's column between events that overlap.</summary>
public static class ScheduleLanes
{
    /// <summary>
    /// The lane of each span and the number of lanes in its cluster, in the order given. A cluster is a run of spans with no
    /// free moment between them; a span takes the first lane that is free when it starts, the longer of two that start together first.
    /// </summary>
    public static (int Lane, int Lanes)[] Assign(IReadOnlyList<(int Start, int End)> spans)
    {
        var result = new (int Lane, int Lanes)[spans.Count];
        var cluster = new List<int>();
        var laneEnds = new List<int>();
        var clusterEnd = 0;
        foreach (var i in Enumerable.Range(0, spans.Count).OrderBy(i => spans[i].Start).ThenByDescending(i => spans[i].End))
        {
            var (start, end) = spans[i];
            if (start >= clusterEnd)
                Close();
            var lane = laneEnds.FindIndex(laneEnd => laneEnd <= start);
            if (lane < 0)
            {
                lane = laneEnds.Count;
                laneEnds.Add(0);
            }
            laneEnds[lane] = end;
            result[i].Lane = lane;
            cluster.Add(i);
            clusterEnd = Math.Max(clusterEnd, end);
        }
        Close();
        return result;

        void Close()
        {
            foreach (var i in cluster)
                result[i].Lanes = laneEnds.Count;
            cluster.Clear();
            laneEnds.Clear();
        }
    }
}
