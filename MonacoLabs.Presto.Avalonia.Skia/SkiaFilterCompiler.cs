using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Skia;
using MonacoLabs.Presto.Shaders;
using SkiaSharp;

namespace MonacoLabs.Presto.Rendering.Skia;

/// <summary>Compiles a <see cref="FilterChain"/> into one Skia image filter.</summary>
internal static class SkiaFilterCompiler
{
    // Two octaves of fractal noise put the red channel between about 0.1 and 0.9 (measured), which the dissolve stretches to 0..1.
    private const float NoiseLow = 0.1f, NoiseRange = 0.8f;

    /// <summary>The filter that applies <paramref name="chain"/> over <paramref name="bounds"/>, which the caller disposes, or null for an empty chain.</summary>
    public static SKImageFilter? Compile(FilterChain chain, SKRect bounds)
    {
        SKImageFilter? filter = null;
        foreach (var element in chain.Elements)
        {
            if (element is FilterElement.Program program && !Builds(program))
                continue;
            // Each stage holds its own native reference to its input (null is the layer itself).
            using var input = filter;
            filter = element switch
            {
                FilterElement.Matrix matrix => Matrix(matrix.Value, input),
                FilterElement.Displace displace => Displace(displace, input, bounds),
                FilterElement.Pixelate pixelate => Pixelate(pixelate.Size, input, bounds),
                FilterElement.Dissolve dissolve => Dissolve(dissolve, input, bounds),
                FilterElement.Wipe wipe => Wipe(wipe, input, bounds),
                FilterElement.Blur blur => Blur(blur.Radius, input),
                FilterElement.BandShift shift => BandShift(shift, input, bounds),
                FilterElement.ChannelOffset offset => ChannelOffset(offset.Shift, input, bounds),
                FilterElement.Program shader => Program(shader, input, bounds),
                _ => throw new NotSupportedException($"No Skia filter for {element}."),
            };
        }
        return filter;
    }

    // Skia applies the offsets in 0..1 units, verified by drawing; SkiaSharp's doc remark about 0..255 is stale.
    private static SKImageFilter Matrix(in ColorMatrix value, SKImageFilter? input)
    {
        using var matrix = SKColorFilter.CreateColorMatrix(value.AsSpan());
        return SKImageFilter.CreateColorFilter(matrix, input);
    }

    // Skia maps the displacement scale and the noise through the canvas matrix, so both are in DIPs at any render scaling.
    private static SKImageFilter Displace(FilterElement.Displace element, SKImageFilter? input, SKRect bounds)
    {
        var frequency = (float)(1 / Math.Max(element.Scale, 1e-3));
        using var fractal = SKShader.CreatePerlinNoiseFractalNoise(frequency, frequency, 2, element.Seed);
        using var noise = fractal.WithLocalMatrix(SKMatrix.CreateTranslation(element.Shift, 0));
        using var map = SKImageFilter.CreateShader(noise);
        using var clamped = Clamp(input, bounds, Math.Abs(element.Amount));
        return SKImageFilter.CreateDisplacementMapEffect(SKColorChannel.R, SKColorChannel.G, element.Amount, map, clamped, bounds);
    }

    // The clamp makes a partial last block cover its whole intermediate pixel, which would otherwise be antialiased translucent.
    private static SKImageFilter Pixelate(float size, SKImageFilter? input, SKRect bounds)
    {
        var nearest = new SKSamplingOptions(SKFilterMode.Nearest);
        var down = SKMatrix.CreateScale(1 / size, 1 / size, bounds.Left, bounds.Top);
        var up = SKMatrix.CreateScale(size, size, bounds.Left, bounds.Top);
        using var clamped = Clamp(input, bounds, size);
        using var small = SKImageFilter.CreateMatrix(in down, nearest, clamped);
        using var large = SKImageFilter.CreateMatrix(in up, nearest, small);
        return SKImageFilter.CreateOffset(0, 0, large, bounds);
    }

    // Extends the input past bounds by repeating its outermost DIP column, then row, as a clamp tile mode would.
    private static SKImageFilter Clamp(SKImageFilter? input, SKRect bounds, float pad)
    {
        var (l, t, r, b) = (bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        // CreateTile rejects a null input, so the layer itself is passed through an identity offset.
        using var layer = input is null ? SKImageFilter.CreateOffset(0, 0) : null;
        var from = input ?? layer!;
        using var left = SKImageFilter.CreateTile(new SKRect(l, t, l + 1, b), new SKRect(l - pad, t, l, b), from);
        using var right = SKImageFilter.CreateTile(new SKRect(r - 1, t, r, b), new SKRect(r, t, r + pad, b), from);
        using var wide = SKImageFilter.CreateMerge([from, left, right]);
        using var top = SKImageFilter.CreateTile(new SKRect(l - pad, t, r + pad, t + 1), new SKRect(l - pad, t - pad, r + pad, t), wide);
        using var bottom = SKImageFilter.CreateTile(new SKRect(l - pad, b - 1, r + pad, b), new SKRect(l - pad, b, r + pad, b + pad), wide);
        return SKImageFilter.CreateMerge([wide, top, bottom]);
    }

    // Alpha = clamp((noise - threshold) / softness) over the stretched noise; the threshold runs from -softness (all kept) to 1 (all gone).
    private static SKImageFilter Dissolve(FilterElement.Dissolve element, SKImageFilter? input, SKRect bounds)
    {
        var softness = (float)Math.Max(element.Softness, 1e-3);
        var threshold = (float)element.Amount * (1 + softness) - softness;
        var gone = element.Amount >= 1;
        var gain = gone ? 0 : 1 / (NoiseRange * softness);
        var offset = gone ? 0 : -(NoiseLow / NoiseRange + threshold) / softness;
        var frequency = (float)(1 / Math.Max(element.Scale, 1e-3));
        using var noise = SKShader.CreatePerlinNoiseFractalNoise(frequency, frequency, 2, element.Seed);
        using var alpha = SKColorFilter.CreateColorMatrix([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, gain, 0, 0, 0, offset]);
        using var shader = noise.WithColorFilter(alpha);
        using var mask = SKImageFilter.CreateShader(shader);
        return SKImageFilter.CreateBlendMode(SKBlendMode.DstIn, input, mask, bounds);
    }

    // The edge geometry of MaskComposer: opaque behind the edge, transparent ahead of it, in the bounds' relative units.
    private static SKImageFilter Wipe(FilterElement.Wipe element, SKImageFilter? input, SKRect bounds)
    {
        var feather = Math.Max(element.Feather, 1e-3);
        var edge = element.Shown * (1 + feather) - feather / 2;
        var (sin, cos) = Math.SinCos(element.Angle * Math.PI / 180);
        var extent = Math.Abs(cos) + Math.Abs(sin);
        using var gradient = SKShader.CreateLinearGradient(At(edge - feather / 2), At(edge + feather / 2),
            [SKColors.Black, SKColors.Transparent], SKShaderTileMode.Clamp);
        using var mask = SKImageFilter.CreateShader(gradient);
        return SKImageFilter.CreateBlendMode(SKBlendMode.DstIn, input, mask, bounds);

        SKPoint At(double along) => new(
            bounds.Left + bounds.Width * (float)(0.5 + cos * (along - 0.5) * extent),
            bounds.Top + bounds.Height * (float)(0.5 + sin * (along - 0.5) * extent));
    }

    private static SKImageFilter Blur(float radius, SKImageFilter? input)
    {
        var sigma = Sigma(radius);
        return SKImageFilter.CreateBlur(sigma, sigma, input);
    }

    /// <summary>Avalonia's <c>BlurEffect</c> radius-to-sigma conversion.</summary>
    public static float Sigma(float radius) => 0.288675f * radius + 0.5f;

    public static SKShaderTileMode ModeOf(ShaderTileMode tileMode) => tileMode == ShaderTileMode.Decal ? SKShaderTileMode.Decal : SKShaderTileMode.Clamp;

    private static SKImageFilter BandShift(FilterElement.BandShift element, SKImageFilter? input, SKRect bounds)
    {
        var bands = new SKImageFilter[element.Bands.Count];
        for (var i = 0; i < bands.Length; i++)
        {
            var (top, bottom, offset) = element.Bands[i];
            var band = new SKRect(bounds.Left, bounds.Top + bounds.Height * top, bounds.Right, bounds.Top + bounds.Height * bottom);
            bands[i] = SKImageFilter.CreateOffset(offset, 0, input, band);
        }
        var sliced = SKImageFilter.CreateMerge(bands);
        foreach (var band in bands)
            band.Dispose();
        return sliced;
    }

    private static SKImageFilter ChannelOffset(float shift, SKImageFilter? input, SKRect bounds)
    {
        using var red = Channel(input, -shift, [1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0]);
        using var green = Channel(input, 0, [0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0]);
        using var blue = Channel(input, shift, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0]);
        using var redGreen = SKImageFilter.CreateBlendMode(SKBlendMode.Plus, red, green, bounds);
        return SKImageFilter.CreateBlendMode(SKBlendMode.Plus, redGreen, blue, bounds);
    }

    /// <summary>
    /// The shader that fills <paramref name="bounds"/> through a source program, its <c>p</c> from the bounds' top left, with each child's
    /// <see cref="SourceChild.Source"/> pixels drawn through its chain and sampled in DIPs; null when the program does not build with them.
    /// </summary>
    public static SKShader? Compile(FilterElement.Program element, IReadOnlyList<SourceChild> children, SKRect bounds)
    {
        if (element.Value.Kind != ShaderProgramKind.Shader || SkiaShaderCompiler.EffectOf(element.Value) is not { } effect)
            return null;
        using var uniforms = Uniforms(effect, element, bounds);
        using var bound = new SKRuntimeEffectChildren(effect);
        var images = new SKShader[children.Count];
        for (var i = 0; i < images.Length; i++)
            bound.Add(children[i].Name, images[i] = Child(children[i], element.TileMode, bounds));
        var shader = effect.ToShader(uniforms, bound, SKMatrix.CreateTranslation(bounds.Left, bounds.Top));
        foreach (var image in images)
            image.Dispose();
        return shader;
    }

    // The copy itself for a whole image without a chain; otherwise drawn at the source's own pixel size under a matrix that maps the
    // destination DIPs onto it, so the chain's lengths stay in DIPs.
    private static SKShader Child(SourceChild child, ShaderTileMode tileMode, SKRect bounds)
    {
        var copy = (SKImage)child.Image.CopyWith(CopyPixels);
        var (source, destination) = (child.Source.ToSKRect(), child.Destination.ToSKRect());
        if (child.Chain.Elements.Count == 0 && IsWhole(child.Source, copy))
            return Placed(copy);
        var (width, height) = ((int)Math.Ceiling(source.Width), (int)Math.Ceiling(source.Height));
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        var canvas = surface.Canvas;
        canvas.Scale(width / destination.Width, height / destination.Height);
        canvas.Translate(-destination.Left, -destination.Top);
        using var filter = Compile(child.Chain, destination);
        using var layer = new SKPaint { ImageFilter = filter };
        canvas.SaveLayer(destination, layer);
        canvas.DrawImage(copy, source, destination, new SKSamplingOptions(SKFilterMode.Linear));
        canvas.Restore();
        using var image = surface.Snapshot();
        return Placed(image);

        SKShader Placed(SKImage pixels)
        {
            var mode = ModeOf(tileMode);
            var place = SKMatrix.CreateTranslation(destination.Left - bounds.Left, destination.Top - bounds.Top)
                .PreConcat(SKMatrix.CreateScale(destination.Width / pixels.Width, destination.Height / pixels.Height));
            return pixels.ToShader(mode, mode, new SKSamplingOptions(SKFilterMode.Linear), place);
        }
    }

    // A host computes the rect through its stretch, whose rounding can move a whole image's edges by about 1e-13 of a pixel.
    private static bool IsWhole(Rect source, SKImage image)
    {
        const double rounding = 1e-3;
        return Math.Abs(source.Left) < rounding && Math.Abs(source.Top) < rounding
            && Math.Abs(source.Right - image.Width) < rounding && Math.Abs(source.Bottom - image.Height) < rounding;
    }

    // Through public API, since Avalonia's Bitmap does not give out its Skia image; Avalonia transcodes into the buffer's format.
    private static IDisposable CopyPixels(Bitmap bitmap)
    {
        using var pixels = new SKBitmap(new SKImageInfo(bitmap.PixelSize.Width, bitmap.PixelSize.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        bitmap.CopyPixels(new Framebuffer(pixels));
        pixels.SetImmutable();
        return SKImage.FromBitmap(pixels);
    }

    private sealed class Framebuffer(SKBitmap pixels) : ILockedFramebuffer
    {
        public nint Address => pixels.GetPixels();

        public PixelSize Size => new(pixels.Width, pixels.Height);

        public int RowBytes => pixels.RowBytes;

        public Vector Dpi => new(96, 96);

        public PixelFormat Format => PixelFormats.Bgra8888;

        public AlphaFormat AlphaFormat => AlphaFormat.Premul;

        public void Dispose()
        {
        }
    }

    private static bool Builds(FilterElement.Program element) =>
        element.Value.Kind != ShaderProgramKind.Blender && element.Value.Children.Count == 0 && SkiaShaderCompiler.EffectOf(element.Value) != null;

    private static SKRuntimeEffectUniforms Uniforms(SKRuntimeEffect effect, FilterElement.Program element, SKRect bounds)
    {
        var uniforms = SkiaShaderCompiler.Write(new SKRuntimeEffectUniforms(effect), element.Value, element.Uniforms);
        if (element.Value.Uniforms.Any(static u => u is { Name: "size", Type: ShaderUniformType.Float2 }))
            uniforms.Add("size", new[] { bounds.Width, bounds.Height });
        return uniforms;
    }

    private static SKImageFilter Program(FilterElement.Program element, SKImageFilter? input, SKRect bounds)
    {
        var effect = SkiaShaderCompiler.EffectOf(element.Value)!;
        using var uniforms = Uniforms(effect, element, bounds);
        if (element.Value.Kind == ShaderProgramKind.ColorFilter)
        {
            using var filter = effect.ToColorFilter(uniforms);
            return SKImageFilter.CreateColorFilter(filter, input);
        }
        using var shader = effect.ToShader(uniforms);
        using var placed = shader.WithLocalMatrix(SKMatrix.CreateTranslation(bounds.Left, bounds.Top));
        using var mask = SKImageFilter.CreateShader(placed);
        return SKImageFilter.CreateBlendMode(SKBlendMode.DstIn, input, mask, bounds);
    }

    private static SKImageFilter Channel(SKImageFilter? input, float dx, float[] matrix)
    {
        using var keep = SKColorFilter.CreateColorMatrix(matrix);
        using var channel = SKImageFilter.CreateColorFilter(keep, input);
        return SKImageFilter.CreateOffset(dx, 0, channel);
    }
}
