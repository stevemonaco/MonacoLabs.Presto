using System.Globalization;

namespace PrestoGallery.Showcase.Pages;

/// <summary>One invented order, or a parcel leaving a fulfillment center.</summary>
/// <param name="Sequence">Counts from 1, separately for each <paramref name="Kind"/>.</param>
/// <param name="Amount">In dollars; 0 for a shipment.</param>
/// <param name="HasArc">Whether it flies as an arc; otherwise it lights a glint at <paramref name="To"/>.</param>
/// <param name="Offset">Milliseconds into the step that made it.</param>
public readonly record struct Order(long Sequence, City From, City To, double Amount, OrderKind Kind, bool HasArc, double Offset)
{
    public string Price => string.Create(CultureInfo.InvariantCulture, $"${Amount:N2}");
}
