using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;

namespace PrestoGallery.Showcase.Pages;

/// <summary>The Arena's laser beams, each a wide dim line and a thin bright core that add their light to the board and to each other.</summary>
public sealed class BeamScene : CompositorScene
{
    /// <summary>How long a beam takes to reach full strength, in milliseconds, which is when it hits.</summary>
    public const double FlashIn = 80;

    private const double FadeOut = 420;
    private const double GlowWidth = 16;
    private const double CoreWidth = 4;

    private readonly List<Beam> _beams = [];

    static BeamScene() => Presto.RegisterTarget<Beam>();

    /// <summary>The beams still showing; read on the render thread.</summary>
    internal IReadOnlyList<Beam> Beams => _beams;

    /// <inheritdoc/>
    protected override void OnAttached() => Scope.AddOnce(_ => _beams.Clear);

    #region snippet ArenaBeam
    /// <summary>Flashes a beam between two points in canvas coordinates; call it on the render thread, through <see cref="CompositorCanvas.Invoke{TScene}"/>.</summary>
    public void Fire(Point from, Point to)
    {
        var beam = new Beam(from, to);
        _beams.Add(beam);
        Presto.Animate(beam, new()
        {
            ["Strength"] = new TweenParams[] { new() { To = 1, Duration = FlashIn }, new() { To = 0, Duration = FadeOut } },
            Ease = Eases.OutQuad,
            OnComplete = _ => _beams.Remove(beam),
        });
    }

    /// <inheritdoc/>
    protected override void OnRender(ImmediateDrawingContext context, Size size)
    {
        foreach (var beam in _beams)
        {
            Vector path = beam.To - beam.From;
            var glow = new Rect(0, -GlowWidth / 2, path.Length, GlowWidth);
            var core = new Rect(0, -CoreWidth / 2, path.Length, CoreWidth);
            // A push per beam lets crossing beams add up, and the clip keeps its layer to the beam's size.
            using (context.PushPreTransform(Matrix.CreateRotation(Math.Atan2(path.Y, path.X)) * Matrix.CreateTranslation(beam.From)))
            using (context.PushClip(glow))
            using (PushBlend(context, Blend.Add))
            {
                context.FillRectangle(Brush(Palette.Aqua.Color, .4 * beam.Strength), glow, (float)GlowWidth / 2);
                context.FillRectangle(Brush(Colors.White, beam.Strength), core, (float)CoreWidth / 2);
            }
        }
    }
    #endregion

    /// <summary>One beam, from muzzle to target, whose <see cref="Strength"/> is animated from 0 to 1 and back.</summary>
    internal sealed class Beam(Point from, Point to)
    {
        public Point From { get; } = from;

        public Point To { get; } = to;

        public double Strength { get; set; }
    }
}
