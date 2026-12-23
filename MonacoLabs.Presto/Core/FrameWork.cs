namespace MonacoLabs.Presto.Core;

/// <summary>Work a root timer has before its next played frame, which the engine's update tests in one field.</summary>
[Flags]
internal enum FrameWork : byte
{
    None = 0,
    /// <summary>A timeline whose playhead has not moved since it was created or last rewound.</summary>
    AtStart = 1,
    /// <summary>Children were added while <see cref="AtStart"/>, so their starts are written before the first render that is not internal.</summary>
    StartPass = 2,
    /// <summary>A timeline with pause points, whose played frames stop on the first one they cross.</summary>
    PausePoints = 4,
}
