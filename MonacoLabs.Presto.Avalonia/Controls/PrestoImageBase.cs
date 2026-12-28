using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using MonacoLabs.Presto.Rendering;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// An <see cref="Image"/>-like control whose drawing subclasses can change: it sizes, stretches and centers one
/// <see cref="CurrentImage"/> region, and carries CSS-style color filters that compose in the fixed order Brightness →
/// Contrast → Saturate → Grayscale → Sepia → HueRotate → Tint → Duotone → Invert, followed by a <see cref="Ripple"/>, a
/// <see cref="Pixelate"/> and a noise <see cref="Dissolve"/>.
/// </summary>
public abstract class PrestoImageBase : Control
{
    /// <summary>Defines the <see cref="Source"/> property.</summary>
    public static readonly StyledProperty<IImage?> SourceProperty = Image.SourceProperty.AddOwner<PrestoImageBase>();

    /// <summary>Defines the <see cref="Stretch"/> property.</summary>
    public static readonly StyledProperty<Stretch> StretchProperty = Image.StretchProperty.AddOwner<PrestoImageBase>();

    /// <summary>Defines the <see cref="StretchDirection"/> property.</summary>
    public static readonly StyledProperty<StretchDirection> StretchDirectionProperty = Image.StretchDirectionProperty.AddOwner<PrestoImageBase>();

    /// <summary>Defines the <see cref="Brightness"/> property.</summary>
    public static readonly StyledProperty<double> BrightnessProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Brightness), 1);

    /// <summary>Defines the <see cref="Contrast"/> property.</summary>
    public static readonly StyledProperty<double> ContrastProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Contrast), 1);

    /// <summary>Defines the <see cref="Saturate"/> property.</summary>
    public static readonly StyledProperty<double> SaturateProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Saturate), 1);

    /// <summary>Defines the <see cref="Grayscale"/> property.</summary>
    public static readonly StyledProperty<double> GrayscaleProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Grayscale));

    /// <summary>Defines the <see cref="Sepia"/> property.</summary>
    public static readonly StyledProperty<double> SepiaProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Sepia));

    /// <summary>Defines the <see cref="HueRotate"/> property.</summary>
    public static readonly StyledProperty<double> HueRotateProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(HueRotate));

    /// <summary>Defines the <see cref="Invert"/> property.</summary>
    public static readonly StyledProperty<double> InvertProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Invert));

    /// <summary>Defines the <see cref="Tint"/> property.</summary>
    public static readonly StyledProperty<double> TintProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Tint));

    /// <summary>Defines the <see cref="TintColor"/> property.</summary>
    public static readonly StyledProperty<Color> TintColorProperty =
        AvaloniaProperty.Register<PrestoImageBase, Color>(nameof(TintColor), Colors.White);

    /// <summary>Defines the <see cref="Duotone"/> property.</summary>
    public static readonly StyledProperty<double> DuotoneProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Duotone));

    /// <summary>Defines the <see cref="DuotoneShadow"/> property.</summary>
    public static readonly StyledProperty<Color> DuotoneShadowProperty =
        AvaloniaProperty.Register<PrestoImageBase, Color>(nameof(DuotoneShadow), Colors.Black);

    /// <summary>Defines the <see cref="DuotoneHighlight"/> property.</summary>
    public static readonly StyledProperty<Color> DuotoneHighlightProperty =
        AvaloniaProperty.Register<PrestoImageBase, Color>(nameof(DuotoneHighlight), Colors.White);

    /// <summary>Defines the <see cref="Ripple"/> property.</summary>
    public static readonly StyledProperty<double> RippleProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Ripple));

    /// <summary>Defines the <see cref="RippleScale"/> property.</summary>
    public static readonly StyledProperty<double> RippleScaleProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(RippleScale), 32);

    /// <summary>Defines the <see cref="Pixelate"/> property.</summary>
    public static readonly StyledProperty<double> PixelateProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Pixelate), 1);

    /// <summary>Defines the <see cref="Dissolve"/> property.</summary>
    public static readonly StyledProperty<double> DissolveProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(Dissolve));

    /// <summary>Defines the <see cref="DissolveScale"/> property.</summary>
    public static readonly StyledProperty<double> DissolveScaleProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(DissolveScale), 24);

    /// <summary>Defines the <see cref="DissolveSoftness"/> property.</summary>
    public static readonly StyledProperty<double> DissolveSoftnessProperty =
        AvaloniaProperty.Register<PrestoImageBase, double>(nameof(DissolveSoftness), 0.1);

    /// <summary>Defines the <see cref="Seed"/> property.</summary>
    public static readonly StyledProperty<int> SeedProperty =
        AvaloniaProperty.Register<PrestoImageBase, int>(nameof(Seed));

    static PrestoImageBase()
    {
        AffectsRender<PrestoImageBase>(SourceProperty, StretchProperty, StretchDirectionProperty,
            BrightnessProperty, ContrastProperty, SaturateProperty, GrayscaleProperty, SepiaProperty, HueRotateProperty,
            InvertProperty, TintProperty, TintColorProperty, DuotoneProperty, DuotoneShadowProperty, DuotoneHighlightProperty,
            RippleProperty, RippleScaleProperty, PixelateProperty, DissolveProperty, DissolveScaleProperty, DissolveSoftnessProperty,
            SeedProperty);
        AffectsMeasure<PrestoImageBase>(SourceProperty, StretchProperty, StretchDirectionProperty);
    }

    /// <summary>The image to show.</summary>
    public IImage? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>How the image is stretched to fill the control; defaults to <see cref="Avalonia.Media.Stretch.Uniform"/>.</summary>
    public Stretch Stretch
    {
        get => GetValue(StretchProperty);
        set => SetValue(StretchProperty, value);
    }

    /// <summary>Whether the image may be scaled up, down or both.</summary>
    public StretchDirection StretchDirection
    {
        get => GetValue(StretchDirectionProperty);
        set => SetValue(StretchDirectionProperty, value);
    }

    /// <summary>A linear multiplier on each color channel, as CSS <c>brightness()</c>: 1 leaves the image unchanged, 0 is black.</summary>
    public double Brightness
    {
        get => GetValue(BrightnessProperty);
        set => SetValue(BrightnessProperty, value);
    }

    /// <summary>The contrast about mid-gray, as CSS <c>contrast()</c>: 1 leaves the image unchanged, 0 is flat gray.</summary>
    public double Contrast
    {
        get => GetValue(ContrastProperty);
        set => SetValue(ContrastProperty, value);
    }

    /// <summary>The saturation, as CSS <c>saturate()</c>: 1 leaves the image unchanged, 0 is gray, above 1 oversaturates.</summary>
    public double Saturate
    {
        get => GetValue(SaturateProperty);
        set => SetValue(SaturateProperty, value);
    }

    /// <summary>How far the image is converted to gray, as CSS <c>grayscale()</c>, from 0 (unchanged) to 1.</summary>
    public double Grayscale
    {
        get => GetValue(GrayscaleProperty);
        set => SetValue(GrayscaleProperty, value);
    }

    /// <summary>How far the image is converted to sepia, as CSS <c>sepia()</c>, from 0 (unchanged) to 1.</summary>
    public double Sepia
    {
        get => GetValue(SepiaProperty);
        set => SetValue(SepiaProperty, value);
    }

    /// <summary>The hue rotation in degrees, as CSS <c>hue-rotate()</c>.</summary>
    public double HueRotate
    {
        get => GetValue(HueRotateProperty);
        set => SetValue(HueRotateProperty, value);
    }

    /// <summary>How far the colors are inverted, as CSS <c>invert()</c>, from 0 (unchanged) to 1.</summary>
    public double Invert
    {
        get => GetValue(InvertProperty);
        set => SetValue(InvertProperty, value);
    }

    /// <summary>How far luminance is mapped onto <see cref="TintColor"/> (black stays black), from 0 (unchanged) to 1.</summary>
    public double Tint
    {
        get => GetValue(TintProperty);
        set => SetValue(TintProperty, value);
    }

    /// <summary>The color white maps to under <see cref="Tint"/>; defaults to white, a plain grayscale.</summary>
    public Color TintColor
    {
        get => GetValue(TintColorProperty);
        set => SetValue(TintColorProperty, value);
    }

    /// <summary>How far luminance is mapped from <see cref="DuotoneShadow"/> to <see cref="DuotoneHighlight"/>, from 0 (unchanged) to 1.</summary>
    public double Duotone
    {
        get => GetValue(DuotoneProperty);
        set => SetValue(DuotoneProperty, value);
    }

    /// <summary>The color black maps to under <see cref="Duotone"/>; defaults to black.</summary>
    public Color DuotoneShadow
    {
        get => GetValue(DuotoneShadowProperty);
        set => SetValue(DuotoneShadowProperty, value);
    }

    /// <summary>The color white maps to under <see cref="Duotone"/>; defaults to white.</summary>
    public Color DuotoneHighlight
    {
        get => GetValue(DuotoneHighlightProperty);
        set => SetValue(DuotoneHighlightProperty, value);
    }

    /// <summary>How far seeded noise displaces the image's pixels, in DIPs: 0 leaves the image unchanged.</summary>
    public double Ripple
    {
        get => GetValue(RippleProperty);
        set => SetValue(RippleProperty, value);
    }

    /// <summary>The feature size of the <see cref="Ripple"/> noise in DIPs; defaults to 32.</summary>
    public double RippleScale
    {
        get => GetValue(RippleScaleProperty);
        set => SetValue(RippleScaleProperty, value);
    }

    /// <summary>The block size in DIPs the image is pixelated into from its top-left corner: 1 or less leaves the image unchanged.</summary>
    public double Pixelate
    {
        get => GetValue(PixelateProperty);
        set => SetValue(PixelateProperty, value);
    }

    /// <summary>How far the image has dissolved into seeded noise, from 0 (visible) to 1 (gone).</summary>
    public double Dissolve
    {
        get => GetValue(DissolveProperty);
        set => SetValue(DissolveProperty, value);
    }

    /// <summary>The feature size of the <see cref="Dissolve"/> noise in DIPs; defaults to 24.</summary>
    public double DissolveScale
    {
        get => GetValue(DissolveScaleProperty);
        set => SetValue(DissolveScaleProperty, value);
    }

    /// <summary>The width of the <see cref="Dissolve"/> edge as a fraction of its threshold range; defaults to 0.1.</summary>
    public double DissolveSoftness
    {
        get => GetValue(DissolveSoftnessProperty);
        set => SetValue(DissolveSoftnessProperty, value);
    }

    /// <summary>The seed of every noise effect, so the same seed draws the same pattern.</summary>
    public int Seed
    {
        get => GetValue(SeedProperty);
        set => SetValue(SeedProperty, value);
    }

    private readonly List<Raster> _rasters = [];
    private readonly List<(SourceImage Image, double Scaling, bool Used)> _sources = [];
    private bool _sweepPending;
    private Action? _dropUnused;

    internal bool IsFiltering => !ImageEffect.IsIdentity;

    private protected virtual ImageEffect ImageEffect => new(FilterMatrix, Ripple, RippleScale, Pixelate, Dissolve, DissolveScale,
        DissolveSoftness, Seed);

    private ColorMatrix FilterMatrix =>
        Brightness == 1 && Contrast == 1 && Saturate == 1 && Grayscale == 0 && Sepia == 0 && HueRotate == 0 && Tint == 0
        && Duotone == 0 && Invert == 0
            ? ColorMatrix.Identity
            : ColorMatrix.Compose(Brightness, Contrast, Saturate, Grayscale, Sepia, HueRotate, Tint, TintColor, Duotone,
                DuotoneShadow, DuotoneHighlight, Invert);

    /// <summary>The image drawn now; <see cref="Source"/> unless a subclass shows something else.</summary>
    protected virtual IImage? CurrentImage => Source;

    /// <summary>The image the control is sized by; <see cref="CurrentImage"/> unless every frame should size alike.</summary>
    private protected virtual IImage? MeasuredImage => CurrentImage;

    /// <summary>The region of <paramref name="image"/> to draw; the whole image unless a subclass shows part of it.</summary>
    protected virtual Rect SourceRect(IImage image) => new(image.Size);

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (CurrentImage is { } image)
            DrawImage(context, image, SourceRect(image));
    }

    /// <summary>
    /// Draws <paramref name="sourceRect"/> of <paramref name="image"/> through the control's filters and effects, placed by its
    /// <see cref="Stretch"/> within its bounds, so a subclass overriding <see cref="Render"/> can draw images or cells with it.
    /// </summary>
    protected void DrawImage(DrawingContext context, IImage image, Rect sourceRect) =>
        DrawImage(context, image, sourceRect, Stretch, StretchDirection, ImageEffect);

    /// <summary>Draws <paramref name="sourceRect"/> of <paramref name="image"/> placed by <paramref name="stretch"/>; a bitmap <paramref name="owner"/> is retained by the draw.</summary>
    private protected void DrawImage(DrawingContext context, IImage image, Rect sourceRect, Stretch stretch, StretchDirection direction,
        in ImageEffect effect, Raster? owner = null)
    {
        if (Placement(image, sourceRect, stretch, direction) is not var (destination, source, scale))
            return;
        var (bitmap, pixels) = InBitmapPixels(image, source, scale);
        if (bitmap is not null)
        {
            if (effect.IsIdentity)
                context.DrawImage(bitmap, pixels, destination);
            else
                Draw(context, new ImageEffectDrawOperation(bitmap, pixels, destination, effect, owner?.Retain(), SourceFor(bitmap, effect)));
            return;
        }
        if (effect.IsIdentity)
        {
            context.DrawImage(image, source, destination);
            return;
        }
        var raster = Rasterize(image, source, destination.Size);
        Draw(context, new ImageEffectDrawOperation(raster.Bitmap, InPixels(raster.Bitmap, new Rect(destination.Size)), destination, effect,
            raster.Retain(), SourceFor(raster.Bitmap, effect)));
    }

    /// <summary>
    /// <paramref name="sourceRect"/> of <paramref name="image"/> placed by <paramref name="stretch"/>, rasterized when it is not a bitmap, as
    /// the child <paramref name="name"/> of a program, drawn through <paramref name="effect"/>; with the raster or <paramref name="owner"/>
    /// retained for the draw; null when the image or the bounds are empty.
    /// </summary>
    private protected (SourceChild Child, IDisposable? Owner)? ChildOf(string name, IImage image, Rect sourceRect, Stretch stretch,
        StretchDirection direction, in ImageEffect effect, Raster? owner = null)
    {
        if (Placement(image, sourceRect, stretch, direction) is not var (destination, source, scale))
            return null;
        var (bitmap, pixels) = InBitmapPixels(image, source, scale);
        if (bitmap is null)
        {
            owner = Rasterize(image, source, destination.Size);
            (bitmap, pixels) = (owner.Bitmap, InPixels(owner.Bitmap, new Rect(destination.Size)));
        }
        return (new SourceChild(name, Hold(bitmap), pixels, destination, effect.ToFilterChain()), owner?.Retain());
    }

    private (Rect Destination, Rect Source, Vector Scale)? Placement(IImage image, Rect sourceRect, Stretch stretch, StretchDirection direction)
    {
        var (placed, scale) = Place(sourceRect.Size, stretch, direction);
        var destination = placed.Intersect(new Rect(Bounds.Size));
        if (destination.Width <= 0 || destination.Height <= 0)
            return null;
        var source = sourceRect.CenterRect(new Rect(destination.Size / scale));
        // Filtered scaling samples up to half a source pixel past the rect, which would pull in a neighboring sheet cell.
        if (scale != new Vector(1, 1) && sourceRect != new Rect(image.Size))
            source = source.Intersect(Inset(sourceRect));
        return (destination, source, scale);
    }

    // Half a pixel off each side, or less so that a thin part keeps 1/256 of a pixel. That sliver starts at the part's middle, since a
    // CPU raster mixes in a sixteenth of the pixel before for a sample just short of a pixel's center.
    private static Rect Inset(Rect part)
    {
        return part.Deflate(new Thickness(Near(part.Width), Near(part.Height), Far(part.Width), Far(part.Height)));

        static double Near(double length) => Math.Min(length / 2, 0.5);
        static double Far(double length) => Math.Clamp(length / 2 - 1.0 / 256, 0, 0.5);
    }

    private SourceImage? SourceFor(Bitmap bitmap, in ImageEffect effect) => effect.Shader?.Value.IsSource == true ? Hold(bitmap) : null;

    private SourceImage Hold(Bitmap bitmap)
    {
        ScheduleSweep();
        var scaling = RenderScaling;
        for (var i = 0; i < _sources.Count; i++)
        {
            var held = _sources[i];
            if (held.Image.Bitmap != bitmap || held.Scaling != scaling)
                continue;
            _sources[i] = held with { Used = true };
            return held.Image.Retain();
        }
        var image = new SourceImage(bitmap);
        _sources.Add((image, scaling, true));
        return image.Retain();
    }

    private static (Bitmap? Bitmap, Rect Pixels) InBitmapPixels(IImage image, Rect source, Vector scale)
    {
        switch (image)
        {
            case Bitmap bitmap:
                return (bitmap, InPixels(bitmap, source));
            case CroppedBitmap { Source: Bitmap bitmap } cropped:
                var crop = cropped.SourceRect is { Width: 0, Height: 0 } ? new Rect(bitmap.PixelSize.ToSize(1)) : cropped.SourceRect.ToRect(1);
                var inBitmap = InPixels(bitmap, source).Translate(crop.Position);
                return (bitmap, scale != new Vector(1, 1) ? inBitmap.Intersect(Inset(crop)) : inBitmap);
            default:
                return default;
        }
    }

    // Avalonia hands a source rect to Skia as pixels without converting it from the bitmap's DIPs.
    private static Rect InPixels(Bitmap bitmap, Rect dips) => dips * (bitmap.Dpi / 96);

    /// <summary>Where content of <paramref name="size"/> lands when <paramref name="stretch"/> centers it in the bounds, before clipping to them.</summary>
    private protected (Rect Placed, Vector Scale) Place(Size size, Stretch stretch, StretchDirection direction)
    {
        var scale = stretch.CalculateScaling(Bounds.Size, size, direction);
        return (new Rect(Bounds.Size).CenterRect(new Rect(size * scale)), scale);
    }

    /// <summary>How many times a non-bitmap source has been rasterized for filtering.</summary>
    internal int Rasterizations { get; private set; }

    internal int TotalRasterReferences => _rasters.Sum(static r => r.References);

    /// <summary>The source holders the control keeps for source programs.</summary>
    internal IEnumerable<SourceImage> SourceImages => _sources.Select(static s => s.Image);

    private double RenderScaling => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;

    // Rasters and source holders not drawn in a render are dropped once it is over, so every source drawn each frame keeps its own.
    private void ScheduleSweep()
    {
        if (_sweepPending)
            return;
        _sweepPending = true;
        Dispatcher.UIThread.Post(_dropUnused ??= DropUnused);
    }

    private Raster Rasterize(IImage image, Rect source, Size size)
    {
        ScheduleSweep();
        var scaling = RenderScaling;
        foreach (var cached in _rasters)
        {
            if (cached.Image != image || cached.Source != source || cached.Size != size || cached.Scaling != scaling)
                continue;
            cached.Used = true;
            return cached;
        }

        var bitmap = new RenderTargetBitmap(PixelSize.FromSize(size, scaling), new Vector(96, 96) * scaling);
        using (var context = bitmap.CreateDrawingContext())
            context.DrawImage(image, source, new Rect(size));
        if (image is DrawingImage drawing)
            drawing.Invalidated += OnRasterSourceInvalidated;
        Rasterizations++;
        var raster = new Raster(bitmap, image, source, size, scaling) { Used = true };
        _rasters.Add(raster);
        return raster;
    }

    private void DropUnused()
    {
        _sweepPending = false;
        for (var i = _rasters.Count - 1; i >= 0; i--)
        {
            if (_rasters[i].Used)
                _rasters[i].Used = false;
            else
                DropRaster(i);
        }
        for (var i = _sources.Count - 1; i >= 0; i--)
        {
            if (_sources[i].Used)
                _sources[i] = _sources[i] with { Used = false };
            else
                DropSource(i);
        }
    }

    private void DropSource(int index)
    {
        _sources[index].Image.Dispose();
        _sources.RemoveAt(index);
    }

    /// <summary>Renders what the control draws now into a bitmap the size of the control at its render scaling.</summary>
    private protected Raster Snapshot()
    {
        var scaling = RenderScaling;
        var size = Bounds.Size;
        var bitmap = new RenderTargetBitmap(PixelSize.FromSize(size, scaling), new Vector(96, 96) * scaling);
        using (var context = bitmap.CreateDrawingContext())
            Render(context);
        return new Raster(bitmap, bitmap, new Rect(size), size, scaling);
    }

    // An offscreen context renders custom operations synchronously and never disposes them.
    private static void Draw(DrawingContext context, ImageEffectDrawOperation operation)
    {
        context.Custom(operation);
        if (operation.Rendered)
            operation.Dispose();
    }

    private void OnRasterSourceInvalidated(object? sender, EventArgs e)
    {
        for (var i = _rasters.Count - 1; i >= 0; i--)
        {
            if (_rasters[i].Image == sender)
                DropRaster(i);
        }

        InvalidateVisual();
    }

    private void DropRaster(int index)
    {
        var raster = _rasters[index];
        if (raster.Image is DrawingImage drawing)
            drawing.Invalidated -= OnRasterSourceInvalidated;
        raster.Dispose();
        _rasters.RemoveAt(index);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        for (var i = _rasters.Count - 1; i >= 0; i--)
            DropRaster(i);
        for (var i = _sources.Count - 1; i >= 0; i--)
            DropSource(i);
    }

    // Disposed once the control and every draw operation still holding it let go.
    private protected sealed class Raster(RenderTargetBitmap bitmap, IImage image, Rect source, Size size, double scaling) : IDisposable
    {
        private int _references = 1;

        ~Raster() => bitmap.Dispose();

        public RenderTargetBitmap Bitmap => bitmap;
        public IImage Image => image;
        public Rect Source => source;
        public Size Size => size;
        public double Scaling => scaling;
        public bool Used { get; set; }
        public int References => Volatile.Read(ref _references);

        public Raster Retain()
        {
            Interlocked.Increment(ref _references);
            return this;
        }

        // Draw operations are released on the render thread.
        public void Dispose()
        {
            if (Interlocked.Decrement(ref _references) != 0)
                return;
            GC.SuppressFinalize(this);
            bitmap.Dispose();
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize) => LayoutSize(availableSize, StretchDirection);

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize) => LayoutSize(finalSize, StretchDirection.Both);

    private Size LayoutSize(Size available, StretchDirection direction) =>
        MeasuredImage is { } image ? Stretch.CalculateSize(available, SourceRect(image).Size, direction) : default;

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(PrestoImageBase owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override bool IsControlElementCore() => !string.IsNullOrWhiteSpace(GetName());

        protected override bool IsContentElementCore() => IsControlElementCore();
    }
}
