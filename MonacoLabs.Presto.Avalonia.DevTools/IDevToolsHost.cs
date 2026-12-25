namespace MonacoLabs.Presto.DevTools;

/// <summary>What a <see cref="DevToolsPanel"/> is shown in.</summary>
internal interface IDevToolsHost
{
    DevToolsMode Mode { get; }

    /// <summary>Lets go of the panel, so another host can take it, and goes away without closing DevTools.</summary>
    void Release();

    /// <summary>Follows the panel being collapsed to its transport bar.</summary>
    void Collapse(bool collapsed);
}
