using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Tests;

/// <summary>A row of lights behind a mode switch, whose amounts and values can have fewer slots than the strip they apply to.</summary>
internal sealed class Strip(double mode, params double[] slots)
{
    public double Mode { get; set; } = mode;
    public double[] Slots { get; set; } = slots;
}

internal sealed class StripTarget
{
    public Strip Lights { get; set; } = new(0, 0);
}

/// <summary>
/// Tweens a <see cref="Strip"/> as its mode, a discrete header, then one channel per slot. A strip with fewer slots repeats them to
/// fill a longer one, an amount leaves the base's mode alone, and an amount or value with more slots grows the base the same way.
/// Encodes into one reused strip, so writing costs nothing.
/// </summary>
internal sealed class StripCodec : IAdditiveValueCodec
{
    private Strip? _encoded;

    public bool TryDecode(object value, DecomposedValue into)
    {
        if (value is not Strip strip)
            return false;
        ValueParser.Decompose((double[])[strip.Mode, .. strip.Slots], into);
        return true;
    }

    public object Encode(double number, Tween tween)
    {
        var numbers = tween._numbers;
        if (_encoded == null || _encoded.Slots.Length != numbers.Length - 1)
            _encoded = new Strip(0, new double[numbers.Length - 1]);
        _encoded.Mode = numbers[0];
        Array.Copy(numbers, 1, _encoded.Slots, 0, _encoded.Slots.Length);
        return _encoded;
    }

    public bool TryParse(string text, DecomposedValue into) => false;

    public void Reconcile(DecomposedValue from, DecomposedValue to)
    {
        if (from.Numbers == null || to.Numbers == null)
            return;
        Repeat(from, to.Numbers.Length);
        Repeat(to, from.Numbers.Length);
    }

    public void Reshape(DecomposedValue baseValue, DecomposedValue value, bool amount)
    {
        Repeat(baseValue, value.Numbers?.Length ?? 0);
        if (value.Numbers == null)
            value.Numbers = new double[baseValue.Numbers!.Length];
        else
            Repeat(value, baseValue.Numbers!.Length);
        if (amount)
            value.Numbers[0] = 0;
    }

    private static void Repeat(DecomposedValue value, int length)
    {
        var numbers = value.Numbers!;
        if (numbers.Length >= length)
            return;
        var repeated = new double[length];
        repeated[0] = numbers[0];
        for (var i = 1; i < length; i++)
            repeated[i] = numbers[1 + ((i - 1) % (numbers.Length - 1))];
        ValueParser.Decompose(repeated, value);
    }
}
