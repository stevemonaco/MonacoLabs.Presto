using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Values;
using PrestoGallery.Showcase.Cards;
using Path = Avalonia.Controls.Shapes.Path;

namespace PrestoGallery.Showcase;

/// <summary>A reward sticker drawn in code, its layers all centered on one point so each can turn and scale alone.</summary>
public sealed class Sticker : Viewbox
{
    private const double Frame = 100;
    private const double DiscSize = 88;

    private static readonly TimelineLabel s_contact = new("contact");

    private readonly StickerKind _kind;
    private readonly Path _fan;
    private Scope? _play;
    private Animation? _morph;

    public Sticker(StickerKind kind)
    {
        _kind = kind;
        var ink = Shade(kind.Color, .2);
        _fan = new Path { Width = Frame, Height = Frame, Data = Ornament.Star(Frame / 2, Frame / 2, 92, 38, 12), Fill = Glow(kind.Color) };
        Rays = new Panel { Opacity = 0, Children = { _fan } };
        Sparks = new Panel();
        for (var i = 0; i < 14; i++) Sparks.Children.Add(new Ellipse { Width = 8, Height = 8, Opacity = 0, Fill = Shade(kind.Color, 1.35) });
        RingOut = new Ellipse { Width = DiscSize, Height = DiscSize, Opacity = 0, Stroke = Shade(kind.Color, 1.2) };
        var lip = new Ellipse { Width = DiscSize, Height = DiscSize, Margin = new(0, 12, 0, 0), Fill = Shade(kind.Color, .5) };
        Disc = new Ellipse { Width = DiscSize, Height = DiscSize, Fill = Pigment.Vertical(0, 1, (Shade(kind.Color, 1.1).Color.ToString(), 0), (Shade(kind.Color, .88).Color.ToString(), 1)) };
        Gloss = new Path
        {
            Width = Frame,
            Height = Frame,
            Data = Geometry.Parse("M10,48 A40,40 0 0 1 90,48 C76,32 24,32 10,48 Z"),
            Fill = Pigment.Vertical(0, 1, ("#70FFFFFF", 0), ("#10FFFFFF", 1)),
        };
        // One open figure from the top, so Recipes.DrawIn draws it clockwise.
        var circle = PathGeometry.Parse("M50,13 A37,37 0 0 1 50,87 A37,37 0 0 1 50,13");
        Ring = Line(circle, Frame, new ImmutableSolidColorBrush(Colors.White, .8), 2.5);
        IconStroke = Line(kind.Stroke, StickerKind.Box, ink, StickerKind.Pen);
        Icon = new Path { Width = StickerKind.Box, Height = StickerKind.Box, Data = kind.Outline, Fill = ink };

        ClipToBounds = false;
        Child = new Panel { Width = Frame, Height = Frame, Children = { Rays, Sparks, RingOut, lip, Disc, Gloss, Ring, IconStroke, Icon } };
    }

    /// <summary>The rays behind a grand sticker, which only a play shows.</summary>
    public Panel Rays { get; }

    /// <summary>The sparks a grand sticker throws off, which only a play shows.</summary>
    public Panel Sparks { get; }

    /// <summary>The ring a heavy sticker sends out, which only a play shows.</summary>
    public Ellipse RingOut { get; }

    public Ellipse Disc { get; }

    public Path Gloss { get; }

    public Path Ring { get; }

    /// <summary>The icon as a line to draw; <see cref="Icon"/> covers it.</summary>
    public Path IconStroke { get; }

    /// <summary>The icon filled in.</summary>
    public Path Icon { get; }

    /// <summary>The empty place a sticker belongs in: its edge and its icon, faint, where the sticker itself has them.</summary>
    public static Viewbox Place(StickerKind kind)
    {
        var faint = new ImmutableSolidColorBrush(Palette.InkDim.Color, .55);
        return new()
        {
            Child = new Panel
            {
                Width = Frame,
                Height = Frame,
                Children =
                {
                    new Ellipse { Width = DiscSize, Height = DiscSize, Stroke = faint, StrokeThickness = 2 },
                    Line(kind.Stroke, StickerKind.Box, faint, 2),
                },
            },
        };
    }

    /// <summary>
    /// Plays the sticker in from the start: light springs, heavy slams and shakes <paramref name="surface"/>, grand adds rays and sparks.
    /// It ends as the still sticker, showing its own icon. Reduced, it only fades in.
    /// </summary>
    /// <remarks>Finish any other sticker shaking the same surface first, or its offset is taken for the surface's own.</remarks>
    #region snippet StickersTimeline
    public Timeline Play(Control surface)
    {
        Finish();
        IconStroke.IsVisible = true;
        Icon.Data = _kind.Outline;
        // Holds what starts mid-play too, and reverts itself when the sticker leaves the window.
        _play = PrestoAvalonia.CreateScope(this);
        var timeline = Presto.CreateTimeline();
        _play.Register(timeline);

        if (Presto.Defaults.ReducedMotion) timeline.Add(this, Recipes.Fade());
        else
        {
            if (_kind.Strength == StickerStrength.Heavy) Slam(timeline, surface);
            else SpringIn(timeline);
            timeline
                .Add(new[] { Ring, IconStroke }, Recipes.DrawIn(duration: 600), s_contact)
                .Add(Icon, Recipes.Fade(duration: 250), "<");
            if (_kind.Strength == StickerStrength.Grand) AddRays(timeline, _play);
        }

        // A tween writes nothing before it starts, so one silent pass to the end and back hides every layer before the first frame.
        timeline.Pause().Seek(timeline.Duration, muteCallbacks: true).Seek(0, muteCallbacks: true).Play();
        return timeline;
    }

    private void Slam(Timeline timeline, Control surface) => timeline
        // Still gathering speed as it lands, so the contact is a hard stop at the end.
        .Add(this, Recipes.PopIn(scale: 2.5, duration: 280, ease: Eases.InQuad))
        .Label(s_contact)
        .Add(this, Recipes.Pulse(intensity: -1.8, duration: 320), s_contact)
        .Add(RingOut, b => b
            .Scale(from: 1, to: 1.7)
            .Property(Shape.StrokeThicknessProperty, TweenValue.FromTo(12, 1))
            .Opacity(k => k.To(.9, duration: 1).To(0, duration: 650, ease: Eases.None))
            .Duration(650).Ease(Eases.OutCubic), s_contact)
        .Add(surface, Recipes.Shake(), s_contact);

    private void SpringIn(Timeline timeline)
    {
        var spring = Eases.Spring(bounce: .45, duration: 520);
        // It touches down the first time it reaches its size, long before it settles.
        var contact = 0;
        while (spring.PureEase(contact / spring.SettlingDuration) < 1) contact++;
        timeline
            .Label(s_contact, contact)
            .Add(this, b => b.Scale(from: .2).Rotate(from: -75).Ease(spring), 0)
            .Add(this, Recipes.Fade(duration: 120), 0);
    }
    #endregion

    #region snippet StickersRays
    private void AddRays(Timeline timeline, Scope play)
    {
        // Rays grows and fades on the UI thread, _fan turns inside it on the render thread: on one element the two would multiply.
        var spin = PrestoAvalonia.AnimateOnCompositor(_fan, Recipes.Spin(duration: 9000));
        play.Register(spin);
        ParticleEffect? twinkles = null;
        timeline
            .Add(Rays, b => b.Scale(from: .4, to: 1).Opacity(1).Duration(500).Ease(Eases.OutCubic), s_contact)
            // Not Recipes.Burst: it has no distance to set, and stops before it clears a disc this large.
            .Add(Sparks.Children, b => b
                .X((FunctionValue)((_, i, total) => Landing(i, total).X)).Y((FunctionValue)((_, i, total) => Landing(i, total).Y))
                .Scale(.4)
                .Opacity(k => k.To(1, duration: 1).To(0, duration: 700, ease: Eases.InQuad))
                .Duration(700).Ease(Eases.OutCubic), s_contact)
            .Call(_ => play.Register(twinkles = Recipes.Sparkles(this, color: Colors.White)), s_contact)
            .Call(_ => twinkles?.Stop(), s_contact + 1300)
            .Add(Rays, Recipes.FadeOut(duration: 500), s_contact + 1500)
            .Call(_ => spin.Revert());

        static Point Landing(int i, int total) => Ornament.Polar(0, 0, i % 2 == 0 ? 88 : 68, 360d * i / total);
    }
    #endregion

    /// <summary>Ends a play or a morph at once, leaving the sticker at rest and complete.</summary>
    public void Finish()
    {
        _play?.Revert();
        if (_morph is { Completed: false }) _morph.Complete();
    }

    /// <summary>Turns a grand sticker's icon into the other grand one's and leaves it so until the next play. Reduced, or on another sticker, it does nothing.</summary>
    public void Morph()
    {
        if (_kind.Strength != StickerStrength.Grand || Presto.Defaults.ReducedMotion) return;
        var other = StickerKind.All.Single(kind => kind.Strength == StickerStrength.Grand && kind != _kind);
        // The outline covers only its own stroke, not the other icon's.
        IconStroke.IsVisible = false;
        _morph = Recipes.MorphIcon(Icon, other.Outline, fit: false, duration: 700, ease: Eases.InOutCubic);
    }

    private static RadialGradientBrush Glow(Color color) =>
        Pigment.Radial((Color.FromArgb(0xB0, color.R, color.G, color.B).ToString(), .4), (Color.FromArgb(0, color.R, color.G, color.B).ToString(), 1));

    private static Path Line(Geometry data, double size, IBrush stroke, double thickness) => new()
    {
        Width = size,
        Height = size,
        Data = data,
        Stroke = stroke,
        StrokeThickness = thickness,
        StrokeLineCap = PenLineCap.Round,
        StrokeJoin = PenLineJoin.Round,
    };

    private static ImmutableSolidColorBrush Shade(Color color, double lightness)
    {
        var hsl = color.ToHsl();
        return new(new HslColor(1, hsl.H, hsl.S, hsl.L * lightness).ToRgb());
    }
}
