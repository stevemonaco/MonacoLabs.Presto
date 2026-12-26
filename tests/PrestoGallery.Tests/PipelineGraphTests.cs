using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class PipelineGraphTests
{
    private static readonly PipelineGraph Graph = new(
        new("a", 100),
        new("b", 200, "a"),
        new("c", 500, "a"),
        new("d", 100, "b", "c"));

    [Fact]
    public void AJobStandsOneStageAfterTheLastItNeedsBesideThoseThatRunAtOnce() =>
        Assert.Equal(["a", "b,c", "d"], Graph.Stages().Select(stage => string.Join(',', stage.Select(job => job.Name))));

    [Fact]
    public void AnInsertedJobTakesOverWhatTheNextOneWaitedFor()
    {
        var longer = Graph.Insert("new", 50, before: "d");

        Assert.Equal([("a", "b"), ("a", "c"), ("b", "new"), ("c", "new"), ("new", "d")], longer.Links);
        Assert.Equal(["a", "b,c", "new", "d"], longer.Stages().Select(stage => string.Join(',', stage.Select(job => job.Name))));
        Assert.Equal(4, Graph.Jobs.Count);
    }

    [Fact]
    public void AJobStartsWhenTheLastPulseOfTheJobsItNeedsArrives()
    {
        var steps = Graph.Plan(new HashSet<string>(), failing: null, travel: 10);

        Assert.Equal([("a", 0, 100), ("b", 110, 310), ("c", 110, 610), ("d", 620, 720)], steps.Select(step => (step.Job.Name, step.Start, step.End)));
        Assert.All(steps, step => Assert.True(step.Passes));
    }

    [Fact]
    public void NothingBehindAFailingJobStartsAndTheRetryTakesUpFromIt()
    {
        var failed = Graph.Plan(new HashSet<string>(), failing: "c", travel: 10);
        Assert.Equal([("a", true), ("b", true), ("c", false)], failed.Select(step => (step.Job.Name, step.Passes)));

        var retry = Graph.Plan(new HashSet<string> { "a", "b" }, failing: null, travel: 10);
        Assert.Equal([("c", 10), ("d", 520)], retry.Select(step => (step.Job.Name, step.Start)));
    }
}
