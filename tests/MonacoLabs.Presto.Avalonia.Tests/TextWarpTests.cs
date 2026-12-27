using System.Collections;
using System.Diagnostics;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Text;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="TextWarp"/> and the warp shorthands: each kind's function, when outlines are written and given back, Jelly, reduced motion.</summary>
public sealed class TextWarpTests : BridgeTestBase
{
    private const double Tolerance = 1e-9;
    private static readonly Size Block = new(200, 100);

    private static TextBlock Split(TextWarpKind kind)
    {
        var block = new TextBlock { Text = "AOB", FontSize = 40 };
        Show(block);
        PrestoAvalonia.SplitText(block, new() { Words = null, Chars = new(), Outlines = true });
        TextWarp.SetKind(block, kind);
        return block;
    }

    private static Path Piece(TextBlock block, int index) => Assert.IsType<Path>(TextSplitter.Of(block)!.Chars[index]);

    private static Geometry?[] Outlines(TextBlock block) => [.. TextSplitter.Of(block)!.Chars.Select(c => ((Path)c).Data)];

    private static Point[] Points(Geometry geometry) => [.. GlyphContours.From(geometry)!.Contours.SelectMany(c => c.Points)];

    private static Point Warp(TextWarpKind kind, Point point, double amount, double phase = 0, Point origin = default, double radius = 100) =>
        WarpComposer.Warp(kind, point, amount, phase, origin, radius, Block, 40);

    private static TextBlock Kicked(string text, FontFamily font)
    {
        var block = new TextBlock { Text = text, FontFamily = font, FontSize = 60, FontVariations = FontVariationSettings.Parse("wght=100") };
        Show(block);
        PrestoAvalonia.SplitText(block, new() { Words = null, Chars = new(), Outlines = true });
        TextWarp.SetKind(block, TextWarpKind.Jelly);
        Presto.Set(block, new AnimationParams { ["WarpOrigin"] = TweenValue.Of(new Point(0, 20)) });
        Presto.Set(block, new AnimationParams { ["Warp"] = 1, ["WarpRadius"] = 150 });
        Presto.Set(block, new AnimationParams { ["WarpOrigin"] = TweenValue.Of(new Point(40, 30)) });
        return block;
    }

    private static void SetVariations(Path piece, string variations) =>
        piece.SetValue(TextElement.FontVariationsProperty, FontVariationSettings.Parse(variations));

    private static Point[][] Offsets(Path piece)
    {
        var drawn = GlyphContours.From(piece.Data!, double.MaxValue)!.Contours;
        var own = TextSplitter.ContoursOf(piece)!.Contours;
        Assert.Equal(own.Select(c => c.Points.Length), drawn.Select(c => c.Points.Length));
        return [.. own.Zip(drawn, (o, d) => o.Points.Zip(d.Points, (from, to) => to - from).ToArray())];
    }

    private static double Length(Point offset) => Point.Distance(offset, default);

    private static int EffectsOn(TextSplitter split)
    {
        var effects = typeof(TextSplitter).GetField("_effects", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(split)!;
        return ((ICollection)effects.GetType().GetField("_effects", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(effects)!).Count;
    }

    private static void AssertPoint(Point expected, Point actual, double tolerance = Tolerance)
    {
        Assert.Equal(expected.X, actual.X, tolerance);
        Assert.Equal(expected.Y, actual.Y, tolerance);
    }

    [AvaloniaFact]
    public void WaveDisplacesVerticallyAlongASineThatTravelsWithThePhase()
    {
        AssertPoint(new Point(25, 10 + 20), Warp(TextWarpKind.Wave, new Point(25, 10), 1));
        AssertPoint(new Point(25, 10 + 10), Warp(TextWarpKind.Wave, new Point(25, 10), 0.5));
        AssertPoint(new Point(25, 10), Warp(TextWarpKind.Wave, new Point(25, 10), 1, phase: Math.PI / 2));
        AssertPoint(new Point(50, 10 + 20), Warp(TextWarpKind.Wave, new Point(50, 10), 1, phase: Math.PI / 2));
    }

    [AvaloniaFact]
    public void BendArcsTheCenterLineSweepingHalfACircleAtOne()
    {
        var bend = Block.Width / Math.PI;

        AssertPoint(new Point(100, 50), Warp(TextWarpKind.Bend, new Point(100, 50), 1));
        AssertPoint(new Point(100 + bend, 50 + bend), Warp(TextWarpKind.Bend, new Point(100 + bend * Math.PI / 2, 50), 1));
        AssertPoint(new Point(100 + bend + 10, 50 + bend), Warp(TextWarpKind.Bend, new Point(100 + bend * Math.PI / 2, 40), 1));
        AssertPoint(new Point(100 + bend, 50 - bend), Warp(TextWarpKind.Bend, new Point(100 + bend * Math.PI / 2, 50), -1));
    }

    [AvaloniaFact]
    public void BulgeMagnifiesWithinTheRadiusAndANegativeAmountPinches()
    {
        var origin = new Point(50, 50);

        AssertPoint(origin, Warp(TextWarpKind.Bulge, origin, 1, origin: origin));
        AssertPoint(new Point(50 + 10 * 1.81, 50), Warp(TextWarpKind.Bulge, new Point(60, 50), 1, origin: origin));
        AssertPoint(new Point(50 + 10 * (1 - 0.5 * 0.81), 50), Warp(TextWarpKind.Bulge, new Point(60, 50), -0.5, origin: origin));
        AssertPoint(new Point(160, 50), Warp(TextWarpKind.Bulge, new Point(160, 50), 1, origin: origin));
    }

    [AvaloniaFact]
    public void TwistTurnsEachPointByItsDistanceFromTheOrigin()
    {
        var half = Math.Sqrt(0.5) * 50;

        AssertPoint(new Point(0, 100), Warp(TextWarpKind.Twist, new Point(100, 0), Math.PI / 2));
        AssertPoint(new Point(half, half), Warp(TextWarpKind.Twist, new Point(50, 0), Math.PI / 2));
        AssertPoint(default, Warp(TextWarpKind.Twist, default, Math.PI / 2));
    }

    [AvaloniaFact]
    public void MeltDripsDownByColumnGrowingTowardsTheBottomAndWithTheAmount()
    {
        var drips = Enumerable.Range(0, 40).Select(x => Warp(TextWarpKind.Melt, new Point(x * 5, 100), 1)).ToArray();

        Assert.All(drips, (p, i) =>
        {
            Assert.Equal(i * 5, p.X);
            Assert.InRange(p.Y - 100, 0.25 * 40 - 1e-9, 40 + 1e-9);
        });
        Assert.True(drips.Max(p => p.Y) - drips.Min(p => p.Y) > 10, "the drips do not vary across columns");
        AssertPoint(new Point(37, 0), Warp(TextWarpKind.Melt, new Point(37, 0), 1));
        Assert.Equal(drips[7].Y - 100, 2 * (Warp(TextWarpKind.Melt, new Point(35, 50), 1).Y - 50), 1e-9);
        Assert.Equal(drips[7].Y - 100, 2 * (Warp(TextWarpKind.Melt, new Point(35, 100), 0.5).Y - 100), 1e-9);
    }

    [AvaloniaFact]
    public void PerspectiveNarrowsTheTopRelativeToTheBottom()
    {
        AssertPoint(new Point(50, 0), Warp(TextWarpKind.Perspective, new Point(0, 0), 0.5));
        AssertPoint(new Point(25, 50), Warp(TextWarpKind.Perspective, new Point(0, 50), 0.5));
        AssertPoint(new Point(0, 100), Warp(TextWarpKind.Perspective, new Point(0, 100), 0.5));
        AssertPoint(new Point(-50, 0), Warp(TextWarpKind.Perspective, new Point(0, 0), -0.5));
    }

    [AvaloniaFact]
    public void AFrameWritesEachPieceItsOutlineMappedInBlockCoordinates()
    {
        var block = Split(TextWarpKind.Wave);
        var split = TextSplitter.Of(block)!;

        Presto.Set(block, new AnimationParams { ["Warp"] = 1, ["WarpRadius"] = 60 });
        Frames.Advance(16);

        for (var i = 0; i < split.Chars.Count; i++)
        {
            var piece = Piece(block, i);
            var slot = split.SlotOf(piece).Position;
            var expected = TextSplitter.ContoursOf(piece)!.Contours.SelectMany(c => c.Points)
                .Select(p => WarpComposer.Warp(TextWarpKind.Wave, p + slot, 1, 0, default, 60, block.Bounds.Size, 40) - slot).ToArray();
            var bounds = piece.Data!.Bounds;
            Assert.Equal(expected.Min(p => p.X), bounds.Left, 0.01);
            Assert.Equal(expected.Min(p => p.Y), bounds.Top, 0.01);
            Assert.Equal(expected.Max(p => p.X), bounds.Right, 0.01);
            Assert.Equal(expected.Max(p => p.Y), bounds.Bottom, 0.01);
            Assert.IsType<StreamGeometry>(piece.Data);
        }
    }

    [AvaloniaFact]
    public void SeveralShorthandsMovingInOneFrameWriteOnce()
    {
        var block = Split(TextWarpKind.Bulge);
        var writes = 0;
        Piece(block, 0).PropertyChanged += (_, e) => writes += e.Property == Path.DataProperty ? 1 : 0;

        Presto.Set(block, new AnimationParams { ["Warp"] = 1, ["WarpPhase"] = 1, ["WarpRadius"] = 80, ["WarpOrigin"] = TweenValue.Of(new Point(20, 20)) });
        Frames.Advance(16);

        Assert.Equal(1, writes);
    }

    [AvaloniaFact]
    public void AtIdentityThePiecesKeepTheirOwnOutlines()
    {
        var block = Split(TextWarpKind.Bulge);
        var outlines = Outlines(block);

        Presto.Set(block, new AnimationParams { ["Warp"] = 0, ["WarpPhase"] = 2 });
        Frames.Advance(16);

        Assert.Equal(outlines, Outlines(block));
        Assert.Equal(0d, PrestoAvalonia.Get(block, "Warp"));
        Assert.Equal(new Point(block.Bounds.Width / 2, block.Bounds.Height / 2), PrestoAvalonia.Get(block, "WarpOrigin"));
        Assert.Equal(100d, PrestoAvalonia.Get(block, "WarpRadius"));
    }

    [AvaloniaFact]
    public void ReturningToZeroOrRevertingGivesTheOutlinesBack()
    {
        var block = Split(TextWarpKind.Bulge);
        var outlines = Outlines(block);

        Presto.Set(block, new AnimationParams { ["Warp"] = 1 });
        Frames.Advance(16);
        Assert.NotSame(outlines[0], Piece(block, 0).Data);
        Presto.Set(block, new AnimationParams { ["Warp"] = 0 });
        Frames.Advance(16);
        Assert.Equal(outlines, Outlines(block));

        var animation = Seeked(block, new AnimationParams { ["Warp"] = 1, ["WarpPhase"] = 1 });
        Frames.Advance(16);
        Assert.NotSame(outlines[0], Piece(block, 0).Data);
        animation.Revert();
        Frames.Advance(16);
        Assert.Equal(outlines, Outlines(block));
        Assert.Equal(0d, PrestoAvalonia.Get(block, "Warp"));
    }

    [AvaloniaFact]
    public void AReSplitWarpsTheNewPieces()
    {
        var block = Split(TextWarpKind.Wave);
        Presto.Set(block, new AnimationParams { ["Warp"] = 1 });
        Frames.Advance(16);

        TextSplitter.Of(block)!.Refresh();
        var fresh = Outlines(block);
        Frames.Advance(16);

        Assert.NotSame(fresh[0], Piece(block, 0).Data);
    }

    [AvaloniaFact]
    public void SeekingAPureKindBackReproducesTheFrame()
    {
        var block = Split(TextWarpKind.Twist);
        var animation = Seeked(block, new AnimationParams { ["Warp"] = 2, ["WarpOrigin"] = TweenValue.Of(new Point(10, 10)) }, 0.3);
        Frames.Advance(16);
        var first = Points(Piece(block, 1).Data!);

        animation.Seek(90);
        Frames.Advance(16);
        Assert.NotEqual(first, Points(Piece(block, 1).Data!));
        animation.Seek(30);
        Frames.Advance(16);

        Assert.Equal(first, Points(Piece(block, 1).Data!));
    }

    [AvaloniaFact]
    public void ReversingAPureKindPastAFrameReproducesIt()
    {
        var block = Split(TextWarpKind.Wave);
        var animation = Presto.Animate(block, new AnimationParams { ["Warp"] = 1, ["WarpPhase"] = 1, Duration = 320, Ease = "linear" });
        var forward = new Dictionary<double, Point[]>();
        for (var i = 0; i < 10; i++)
        {
            Frames.Advance(16);
            forward[animation.IterationTime] = Points(Piece(block, 1).Data!);
        }

        animation.Reverse();
        var matched = 0;
        for (var i = 0; i < 10; i++)
        {
            Frames.Advance(16);
            if (!forward.TryGetValue(animation.IterationTime, out var points))
                continue;
            Assert.Equal(points, Points(Piece(block, 1).Data!));
            matched++;
        }

        Assert.True(matched > 2, $"only {matched} reversed frames landed on a forward frame's time");
    }

    [AvaloniaFact]
    public void JellyWobblesWhileTheOriginMovesAndSettlesBackToTheOutlines()
    {
        var block = Split(TextWarpKind.Jelly);
        var outlines = Outlines(block);
        Presto.Set(block, new AnimationParams { ["WarpOrigin"] = TweenValue.Of(new Point(0, 20)) });
        Presto.Set(block, new AnimationParams { ["Warp"] = 1, ["WarpRadius"] = 150 });
        Frames.Advance(16);
        Assert.Equal(outlines, Outlines(block));

        Presto.Animate(block, new AnimationParams { ["WarpOrigin"] = TweenValue.Of(new Point(150, 20)), Duration = 200, Ease = "linear" });
        for (var i = 0; i < 10; i++)
            Frames.Advance(16);
        Assert.NotSame(outlines[1], Piece(block, 1).Data);
        var during = Piece(block, 1).Data!.Bounds;
        Assert.NotEqual(outlines[1]!.Bounds, during);

        for (var i = 0; i < 300; i++)
            Frames.Advance(16);

        Assert.Equal(outlines, Outlines(block));
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheShorthandsHoldTheirIdentities()
    {
        var block = Split(TextWarpKind.Bulge);
        var outlines = Outlines(block);
        Presto.Defaults.ReducedMotion = true;

        Presto.Set(block, new AnimationParams { ["Warp"] = 1, ["WarpOrigin"] = TweenValue.Of(new Point(5, 5)) });
        Frames.Advance(16);

        Assert.Equal(outlines, Outlines(block));
        Assert.Equal(0d, PrestoAvalonia.Get(block, "Warp"));
        Assert.Equal(new Point(block.Bounds.Width / 2, block.Bounds.Height / 2), PrestoAvalonia.Get(block, "WarpOrigin"));
    }

    [AvaloniaFact]
    public void AMotionValueDrivesTheOriginThroughAnAnimatable()
    {
        var block = Split(TextWarpKind.Bulge);
        Presto.Set(block, new AnimationParams { ["Warp"] = 1, ["WarpRadius"] = 30 });
        var x = Presto.CreateMotionValue(10);
        var origin = block.CreateAnimatable(new() { ["WarpOrigin"] = 0 });
        x.Changed += value => origin.Set("WarpOrigin", [value.Value, 20]);

        x.Set(60);
        Frames.Advance(16);
        Frames.Advance(16);
        Frames.Advance(16);

        Assert.Equal(new Point(60, 20), PrestoAvalonia.Get(block, "WarpOrigin"));
        var piece = Piece(block, 1);
        var expected = WarpComposer.Warp(TextWarpKind.Bulge, TextSplitter.ContoursOf(piece)!.Contours[0].Points[0] + TextSplitter.Of(block)!.SlotOf(piece).Position,
            1, 0, new Point(60, 20), 30, block.Bounds.Size, 40);
        Assert.Contains(Points(piece.Data!), p => Point.Distance(p + TextSplitter.Of(block)!.SlotOf(piece).Position, expected) < 0.01);
    }

    [AvaloniaFact]
    public void TheKindDefaultsToWave() => Assert.Equal(TextWarpKind.Wave, TextWarp.GetKind(new TextBlock()));

    [AvaloniaFact]
    public void TheShorthandsResolveOnlyOnATextBlock()
    {
        Assert.Equal("Warp", Presto.Canonicalize(new TextBlock(), "Warp"));
        Assert.Throws<ArgumentException>(() => Presto.Set(new Border(), new AnimationParams { ["Warp"] = 1 }));
    }

    [AvaloniaFact]
    public void JellySurvivesALargeTimeJumpWithoutHanging()
    {
        var block = Split(TextWarpKind.Jelly);
        var outlines = Outlines(block);
        Presto.Set(block, new AnimationParams { ["WarpOrigin"] = TweenValue.Of(new Point(0, 20)) });
        Presto.Set(block, new AnimationParams { ["Warp"] = 1, ["WarpRadius"] = 150 });
        Frames.Advance(16);
        Presto.Set(block, new AnimationParams { ["WarpOrigin"] = TweenValue.Of(new Point(100, 20)) });
        Frames.Advance(16);
        Assert.NotSame(outlines[1], Piece(block, 1).Data);

        var started = Stopwatch.GetTimestamp();
        Frames.Advance(60_000_000);
        var elapsed = Stopwatch.GetElapsedTime(started);

        Assert.True(elapsed < TimeSpan.FromSeconds(5), $"large time jump took {elapsed}");
        for (var i = 0; i < outlines.Length; i++)
        {
            var bounds = Piece(block, i).Data!.Bounds;
            Assert.True(double.IsFinite(bounds.Left) && double.IsFinite(bounds.Top) && double.IsFinite(bounds.Width) && double.IsFinite(bounds.Height),
                $"piece {i} bounds were not finite: {bounds}");
        }

        for (var i = 0; i < 300; i++)
            Frames.Advance(16);

        Assert.Equal(outlines, Outlines(block));
    }

    [AvaloniaFact]
    public void JellySurvivesAFontVariationThatAddsOutlinePoints()
    {
        var block = Kicked("OO", ArchivoVariable);
        var piece = Piece(block, 0);
        var points = TextSplitter.ContoursOf(piece)!.Contours.Sum(c => c.Points.Length);

        foreach (var (variations, x) in new[] { ("wght=100,wdth=125", 20), ("wght=100,wdth=62", 40), ("wght=900", 20) })
        {
            SetVariations(piece, variations);
            if (variations == "wght=100,wdth=125")
                Assert.True(TextSplitter.ContoursOf(piece)!.Contours.Sum(c => c.Points.Length) > points, "the wide outline has no more points");
            Presto.Set(block, new AnimationParams { ["WarpOrigin"] = TweenValue.Of(new Point(x, 30)) });
            Frames.Advance(16);

            Assert.All(new[] { 0, 1 }, i => Assert.All(Offsets(Piece(block, i)).SelectMany(o => o), o => Assert.InRange(Length(o), 0, 40)));
            Assert.Contains(Offsets(piece).SelectMany(o => o), o => Length(o) > 0.1);
        }
    }

    [AvaloniaTheory]
    [InlineData("wght=100,wdth=125")]
    [InlineData("wght=100,wdth=62")]
    public void JellyKeepsItsWobbleWhenTheOutlineChanges(string variations)
    {
        var unchanged = Kicked("OO", ArchivoVariable);
        var block = Kicked("OO", ArchivoVariable);
        var piece = Piece(block, 0);
        for (var i = 0; i < 4; i++)
            Frames.Advance(16);

        SetVariations(piece, variations);
        Frames.Advance(16);

        Assert.Equal(Offsets(Piece(unchanged, 1)), Offsets(Piece(block, 1)));
        var (before, after) = (Offsets(Piece(unchanged, 0)), Offsets(piece));
        Assert.Equal(before.Length, after.Length);
        Assert.NotEqual(before.Sum(o => o.Length), after.Sum(o => o.Length));
        for (var c = 0; c < after.Length; c++)
        {
            Assert.Contains(after[c], o => Length(o) > 1);
            for (var p = 0; p < after[c].Length; p++)
            {
                var place = (double)p * before[c].Length / after[c].Length;
                var (left, right) = (before[c][(int)place], before[c][((int)place + 1) % before[c].Length]);
                AssertPoint(left + (right - left) * (place - (int)place), after[c][p], 0.001);
            }
        }
    }

    [AvaloniaFact]
    public void JellyRestsAPieceWhoseNumberOfContoursChanged()
    {
        var block = Kicked("00", Inter);
        var piece = Piece(block, 0);
        var contours = TextSplitter.ContoursOf(piece)!.Contours.Length;
        for (var i = 0; i < 4; i++)
            Frames.Advance(16);

        // The piece redraws with the block's features at once, before the block itself splits again.
        block.FontFeatures = FontFeatureCollection.Parse("zero");
        SetVariations(piece, "wght=101");
        Frames.Advance(16);

        Assert.NotEqual(contours, TextSplitter.ContoursOf(piece)!.Contours.Length);
        Assert.All(Offsets(piece).SelectMany(o => o), o => Assert.Equal(0, Length(o), 0.001));
        Assert.Contains(Offsets(Piece(block, 1)).SelectMany(o => o), o => Length(o) > 1);
    }

    [AvaloniaFact]
    public void ARevertedWarpLeavesNoEffectOnTheSplitter()
    {
        var block = Split(TextWarpKind.Wave);
        var split = TextSplitter.Of(block)!;
        Animation Warped()
        {
            var animation = Seeked(block, new AnimationParams { ["Warp"] = 1, ["WarpPhase"] = 1 });
            Frames.Advance(16);
            return animation;
        }

        for (var i = 0; i < 3; i++)
        {
            var animation = Warped();
            Assert.Equal(1, EffectsOn(split));
            animation.Revert();
            Assert.Equal(0, EffectsOn(split));
        }

        // Reverted from a cleanup, while the splitter runs its effects.
        var cleaned = Warped();
        split.AddEffect(_ => () => cleaned.Revert());
        split.Refresh();
        Assert.Equal(1, EffectsOn(split));

        var kept = Warped();
        split.Revert();
        PrestoAvalonia.SplitText(block, new() { Words = null, Chars = new(), Outlines = true });
        kept.Seek(50);
        Frames.Advance(16);
        var second = TextSplitter.Of(block)!;
        Assert.Equal(1, EffectsOn(split));
        Assert.Equal(1, EffectsOn(second));
        second.Revert();
        kept.Revert();
        Assert.Equal(0, EffectsOn(second));
    }

    [AvaloniaFact]
    public void ZeroWarpRadiusProducesFiniteGeometry()
    {
        var sample = new Point(60, 40);
        var origin = new Point(50, 50);
        foreach (var kind in new[] { TextWarpKind.Wave, TextWarpKind.Twist, TextWarpKind.Bulge })
        {
            foreach (var radius in new[] { 0d, -10d, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                var warped = Warp(kind, sample, 1, phase: 0.5, origin: origin, radius: radius);
                AssertPoint(sample, warped);
            }

            var block = Split(kind);
            var split = TextSplitter.Of(block)!;
            var expected = Enumerable.Range(0, split.Chars.Count)
                .Select(i => TextSplitter.ContoursOf(Piece(block, i))!.Contours.SelectMany(c => c.Points).ToArray())
                .ToArray();
            Presto.Set(block, new AnimationParams { ["Warp"] = 1, ["WarpPhase"] = 0.5 });
            Presto.Animate(block, new AnimationParams { ["WarpRadius"] = 0, Duration = 100, Ease = "linear" });
            Frames.Advance(100);
            Frames.Advance(16);
            Assert.Equal(0d, PrestoAvalonia.Get(block, "WarpRadius"));
            AssertUnwarpedAndFinite(block, expected);

            Presto.Set(block, new AnimationParams { ["WarpRadius"] = -10 });
            Frames.Advance(16);
            AssertUnwarpedAndFinite(block, expected);

            Presto.Set(block, new AnimationParams { ["WarpRadius"] = double.PositiveInfinity });
            Frames.Advance(16);
            AssertUnwarpedAndFinite(block, expected);
        }

        var jelly = Split(TextWarpKind.Jelly);
        var outlines = Outlines(jelly);
        foreach (var radius in new[] { 0d, -10d, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            Presto.Set(jelly, new AnimationParams { ["WarpOrigin"] = TweenValue.Of(new Point(0, 20)) });
            Presto.Set(jelly, new AnimationParams { ["Warp"] = 1, ["WarpRadius"] = radius });
            Frames.Advance(16);
            Presto.Set(jelly, new AnimationParams { ["WarpOrigin"] = TweenValue.Of(new Point(100, 20)) });
            Frames.Advance(16);
            Frames.Advance(16);

            Assert.Equal(outlines, Outlines(jelly));
        }
    }

    private static void AssertUnwarpedAndFinite(TextBlock block, Point[][] expected)
    {
        for (var i = 0; i < expected.Length; i++)
        {
            var data = Piece(block, i).Data!;
            var bounds = data.Bounds;
            Assert.All(Points(data), p => Assert.True(double.IsFinite(p.X) && double.IsFinite(p.Y)));
            Assert.Equal(expected[i].Min(p => p.X), bounds.Left, 0.01);
            Assert.Equal(expected[i].Min(p => p.Y), bounds.Top, 0.01);
            Assert.Equal(expected[i].Max(p => p.X), bounds.Right, 0.01);
            Assert.Equal(expected[i].Max(p => p.Y), bounds.Bottom, 0.01);
        }
    }
}
