namespace MonacoLabs.Presto.Controls;

/// <summary>A control that shows one of its frames at a time, which <see cref="Prebuilt.Sprites.PlayFrames"/> plays.</summary>
internal interface IFrameControl
{
    int FrameCount { get; }
}
