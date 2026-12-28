using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Values;

/// <summary>
/// Decomposes raw tween values (numbers, unit strings, relative <c>+=</c>/<c>-=</c>/<c>*=</c> values, colors and complex
/// strings) into a <see cref="DecomposedValue"/>.
/// </summary>
internal static partial class ValueParser
{
    [GeneratedRegex(@"^([-+]?\d*\.?\d+(?:e[-+]?\d+)?)([a-z]+|%)$", RegexOptions.ECMAScript | RegexOptions.IgnoreCase)]
    private static partial Regex UnitsExec();

    // Only a single exponent digit is matched, so "1e10" splits into "1e1" and "0".
    [GeneratedRegex(@"[-+]?\d*\.?\d+(?:e[-+]?\d+)?", RegexOptions.ECMAScript | RegexOptions.IgnoreCase)]
    private static partial Regex DigitWithExponent();

    /// <summary>
    /// Resets <paramref name="into"/> and fills it from <paramref name="raw"/>: null, empty, 0 and false are the number 0;
    /// numeric primitives are numbers; a <see cref="PrestoColor"/> is a color; a <c>double[]</c> is a space-separated complex
    /// value; strings are parsed as units, relative values, colors or complex values. Any other type falls back to <paramref name="codec"/>, and throws
    /// <see cref="NotSupportedException"/> when there is none. A <see cref="DiscreteCodec"/> takes every non-null value.
    /// </summary>
    public static void Decompose(object? raw, DecomposedValue into, IValueCodec? codec = null)
    {
        into.Reset();
        if (codec is DiscreteCodec && raw != null)
        {
            codec.TryDecode(raw, into);
            return;
        }
        switch (raw)
        {
            case null:
                return;
            case string s:
                if (codec is IReconcilingValueCodec reconciling && IndexOfRelativeOperator(s) != 0 && reconciling.TryParse(s, into))
                    return;
                DecomposeString(s, into);
                return;
            case double or float or int or long or short or byte or decimal or bool:
                var n = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
                into.Number = double.IsNaN(n) ? 0 : n;
                return;
            case PrestoColor color:
                into.Kind = ValueKind.Color;
                into.Numbers = color.ToChannels();
                return;
            case double[] numbers:
                into.Kind = ValueKind.Complex;
                into.Numbers = Helpers.CloneNumbers(numbers);
                into.Strings = new string[numbers.Length + 1];
                for (var i = 0; i <= numbers.Length; i++)
                    into.Strings[i] = i == 0 || i == numbers.Length ? "" : " ";
                return;
            default:
                if (codec != null && codec.TryDecode(raw, into))
                    return;
                throw new NotSupportedException($"Cannot decompose a value of type {raw.GetType()}.");
        }
    }

    /// <summary>Copies a tween's end value into <paramref name="into"/>.</summary>
    public static void DecomposeTween(Tween tween, DecomposedValue into)
    {
        into.Kind = tween._valueType;
        into.Number = tween._toNumber;
        into.Unit = tween._unit;
        into.Operator = '\0';
        into.Numbers = Helpers.CloneNumbers(tween._toNumbers);
        into.Strings = (string[])tween._strings.Clone();
        into.Discrete = tween._toObject;
    }

    private static void DecomposeString(string str, DecomposedValue into)
    {
        var num = JsNumber.ToNumber(str);
        if (!double.IsNaN(num))
        {
            into.Number = num;
            return;
        }
        if (str.Length > 1 && str[1] == '=' && str[0] is '+' or '-' or '*')
        {
            into.Operator = str[0];
            str = str[2..];
        }
        if (!str.Contains(' ') && TryParseUnit(str, out var number, out var unit))
        {
            into.Kind = ValueKind.Unit;
            into.Number = number;
            into.Unit = unit;
        }
        else if (into.Operator != '\0')
        {
            into.Number = JsNumber.ToNumber(str);
        }
        else if (IsColor(str))
        {
            into.Kind = ValueKind.Color;
            into.Numbers = PrestoColor.Parse(str).ToChannels();
        }
        else
        {
            var matches = DigitWithExponent().Matches(str);
            var numbers = new double[matches.Count];
            for (var i = 0; i < numbers.Length; i++)
                numbers[i] = JsNumber.ToNumber(matches[i].ValueSpan);
            into.Kind = ValueKind.Complex;
            into.Numbers = numbers;
            into.Strings = DigitWithExponent().Split(str);
        }
    }

    /// <summary>Parses a number immediately followed by letters or <c>%</c>.</summary>
    public static bool TryParseUnit(string s, out double number, [NotNullWhen(true)] out string? unit)
    {
        var m = UnitsExec().Match(s);
        if (!m.Success)
        {
            number = 0;
            unit = null;
            return false;
        }
        number = JsNumber.ToNumber(m.Groups[1].ValueSpan);
        unit = m.Groups[2].Value;
        return true;
    }

    /// <summary>The index of the first <c>*=</c>, <c>+=</c> or <c>-=</c>, or -1.</summary>
    public static int IndexOfRelativeOperator(string text)
    {
        for (var i = 0; i < text.Length - 1; i++)
        {
            if (text[i + 1] == '=' && text[i] is '*' or '+' or '-')
                return i;
        }
        return -1;
    }

    /// <summary>Applies a relative value's <paramref name="op"/> (<c>'+'</c>, <c>'-'</c> or anything else for multiply) to the value it is relative to.</summary>
    public static double GetRelativeValue(double x, double y, char op) =>
        op == '-' ? x - y :
        op == '+' ? x + y :
        x * y;

    /// <summary>Whether <paramref name="s"/>, ignoring whitespace around it, is a hex color or an <c>rgb</c>/<c>rgba</c>/<c>hsl</c>/<c>hsla</c> call not followed by more text.</summary>
    public static bool IsColor(string s)
    {
        var color = s.AsSpan().Trim();
        return PrestoColor.IsHex(color) ||
               ((color.StartsWith("rgb(", StringComparison.OrdinalIgnoreCase) ||
                 color.StartsWith("rgba(", StringComparison.OrdinalIgnoreCase) ||
                 color.StartsWith("hsl(", StringComparison.OrdinalIgnoreCase) ||
                 color.StartsWith("hsla(", StringComparison.OrdinalIgnoreCase)) &&
                color.IndexOf(')') == color.Length - 1);
    }
}
