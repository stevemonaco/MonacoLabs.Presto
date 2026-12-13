namespace MonacoLabs.Presto.Core;

/// <summary>Upstream <c>globals</c> that stay process-wide: read and written atomically but unlocked, so set them before creating a second engine (CORE-THREADING).</summary>
internal static class Globals
{
    private static int s_precision = 4;
    private static double s_timeScale = 1.0;
    private static double s_tickThreshold = 200;

    public static int Precision
    {
        get => Volatile.Read(ref s_precision);
        set => Volatile.Write(ref s_precision, value);
    }

    public static double TimeScale
    {
        get => Volatile.Read(ref s_timeScale);
        set => Volatile.Write(ref s_timeScale, value);
    }

    public static double TickThreshold
    {
        get => Volatile.Read(ref s_tickThreshold);
        set => Volatile.Write(ref s_tickThreshold, value);
    }
}
