using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// A decorator around any layout whose <see cref="Glass"/> panels flow into one shape where they come close and part again as they move
/// away. It draws their glass itself, beneath the whole layout.
/// </summary>
/// <remarks>
/// A panel belongs to the nearest group around it. The first eight merge; the rest, and a panel with a <see cref="Glass.ShaderEffect"/>,
/// draw alone. The glass is cut off at the group's bounds, which <c>Padding</c> widens, and what the layout paints lies over it.
/// </remarks>
public sealed partial class GlassGroup : Decorator
{
    private readonly Control _marker = Glass.CreateMarker();
    private readonly List<(Glass Glass, ConnectorEnd End)> _panels = [];

    static GlassGroup() => AffectsRender<GlassGroup>(MergeDistanceProperty);

    /// <summary>Creates a group.</summary>
    public GlassGroup() => VisualChildren.Add(_marker);

    /// <summary>The gap between two panels, in DIPs, below which they begin to bulge toward each other; 32 by default. They touch at half of it, and at 0 they never flow.</summary>
    [GeneratedStyledProperty(DefaultValue = 32d, ValidateMethodName = nameof(IsFinite), CoerceMethodName = nameof(NotNegative))]
    public partial double MergeDistance { get; set; }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var panels = new List<GlassPanel>();
        var (frost, weight) = (0d, 0d);
        foreach (var (glass, end) in _panels.Take(GlassProgram.MaxPanels))
        {
            var shape = new RoundedRect(new Rect(glass.Bounds.Size), glass.CornerRadius);
            if (end.Place() is not { } place)
                continue;
            var opacity = Math.Min(end.Opacity(), 1);
            // Its share of the group's frost, so a panel that fades or shrinks away lets go of that by degrees too.
            var area = Math.Abs(place.GetDeterminant());
            var share = shape.Rect.Width * shape.Rect.Height * area * opacity;
            if (!double.IsFinite(share) || share <= 0)
                continue;
            panels.Add(new(glass, shape, place, opacity));
            frost += glass.Frost * Math.Sqrt(area) * share;
            weight += share;
        }
        if (panels.Count == 0)
            return;
        var uniforms = GlassProgram.UniformsOf(panels, Bounds.Size, MergeDistance, TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        context.Custom(new GlassGroupDrawOperation(new Rect(Bounds.Size), GlassProgram.GroupOf(panels), uniforms, frost / weight,
            [.. panels.Select(panel => (panel.Shape, panel.Place, panel.Opacity, panel.Glass.Frost, panel.Glass.Tint))]));
    }

    internal void Add(Glass glass)
    {
        _panels.Add((glass, new ConnectorEnd(glass, this)));
        InvalidateVisual();
    }

    internal void Remove(Glass glass)
    {
        var index = IndexOf(glass);
        _panels[index].End.Dispose();
        _panels.RemoveAt(index);
        InvalidateVisual();
        if (index < GlassProgram.MaxPanels && _panels.Count >= GlassProgram.MaxPanels)
            _panels[GlassProgram.MaxPanels - 1].Glass.InvalidateVisual();
    }

    /// <summary>Whether the group draws the glass of <paramref name="glass"/>, one of its panels.</summary>
    internal bool Draws(Glass glass) => IndexOf(glass) < GlassProgram.MaxPanels;

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        _marker.Arrange(new Rect(finalSize));
        return base.ArrangeOverride(finalSize);
    }

    private int IndexOf(Glass glass) => _panels.FindIndex(panel => panel.Glass == glass);

    private static bool IsFinite(double value) => double.IsFinite(value);

    private static double NotNegative(AvaloniaObject group, double value) => Math.Max(0, value);
}
