using System.Text;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto;

/// <summary>
/// One (target, property) interpolation: the from/to numbers and channels, the ease, the timings relative to its animation
/// and the composition links to the sibling tweens animating the same property.
/// </summary>
public sealed class Tween
{
    internal static readonly Func<double, double> Identity = static v => v;
    private static int s_tweenId;

    private object? _chainedValue;
    private bool _isHeld;
    private double _heldNumber;
    private double[] _heldNumbers = [];
    internal Func<TweenValue>? _toFunc;
    internal Func<TweenValue>? _fromFunc;
    internal Ease _ease = Eases.None;
    // Set only while channels carry their own momentum, each from its own velocity.
    internal Ease[]? _channelEases;
    // Set only on a tween that kept the speed of the one it replaced: what it eases with once a refresh gives it other ends.
    internal Ease? _restEase;
    // Unused arrays share Array.Empty; color and complex tweens get fresh ones because rendering mutates _numbers in place.
    internal double[] _fromNumbers = [];
    internal double[] _toNumbers = [];
    internal string[] _strings = [];
    internal double _fromNumber;
    internal double _toNumber;
    internal double[] _numbers = [];
    internal double _number;
    // An additive tween's own from and to, which composing turns into a delta; restored when it leaves its list so it can recompose.
    internal double _ownFromNumber;
    internal double _ownToNumber;
    internal double[]? _ownFromNumbers;
    internal double[]? _ownToNumbers;
    // The amount an offset left in the base of its group's lookup tween, taken back out if it composes into that group again.
    internal double _leftNumber;
    internal double[] _leftNumbers = [];
    internal Tween? _leftIn;
    internal string? _unit;
    internal Func<double, double> _modifier = Identity;
    internal Func<double, string>? _textModifier;
    internal double _currentTime;
    internal double _startTime;
    internal double _delay;
    internal double _updateDuration;
    internal double _changeDuration;
    internal double _absoluteStartTime;
    internal double _absoluteUpdateStartTime;
    internal double _absoluteEndTime;
    internal bool _hasFromValue;
    internal ValueKind _valueType;
    internal Composition _composition;
    internal bool _isOverlapped;
    internal bool _isOverridden;
    internal object? _inlineValue;
    internal bool _hasInlineValue;
    // Under ImmediateRender false: no write until the playhead reaches the property, again after every Reset.
    internal bool _awaitsStart;
    // Set until the property is first reached, so there is nothing to revert.
    internal bool _untouched;
    // Set only on a waiting root animation's tween until its property is first reached, when its ends resolve again from these.
    internal bool _resolvesAtStart;
    internal TweenValue? _rawFrom;
    internal TweenValue? _rawTo;
    // Set only on a discrete tween, whose channel runs 0 to 1 and picks one of these whole.
    internal DiscreteRule? _discrete;
    internal object? _fromObject;
    internal object? _toObject;
    internal Tween? _prevRep;
    internal Tween? _nextRep;
    internal Tween? _prevAdd;
    internal Tween? _nextAdd;
    internal Tween? _prev;
    internal Tween? _next;

    internal Tween(Timer parent, string property, object target, IPropertyAccessor accessor)
    {
        Id = Interlocked.Increment(ref s_tweenId);
        Parent = parent;
        Property = property;
        Target = target;
        Accessor = accessor;
    }

    /// <summary>A tween outside any animation, which only carries channels for a <see cref="MotionObjectValue"/> to encode.</summary>
    internal Tween()
    {
        Parent = null!;
        Property = "";
        Target = null!;
        Accessor = null!;
    }

    /// <summary>Process-wide sequence number, assigned in creation order.</summary>
    public int Id { get; }

    /// <summary>The animation this tween belongs to.</summary>
    public Timer Parent { get; }

    /// <summary>The name of the property being animated.</summary>
    public string Property { get; }

    /// <summary>The object whose property is being animated.</summary>
    public object Target { get; internal set; }

    /// <summary>The accessor that reads and writes <see cref="Property"/> on <see cref="Target"/>.</summary>
    public IPropertyAccessor Accessor { get; internal set; }

    /// <summary>Wait before the change starts, already included in <see cref="StartTime"/>.</summary>
    public double Delay => _delay;

    /// <summary>When the change starts, relative to the start of the parent's iteration.</summary>
    public double StartTime => _startTime;

    /// <summary>How long the change lasts.</summary>
    public double Duration => _updateDuration;

    /// <summary>When the change starts in engine time, the axis composition compares tweens on.</summary>
    public double AbsoluteStart => _absoluteStartTime;

    /// <summary>When the change ends in engine time.</summary>
    public double AbsoluteEnd => _absoluteEndTime;

    /// <summary>The ease applied to this tween's progress.</summary>
    public Ease Ease => _ease;

    /// <summary>How this tween composes with the other tweens on the same property.</summary>
    public Composition Composition => _composition;

    /// <summary>True once a newer tween on the same property has taken over completely, so this one no longer renders.</summary>
    public bool IsOverridden => _isOverridden;

    /// <summary>True once a newer tween on the same property starts before this one ends, cutting it short.</summary>
    public bool IsOverlapped => _isOverlapped;

    /// <summary>Whether the tween belongs in its sibling lists; one of a root animation joins them only once its property starts.</summary>
    internal bool IsComposed => _composition != Composition.Overlap && !(_awaitsStart && Parent.Parent == null);

    /// <summary>What kind of value is interpolated, which decides how it is recomposed.</summary>
    public ValueKind ValueKind => _valueType;

    /// <summary>The unit suffix of a <see cref="ValueKind.Unit"/> value, such as <c>"px"</c>.</summary>
    public string? Unit => _unit;

    /// <summary>The value the tween starts from. Allocates; meant for tools.</summary>
    public TweenSnapshot GetFrom() => Snapshot(_fromNumber, _fromNumbers);

    /// <summary>The value the tween ends at. Allocates; meant for tools.</summary>
    public TweenSnapshot GetTo() => Snapshot(_toNumber, _toNumbers);

    /// <summary>The value the tween last rendered. Allocates; meant for tools.</summary>
    public TweenSnapshot GetCurrent() => Snapshot(_number, _numbers);

    private TweenSnapshot Snapshot(double number, double[] numbers)
    {
        var current = _numbers;
        _numbers = numbers;
        try
        {
            return new(number, [.. numbers], ComposeString(number));
        }
        finally
        {
            _numbers = current;
        }
    }

    /// <summary>Lerps every channel of a complex value into <c>_numbers</c>, the numeric half of upstream <c>composeComplexValue</c>.</summary>
    internal void ComposeComplexNumbers(double progress, double time, int precision)
    {
        var channelEases = _channelEases;
        for (var i = 0; i < _toNumbers.Length; i++)
        {
            var channelProgress = channelEases == null ? progress : channelEases[i](time);
            _numbers[i] = _modifier(Helpers.Round(Helpers.Lerp(_fromNumbers[i], _toNumbers[i], channelProgress), precision));
        }
    }

    /// <summary>Joins <c>_strings</c> around the current <c>_numbers</c>, as upstream <c>composeComplexValue</c> does once it has lerped them.</summary>
    internal string ComposeComplexString()
    {
        var composed = new StringBuilder(_strings[0]);
        for (var i = 0; i < _numbers.Length; i++)
        {
            composed.Append(JsNumber.FormatPlain(_numbers[i]));
            composed.Append(_strings[i + 1]);
        }
        return composed.ToString();
    }

    /// <summary>Builds the value a target receives for the current <c>_number</c>/<c>_numbers</c>: a plain number only when the tween is numeric and has no text modifier.</summary>
    internal object ComposeValue(double number) =>
        _discrete != null ? DiscreteCodec.Pick(number, this)! :
        _valueType == ValueKind.Number && _textModifier == null ? number : ComposeString(number);

    /// <summary>The always-string form of <see cref="ComposeValue"/>, for targets whose property is typed as a string.</summary>
    internal string ComposeString(double number) => _textModifier != null ? _textModifier(number) : _valueType switch
    {
        ValueKind.Unit => JsNumber.Format(number) + _unit,
        ValueKind.Color => PrestoColor.FormatRgba(_numbers),
        ValueKind.Complex => ComposeComplexString(),
        _ => JsNumber.Format(number),
    };

    /// <summary>
    /// The value a later tween of the property continues from: the end value as built, then what the last internal render
    /// left. Composed on read, since adding a timeline child renders every earlier one internally and almost none are read.
    /// </summary>
    internal object? ChainedValue
    {
        get
        {
            SettleChainedValue();
            return _chainedValue;
        }
        set
        {
            _chainedValue = value;
            _isHeld = false;
        }
    }

    internal void HoldChainedValue(double number)
    {
        // A text modifier is user code that may keep state, and an additive tween's kind and strings can be reshaped before the read.
        if (_discrete != null || _textModifier != null || _composition is Composition.Additive or Composition.Offset)
        {
            ChainedValue = ComposeValue(number);
            return;
        }
        if (_heldNumbers.Length != _numbers.Length)
            _heldNumbers = new double[_numbers.Length];
        _numbers.CopyTo(_heldNumbers, 0);
        _heldNumber = number;
        _isHeld = true;
    }

    /// <summary>Composes a held value, which has to happen before the tween's kind, unit or strings change.</summary>
    internal void SettleChainedValue()
    {
        if (!_isHeld)
            return;
        var current = _numbers;
        _numbers = _heldNumbers;
        ChainedValue = ComposeValue(_heldNumber);
        _numbers = current;
    }

    internal Tween Clone()
    {
        var clone = (Tween)MemberwiseClone();
        clone._heldNumbers = [.. _heldNumbers];
        return clone;
    }
}
