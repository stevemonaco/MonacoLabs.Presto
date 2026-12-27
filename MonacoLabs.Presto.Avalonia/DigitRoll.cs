using System.Globalization;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto;

/// <summary>
/// A number that rolls like an odometer for content that draws its own text: <see cref="Recipes.RollDigits(DigitRoll, double, double?, double?, EaseValue?)"/>
/// plays it, and the drawing code reads <see cref="Columns"/> and redraws on <see cref="Changed"/>.
/// </summary>
/// <remarks>A column whose <see cref="DigitColumn.Entering"/> is null is gone once the roll ends. UI thread only.</remarks>
public sealed class DigitRoll
{
    private readonly string? _format;
    private DigitColumn[] _columns;
    private bool _changed;

    /// <summary>Creates a roll at rest on <paramref name="value"/>, formatted with <paramref name="format"/> (default <c>"N0"</c>) in the current culture.</summary>
    public DigitRoll(double value = 0, string? format = null)
    {
        _format = format;
        Value = value;
        _columns = AtRest(Text);
    }

    /// <summary>The number shown, or the one being rolled to.</summary>
    public double Value { get; private set; }

    /// <summary><see cref="Value"/> formatted.</summary>
    public string Text => Format(Value, _format);

    /// <summary>The columns from left to right, one per character once the roll ends.</summary>
    public IReadOnlyList<DigitColumn> Columns => _columns;

    /// <summary>Raised at most once per frame, when <see cref="Columns"/> changed.</summary>
    public event Action<DigitRoll>? Changed;

    internal Animation? Running { get; private set; }

    internal static string Format(double value, string? format) => value.ToString(format ?? "N0", CultureInfo.CurrentCulture);

    /// <summary>The characters of both texts lined up on the right, one column per character of the longer one.</summary>
    internal static (char? Leaving, char? Entering)[] Pair(string from, string to)
    {
        var columns = new (char?, char?)[Math.Max(from.Length, to.Length)];
        for (var c = 0; c < columns.Length; c++)
        {
            var (o, n) = (c - (columns.Length - from.Length), c - (columns.Length - to.Length));
            columns[c] = (o >= 0 ? from[o] : null, n >= 0 ? to[n] : null);
        }
        return columns;
    }

    /// <summary>The cells to animate towards <paramref name="value"/>, one per column that changes, the rightmost first.</summary>
    internal List<Cell> RollTo(double value)
    {
        var direction = value >= Value ? 1 : -1;
        var pairs = Pair(Text, Format(value, _format));
        Value = value;
        _columns = new DigitColumn[pairs.Length];
        var cells = new List<Cell>();
        for (var c = pairs.Length - 1; c >= 0; c--)
        {
            var (leaving, entering) = pairs[c];
            _columns[c] = new DigitColumn(leaving, entering, leaving == entering ? 1 : 0, direction);
            if (leaving != entering)
                cells.Add(new Cell(this, c));
        }
        _changed = true;
        return cells;
    }

    internal void Track(Animation roll) => Running = roll;

    /// <summary>Comes to rest on <paramref name="value"/>, unless the roll that moved <paramref name="columns"/> already did or gave way to another.</summary>
    internal void Settle(IReadOnlyList<DigitColumn> columns, double value)
    {
        if (columns != _columns)
            return;
        Running = null;
        Value = value;
        _columns = AtRest(Text);
        _changed = true;
        Raise();
    }

    internal void Raise()
    {
        if (!_changed)
            return;
        _changed = false;
        Changed?.Invoke(this);
    }

    private static DigitColumn[] AtRest(string text) => [.. text.Select(c => new DigitColumn(c, c, 1, 1))];

    /// <summary>The animated progress of one column.</summary>
    internal sealed class Cell(DigitRoll roll, int index) : IMemberTarget
    {
        private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
        {
            [nameof(Progress)] = ObjectTargetAdapter.MemberAccessor.Of<Cell, double>(cell => cell.Progress, (cell, value) => cell.Progress = value),
        };

        private readonly DigitColumn[] _columns = roll._columns;

        public double Progress
        {
            get => _columns[index].Progress;
            set
            {
                var column = _columns[index];
                if (column.Progress == value)
                    return;
                _columns[index] = new DigitColumn(column.Leaving, column.Entering, value, column.Direction);
                roll._changed = true;
            }
        }

        IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;
    }
}
