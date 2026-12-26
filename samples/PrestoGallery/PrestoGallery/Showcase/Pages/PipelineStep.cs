namespace PrestoGallery.Showcase.Pages;

/// <summary>One job's part in a run: when its last pulse arrives, when it is done, and whether it passes.</summary>
public readonly record struct PipelineStep(PipelineJob Job, double Start, bool Passes)
{
    public double End => Start + Job.Work;
}
