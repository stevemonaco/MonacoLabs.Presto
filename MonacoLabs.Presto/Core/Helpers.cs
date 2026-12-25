namespace MonacoLabs.Presto.Core;

internal static class Helpers
{
    public static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;

    public static double ClampInfinity(double v) =>
        double.IsPositiveInfinity(v) ? Constants.MaxValue : double.IsNegativeInfinity(v) ? -Constants.MaxValue : v;

    private static readonly double[] s_powersOfTen = [1, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11, 1e12, 1e13, 1e14, 1e15];

    public static double Round(double v, int decimals)
    {
        if (decimals < 0)
            return v;
        if (decimals == 0)
            return RoundHalfUp(v);
        var p = decimals < s_powersOfTen.Length ? s_powersOfTen[decimals] : Math.Pow(10, decimals);
        return RoundHalfUp(v * p) / p;
    }

    public static double NormalizeTime(double v) =>
        v <= Constants.MinValue ? Constants.MinValue : ClampInfinity(Round(v, 11));

    public static double Lerp(double start, double end, double factor) =>
        factor == 1 ? end : factor == 0 ? start : start + (end - start) * factor;

    public static double[] CloneNumbers(double[]? numbers) => numbers is null or { Length: 0 } ? [] : (double[])numbers.Clone();

    // JavaScript Math.round: ties go toward +Infinity. .NET's MidpointRounding.ToPositiveInfinity is a ceiling, not this.
    private static double RoundHalfUp(double v)
    {
        var floor = Math.Floor(v);
        return v - floor >= 0.5 ? floor + 1 : floor;
    }

    public static void ForEachChildren(Clock parent, Action<Timer> callback, bool reverse = false)
    {
        var next = reverse ? parent._tail : parent._head;
        while (next != null)
        {
            var currentNext = reverse ? next._prev : next._next;
            callback(next);
            next = currentNext;
        }
    }

    public static void RemoveChild(Clock parent, Timer child)
    {
        var prev = child._prev;
        var next = child._next;
        if (prev == null && parent._head != child)
            return;
        if (parent._nextChild == child)
            parent._nextChild = parent._nextChildIsPrev ? prev : next;
        if (prev != null)
            prev._next = next;
        else
            parent._head = next;
        if (next != null)
            next._prev = prev;
        else
            parent._tail = prev;
        child._prev = null;
        child._next = null;
    }

    public static void AddChild(Clock parent, Timer child, Func<Timer, Timer, bool>? sortMethod = null)
    {
        var prev = parent._tail;
        while (prev != null && sortMethod != null && sortMethod(prev, child))
            prev = prev._prev;
        var next = prev != null ? prev._next : parent._head;
        if (prev != null)
            prev._next = child;
        else
            parent._head = child;
        if (next != null)
            next._prev = child;
        else
            parent._tail = child;
        child._prev = prev;
        child._next = next;
    }
}
