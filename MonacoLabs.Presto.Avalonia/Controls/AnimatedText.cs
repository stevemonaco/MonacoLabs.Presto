using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Rendering;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// Text laid out and drawn as a <see cref="TextBlock"/> would, but with every glyph on a composition visual of its own, so
/// that effects on the characters of a long text cost far less per frame than on the controls a <see cref="TextSplitter"/> makes.
/// </summary>
/// <remarks>
/// <see cref="Glyphs"/>, <see cref="Words"/> and <see cref="Lines"/> exist once the control has been laid out in the visual
/// tree, and are replaced, at most once a frame, after a layout pass that moved the text: a change of the text, of a property that
/// affects layout, or of the width that breaks or places a line elsewhere. Register
/// what animates them with <see cref="AddEffect(Func{AnimatedText, Timer})"/>, which runs again over the new ones until
/// <see cref="RemoveEffect(Func{AnimatedText, Timer})"/>. Unlike a
/// <see cref="TextBlock"/> it does not clip to its bounds, so glyphs may leave them.
/// </remarks>
public sealed class AnimatedText : Control, ICustomHitTest
{
    /// <inheritdoc cref="TextBlock.TextProperty"/>
    public static readonly StyledProperty<string?> TextProperty = TextBlock.TextProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextElement.FontFamilyProperty"/>
    public static readonly StyledProperty<FontFamily> FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextElement.FontSizeProperty"/>
    public static readonly StyledProperty<double> FontSizeProperty = TextElement.FontSizeProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextElement.FontStyleProperty"/>
    public static readonly StyledProperty<FontStyle> FontStyleProperty = TextElement.FontStyleProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextElement.FontWeightProperty"/>
    public static readonly StyledProperty<FontWeight> FontWeightProperty = TextElement.FontWeightProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextElement.FontStretchProperty"/>
    public static readonly StyledProperty<FontStretch> FontStretchProperty = TextElement.FontStretchProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextElement.FontVariationsProperty"/>
    public static readonly StyledProperty<FontVariationSettings?> FontVariationsProperty = TextElement.FontVariationsProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextElement.FontFeaturesProperty"/>
    public static readonly StyledProperty<FontFeatureCollection?> FontFeaturesProperty = TextElement.FontFeaturesProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextElement.LetterSpacingProperty"/>
    public static readonly StyledProperty<double> LetterSpacingProperty = TextElement.LetterSpacingProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextElement.ForegroundProperty"/>
    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextBlock.LineHeightProperty"/>
    public static readonly StyledProperty<double> LineHeightProperty = TextBlock.LineHeightProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextBlock.TextWrappingProperty"/>
    public static readonly StyledProperty<TextWrapping> TextWrappingProperty = TextBlock.TextWrappingProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextBlock.TextAlignmentProperty"/>
    public static readonly StyledProperty<TextAlignment> TextAlignmentProperty = TextBlock.TextAlignmentProperty.AddOwner<AnimatedText>();

    /// <inheritdoc cref="TextBlock.PaddingProperty"/>
    public static readonly StyledProperty<Thickness> PaddingProperty = TextBlock.PaddingProperty.AddOwner<AnimatedText>();

    internal readonly PieceEffects<AnimatedText> _effects;
    private readonly Action<TimeSpan> _frameStarted;
    private readonly TextRunCache _shaped = new();
    private readonly List<GlyphPiece> _redrawn = [];
    private GlyphChanges? _changes;
    private CompositionCustomVisual? _root;
    private Action? _unfollow;
    private bool _recolored = true;
    private TextLayout? _next;
    private Placement _nextPlacement;
    private Placement? _placement;
    private bool _replacedThisFrame;
    private bool _deferred;

    static AnimatedText() =>
        AffectsMeasure<AnimatedText>(
            TextProperty, FontFamilyProperty, FontSizeProperty, FontStyleProperty, FontWeightProperty, FontStretchProperty, FontVariationsProperty,
            FontFeaturesProperty, LetterSpacingProperty, LineHeightProperty, TextWrappingProperty, TextAlignmentProperty, PaddingProperty, FlowDirectionProperty);

    /// <summary>Creates a control with no text.</summary>
    public AnimatedText()
    {
        PrestoAvalonia.EnsureInitialized();
        _effects = new PieceEffects<AnimatedText>(this);
        _frameStarted = HandleFrameStarted;
    }

    /// <inheritdoc cref="TextBlock.Text"/>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontFamily"/>
    public FontFamily FontFamily
    {
        get => GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontSize"/>
    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontStyle"/>
    public FontStyle FontStyle
    {
        get => GetValue(FontStyleProperty);
        set => SetValue(FontStyleProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontWeight"/>
    public FontWeight FontWeight
    {
        get => GetValue(FontWeightProperty);
        set => SetValue(FontWeightProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontStretch"/>
    public FontStretch FontStretch
    {
        get => GetValue(FontStretchProperty);
        set => SetValue(FontStretchProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontVariations"/>
    public FontVariationSettings? FontVariations
    {
        get => GetValue(FontVariationsProperty);
        set => SetValue(FontVariationsProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontFeatures"/>
    public FontFeatureCollection? FontFeatures
    {
        get => GetValue(FontFeaturesProperty);
        set => SetValue(FontFeaturesProperty, value);
    }

    /// <inheritdoc cref="TextBlock.LetterSpacing"/>
    public double LetterSpacing
    {
        get => GetValue(LetterSpacingProperty);
        set => SetValue(LetterSpacingProperty, value);
    }

    /// <inheritdoc cref="TextBlock.Foreground"/>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <inheritdoc cref="TextBlock.LineHeight"/>
    public double LineHeight
    {
        get => GetValue(LineHeightProperty);
        set => SetValue(LineHeightProperty, value);
    }

    /// <inheritdoc cref="TextBlock.TextWrapping"/>
    public TextWrapping TextWrapping
    {
        get => GetValue(TextWrappingProperty);
        set => SetValue(TextWrappingProperty, value);
    }

    /// <inheritdoc cref="TextBlock.TextAlignment"/>
    public TextAlignment TextAlignment
    {
        get => GetValue(TextAlignmentProperty);
        set => SetValue(TextAlignmentProperty, value);
    }

    /// <inheritdoc cref="TextBlock.Padding"/>
    public Thickness Padding
    {
        get => GetValue(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    /// <summary>The glyph clusters in reading order, without whitespace.</summary>
    public IReadOnlyList<GlyphPiece> Glyphs { get; private set; } = [];

    /// <summary>The runs of non-whitespace in reading order, one per line for a word broken across lines.</summary>
    public IReadOnlyList<GlyphPiece> Words { get; private set; } = [];

    /// <summary>The laid-out lines from the top, blank ones included.</summary>
    public IReadOnlyList<GlyphPiece> Lines { get; private set; } = [];

    /// <summary><see cref="Foreground"/> as the render thread draws it; the last one while an inherited one plays on the compositor, whose brush glyphs cannot draw.</summary>
    internal IImmutableBrush? Brush
    {
        get
        {
            if (_recolored)
                (_recolored, field) = (false, Foreground is CompositionBrush ? field : Immutable(Foreground));
            return field;
        }
    }

    /// <summary>Clips each line to its <see cref="GlyphPiece.Slot"/>, which stays where it is while the line moves behind it.</summary>
    internal bool MasksLines
    {
        get;
        set
        {
            field = value;
            if (_root is not null)
                Mask();
        }
    }

    /// <summary>Text is not mirrored by a right-to-left <see cref="Visual.FlowDirection"/>, which its layout follows instead.</summary>
    protected override bool BypassFlowDirectionPolicies => true;

    /// <summary>
    /// Registers <paramref name="effect"/> over the glyphs, running it at once when they already exist and again after
    /// every time they are replaced.
    /// </summary>
    /// <param name="effect">Returns what to undo before the next run, or null when there is nothing to undo.</param>
    public AnimatedText AddEffect(Func<AnimatedText, Action?> effect)
    {
        _effects.Add(effect, _placement is not null);
        return this;
    }

    /// <summary>
    /// Registers <paramref name="effect"/> the same way, handing the playback position of the timer it returns to the one
    /// its next run creates.
    /// </summary>
    public AnimatedText AddEffect(Func<AnimatedText, Timer> effect)
    {
        _effects.Add(effect, Utils.KeepTime(effect), _placement is not null);
        return this;
    }

    /// <summary>
    /// Registers <paramref name="effect"/> the same way, handing the time the animation it returns has reached, on either thread, to the
    /// one its next run creates.
    /// </summary>
    public AnimatedText AddEffect(Func<AnimatedText, ThreadedAnimation> effect)
    {
        _effects.Add(effect, ThreadedAnimation.KeepTime(effect), _placement is not null);
        return this;
    }

    /// <summary>Forgets the effect registered with <paramref name="effect"/> and runs the undo its current run returned.</summary>
    public AnimatedText RemoveEffect(Func<AnimatedText, Action?> effect)
    {
        _effects.Undo(effect);
        return this;
    }

    /// <summary>Forgets the effect registered with <paramref name="effect"/> and reverts the timer its current run returned.</summary>
    public AnimatedText RemoveEffect(Func<AnimatedText, Timer> effect)
    {
        _effects.Undo(effect);
        return this;
    }

    /// <summary>Forgets the effect registered with <paramref name="effect"/> and reverts the animation its current run returned.</summary>
    public AnimatedText RemoveEffect(Func<AnimatedText, ThreadedAnimation> effect)
    {
        _effects.Undo(effect);
        return this;
    }

    /// <summary>The glyph whose <see cref="GlyphPiece.Slot"/> holds <paramref name="point"/> in the control's coordinates, or null.</summary>
    public GlyphPiece? GlyphAt(Point point) => Glyphs.FirstOrDefault(glyph => glyph.Slot.Contains(point));

    /// <summary>Draws the text, each piece where its members put it, into a bitmap or visual brush, which show no composition visuals.</summary>
    public override void Render(DrawingContext context)
    {
        // Avalonia draws a control into those inside the transforms it has pushed, but gives the compositor a bare context.
        var pushed = context.PushTransform(Matrix.Identity);
        var composed = Depth(ref pushed) == 1;
        pushed.Dispose();
        if (composed)
            return;

        foreach (var line in Lines)
        {
            using (MasksLines ? context.PushClip(line.Slot) : default(DrawingContext.PushedState?))
                line.Draw(context);
        }
    }

    /// <summary>Draws <paramref name="glyph"/> again with the others of this frame.</summary>
    internal void Redraw(GlyphPiece glyph)
    {
        if (_redrawn.Count == 0)
        {
            if (_changes?.TryReuse() != true)
                _changes = new GlyphChanges();
            // Filled once the frame's writes are done, by a callback of the commit that carries the message: one sent from there would wait for the next.
            _root!.SendHandlerMessage((Action)_changes.Apply);
            _root.Compositor.RequestCompositionUpdate(Fill);
        }
        _redrawn.Add(glyph);
    }

    bool ICustomHitTest.HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        _shaped.Invalidate();
        var padding = RoundedPadding();
        using var layout = Shape(Typography(), availableSize.Deflate(padding), TextAlignment.Left);
        return new Size(layout.WidthIncludingTrailingWhitespace, layout.Height).Inflate(padding);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var padding = RoundedPadding();
        var constraint = finalSize.Deflate(padding);
        var typography = Typography();
        var layout = Shape(typography, constraint, TextAlignment);
        var top = padding.Top + TextPieceLayouts.TopOf(layout, finalSize.Height, VerticalAlignment);

        _next?.Dispose();
        _next = layout;
        // Only a justified line spreads its glyphs with the width; any other moves no glyph while its line keeps its text and start.
        var width = TextAlignment == TextAlignment.Justify ? constraint.Width : 0;
        _nextPlacement = new Placement(typography, TextWrapping, TextAlignment, width, LineBreaks.Of(layout), new Point(padding.Left, top));
        LayoutUpdated -= HandleLayoutUpdated;
        LayoutUpdated += HandleLayoutUpdated;
        return finalSize;
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _root = ElementComposition.GetElementVisual(this)!.Compositor.CreateCustomVisual(new GlyphRootHandler());
        _root.ClipToBounds = false;
        ElementComposition.SetElementChildVisual(this, _root);
        Follow(Foreground);
        ShowPieces();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        ElementComposition.SetElementChildVisual(this, null);
        _root = null;
        HidePieces();
        Follow(null);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ForegroundProperty)
            return;
        Follow(_root is null ? null : Foreground);
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private void HandleLayoutUpdated(object? sender, EventArgs e)
    {
        // Another handler of the same layout pass has removed the control.
        if (_root is null)
            return;
        LayoutUpdated -= HandleLayoutUpdated;
        _deferred = false;
        if (_nextPlacement == _placement)
        {
            _next!.Dispose();
            _next = null;
        }
        // A window resized by dragging lays out once per mouse move, which can outpace the frames.
        else if (_replacedThisFrame)
        {
            _deferred = true;
        }
        else
        {
            Replace(_root);
        }
    }

    private void HandleFrameStarted(TimeSpan _)
    {
        _replacedThisFrame = false;
        if (_deferred && _root is { } root && _next is not null)
            Replace(root);
    }

    private void Replace(CompositionCustomVisual root)
    {
        using var layout = _next!;
        _next = null;
        _deferred = false;
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            _replacedThisFrame = true;
            top.RequestAnimationFrame(_frameStarted);
        }

        _effects.Clean();
        var replaced = Glyphs;
        root.SendHandlerMessage(() =>
        {
            foreach (var glyph in replaced)
                glyph.Drawing!.Dispose();
        });
        root.Children.RemoveAll();
        HidePieces();
        _placement = _nextPlacement;
        (Glyphs, Words, Lines) = GlyphCutter.Cut(this, _nextPlacement.Typography.Text, layout, _nextPlacement.Origin);
        ShowPieces();
        _effects.Run();
    }

    private void ShowPieces()
    {
        foreach (var line in Lines)
        {
            var mask = _root!.Compositor.CreateContainerVisual();
            _root.Children.Add(mask);
            line.Show(mask);
        }
        Mask();
    }

    // An animation of the foreground recolors one brush in place, which raises no change of the property.
    private void Follow(IBrush? brush)
    {
        _unfollow?.Invoke();
        _unfollow = null;
        Recolor();
        if (brush is not Brush followed)
            return;

        var stops = (followed as GradientBrush)?.GradientStops;
        AvaloniaObject[] parts = [followed, .. stops ?? []];
        foreach (var part in parts)
            part.PropertyChanged += HandleBrushChanged;
        if (stops is not null)
            stops.CollectionChanged += HandleStopsChanged;
        _unfollow = () =>
        {
            foreach (var part in parts)
                part.PropertyChanged -= HandleBrushChanged;
            if (stops is not null)
                stops.CollectionChanged -= HandleStopsChanged;
        };
    }

    private void HandleBrushChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == GradientBrush.GradientStopsProperty)
            Follow(Foreground);
        else
            Recolor();
    }

    private void HandleStopsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Follow(Foreground);

    private void Recolor()
    {
        // Until something has read the brush again, the glyphs that draw it are already queued.
        if (_recolored)
            return;
        _recolored = true;
        foreach (var line in Lines)
            line.Redraw();
    }

    private void HidePieces()
    {
        var playing = new HashSet<GlyphTracks>();
        foreach (var line in Lines)
            line.Hide(playing);
        foreach (var tracks in playing)
            tracks.Hidden();
    }

    private void Mask()
    {
        foreach (var line in Lines)
        {
            var mask = _root!.Children[line.Index];
            mask.ClipToBounds = MasksLines;
            mask.Size = new Vector(line.Slot.Width, line.Slot.Height);
            mask.Offset = MasksLines ? new Vector3D(line.Slot.X, line.Slot.Y, 0) : default;
            line.Visual!.Offset = -mask.Offset;
        }
    }

    private void Fill()
    {
        foreach (var glyph in _redrawn)
            glyph.AddTo(_changes!);
        _redrawn.Clear();
    }

    /// <summary><paramref name="brush"/> as the render thread can draw it; null for one that has no immutable form, such as a visual brush.</summary>
    internal static IImmutableBrush? Immutable(IBrush? brush) =>
        brush is IImmutableBrush or SolidColorBrush or GradientBrush or ImageBrush ? brush.ToImmutable() : null;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_level")]
    private static extern ref int Depth(ref DrawingContext.PushedState state);

    private TextPieceLayouts.Key Typography() =>
        new(Text ?? "", new Typeface(FontFamily, FontStyle, FontWeight, FontStretch, FontVariations), FontSize, null, null, FontFeatures, LetterSpacing,
            LineHeight, 0, FlowDirection);

    private Thickness RoundedPadding() =>
        UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(Padding, LayoutHelper.GetLayoutScale(this)) : Padding;

    private TextLayout Shape(TextPieceLayouts.Key typography, Size constraint, TextAlignment alignment) =>
        TextPieceLayouts.Create(typography, alignment, TextWrapping, constraint.Width, constraint.Height, _shaped);

    // The pieces are replaced when any of this changes.
    private readonly record struct Placement(
        TextPieceLayouts.Key Typography, TextWrapping Wrapping, TextAlignment Alignment, double Width, LineBreaks Lines, Point Origin);

    /// <summary>Where each laid-out line starts in the text and across the control.</summary>
    private sealed class LineBreaks : IEquatable<LineBreaks>
    {
        private readonly (int Start, int Length, double Offset)[] _lines;

        private LineBreaks((int, int, double)[] lines) => _lines = lines;

        public static LineBreaks Of(TextLayout layout)
        {
            var lines = new (int, int, double)[layout.TextLines.Count];
            for (var i = 0; i < lines.Length; i++)
            {
                var line = layout.TextLines[i];
                lines[i] = (line.FirstTextSourceIndex, line.Length, line.Start);
            }
            return new LineBreaks(lines);
        }

        public bool Equals(LineBreaks? other) => other is not null && _lines.AsSpan().SequenceEqual(other._lines);

        public override bool Equals(object? obj) => Equals(obj as LineBreaks);

        public override int GetHashCode() => _lines.Length;
    }

    private sealed class Peer(AnimatedText owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string? GetNameCore() => owner.Text;
    }
}
