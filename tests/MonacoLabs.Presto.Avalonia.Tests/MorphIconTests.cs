using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MonacoLabs.Presto.Prebuilt;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Recipes.MorphIcon"/> and <c>{presto:MorphIcon}</c>: icons that turn into others and end exactly on them.</summary>
public sealed class MorphIconTests : BridgeTestBase
{
    private const string Copy = "M16,1 L4,1 C2.9,1 2,1.9 2,3 L2,17 L4,17 L4,3 L16,3 Z M19,5 L8,5 C6.9,5 6,5.9 6,7 L6,21 C6,22.1 6.9,23 8,23 L19,23 C20.1,23 21,22.1 21,21 L21,7 C21,5.9 20.1,5 19,5 Z M19,21 L8,21 L8,7 L19,7 Z";
    private const string Play = "M8,5 L19,12 L8,19 Z";
    private const string Heart = "M12,21 L3.4,12.4 A5.3,5.3 0 0 1 12,5.4 A5.3,5.3 0 0 1 20.6,12.4 Z";
    private const string Bars = "M4,13 L7,13 L7,20 L4,20 Z M10.5,8 L13.5,8 L13.5,20 L10.5,20 Z M17,4 L20,4 L20,20 L17,20 Z";
    private const string Sheets = "M10,8 L20,8 A2,2 0 0 1 22,10 L22,20 A2,2 0 0 1 20,22 L10,22 A2,2 0 0 1 8,20 L8,10 A2,2 0 0 1 10,8 Z M4,16 C2.9,16 2,15.1 2,14 L2,4 C2,2.9 2.9,2 4,2 L14,2 C15.1,2 16,2.9 16,4";
    private const string Menu = "M4,6 L20,6 M4,12 L20,12 M4,18 L20,18";
    private const string Download = "M12,3 L12,15 M7,10 L12,15 L17,10 M4,17 L4,21 L20,21 L20,17";
    private const string Chevron = "M6,9 L12,15 L18,9";
    private const string Tick = "M4,12 L9,17 L20,6";
    private const string Cross = "M5,5 L19,19 M19,5 L5,19";

    [AvaloniaTheory]
    [InlineData(Copy, false)]
    [InlineData(Play, false)]
    [InlineData(Heart, false)]
    [InlineData(Bars, false)]
    [InlineData(Copy, true)]
    [InlineData(Play, true)]
    public void AFilledIconLeavesAndArrivesExactlyAndNeverLosesItsInk(string from, bool cross)
    {
        var path = new Path { Data = Geometry.Parse(from), Fill = Brushes.Black };
        Show(path);
        var start = Ink(path);
        var animation = Recipes.MorphIcon(path, cross ? Draws.FilledCross : Draws.FilledCheck, duration: 1000, ease: "linear");

        var (first, last, least) = Scrub(path, animation, out var end);

        Assert.InRange(Overlap(first, start), .95, 1);
        Assert.InRange(Overlap(last, end), .95, 1);
        Assert.InRange(least, Math.Min(Count(start), Count(end)) * .6, double.MaxValue);
    }

    [AvaloniaTheory]
    [InlineData(Sheets, Tick)]
    [InlineData(Menu, Cross)]
    [InlineData(Download, Tick)]
    [InlineData(Chevron, Tick)]
    public void AStrokedIconLeavesAndArrivesExactly(string from, string to)
    {
        var path = new Path { Data = Geometry.Parse(from), Stroke = Brushes.Black, StrokeThickness = 2, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round };
        Show(path);
        var start = Ink(path);
        var animation = Recipes.MorphIcon(path, Geometry.Parse(to), fit: false, duration: 1000, ease: "linear");

        var (first, last, _) = Scrub(path, animation, out var end);

        Assert.InRange(Overlap(first, start), .95, 1);
        Assert.InRange(Overlap(last, end), .95, 1);
    }

    [AvaloniaTheory]
    [InlineData(Chevron, Tick, false)]
    [InlineData(Download, Tick, false)]
    [InlineData(Heart, Play, true)]
    [InlineData(Bars, Heart, true)]
    public void AnIconDrawnInMorphsThereAndBackWithItsStrokeWhole(string from, string to, bool filled)
    {
        // Transparent, so the fill cannot hide a gap in the stroke.
        var path = new Path { Data = Geometry.Parse(from), Fill = filled ? Brushes.Transparent : null, Stroke = Brushes.Black, StrokeThickness = 2, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round };
        Show(path);
        var draw = path.Animate(Recipes.DrawIn());
        RunUntil(() => draw.Completed);

        foreach (var icon in new[] { Geometry.Parse(to), path.Data })
        {
            var start = Ink(path);
            var animation = Recipes.MorphIcon(path, icon, fit: false, duration: 1000, ease: "linear");

            var (first, last, _) = Scrub(path, animation, out var end);

            Assert.InRange(Overlap(first, start), .95, 1);
            Assert.InRange(Overlap(last, end), .95, 1);
            Assert.Same(icon, path.Data);
        }
    }

    [AvaloniaFact]
    public void AStrokeOfSeveralFiguresIsFilledWhileItMorphsAndGetsItsPaintBack()
    {
        var path = new Path { Data = Geometry.Parse(Menu), Stroke = Brushes.Red, StrokeThickness = 2 };
        Show(path);
        var animation = Recipes.MorphIcon(path, Geometry.Parse(Cross));
        Frames.Advance(64, 16);
        Assert.Same(Brushes.Red, path.Fill);
        Assert.Null(path.Stroke);

        RunUntil(() => animation.Completed);

        Assert.Null(path.Fill);
        Assert.Same(Brushes.Red, path.Stroke);
    }

    [AvaloniaFact]
    public void AStrokeBetweenSingleFiguresStaysAStroke()
    {
        var path = new Path { Data = Geometry.Parse(Chevron), Stroke = Brushes.Red };
        Show(path);
        Recipes.MorphIcon(path, Geometry.Parse(Tick));
        Frames.Advance(64, 16);

        Assert.Null(path.Fill);
        Assert.Same(Brushes.Red, path.Stroke);
    }

    [AvaloniaFact]
    public void ItEndsOnTheGeometryItselfAndKeepsTheBinding()
    {
        var source = new Border { Tag = Geometry.Parse(Play) };
        var path = new Path { Fill = Brushes.Black };
        path.Bind(Path.DataProperty, new Binding(nameof(Border.Tag)) { Source = source });
        Show(path);
        var check = Geometry.Parse(Tick);
        var animation = Recipes.MorphIcon(path, check, fit: false);
        RunUntil(() => animation.Completed);
        Assert.Same(check, path.Data);

        var next = Geometry.Parse(Heart);
        source.Tag = next;

        Assert.Same(next, path.Data);
    }

    [AvaloniaFact]
    public void DataSetMidMorphWins()
    {
        var path = new Path { Data = Geometry.Parse(Play), Fill = Brushes.Black };
        Show(path);
        var animation = Recipes.MorphIcon(path, Draws.FilledCheck);
        Frames.Advance(64, 16);
        var set = Geometry.Parse(Heart);
        path.Data = set;
        RunUntil(() => animation.Completed);

        Assert.Same(set, path.Data);
    }

    [AvaloniaFact]
    public void HoldShowsTheIconThenMorphsBackAndLetsGo()
    {
        var own = Geometry.Parse(Copy);
        var path = new Path { Data = own, Fill = Brushes.Black };
        Show(path);
        var check = Geometry.Parse(Tick);
        var animation = Recipes.MorphIcon(path, check, holdDuration: 1000, fit: false, duration: 200);
        Frames.Advance(500, 10);
        Assert.Same(check, path.Data);
        Frames.Advance(600, 10);
        Assert.Same(check, path.Data);

        RunUntil(() => animation.Completed);

        Assert.Same(own, path.Data);
        Assert.False(path.IsAnimating(Path.DataProperty));
    }

    [AvaloniaFact]
    public void PlayingAgainWhileHeldHoldsItLonger()
    {
        var path = new Path { Data = Geometry.Parse(Copy), Fill = Brushes.Black };
        Show(path);
        var check = Geometry.Parse(Tick);
        Recipes.MorphIcon(path, check, holdDuration: 1000, fit: false, duration: 200);
        Frames.Advance(1000, 10);
        Recipes.MorphIcon(path, check, holdDuration: 1000, fit: false, duration: 200);
        Frames.Advance(900, 10);
        Assert.Same(check, path.Data);

        Frames.Advance(400, 10);

        Assert.NotSame(check, path.Data);
    }

    [AvaloniaFact]
    public void GoingBackMidMorphTurnsAroundFromWhereItStands()
    {
        var own = Geometry.Parse(Copy);
        var path = new Path { Data = own, Fill = Brushes.Black };
        Show(path);
        Recipes.MorphIcon(path, Draws.FilledCheck, duration: 400, ease: "linear");
        Frames.Advance(200, 10);
        var before = Ink(path);
        var back = Recipes.MorphIcon(path, own, duration: 400, ease: "linear");
        Frames.Advance(10);
        Assert.InRange(Overlap(Ink(path), before), .7, 1);
        Assert.InRange(back.Duration, 150, 250);

        RunUntil(() => back.Completed);

        Assert.Same(own, path.Data);
    }

    [AvaloniaTheory]
    [InlineData(100, false)]
    [InlineData(300, true)]
    public void ACanceledMorphLandsOnTheNearerIconAndReleasesThePath(double ms, bool arrives)
    {
        var (own, cross, set) = (Geometry.Parse(Menu), Geometry.Parse(Cross), Geometry.Parse(Tick));
        var path = new Path { Data = own, Stroke = Brushes.Red, StrokeThickness = 2 };
        Show(path);
        var animation = Recipes.MorphIcon(path, cross, fit: false, duration: 400, ease: "linear");
        Frames.Advance(ms, 10);
        Assert.Same(Brushes.Red, path.Fill);

        animation.Cancel();

        Assert.Same(arrives ? cross : own, path.Data);
        AssertReleased(path);
        Assert.Null(path.Fill);
        Assert.Same(Brushes.Red, path.Stroke);
        path.Data = set;
        Assert.Same(set, path.Data);
        animation.Cancel();
        Assert.Same(set, path.Data);
    }

    [AvaloniaTheory]
    [InlineData(300, false)]
    [InlineData(300, true)]
    [InlineData(600, false)]
    [InlineData(600, true)]
    public void ARevertedMorphShowsTheFirstIcon(double ms, bool byScope)
    {
        var own = Geometry.Parse(Menu);
        var path = new Path { Data = own, Stroke = Brushes.Red, StrokeThickness = 2 };
        Show(path);
        var scope = Presto.CreateScope();
        var animation = scope.Execute(_ => Recipes.MorphIcon(path, Geometry.Parse(Cross), duration: 400, ease: "linear"));
        Frames.Advance(ms, 10);
        Assert.NotSame(own, path.Data);

        if (byScope)
            scope.Revert();
        else
            animation.Revert();

        Assert.Same(own, path.Data);
        AssertReleased(path);
        Assert.Null(path.Fill);
        Assert.Same(Brushes.Red, path.Stroke);
    }

    [AvaloniaFact]
    public void AMorphRestartedAsItCompletesLetsGoAgain()
    {
        var (own, cross) = (Geometry.Parse(Menu), Geometry.Parse(Cross));
        var path = new Path { Data = own, Stroke = Brushes.Red, StrokeThickness = 2 };
        Show(path);
        var animation = Recipes.MorphIcon(path, cross, fit: false, duration: 400, ease: "linear");
        var completed = 0;
        animation.OnComplete += timer =>
        {
            if (++completed == 1)
                timer.Restart();
        };
        Frames.Advance(600, 10);
        Assert.Equal(1, completed);
        Assert.True(path.IsAnimating(Path.DataProperty));

        Frames.Advance(400, 10);

        Assert.Equal(2, completed);
        Assert.Same(cross, path.Data);
        AssertReleased(path);
    }
    [AvaloniaFact]
    public void TurningBackMidMorphStillCarriesOn()
    {
        var own = Geometry.Parse(Copy);
        var path = new Path { Data = own, Fill = Brushes.Black };
        Show(path);
        var scope = Presto.CreateScope();
        var check = Geometry.Parse(Tick);
        var there = scope.Execute(_ => Recipes.MorphIcon(path, check, fit: false, duration: 400, ease: "linear"));
        Frames.Advance(300, 10);
        var back = scope.Execute(_ => Recipes.MorphIcon(path, own, fit: false, duration: 400, ease: "linear"));
        there.Cancel();
        Frames.Advance(50, 10);
        Assert.True(path.IsAnimating(Path.DataProperty));
        Assert.NotSame(own, path.Data);
        Assert.NotSame(check, path.Data);

        var again = scope.Execute(_ => Recipes.MorphIcon(path, check, fit: false, duration: 400, ease: "linear"));
        back.Cancel();
        Frames.Advance(50, 10);
        Assert.True(path.IsAnimating(Path.DataProperty));
        RunUntil(Done(again));
        Assert.Same(check, path.Data);
        AssertReleased(path);

        scope.Revert();
        Assert.Same(own, path.Data);
        AssertReleased(path);
    }

    [AvaloniaTheory]
    [InlineData(16)]
    [InlineData(24)]
    public void TheIconIsFittedIntoTheBoundsOfTheFirst(double box)
    {
        var path = new Path { Data = new RectangleGeometry(new Rect(2, 1, box, box)), Fill = Brushes.Black };
        Show(path);
        var own = path.Data;
        RunUntil(Done(Recipes.MorphIcon(path, Draws.FilledCheck)));
        var bounds = path.Data!.Bounds;

        Assert.Equal(box, bounds.Width, .05);
        Assert.Equal(2 + (box / 2), bounds.Center.X, .05);
        Assert.Equal(1 + (box / 2), bounds.Center.Y, .05);
        // The next icon is fitted into the first one's box, not the check's.
        RunUntil(Done(Recipes.MorphIcon(path, Geometry.Parse("M0,0 L10,0 L10,10 L0,10 Z"))));
        Assert.Equal(box, path.Data!.Bounds.Height, .05);
        RunUntil(Done(Recipes.MorphIcon(path, own)));
        Assert.Same(own, path.Data);
    }

    [AvaloniaFact]
    public void ReducedItSwapsAtOnceAndKeepsTheHold()
    {
        Presto.Defaults.ReducedMotion = true;
        var own = Geometry.Parse(Copy);
        var path = new Path { Data = own, Fill = Brushes.Black };
        Show(path);
        var check = Geometry.Parse(Tick);
        var animation = Recipes.MorphIcon(path, check, holdDuration: 500, fit: false);
        Frames.Advance(20);
        Assert.Same(check, path.Data);
        Frames.Advance(400, 10);
        Assert.Same(check, path.Data);

        RunUntil(() => animation.Completed);

        Assert.Same(own, path.Data);
    }

    [AvaloniaFact]
    public void OutsideAWindowOrLeavingOneItCompletesAtOnce()
    {
        var check = Geometry.Parse(Tick);
        var loose = new Path { Data = Geometry.Parse(Play), Fill = Brushes.Black };
        Assert.True(Recipes.MorphIcon(loose, check, fit: false).Completed);
        Assert.Same(check, loose.Data);

        var path = new Path { Data = Geometry.Parse(Play), Fill = Brushes.Black };
        var window = Show(path);
        var animation = Recipes.MorphIcon(path, check, fit: false);
        Frames.Advance(64, 16);
        window.Content = null;

        Assert.True(animation.Completed);
        Assert.Same(check, path.Data);
    }

    [AvaloniaFact]
    public void APathWithNoIconTakesItAtOnce()
    {
        var path = new Path { Fill = Brushes.Black };
        Show(path);
        var check = Geometry.Parse(Tick);
        Recipes.MorphIcon(path, check);

        Assert.Same(check, path.Data);
    }

    [AvaloniaFact]
    public void OnACueTheExtensionMorphsThereAndBack()
    {
        var cue = new Cue();
        var path = Spelled("Cued");
        Animate.SetCue(path, cue);
        var own = path.Data;
        cue.Raise();
        Frames.Advance(500, 10);
        Assert.NotSame(own, path.Data);

        Frames.Advance(1500, 10);

        Assert.Same(own, path.Data);
    }

    [AvaloniaFact]
    public void OnAWatchedBoolTheExtensionShowsToWhileTrue()
    {
        var path = Spelled("Watched");
        var own = path.Data;
        Animate.SetWatch(path, false);
        Assert.Same(own, path.Data);

        Animate.SetWatch(path, true);
        Frames.Advance(32, 16);
        Assert.True(path.IsAnimating(Path.DataProperty));
        Frames.Advance(2000, 16);
        Assert.NotSame(own, path.Data);
        Animate.SetWatch(path, false);
        Frames.Advance(2000, 16);

        Assert.Same(own, path.Data);
    }

    [AvaloniaFact]
    public void AFirstWatchedTrueIsShownAtOnceAndAGeometryIsMorphedTo()
    {
        var path = Spelled("Watched", watch: true);
        Assert.InRange(Overlap(Ink(path), Ink(Geometry.Parse(Copy), Brushes.Black, null)), 0, .5);
        Assert.False(path.IsAnimating(Path.DataProperty));

        var (first, second) = (Geometry.Parse(Play), Geometry.Parse(Heart));
        var other = Spelled("Given", watch: first);
        Assert.Same(first, other.Data);
        Animate.SetWatch(other, second);
        Frames.Advance(2000, 16);
        Assert.Same(second, other.Data);
    }

    [AvaloniaFact]
    public void OffAPathTheExtensionThrows()
    {
        var cue = new Cue();
        var border = new Border();
        Animate.SetCue(border, cue);
        Animate.SetDoOnCue(border, (CueAction)new MorphIconExtension { To = Draws.FilledCheck }.ProvideValue(null!));
        Show(border);

        Assert.Throws<InvalidOperationException>(() => cue.Raise());
    }

    [AvaloniaFact]
    public void TheFilledMarksDrawWhatTheStrokedOnesDo()
    {
        var pen = new Pen(Brushes.Black, 2.4, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

        Assert.NotSame(Draws.FilledCheck, Draws.FilledCheck);
        Assert.InRange(Overlap(Ink(Draws.FilledCheck, Brushes.Black, null), Ink(Draws.Check, null, pen)), .97, 1);
        Assert.InRange(Overlap(Ink(Draws.FilledCross, Brushes.Black, null), Ink(Draws.Cross, null, pen)), .97, 1);
    }

    private static void AssertReleased(Path path) =>
        Assert.All(new AvaloniaProperty[] { Path.DataProperty, Path.FillProperty, Path.StrokeProperty }, property => Assert.False(path.IsAnimating(property)));

    private static Func<bool> Done(Animation animation) => () => animation.Completed;

    /// <summary>The named path of the XAML view, shown in a window.</summary>
    private static Path Spelled(string name, object? watch = null)
    {
        var view = new TiltShineXamlView();
        var path = view.FindControl<Path>(name)!;
        if (watch != null)
            Animate.SetWatch(path, watch);
        Show(view);
        return path;
    }

    /// <summary>Seeks through the morph: its ink just after the start and just before the end, and the least ink on the way. Asserts that the dashes leave no gap in the stroke, on the way or at the end.</summary>
    private static (bool[] First, bool[] Last, int Least) Scrub(Path path, Animation animation, out bool[] end)
    {
        animation.Pause();
        animation.Seek(1);
        var first = Ink(path);
        var least = int.MaxValue;
        for (var ms = 50; ms < 1000; ms += 50)
        {
            animation.Seek(ms);
            var ink = Ink(path);
            least = Math.Min(least, Count(ink));
            Assert.InRange(Overlap(ink, Ink(path, dashed: false)), .99, 1);
        }
        animation.Seek(999);
        var last = Ink(path);
        animation.Complete();
        end = Ink(path);
        Assert.InRange(Overlap(end, Ink(path, dashed: false)), .99, 1);
        return (first, last, least);
    }

    private static int Count(bool[] ink) => ink.Count(inked => inked);

    private static double Overlap(bool[] a, bool[] b) => (double)a.Zip(b).Count(p => p.First && p.Second) / a.Zip(b).Count(p => p.First || p.Second);

    private static bool[] Ink(Path path, bool dashed = true)
    {
        var dashes = dashed ? new DashStyle(path.StrokeDashArray, path.StrokeDashOffset) : null;
        return Ink(path.Data!, path.Fill, path.Stroke == null ? null : new Pen(path.Stroke, path.StrokeThickness, dashes, path.StrokeLineCap, path.StrokeJoin));
    }

    private static bool[] Ink(Geometry geometry, IBrush? fill, IPen? pen)
    {
        const int size = 112;
        using var bitmap = new RenderTargetBitmap(new PixelSize(size, size));
        using (var context = bitmap.CreateDrawingContext())
        using (context.PushTransform(Matrix.CreateScale(4, 4) * Matrix.CreateTranslation(4, 4)))
            context.DrawGeometry(fill, pen, geometry);
        var pixels = new byte[size * size * 4];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        bitmap.CopyPixels(new PixelRect(0, 0, size, size), handle.AddrOfPinnedObject(), pixels.Length, size * 4);
        handle.Free();
        return [.. Enumerable.Range(0, size * size).Select(i => pixels[(i * 4) + 3] > 127)];
    }
}
