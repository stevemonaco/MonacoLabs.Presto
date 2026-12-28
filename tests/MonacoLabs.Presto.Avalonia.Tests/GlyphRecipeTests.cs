using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Text;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Recipes.WriteIn"/> and <see cref="Recipes.MorphGlyphs"/>: what they split, play and end as.</summary>
public sealed class GlyphRecipeTests : BridgeTestBase
{
    [AvaloniaFact]
    public void WriteInTracesUnfilledOutlinesInReadingOrderThenEndsAsPlainText()
    {
        var block = Shown("Hi");
        var write = Recipes.WriteIn(block);
        var pieces = TextSplitter.Of(block)!.Chars.Cast<Path>().ToArray();
        write.Pause();
        write.Seek(Recipes.Tokens.StaggerStep / 2);

        Assert.All(pieces, p => Assert.Equal(0, ((ISolidColorBrush)p.Fill!).Color.A));
        Assert.Same(block.Foreground, pieces[0].Stroke);
        Assert.True(pieces[0].StrokeDashArray![0] > 0);
        Assert.Equal(0, pieces[1].StrokeDashArray![0]);

        write.Seek(Recipes.Tokens.StaggerStep + Recipes.Tokens.Long + Recipes.Tokens.Medium / 2);
        Assert.InRange(((ISolidColorBrush)pieces[0].Fill!).Color.A, 1, 254);
        write.Resume();
        RunUntil(() => write.Completed);
        AssertPlain(block, "Hi");
    }

    [AvaloniaFact]
    public void WritingInAgainMidWriteCompletesTheFirst()
    {
        var block = Shown("Hi");
        var first = Recipes.WriteIn(block);
        Frames.Advance(100, 10);
        var second = Recipes.WriteIn(block);

        Assert.True(first.Completed);
        Assert.All(TextSplitter.Of(block)!.Chars, c => Assert.IsType<Path>(c));
        RunUntil(() => second.Completed);
        AssertPlain(block, "Hi");
    }

    [AvaloniaFact]
    public void ReducedWriteInFadesTheBlockInWithoutSplitting()
    {
        var block = Shown("Hi");
        Presto.Defaults.ReducedMotion = true;
        var write = Recipes.WriteIn(block);

        Assert.Null(TextSplitter.Of(block));
        Assert.Equal(Recipes.Tokens.Short, write.Duration, 1);
        write.Pause();
        write.Seek(0);
        Assert.Equal(0, block.Opacity);
        write.Seek(write.Duration);
        Assert.Equal(1, block.Opacity);
    }

    [AvaloniaFact]
    public void MorphGlyphsMorphsEachOutlineIntoTheCharacterAtItsPositionAndEndsAsPlainText()
    {
        var block = Shown("ab");
        var old = Outline("a", block);
        var morph = Recipes.MorphGlyphs(block, "cd");
        var pieces = Pieces(block).Cast<Path>().ToArray();
        morph.Pause();
        morph.Seek(0);

        Assert.Equal(2, pieces.Length);
        AssertNear(old, pieces[0].Data!.Bounds);
        morph.Seek(Recipes.Tokens.Long - 0.01);
        AssertNear(Outline("c", block), pieces[0].Data!.Bounds);
        morph.Resume();
        RunUntil(() => morph.Completed);
        AssertPlain(block, "cd");
        Assert.Empty(Pieces(block));
    }

    [AvaloniaFact]
    public void MorphGlyphsEqualCharactersInPlaceStayAsTheBlocksText()
    {
        var block = Shown("ab");
        var morph = Recipes.MorphGlyphs(block, "ac");

        Assert.Single(Pieces(block));
        var runs = block.Inlines!.Cast<Run>().ToArray();
        Assert.Equal(["a", "c"], runs.Select(r => r.Text));
        Assert.NotEqual(0, ((ISolidColorBrush)runs[0].Foreground!).Color.A);
        Assert.Equal(0, ((ISolidColorBrush)runs[1].Foreground!).Color.A);
        RunUntil(() => morph.Completed);
        AssertPlain(block, "ac");
    }

    [AvaloniaFact]
    public void MorphGlyphsAnEqualCharacterWhoseSlotMovedSlides()
    {
        var block = Shown("a");
        block.TextAlignment = TextAlignment.Center;
        block.UpdateLayout();
        var old = Slot(block, 0).Position;
        var morph = Recipes.MorphGlyphs(block, "aa");
        var slide = Assert.IsType<Path>(Pieces(block)[0]);
        var shape = slide.Data;
        morph.Pause();
        morph.Seek(0);

        AssertAt(old, Drawn(slide, block));
        morph.Seek(Recipes.Tokens.Long - 0.01);
        AssertAt(Slot(block, 0).Position, Drawn(slide, block));
        Assert.Same(shape, slide.Data);
        morph.Resume();
        RunUntil(() => morph.Completed);
        AssertPlain(block, "aa");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MorphGlyphsNoChangeAddsNoHostAndCompletesAtOnce(bool hold)
    {
        var block = Shown("12");
        var adorners = AdornerLayer.GetAdornerLayer(block)!.Children.Count;
        var overlays = OverlayLayer.GetOverlayLayer(block)!.Children.Count;

        var morph = Recipes.MorphGlyphs(block, "12", hold: hold);

        Assert.True(morph.Completed);
        Assert.Equal(adorners, AdornerLayer.GetAdornerLayer(block)!.Children.Count);
        Assert.Equal(overlays, OverlayLayer.GetOverlayLayer(block)!.Children.Count);
        Assert.True(double.IsNaN(block.Width));
        AssertPlain(block, "12");
    }

    [AvaloniaFact]
    public void MorphGlyphsOnlyTheChangedDigitsGetPieces()
    {
        var block = new TextBlock { Text = "24:10", FontFamily = Inter, FontSize = 40, FontFeatures = [FontFeature.Parse("+tnum")] };
        Show(block);
        var morph = Recipes.MorphGlyphs(block, "24:09");

        Assert.Equal(2, Pieces(block).OfType<Path>().Count());
        var runs = block.Inlines!.Cast<Run>().ToArray();
        Assert.Equal(["24:", "0", "9"], runs.Select(r => r.Text));
        Assert.NotEqual(0, ((ISolidColorBrush)runs[0].Foreground!).Color.A);
        RunUntil(() => morph.Completed);
        AssertPlain(block, "24:09");
    }

    [AvaloniaFact]
    public void MorphGlyphsPiecesFollowAScaledViewbox()
    {
        var block = new TextBlock { Text = "ab", FontSize = 40 };
        var window = Show(new Viewbox { Child = block });
        var morph = Recipes.MorphGlyphs(block, "cd");
        var second = Pieces(block)[1];
        morph.Pause();
        morph.Seek(Recipes.Tokens.Long - 0.01);

        Assert.True(block.TranslatePoint(new Point(10, 0), window)!.Value.X - block.TranslatePoint(default, window)!.Value.X > 20);
        AssertAt(block.TranslatePoint(Slot(block, 1).Position, window)!.Value, second.TranslatePoint(default, window)!.Value);
        morph.Resume();
        RunUntil(() => morph.Completed);
    }

    [AvaloniaFact]
    public void ANumberKeepsItsUnitsColumnAndAnExtraDigitGrowsFromItsSlotCenter()
    {
        var block = Shown("9");
        block.TextAlignment = TextAlignment.Right;
        block.UpdateLayout();
        var nine = Slot(block, 0).Position;
        var morph = Recipes.MorphGlyphs(block, "10");
        var pieces = Pieces(block);
        morph.Pause();
        morph.Seek(0);

        AssertAt(nine, Drawn(pieces[1], block));
        AssertAt(Slot(block, 0).Center, Drawn(pieces[0], block));
        morph.Seek(Recipes.Tokens.Long - 0.01);
        AssertAt(nine, Drawn(pieces[1], block));
        morph.Resume();
        RunUntil(() => morph.Completed);
        AssertPlain(block, "10");
    }

    [AvaloniaFact]
    public void AClockLosingAMinuteDigitPairsFromTheEnd()
    {
        var block = new TextBlock { Text = "100:00", FontFamily = Inter, FontSize = 40, FontFeatures = [FontFeature.Parse("+tnum")], TextAlignment = TextAlignment.Right };
        Show(block);
        var (one, units) = (Slot(block, 0).Position, Slot(block, 5).Position);
        var morph = Recipes.MorphGlyphs(block, "99:59");
        var pieces = Pieces(block);
        morph.Pause();
        morph.Seek(0);

        Assert.Equal(5, pieces.Length);
        AssertAt(units, Drawn(pieces[3], block));
        AssertAt(one, Drawn(pieces[4], block));
        morph.Seek(Recipes.Tokens.Long - 0.01);
        Assert.Equal(0, Convert.ToDouble(PrestoAvalonia.Get(pieces[4], "Scale")), 0.05);
        morph.Resume();
        RunUntil(() => morph.Completed);
        AssertPlain(block, "99:59");
    }

    [AvaloniaFact]
    public void ALabelAndANumeralPairFromTheStart()
    {
        var block = Shown("10:00");
        var last = Slot(block, 4).Position;
        var morph = Recipes.MorphGlyphs(block, "DONE");
        var collapsing = Pieces(block)[^1];
        morph.Pause();
        morph.Seek(0);

        AssertAt(last, Drawn(collapsing, block));
        morph.Resume();
        RunUntil(() => morph.Completed);
        AssertPlain(block, "DONE");
    }

    [AvaloniaFact]
    public void AnExtraOldDigitCollapsesIntoItsSlotCenterAndIsDismissed()
    {
        var block = Shown("10");
        var adorners = AdornerLayer.GetAdornerLayer(block)!.Children.Count;
        var morph = Recipes.MorphGlyphs(block, "9");
        var collapsing = Pieces(block)[1];
        morph.Pause();
        morph.Seek(Recipes.Tokens.Long - 0.01);

        Assert.Equal(0, Convert.ToDouble(PrestoAvalonia.Get(collapsing, "Scale")), 0.05);
        morph.Resume();
        RunUntil(() => morph.Completed);
        Assert.Equal(adorners, AdornerLayer.GetAdornerLayer(block)!.Children.Count);
        AssertPlain(block, "9");
    }

    [AvaloniaFact]
    public void MorphGlyphsALeavingCharacterIsAnOutlineInTheForeground()
    {
        var block = Shown("ab");
        var overlays = OverlayLayer.GetOverlayLayer(block)!.Children.Count;
        var morph = Recipes.MorphGlyphs(block, "a");

        var leaving = Assert.IsType<Path>(Assert.Single(Pieces(block)));
        Assert.Same(block.Foreground, leaving.Fill);
        Assert.Equal(overlays, OverlayLayer.GetOverlayLayer(block)!.Children.Count);
        RunUntil(() => morph.Completed);
        AssertPlain(block, "a");
    }

    [AvaloniaFact]
    public void APairWithoutAnOutlineCrossfades()
    {
        var block = Shown("a😀");
        var morph = Recipes.MorphGlyphs(block, "a😎");
        var pieces = Pieces(block);
        var (entering, leaving) = (Assert.IsType<TextBlock>(pieces[0]), Assert.IsType<TextBlock>(pieces[1]));
        morph.Pause();
        morph.Seek(0);

        Assert.Equal(0, entering.Opacity);
        Assert.Equal(1, leaving.Opacity);
        morph.Seek(Recipes.Tokens.Long);
        Assert.Equal(1, entering.Opacity);
        Assert.Equal(0, leaving.Opacity);
        morph.Resume();
        RunUntil(() => morph.Completed);
        AssertPlain(block, "a😎");
    }

    [AvaloniaFact]
    public void MorphGlyphsASetTextMidMorphCompletesAndKeepsIt()
    {
        var source = new TextBlock { Text = "12" };
        var block = new TextBlock { FontSize = 40, [!TextBlock.TextProperty] = source[!TextBlock.TextProperty] };
        Show(block);
        var morph = Recipes.MorphGlyphs(block, "34");
        Frames.Advance(100, 10);

        source.Text = "56";

        Assert.True(morph.Completed);
        AssertPlain(block, "56");
        Assert.Empty(Pieces(block));
        Assert.True(double.IsNaN(block.Width));
        source.Text = "78";
        Assert.Equal("78", block.Text);
    }

    [AvaloniaFact]
    public void MorphGlyphsABlockWithoutAnAdornerLayerCompletesAtOnce()
    {
        var block = new TextBlock { Text = "12", FontSize = 40 };
        var window = new Window
        {
            Content = block,
            Template = new FuncControlTemplate<Window>((w, _) => new ContentPresenter { Name = "PART_ContentPresenter", [!ContentPresenter.ContentProperty] = w[!ContentControl.ContentProperty] }),
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Null(AdornerLayer.GetAdornerLayer(block));

        var morph = Recipes.MorphGlyphs(block, "9");

        Assert.True(morph.Completed);
        Assert.Equal(1, block.Opacity);
        AssertPlain(block, "9");
    }

    [AvaloniaFact]
    public void MorphingGlyphsAgainMidMorphCompletesTheFirst()
    {
        var block = Shown("12");
        var first = Recipes.MorphGlyphs(block, "34");
        Frames.Advance(100, 10);
        var second = Recipes.MorphGlyphs(block, "56");

        Assert.True(first.Completed);
        Assert.Equal(2, Pieces(block).Length);
        RunUntil(() => second.Completed);
        AssertPlain(block, "56");
    }

    [AvaloniaFact]
    public void ReducedMorphGlyphsCrossfadesWithoutSplitting()
    {
        var block = Shown("one");
        Presto.Defaults.ReducedMotion = true;
        var morph = Recipes.MorphGlyphs(block, "two");
        var tokens = Recipes.Tokens;

        Assert.Null(TextSplitter.Of(block));
        Assert.Empty(Pieces(block));
        Assert.Equal(2 * tokens.Short, morph.Duration, 1);
        morph.Pause();
        morph.Seek(tokens.Short + 1);
        Assert.Equal("two", block.Text);
        morph.Seek(morph.Duration);
        Assert.Equal(1, block.Opacity);
    }

    [AvaloniaFact]
    public void ReducedInstantSetsTheTextAtOnce()
    {
        var source = new TextBlock { Text = "12:30" };
        var block = new TextBlock { FontSize = 40, [!TextBlock.TextProperty] = source[!TextBlock.TextProperty] };
        Show(block);
        Presto.Defaults.ReducedMotion = true;

        var morph = Recipes.MorphGlyphs(block, "12:29", ReducedMorph.Instant);

        Assert.True(morph.Completed);
        AssertPlain(block, "12:29");
        Assert.Empty(Pieces(block));
        Frames.Advance(100, 10);
        Assert.Equal(1, block.Opacity);
        source.Text = "12:28";
        Assert.Equal("12:28", block.Text);
    }

    [AvaloniaTheory]
    [InlineData("MorphGlyphs")]
    [InlineData("MorphText")]
    [InlineData("WriteIn")]
    [InlineData("Typewriter")]
    [InlineData("RollDigits")]
    public void ATextMorphWhoseBlockDetachesMidPlayCompletes(string recipe)
    {
        var block = Shown("12");
        var window = (Window)TopLevel.GetTopLevel(block)!;
        var overlay = OverlayLayer.GetOverlayLayer(window)!;
        var before = overlay.Children.Count;
        Timer morph = recipe switch
        {
            "MorphGlyphs" => Recipes.MorphGlyphs(block, "9"),
            "MorphText" => Recipes.MorphText(block, "9"),
            "Typewriter" => Recipes.Typewriter(block, charDelay: 200),
            "RollDigits" => Recipes.RollDigits(block, 9),
            _ => Recipes.WriteIn(block),
        };
        Frames.Advance(100, 10);
        Assert.False(morph.Completed);

        window.Content = null;

        Assert.True(morph.Completed);
        Assert.Equal(before, overlay.Children.Count);
        Assert.True(double.IsNaN(block.Width));
        AssertPlain(block, recipe is "WriteIn" or "Typewriter" ? "12" : "9");
    }

    [AvaloniaTheory]
    [InlineData("AfterDetach")]
    [InlineData("DuringDetach")]
    [InlineData("BeforeClose")]
    public void AMorphStartedAsItsBlockLeavesASecondWindowCompletes(string when)
    {
        Show(new Border());
        var block = new TextBlock { Text = "12", FontSize = 40 };
        var parent = new Border { Child = block };
        var window = Show(parent);
        Timeline? morph = null;
        if (when == "DuringDetach")
            parent.DetachedFromVisualTree += (_, _) => morph = Recipes.MorphGlyphs(block, "9");

        if (when == "BeforeClose")
            morph = Recipes.MorphGlyphs(block, "9");
        if (when == "BeforeClose")
            window.Close();
        else
            window.Content = null;
        if (when == "AfterDetach")
            morph = Recipes.MorphGlyphs(block, "9");
        Frames.Advance(100, 10);

        Assert.True(morph!.Completed);
        Assert.True(double.IsNaN(block.Width));
        Assert.Equal("9", block.Text);
        Assert.Empty(block.Inlines ?? []);
        Assert.Null(TextSplitter.Of(block));
        Assert.Equal(1, block.Opacity);
    }

    [AvaloniaFact]
    public void WriteInWithNoStepTracesEveryLetterTogether()
    {
        var block = Shown("Hi");
        var write = Recipes.WriteIn(block, step: 0);
        var pieces = TextSplitter.Of(block)!.Chars.Cast<Path>().ToArray();

        Assert.Equal(Recipes.Tokens.Long + Recipes.Tokens.Medium, write.Duration, 1);
        write.Pause();
        write.Seek(1);
        Assert.All(pieces, p => Assert.True(p.StrokeDashArray![0] > 0));
    }

    public static MatrixTheoryData<string, bool> Effects => new(["WriteIn", "MorphGlyphs", "MorphText", "Typewriter", "RollDigits"], [false, true]);

    [AvaloniaTheory]
    [MemberData(nameof(Effects))]
    public void AnEffectThatIsCanceledLeavesTheBlockWhole(string recipe, bool reduced)
    {
        foreach (var at in (double[])[0, 0.25, 0.75])
        {
            var (block, effect, _) = Started(recipe, reduced, at);

            effect.Cancel();

            AssertWhole(block, EndText(recipe));
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Effects))]
    public void AnEffectThatIsRevertedShowsTheTextFromBefore(string recipe, bool reduced)
    {
        foreach (var at in (double[])[0, 0.25, 0.75])
        {
            foreach (var byScope in (bool[])[false, true])
            {
                var (block, effect, scope) = Started(recipe, reduced, at);

                if (byScope)
                    scope.Revert();
                else
                    effect.Revert();

                AssertWhole(block, "12");
                Assert.Equal(1, block.Opacity);
            }
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Effects))]
    public void AMutedCompleteStillCleansUp(string recipe, bool reduced)
    {
        var (block, effect, _) = Started(recipe, reduced, 0.25);
        effect.Complete(muteCallbacks: true);
        AssertWhole(block, EndText(recipe));
        Assert.Equal(1, block.Opacity);

        (block, effect, _) = Started(recipe, reduced, 0.25);
        var called = 0;
        effect.OnComplete = _ => called++;
        RunUntil(() => effect.Completed);
        AssertWhole(block, EndText(recipe));
        Assert.Equal(1, called);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Effects))]
    public void AnEffectRevertedAfterItEndedDoesNotSetTheTextAgain(string recipe, bool reduced)
    {
        // Reduced, RollDigits is CountUp's tween of Text, which takes its own number back.
        var own = recipe == "RollDigits" && reduced ? "12" : EndText(recipe);
        foreach (var later in (string?[])[null, "56"])
        {
            foreach (var byScope in (bool[])[false, true])
            {
                var (block, effect, scope) = Started(recipe, reduced, 0.25);
                RunUntil(() => effect.Completed);
                if (later is not null)
                    block.Text = later;

                if (byScope)
                    scope.Revert();
                else
                    effect.Revert();

                AssertWhole(block, later ?? own);
            }
        }
    }

    [AvaloniaTheory]
    [InlineData("MorphGlyphs", false)]
    [InlineData("MorphGlyphs", true)]
    [InlineData("MorphText", true)]
    [InlineData("RollDigits", false)]
    public void TextSetMeanwhileSurvivesACancel(string recipe, bool reduced)
    {
        foreach (var revert in (bool[])[false, true])
        {
            var source = new TextBlock { Text = "12" };
            var (block, effect, _) = Started(recipe, reduced, 0.25, source);
            source.Text = "56";

            if (revert)
                effect.Revert();
            else
                effect.Cancel();

            AssertWhole(block, "56");
            source.Text = "78";
            Assert.Equal("78", block.Text);
        }
    }

    [AvaloniaTheory]
    [InlineData("WriteIn")]
    [InlineData("MorphText")]
    [InlineData("Typewriter")]
    public void ATextSetMidEffectCompletesItAndIsKept(string recipe)
    {
        // "34" is also the text MorphText is heading for.
        foreach (var text in (string[])["56", "34"])
        {
            var source = new TextBlock { Text = "12" };
            var (block, effect, _) = Started(recipe, false, 0.25, source);

            source.Text = text;

            Assert.True(effect.Completed);
            AssertWhole(block, text);
            effect.Revert();
            AssertWhole(block, text);
            source.Text = "78";
            Assert.Equal("78", block.Text);
        }
    }

    public static MatrixTheoryData<string, bool> PieceEffects => new(["WriteIn", "MorphText", "Typewriter"], [false, true]);

    [AvaloniaTheory]
    [MemberData(nameof(PieceEffects))]
    public void AFontChangeMidEffectCompletesIt(string recipe, bool direction)
    {
        var (block, effect, _) = Started(recipe, false, 0.25);

        if (direction)
            block.FlowDirection = FlowDirection.RightToLeft;
        else
            block.FontSize = 30;
        Assert.False(effect.Completed);
        Dispatcher.UIThread.RunJobs();

        Assert.True(effect.Completed);
        AssertWhole(block, EndText(recipe));
    }

    [AvaloniaFact]
    public void AnEffectStartedAsAnotherCompletesPlaysOnTheWholeBlock()
    {
        var block = Shown("12");
        var write = Recipes.WriteIn(block);
        Timeline? morph = null;
        write.OnComplete = _ => morph = Recipes.MorphText(block, "34");

        RunUntil(() => write.Completed);

        Assert.Equal(["3", "4"], TextSplitter.Of(block)!.Chars.Select(TextSplitter.GraphemeOf));
        RunUntil(() => morph!.Completed);
        AssertWhole(block, "34");
    }

    [AvaloniaTheory]
    [InlineData("WriteIn", false, false)]
    [InlineData("WriteIn", true, false)]
    [InlineData("WriteIn", false, true)]
    [InlineData("WriteIn", true, true)]
    [InlineData("MorphGlyphs", false, false)]
    [InlineData("MorphGlyphs", true, false)]
    [InlineData("MorphGlyphs", false, true)]
    [InlineData("MorphGlyphs", true, true)]
    [InlineData("Instant", false, true)]
    [InlineData("Instant", true, true)]
    public void AHeldEffectDrawsWhateverItIsSoughtToAfterItCompletes(string recipe, bool synced, bool reduced)
    {
        var block = Shown("a😀b12");
        Presto.Defaults.ReducedMotion = reduced;
        var effect = Held(recipe, block);
        var player = synced ? Presto.CreateTimeline().Sync(effect, 100) : effect;

        AssertSeekable(player, synced ? 50 : 0, () => State(block));

        if (reduced)
            Assert.Equal(OldText, block.Text);
    }

    [AvaloniaTheory]
    [InlineData("WriteIn", false)]
    [InlineData("MorphGlyphs", false)]
    [InlineData("WriteIn", true)]
    [InlineData("MorphGlyphs", true)]
    [InlineData("Instant", true)]
    [InlineData("Shatter", false)]
    [InlineData("Shatter", true)]
    public void AHeldEffectGivesTheBlockBackForGoodWhenItIsReverted(string recipe, bool reduced)
    {
        foreach (var end in (string[])["Revert", "Scope", "Detach"])
        {
            var block = Shown(OldText);
            var window = (Window)TopLevel.GetTopLevel(block)!;
            var adorners = AdornerLayer.GetAdornerLayer(block)!;
            Presto.Defaults.ReducedMotion = reduced;
            Timeline effect = null!;
            var scope = Presto.CreateScope().Add(_ => effect = Held(recipe, block));
            var outer = Presto.CreateTimeline().Sync(effect, 100);
            var snapshots = Pieces(block).OfType<Image>().Select(image => (Bitmap)image.Source!).ToArray();
            Assert.Equal(recipe == "Shatter" && !reduced, snapshots.Length > 0);
            outer.Pause();
            outer.Seek(end == "Revert" ? 100 + (effect.Duration / 2) : outer.Duration);

            if (end == "Revert")
                effect.Revert();
            else if (end == "Scope")
                scope.Revert();
            else
                window.Content = null;

            foreach (var step in (Action[])[() => { }, () => outer.Seek(100 + (effect.Duration / 2)), () => outer.Seek(0), () => effect.Revert()])
            {
                step();
                AssertPlain(block, OldText);
                Assert.Equal(1, block.Opacity);
                Assert.True(double.IsNaN(block.Width));
                Assert.DoesNotContain(adorners.Children, c => AdornerLayer.GetAdornedElement(c) == block);
                Assert.All(snapshots, snapshot => Assert.Throws<ObjectDisposedException>(() => snapshot.PixelSize));
            }
            Presto.Defaults.ReducedMotion = false;
        }
    }

    [AvaloniaTheory]
    [InlineData("WriteIn")]
    [InlineData("MorphGlyphs")]
    [InlineData("Shatter")]
    public void AHeldEffectKeepsItsPiecesWhenItsContainerIsResized(string recipe)
    {
        var block = new TextBlock { Text = OldText, FontSize = 40 };
        var container = new Border { Width = 190, Child = block };
        Show(container);
        var effect = Held(recipe, block);
        effect.Pause();
        effect.Seek(effect.Duration / 2);
        var before = State(block);
        effect.Seek(effect.Duration);

        container.Width = 120;
        container.UpdateLayout();
        Frames.Advance(400, 25);
        Assert.Equal(190, block.Bounds.Width);
        effect.Seek(effect.Duration / 2);

        Assert.Equal(before, State(block));
        effect.Revert();
        container.UpdateLayout();
        Assert.Equal(120, block.Bounds.Width);
    }

    [AvaloniaTheory]
    [InlineData("WriteIn")]
    [InlineData("MorphGlyphs")]
    [InlineData("MorphText")]
    [InlineData("Typewriter")]
    [InlineData("RollDigits")]
    [InlineData("Shatter")]
    [InlineData("Extension")]
    public void AnEffectOnAHeldBlockRevertsTheHeldOneFirst(string second)
    {
        var block = Shown("12");
        var held = Recipes.MorphGlyphs(block, "34", hold: true);
        RunUntil(() => held.Completed);
        var pieces = Pieces(block);
        string? start = null;
        block.PropertyChanged += (_, e) => start ??= e.Property == TextBlock.TextProperty ? e.NewValue as string : null;

        Timer? next = second switch
        {
            "WriteIn" => Recipes.WriteIn(block),
            "MorphGlyphs" => Recipes.MorphGlyphs(block, "56"),
            "MorphText" => Recipes.MorphText(block, "56"),
            "Typewriter" => Recipes.Typewriter(block),
            "RollDigits" => Recipes.RollDigits(block, 56),
            "Shatter" => Recipes.Shatter(block),
            _ => null,
        };
        if (second == "Extension")
            Watched(block, new MorphGlyphsExtension(), "56");

        Assert.Equal("12", start);
        Assert.Empty(Pieces(block).Intersect(pieces));
        if (next is not null)
            RunUntil(() => next.Completed);
        AssertPlain(block, second is "WriteIn" or "Typewriter" or "Shatter" ? "12" : "56");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldMorphGlyphsRevertsToATextSetFromOutside(bool reduced)
    {
        var source = new TextBlock { Text = "12" };
        var block = new TextBlock { FontSize = 40, [!TextBlock.TextProperty] = source[!TextBlock.TextProperty] };
        Show(block);
        Presto.Defaults.ReducedMotion = reduced;
        var morph = Recipes.MorphGlyphs(block, "34", hold: true);
        RunUntil(() => morph.Completed);

        source.Text = "56";

        AssertPlain(block, "56");
        Assert.Empty(Pieces(block));
        Assert.True(double.IsNaN(block.Width));
        morph.Seek(0);
        Assert.Equal("56", block.Text);
        source.Text = "78";
        Assert.Equal("78", block.Text);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldWriteInRevertsToATextSetFromOutside(bool completed)
    {
        var source = new TextBlock { Text = "12" };
        var block = new TextBlock { FontSize = 40, [!TextBlock.TextProperty] = source[!TextBlock.TextProperty] };
        Show(block);
        var write = Recipes.WriteIn(block, hold: true);
        if (completed)
            RunUntil(() => write.Completed);
        else
            Frames.Advance(100, 10);

        source.Text = "56";

        Assert.True(write.Canceled);
        AssertWhole(block, "56");
        write.Seek(0);
        AssertWhole(block, "56");
        source.Text = "78";
        Assert.Equal("78", block.Text);
    }

    [AvaloniaFact]
    public void AHeldWriteInRevertsWhenItsFontChanges()
    {
        var block = Shown("12");
        var write = Recipes.WriteIn(block, hold: true);
        RunUntil(() => write.Completed);

        block.FontSize = 30;
        Dispatcher.UIThread.RunJobs();

        Assert.True(write.Canceled);
        AssertWhole(block, "12");
    }

    [AvaloniaFact]
    public void AReducedHeldMorphLeavesTheFadesOfItsSequenceAlone()
    {
        var block = Shown("12");
        Presto.Defaults.ReducedMotion = true;
        var outer = Presto.CreateTimeline()
            .Add(block, b => b.Opacity(from: 0).Duration(400).Ease("linear"), 0)
            .Sync(Recipes.MorphGlyphs(block, "34", hold: true), 1000)
            .Add(block, b => b.Opacity(0).Duration(400).Ease("linear"), 2000);
        outer.Pause();

        for (var i = 0; i < 2; i++)
        {
            outer.Seek(200);
            Assert.Equal(0.5, block.Opacity, 0.01);
            outer.Seek(800);
            Assert.Equal((1, "12"), (block.Opacity, block.Text));
            outer.Seek(1900);
            Assert.Equal((1, "34"), (block.Opacity, block.Text));
            outer.Seek(2200);
            Assert.Equal(0.5, block.Opacity, 0.01);
        }
    }

    [AvaloniaTheory]
    [InlineData("MorphGlyphs")]
    [InlineData("MorphText")]
    [InlineData("Shatter")]
    public void ATextMorphWhoseLayerLeavesTheTreeMidPlayCompletes(string recipe)
    {
        var block = new TextBlock { Text = "12", FontSize = 40 };
        var (window, moved, _) = ShowNested(block);
        var (overlay, adorners) = (OverlayLayer.GetOverlayLayer(block)!, AdornerLayer.GetAdornerLayer(block)!);
        var morph = recipe switch
        {
            "MorphGlyphs" => Recipes.MorphGlyphs(block, "9"),
            "MorphText" => Recipes.MorphText(block, "9"),
            _ => Recipes.Shatter(block),
        };
        Frames.Advance(100, 10);
        Assert.Single(overlay.Children.Concat(adorners.Children));

        moved.Child = null;

        Assert.True(morph.Completed);
        Assert.Empty(overlay.Children.Concat(adorners.Children));
        Assert.Empty(OverlayLayer.GetOverlayLayer(window)!.Children);
        Assert.True(double.IsNaN(block.Width));
        AssertPlain(block, recipe == "Shatter" ? "12" : "9");
    }

    [AvaloniaFact]
    public void MorphGlyphsPiecesInANestedLayerStayOnTheBlockAsAnAncestorMoves()
    {
        var block = new TextBlock { Text = "12", FontSize = 40 };
        var (window, moved, manager) = ShowNested(block);
        Recipes.MorphGlyphs(block, "34").Pause();
        var pieces = Pieces(block);
        Vector[] Offsets() => [.. pieces.Select(p => p.TranslatePoint(default, window)!.Value - block.TranslatePoint(default, window)!.Value)];
        var before = Offsets();
        Assert.All(pieces, p => Assert.Contains(manager, p.GetVisualAncestors()));
        AssertAt(Slot(block, 1).Position, (Point)before.MaxBy(o => o.X));

        ((TranslateTransform)moved.RenderTransform!).Y = 87;

        Assert.Equal(before, Offsets());
    }

    [AvaloniaFact]
    public void MorphGlyphsPiecesFollowTheBlocksOpacity()
    {
        var block = Shown("12");
        block.Opacity = 0.5;
        Recipes.MorphGlyphs(block, "34", hold: true);
        var host = (Control)Pieces(block)[0].Parent!;

        Assert.Equal(0.5, host.Opacity);
        block.Opacity = 0;
        Assert.Equal(0, host.Opacity);
    }

    [AvaloniaFact]
    public void MorphGlyphsPiecesAreClippedWhereTheBlocksTextIs()
    {
        var block = new TextBlock { Text = "H", FontFamily = Inter, FontSize = 80, Width = 80, Foreground = Brushes.Black };
        var viewport = new Canvas { Width = 80, Height = 70, ClipToBounds = true, Children = { block } };
        var window = Show(new Border { Padding = new Thickness(40), Child = new VisualLayerManager { Child = viewport } });
        window.Background = Brushes.White;
        var plain = Ink(window);
        Assert.Equal(viewport.TranslatePoint(new Point(0, 70), window)!.Value.Y, plain.Bottom);

        Recipes.MorphGlyphs(block, "I", hold: true).Pause();

        var pieces = Ink(window);
        Assert.Equal((plain.X, plain.Right, plain.Bottom), (pieces.X, pieces.Right, pieces.Bottom));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MorphGlyphsDrawsAWideGlyphPastTheBlocksEdgeUpToWhatClipsIt(bool hold)
    {
        var block = new TextBlock { Text = "H", FontFamily = Inter, FontSize = 80, Foreground = Brushes.Black };
        var viewport = new Canvas { Width = 40, Height = 100, ClipToBounds = true, Children = { block } };
        var window = Show(new Border { Padding = new Thickness(40), Child = new VisualLayerManager { Child = viewport } });
        window.Background = Brushes.White;
        var edge = viewport.TranslatePoint(new Point(40, 0), window)!.Value.X;
        Assert.Equal(edge, Ink(window).Right);

        var morph = Recipes.MorphGlyphs(block, "I", hold: hold);
        morph.Pause();

        Assert.True(block.TranslatePoint(new Point(block.Bounds.Width, 0), window)!.Value.X < edge - 10);
        Assert.Equal(edge, Ink(window).Right);
        morph.Resume();
        RunUntil(() => morph.Completed);
        Assert.Equal(hold, !block.ClipToBounds);
        if (hold)
            morph.Revert();
        Assert.True(block.ClipToBounds);
        Assert.False(block.IsSet(Avalonia.Visual.ClipToBoundsProperty));
    }

    [AvaloniaFact]
    public void HidingACharacterKeepsTheBlocksLayout()
    {
        var block = new TextBlock { Text = "12:30", FontFamily = Inter, FontSize = 40 };
        Show(block);
        var plain = Glyphs(block);

        BlockGlyphs.Hide(block, "12:30", new HashSet<int> { 3 });

        Assert.Equal(plain, Glyphs(block));
        Assert.Contains(block.Inlines!, i => i.Foreground is ISolidColorBrush { Color.A: 0 });
    }

    [AvaloniaFact]
    public void HideThenRestoreKeepsABoundTextUpdating()
    {
        var source = new TextBlock { Text = "12:30" };
        var block = new TextBlock { FontSize = 40, [!TextBlock.TextProperty] = source[!TextBlock.TextProperty] };
        Show(block);

        BlockGlyphs.Hide(block, "12:30", new HashSet<int> { 3 });
        BlockGlyphs.Restore(block, "12:31");
        AssertPlain(block, "12:31");
        source.Text = "12:32";

        Assert.Equal("12:32", block.Text);
    }

    [AvaloniaFact]
    public void MorphGlyphsOnAWatchSetsTheFirstValueAtOnceAndMorphsALaterOne()
    {
        var block = Shown("");
        Watched(block, new MorphGlyphsExtension(), "12");
        Assert.Empty(Pieces(block));
        AssertPlain(block, "12");

        Animate.SetWatch(block, "19");

        Assert.NotEmpty(Pieces(block));
    }

    [AvaloniaFact]
    public void MorphGlyphsOnAWatchSetsAValueAtOnceWhileTheBlockIsNotLoaded()
    {
        var parent = new Border();
        Show(parent);
        var block = new TextBlock { FontSize = 40 };
        Watched(block, new MorphGlyphsExtension(), "12");

        parent.Child = block;
        Animate.SetWatch(block, "19");

        Assert.False(block.IsLoaded);
        Assert.Empty(Pieces(block));
        AssertPlain(block, "19");
    }

    [AvaloniaFact]
    public void MorphGlyphsWithoutMorphBlankSetsAChangeToOrFromEmptyAtOnceAndStillMorphsWordToWord()
    {
        var block = Shown("");
        Watched(block, new MorphGlyphsExtension { MorphBlank = false }, "Start");

        Animate.SetWatch(block, "");
        Assert.Empty(Pieces(block));
        AssertPlain(block, "");

        Animate.SetWatch(block, "Pause");
        Assert.Empty(Pieces(block));
        AssertPlain(block, "Pause");

        Animate.SetWatch(block, "Start");
        Assert.NotEmpty(Pieces(block));
    }

    [AvaloniaFact]
    public void MorphGlyphsOnAWatchCompletesWhenTheBlockDetachesMidMorph()
    {
        var block = Shown("");
        var window = (Window)TopLevel.GetTopLevel(block)!;
        var adorners = AdornerLayer.GetAdornerLayer(block)!;
        Watched(block, new MorphGlyphsExtension(), "12");
        Animate.SetWatch(block, "9");
        Assert.NotEmpty(Pieces(block));
        Frames.Advance(100, 10);

        window.Content = null;

        Assert.DoesNotContain(adorners.Children, c => AdornerLayer.GetAdornedElement(c) == block);
        AssertPlain(block, "9");
    }

    [AvaloniaFact]
    public void MorphGlyphsOffATextBlockThrows()
    {
        var action = (CueAction)new MorphGlyphsExtension().ProvideValue(null!);

        Assert.Throws<InvalidOperationException>(() => action.Invoke(new Border(), "a", first: true));
    }

    public static MatrixTheoryData<string, string> Placements => new(
        ["WriteIn", "MorphGlyphs", "MorphText", "MorphText explode", "MorphText shape", "MorphText explode shape", "Shatter", "Shatter held", "Typewriter", "RollDigits"],
        ["window", "nested", "zoomed"]);

    [AvaloniaTheory]
    [MemberData(nameof(Placements))]
    public void PiecesStandOnTheTextInARightToLeftWindow(string recipe, string layer)
    {
        foreach (var (font, from, to) in ((FontFamily, string, string)[])[(Inter, "bFar 14", "Feb 40"), (Hebrew, "שלום ab", "abc לוג"), (Inter, "👈", "👉")])
        {
            var roll = recipe == "RollDigits";
            var format = font == Inter ? "N0" : "#,0;(#,0)";
            var (old, next) = roll ? ((-1204).ToString(format), (-1239).ToString(format)) : (from, to);
            var zoomed = layer == "zoomed";
            var block = new TextBlock
            {
                Text = old, FontFamily = font, FontSize = zoomed ? 18 : 30, Foreground = Brushes.Black, FontFeatures = [FontFeature.Parse("+tnum")], ClipToBounds = false, Margin = new Thickness(6, 10, 2, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            };
            var window = layer == "window" ? Show(block) : ShowNested(block, zoomed).Window;
            window.Background = Brushes.White;
            window.FlowDirection = FlowDirection.RightToLeft;
            var plain = PixelsOf(window);

            Timer effect = recipe switch
            {
                "WriteIn" => Recipes.WriteIn(block),
                "MorphGlyphs" => Recipes.MorphGlyphs(block, next),
                "Shatter" => Recipes.Shatter(block, duration: 1e6),
                "Shatter held" => Recipes.Shatter(block, duration: 1e6, hold: true),
                "Typewriter" => Recipes.Typewriter(block),
                "RollDigits" => Recipes.RollDigits(block, -1239, format),
                _ => Recipes.MorphText(block, next, explode: recipe.Contains("explode"), shape: recipe.Contains("shape")),
            };
            effect.Pause();
            effect.Seek(recipe switch
            {
                "WriteIn" or "Typewriter" => effect.Duration - 0.01,
                "Shatter" or "Shatter held" => 1,
                _ => 0,
            });
            AssertSameInk(plain, PixelsOf(window));
            if (recipe is not ("MorphGlyphs" or "RollDigits") && !recipe.StartsWith("MorphText"))
                continue;

            effect.Seek(effect.Duration - 0.01);
            var end = PixelsOf(window);
            effect.Complete();
            Assert.Equal(next, block.Text);
            AssertSameInk(PixelsOf(window), end);
        }
    }

    /// <summary>Asserts that a frame has ink where the text does, and none far from it: a snapshot draws its text heavier than the block.</summary>
    private static void AssertSameInk((byte[] Pixels, int Stride) text, (byte[] Pixels, int Stride) drawn)
    {
        Assert.Contains(Enumerable.Range(0, text.Pixels.Length / 4), i => Ink(text.Pixels, i) > 200);
        Assert.Equal((0, 0), (Strays(text.Pixels, drawn.Pixels, 2), Strays(drawn.Pixels, text.Pixels, 6)));

        int Strays(byte[] from, byte[] to, int reach) => Enumerable.Range(0, from.Length / 4).Count(i => Ink(from, i) > 200 && !Near(to, i, reach));

        bool Near(byte[] pixels, int i, int reach)
        {
            for (var y = -reach; y <= reach; y++)
            {
                for (var x = -reach; x <= reach; x++)
                {
                    var at = i + (y * text.Stride / 4) + x;
                    if (at >= 0 && at < pixels.Length / 4 && Ink(pixels, at) > 60)
                        return true;
                }
            }
            return false;
        }

        static int Ink(byte[] pixels, int i) => 765 - pixels[i * 4] - pixels[(i * 4) + 1] - pixels[(i * 4) + 2];
    }

    private const string OldText = "a😀b12";

    private static Timeline Held(string recipe, TextBlock block) => recipe switch
    {
        "WriteIn" => Recipes.WriteIn(block, delay: 20, hold: true),
        "Instant" => Recipes.MorphGlyphs(block, "x😎y9", ReducedMorph.Instant, hold: true),
        "Shatter" => Recipes.Shatter(block, seed: 3, hold: true),
        _ => Recipes.MorphGlyphs(block, "x😎y9", hold: true),
    };

    /// <summary>Starts <paramref name="recipe"/> in a scope on a block that shows "12" and plays it <paramref name="at"/> of its duration.</summary>
    private (TextBlock Block, Timer Effect, Scope Scope) Started(string recipe, bool reduced, double at, TextBlock? source = null)
    {
        var block = Shown("12");
        if (source is not null)
            block.Bind(TextBlock.TextProperty, source[!TextBlock.TextProperty]);
        Presto.Defaults.ReducedMotion = reduced;
        var scope = Presto.CreateScope();
        var effect = scope.Execute<Timer>(_ => recipe switch
        {
            "WriteIn" => Recipes.WriteIn(block),
            "MorphGlyphs" => Recipes.MorphGlyphs(block, "34"),
            "MorphText" => Recipes.MorphText(block, "34"),
            "Typewriter" => Recipes.Typewriter(block),
            _ => Recipes.RollDigits(block, 34, delay: 50),
        });
        Presto.Defaults.ReducedMotion = false;
        if (at > 0)
            Frames.Advance(effect.Duration * at, 10);
        return (block, effect, scope);
    }

    private static string EndText(string recipe) => recipe is "WriteIn" or "Typewriter" ? "12" : "34";

    private static void AssertWhole(TextBlock block, string text)
    {
        AssertPlain(block, text);
        Assert.False(block.IsSet(Layoutable.WidthProperty));
        Assert.False(block.IsSet(Avalonia.Visual.ClipToBoundsProperty));
        Assert.Empty(Pieces(block));
        Assert.Empty(OverlayLayer.GetOverlayLayer(block)!.Children);
    }

    private static string State(TextBlock block)
    {
        var pieces = TextSplitter.Of(block)?.Chars ?? (IReadOnlyList<Control>)Pieces(block);
        return $"{block.Text} {block.Opacity:F2} " + string.Join(" | ", pieces.Select(p =>
        {
            var path = p as Path;
            var at = p.TranslatePoint(default, block)!.Value;
            return $"{at.X:F1},{at.Y:F1} {p.Opacity:F2} {(path?.Fill as ISolidColorBrush)?.Color} {path?.StrokeThickness:F2} {path?.Data!.Bounds.Width:F1} {string.Join(",", path?.StrokeDashArray?.Select(d => (d * path.StrokeThickness).ToString("F1")) ?? [])}";
        }));
    }

    private static void Watched(TextBlock block, MorphGlyphsExtension extension, string value)
    {
        Animate.SetWatch(block, value);
        Animate.SetDoOnChanged(block, (CueAction)extension.ProvideValue(null!));
    }

    private static TextBlock Shown(string text)
    {
        var block = new TextBlock { Text = text, FontSize = 40 };
        Show(block);
        return block;
    }

    private static Rect Outline(string grapheme, TextBlock block) =>
        PrestoAvalonia.TextOutline(grapheme, new Typeface(block.FontFamily), block.FontSize).Bounds;

    private static Control[] Pieces(TextBlock block)
    {
        block.UpdateLayout();
        return AdornerLayer.GetAdornerLayer(block)!.Children.Where(c => AdornerLayer.GetAdornedElement(c) == block).SelectMany(c => ((Canvas)c).Children).ToArray();
    }

    private static Rect Slot(TextBlock block, int index) => BlockGlyphs.SlotOf(block, (index, 1));

    private static Point Drawn(Control piece, TextBlock block) => piece.TranslatePoint(default, block)!.Value;

    private static List<(ushort Glyph, double X, double Y)> Glyphs(TextBlock block)
    {
        var glyphs = new List<(ushort, double, double)>();
        var top = 0d;
        foreach (var line in block.TextLayout.TextLines)
        {
            var x = line.Start;
            foreach (var run in line.TextRuns.OfType<ShapedTextRun>())
            {
                foreach (var glyph in run.GlyphRun.GlyphInfos)
                {
                    glyphs.Add((glyph.GlyphIndex, Math.Round(x + glyph.GlyphOffset.X, 3), Math.Round(top + line.Baseline + glyph.GlyphOffset.Y, 3)));
                    x += glyph.GlyphAdvance;
                }
            }
            top += line.Height;
        }
        return glyphs;
    }

    private static void AssertPlain(TextBlock block, string text)
    {
        Assert.Equal(text, block.Text);
        Assert.True(block.Inlines is null or []);
        Assert.Null(TextSplitter.Of(block));
    }

    private static void AssertAt(Point expected, Point actual)
    {
        Assert.Equal(expected.X, actual.X, 0.5);
        Assert.Equal(expected.Y, actual.Y, 0.5);
    }

    private static void AssertNear(Rect expected, Rect actual)
    {
        Assert.Equal(expected.X, actual.X, 1.0);
        Assert.Equal(expected.Y, actual.Y, 1.0);
        Assert.Equal(expected.Right, actual.Right, 1.0);
        Assert.Equal(expected.Bottom, actual.Bottom, 1.0);
    }
}
