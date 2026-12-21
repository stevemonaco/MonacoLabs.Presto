using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using MonacoLabs.Presto;
using PrestoGallery.Showcase.Cards;
using static PrestoGallery.Showcase.Cards.Ornament;
using Path = Avalonia.Controls.Shapes.Path;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>
/// A strip of the land the train of <see cref="ThroughTheLetters"/> goes past, drawn from fixed seeds. It ends where it starts, is
/// longer than the window and its overhang, and <see cref="Behind"/>, how far behind the sheet it lies, decides how it moves.
/// </summary>
internal sealed record TrainLand(double Behind, double Length, double Blur, params IReadOnlyList<(double X, IBrush Fill, Geometry Shape)> Things)
{
    private const double TrainSpeed = 480;

    /// <summary>Farthest first.</summary>
    public static IReadOnlyList<TrainLand> Strips { get; } =
    [
        Hills(44100, 1900, Ridge(262, 240, .54, 2436, 11), "#94BBA6", "#E6C596"),
        Hills(17100, 2300, Ridge(292, 200, .5, 115, 8), "#4C908A", "#A9C6A4"),
        Hills(8100, 2900, Ridge(350, 120, .46, 7, 21, 34), "#23686D", "#5A998F"),
        Woods(2700, 5100, Ridge(406, 70, .42, 52, 5, 13, 28, 40)),
        Trackside(300),
    ];

    /// <summary>Draws a strip anew for each copy, as a <c>Marquee</c> mirrors the copies of a control with a brush, which would blur them every frame.</summary>
    public static IDataTemplate Drawing { get; } = new FuncDataTemplate<TrainLand>((land, _) => land.Draw());

    public double Speed => TrainSpeed * WindowCamera.Scale(Behind);

    public double Depth => WindowCamera.Scale(Behind) - 1;

    private Canvas Draw()
    {
        var strip = new Canvas { Width = Length };
        foreach (var (x, fill, shape) in Things)
        {
            Control thing = new Path { Data = shape, Fill = fill };
            if (Blur > 0)
            {
                thing.Effect = new BlurEffect { Radius = Blur };
                // Cached outside the blur, so a frame that moves the strip filters nothing.
                thing = new Border { CacheMode = new BitmapCache(), Child = thing };
            }
            Canvas.SetLeft(thing, x);
            Canvas.SetTop(thing, WindowCamera.Rise);
            strip.Children.Add(thing);
        }
        return strip;
    }

    private static TrainLand Hills(double behind, double length, double[] ridge, string crest, string foot) =>
        new(behind, length, 0, (0, Pigment.Vertical(0, 1, (crest, 0), (foot, .7)), Land(ridge, length)));

    // Nothing clips a strip to its length, so a fir may stand over the joint of two copies.
    private static TrainLand Woods(double behind, double length, double[] ridge) =>
        new(behind, length, 0,
            (0, Pigment.Vertical(0, 1, ("#0F4047", 0), ("#0A2A30", .7)), Land(ridge, length)),
            (0, Pigment.Solid("#0F4047"), Valley.Firs(ridge, width: length)));

    private static TrainLand Trackside(double behind)
    {
        var pole = Merge(Path($"M52,-70 L70,-70 L72,590 L50,590 Z"), Path($"M0,24 L122,24 L122,34 L0,34 Z"), Path($"M14,62 L108,62 L108,71 L14,71 Z"));
        var bush = Merge(Circle(70, 450, 88), Circle(160, 410, 104), Circle(250, 442, 92), Circle(205, 350, 62), Circle(112, 362, 50));
        var random = Utils.CreateSeededRandom(4);
        var things = new List<(double X, IBrush, Geometry)>();
        // The first stands clear of the window, so that a train at rest has nothing close in front of it.
        var x = 1600d;
        foreach (var thing in (Geometry[])[pole, bush, pole, pole, bush, pole, bush, bush, pole, pole, bush, pole])
        {
            things.Add((x, Pigment.Solid("#0A2226"), thing));
            x += random(2.2, 6.5, 2) * TrainSpeed * WindowCamera.Scale(behind);
        }
        return new(behind, things[^1].X + 800, 9, things);
    }

    private static Geometry Land(double[] ridge, double length) => Valley.Land(ridge, length, 520 + WindowCamera.Rise);

    // Every ridge starts and ends at its level, so any number of them join.
    private static double[] Ridge(double level, double height, double roughness, params int[] seeds) =>
        [level, .. seeds.SelectMany(seed => Valley.Ridge(seed, level, height, roughness).Skip(1))];
}
