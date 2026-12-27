using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="AnimatedText"/> against the <see cref="TextBlock"/> it has to lay out and draw like.</summary>
public sealed class AnimatedTextTests : CompositorTestBase
{
    private const string Sentence = "AVATAR Type, wavy 1180 fit (so)!\nTo. Yes, a wide one!";

    private static void Configure(Control control, string look)
    {
        control.SetValue(TextBlock.TextProperty, Sentence);
        control.SetValue(TextBlock.FontFamilyProperty, Inter);
        control.SetValue(TextBlock.FontSizeProperty, 23d);
        control.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        control.SetValue(TextBlock.ForegroundProperty, Brushes.Black);
        switch (look)
        {
            case "single line":
                control.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
                break;
            case "centered":
                control.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
                break;
            case "justified":
                control.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Justify);
                break;
            case "right to left":
                control.SetValue(Visual.FlowDirectionProperty, FlowDirection.RightToLeft);
                break;
            case "spaced":
                control.SetValue(TextBlock.LetterSpacingProperty, 2.3);
                control.SetValue(TextBlock.LineHeightProperty, 41d);
                break;
            case "features":
                control.SetValue(TextBlock.FontFeaturesProperty, [FontFeature.Parse("+tnum")]);
                control.SetValue(TextBlock.FontWeightProperty, FontWeight.Bold);
                break;
            case "padded":
                control.SetValue(TextBlock.PaddingProperty, new Thickness(7.4, 11.6, 3.2, 5));
                break;
            case "ligatures":
                control.SetValue(TextBlock.TextProperty, "fit office final");
                control.SetValue(TextBlock.FontFamilyProperty, ArchivoVariable);
                break;
            case "hebrew":
                control.SetValue(TextBlock.TextProperty, "שָׁלוֹם (עולם), abc 12 יופי\nתודה");
                control.SetValue(TextBlock.FontFamilyProperty, Hebrew);
                control.SetValue(Visual.FlowDirectionProperty, FlowDirection.RightToLeft);
                break;
            case "cut short":
                control.VerticalAlignment = VerticalAlignment.Center;
                control.Height = 19;
                break;
        }
    }

    private static IBrush Gradient(string kind)
    {
        GradientStops stops = [new(Colors.Crimson, 0), new(Colors.Gold, .4), new(Colors.SteelBlue, 1)];
        GradientBrush brush = kind switch
        {
            "linear" => new LinearGradientBrush { StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.BottomRight },
            "radial" => new RadialGradientBrush { GradientOrigin = new RelativePoint(.3, .4, RelativeUnit.Relative), RadiusX = RelativeScalar.Parse("60%"), RadiusY = RelativeScalar.Parse("90%") },
            _ => new ConicGradientBrush { Angle = 40 },
        };
        brush.GradientStops = stops;
        brush.Opacity = .9;
        brush.RelativeTransform = new TranslateTransform(.1, 0);
        brush.Transform = new RotateTransform(12);
        brush.TransformOrigin = RelativePoint.Center;
        return brush;
    }

    private static T Shown<T>(T control, double width = 260) where T : Control
    {
        new Window { Content = new StackPanel { Width = width, HorizontalAlignment = HorizontalAlignment.Left, Children = { control } }, Background = Brushes.White, Width = 320, Height = 220 }.Show();
        Tick();
        return control;
    }

    private static (TextBlock Block, AnimatedText Text) Pair(string look)
    {
        // A text block cuts off the ink that leaves its bounds, which an animated text never does.
        TextBlock block = new() { ClipToBounds = false };
        AnimatedText text = new();
        Configure(block, look);
        Configure(text, look);
        return (Shown(block), Shown(text));
    }

    private static double GlyphY(GlyphPiece glyph) => Convert.ToDouble(Presto.Get(glyph, "Y"));

    private static AnimatedText ShowSentence()
    {
        AnimatedText text = new();
        Configure(text, "plain");
        return Shown(text);
    }

    private static void AssertDrawsLike(TextBlock block, AnimatedText text)
    {
        var expected = Capture(block);
        Assert.Contains(expected, channel => channel != 255);
        Assert.Equal(expected, Capture(text));
    }

    [AvaloniaTheory]
    [InlineData("plain")]
    [InlineData("centered")]
    [InlineData("justified")]
    [InlineData("right to left")]
    [InlineData("spaced")]
    [InlineData("padded")]
    [InlineData("ligatures")]
    public void SlotsAreWhereTheLayoutPutsTheText(string look)
    {
        var (block, text) = Pair(look);
        var padding = LayoutHelper.RoundLayoutThickness(block.Padding, 1);
        var at = 0;

        Assert.NotEmpty(text.Glyphs);
        foreach (var glyph in text.Glyphs)
        {
            at = text.Text!.IndexOf(glyph.Text, at, StringComparison.Ordinal);
            var expected = Assert.Single(block.TextLayout.HitTestTextRange(at, glyph.Text.Length)).Translate(new Vector(padding.Left, padding.Top));
            Assert.Equal(expected.X, glyph.Slot.X, 6);
            Assert.Equal(expected.Y, glyph.Slot.Y, 6);
            Assert.Equal(expected.Width, glyph.Slot.Width, 6);
            Assert.Equal(expected.Height, glyph.Slot.Height, 6);
            at += glyph.Text.Length;
        }
    }

    [AvaloniaTheory]
    [InlineData("plain")]
    [InlineData("single line")]
    [InlineData("centered")]
    [InlineData("justified")]
    [InlineData("right to left")]
    [InlineData("spaced")]
    [InlineData("features")]
    [InlineData("padded")]
    [InlineData("ligatures")]
    [InlineData("hebrew")]
    [InlineData("cut short")]
    public void AtRestItHasTheSizeAndDrawingOfATextBlockWithTheSameProperties(string look)
    {
        var (block, text) = Pair(look);

        Assert.Equal(block.DesiredSize, text.DesiredSize);
        Assert.Equal(block.Bounds, text.Bounds);
        AssertDrawsLike(block, text);
    }

    [AvaloniaTheory]
    [InlineData("linear")]
    [InlineData("radial")]
    [InlineData("conic")]
    public void AGradientRunsAcrossEachLineAsOnATextBlock(string kind)
    {
        var (block, text) = Pair("centered");
        block.Foreground = text.Foreground = Gradient(kind);
        Run(2);

        AssertDrawsLike(block, text);
    }

    [AvaloniaFact]
    public void PiecesAreInReadingOrderAndKnowTheirWordAndLine()
    {
        AnimatedText text = new() { Text = "ab  cé\n\nf!" };
        Shown(text);

        Assert.Equal(["a", "b", "c", "é", "f", "!"], text.Glyphs.Select(glyph => glyph.Text));
        Assert.Equal(TextSplitter.CharsOf(text.Text), text.Glyphs.Select(glyph => glyph.Text));
        Assert.Equal([0, 0, 1, 1, 2, 2], text.Glyphs.Select(glyph => glyph.WordIndex));
        Assert.Equal([0, 0, 0, 0, 2, 2], text.Glyphs.Select(glyph => glyph.LineIndex));
        Assert.Equal([0, 1, 2, 3, 0, 1], text.Glyphs.Select(glyph => glyph.IndexInLine));
        Assert.Equal(["ab", "cé", "f!"], text.Words.Select(word => word.Text));
        Assert.Equal([0, 0, 2], text.Words.Select(word => word.LineIndex));
        Assert.Equal([0, 1, 0], text.Words.Select(word => word.IndexInLine));
        Assert.Equal(["ab  cé", "", "f!"], text.Lines.Select(line => line.Text));
        Assert.Equal([0, 2, 2], text.Lines.Select(line => line.WordIndex));
        Assert.All([text.Glyphs, text.Words, text.Lines], pieces => Assert.Equal(Enumerable.Range(0, pieces.Count), pieces.Select(piece => piece.Index)));
        Assert.Equal(text.Glyphs[2].Slot.Union(text.Glyphs[3].Slot), text.Words[1].Slot);
        Assert.Equal(text.Lines[0].Slot, text.Words[0].Slot.Union(text.Words[1].Slot));
    }

    [AvaloniaFact]
    public void RightToLeftFlowKeepsReadingOrderWhereItMovesTheGlyphs()
    {
        AnimatedText text = new() { Text = "Hi?!\nyou", FontFamily = Inter, FlowDirection = FlowDirection.RightToLeft };
        Shown(text);

        Assert.Equal(["H", "i", "?", "!", "y", "o", "u"], text.Glyphs.Select(glyph => glyph.Text));
        Assert.Equal(["!", "?", "H", "i"], text.Glyphs.Take(4).OrderBy(glyph => glyph.Slot.X).Select(glyph => glyph.Text));
        Assert.Equal(["Hi?!", "you"], text.Words.Select(word => word.Text));
    }

    [AvaloniaFact]
    public void ALigatureIsOneGlyphWithTheTextOfAllItsCharacters()
    {
        AnimatedText text = new() { Text = "afire", FontFamily = ArchivoVariable };
        Shown(text);

        Assert.Equal(["a", "fi", "r", "e"], text.Glyphs.Select(glyph => glyph.Text));
    }

    [AvaloniaTheory]
    [InlineData("text")]
    [InlineData("width")]
    [InlineData("font")]
    public void ALayoutChangeReplacesTheGlyphsOnceAndRunsTheEffectsAgainKeepingTheirTime(string change)
    {
        var text = ShowSentence();
        var cleaned = new List<GlyphPiece>();
        var seen = new List<GlyphPiece>();
        Timer timer = null!;
        text.AddEffect(control =>
        {
            var first = control.Glyphs[0];
            seen.Add(first);
            return () => cleaned.Add(first);
        });
        text.AddEffect(_ => timer = Presto.CreateTimer(new() { Duration = 1000 }));
        Assert.Single(seen);
        Frames.Advance(300);
        var before = timer;
        var time = timer.CurrentTime;

        if (change == "text")
            text.Text = "Another one";
        else if (change == "width")
            ((StackPanel)text.Parent!).Width = 180;
        else
            (text.FontSize, text.FontWeight, text.LetterSpacing) = (17, FontWeight.Bold, 1);
        Tick();

        Assert.Equal(2, seen.Count);
        Assert.NotSame(seen[0], seen[1]);
        Assert.Equal([seen[0]], cleaned);
        Assert.NotSame(before, timer);
        Assert.True(time > 0);
        Assert.Equal(time, timer.CurrentTime, 3);

        TextBlock block = new() { Text = text.Text, FontFamily = Inter, FontSize = text.FontSize, FontWeight = text.FontWeight, LetterSpacing = text.LetterSpacing, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Black };
        AssertDrawsLike(Shown(block, ((StackPanel)text.Parent!).Width), text);
    }

    [AvaloniaFact]
    public void AnEffectAddedBeforeTheFirstLayoutWaitsForTheGlyphs()
    {
        var counts = new List<int>();
        var text = new AnimatedText { Text = "abc" }.AddEffect(control =>
        {
            counts.Add(control.Glyphs.Count);
            return (Action?)null;
        });
        Assert.Empty(counts);

        Shown(text);

        Assert.Equal([3], counts);
    }

    [AvaloniaTheory]
    [InlineData("action")]
    [InlineData("timer")]
    [InlineData("UI thread")]
    [InlineData("compositor")]
    public void ARemovedEffectIsUndoneAndNotRunAgain(string kind)
    {
        var text = ShowSentence();
        var runs = 0;
        var undone = false;
        var rise = Presto.Build().Y(-10).Duration(1000).Ease(Eases.None);
        Func<AnimatedText, Action?> action = _ =>
        {
            runs++;
            return () => undone = true;
        };
        Func<AnimatedText, Timer> timer = control =>
        {
            runs++;
            return PrestoAvalonia.Animate(control.Glyphs, rise, AnimationThread.UIThread).UIThread!;
        };
        Func<AnimatedText, ThreadedAnimation> animation = control =>
        {
            runs++;
            return PrestoAvalonia.Animate(control.Glyphs, rise, kind == "compositor" ? AnimationThread.Compositor : AnimationThread.UIThread);
        };
        _ = kind switch { "action" => text.AddEffect(action), "timer" => text.AddEffect(timer), _ => text.AddEffect(animation) };
        Run(10);
        Assert.Equal(kind != "action", GlyphY(text.Glyphs[0]) < 0);

        _ = kind switch { "action" => text.RemoveEffect(action), "timer" => text.RemoveEffect(timer), _ => text.RemoveEffect(animation) };
        Tick();

        Assert.Equal(kind == "action", undone);
        Assert.All(text.Glyphs, glyph => Assert.Equal(0, GlyphY(glyph)));
        ((StackPanel)text.Parent!).Width = 180;
        Tick();
        Assert.Equal(1, runs);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void AWaveAddedAsAnEffectGoesOnOverTheGlyphsAResizeMakes(AnimationThread thread)
    {
        var text = ShowSentence();
        var wave = Presto.Build().Y(-10).Duration(1000).Ease(Eases.None);
        text.AddEffect(control => PrestoAvalonia.Animate(control.Glyphs, wave, thread));
        Run(19);
        var old = text.Glyphs;
        var reached = GlyphY(old[0]);

        ((StackPanel)text.Parent!).Width = 180;
        Tick();

        Assert.NotSame(old, text.Glyphs);
        Assert.InRange(reached, -3.4, -2.6);
        Assert.All(text.Glyphs, glyph => Assert.Equal(reached, GlyphY(glyph), .2));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void ARevealThatHasFinishedStaysFinishedOverTheGlyphsAResizeMakes(AnimationThread thread)
    {
        var text = ShowSentence();
        var reveal = Recipes.CharCascade(duration: 200, pieceStep: 5);
        ThreadedAnimation? played = null;
        text.AddEffect(control => played = PrestoAvalonia.Animate(control.Glyphs, reveal, thread));
        Run(60);
        Assert.True(played!.OnCompositor ? played.Compositor!.Completed : played.UIThread!.Completed);

        // The first width breaks the lines elsewhere but keeps their count and so the length of the run; the second adds lines.
        foreach (var width in (double[])[280, 180])
        {
            var old = text.Glyphs;
            ((StackPanel)text.Parent!).Width = width;
            Tick();
            Assert.NotSame(old, text.Glyphs);
            for (var frame = 0; frame < 2; frame++)
            {
                Assert.All(text.Glyphs, glyph =>
                {
                    Assert.Equal(0, GlyphY(glyph), 3);
                    Assert.Equal(1, Convert.ToDouble(Presto.Get(glyph, "Opacity")), 3);
                });
                Run(1);
            }
        }
    }

    [AvaloniaTheory]
    [InlineData("plain", false)]
    [InlineData("centered", true)]
    [InlineData("justified", true)]
    public void AWidthChangeReplacesTheGlyphsOnlyWhenItMovesText(string look, bool replaced)
    {
        AnimatedText text = new();
        Configure(text, look);
        Shown(text);
        var glyphs = text.Glyphs;
        var runs = 0;
        text.AddEffect(_ =>
        {
            runs++;
            return (Action?)null;
        });

        // Every line keeps its text at this width.
        ((StackPanel)text.Parent!).Width = 240;
        Tick();

        Assert.Equal(replaced, !ReferenceEquals(glyphs, text.Glyphs));
        Assert.Equal(replaced ? 2 : 1, runs);
        TextBlock block = new();
        Configure(block, look);
        AssertDrawsLike(Shown(block, 240), text);
    }

    [AvaloniaFact]
    public void LayoutsWithinOneFrameReplaceTheGlyphsOnceAndTheLatestAtTheNextFrame()
    {
        var text = ShowSentence();
        var panel = (StackPanel)text.Parent!;
        Tick();
        var cut = new List<int>();
        text.AddEffect(control =>
        {
            cut.Add(control.Lines.Count);
            return (Action?)null;
        });

        foreach (var width in (double[])[280, 180, 150, 130])
        {
            panel.Width = width;
            panel.UpdateLayout();
        }

        Assert.Equal([3, 3], cut);
        Tick();
        Assert.Equal([3, 3, 6], cut);
        TextBlock block = new();
        Configure(block, "plain");
        AssertDrawsLike(Shown(block, 130), text);
    }

    [AvaloniaFact]
    public void AForegroundAHeightOrAPositionChangeKeepsTheGlyphs()
    {
        var text = ShowSentence();
        var glyphs = text.Glyphs;

        text.Foreground = Brushes.Red;
        text.Height = 150;
        text.Margin = new Thickness(0, 9, 0, 0);
        Run(2);

        Assert.Same(glyphs, text.Glyphs);
        TextBlock block = new();
        Configure(block, "plain");
        (block.Foreground, block.Height, block.Margin) = (text.Foreground, text.Height, text.Margin);
        AssertDrawsLike(Shown(block), text);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAnimationOfItsForegroundDrawsAsOnATextBlock(bool gradient)
    {
        var (block, text) = Pair("centered");
        var glyphs = text.Glyphs;
        foreach (var control in (Control[])[block, text])
            Presto.Animate(control, new() { ["Foreground"] = gradient ? TweenValue.Of(Gradient("linear")) : "#ff0000", Duration = 400, Ease = "linear" });

        var last = Capture(text);
        for (var i = 0; i < 3; i++)
        {
            Run(5);
            // The glyphs trail by a compositor frame.
            Tick();
            AssertDrawsLike(block, text);
            Assert.NotEqual(last, last = Capture(text));
        }
        Assert.Same(glyphs, text.Glyphs);
    }

    [AvaloniaFact]
    public void AForegroundIsDrawnWhicheverThreadIsAskedFor()
    {
        var (block, text) = Pair("plain");
        AnimationParams red = new() { ["Foreground"] = "#ff0000", Duration = 100, Ease = "linear" };

        Presto.Animate(block, red);
        Assert.False(PrestoAvalonia.Animate(text, red, AnimationThread.PreferCompositor).OnCompositor);
        Assert.Throws<NotSupportedException>(() => PrestoAvalonia.Animate(text, red, AnimationThread.Compositor));

        Run(20);
        AssertDrawsLike(block, text);
    }

    [AvaloniaFact]
    public void AnInheritedForegroundThatPlaysOnTheCompositorShowsOnceItHasEnded()
    {
        var (block, text) = Pair("plain");
        foreach (var control in (Control[])[block, text])
        {
            TopLevel.GetTopLevel(control)!.Foreground = Brushes.Black;
            control.ClearValue(TextBlock.ForegroundProperty);
        }
        Run(2);
        var black = Capture(text);

        AnimationParams red = new() { ["Foreground"] = "#ff0000", Duration = 100 };
        foreach (var control in (Control[])[block, text])
            Assert.True(PrestoAvalonia.Animate(TopLevel.GetTopLevel(control), red, AnimationThread.PreferCompositor).OnCompositor);
        Run(3);
        Assert.NotEqual(black, Capture(block));
        Assert.Equal(black, Capture(text));

        Run(20);
        AssertDrawsLike(block, text);
        Assert.NotEqual(black, Capture(text));
    }

    [AvaloniaFact]
    public void RemovingItBeforeItsGlyphsAreMadeLeavesThemForTheNextTime()
    {
        var text = ShowSentence();
        var panel = (StackPanel)text.Parent!;
        var glyphs = text.Glyphs;
        EventHandler remove = null!;
        remove = (_, _) =>
        {
            panel.LayoutUpdated -= remove;
            panel.Children.Clear();
        };
        panel.LayoutUpdated += remove;
        text.Text = "Other words";
        Tick();
        Assert.Same(glyphs, text.Glyphs);

        panel.Children.Add(text);
        Tick();
        Assert.Equal("Otherwords", string.Concat(text.Glyphs.Select(glyph => glyph.Text)));
    }

    [AvaloniaFact]
    public void AForegroundBrushChangedInPlaceIsFollowedWhileTheControlIsShown()
    {
        var (block, text) = Pair("plain");
        var brush = (LinearGradientBrush)Gradient("linear");
        block.Foreground = text.Foreground = brush;
        Run(2);

        AssertFollows(() => brush.Opacity = .5);
        AssertFollows(() => brush.GradientStops[0].Color = Colors.Lime);
        AssertFollows(() => brush.GradientStops.Insert(2, new GradientStop(Colors.Black, .6)));
        AssertFollows(() => brush.GradientStops[2].Color = Colors.Blue);
        AssertFollows(() => brush.GradientStops = [new(Colors.Red, 0), new(Colors.Blue, 1)]);
        AssertFollows(() => brush.GradientStops[1].Offset = .5);

        var panel = (StackPanel)text.Parent!;
        AssertFollows(() =>
        {
            panel.Children.Clear();
            brush.GradientStops[1].Color = Colors.Gold;
            panel.Children.Add(text);
        });
        AssertFollows(() => brush.GradientStops[1].Color = Colors.Green);

        void AssertFollows(Action change)
        {
            var before = Capture(text);
            change();
            Run(2);
            AssertDrawsLike(block, text);
            Assert.NotEqual(before, Capture(text));
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AttachingAgainShowsTheSameGlyphs(bool otherWindow)
    {
        var text = ShowSentence();
        var panel = (StackPanel)text.Parent!;
        var frame = Capture(text);
        var glyphs = text.Glyphs;
        var runs = 0;
        text.AddEffect(_ =>
        {
            runs++;
            return (Action?)null;
        });

        panel.Children.Clear();
        Tick();
        Assert.Null(ElementComposition.GetElementChildVisual(text));
        Assert.All(text.Glyphs.Concat(text.Words).Concat(text.Lines), piece => Assert.Null(piece.Visual));
        Assert.DoesNotContain(Capture(panel), channel => channel != 255);

        if (otherWindow)
            Shown(text);
        else
            panel.Children.Add(text);
        Tick();

        Assert.Same(glyphs, text.Glyphs);
        Assert.Equal(1, runs);
        Assert.Equal(frame, Capture(text));
    }

    [AvaloniaFact]
    public void GlyphAtFindsTheGlyphWhoseSlotHoldsThePoint()
    {
        AnimatedText text = new() { Text = "ab c\nd", FontSize = 30, LineHeight = 50, Padding = new Thickness(10) };
        Shown(text);

        foreach (var glyph in text.Glyphs)
        {
            Assert.Same(glyph, text.GlyphAt(glyph.Slot.Center));
            Assert.Same(glyph, text.GlyphAt(glyph.Slot.TopLeft + new Point(.1, .1)));
        }
        Assert.Null(text.GlyphAt(new Point(text.Glyphs[1].Slot.Right + 1, text.Glyphs[1].Slot.Center.Y)));
        Assert.Null(text.GlyphAt(new Point(text.Glyphs[2].Slot.X, text.Glyphs[3].Slot.Center.Y)));
        Assert.Null(text.GlyphAt(new Point(5, 5)));
        Assert.Null(text.GlyphAt(new Point(-5, 900)));
    }

    [AvaloniaFact]
    public void ThePointerReachesItAnywhereInItsBounds()
    {
        var text = ShowSentence();
        Point? moved = null;
        text.PointerMoved += (_, e) => moved = e.GetPosition(text);

        WindowOf(text).MouseMove(new Point(text.Bounds.Right - 2, text.Bounds.Y + 2));

        Assert.Equal(new Point(text.Bounds.Width - 2, 2), moved);
    }

    [AvaloniaFact]
    public void ItsAutomationNameIsItsTextAndItsGlyphsAreNotInTheTree()
    {
        var text = ShowSentence();
        var peer = ControlAutomationPeer.CreatePeerForElement(text);

        Assert.Equal(Sentence, peer.GetName());
        Assert.Equal(AutomationControlType.Text, peer.GetAutomationControlType());
        Assert.Empty(peer.GetChildren());
    }
}
