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

    // Avalonia's BlurEffect radius-to-sigma conversion.
    private static SKImageFilter Blur(float radius, SKImageFilter? input)
    {
        var sigma = 0.288675f * radius + 0.5f;
        return SKImageFilter.CreateBlur(sigma, sigma, input);
    }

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
        foreach (var band in bands) band.Dispose();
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

    private static SKImageFilter Channel(SKImageFilter? input, float dx, float[] matrix)
    {
        using var keep = SKColorFilter.CreateColorMatrix(matrix);
        using var channel = SKImageFilter.CreateColorFilter(keep, input);
        return SKImageFilter.CreateOffset(dx, 0, channel);
    }
}
