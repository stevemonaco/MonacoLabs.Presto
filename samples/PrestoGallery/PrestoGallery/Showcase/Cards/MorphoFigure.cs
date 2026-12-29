using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Cards;

/// <summary>
/// A blue morpho banking across the moon. Only the dark of its wings is printed: the blue is <see cref="Blue"/>, painted by a
/// <c>Shine</c>, because a real morpho's blue comes from the angle of the light too.
/// </summary>
public sealed class MorphoFigure : Control
{
    private const string Upper = "M3,-6 C8,-34 38,-68 80,-74 C93,-75 95,-63 91,-50 C87,-35 78,-21 60,-11 C41,-1 16,4 4,1 Z";
    private const string Lower = "M4,1 C24,-2 52,2 64,14 C73,24 70,36 64,42 C64,50 57,55 50,54 C46,61 39,64 33,60 C27,63 21,58 18,49 C13,36 7,18 3,5 Z";

    internal static readonly Matrix Bank = Matrix.CreateScale(.98, .98) * Matrix.CreateRotation(-17 * Math.PI / 180) * Matrix.CreateTranslation(132, 140);

    // The far wing is foreshortened by the bank.
    private static readonly Matrix Near = Bank;
    private static readonly Matrix Far = Matrix.CreateScale(-.76, 1) * Bank;

    /// <summary>The scaled cells between the wings' veins and their dark margin.</summary>
    public static Geometry Blue { get; } = Merge(
    [
        .. Both(Cells(Upper, .885, "M4,-3 C24,-22 50,-44 80,-60 M4,-2 C28,-14 56,-28 84,-42 M5,-1 C30,-6 52,-12 72,-22 M22,-21 C26,-32 34,-44 46,-58")),
        .. Both(Cells(Lower, .87, "M4,4 C24,6 44,10 64,24 M4,5 C20,14 38,28 54,46 M4,6 C14,20 24,38 32,56 M22,8 C30,18 36,34 42,56")),
    ]);

    /// <summary>The specks along the margins and the rims of the wings, in pearl.</summary>
    public static Geometry Dust { get; } = Merge(
    [
        .. Both(Merge(
        [
            Line(Geometry.Parse(Upper), .9),
            Line(Geometry.Parse(Lower), .9),
            .. new[] { (83.5, -66d), (86.5, -57d), (83.5, -46d), (77, -34d), (67, -23.5) }.Select((dot, i) => Circle(dot.Item1, dot.Item2, 1.9 - (i * .16))),
            .. new[] { (62.5, 22d), (62, 33.5), (55, 46.5), (43.5, 55d), (30.5, 55.5) }.Select(dot => Circle(dot.Item1, dot.Item2, 1.35)),
        ])),

    ]);

    private static readonly IBrush Dark = Pigment.Vertical(0, 1, ("#FF0A1230", 0), ("#FF101F4C", .5), ("#FF070B1E", 1));

    public MorphoFigure()
    {
        Width = CardArt.Face.Width;
        Height = CardArt.Face.Height;
        CacheMode = new BitmapCache();
    }

    public override void Render(DrawingContext context)
    {
        // Its shadow on the moon.
        using (context.PushTransform(Matrix.CreateTranslation(5, 9)))
        {
            foreach (var wing in Both(Merge(Geometry.Parse(Upper), Geometry.Parse(Lower))))
                context.DrawGeometry(Pigment.Solid("#2E1C3A4A"), null, wing);
        }
        foreach (var wing in Both(Geometry.Parse(Lower)))
            context.DrawGeometry(Dark, null, wing);
        foreach (var wing in Both(Geometry.Parse(Upper)))
            context.DrawGeometry(Dark, null, wing);
    }

    private static IEnumerable<Geometry> Both(Geometry wing) => [Moved(wing, Far), Moved(wing, Near)];

    private static CombinedGeometry Cells(string wing, double size, string veins) =>
        new(GeometryCombineMode.Exclude, At(Geometry.Parse(wing), 0, 0, size), Line(Geometry.Parse(veins), 1.15));
}
