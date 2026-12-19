namespace MonacoLabs.Presto;

/// <summary>One character column of a <see cref="DigitRoll"/>.</summary>
public readonly struct DigitColumn
{
    internal DigitColumn(char? leaving, char? entering, double progress, int direction)
    {
        Leaving = leaving;
        Entering = entering;
        Progress = progress;
        Direction = direction;
    }

    /// <summary>The character rolling out, or null when the column is new.</summary>
    public char? Leaving { get; }

    /// <summary>The character rolling in, or null when the column goes away; equal to <see cref="Leaving"/> in a column that stays.</summary>
    public char? Entering { get; }

    /// <summary>How far the column has rolled, eased: 0 shows <see cref="Leaving"/>, 1 shows <see cref="Entering"/>.</summary>
    public double Progress { get; }

    /// <summary>1 when the number counts up, so both characters move up, and -1 when it counts down.</summary>
    public int Direction { get; }

    /// <summary>Where <see cref="Leaving"/> is drawn, in line heights below its resting place.</summary>
    public double LeavingOffset => -Direction * Progress;

    /// <summary>Where <see cref="Entering"/> is drawn, in line heights below its resting place.</summary>
    public double EnteringOffset => Direction * (1 - Progress);

    /// <summary>Whether the column shows <see cref="Entering"/> alone, at its resting place.</summary>
    public bool IsAtRest => Progress == 1 || Leaving == Entering;
}
