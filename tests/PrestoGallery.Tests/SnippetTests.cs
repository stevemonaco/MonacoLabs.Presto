using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

public sealed class SnippetTests
{
    [Fact]
    public void ASingleLineExpressionIsCapturedUnchanged()
    {
        var (value, code) = Snippet.Of(Math.Max(1, 2));

        Assert.Equal(2, value);
        Assert.Equal("Math.Max(1, 2)", code);
    }

    [Fact]
    public void AMultiLineExpressionHasItsContinuationLinesIndentedOneLevel()
    {
        var (value, code) = Snippet.Of(new[] { 1, 2 }
                    .Select(n => n * 10)
                        .Sum());

        Assert.Equal(30, value);
        Assert.Equal("new[] { 1, 2 }\n    .Select(n => n * 10)\n        .Sum()", code);
    }

    [Fact]
    public void CommentsAndBlankLinesArePreserved()
    {
        var (_, code) = Snippet.Of(string.Concat(
            "a", // first

            "b"));

        Assert.Equal("string.Concat(\n    \"a\", // first\n\n    \"b\")", code);
    }

    [Fact]
    public void ValuesOfASinglePropertyIsItsLineAtTheLeftEdge()
    {
        const string code = "Box.Animate(new()\n    {\n        [\"X\"] = 220,\n        Duration = 1400,\n        Loop = true,\n    })";

        Assert.Equal("[\"X\"] = 220,", Snippet.Values(code));
        Assert.Equal("[\"X\"] = 220,", Snippet.Values(code.Replace("\n", "\r\n")));
    }

    [Fact]
    public void ValuesKeepsEveryLineAboveDuration()
    {
        const string code = """
            Presto.Animate(Dots.Children, new()
                {
                    ["Y"] = -10,
                    Delay = new FunctionValue((t, i, n) => i * 80),
                    Duration = 1400,
                })
            """;

        Assert.Equal("[\"Y\"] = -10,\nDelay = new FunctionValue((t, i, n) => i * 80),", Snippet.Values(code));
    }

    [Fact]
    public void ValuesKeepsAMultiLineBrushWithItsRelativeIndentation()
    {
        const string code = """
            Card.Animate(new()
                {
                    ["Background"] = TweenValue.Of(new LinearGradientBrush
                    {
                        GradientStops =
                        {
                            new GradientStop(Colors.Red, 0),
                        },
                    }),
                    Duration = 1400,
                })
            """;
        const string values = """
            ["Background"] = TweenValue.Of(new LinearGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Colors.Red, 0),
                },
            }),
            """;

        Assert.Equal(values.ReplaceLineEndings("\n"), Snippet.Values(code));
    }

    [Fact]
    public void ValuesLeavesOutTheLinesBeforeTheAnimateCall()
    {
        const string code = """
            var arc = (ArcSegment)figure.Segments![0];
            arc.Animate(new()
            {
                ["Size"] = TweenValue.Of(new Size(100, 40)),
                Duration = 1400,
            });
            """;

        Assert.Equal("[\"Size\"] = TweenValue.Of(new Size(100, 40)),", Snippet.Values(code));
    }

    [Theory]
    [InlineData("Math.Max(1, 2)")]
    [InlineData("Box.Animate(new()\n    {\n        [\"X\"] = 220,\n    })")]
    public void ValuesThrowsForASnippetWithoutValuesAboveADuration(string code) =>
        Assert.Throws<ArgumentException>(() => Snippet.Values(code));
}
