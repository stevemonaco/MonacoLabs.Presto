namespace PrestoGallery.Showcase.Pages;

/// <summary>The jobs of a pipeline, each listed after the ones it needs.</summary>
public sealed class PipelineGraph(params PipelineJob[] jobs)
{
    public IReadOnlyList<PipelineJob> Jobs => jobs;

    /// <summary>Every pair of a job and one that waits for it.</summary>
    public IEnumerable<(string From, string To)> Links => jobs.SelectMany(job => job.Needs.Select(need => (need, job.Name)));

    /// <summary>The jobs in columns: each stands one after the last of the jobs it needs, and those that share a column run side by side.</summary>
    public IReadOnlyList<IReadOnlyList<PipelineJob>> Stages()
    {
        var stages = new Dictionary<string, int>();
        foreach (var job in jobs)
            stages[job.Name] = job.Needs.Select(need => stages[need] + 1).DefaultIfEmpty().Max();
        return [.. jobs.GroupBy(job => stages[job.Name]).OrderBy(stage => stage.Key).Select(stage => stage.ToList())];
    }

    /// <summary>A pipeline with a job of <paramref name="name"/> put in front of <paramref name="before"/>, which hands it everything it was waiting for.</summary>
    public PipelineGraph Insert(string name, double work, string before) => new(
    [
        .. jobs.SelectMany(job => job.Name == before
            ? [new PipelineJob(name, work, job.Needs), job with { Needs = [name] }]
            : new[] { job }),
    ]);

    /// <summary>
    /// The run of every job not yet <paramref name="passed"/>, in order. A pulse takes <paramref name="travel"/> between two jobs, and
    /// nothing that waits for <paramref name="failing"/> starts.
    /// </summary>
    public IReadOnlyList<PipelineStep> Plan(IReadOnlySet<string> passed, string? failing, double travel)
    {
        var ends = passed.ToDictionary(name => name, _ => 0d);
        var steps = new List<PipelineStep>();
        foreach (var job in jobs)
        {
            if (passed.Contains(job.Name) || !job.Needs.All(ends.ContainsKey))
                continue;
            var step = new PipelineStep(job, job.Needs.Select(need => ends[need] + travel).DefaultIfEmpty().Max(), job.Name != failing);
            steps.Add(step);
            if (step.Passes)
                ends[job.Name] = step.End;
        }
        return steps;
    }
}
