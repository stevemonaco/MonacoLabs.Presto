namespace MonacoLabs.Presto;

/// <summary>A copy of a tween's value, taken by <see cref="Tween.GetFrom"/>, <see cref="Tween.GetTo"/> or <see cref="Tween.GetCurrent"/>.</summary>
public readonly record struct TweenSnapshot
{
    internal TweenSnapshot(double number, double[] channels, string text)
    {
        Number = number;
        Channels = channels;
        Text = text;
    }

    /// <summary>The value of a number or unit tween; meaningless for a color or complex one.</summary>
    public double Number { get; init; }

    /// <summary>A copy of the channels of a color or complex tween; empty otherwise.</summary>
    public double[] Channels { get; init; }

    /// <summary>The value composed as the string a target would receive, such as <c>"50px"</c> or <c>"rgba(255, 0, 0, 1)"</c>.</summary>
    public string Text { get; init; }
}
