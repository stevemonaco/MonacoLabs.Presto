using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace PrestoGallery.Showcase;

/// <summary>Pairs a value with the source text that produced it, so a page prints exactly the code it ran.</summary>
public static partial class Snippet
{
    /// <summary>
    /// Returns <paramref name="value"/> with its source expression, continuation lines re-indented one level under
    /// the first while keeping their relative indentation.
    /// </summary>
    public static (T Value, string Code) Of<T>(T value, [CallerArgumentExpression(nameof(value))] string code = "")
    {
        var lines = code.ReplaceLineEndings("\n").Split('\n');
        var indent = lines.Skip(1)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.Length - line.TrimStart().Length)
            .DefaultIfEmpty(0)
            .Min();
        for (var i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
                lines[i] = "";
            else
                lines[i] = "    " + lines[i][indent..];
        }
        return (value, string.Join('\n', lines));
    }

    /// <summary>
    /// Returns the lines of a printed <c>Animate</c> call between the opening brace of its parameters and their
    /// <c>Duration</c>, moved to the left edge: the values that set the call apart.
    /// </summary>
    public static string Values(string code)
    {
        var match = ValuesPattern().Match(code.ReplaceLineEndings("\n"));
        if (!match.Success)
            throw new ArgumentException($"No Animate call with values above its Duration in: {code}", nameof(code));
        return match.Groups["values"].Value.Replace("\n" + match.Groups["indent"].Value, "\n");
    }

    /// <summary>Prints a whole call in <paramref name="full"/> and only its <see cref="Values"/> in <paramref name="values"/>.</summary>
    public static void Print(CodePanel full, CodePanel values, string code)
    {
        full.Code = code;
        values.Code = Values(code);
    }

    // Duration has to share the first value's indent, so one nested inside a value does not end the block.
    [GeneratedRegex(@"\bAnimate\([^\n]*\n *\{\n(?<indent> *)(?<values>\S.*?)\n\k<indent>Duration\b", RegexOptions.Singleline)]
    private static partial Regex ValuesPattern();
}
