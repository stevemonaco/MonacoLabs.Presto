using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Text;

/// <summary>
/// A <see cref="TextBlock"/>'s text taken apart into per-line, per-word and
/// per-character pieces that are animated individually. The pieces are <see cref="Control"/>s laid out inside the block
/// itself, one row per wrapped line, with the text in <see cref="TextPiece"/>s, and the split is redone whenever the
/// block's width changes.
/// </summary>
/// <remarks>
/// anime.js's <c>clone</c> and <c>debug</c> options and its HTML templates have no counterpart; the piece tree is built from
/// <see cref="SplitPieceParams"/> instead. Only the block's plain text is split, so inline formatting is not preserved,
/// and the text is left to automation through <see cref="AutomationProperties.NameProperty"/> on the block where
/// anime.js leaves a visually hidden copy. While split, the block's <see cref="Visual.ClipToBounds"/> is off so pieces
/// animated past its edges stay visible.
/// <para>
/// Text pieces inherit the block's font settings and foreground; being <see cref="TextPiece"/>s, they are not reached by
/// an app-wide <c>TextBlock</c> style, only by styles that target them. The block splits again when one of its font
/// settings or its <see cref="FlowDirection"/> changes.
/// </para>
/// </remarks>
public sealed class TextSplitter : IRevertible, IReleasable
{
    private const double ResizeDebounce = 150;
    private const string Nbsp = " ";

    private static readonly AvaloniaProperty[] Typography =
    [
        TextBlock.FontFamilyProperty, TextBlock.FontSizeProperty, TextBlock.FontStyleProperty, TextBlock.FontWeightProperty,
        TextBlock.FontStretchProperty, TextBlock.LetterSpacingProperty, TextBlock.FontFeaturesProperty, TextBlock.FontVariationsProperty,
        Visual.FlowDirectionProperty,
    ];

    private readonly TextBlock _host;
    private readonly SplitTextParams _parameters;
    private string _text = "";
    private readonly Timer _resize;
    private readonly PieceEffects<TextSplitter> _effects;
    private readonly List<Control> _lines = [];
    private readonly List<Control> _words = [];
    private readonly List<Control> _chars = [];
    private readonly object?[] _typography = new object?[Typography.Length];
    // The text and outline pieces of the row being built, in reading order, with the direction each is shaped in.
    private readonly List<(Control Piece, string Text, FlowDirection Direction)> _row = [];
    // The width of a text piece's text shaped alone in the block's typography, for the current split.
    private readonly Dictionary<(string Text, FlowDirection Direction), double> _widths = [];
    private ShapedChar[] _shaped = [];
    private StackPanel? _root;
    private TextPieceLayouts _layouts = new();
    private IDisposable? _unclip;
    private IDisposable? _lineHeightCover;
    private double _hostLineHeight = double.NaN;
    private double _width;
    private bool _ready;
    private bool _writing;
    private bool _typographyCheck;
    private bool _reverted;

    internal TextSplitter(TextBlock host, SplitTextParams parameters)
    {
        if (parameters is { Outlines: true, Chars: null })
            throw new ArgumentException("Outlines requires Chars.", nameof(parameters));
        Engine.Current.CurrentScope?.Register(this);
        _host = host;
        _parameters = parameters;
        _effects = new PieceEffects<TextSplitter>(this);
        using var origin = PrestoDiagnostics.Origin("TextSplitter");
        _resize = Presto.CreateTimer(new TimerParams
        {
            Duration = ResizeDebounce * Globals.TimeScale,
            Autoplay = false,
            OnComplete = _ =>
            {
                if (_host.Bounds.Width != _width)
                    Resplit();
            },
        });

        host.SizeChanged += HandleSizeChanged;
        host.PropertyChanged += HandleHostChanged;
        host.AttachedToVisualTree += HandleAttached;
        if (host.Bounds.Width > 0)
            Split();
    }

    /// <summary>
    /// Upstream's <c>data-line</c>: the index of the wrapped line a line, word or character piece sits on, set when the
    /// piece is created so it can be read inside an effect.
    /// </summary>
    public static readonly AttachedProperty<int> LineIndexProperty =
        AvaloniaProperty.RegisterAttached<TextSplitter, Control, int>("LineIndex");

    internal static readonly AttachedProperty<int> IndexInLineProperty =
        AvaloniaProperty.RegisterAttached<TextSplitter, Control, int>("IndexInLine");

    /// <summary>The <see cref="LineHeight"/> of a control standing in for a piece, such as an exit ghost.</summary>
    internal static readonly AttachedProperty<double> LineHeightProperty =
        AvaloniaProperty.RegisterAttached<TextSplitter, Control, double>("LineHeight");

    private static readonly AttachedProperty<string?> GraphemeProperty =
        AvaloniaProperty.RegisterAttached<TextSplitter, Control, string?>("Grapheme");

    // A path given a right-to-left FlowDirection would be mirrored.
    private static readonly AttachedProperty<FlowDirection> DirectionProperty =
        AvaloniaProperty.RegisterAttached<TextSplitter, Control, FlowDirection>("Direction");

    private static readonly AttachedProperty<GlyphContours?> ContoursProperty =
        AvaloniaProperty.RegisterAttached<TextSplitter, Control, GlyphContours?>("Contours");

    private static readonly AttachedProperty<TextSplitter?> SplitProperty =
        AvaloniaProperty.RegisterAttached<TextSplitter, TextBlock, TextSplitter?>("Split");

    private static readonly AttachedProperty<TextSplitter?> OwnerProperty =
        AvaloniaProperty.RegisterAttached<TextSplitter, Control, TextSplitter?>("Owner");

    static TextSplitter() =>
        TextElement.FontVariationsProperty.Changed.AddClassHandler<Path>(static (piece, _) =>
        {
            if (piece.GetValue(OwnerProperty) is { } splitter && piece.GetValue(GraphemeProperty) is { } text)
                splitter.Draw(piece, text, piece.GetValue(DirectionProperty), piece.GetValue(TextElement.FontVariationsProperty));
        });

    /// <summary>The line pieces, empty unless <see cref="SplitTextParams.Lines"/> is set.</summary>
    public IReadOnlyList<Control> Lines => _lines;

    /// <summary>The word pieces, empty unless <see cref="SplitTextParams.Words"/> is set.</summary>
    public IReadOnlyList<Control> Words => _words;

    /// <summary>The character pieces, empty unless <see cref="SplitTextParams.Chars"/> is set.</summary>
    public IReadOnlyList<Control> Chars => _chars;

    /// <summary>The height of one line of the block's text, measured before the pieces are laid out.</summary>
    public double LineHeight { get; private set; }

    /// <summary>The text the block is split from: its text at creation or the last one set on it from outside since.</summary>
    internal string Text => _text;

    /// <summary>When set, runs in place of splitting again after a change of the block's text, typography or width; <see cref="Refresh"/> still splits.</summary>
    internal Action? InsteadOfResplit { get; set; }

    /// <summary>The index of the wrapped line <paramref name="piece"/> sits on.</summary>
    public static int GetLineIndex(Control piece) => piece.GetValue(LineIndexProperty);

    /// <summary>
    /// A delay for split pieces, or the pieces of a <see cref="Controls.AnimatedText"/>, of one kind: <paramref name="start"/> plus the piece's line index times
    /// <paramref name="lineStep"/> plus its position among that line's pieces times <paramref name="pieceStep"/>.
    /// </summary>
    public static FunctionValue StaggerByLine(double lineStep, double pieceStep = 0, double? start = null)
    {
        var offset = start ?? 0;
        return (target, _, _) => target switch
        {
            Control piece => offset + (GetLineIndex(piece) * lineStep) + (piece.GetValue(IndexInLineProperty) * pieceStep),
            GlyphPiece piece => offset + (piece.LineIndex * lineStep) + (piece.IndexInLine * pieceStep),
            _ => offset,
        };
    }

    /// <summary>The <see cref="LineHeight"/> of the split <paramref name="piece"/> belongs to, or 0 when it is not a split piece.</summary>
    public static double LineHeightOf(Control piece) => piece.GetValue(OwnerProperty)?.LineHeight ?? piece.GetValue(LineHeightProperty);

    /// <summary>The height of the first line of the <see cref="Controls.AnimatedText"/> <paramref name="piece"/> belongs to.</summary>
    public static double LineHeightOf(GlyphPiece piece) => piece.Owner.Lines[0].Slot.Height;

    /// <summary>The text a character piece stands for, an outline piece's included.</summary>
    internal static string GraphemeOf(Control piece) => piece is TextPiece text ? text.Text : piece.GetValue(GraphemeProperty)!;

    /// <summary>The flattened outline an outline piece draws, or null for any other control.</summary>
    internal static GlyphContours? ContoursOf(Control piece) => piece.GetValue(ContoursProperty);

    /// <summary>The splitter <paramref name="block"/> is split by, or null when it is not split.</summary>
    internal static TextSplitter? Of(TextBlock block) => block.GetValue(SplitProperty);

    /// <summary>
    /// The layout box of <paramref name="piece"/> in the block's coordinates, where it is drawn under either
    /// <see cref="FlowDirection"/>, ignoring render transforms; valid from the first effect of the split.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="piece"/> is not a line, word or character of the current split.</exception>
    public Rect SlotOf(Control piece)
    {
        if (!_lines.Contains(piece) && !_words.Contains(piece) && !_chars.Contains(piece))
            throw new ArgumentException("The control is not a piece of this split.", nameof(piece));
        return UncheckedSlotOf(piece);
    }

    /// <summary><see cref="SlotOf"/> for a caller that already holds a piece of the current split.</summary>
    internal Rect UncheckedSlotOf(Control piece)
    {
        var offset = default(Point);
        for (Visual visual = piece; visual != _root; visual = visual.GetVisualParent()!)
            offset += visual.Bounds.Position;
        return new Rect(offset + _root!.Bounds.Position, piece.Bounds.Size);
    }

    /// <summary>
    /// Registers <paramref name="effect"/> over the pieces, running it at once when they already exist and again after
    /// every re-split.
    /// </summary>
    /// <param name="effect">Returns what to undo before the next run, or null when there is nothing to undo.</param>
    /// <remarks>
    /// A timeline captures its children's targets when they are added, so an effect that builds one over the pieces
    /// builds all of it here and returns it through the <see cref="Timer"/> overload, whose <see cref="Utils.KeepTime"/>
    /// hands the playhead on to the next one.
    /// </remarks>
    public TextSplitter AddEffect(Func<TextSplitter, Action?> effect)
    {
        _effects.Add(effect, _ready);
        return this;
    }

    /// <summary>
    /// Registers <paramref name="effect"/> the same way, handing the playback position of the timer it returns to the one
    /// the next re-split creates and reverting the last of them with the splitter.
    /// </summary>
    public TextSplitter AddEffect(Func<TextSplitter, Timer> effect)
    {
        _effects.Add(effect, Utils.KeepTime(effect), _ready);
        return this;
    }

    /// <summary>Forgets the effect registered with <paramref name="effect"/> and runs the undo its current run returned.</summary>
    public TextSplitter RemoveEffect(Func<TextSplitter, Action?> effect)
    {
        _effects.Undo(effect);
        return this;
    }

    /// <summary>Forgets the effect registered with <paramref name="effect"/> and reverts the timer its current run returned.</summary>
    public TextSplitter RemoveEffect(Func<TextSplitter, Timer> effect)
    {
        _effects.Undo(effect);
        return this;
    }

    /// <summary>Splits the text again at the current width, running the effect cleanups first and the effects after.</summary>
    public TextSplitter Refresh()
    {
        Split();
        Scope.Revived(this);
        return this;
    }

    /// <summary>Runs the effect cleanups and puts the block's current text back, leaving it whole; does nothing once reverted.</summary>
    public TextSplitter Revert()
    {
        if (_reverted)
            return this;
        _reverted = true;
        _host.SizeChanged -= HandleSizeChanged;
        _host.PropertyChanged -= HandleHostChanged;
        _host.AttachedToVisualTree -= HandleAttached;
        _resize.Revert();
        _effects.Clean(reverting: true);
        _lines.Clear();
        _words.Clear();
        _chars.Clear();
        // Before its first split the block is not this splitter's: it may hold another one's pieces.
        if (!_ready)
            return this;
        _ready = false;
        _host.Inlines = null;
        _host.SetCurrentValue(TextBlock.TextProperty, _text);
        _host.ClearValue(AutomationProperties.NameProperty);
        _host.ClearValue(SplitProperty);
        _unclip?.Dispose();
        _unclip = null;
        _lineHeightCover?.Dispose();
        _lineHeightCover = null;
        _width = 0;
        return this;
    }

    void IRevertible.Revert() => Revert();

    bool IReleasable.IsReleased => _reverted;

    private void HandleSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width == _width)
            return;
        if (_ready)
            _resize.Restart();
        else
            Split();
    }

    private void HandleHostChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (Array.IndexOf(Typography, e.Property) >= 0)
            CheckTypographySoon();
        if (e.Property != TextBlock.TextProperty || _writing || !_ready)
            return;
        _text = _host.Text ?? "";
        Resplit();
    }

    private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs e) => CheckTypographySoon();

    // Deferred because a block moved out of the tree and back loses its inherited and style values and regains them.
    private void CheckTypographySoon()
    {
        if (!_ready || _typographyCheck)
            return;
        _typographyCheck = true;
        Dispatcher.UIThread.Post(() =>
        {
            _typographyCheck = false;
            if (_ready && _host.IsAttachedToVisualTree() && TypographyChanged())
                Resplit();
        });
    }

    private bool TypographyChanged()
    {
        for (var i = 0; i < Typography.Length; i++)
        {
            if (!Equals(_host.GetValue(Typography[i]), _typography[i]))
                return true;
        }
        return false;
    }

    private void Resplit()
    {
        if (InsteadOfResplit is { } instead)
            instead();
        else
            Split();
    }

    private void Split()
    {
        if (!_ready)
        {
            Of(_host)?.Revert();
            _text = _host.Text ?? "";
        }
        _reverted = false;
        _effects.Clean();
        _lines.Clear();
        _words.Clear();
        _chars.Clear();

        _width = _host.Bounds.Width;
        _layouts = new TextPieceLayouts();
        _widths.Clear();
        for (var i = 0; i < Typography.Length; i++)
            _typography[i] = _host.GetValue(Typography[i]);
        // The host's line height would be forced on the one line holding every row, so the text pieces take it instead.
        _lineHeightCover?.Dispose();
        _hostLineHeight = _host.LineHeight;
        _lineHeightCover = double.IsNaN(_hostLineHeight) ? null : _host.SetValue(TextBlock.LineHeightProperty, double.NaN, BindingPriority.Animation);
        // Without this every piece is snapped to a whole pixel and a line ends up wider than the text it was measured from.
        var root = _root = new StackPanel { UseLayoutRounding = false, FlowDirection = FlowDirection.LeftToRight };
        var lines = MeasureLines(out var baseline);
        var padding = _host.Padding;
        var alignment = AlignmentFactor();
        // An embedded control sits on the baseline by its bottom edge, which would add a descent below the last line.
        TextBlock.SetBaselineOffset(root, baseline);
        for (var i = 0; i < lines.Count; i++)
        {
            _row.Clear();
            var line = BuildLine(lines[i], i);
            if (alignment != 0 || _host.FlowDirection == FlowDirection.RightToLeft)
                AlignRow(line, lines[i], alignment, _width - padding.Left - padding.Right);
            root.Children.Add(line);
            Kern();
        }

        _writing = true;
        _host.SetCurrentValue(TextBlock.TextProperty, null);
        _writing = false;
        _host.Inlines = [new InlineUIContainer(root)];
        AutomationProperties.SetName(_host, _text);
        // Above local priority so a local or style value is never overwritten, only covered until Revert.
        _unclip ??= _host.SetValue(Visual.ClipToBoundsProperty, false, BindingPriority.Animation);
        _host.SetValue(SplitProperty, this);
        // Laid out where the host's arrange will put it, so slots exist before the host's next layout pass.
        root.Measure(Size.Infinity);
        var free = Math.Max(0, _width - root.DesiredSize.Width - padding.Left - padding.Right);
        root.Arrange(new Rect(new Point(padding.Left + free * alignment, padding.Top), root.DesiredSize));
        _ready = true;

        _effects.Run();
    }

    private void AlignRow(Control row, TextLine line, double alignment, double width)
    {
        row.HorizontalAlignment = alignment switch
        {
            0 => HorizontalAlignment.Left,
            1 => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center,
        };
        // Avalonia keeps the space a wrapped line ends with inside the block: on the left of a right-to-left line, else on the right.
        var space = line.WidthIncludingTrailingWhitespace - line.Width;
        var room = Math.Max(0, width - line.Width);
        var shift = 0d;
        if (_host.FlowDirection == FlowDirection.RightToLeft)
            shift = Math.Max(0, space - alignment * room);
        else if (alignment == 1)
            shift = -Math.Min(space, room);
        row.Margin = new Thickness(shift, 0, -shift, 0);
    }

    // Mirrors how Avalonia's TextLine offsets a line inside its paragraph.
    private double AlignmentFactor()
    {
        var rtl = _host.FlowDirection == FlowDirection.RightToLeft;
        return _host.TextAlignment switch
        {
            TextAlignment.Center => 0.5,
            TextAlignment.Right => 1,
            TextAlignment.Left => 0,
            TextAlignment.End => rtl ? 0 : 1,
            _ => rtl ? 1 : 0,
        };
    }

    private List<TextLine> MeasureLines(out double baseline)
    {
        // Measured on a copy: the host's own layout holds the pieces by the time of a re-split.
        var measure = Copy(_text);
        measure.TextWrapping = _host.TextWrapping;
        measure.Padding = _host.Padding;
        measure.LineHeight = _hostLineHeight;
        measure.Measure(new Size(_width, double.PositiveInfinity));
        LineHeight = measure.TextLayout.TextLines[0].Height;
        baseline = measure.TextLayout.TextLines[0].Baseline;

        // Past the end of the text there is only the empty line after its last line break.
        return [.. measure.TextLayout.TextLines.Where(line => line.FirstTextSourceIndex < _text.Length)];
    }

    private TextBlock Copy(string text) => MatchTypography(new TextBlock { Text = text, UseLayoutRounding = false });

    // The measuring copy is outside the tree, so it inherits nothing from the host.
    private TextBlock MatchTypography(TextBlock block)
    {
        for (var i = 0; i < Typography.Length; i++)
            block.SetValue(Typography[i], _typography[i]);
        return block;
    }

    private Control BuildLine(TextLine source, int index)
    {
        // The last line's Length counts the layout's paragraph terminator, which is not part of the text.
        var text = _text.Substring(source.FirstTextSourceIndex, Math.Min(source.Length, _text.Length - source.FirstTextSourceIndex)).TrimEnd();
        var line = _parameters.Words == null && _parameters.Chars == null ? Piece(text, _host.FlowDirection) : BuildWords(source, text, index);
        return _parameters.Lines is { } parameters ? Decorate(line, parameters, _lines, index) : line;
    }

    private Control BuildWords(TextLine source, string text, int line)
    {
        var tokens = Tokenize(text);
        if (_parameters.IncludeSpaces)
        {
            tokens.RemoveAll(token => char.IsWhiteSpace(token[0]));
            for (var i = 0; i < tokens.Count - 1; i++)
                tokens[i] += Nbsp;
            text = string.Concat(tokens);
            using var layout = TextPieceLayouts.Create(ShapingKey(text, _host.FlowDirection));
            _shaped = Shape(layout.TextLines[0], text);
        }
        else
        {
            _shaped = Shape(source, text);
        }
        var start = 0;
        var children = new List<(double Left, Control Child)>();
        foreach (var token in tokens)
        {
            var (left, direction) = PlaceOf(start, _parameters.IncludeSpaces ? token.TrimEnd().Length : token.Length);
            children.Add((left, char.IsWhiteSpace(token[0]) ? Piece(token, direction) : BuildWord(token, start, direction, line)));
            start += token.Length;
        }
        return Row(children);
    }

    private Control BuildWord(string text, int start, FlowDirection direction, int line)
    {
        Control word;
        if (_parameters.Chars is { } charParams)
        {
            var children = new List<(double Left, Control Child)>();
            var chars = CharRangesOf(text).ToList();
            for (var i = 0; i < chars.Count; i++)
            {
                var at = chars[i].Start;
                // The last one takes the no-break space of IncludeSpaces too.
                var length = i == chars.Count - 1 ? text.Length - at : chars[i].Length;
                var (left, charDirection) = PlaceOf(start + at, chars[i].Length);
                children.Add((left, Decorate(CharPiece(text.Substring(at, length), charDirection), charParams, _chars, line)));
            }
            word = Row(children);
        }
        else
        {
            word = Piece(text, direction);
        }
        return _parameters.Words is { } wordParams ? Decorate(word, wordParams, _words, line) : word;
    }

    private static StackPanel Row(List<(double Left, Control Child)> children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.AddRange(children.OrderBy(child => child.Left).Select(child => child.Child));
        return row;
    }

    // The lowest embedding level sets the direction, so a Latin word keeps its comma on its right in a right-to-left line.
    private (double Left, FlowDirection Direction) PlaceOf(int start, int length)
    {
        var (left, level) = (double.PositiveInfinity, sbyte.MaxValue);
        foreach (var shaped in _shaped.AsSpan(start, length))
            (left, level) = (Math.Min(left, shaped.Left), Math.Min(level, shaped.Level));
        return (left, level % 2 == 0 ? FlowDirection.LeftToRight : FlowDirection.RightToLeft);
    }

    private Control Decorate(Control piece, SplitPieceParams parameters, List<Control> pieces, int line)
    {
        piece.SetValue(LineIndexProperty, line);
        piece.SetValue(IndexInLineProperty, pieces.Count > 0 && GetLineIndex(pieces[^1]) == line ? pieces[^1].GetValue(IndexInLineProperty) + 1 : 0);
        piece.SetValue(OwnerProperty, this);
        if (parameters.Class is { } className)
            piece.Classes.Add(className);
        pieces.Add(piece);
        return parameters.Wrap ? new Border { ClipToBounds = true, Child = piece } : piece;
    }

    private Control CharPiece(string text, FlowDirection direction)
    {
        if (!_parameters.Outlines)
            return Piece(text, direction);
        var piece = new Path { Fill = _host.Foreground };
        if (!Draw(piece, text, direction, _host.FontVariations))
            return Piece(text, direction);
        piece.SetValue(GraphemeProperty, text);
        piece.SetValue(DirectionProperty, direction);
        AutomationProperties.SetAccessibilityView(piece, AccessibilityView.Raw);
        _row.Add((piece, text, direction));
        return piece;
    }

    /// <summary>Gives an outline piece the outline and slot of <paramref name="text"/> at <paramref name="variations"/>; false when the text has no outline.</summary>
    private bool Draw(Path piece, string text, FlowDirection direction, FontVariationSettings? variations)
    {
        var outline = GlyphOutlines.Path(text, new Typeface(_host.FontFamily, _host.FontStyle, _host.FontWeight, _host.FontStretch, variations),
            _host.FontSize, _host.LetterSpacing, _host.FontFeatures, direction);
        if (outline.Length == 0)
            return false;

        var slot = Copy(text);
        slot.FontVariations = variations;
        slot.Measure(Size.Infinity);
        piece.Data = GlyphOutlines.Geometry(outline);
        piece.Width = slot.DesiredSize.Width;
        piece.Height = slot.DesiredSize.Height;
        piece.SetValue(ContoursProperty, GlyphContours.From(outline));
        return true;
    }

    private TextPiece Piece(string text, FlowDirection direction)
    {
        // The block's line height is covered while split and the root is left to right; the rest of its typography is inherited.
        var piece = new TextPiece(text, _layouts);
        if (direction == FlowDirection.RightToLeft)
            piece.FlowDirection = direction;
        if (!double.IsNaN(_hostLineHeight))
            piece.SetValue(TextBlock.LineHeightProperty, _hostLineHeight);
        AutomationProperties.SetAccessibilityView(piece, AccessibilityView.Raw);
        _row.Add((piece, text, direction));
        return piece;
    }

    /// <summary>
    /// Gives each piece of the row just built the advance the row's text has shaped whole, through a margin of the
    /// difference from its own width, so the pieces sit where the unsplit line draws them while each still draws at its own origin.
    /// </summary>
    private void Kern()
    {
        if (_row.Count < 2)
            return;
        var starts = new int[_row.Count + 1];
        for (var i = 0; i < _row.Count; i++)
            starts[i + 1] = starts[i] + _row[i].Text.Length;

        var own = new double[_row.Count];
        for (var i = 0; i < _row.Count; i++)
        {
            var (piece, pieceText, direction) = _row[i];
            if (piece is Path path)
            {
                own[i] = path.Width;
            }
            else if (_widths.TryGetValue((pieceText, direction), out var width))
            {
                own[i] = width;
            }
            else
            {
                using var layout = TextPieceLayouts.Create(ShapingKey(pieceText, direction));
                own[i] = _widths[(pieceText, direction)] = layout.WidthIncludingTrailingWhitespace;
            }
        }

        var shares = new double[_row.Count];
        var gaps = new double[_row.Count];
        var first = 0;
        for (var c = 0; c < _shaped.Length; c++)
        {
            if (!_shaped[c].StartsCluster)
                continue;
            var end = c + 1;
            while (end < _shaped.Length && !_shaped[end].StartsCluster)
                end++;
            while (starts[first + 1] <= c)
                first++;
            var last = first;
            while (starts[last + 1] < end)
                last++;
            // A cluster shaped across pieces (a ligature) is shared among them by their own widths.
            var weight = 0d;
            for (var i = first; i <= last; i++)
                weight += own[i];
            for (var i = first; i <= last; i++)
                shares[i] += _shaped[c].Advance * (weight > 0 ? own[i] / weight : 1d / (last - first + 1));
            gaps[_shaped[c].Level % 2 == 0 ? last : first] += _shaped[c].Gap;
        }

        for (var i = 0; i < _row.Count; i++)
        {
            var kerning = shares[i] - own[i];
            // Right-to-left kerning moves a glyph toward the next one, on its left.
            var margin = _row[i].Direction == FlowDirection.RightToLeft ? new Thickness(kerning, 0, gaps[i], 0) : new Thickness(0, 0, kerning + gaps[i], 0);
            if (Math.Abs(margin.Left) > 1e-6 || Math.Abs(margin.Right) > 1e-6)
                _row[i].Piece.Margin = margin;
        }
    }

    // A trimmed space, or one of IncludeSpaces, is a gap after the character on its left, which in a mixed line can be
    // another piece's.
    private ShapedChar[] Shape(TextLine line, string text)
    {
        var chars = new ShapedChar[text.Length];
        var previous = -1;
        var gap = 0d;
        foreach (var (run, offset, runLeft) in ShapedRuns.Of(line))
        {
            var left = runLeft;
            foreach (var glyph in run.ShapedBuffer)
            {
                var index = offset + glyph.GlyphCluster - line.FirstTextSourceIndex;
                if (index < text.Length && !chars[index].StartsCluster)
                    chars[index] = new ShapedChar { StartsCluster = true, Left = left, Level = run.BidiLevel };
                if (index >= text.Length || (_parameters.IncludeSpaces && char.IsWhiteSpace(text[index])))
                {
                    gap += glyph.GlyphAdvance;
                }
                else
                {
                    if (previous >= 0)
                        chars[previous].Gap += gap;
                    gap = 0;
                    chars[index].Advance += glyph.GlyphAdvance;
                    previous = index;
                }
                left += glyph.GlyphAdvance;
            }
        }

        for (var start = 0; start < chars.Length;)
        {
            var end = start + 1;
            while (end < chars.Length && !chars[end].StartsCluster)
                end++;
            // The characters of one cluster order as its direction reads.
            var (left, step, level) = (chars[start].Left, chars[start].Advance / (end - start), chars[start].Level);
            for (var i = start; i < end; i++)
            {
                chars[i].Left = left + step * (level % 2 == 0 ? i - start : end - 1 - i);
                chars[i].Level = level;
            }
            start = end;
        }
        return chars;
    }

    private TextPieceLayouts.Key ShapingKey(string text, FlowDirection direction) =>
        new(text, new Typeface(_host.FontFamily, _host.FontStyle, _host.FontWeight, _host.FontStretch, _host.FontVariations), _host.FontSize,
            null, null, _host.FontFeatures, _host.LetterSpacing, double.NaN, 0, direction);

    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var start = 0;
        while (start < text.Length)
        {
            var whitespace = char.IsWhiteSpace(text[start]);
            var end = start + 1;
            while (end < text.Length && char.IsWhiteSpace(text[end]) == whitespace)
                end++;
            tokens.Add(text[start..end]);
            start = end;
        }
        return tokens;
    }

    /// <summary>The graphemes a character split of <paramref name="text"/> makes pieces of, in reading order.</summary>
    internal static IEnumerable<string> CharsOf(string text) => CharRangesOf(text).Select(c => text.Substring(c.Start, c.Length));

    /// <summary>Where each of <see cref="CharsOf"/> sits in <paramref name="text"/>.</summary>
    internal static IEnumerable<(int Start, int Length)> CharRangesOf(string text)
    {
        var start = 0;
        foreach (var token in Tokenize(text))
        {
            if (!char.IsWhiteSpace(token[0]))
            {
                var enumerator = StringInfo.GetTextElementEnumerator(token);
                while (enumerator.MoveNext())
                    yield return (start + enumerator.ElementIndex, ((string)enumerator.Current).Length);
            }
            start += token.Length;
        }
    }

    private record struct ShapedChar(bool StartsCluster, double Left, double Advance, double Gap, sbyte Level);
}
