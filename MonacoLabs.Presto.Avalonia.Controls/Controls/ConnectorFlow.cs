namespace MonacoLabs.Presto.Controls;

/// <summary>The steady stream a <see cref="Connector"/> shows from its <see cref="Connector.From"/> to its <see cref="Connector.To"/>.</summary>
public enum ConnectorFlow
{
    /// <summary>None; the line is solid and still.</summary>
    None,

    /// <summary>The line itself is dashed, and its dashes travel.</summary>
    Dashes,

    /// <summary>Evenly spaced comets of <see cref="Connector.PulseColor"/> travel over the line.</summary>
    Pulses,
}
