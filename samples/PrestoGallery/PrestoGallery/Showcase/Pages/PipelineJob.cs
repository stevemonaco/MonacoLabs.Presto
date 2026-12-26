namespace PrestoGallery.Showcase.Pages;

/// <summary>A job of the Pipeline page: how long it works, in milliseconds, and the names of the jobs it waits for.</summary>
public sealed record PipelineJob(string Name, double Work, params string[] Needs);
