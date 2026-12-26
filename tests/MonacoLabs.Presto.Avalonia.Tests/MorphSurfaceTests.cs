using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>Layout rounding is off, so sizes step as the spring does. Every frame is 16 ms with a layout pass after it.</summary>
public sealed class MorphSurfaceTests : MorphSurfaceTestBase
{
    // A tween of several numbers rounds them to 4 decimals.
    private const double Tolerance = 1e-4;

    [AvaloniaFact]
    public void ANewContentTakesTheSurfaceToItsSizeCornersAndColorsExactly()
    {
        var surface = ShowSurface(Pill(100, 40));
        var end = Look(Content(200, 120), 24, Brushes.Red, BoxShadows.Parse("0 8 24 0 #80000000"));

        surface.Content = end;
        Tick();
        Assert.Equal(new Size(100, 40), Shape(surface).Bounds.Size);
        Assert.Equal(new CornerRadius(20), Shape(surface).CornerRadius);
        Assert.Equal(Colors.Black, ColorOf(surface));
        Run(6);

        Assert.InRange(Shape(surface).Bounds.Width, 101, 199);
        Assert.InRange(ColorOf(surface).R, 1, 254);
        Assert.InRange(Shape(surface).BoxShadow[0].Blur, .1, 23.9);
        Land(surface);
        Assert.Equal(new Size(200, 120), surface.Bounds.Size);
        Assert.Equal(new Size(200, 120), Shape(surface).Bounds.Size);
        Assert.Equal(new CornerRadius(24), Shape(surface).CornerRadius);
        Assert.Same(Brushes.Red, Shape(surface).Background);
        Assert.Equal(BoxShadows.Parse("0 8 24 0 #80000000"), Shape(surface).BoxShadow);
        Assert.False(StageOf(surface).IsSet(Layoutable.MarginProperty));
        AssertIdle();
    }

    [AvaloniaFact]
    public void SizeCornersAndColorsAreAsFarAlongInEveryFrame()
    {
        var surface = ShowSurface(Pill(100, 40));
        surface.Content = Look(Content(200, 120), 60, new SolidColorBrush(Color.FromRgb(0, 0, 0), .5), default);
        Tick();

        for (var i = 0; i < 20; i++)
        {
            Run(1);
            var shape = Shape(surface);
            var width = (shape.Bounds.Width - 100) / 100;
            Assert.Equal(width, (shape.Bounds.Height - 40) / 80, Tolerance);
            Assert.Equal(width, (shape.CornerRadius.TopLeft - 20) / 40, Tolerance);
            var alpha = 1 - (ColorOf(surface).A / 255d * ((ISolidColorBrush)shape.Background!).Opacity);
            Assert.Equal(Math.Min(width, 2) / 2, alpha, .01);
        }
    }

    [AvaloniaFact]
    public void PillsStayPillsThroughEveryFrameOfAMorphAndAnInterruption()
    {
        var surface = ShowSurface(Pill(120, 36));
        surface.Content = Pill(276, 76);
        Tick();
        for (var i = 0; i < 60; i++)
        {
            if (i == 7)
                surface.Content = Pill(130, 30);
            if (i == 12)
                surface.Content = Pill(200, 140);
            Run(1);
            Assert.Equal(Shape(surface).Bounds.Height / 2, Shape(surface).CornerRadius.TopLeft, .02);
        }
    }

    [AvaloniaFact]
    public void AnInterruptedPillLandsOnHalfItsHeightExactlyWithLayoutRoundingOn()
    {
        var surface = ShowSurface(Pill(120, 36));
        surface.UseLayoutRounding = true;
        surface.Content = Look(Content(276, 152), 32, null, null);
        Tick();
        for (var frames = 5; frames < 12; frames++)
        {
            Run(frames);
            surface.Content = Pill(220, 36);
            Land(surface);
            Assert.Equal(new CornerRadius(18), Shape(surface).CornerRadius);
            surface.Content = Look(Content(276, 152), 32, null, null);
            Tick();
        }
    }

    [AvaloniaTheory]
    [InlineData(HorizontalAlignment.Center, .5)]
    [InlineData(HorizontalAlignment.Left, 0)]
    [InlineData(HorizontalAlignment.Right, 1)]
    public void WithLayoutRoundingAMorphMovesBetweenPixelsAndLandsOnThem(HorizontalAlignment alignment, double anchor)
    {
        var surface = ShowSurface(Pill(100, 36), alignment);
        surface.UseLayoutRounding = true;
        Tick();
        surface.Content = Pill(221, 57);
        Tick();
        var slot = Slots(surface).Single(slot => slot.Content == surface.Content);
        var between = 0;
        double? still = null, content = null;
        for (var i = 0; i < 80; i++)
        {
            Run(1);
            var shape = Shape(surface);
            var left = shape.TranslatePoint(default, TopLevel.GetTopLevel(surface)!)!.Value.X;
            still ??= left + (shape.Bounds.Width * anchor);
            content ??= left + shape.Child!.Bounds.X + slot.Bounds.X;
            Assert.Equal(still.Value, left + (shape.Bounds.Width * anchor), .01);
            Assert.Equal(content.Value, left + shape.Child!.Bounds.X + slot.Bounds.X, .01);
            between += shape.Bounds.Width % 1 != 0 ? 1 : 0;
        }
        Land(surface);

        Assert.True(between > 20, $"only {between} frames between pixels");
        Assert.True(surface.UseLayoutRounding);
        Assert.Equal(new Size(221, 57), surface.Bounds.Size);
        Assert.Equal((0, 0), (surface.Bounds.X % 1, surface.Bounds.Y % 1));
        Assert.Equal(still!.Value, surface.Bounds.X + (221 * anchor), .01);
    }

    [AvaloniaFact]
    public void CornersNeverPassHalfTheDrawnHeight()
    {
        var surface = ShowSurface(Pill(240, 160));
        var overshot = false;
        surface.Content = Look(Content(120, 40), 20, null, null);
        Tick();
        for (var i = 0; i < 60; i++)
        {
            if (i == 9)
                surface.Content = Look(Content(200, 100), 50, null, null);
            if (i == 14)
                surface.Content = Look(Content(80, 24), 12, null, null);
            Run(1);
            var shape = Shape(surface);
            overshot |= shape.Bounds.Height < 24;
            Assert.InRange(shape.CornerRadius.TopLeft, 0, (shape.Bounds.Height / 2) + Tolerance);
        }
        Assert.True(overshot);
    }

    [AvaloniaFact]
    public void TextIsLaidOutAtItsFinalSizeFromTheFirstFrame()
    {
        var old = Text(80);
        var surface = ShowSurface(old);
        var next = Text(220);
        var oldBounds = TextOf(old).Bounds;
        surface.Content = next;
        Tick();
        var bounds = TextOf(next).Bounds;

        while (Presto.Engine._hasChildren)
        {
            Run(1);
            Assert.Equal(bounds.Width, TextOf(next).Bounds.Width, Tolerance);
            Assert.Equal(bounds.Height, TextOf(next).Bounds.Height, Tolerance);
            Assert.Equal(oldBounds.Width, TextOf(old).Bounds.Width, Tolerance);
            Assert.Equal(oldBounds.Height, TextOf(old).Bounds.Height, Tolerance);
        }
        Assert.Equal(next.Bounds.Size, surface.Bounds.Size);
    }

    [AvaloniaTheory]
    [InlineData(HorizontalAlignment.Left)]
    [InlineData(HorizontalAlignment.Center)]
    [InlineData(HorizontalAlignment.Right)]
    public void TheSurfaceAndBothContentsStayAnchoredByItsAlignment(HorizontalAlignment alignment)
    {
        var (old, next) = (Content(100, 40), Content(200, 120));
        var surface = ShowSurface(old, alignment);
        var anchor = At(surface);

        surface.Content = next;
        Tick();
        for (var i = 0; i < 40; i++)
        {
            Run(1);
            Assert.Equal(anchor, At(surface), Tolerance);
            Assert.Equal(anchor, At(next), Tolerance);
            if (old.IsAttachedToVisualTree())
                Assert.Equal(anchor, At(old), Tolerance);
        }

        double At(Control control)
        {
            var width = control.Bounds.Width;
            var x = alignment switch { HorizontalAlignment.Left => 0, HorizontalAlignment.Right => width, _ => width / 2 };
            // Its slot is scaled about its center, which the layout position leaves out.
            for (Visual visual = control; visual is not Window; visual = visual.GetVisualParent()!)
                x += visual.Bounds.X;
            return x;
        }
    }

    [AvaloniaFact]
    public void AChangeMidMorphGoesOnFromTheSizeCornersColorsAndSpeedOnScreen()
    {
        var surface = ShowSurface(Pill(100, 40));
        surface.Content = Look(Content(200, 120), 40, new SolidColorBrush(Color.FromRgb(120, 120, 120)), null);
        Tick();
        Run(4);
        var before = Read(surface);
        Run(1);
        var last = Read(surface);

        surface.Content = Look(Content(300, 180), 60, Brushes.White, null);
        Tick();
        AssertClose(last, Read(surface), .01);
        Run(1);
        var after = Read(surface);

        // The first frame of a retarget covers 28 ms (CORE-TIMER-037), and the new target draws the spring on faster. From rest it would move by less than a frame before did.
        for (var i = 0; i < last.Length; i++)
            Assert.InRange((after[i] - last[i]) / (last[i] - before[i]), 28d / 16, 3);

        static double[] Read(MorphSurface surface) =>
            [Shape(surface).Bounds.Width, Shape(surface).Bounds.Height, Shape(surface).CornerRadius.TopLeft, ColorOf(surface).R];

        static void AssertClose(double[] expected, double[] actual, double tolerance)
        {
            for (var i = 0; i < expected.Length; i++)
                Assert.Equal(expected[i], actual[i], tolerance);
        }
    }

    [AvaloniaFact]
    public void ChangesInARowEndOnTheLastContentAloneWithSomethingShownThroughout()
    {
        var surface = ShowSurface(Pill(100, 40));
        for (var i = 1; i <= 8; i++)
        {
            surface.Content = Look(Content(80 + (i % 3 * 40), 30 + (i % 4 * 20)), i % 2 * 10, i % 2 == 0 ? Brushes.Red : null, null);
            Tick();
            Run(3);
            Assert.True(Slots(surface).Max(slot => slot.Opacity) > .2);
        }
        Land(surface);

        Assert.Same(surface.Content, Assert.Single(Slots(surface)).Child);
        Assert.Equal(new Size(160, 30), Shape(surface).Bounds.Size);
        Assert.Same(Brushes.Red, Shape(surface).Background);
        Assert.Equal(new CornerRadius(0), Shape(surface).CornerRadius);
    }

    [AvaloniaFact]
    public void TheOldContentFadesOutUntouchableAndIsLetGo()
    {
        var old = Content(100, 40);
        var surface = ShowSurface(old);
        old.DataContext = "own";
        surface.DataContext = "inherited";

        surface.Content = Content(200, 120);
        Tick();
        Run(5);

        var slots = Slots(surface);
        Assert.Equal(2, slots.Count);
        Assert.False(slots[0].IsHitTestVisible);
        Assert.InRange(slots[0].Opacity, .01, .99);
        Assert.InRange(slots[1].Opacity, .01, .99);
        Assert.IsType<BlurEffect>(slots[0].Effect);
        Assert.IsType<BlurEffect>(slots[1].Effect);
        Assert.True(((ILogical)old).IsAttachedToLogicalTree);
        Land(surface);

        Assert.Null(old.Parent);
        Assert.Null(old.GetVisualParent());
        var shown = Assert.Single(Slots(surface));
        Assert.Equal(1, shown.Opacity);
        Assert.Null(shown.Effect);
        Assert.True(shown.IsHitTestVisible);
    }

    [AvaloniaFact]
    public void TheOldContentLeavesOverTheShortTokenAndTheNewOneArrivesOverHalfAsLongAgain()
    {
        const double headStart = 12; // CORE-TIMER-037
        var surface = ShowSurface(Pill(100, 40));
        surface.Content = Pill(200, 120);
        Tick();

        Frames.Advance((Recipes.Tokens.Short / 2) - headStart);
        Assert.Equal(1 - Eases.OutQuad(.5), Slots(surface)[0].Opacity, Tolerance);
        Assert.Equal(Eases.OutQuad(1d / 3), Slots(surface)[1].Opacity, Tolerance);
        Frames.Advance((Recipes.Tokens.Short / 2) - 1);
        Assert.Equal(2, Slots(surface).Count);
        Frames.Advance(1);
        Assert.InRange(Assert.Single(Slots(surface)).Opacity, .5, .99);
        Frames.Advance(Recipes.Tokens.Short / 2);
        Assert.Equal(1, Slots(surface)[0].Opacity);
    }

    [AvaloniaFact]
    public void AContentSetAgainWhileItLeavesComesBackFromWhereItStands()
    {
        var old = Content(100, 40);
        var surface = ShowSurface(old);
        surface.Content = Content(200, 120);
        Tick();
        Run(4);
        var slot = Slots(surface)[0];
        var opacity = slot.Opacity;

        surface.Content = old;
        Tick();
        Assert.Equal(opacity, slot.Opacity, 2);
        Land(surface);

        Assert.Same(slot, Assert.Single(Slots(surface)));
        Assert.Equal(1, slot.Opacity);
        Assert.Same(old, slot.Child);
        Assert.Equal(new Size(100, 40), Shape(surface).Bounds.Size);
    }

    [AvaloniaFact]
    public void TheSameContentSetAgainDoesNothing()
    {
        var content = Content(100, 40);
        var surface = ShowSurface(content);

        surface.Content = content;
        Tick();

        AssertIdle();
        Assert.Single(Slots(surface));
    }

    [AvaloniaFact]
    public void NoContentTakesTheSurfaceToNothingAndBack()
    {
        var surface = ShowSurface(Pill(100, 40));

        surface.Content = null;
        Tick();
        Run(4);
        Assert.InRange(Shape(surface).Bounds.Width, 1, 99);
        Land(surface);
        Assert.Equal(default, surface.Bounds.Size);

        surface.Content = Pill(120, 60);
        Tick();
        Run(4);
        Assert.InRange(Shape(surface).Bounds.Width, 1, 119);
        Land(surface);
        Assert.Equal(new Size(120, 60), surface.Bounds.Size);
    }

    [AvaloniaFact]
    public void ContentByTemplateSaysWhatTheSurfaceBecomesOnTheTemplatesRoot()
    {
        var view = new MorphSurfaceXamlView();
        var surface = view.Surface;
        surface.Content = "pill";
        Show(view);
        Tick();
        Assert.Equal(new Size(100, 40), surface.Bounds.Size);
        Assert.Equal(new CornerRadius(20), Shape(surface).CornerRadius);
        Assert.Equal("pill", surface.GetVisualDescendants().OfType<TextBlock>().Single().Text);

        surface.Content = 1;
        Tick();
        Run(3);
        Assert.Equal("pill", surface.GetVisualDescendants().OfType<TextBlock>().Single().Text);
        Land(surface);
        Assert.Equal(new CornerRadius(24), Shape(surface).CornerRadius);
        Assert.Equal(Colors.Red, ColorOf(surface));
        Assert.Equal(BoxShadows.Parse("0 8 24 0 #80000000"), Shape(surface).BoxShadow);

        surface.Content = "back";
        Land(surface);
        Assert.Equal(new CornerRadius(20), Shape(surface).CornerRadius);
        Assert.Equal(Colors.Black, ColorOf(surface));
        Assert.Equal(BoxShadows.Parse("0 4 16 0 #40000000"), Shape(surface).BoxShadow);
    }

    [AvaloniaFact]
    public void ANewTemplateRebuildsTheContentInPlace()
    {
        var surface = ShowSurface("text", template: Sized(100, 40));

        surface.ContentTemplate = Sized(160, 60);
        Land(surface);

        Assert.Single(Slots(surface));
        Assert.Equal(new Size(160, 60), surface.Bounds.Size);
    }

    [AvaloniaFact]
    public void BothContentsAreClippedToTheRoundedSurfaceButNotItsShadow()
    {
        var surface = ShowSurface(Look(Content(200, 120, Brushes.Red), 999, Brushes.Blue, BoxShadows.Parse("0 0 20 10 #FF00FF00")));

        surface.Content = Look(Content(60, 40, Brushes.Red), 999, Brushes.Blue, null);
        Tick();
        for (var i = 0; i < 25; i++)
        {
            Run(1);
            var shape = Shape(surface);
            var clip = Assert.IsType<RectangleGeometry>(StageOf(surface).Clip);
            Assert.Equal(shape.Bounds.Width, clip.Rect.Width, Tolerance);
            Assert.Equal(shape.Bounds.Height, clip.Rect.Height, Tolerance);
            Assert.Equal(shape.CornerRadius.TopLeft, clip.RadiusX, Tolerance);
        }
        Assert.False(surface.ClipToBounds);
        Assert.False(Shape(surface).ClipToBounds);
    }

    [AvaloniaFact]
    public void AContentThatFillsItsSpaceEasesAndOvershootSpillsEvenly()
    {
        var wide = new Border { Width = 400, Height = 100 };
        var surface = ShowSurface(Pill(100, 40));
        surface.Content = wide;
        Tick();
        var widest = 0d;
        Assert.Equal(100, Shape(surface).Bounds.Width);
        for (var i = 0; i < 60; i++)
        {
            Run(1);
            var shape = Shape(surface);
            widest = Math.Max(widest, shape.Bounds.Width);
            Assert.Equal(200, shape.TranslatePoint(new Point(shape.Bounds.Width / 2, 0), TopLevel.GetTopLevel(surface)!)!.Value.X, Tolerance);
        }
        Land(surface);
        Assert.True(widest > 401);
        Assert.Equal(400, Shape(surface).Bounds.Width);
    }

    [AvaloniaFact]
    public void AStretchedSurfaceKeepsItsWidthAndEasesItsHeight()
    {
        var surface = ShowSurface(Pill(100, 40), HorizontalAlignment.Stretch);

        surface.Content = Pill(200, 80);
        Tick();
        Run(4);

        Assert.Equal(400, Shape(surface).Bounds.Width);
        Assert.InRange(Shape(surface).Bounds.Height, 41, 79);
        Land(surface);
        Assert.Equal(new Size(400, 80), Shape(surface).Bounds.Size);
    }

    [AvaloniaFact]
    public void ASwapBetweenContentsOfOneSizeStillEasesTheLook()
    {
        var surface = ShowSurface(Pill(100, 40));

        surface.Content = Look(Content(100, 40), 4, Brushes.White, null);
        Tick();
        Run(4);

        Assert.InRange(Shape(surface).CornerRadius.TopLeft, 4.1, 19.9);
        Assert.InRange(ColorOf(surface).R, 1, 254);
        Land(surface);
        Assert.Equal(new CornerRadius(4), Shape(surface).CornerRadius);
    }

    [AvaloniaFact]
    public void ALookOrSizeChangedOnTheContentShownEasesToo()
    {
        var content = Pill(100, 40);
        var surface = ShowSurface(content);

        MorphSurface.SetSurfaceBackground(content, Brushes.White);
        content.Height = 80;
        Tick();
        Run(4);
        Assert.InRange(ColorOf(surface).R, 1, 254);
        Assert.InRange(Shape(surface).Bounds.Height, 41, 79);
        Land(surface);

        Assert.Same(Brushes.White, Shape(surface).Background);
        Assert.Equal(new CornerRadius(40), Shape(surface).CornerRadius);
    }

    [AvaloniaFact]
    public void ABackgroundOfAnotherKindOrNoneBlendsWithoutAJumpAndLandsAsSet()
    {
        var gradient = new LinearGradientBrush { GradientStops = { new(Colors.Red, 0), new(Colors.Blue, 1) } };
        var surface = ShowSurface(Pill(100, 40));
        surface.Background = null;
        Land(surface);
        Assert.Null(Shape(surface).Background);

        surface.Content = Look(Content(200, 80), 0, gradient, null);
        Tick();
        Run(5);
        var half = Assert.IsType<LinearGradientBrush>(Shape(surface).Background).GradientStops[0].Color;
        surface.Content = Look(Content(150, 80), 0, Brushes.Red, null);
        Tick();
        Run(1);
        Assert.InRange(Assert.IsType<LinearGradientBrush>(Shape(surface).Background).GradientStops[0].Color.A, half.A - 40, 255);
        Land(surface);
        Assert.Same(Brushes.Red, Shape(surface).Background);

        surface.Content = Look(Content(100, 80), 0, gradient, null);
        Land(surface);
        Assert.Same(gradient, Shape(surface).Background);
    }

    [AvaloniaFact]
    public void ABackgroundThatCannotBlendLandsAtOnce()
    {
        var visual = new VisualBrush();
        var surface = ShowSurface(Pill(100, 40));

        surface.Content = Look(Content(200, 80), 0, visual, null);
        Tick();
        Run(2);

        Assert.Same(visual, Shape(surface).Background);
        Assert.InRange(Shape(surface).Bounds.Width, 101, 199);
        Land(surface);
        surface.Content = Pill(100, 40);
        Land(surface);
        Assert.Equal(Colors.Black, ColorOf(surface));
    }

    [AvaloniaFact]
    public void MotionReplacesTheShapesSpringAndTakesOnlyTimingAndAnEase()
    {
        var surface = ShowSurface(Pill(100, 40));
        surface.Motion = Presto.Build().Duration(1000).Ease("linear").Delay(100);

        surface.Content = Look(Content(200, 120), 60, Brushes.White, null);
        Tick();
        Frames.Advance(80);
        Tick();
        Assert.Equal(100, Shape(surface).Bounds.Width, Tolerance);
        Assert.Equal(Colors.Black, ColorOf(surface));
        // 100 of delay and 500 of 1000, less the 80 above and the 12 a start is dated back by.
        Frames.Advance(508);
        Tick();
        Assert.Equal(150, Shape(surface).Bounds.Width, Tolerance);
        Assert.Equal(40, Shape(surface).CornerRadius.TopLeft, Tolerance);

        Assert.Throws<NotSupportedException>(() => surface.Motion = Presto.Build().Opacity(0));
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheShapeLandsAtOnceAndTheContentsCrossFade()
    {
        Presto.Defaults.ReducedMotion = true;
        var surface = ShowSurface(Pill(100, 40));

        surface.Content = Look(Content(200, 120), 24, Brushes.Red, null);
        Tick();

        Assert.Equal(new Size(200, 120), Shape(surface).Bounds.Size);
        Assert.Equal(new CornerRadius(24), Shape(surface).CornerRadius);
        Assert.Same(Brushes.Red, Shape(surface).Background);
        Run(3);
        var slots = Slots(surface);
        Assert.Equal(2, slots.Count);
        Assert.All(slots, slot => Assert.InRange(slot.Opacity, .01, .99));
        Assert.All(slots, slot => Assert.Null(slot.Effect));
        Assert.All(slots, slot => Assert.Equal(Matrix.Identity, slot.RenderTransform?.Value ?? Matrix.Identity));
        Land(surface);
        Assert.Equal(1, Assert.Single(Slots(surface)).Opacity);
    }

    [AvaloniaFact]
    public void TheFirstContentAndOneSetWhileDetachedOrHiddenDoNotMorph()
    {
        var surface = ShowSurface(null);
        surface.Content = Pill(100, 40);
        Tick();
        AssertAtRest(surface, 100, 40);

        var panel = (Panel)surface.Parent!;
        panel.Children.Clear();
        surface.Content = Pill(200, 80);
        panel.Children.Add(surface);
        Tick();
        AssertAtRest(surface, 200, 80);

        surface.IsVisible = false;
        surface.Content = Pill(60, 20);
        Tick();
        surface.IsVisible = true;
        Tick();
        AssertAtRest(surface, 60, 20);
    }

    [AvaloniaFact]
    public void DetachingMidMorphLeavesEverythingAtRest()
    {
        var old = Content(100, 40);
        var surface = ShowSurface(old);
        surface.Content = Look(Content(200, 80), 24, Brushes.Red, null);
        Tick();
        Run(4);

        var panel = (Panel)surface.Parent!;
        panel.Children.Clear();
        AssertIdle();
        Assert.Null(old.Parent);
        Assert.Same(Brushes.Red, Shape(surface).Background);
        Assert.Equal(new CornerRadius(24), Shape(surface).CornerRadius);

        panel.Children.Add(surface);
        Tick();
        AssertAtRest(surface, 200, 80);
    }

    [AvaloniaFact]
    public void ThePresenceOfAContentsRootStaysOutOfTheMorph()
    {
        var surface = ShowSurface(Pill(100, 40));
        var inside = new Border { Width = 20, Height = 20 };
        Presence.SetInitial(inside, Presto.Build().Opacity(from: 0, to: 1).Duration(500));
        var root = new Panel { Width = 200, Height = 80, Children = { inside } };
        Presence.SetArrive(root, Presto.Build().Opacity(from: 0, to: 1).Duration(500));
        Presence.SetExit(root, Presto.Build().Opacity(0).Duration(500));

        surface.Content = root;
        Tick();
        Run(2);
        Assert.Equal(1, root.Opacity);
        Assert.InRange(inside.Opacity, 0, .9);
        Land(surface);

        surface.Content = Pill(100, 40);
        Land(surface);
        Assert.Empty(Ghosts(surface));
    }

    // The engine drops what has ended on its next tick.
    private void AssertIdle()
    {
        Frames.Advance(Frame);
        Assert.False(Presto.Engine._hasChildren);
    }

    private void AssertAtRest(MorphSurface surface, double width, double height)
    {
        AssertIdle();
        Assert.Equal(new Size(width, height), surface.Bounds.Size);
        Assert.Equal(new Size(width, height), Shape(surface).Bounds.Size);
        var slot = Assert.Single(Slots(surface));
        Assert.Equal(1, slot.Opacity);
        Assert.Null(slot.Effect);
    }

    private static Border Content(double width, double height, IBrush? background = null) => new() { Width = width, Height = height, Background = background };

    private static Control Pill(double width, double height) => Look(Content(width, height), 999, null, null);

    private static Control Look(Control content, double radius, IBrush? background, BoxShadows? shadow)
    {
        MorphSurface.SetSurfaceCornerRadius(content, new CornerRadius(radius));
        MorphSurface.SetSurfaceBackground(content, background);
        MorphSurface.SetSurfaceBoxShadow(content, shadow);
        return content;
    }

    private static Border Text(double width) => new()
    {
        Width = width,
        Child = new TextBlock { Text = string.Join(' ', Enumerable.Repeat("wrap", 20)), TextWrapping = TextWrapping.Wrap },
    };

    private static TextBlock TextOf(Border content) => (TextBlock)content.Child!;

    private static FuncDataTemplate<object> Sized(double width, double height) => new((_, _) => Content(width, height));

    private static Control StageOf(MorphSurface surface) => Shape(surface).Child!;

    private static Color ColorOf(MorphSurface surface) => ((ISolidColorBrush)Shape(surface).Background!).Color;
}
