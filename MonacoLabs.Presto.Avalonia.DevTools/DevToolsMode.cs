namespace MonacoLabs.Presto.DevTools;

/// <summary>Where <see cref="PrestoDevTools"/> shows its panel.</summary>
public enum DevToolsMode
{
    /// <summary>Docked over the bottom of the inspected window, on every platform.</summary>
    Floating,

    /// <summary>In a window of its own. A top level that is not a <see cref="Avalonia.Controls.Window"/>, as on mobile and in the browser, gets <see cref="Floating"/> instead.</summary>
    Window,
}
