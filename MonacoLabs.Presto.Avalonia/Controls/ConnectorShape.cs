namespace MonacoLabs.Presto.Controls;

/// <summary>The course a connector takes between its two ends.</summary>
public enum ConnectorShape
{
    /// <summary>One straight line.</summary>
    Straight,

    /// <summary>A curve that leaves and arrives square to the sides it joins.</summary>
    Curve,

    /// <summary>Horizontal and vertical runs joined by rounded corners.</summary>
    Elbow,
}
