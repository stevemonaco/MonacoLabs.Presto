namespace MonacoLabs.Presto.Controls;

/// <summary>A control that draws a line itself, which the <c>Draw</c> shorthand animates as it does a shape's stroke.</summary>
internal interface IDrawnLine
{
    /// <summary>The slice <c>Draw</c> last applied, as fractions of the line, or null for a line never drawn, which shows whole.</summary>
    (double Start, double End)? Drawn { get; set; }
}
