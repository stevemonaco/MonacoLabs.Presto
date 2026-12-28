using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Tests;

/// <summary>Port of anime.js tests/suites/colors.test.js at parser level and through the tweens <c>animate</c> builds from the same table.</summary>
public sealed class ColorsTests : EngineTestBase
{
    public static TheoryData<string, string, double[], double[]> FromToPairs()
    {
        string[][] fromInputs = [["#f99", "#ff9999", "rgb(255, 153, 153)", "hsl(0, 100%, 80%)"], ["#f999", "#ff999999", "rgba(255, 153, 153, .6)", "hsla(0, 100%, 80%, .6)"]];
        double[][] fromOutputs = [[255, 153, 153, 1], [255, 153, 153, .6]];
        string[][] toInputs = [["#0FF", "#00FFFF", "rgb(0, 255, 255)", "hsl(180, 100%, 50%)"], ["#0FFC", "#00FFFFCC", "rgba(0, 255, 255, .8)", "hsla(180, 100%, 50%, .8)"]];
        double[][] toOutputs = [[0, 255, 255, 1], [0, 255, 255, .8]];

        var pairs = new TheoryData<string, string, double[], double[]>();
        for (var fromType = 0; fromType < fromInputs.Length; fromType++)
        {
            for (var toType = 0; toType < toInputs.Length; toType++)
            {
                foreach (var from in fromInputs[fromType])
                {
                    foreach (var to in toInputs[toType])
                        pairs.Add(from, to, fromOutputs[fromType], toOutputs[toType]);
                }
            }
        }
        return pairs;
    }

    [Theory]
    [MemberData(nameof(FromToPairs))]
    public void ConvertsFromToColorPairs(string from, string to, double[] expectedFrom, double[] expectedTo)
    {
        var target = new Dictionary<string, object?>();
        var animation = Presto.Animate(target, new() { ["Color"] = TweenValue.FromTo(from, to), Autoplay = false });

        var tween = TestHelpers.GetTweenAtIndex(animation, 0)!;
        Assert.Equal(expectedFrom, tween._fromNumbers);
        Assert.Equal(ValueKind.Color, tween._valueType);
        Assert.Equal(expectedTo, tween._toNumbers);

        Assert.Equal(PrestoColor.FromChannels(expectedFrom).ToString(), target["Color"]);
        animation.Seek(animation.Duration);
        Assert.Equal(PrestoColor.FromChannels(expectedTo).ToString(), target["Color"]);
    }

    [Theory]
    [InlineData("#FF4B4B", 255, 75, 75, 1)]
    [InlineData("rgb(255, 168, 40)", 255, 168, 40, 1)]
    [InlineData("hsl(44, 100%, 59%)", 255, 199, 46, 1)]
    [InlineData("#FF4B4B33", 255, 75, 75, .2)]
    [InlineData("rgba(255, 168, 40, .2)", 255, 168, 40, .2)]
    [InlineData("hsla(44, 100%, 59%, .2)", 255, 199, 46, .2)]
    public void AnimatesATypedColorMemberToTheParsedChannels(string to, double r, double g, double b, double a)
    {
        var target = new ColorTarget();
        var animation = Presto.Animate(target, new() { ["Background"] = to, Autoplay = false });

        var tween = TestHelpers.GetTweenAtIndex(animation, 0)!;
        Assert.Equal(ValueKind.Color, tween._valueType);
        Assert.Equal([r, g, b, a], tween._toNumbers);

        animation.Seek(animation.Duration);
        Assert.Equal(new PrestoColor(r, g, b, a), target.Background);
    }

    [Fact]
    public void AnImplicitColorKeepsItsFractionalChannels()
    {
        var mixed = PrestoColor.Mix(new(255, 0, 0), new(0, 0, 255), .3);
        var target = new ColorTarget { Background = new(255, 255, 255) };
        var animation = Presto.Animate(target, new() { ["Background"] = mixed, Autoplay = false });

        animation.Seek(animation.Duration);

        Assert.NotEqual(Math.Round(mixed.R), mixed.R, 3);
        Assert.Equal(mixed.R, target.Background.R, 9);
        Assert.Equal(mixed.G, target.Background.G, 9);
        Assert.Equal(mixed.B, target.Background.B, 9);
    }

    [Fact]
    public void BoxShadowShouldNotBeParsedAsColorValue()
    {
        const string shadow = "rgb(255, 0, 0) 0px 0px 6px 0px";
        Assert.False(ValueParser.IsColor(shadow));
        var value = new DecomposedValue();
        ValueParser.Decompose(shadow, value);
        Assert.Equal(ValueKind.Complex, value.Kind);
    }

    [Fact]
    public void UnknownStringsFailToParse()
    {
        Assert.False(PrestoColor.TryParse("red", out _));
        Assert.Throws<FormatException>(() => PrestoColor.Parse("red"));
    }

    [Theory]
    [InlineData("rgb(255, 0, 0) ")]
    [InlineData(" rgba(255, 0, 0, 1)\n")]
    [InlineData("\t#f00 ")]
    [InlineData("hsl(0, 100%, 50%)  ")]
    public void WhitespaceAroundAColorStringIsIgnored(string padded)
    {
        Assert.Equal(new PrestoColor(255, 0, 0), PrestoColor.Parse(padded));

        var value = new DecomposedValue();
        ValueParser.Decompose(padded, value);
        Assert.Equal(ValueKind.Color, value.Kind);
        Assert.Equal(new double[] { 255, 0, 0, 1 }, value.Numbers);
    }

    [Fact]
    public void TweeningToAnUnparsableColorThrows() =>
        Assert.Throws<FormatException>(() => Presto.Animate(new Dictionary<string, object?>(), new() { ["Color"] = "rgb(red, 0, 0)", Autoplay = false }));

    [Theory]
    [InlineData("rgb(255.5, 0, 0)", 255.5, 0, 0, 1)]
    [InlineData("rgb(100%, 50%, 0%)", 255, 127.5, 0, 1)]
    [InlineData("rgba(10.5, 20, 30, 50%)", 10.5, 20, 30, .5)]
    [InlineData("rgba(10,20,30,8.87e-5)", 10, 20, 30, 8.87e-5)]
    [InlineData("rgba(10,20,30,-4.2e-7)", 10, 20, 30, -4.2e-7)]
    [InlineData("rgba(-10,20,-3.5,1)", -10, 20, -3.5, 1)]
    public void ParsesDecimalAndPercentageRgbChannels(string s, double r, double g, double b, double a) =>
        Assert.Equal(new PrestoColor(r, g, b, a), PrestoColor.Parse(s));

    [Fact]
    public void AFadeInterruptedAlmostTransparentCanBeAnimatedFrom()
    {
        var target = new Dictionary<string, object?> { ["Fill"] = "rgba(10,20,30,1)" };
        Presto.Animate(target, new() { ["Fill"] = "rgba(10,20,30,0)", Duration = 100_000, Ease = "linear", Autoplay = false }).Seek(99_995);
        Assert.StartsWith("rgba(10,20,30,0.0000", (string)target["Fill"]!);

        Presto.Animate(target, new() { ["Fill"] = "rgba(10,20,30,1)", Duration = 100, Autoplay = false }).Seek(100);

        Assert.Equal("rgba(10,20,30,1)", target["Fill"]);
    }

    [Fact]
    public void AColorAnAdditiveSumTookBelowBlackCanBeAnimatedFrom()
    {
        var target = new Dictionary<string, object?> { ["Fill"] = "rgba(100,100,100,1)" };
        var shade = Presto.Animate(target, new() { ["Fill"] = new PrestoColor(-150, 0, 0, 0), Duration = 100, Composition = Composition.Offset, Autoplay = false });
        shade.Complete();
        Assert.Equal("rgba(-50,100,100,1)", target["Fill"]);

        Presto.Animate(target, new() { ["Fill"] = "rgba(0,0,0,1)", Duration = 100, Autoplay = false }).Seek(100);

        Assert.Equal("rgba(0,0,0,1)", target["Fill"]);
    }

    [Fact]
    public void AchromaticHslScalesToByteChannels() =>
        Assert.Equal(new PrestoColor(128, 128, 128, 1), PrestoColor.Parse("hsl(0, 0%, 50%)"));

    [Fact]
    public void ToStringWritesCompactRgba()
    {
        Assert.Equal("rgba(255,153,153,0.6)", new PrestoColor(255, 153, 153, .6).ToString());
        Assert.Equal("rgba(0,255,255,1)", new PrestoColor(0, 255, 255).ToString());
    }

    [Fact]
    public void FormatRgbaRoundsColorChannelsOnly() =>
        Assert.Equal("rgba(255,0,100,0.5)", PrestoColor.FormatRgba([254.6, 0.4, 100, .5]));

    [Theory]
    [InlineData(8.87e-5, "0.0000887")]
    [InlineData(-4.2e-7, "-0.00000042")]
    [InlineData(1.9251267247000214e-13, "0.000000000000192512672470002")]
    [InlineData(0, "0")]
    [InlineData(.0001, "0.0001")]
    [InlineData(double.NaN, "NaN")]
    public void FormatRgbaWritesAlphaWithoutAnExponent(double alpha, string expected) =>
        Assert.Equal($"rgba(1,2,3,{expected})", PrestoColor.FormatRgba([1, 2, 3, alpha]));

    [Fact]
    public void TheModifierAppliesToEveryChannelAlphaIncluded()
    {
        var plain = new ColorTarget();
        var modified = new ColorTarget();
        var fade = TweenValue.FromTo("rgba(10, 20, 30, .2)", "rgba(110, 120, 130, .6)");
        var plainAnimation = Presto.Animate(plain, new() { ["Background"] = fade, Duration = 100, Ease = "linear", Autoplay = false });
        var modifiedAnimation = Presto.Animate(modified, new() { ["Background"] = fade, Duration = 100, Ease = "linear", Modifier = v => -v, Autoplay = false });

        plainAnimation.Seek(50);
        modifiedAnimation.Seek(50);

        Assert.Equal(-plain.Background.R, modified.Background.R, 9);
        Assert.Equal(-plain.Background.G, modified.Background.G, 9);
        Assert.Equal(-plain.Background.B, modified.Background.B, 9);
        Assert.Equal(-plain.Background.A, modified.Background.A, 9);
        Assert.Equal(.4, plain.Background.A, 9);
    }

    [Fact]
    public void ChannelsRoundTrip()
    {
        var color = new PrestoColor(1, 2, 3, .5);
        Assert.Equal(new double[] { 1, 2, 3, .5 }, color.ToChannels());
        Assert.Equal(color, PrestoColor.FromChannels(color.ToChannels()));
    }

    [Fact]
    public void ColorParsingRejectsMalformedHslAndWrapsLargeHues()
    {
        foreach (var malformed in new[] { "hsl(1a2, 50%, 50%)", "hsla(1a2, 50%, 50%, 0.5)", "rgb(1, 2, 3) extra", "hsl(0, 100%, 50%) extra" })
        {
            Assert.False(PrestoColor.TryParse(malformed, out _));
            Assert.Throws<FormatException>(() => PrestoColor.Parse(malformed));
        }

        Assert.Equal(new PrestoColor(255, 0, 0, 1), PrestoColor.Parse("hsl(720, 100%, 50%)"));
        Assert.Equal(new PrestoColor(255, 0, 0, 1), PrestoColor.Parse("hsl(-720, 100%, 50%)"));
        Assert.Equal(new PrestoColor(0, 0, 255, 1), PrestoColor.Parse("hsl(-120, 100%, 50%)"));
        Assert.Equal(new PrestoColor(0, 255, 255, 1), PrestoColor.Parse("hsl(540, 100%, 50%)"));
        Assert.Equal(new PrestoColor(0, 255, 0, 1), PrestoColor.Parse("hsl(480, 100%, 50%)"));

        Assert.Equal(new PrestoColor(255, 0, 0, 1), PrestoColor.Parse("RGB(255, 0, 0)"));
        Assert.Equal(new PrestoColor(0, 255, 255, 1), PrestoColor.Parse("HSL(180, 100%, 50%)"));
    }
}
