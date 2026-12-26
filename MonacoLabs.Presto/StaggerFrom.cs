using System.Globalization;

namespace MonacoLabs.Presto;

/// <summary>
/// Where a stagger measures its distances from: one of the named origins, a target index, a normalized
/// <c>[x, y(, z)]</c> position inside the grid, an object or a point. The default is <see cref="First"/>.
/// </summary>
public readonly struct StaggerFrom
{
    private enum Origin
    {
        First,
        Center,
        Last,
        Random,
        Index,
        Position,
        Target,
        Point,
        Marked,
    }

    private readonly Origin _origin;
    private readonly int _index;
    private readonly double[]? _position;
    private readonly object? _target;
    private readonly Func<object, bool>? _marks;

    private StaggerFrom(Origin origin, int index = 0, double[]? position = null, object? target = null, Func<object, bool>? marks = null)
    {
        _origin = origin;
        _index = index;
        _position = position;
        _target = target;
        _marks = marks;
    }

    /// <summary>The first target, so the stagger runs front to back.</summary>
    public static StaggerFrom First => new(Origin.First);

    /// <summary>The middle target, so the stagger spreads outwards in both directions.</summary>
    public static StaggerFrom Center => new(Origin.Center);

    /// <summary>The last target, so the stagger runs back to front.</summary>
    public static StaggerFrom Last => new(Origin.Last);

    /// <summary>Shuffles the computed values, so the targets are staggered in a random order.</summary>
    public static StaggerFrom Random => new(Origin.Random);

    /// <summary>A normalized position in the grid, where <c>(0, 0)</c> is its first cell and <c>(1, 1)</c> its last.</summary>
    public static StaggerFrom At(double x, double y, double? z = null) =>
        new(Origin.Position, position: z is { } depth ? [x, y, depth] : [x, y]);

    /// <summary>
    /// The position of <paramref name="target"/>, which need not be one of the animated targets, measured as theirs are
    /// (see <see cref="StaggerParams.AutoGrid"/>, which this turns on).
    /// </summary>
    public static StaggerFrom Target(object target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new(Origin.Target, target: target);
    }

    /// <summary>A point in the coordinates the targets are measured in (see <see cref="StaggerParams.AutoGrid"/>, which this turns on).</summary>
    public static StaggerFrom Point(double x, double y) => new(Origin.Point, position: [x, y]);

    /// <summary>
    /// Parses <c>First</c>, <c>Center</c>, <c>Last</c>, <c>Random</c>, a target index, or <c>"x,y"</c> for
    /// <see cref="At"/>. <see cref="Target"/> and <see cref="Point"/> have no text form.
    /// </summary>
    /// <exception cref="FormatException"><paramref name="text"/> is none of these.</exception>
    public static StaggerFrom Parse(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Equals(nameof(First), StringComparison.OrdinalIgnoreCase))
            return First;
        if (trimmed.Equals(nameof(Center), StringComparison.OrdinalIgnoreCase))
            return Center;
        if (trimmed.Equals(nameof(Last), StringComparison.OrdinalIgnoreCase))
            return Last;
        if (trimmed.Equals(nameof(Random), StringComparison.OrdinalIgnoreCase))
            return Random;
        if (int.TryParse(trimmed, CultureInfo.InvariantCulture, out var index))
            return index;

        var parts = trimmed.Split(',');
        if (parts.Length == 2
            && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
        {
            return At(x, y);
        }

        throw new FormatException($"\"{text}\" is not a stagger origin. Use First, Center, Last, Random, a target index or a normalized \"x,y\" position.");
    }

    /// <summary>The target at this index, which the stagger spreads outwards from.</summary>
    public static implicit operator StaggerFrom(int index) => new(Origin.Index, index);

    /// <summary>The last target <paramref name="marks"/> holds for, or the first when it holds for none.</summary>
    internal static StaggerFrom Marked(Func<object, bool> marks) => new(Origin.Marked, marks: marks);

    internal bool IsCenter => _origin == Origin.Center;

    internal bool IsLast => _origin == Origin.Last;

    internal bool IsRandom => _origin == Origin.Random;

    internal bool IsFirstOrIndex => _origin is Origin.First or Origin.Index;

    internal int? Index => _origin == Origin.Index ? _index : null;

    internal double[]? Position => _position;

    /// <summary>Whether the origin is a <see cref="Target"/> or a <see cref="Point"/>, which only measured targets have a distance to.</summary>
    internal bool IsPositional => _origin is Origin.Target or Origin.Point;

    internal object? OriginTarget => _target;

    /// <summary>The test of a <see cref="Marked"/> origin.</summary>
    internal Func<object, bool>? Marks => _marks;
}
