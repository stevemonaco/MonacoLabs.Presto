using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace MonacoLabs.Presto.Compositor;

/// <summary>What a <see cref="ParticleScene"/> draws for each particle, set as <see cref="EmitterParams.Shape"/>; unset draws a <see cref="Circle"/>.</summary>
/// <remarks>A particle's size is the shape's width, the diameter of a circle and the font size of a glyph.</remarks>
public sealed record ParticleShape : IDisposable
{
    internal const double GlyphFontSize = 32;

    private static SceneText? s_glyphText;
    // Shared by "with" copies, so disposing any of them is seen by all.
    private Rasterized? _owned;

    private ParticleShape(ShapeKind kind) => Kind = kind;

    /// <summary>A square.</summary>
    public static ParticleShape Rect { get; } = new(ShapeKind.Rect);

    /// <summary>A circle.</summary>
    public static ParticleShape Circle { get; } = new(ShapeKind.Circle);

    /// <summary>A rounded line trailing the particle along its velocity, longer the faster it moves.</summary>
    public static ParticleShape Streak { get; } = new(ShapeKind.Streak);

    /// <summary>How each particle combines with what is under it, the particles before it included; <see cref="Blend.Normal"/> by default.</summary>
    /// <remarks>Set it with <c>with</c>: <c>ParticleShape.Circle with { Blend = Blend.Add }</c>.</remarks>
    public Blend Blend { get; init; }

    internal ShapeKind Kind { get; }

    internal double Radius { get; private init; }

    /// <summary>The outer part of a circle's radius, 0..1, over which its alpha falls to 0.</summary>
    internal double Falloff { get; private init; }

    internal SceneText? Text { get; private init; }

    internal string Character { get; private init; } = "";

    internal Bitmap? Image { get; private init; }

    /// <summary>A square with corners of <paramref name="radius"/>.</summary>
    public static ParticleShape RoundedRect(double radius) => new(ShapeKind.RoundedRect) { Radius = radius };

    /// <summary>
    /// A soft circle whose alpha falls from the particle's own to 0 at the edge, over the outer <paramref name="falloff"/> of its
    /// radius: 0 is a flat disc, 1 fades all the way from the center.
    /// </summary>
    public static ParticleShape Glow(double falloff = 1)
    {
        if (!(falloff is >= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(falloff), falloff, "The falloff must be from 0 to 1.");
        return new(ShapeKind.Circle) { Falloff = falloff };
    }

    /// <summary>A printable ASCII character in the default typeface; call on the UI thread, which builds its glyph runs.</summary>
    public static ParticleShape Glyph(char glyph)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(glyph, '!');
        ArgumentOutOfRangeException.ThrowIfGreaterThan(glyph, '~');
        return new(ShapeKind.Glyph) { Text = s_glyphText ??= new SceneText(GlyphFontSize), Character = glyph.ToString() };
    }

    /// <summary>A bitmap scaled to the particle's size, keeping its aspect ratio; opacity applies, color does not.</summary>
    public static ParticleShape Bitmap(Bitmap image) => new(ShapeKind.Bitmap) { Image = image };

    /// <summary>Rasterizes <paramref name="geometry"/>, in a box of <paramref name="size"/>, once and draws it as a <see cref="Bitmap"/>; call on the UI thread.</summary>
    public static ParticleShape FromGeometry(Geometry geometry, Size size)
    {
        if (!(size.Width > 0 && double.IsFinite(size.Width)) || !(size.Height > 0 && double.IsFinite(size.Height)))
            throw new ArgumentOutOfRangeException(nameof(size), size, "The size must be positive and finite.");
        var bitmap = new RenderTargetBitmap(PixelSize.FromSize(size, 1));
        try
        {
            using (var context = bitmap.CreateDrawingContext())
                context.DrawGeometry(Brushes.White, null, geometry);
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
        return new(ShapeKind.Bitmap) { Image = bitmap, _owned = new Rasterized { Bitmap = bitmap } };
    }

    /// <summary>Disposes the rasterized bitmap owned by a <see cref="FromGeometry"/> shape; leaves caller-supplied bitmaps and shared resources untouched.</summary>
    /// <remarks>Safe from any thread: it waits for a draw in flight, and the shape and its <c>with</c> copies draw nothing afterwards.</remarks>
    public void Dispose()
    {
        if (_owned is not { } owned)
            return;
        lock (owned.Gate)
        {
            owned.Bitmap?.Dispose();
            owned.Bitmap = null;
        }
    }

    /// <summary>Draws the bitmap centered on the origin, <paramref name="size"/> wide, or nothing once a <see cref="FromGeometry"/> shape is disposed.</summary>
    internal void DrawImage(ImmediateDrawingContext context, double size, double opacity)
    {
        if (_owned is not { } owned)
        {
            DrawImage(context, Image!, size, opacity);
            return;
        }
        lock (owned.Gate)
        {
            if (owned.Bitmap is { } bitmap)
                DrawImage(context, bitmap, size, opacity);
        }
    }

    private static void DrawImage(ImmediateDrawingContext context, Bitmap image, double size, double opacity)
    {
        var height = size * image.Size.Height / image.Size.Width;
        var bounds = new Rect(-size / 2, -height / 2, size, height);
        using (context.PushOpacity(opacity, bounds))
            context.DrawBitmap(image, bounds);
    }

    /// <inheritdoc/>
    public bool Equals(ParticleShape? other) =>
        other is not null &&
        Kind == other.Kind &&
        Blend == other.Blend &&
        Radius.Equals(other.Radius) &&
        Falloff.Equals(other.Falloff) &&
        Equals(Text, other.Text) &&
        Character == other.Character &&
        Equals(Image, other.Image);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Kind, Blend, Radius, Falloff, Text, Character, Image);

    private sealed class Rasterized
    {
        public Lock Gate { get; } = new();

        public RenderTargetBitmap? Bitmap { get; set; }
    }

    internal enum ShapeKind
    {
        Rect,
        RoundedRect,
        Circle,
        Streak,
        Glyph,
        Bitmap,
    }
}
